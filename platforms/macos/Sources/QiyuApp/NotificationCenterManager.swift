import AppKit
import Foundation
import SQLite3

enum QiyuNotificationPriority: String, Codable, Equatable {
    case low
    case normal
    case high
}

enum QiyuNotificationPreviewMode: String, CaseIterable, Codable {
    case full
    case titleOnly
    case hidden

    var title: String {
        switch self {
        case .full: return L10n.text("Full preview")
        case .titleOnly: return L10n.text("Title only")
        case .hidden: return L10n.text("App name only")
        }
    }
}

struct QiyuNotificationItem: Codable, Equatable, Identifiable {
    let id: String
    let sourceId: String
    let appName: String
    let title: String
    let body: String
    let receivedAtMs: Double
    let priority: QiyuNotificationPriority
    let hasAppIcon: Bool
}

struct QiyuNotificationSnapshot: Codable, Equatable {
    let items: [QiyuNotificationItem]
    let previewMode: QiyuNotificationPreviewMode
    let doNotDisturb: Bool

    var jsonString: String? {
        guard let data = try? JSONEncoder().encode(self) else { return nil }
        return String(data: data, encoding: .utf8)
    }
}

struct QiyuNotificationSettings: Equatable {
    let enabled: Bool
    let previewMode: QiyuNotificationPreviewMode
    let doNotDisturb: Bool
}

final class NotificationCenterManager {
    private struct AppDefinition {
        let sourceId: String
        let canonicalBundleId: String
        let appName: String
        let priority: QiyuNotificationPriority
    }

    private static let apps: [String: AppDefinition] = [
        "com.tencent.xinwechat": AppDefinition(
            sourceId: "com.tencent.xinwechat",
            canonicalBundleId: "com.tencent.xinWeChat",
            appName: "微信",
            priority: .high
        ),
        "com.tencent.qq": AppDefinition(
            sourceId: "com.tencent.qq",
            canonicalBundleId: "com.tencent.qq",
            appName: "QQ",
            priority: .normal
        ),
        "com.tencent.weworkmac": AppDefinition(
            sourceId: "com.tencent.weworkmac",
            canonicalBundleId: "com.tencent.weworkmac",
            appName: "企业微信",
            priority: .high
        ),
        "com.tencent.wecom": AppDefinition(
            sourceId: "com.tencent.wecom",
            canonicalBundleId: "com.tencent.wecom",
            appName: "企业微信",
            priority: .high
        ),
        "com.tencent.enterprise.wechat": AppDefinition(
            sourceId: "com.tencent.enterprise.wechat",
            canonicalBundleId: "com.tencent.enterprise.wechat",
            appName: "企业微信",
            priority: .high
        ),
    ]

    private let databaseURL = FileManager.default.homeDirectoryForCurrentUser
        .appendingPathComponent(
            "Library/Group Containers/group.com.apple.usernoted/db2/db"
        )
    private let queueURL = FileManager.default.homeDirectoryForCurrentUser
        .appendingPathComponent(
            "Library/Application Support/QiyuNext/notifications.json"
        )
    private let lastRecordKey = "qiyu.notifications.lastRecordID"
    private var timer: Timer?
    private var defaultsObserver: NSObjectProtocol?
    private var queue: [QiyuNotificationItem] = []
    private var iconCache: [String: NSImage] = [:]
    private var lastPublished: QiyuNotificationSnapshot?
    private var lastPublishedIcon: NSImage?
    private var hasPublished = false

    var onChange: ((QiyuNotificationSnapshot?, NSImage?) -> Void)?

    func start() {
        stop()
        guard QiyuSettingsStore.notificationSettings.enabled else {
            publish()
            return
        }
        queue = loadQueue()
        if UserDefaults.standard.object(forKey: lastRecordKey) == nil {
            UserDefaults.standard.set(maximumRecordID() ?? 0, forKey: lastRecordKey)
        }
        defaultsObserver = NotificationCenter.default.addObserver(
            forName: UserDefaults.didChangeNotification,
            object: nil,
            queue: .main
        ) { [weak self] _ in
            self?.publish()
        }
        poll()
        let timer = Timer(timeInterval: 1.0, repeats: true) { [weak self] _ in
            self?.poll()
        }
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stop() {
        timer?.invalidate()
        timer = nil
        if let defaultsObserver {
            NotificationCenter.default.removeObserver(defaultsObserver)
        }
        defaultsObserver = nil
    }

    func settingsDidChange() {
        if QiyuSettingsStore.notificationSettings.enabled {
            if timer == nil {
                start()
            } else {
                poll()
            }
        } else {
            timer?.invalidate()
            timer = nil
            publish()
        }
    }

    func dismissLatest() {
        guard let item = visibleItems().first else { return }
        queue.removeAll { $0.id == item.id }
        persistQueue()
        publish()
    }

    func clearAll() {
        queue.removeAll()
        persistQueue()
        publish()
    }

    func openLatest() {
        guard let item = visibleItems().first,
              let app = Self.apps[item.sourceId.lowercased()] else {
            return
        }
        queue.removeAll { $0.id == item.id }
        persistQueue()
        publish()
        activate(app)
    }

    private func poll() {
        guard QiyuSettingsStore.notificationSettings.enabled else {
            publish()
            return
        }
        guard let maxRecord = maximumRecordID() else {
            publish()
            return
        }
        var lastRecord = (UserDefaults.standard.object(forKey: lastRecordKey) as? NSNumber)?.int64Value ?? 0
        if maxRecord < lastRecord {
            lastRecord = maxRecord
            UserDefaults.standard.set(lastRecord, forKey: lastRecordKey)
        }
        let records = loadRecords(after: lastRecord)
        guard !records.isEmpty else {
            publish()
            return
        }
        for record in records {
            if let item = parse(record) {
                queue.removeAll { $0.id == item.id }
                queue.insert(item, at: 0)
            }
        }
        queue = normalize(queue)
        UserDefaults.standard.set(maxRecord, forKey: lastRecordKey)
        persistQueue()
        publish()
    }

    private struct RecordRow {
        let recordId: Int64
        let appId: Int64
        let identifier: String
        let data: Data
        let deliveredDate: Double
    }

    private func maximumRecordID() -> Int64? {
        withDatabase { database in
            let sql = "SELECT COALESCE(MAX(rec_id), 0) FROM record;"
            var statement: OpaquePointer?
            guard sqlite3_prepare_v2(database, sql, -1, &statement, nil) == SQLITE_OK,
                  let statement else {
                return nil
            }
            defer { sqlite3_finalize(statement) }
            guard sqlite3_step(statement) == SQLITE_ROW else { return nil }
            return sqlite3_column_int64(statement, 0)
        }
    }

    private func loadRecords(after recordId: Int64) -> [RecordRow] {
        withDatabase { database in
            let sql = """
            SELECT r.rec_id, r.app_id, a.identifier, r.data, r.delivered_date
            FROM record r
            JOIN app a ON a.app_id = r.app_id
            WHERE r.rec_id > ?
            ORDER BY r.rec_id ASC
            LIMIT 100;
            """
            var statement: OpaquePointer?
            guard sqlite3_prepare_v2(database, sql, -1, &statement, nil) == SQLITE_OK,
                  let statement else {
                return []
            }
            defer { sqlite3_finalize(statement) }
            sqlite3_bind_int64(statement, 1, recordId)
            var rows: [RecordRow] = []
            while sqlite3_step(statement) == SQLITE_ROW {
                guard let identifier = sqlite3_column_text(statement, 2),
                      let bytes = sqlite3_column_blob(statement, 3) else {
                    continue
                }
                let byteCount = Int(sqlite3_column_bytes(statement, 3))
                rows.append(RecordRow(
                    recordId: sqlite3_column_int64(statement, 0),
                    appId: sqlite3_column_int64(statement, 1),
                    identifier: String(cString: identifier),
                    data: Data(bytes: bytes, count: byteCount),
                    deliveredDate: sqlite3_column_double(statement, 4)
                ))
            }
            return rows
        } ?? []
    }

    private func withDatabase<T>(_ body: (OpaquePointer) -> T?) -> T? {
        guard FileManager.default.isReadableFile(atPath: databaseURL.path) else {
            appendDebug("DB_UNREADABLE")
            return nil
        }
        var database: OpaquePointer?
        guard sqlite3_open_v2(
            databaseURL.path,
            &database,
            SQLITE_OPEN_READONLY | SQLITE_OPEN_FULLMUTEX,
            nil
        ) == SQLITE_OK, let database else {
            appendDebug("DB_OPEN_FAILED code=\(database.map { sqlite3_errcode($0) } ?? -1)")
            sqlite3_close(database)
            return nil
        }
        defer { sqlite3_close(database) }
        sqlite3_busy_timeout(database, 500)
        return body(database)
    }

    private func parse(_ record: RecordRow) -> QiyuNotificationItem? {
        let sourceKey = record.identifier.lowercased()
        guard let app = Self.apps[sourceKey],
              let plist = try? PropertyListSerialization.propertyList(
                from: record.data,
                options: [],
                format: nil
              ) as? [String: Any],
              let request = plist["req"] as? [String: Any] else {
            return nil
        }
        let title = (request["titl"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        let body = (request["body"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        guard !title.isEmpty || !body.isEmpty else { return nil }
        let identifier = (request["iden"] as? String)
            ?? (plist["uuid"] as? Data)?.map { String(format: "%02x", $0) }.joined()
            ?? "record-\(record.recordId)"
        let received: Date
        if let date = plist["date"] as? Date {
            received = date
        } else if record.deliveredDate > 0 {
            received = Date(timeIntervalSinceReferenceDate: record.deliveredDate)
        } else {
            received = Date()
        }
        appendDebug("NEW app=\(sourceKey) id=\(identifier)")
        return QiyuNotificationItem(
            id: identifier,
            sourceId: app.sourceId,
            appName: app.appName,
            title: title,
            body: body,
            receivedAtMs: received.timeIntervalSince1970 * 1000.0,
            priority: app.priority,
            hasAppIcon: appIcon(for: app) != nil
        )
    }

    private func publish() {
        let settings = QiyuSettingsStore.notificationSettings
        guard settings.enabled else {
            if !hasPublished || lastPublished != nil || lastPublishedIcon != nil {
                hasPublished = true
                lastPublished = nil
                lastPublishedIcon = nil
                onChange?(nil, nil)
            }
            return
        }
        let snapshot = QiyuNotificationSnapshot(
            items: queue,
            previewMode: settings.previewMode,
            doNotDisturb: settings.doNotDisturb
        )
        let visible = visibleItems()
        let icon = visible.first.flatMap { item in
            Self.apps[item.sourceId.lowercased()].flatMap(appIcon(for:))
        }
        if hasPublished,
           lastPublished == snapshot,
           lastPublishedIcon === icon {
            return
        }
        hasPublished = true
        lastPublished = snapshot
        lastPublishedIcon = icon
        onChange?(queue.isEmpty ? nil : snapshot, icon)
    }

    private func visibleItems() -> [QiyuNotificationItem] {
        let settings = QiyuSettingsStore.notificationSettings
        let normalized = normalize(queue)
        return normalized.filter {
            !settings.doNotDisturb || $0.priority == .high
        }
    }

    private func normalize(_ items: [QiyuNotificationItem]) -> [QiyuNotificationItem] {
        var seen = Set<String>()
        var values = items.filter { seen.insert($0.id).inserted }
        values.sort {
            if $0.priority != $1.priority {
                return priorityRank($0.priority) > priorityRank($1.priority)
            }
            return $0.receivedAtMs > $1.receivedAtMs
        }
        return Array(values.prefix(20))
    }

    private func priorityRank(_ priority: QiyuNotificationPriority) -> Int {
        switch priority {
        case .low: return 0
        case .normal: return 1
        case .high: return 2
        }
    }

    private func appIcon(for app: AppDefinition) -> NSImage? {
        let key = app.sourceId.lowercased()
        if let cached = iconCache[key] { return cached }
        guard let url = NSWorkspace.shared.urlForApplication(
            withBundleIdentifier: app.canonicalBundleId
        ) else {
            return nil
        }
        let icon = NSWorkspace.shared.icon(forFile: url.path)
        icon.size = NSSize(width: 36, height: 36)
        iconCache[key] = icon
        return icon
    }

    private func activate(_ app: AppDefinition) {
        if let running = NSWorkspace.shared.runningApplications.first(where: {
            ($0.bundleIdentifier ?? "").lowercased() == app.canonicalBundleId.lowercased()
        }) {
            running.activate(options: [.activateIgnoringOtherApps])
            return
        }
        guard let url = NSWorkspace.shared.urlForApplication(
            withBundleIdentifier: app.canonicalBundleId
        ) else {
            return
        }
        NSWorkspace.shared.openApplication(
            at: url,
            configuration: NSWorkspace.OpenConfiguration()
        )
    }

    private func persistQueue() {
        do {
            let directory = queueURL.deletingLastPathComponent()
            try FileManager.default.createDirectory(
                at: directory,
                withIntermediateDirectories: true
            )
            let data = try JSONEncoder().encode(queue)
            try data.write(to: queueURL, options: .atomic)
        } catch {
            appendDebug("PERSIST_FAILED \(error.localizedDescription)")
        }
    }

    private func loadQueue() -> [QiyuNotificationItem] {
        guard let data = try? Data(contentsOf: queueURL),
              let decoded = try? JSONDecoder().decode(
                [QiyuNotificationItem].self,
                from: data
              ) else {
            return []
        }
        return normalize(decoded)
    }

    private func appendDebug(_ text: String) {
        guard ProcessInfo.processInfo.environment["QIYU_NOTIFICATION_DEBUG"] == "1" else {
            return
        }
        let path = "/tmp/qiyu-notification-debug.log"
        if !FileManager.default.fileExists(atPath: path) {
            FileManager.default.createFile(atPath: path, contents: nil)
        }
        guard let handle = FileHandle(forWritingAtPath: path) else { return }
        handle.seekToEndOfFile()
        handle.write(Data((text + "\n").utf8))
        try? handle.close()
    }
}

import CQiyuFFI
import Foundation

// The only entry point for the app-owned database. System notification data
// stays on its separate read-only connection.
enum LocalStorage {
    static let statusChanged = Notification.Name("QiyuStorageStatusChanged")
    private static let statusLock = NSLock()
    private static var failures = Set<String>()
    static var hasFailures: Bool { statusLock.withLock { !failures.isEmpty } }

    static func report(_ kind: String, failed: Bool) {
        let changed = statusLock.withLock {
            failed ? failures.insert(kind).inserted : failures.remove(kind) != nil
        }
        if changed {
            // A settings label can consult the preferences again during refresh.
            DispatchQueue.main.async { NotificationCenter.default.post(name: statusChanged, object: nil) }
        }
    }

    static let isolated: Bool = {
        let env = ProcessInfo.processInfo.environment
        return env["QIYU_VISUAL_DIR"] != nil || env["QIYU_SMOKE"] == "1" ||
            env.contains { $0.key.hasPrefix("QIYU_") && $0.key.hasSuffix("_SMOKE") && $0.value == "1" }
    }()
    static let root: URL = isolated
        ? FileManager.default.temporaryDirectory.appendingPathComponent("qiyu-test-\(UUID().uuidString)")
        : FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support/QiyuNext")
    static let legacyLyrics: URL = {
        if isolated { return root.appendingPathComponent("Lyrics") }
        let base = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask).first
            ?? FileManager.default.temporaryDirectory
        return base.appendingPathComponent("QiyuNext/Lyrics")
    }()

    struct Reply<Value: Decodable>: Decodable {
        let revision: Int64?
        let value: Value?
        let error: String?
    }
    enum Failure: Error {
        case invalid, conflict, busy, unavailable, incompatible, tooLarge, alreadyDone
    }

    struct LegacyMigrationPreview: Decodable {
        let available: Bool
        let alreadyImported: Bool
        let source: String?
        let modifiedAt: Double?
        let settingsCount: Int
        let fields: [String]
    }

    struct LegacyMigrationResult: Decodable {
        let imported: Bool
        let restartRequired: Bool
        let source: String
        let settingsCount: Int
        let fields: [String]
    }

    private static func invoke(_ body: [String: Any], root: URL) throws -> Data {
        guard JSONSerialization.isValidJSONObject(body) else { throw Failure.invalid }
        let data = try JSONSerialization.data(withJSONObject: body)
        let pointer = root.path.withCString { path in
            String(decoding: data, as: UTF8.self).withCString { qiyu_storage_json(path, $0) }
        }
        guard let pointer else { throw Failure.invalid }
        defer { qiyu_string_free(pointer) }
        return Data(bytes: pointer, count: strlen(pointer))
    }

    private static func failure(_ code: String) -> Failure {
        switch code {
        case "conflict": return .conflict
        case "busy": return .busy
        case "unavailable": return .unavailable
        case "incompatible": return .incompatible
        case "tooLarge": return .tooLarge
        case "alreadyDone": return .alreadyDone
        default: return .invalid
        }
    }

    static func request<Value: Decodable>(_ body: [String: Any], root: URL = root) throws -> Reply<Value> {
        let response = try JSONDecoder().decode(Reply<Value>.self, from: invoke(body, root: root))
        if let error = response.error { throw failure(error) }
        return response
    }

    private static func rawRequest(_ body: [String: Any], root: URL = root) throws -> Any {
        let value = try JSONSerialization.jsonObject(with: invoke(body, root: root))
        if let response = value as? [String: Any], let error = response["error"] as? String {
            throw failure(error)
        }
        return value
    }

    static func exportBackupData() throws -> Data {
        let backup = try rawRequest(["op": "exportBackup"])
        return try JSONSerialization.data(
            withJSONObject: backup,
            options: [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
        )
    }

    static func importBackupData(_ data: Data) throws {
        guard data.count <= 16 * 1024 * 1024 else { throw Failure.tooLarge }
        let backup = try JSONSerialization.jsonObject(with: data)
        guard backup is [String: Any] else { throw Failure.invalid }
        _ = try rawRequest(["op": "importBackup", "backup": backup])
    }

    static func previewLegacyMigration(root: URL = root) throws -> LegacyMigrationPreview {
        let value = try rawRequest(["op": "legacyMigrationPreview"], root: root)
        let data = try JSONSerialization.data(withJSONObject: value)
        return try JSONDecoder().decode(LegacyMigrationPreview.self, from: data)
    }

    static func importLegacyMigration(
        source: String,
        root: URL = root
    ) throws -> LegacyMigrationResult {
        let value = try rawRequest(
            ["op": "legacyMigrationImport", "source": source],
            root: root
        )
        let data = try JSONSerialization.data(withJSONObject: value)
        return try JSONDecoder().decode(LegacyMigrationResult.self, from: data)
    }

    static func legacyFile(_ url: URL) throws -> Any? {
        do { return try JSONSerialization.jsonObject(with: Data(contentsOf: url)) }
        catch CocoaError.fileReadNoSuchFile { return nil }
    }

    static func object<T: Encodable>(_ value: T) throws -> Any {
        try JSONSerialization.jsonObject(with: JSONEncoder().encode(value))
    }
}

/// Cache native values between changes. A failed initial read never authorizes
/// a write of defaults over an unreadable document or a broken legacy file.
final class StoredDocument<Value: Codable> {
    private let root: URL
    private let kind: String
    private let lock = NSLock()
    private var revision: Int64?
    private var current: Value

    init(_ kind: String, root: URL = LocalStorage.root, fallback: Value,
         legacy: (() throws -> Any?)? = nil) {
        self.kind = kind
        self.root = root
        current = fallback
        do {
            let load: [String: Any] = ["op": "load", "kind": kind]
            var reply: LocalStorage.Reply<Value> = try LocalStorage.request(load, root: root)
            if reply.revision == 0 {
                let source = legacy ?? { try LocalStorage.legacyFile(root.appendingPathComponent("\(kind).json")) }
                let seed = try source() ?? LocalStorage.object(fallback)
                do {
                    reply = try LocalStorage.request([
                        "op": "save", "kind": kind, "revision": 0, "value": seed
                    ], root: root)
                } catch LocalStorage.Failure.conflict {
                    reply = try LocalStorage.request(load, root: root)
                }
            }
            guard let value = reply.value, let version = reply.revision, version > 0 else {
                throw LocalStorage.Failure.invalid
            }
            current = value
            revision = version
            LocalStorage.report(kind, failed: false)
        } catch {
            LocalStorage.report(kind, failed: true)
            NSLog("Qiyu storage unavailable for %@. Changes will stay in memory.", kind)
        }
    }

    var value: Value { lock.withLock { current } }
    var isPersistent: Bool { lock.withLock { revision != nil } }

    @discardableResult
    func update(_ change: (inout Value) -> Void) -> Bool {
        lock.withLock {
            change(&current)
            guard let revision else { return false }
            do {
                let reply: LocalStorage.Reply<Value> = try LocalStorage.request([
                    "op": "save", "kind": kind, "revision": revision,
                    "value": try LocalStorage.object(current)
                ], root: root)
                guard let next = reply.revision, next > revision else { throw LocalStorage.Failure.invalid }
                self.revision = next
                LocalStorage.report(kind, failed: false)
                return true
            } catch {
                LocalStorage.report(kind, failed: true)
                NSLog("Qiyu storage could not save %@. Changes remain in memory.", kind)
                return false
            }
        }
    }
}

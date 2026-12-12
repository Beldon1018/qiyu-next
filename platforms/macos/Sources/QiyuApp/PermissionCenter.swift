import AppKit
import ApplicationServices
import CQiyuFFI
import EventKit
import Foundation
import SQLite3
import UserNotifications

enum QiyuPermissionKind: String, CaseIterable {
    case accessibility
    case chatNotifications
    case reminderNotifications
    case calendar
    case screenRecording
    case mailCredentials

    var title: String {
        switch self {
        case .accessibility: return L10n.text("Accessibility Access")
        case .chatNotifications: return L10n.text("Chat Notifications")
        case .reminderNotifications: return L10n.text("Reminder Notifications")
        case .calendar: return L10n.text("Calendar Access")
        case .screenRecording: return L10n.text("Screen Recording")
        case .mailCredentials: return L10n.text("Mail Credentials")
        }
    }

    var detail: String {
        switch self {
        case .accessibility:
            return L10n.text(
                "Allows Qiyu to read player controls in Soda Music and similar Accessibility-only apps."
            )
        case .chatNotifications:
            return L10n.text(
                "Reads WeChat, QQ, and WeCom notifications locally. macOS requires Full Disk Access."
            )
        case .reminderNotifications:
            return L10n.text(
                "Shows local focus, task, water, and standing reminders."
            )
        case .calendar:
            return L10n.text(
                "Reads upcoming events for the Today module."
            )
        case .screenRecording:
            return L10n.text(
                "Uses a window-only capture for Soda Music artwork. Qiyu never captures the full screen."
            )
        case .mailCredentials:
            return L10n.text(
                "Stores an IMAP password in Keychain. Mail bodies and credentials are never included in backups."
            )
        }
    }

    var attemptDisambiguatesDenial: Bool {
        self == .accessibility || self == .screenRecording
    }
}

enum QiyuPermissionStatus: UInt32 {
    case notDetermined = 0
    case authorized = 1
    case denied = 2
    case restricted = 3

    var title: String {
        switch self {
        case .notDetermined: return L10n.text("Not requested")
        case .authorized: return L10n.text("Enabled")
        case .denied: return L10n.text("Denied")
        case .restricted: return L10n.text("Restricted")
        }
    }

    var color: NSColor {
        switch self {
        case .authorized: return .systemGreen
        case .denied: return .systemOrange
        case .restricted: return .secondaryLabelColor
        case .notDetermined: return .secondaryLabelColor
        }
    }
}

enum QiyuPermissionAction: UInt32 {
    case none = 0
    case request = 1
    case openSettings = 2
}

struct QiyuPermissionRow {
    let kind: QiyuPermissionKind
    let status: QiyuPermissionStatus
    let requestAttempted: Bool
    let canRequest: Bool
    let action: QiyuPermissionAction
}

protocol QiyuPermissionProbe: AnyObject {
    func status(for kind: QiyuPermissionKind, completion: @escaping (QiyuPermissionStatus) -> Void)
    func canRequest(_ kind: QiyuPermissionKind) -> Bool
    func request(_ kind: QiyuPermissionKind, completion: @escaping (QiyuPermissionStatus) -> Void)
    func openSettings(_ kind: QiyuPermissionKind)
}

protocol QiyuPermissionAttemptStore: AnyObject {
    func wasAttempted(_ kind: QiyuPermissionKind) -> Bool
    func markAttempted(_ kind: QiyuPermissionKind)
}

final class QiyuUserDefaultsPermissionAttemptStore: QiyuPermissionAttemptStore {
    private let defaults: UserDefaults

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
    }

    func wasAttempted(_ kind: QiyuPermissionKind) -> Bool {
        defaults.bool(forKey: "qiyu.permission.attempt.\(kind.rawValue)")
    }

    func markAttempted(_ kind: QiyuPermissionKind) {
        defaults.set(true, forKey: "qiyu.permission.attempt.\(kind.rawValue)")
    }
}

final class QiyuMemoryPermissionAttemptStore: QiyuPermissionAttemptStore {
    private var values = Set<QiyuPermissionKind>()

    func wasAttempted(_ kind: QiyuPermissionKind) -> Bool {
        values.contains(kind)
    }

    func markAttempted(_ kind: QiyuPermissionKind) {
        values.insert(kind)
    }
}

final class QiyuPermissionCenter {
    static let shared = QiyuPermissionCenter(
        probe: QiyuSystemPermissionProbe(),
        attempts: QiyuUserDefaultsPermissionAttemptStore()
    )

    private let probe: QiyuPermissionProbe
    private let attempts: QiyuPermissionAttemptStore

    init(probe: QiyuPermissionProbe, attempts: QiyuPermissionAttemptStore) {
        self.probe = probe
        self.attempts = attempts
    }

    func refresh(completion: @escaping ([QiyuPermissionRow]) -> Void) {
        var rows: [QiyuPermissionRow] = []
        func load(_ index: Int) {
            guard index < QiyuPermissionKind.allCases.count else {
                let finish = { completion(rows) }
                if Thread.isMainThread {
                    finish()
                } else {
                    DispatchQueue.main.async(execute: finish)
                }
                return
            }
            row(for: QiyuPermissionKind.allCases[index]) { row in
                rows.append(row)
                load(index + 1)
            }
        }
        load(0)
    }

    func status(
        for kind: QiyuPermissionKind,
        completion: @escaping (QiyuPermissionStatus) -> Void
    ) {
        row(for: kind) { completion($0.status) }
    }

    /// Never opens System Settings implicitly. It only invokes a prompt when the
    /// shared policy returns `request`, which is reserved for explicit feature use.
    func requestIfNeeded(
        _ kind: QiyuPermissionKind,
        completion: @escaping (QiyuPermissionStatus) -> Void
    ) {
        row(for: kind, userInitiated: true) { [weak self] row in
            guard let self else { return }
            guard row.action == .request else {
                completion(row.status)
                return
            }
            self.perform(kind, completion: completion)
        }
    }

    func perform(
        _ kind: QiyuPermissionKind,
        completion: @escaping (QiyuPermissionStatus) -> Void
    ) {
        guard kind != .mailCredentials else {
            row(for: kind) { completion($0.status) }
            return
        }
        row(for: kind, userInitiated: true) { [weak self] row in
            guard let self else { return }
            switch row.action {
            case .request:
                self.attempts.markAttempted(kind)
                self.probe.request(kind) { [weak self] reported in
                    guard let self else { return }
                    completion(self.effectiveStatus(
                        kind: kind,
                        raw: reported,
                        attempted: true
                    ))
                }
            case .openSettings:
                self.probe.openSettings(kind)
                completion(row.status)
            case .none:
                completion(row.status)
            }
        }
    }

    func openSettings(_ kind: QiyuPermissionKind) {
        guard kind != .mailCredentials else { return }
        attempts.markAttempted(kind)
        probe.openSettings(kind)
    }

    private func row(
        for kind: QiyuPermissionKind,
        userInitiated: Bool = true,
        completion: @escaping (QiyuPermissionRow) -> Void
    ) {
        probe.status(for: kind) { [weak self] raw in
            guard let self else { return }
            let attempted = self.attempts.wasAttempted(kind)
            let status = self.effectiveStatus(kind: kind, raw: raw, attempted: attempted)
            let canRequest = self.probe.canRequest(kind)
            completion(QiyuPermissionRow(
                kind: kind,
                status: status,
                requestAttempted: attempted,
                canRequest: canRequest,
                action: self.sharedAction(
                    status: status,
                    attempted: attempted,
                    canRequest: canRequest,
                    userInitiated: userInitiated
                )
            ))
        }
    }

    private func effectiveStatus(
        kind: QiyuPermissionKind,
        raw: QiyuPermissionStatus,
        attempted: Bool
    ) -> QiyuPermissionStatus {
        if raw == .notDetermined, attempted, kind.attemptDisambiguatesDenial {
            return .denied
        }
        return raw
    }

    private func sharedAction(
        status: QiyuPermissionStatus,
        attempted: Bool,
        canRequest: Bool,
        userInitiated: Bool
    ) -> QiyuPermissionAction {
        QiyuPermissionAction(rawValue: qiyu_permission_action(
            status.rawValue,
            attempted ? 1 : 0,
            canRequest ? 1 : 0,
            userInitiated ? 1 : 0
        )) ?? .none
    }

    static func smokeTest() -> Bool {
        let probe = QiyuMockPermissionProbe()
        let attempts = QiyuMemoryPermissionAttemptStore()
        let center = QiyuPermissionCenter(probe: probe, attempts: attempts)
        var startupAction = QiyuPermissionAction.request
        center.row(for: .accessibility, userInitiated: false) { startupAction = $0.action }
        var explicitAction = QiyuPermissionAction.none
        center.row(for: .accessibility, userInitiated: true) { explicitAction = $0.action }
        guard startupAction == .none, explicitAction == .request else { return false }
        var requested = false
        center.perform(.accessibility) { status in requested = status == .denied }
        guard requested, probe.requestCount == 1 else { return false }
        var opened = false
        center.perform(.accessibility) { _ in opened = probe.openSettingsCount == 1 }
        guard opened else { return false }
        probe.statuses[.calendar] = .restricted
        var restricted = QiyuPermissionAction.request
        center.row(for: .calendar, userInitiated: true) { restricted = $0.action }
        guard restricted == .none else { return false }
        return true
    }
}

private final class QiyuSystemPermissionProbe: QiyuPermissionProbe {
    private static let notificationDatabase = FileManager.default.homeDirectoryForCurrentUser
        .appendingPathComponent("Library/Group Containers/group.com.apple.usernoted/db2/db")

    func status(
        for kind: QiyuPermissionKind,
        completion: @escaping (QiyuPermissionStatus) -> Void
    ) {
        switch kind {
        case .reminderNotifications:
            UNUserNotificationCenter.current().getNotificationSettings { settings in
                let status: QiyuPermissionStatus = switch settings.authorizationStatus {
                case .authorized, .provisional, .ephemeral: .authorized
                case .denied: .denied
                case .notDetermined: .notDetermined
                @unknown default: .restricted
                }
                DispatchQueue.main.async { completion(status) }
            }
        case .accessibility:
            completion(AXIsProcessTrusted() ? .authorized : .notDetermined)
        case .screenRecording:
            completion(CGPreflightScreenCaptureAccess() ? .authorized : .notDetermined)
        case .calendar:
            completion(Self.calendarStatus())
        case .chatNotifications:
            completion(Self.chatNotificationStatus())
        case .mailCredentials:
            completion(Self.mailCredentialStatus())
        }
    }

    func canRequest(_ kind: QiyuPermissionKind) -> Bool {
        switch kind {
        case .accessibility, .reminderNotifications, .calendar, .screenRecording, .mailCredentials:
            return true
        case .chatNotifications:
            return false
        }
    }

    func request(
        _ kind: QiyuPermissionKind,
        completion: @escaping (QiyuPermissionStatus) -> Void
    ) {
        switch kind {
        case .accessibility:
            let key = kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String
            let trusted = AXIsProcessTrustedWithOptions([key: true] as CFDictionary)
            completion(trusted ? .authorized : .denied)
        case .screenRecording:
            completion(CGRequestScreenCaptureAccess() ? .authorized : .denied)
        case .calendar:
            let store = EKEventStore()
            let finish: (Bool, Error?) -> Void = { granted, _ in
                DispatchQueue.main.async { completion(granted ? .authorized : .denied) }
            }
            if #available(macOS 14.0, *) {
                store.requestFullAccessToEvents(completion: finish)
            } else {
                store.requestAccess(to: .event, completion: finish)
            }
        case .reminderNotifications:
            UNUserNotificationCenter.current().requestAuthorization(
                options: [.alert, .sound]
            ) { granted, _ in
                DispatchQueue.main.async {
                    completion(granted ? .authorized : .denied)
                }
            }
        case .chatNotifications, .mailCredentials:
            completion(.denied)
        }
    }

    func openSettings(_ kind: QiyuPermissionKind) {
        let value: String
        switch kind {
        case .accessibility:
            value = "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility"
        case .chatNotifications:
            value = "x-apple.systempreferences:com.apple.preference.security?Privacy_AllFiles"
        case .reminderNotifications:
            value = "x-apple.systempreferences:com.apple.preference.notifications"
        case .calendar:
            value = "x-apple.systempreferences:com.apple.preference.security?Privacy_Calendars"
        case .screenRecording:
            value = "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture"
        case .mailCredentials:
            return
        }
        guard let url = URL(string: value) else { return }
        NSWorkspace.shared.open(url)
    }

    fileprivate static func calendarStatus() -> QiyuPermissionStatus {
        let status = EKEventStore.authorizationStatus(for: .event)
        if #available(macOS 14.0, *) {
            switch status {
            case .fullAccess: return .authorized
            case .denied: return .denied
            case .restricted: return .restricted
            case .notDetermined: return .notDetermined
            default: return .denied
            }
        }
        switch status {
        case .authorized: return .authorized
        case .denied: return .denied
        case .restricted: return .restricted
        case .notDetermined: return .notDetermined
        default: return .denied
        }
    }

    fileprivate static func chatNotificationStatus() -> QiyuPermissionStatus {
        let path = notificationDatabase.path
        guard FileManager.default.fileExists(atPath: path) else { return .notDetermined }
        var database: OpaquePointer?
        guard sqlite3_open_v2(path, &database, SQLITE_OPEN_READONLY, nil) == SQLITE_OK,
              let database else {
            if let database { sqlite3_close(database) }
            return .denied
        }
        defer { sqlite3_close(database) }
        var statement: OpaquePointer?
        guard sqlite3_prepare_v2(database, "SELECT 1 FROM record LIMIT 1", -1, &statement, nil) == SQLITE_OK,
              statement != nil else {
            if let statement { sqlite3_finalize(statement) }
            return .denied
        }
        sqlite3_finalize(statement)
        return .authorized
    }

    fileprivate static func mailCredentialStatus() -> QiyuPermissionStatus {
        let account = QiyuSettingsStore.mailAccount
        guard account.isConfigured else { return .notDetermined }
        return MailCredentialStore.loadPassword(account: account.credentialAccount) == nil
            ? .denied : .authorized
    }
}

final class QiyuMockPermissionProbe: QiyuPermissionProbe {
    var statuses: [QiyuPermissionKind: QiyuPermissionStatus] = [:]
    var requestCount = 0
    var openSettingsCount = 0

    func status(
        for kind: QiyuPermissionKind,
        completion: @escaping (QiyuPermissionStatus) -> Void
    ) {
        completion(statuses[kind] ?? .notDetermined)
    }

    func canRequest(_ kind: QiyuPermissionKind) -> Bool {
        kind != .chatNotifications
    }

    func request(
        _ kind: QiyuPermissionKind,
        completion: @escaping (QiyuPermissionStatus) -> Void
    ) {
        requestCount += 1
        statuses[kind] = .denied
        completion(.denied)
    }

    func openSettings(_ kind: QiyuPermissionKind) {
        openSettingsCount += 1
    }
}

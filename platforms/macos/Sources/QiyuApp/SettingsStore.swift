import Foundation

enum QiyuReduceMotionMode: String, CaseIterable {
    case automatic
    case on
    case off

    var title: String {
        switch self {
        case .automatic: return L10n.text("Follow System")
        case .on: return L10n.text("Always Reduce")
        case .off: return L10n.text("Always Animate")
        }
    }
}

enum QiyuSettingsStore {
    // Missing fields are filled by the shared settings model on first import.
    struct Settings: Codable {
        var dock: String?
        var scale: Double?
        var frameRateLimit: Int?
        var notch: Bool?
        var minimalNotch: Bool?
        struct Placement: Codable {
            var display: String
            var floating: Bool
            var x: Double
            var y: Double
        }
        var placement: Placement?
        var reduceMotion: String?
        var mascot: String?
        var language: String?
        var onboardingCompleted: Bool?
        var notificationPreview: String?
        var notificationDnd: Bool?
        var notificationEnabled: Bool?
        var weatherCity: String?
        var calendarEnabled: Bool?
        var waterRemindersEnabled: Bool?
        var standRemindersEnabled: Bool?
        var moduleOrder: [String]?
        var moduleEnabled: [String]?
        var mailHost: String?
        var mailPort: UInt16?
        var mailUsername: String?
        var mailMailbox: String?
    }

    static func legacySettings(_ defaults: UserDefaults) -> [String: Any] {
        var result: [String: Any] = [:]
        for field in ["dock", "scale", "reduceMotion", "mascot", "language", "notificationPreview",
                      "notificationDnd", "notificationEnabled", "weatherCity", "calendarEnabled",
                      "moduleOrder", "moduleEnabled", "mailHost", "mailPort", "mailUsername", "mailMailbox"] {
            result[field] = defaults.object(forKey: "qiyu.settings.\(field)")
        }
        result["onboardingCompleted"] = defaults.object(forKey: "qiyu.onboarding.completed")
        result["waterRemindersEnabled"] = defaults.object(forKey: "qiyu.settings.waterReminders")
        result["standRemindersEnabled"] = defaults.object(forKey: "qiyu.settings.standReminders")
        return result
    }

    private static let store = StoredDocument("settings", fallback: Settings()) {
        LocalStorage.isolated ? nil : legacySettings(.standard)
    }

    static var dock: QiyuDock {
        get {
            switch store.value.dock?.lowercased() {
            case "bottom": return .bottom
            case "left": return .left
            case "right": return .right
            default: return .top
            }
        }
        set {
            let raw = switch newValue {
            case .top: "top"
            case .bottom: "bottom"
            case .left: "left"
            case .right: "right"
            }
            store.update { $0.dock = raw }
        }
    }

    static var scale: CGFloat {
        get { CGFloat(store.value.scale ?? 1) }
        set { store.update { $0.scale = min(1.4, max(0.8, Double(newValue))) } }
    }

    static var reduceMotionMode: QiyuReduceMotionMode {
        get { QiyuReduceMotionMode(rawValue: store.value.reduceMotion ?? "") ?? .automatic }
        set { store.update { $0.reduceMotion = newValue.rawValue } }
    }

    static var mascot: QiyuMascotPreference {
        get { QiyuMascotPreference(rawValue: store.value.mascot ?? "") ?? .adaptive }
        set { store.update { $0.mascot = newValue.rawValue } }
    }

    static var language: QiyuLanguageMode {
        get { QiyuLanguageMode(rawValue: store.value.language ?? "") ?? .system }
        set { store.update { $0.language = newValue.rawValue } }
    }

    static var onboardingCompleted: Bool {
        get { store.value.onboardingCompleted ?? false }
        set { store.update { $0.onboardingCompleted = newValue } }
    }

    static var notificationSettings: QiyuNotificationSettings {
        get {
            let value = store.value
            return QiyuNotificationSettings(
                enabled: value.notificationEnabled ?? false,
                previewMode: QiyuNotificationPreviewMode(rawValue: value.notificationPreview ?? "") ?? .full,
                doNotDisturb: value.notificationDnd ?? false
            )
        }
        set {
            store.update {
                $0.notificationEnabled = newValue.enabled
                $0.notificationPreview = newValue.previewMode.rawValue
                $0.notificationDnd = newValue.doNotDisturb
            }
        }
    }

    static var weatherCity: String {
        get { store.value.weatherCity ?? "上海" }
        set {
            let value = newValue.trimmingCharacters(in: .whitespacesAndNewlines)
            store.update { $0.weatherCity = value.isEmpty ? "上海" : value }
        }
    }

    static var calendarEnabled: Bool {
        get { store.value.calendarEnabled ?? false }
        set { store.update { $0.calendarEnabled = newValue } }
    }

    static var waterRemindersEnabled: Bool {
        get { store.value.waterRemindersEnabled ?? false }
        set { store.update { $0.waterRemindersEnabled = newValue } }
    }

    static var standRemindersEnabled: Bool {
        get { store.value.standRemindersEnabled ?? false }
        set { store.update { $0.standRemindersEnabled = newValue } }
    }

    static var mailAccount: QiyuMailAccountSettings {
        get {
            let value = store.value
            return QiyuMailAccountSettings(
                host: value.mailHost ?? "", port: value.mailPort ?? 993,
                username: value.mailUsername ?? "", mailbox: value.mailMailbox ?? "INBOX"
            )
        }
        set {
            store.update {
                $0.mailHost = newValue.host
                $0.mailPort = newValue.port
                $0.mailUsername = newValue.username
                $0.mailMailbox = newValue.mailbox
            }
        }
    }

    static var modulePreferences: QiyuModulePreferences {
        get {
            let defaults = store.value
            let order = defaults.moduleOrder ?? []
            let enabled = Set(defaults.moduleEnabled ?? [])
            let defaultPreferences = QiyuModulePreferences.standard
            let base: QiyuModulePreferences
            if order.isEmpty && enabled.isEmpty {
                base = defaultPreferences
            } else {
                var modules: [QiyuModulePreference] = []
                for key in order {
                    guard let module = QiyuModule(key: key) else { continue }
                    modules.append(QiyuModulePreference(
                        module: module,
                        enabled: enabled.contains(key)
                    ))
                }
                for module in QiyuModule.allCases
                where !modules.contains(where: { $0.module == module }) {
                    modules.append(QiyuModulePreference(
                        module: module,
                        enabled: module != .shelf && module != .mail
                    ))
                }
                base = QiyuModulePreferences(modules: modules).normalized()
            }
            return QiyuModulePreferences.environmentConfiguration(base: base)
        }
        set {
            let value = newValue.normalized()
            store.update {
                $0.moduleOrder = value.modules.map(\.module.key)
                $0.moduleEnabled = value.modules.filter(\.enabled).map(\.module.key)
            }
        }
    }

    static func smokeTest() -> Bool {
        guard LocalStorage.isolated else { return false }
        let originalDock = dock
        let originalScale = scale
        let originalMotion = reduceMotionMode
        let originalMascot = mascot
        let originalLanguage = language
        let originalOnboarding = onboardingCompleted
        let originalNotification = notificationSettings
        let originalWeatherCity = weatherCity
        let originalCalendar = calendarEnabled
        let originalWater = waterRemindersEnabled
        let originalStand = standRemindersEnabled
        let originalModules = modulePreferences
        let originalMailAccount = mailAccount
        defer {
            dock = originalDock
            scale = originalScale
            reduceMotionMode = originalMotion
            mascot = originalMascot
            language = originalLanguage
            onboardingCompleted = originalOnboarding
            notificationSettings = originalNotification
            weatherCity = originalWeatherCity
            calendarEnabled = originalCalendar
            waterRemindersEnabled = originalWater
            standRemindersEnabled = originalStand
            modulePreferences = originalModules
            mailAccount = originalMailAccount
        }
        dock = .left
        scale = 1.2
        reduceMotionMode = .on
        mascot = .focus
        language = .simplifiedChinese
        onboardingCompleted = true
        notificationSettings = QiyuNotificationSettings(
            enabled: true,
            previewMode: .titleOnly,
            doNotDisturb: true
        )
        weatherCity = "上海"
        calendarEnabled = true
        waterRemindersEnabled = true
        standRemindersEnabled = true
        var modules = QiyuModulePreferences.standard
        modules.move(.shelf, by: -4)
        modules.setEnabled(true, for: .shelf)
        modules.setEnabled(false, for: .today)
        modulePreferences = modules
        let storedModules = modulePreferences
        mailAccount = QiyuMailAccountSettings(
            host: "imap.example.com",
            port: 993,
            username: "me@example.com",
            mailbox: "INBOX"
        )
        let restored = StoredDocument("settings", fallback: Settings()).value
        return restored.dock == "left" && restored.calendarEnabled == true &&
            restored.mailUsername == "me@example.com" && dock == .left && abs(scale - 1.2) < 0.0001 &&
            reduceMotionMode == .on && mascot == .focus &&
            language == .simplifiedChinese && onboardingCompleted &&
            notificationSettings.enabled &&
            notificationSettings.previewMode == .titleOnly &&
            notificationSettings.doNotDisturb &&
            weatherCity == "上海" && calendarEnabled &&
            waterRemindersEnabled && standRemindersEnabled &&
            storedModules.visibleModules.first == .shelf &&
            storedModules.visibleModules.contains(.shelf) &&
            !storedModules.isEnabled(.today) &&
            mailAccount.host == "imap.example.com" &&
            mailAccount.username == "me@example.com"
    }
}

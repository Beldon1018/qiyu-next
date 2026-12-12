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
    private static let dockKey = "qiyu.settings.dock"
    private static let scaleKey = "qiyu.settings.scale"
    private static let reduceMotionKey = "qiyu.settings.reduceMotion"
    private static let mascotKey = "qiyu.settings.mascot"
    private static let languageKey = "qiyu.settings.language"
    private static let onboardingKey = "qiyu.onboarding.completed"
    private static let notificationPreviewKey = "qiyu.settings.notificationPreview"
    private static let notificationDndKey = "qiyu.settings.notificationDnd"
    private static let notificationEnabledKey = "qiyu.settings.notificationEnabled"

    static var dock: QiyuDock {
        get {
            let raw = UserDefaults.standard.string(forKey: dockKey)?.lowercased() ?? "top"
            switch raw {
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
            UserDefaults.standard.set(raw, forKey: dockKey)
        }
    }

    static var scale: CGFloat {
        get {
            let stored = UserDefaults.standard.object(forKey: scaleKey) as? Double ?? 1.0
            return CGFloat(min(1.4, max(0.8, stored)))
        }
        set {
            UserDefaults.standard.set(
                min(1.4, max(0.8, Double(newValue))),
                forKey: scaleKey
            )
        }
    }

    static var reduceMotionMode: QiyuReduceMotionMode {
        get {
            guard let raw = UserDefaults.standard.string(forKey: reduceMotionKey),
                  let mode = QiyuReduceMotionMode(rawValue: raw) else {
                return .automatic
            }
            return mode
        }
        set { UserDefaults.standard.set(newValue.rawValue, forKey: reduceMotionKey) }
    }

    static var mascot: QiyuMascotPreference {
        get {
            guard let raw = UserDefaults.standard.string(forKey: mascotKey),
                  let preference = QiyuMascotPreference(rawValue: raw) else {
                return .adaptive
            }
            return preference
        }
        set { UserDefaults.standard.set(newValue.rawValue, forKey: mascotKey) }
    }

    static var language: QiyuLanguageMode {
        get {
            guard let raw = UserDefaults.standard.string(forKey: languageKey),
                  let mode = QiyuLanguageMode(rawValue: raw) else {
                return .system
            }
            return mode
        }
        set { UserDefaults.standard.set(newValue.rawValue, forKey: languageKey) }
    }

    static var onboardingCompleted: Bool {
        get { UserDefaults.standard.bool(forKey: onboardingKey) }
        set { UserDefaults.standard.set(newValue, forKey: onboardingKey) }
    }

    static var notificationSettings: QiyuNotificationSettings {
        get {
            let preview = QiyuNotificationPreviewMode(
                rawValue: UserDefaults.standard.string(forKey: notificationPreviewKey) ?? ""
            ) ?? .full
            return QiyuNotificationSettings(
                enabled: UserDefaults.standard.object(forKey: notificationEnabledKey) == nil
                    ? false
                    : UserDefaults.standard.bool(forKey: notificationEnabledKey),
                previewMode: preview,
                doNotDisturb: UserDefaults.standard.bool(forKey: notificationDndKey)
            )
        }
        set {
            UserDefaults.standard.set(newValue.enabled, forKey: notificationEnabledKey)
            UserDefaults.standard.set(newValue.previewMode.rawValue, forKey: notificationPreviewKey)
            UserDefaults.standard.set(newValue.doNotDisturb, forKey: notificationDndKey)
        }
    }

    static func smokeTest() -> Bool {
        let originalDock = dock
        let originalScale = scale
        let originalMotion = reduceMotionMode
        let originalMascot = mascot
        let originalLanguage = language
        let originalOnboarding = onboardingCompleted
        let originalNotification = notificationSettings
        defer {
            dock = originalDock
            scale = originalScale
            reduceMotionMode = originalMotion
            mascot = originalMascot
            language = originalLanguage
            onboardingCompleted = originalOnboarding
            notificationSettings = originalNotification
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
        return dock == .left && abs(scale - 1.2) < 0.0001 &&
            reduceMotionMode == .on && mascot == .focus &&
            language == .simplifiedChinese && onboardingCompleted &&
            notificationSettings.enabled &&
            notificationSettings.previewMode == .titleOnly &&
            notificationSettings.doNotDisturb
    }
}

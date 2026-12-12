import Foundation

enum QiyuReduceMotionMode: String, CaseIterable {
    case automatic
    case on
    case off

    var title: String {
        switch self {
        case .automatic: return "Follow System"
        case .on: return "Always Reduce"
        case .off: return "Always Animate"
        }
    }
}

enum QiyuSettingsStore {
    private static let dockKey = "qiyu.settings.dock"
    private static let scaleKey = "qiyu.settings.scale"
    private static let reduceMotionKey = "qiyu.settings.reduceMotion"
    private static let mascotKey = "qiyu.settings.mascot"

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
        set { UserDefaults.standard.set(newValue.title.lowercased(), forKey: dockKey) }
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

    static func smokeTest() -> Bool {
        let originalDock = dock
        let originalScale = scale
        let originalMotion = reduceMotionMode
        let originalMascot = mascot
        defer {
            dock = originalDock
            scale = originalScale
            reduceMotionMode = originalMotion
            mascot = originalMascot
        }
        dock = .left
        scale = 1.2
        reduceMotionMode = .on
        mascot = .focus
        return dock == .left && abs(scale - 1.2) < 0.0001 &&
            reduceMotionMode == .on && mascot == .focus
    }
}

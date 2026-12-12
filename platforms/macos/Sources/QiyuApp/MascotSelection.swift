import Foundation

enum QiyuMascotExpression: UInt32, CaseIterable {
    case idle = 0
    case happy = 1
    case curious = 2
    case sleepy = 3
    case alert = 4
    case focus = 5

    static var environmentOverride: QiyuMascotExpression? {
        guard let raw = ProcessInfo.processInfo.environment["QIYU_MASCOT"]?.lowercased() else {
            return nil
        }
        switch raw {
        case "idle": return .idle
        case "happy": return .happy
        case "curious": return .curious
        case "sleepy": return .sleepy
        case "alert": return .alert
        case "focus": return .focus
        default: return nil
        }
    }

    var title: String {
        switch self {
        case .idle: return "Idle"
        case .happy: return "Happy"
        case .curious: return "Curious"
        case .sleepy: return "Sleepy"
        case .alert: return "Alert"
        case .focus: return "Focus"
        }
    }
}

enum QiyuMascotPreference: String, CaseIterable {
    case adaptive
    case idle
    case happy
    case curious
    case sleepy
    case alert
    case focus

    var title: String {
        self == .adaptive ? "Adaptive" : expression?.title ?? "Adaptive"
    }

    var expression: QiyuMascotExpression? {
        switch self {
        case .adaptive: return nil
        case .idle: return .idle
        case .happy: return .happy
        case .curious: return .curious
        case .sleepy: return .sleepy
        case .alert: return .alert
        case .focus: return .focus
        }
    }
}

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
}

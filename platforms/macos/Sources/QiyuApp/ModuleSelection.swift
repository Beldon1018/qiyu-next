import Foundation

enum QiyuModule: UInt32, CaseIterable {
    case music = 0
    case focus = 1
    case tasks = 2
    case today = 3

    var title: String {
        switch self {
        case .music: return L10n.text("Music")
        case .focus: return L10n.text("Focus")
        case .tasks: return L10n.text("Tasks")
        case .today: return L10n.text("Today")
        }
    }

    static var environmentOverride: QiyuModule {
        guard let raw = ProcessInfo.processInfo.environment["QIYU_MODULE"]?.lowercased() else {
            return .music
        }
        switch raw {
        case "focus": return .focus
        case "tasks": return .tasks
        case "today": return .today
        default: return .music
        }
    }

    func next(forward: Bool = true) -> QiyuModule {
        let all = Self.allCases
        guard let index = all.firstIndex(of: self) else { return .music }
        let offset = forward ? 1 : all.count - 1
        return all[(index + offset) % all.count]
    }
}

import Foundation

extension QiyuTheme {
    static func fromEnvironment() -> QiyuTheme {
        let value = ProcessInfo.processInfo.environment["QIYU_THEME"]?
            .trimmingCharacters(in: .whitespacesAndNewlines)
            .lowercased()
        return QiyuTheme(rawValue: value ?? "") ?? .graphite
    }
}

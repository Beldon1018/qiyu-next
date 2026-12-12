import AppKit
import Foundation

enum QiyuThemeRole: String, CaseIterable {
    case surface
    case surfaceRaised = "surface.raised"
    case rim
    case textPrimary = "text.primary"
    case textSecondary = "text.secondary"
    case accent
    case success
    case warning
    case danger

    var label: String {
        switch self {
        case .surface: return L10n.text("Surface")
        case .surfaceRaised: return L10n.text("Raised Surface")
        case .rim: return L10n.text("Rim")
        case .textPrimary: return L10n.text("Primary Text")
        case .textSecondary: return L10n.text("Secondary Text")
        case .accent: return L10n.text("Accent")
        case .success: return L10n.text("Success")
        case .warning: return L10n.text("Warning")
        case .danger: return L10n.text("Danger")
        }
    }
}

struct QiyuThemeDefinition: Codable, Equatable {
    var name: String
    var colors: [String: String]

    func color(_ role: QiyuThemeRole) -> String {
        colors[role.rawValue] ?? "#000000"
    }
}

struct QiyuActiveTheme {
    let id: String
    let name: String
    let palette: QiyuPalette
    let definition: QiyuThemeDefinition?
    let isCustom: Bool

    var editorDefinition: QiyuThemeDefinition {
        definition ?? QiyuThemeDefinition(name: name, colors: palette.themeHexColors)
    }
}

enum QiyuThemeStore {
    struct Selection: Codable {
        var selected = QiyuTokens.defaultTheme.rawValue
        var custom: QiyuThemeDefinition?
    }

    static func legacyTheme(_ defaults: UserDefaults) throws -> Any {
        var selection = Selection()
        selection.selected = defaults.string(forKey: "qiyu.theme.selected") ?? selection.selected
        if let data = defaults.data(forKey: "qiyu.theme.custom") {
            selection.custom = try JSONDecoder().decode(QiyuThemeDefinition.self, from: data)
        }
        return try LocalStorage.object(selection)
    }

    private static let store = StoredDocument("theme", fallback: Selection()) {
        LocalStorage.isolated ? nil : try legacyTheme(.standard)
    }

    static let builtInThemes: [QiyuActiveTheme] = QiyuTheme.allCases.map { theme in
        QiyuActiveTheme(
            id: theme.rawValue,
            name: theme.rawValue.capitalized,
            palette: QiyuTokens.palette(theme),
            definition: nil,
            isCustom: false
        )
    }

    static func initialTheme() -> QiyuActiveTheme {
        if let requested = ProcessInfo.processInfo.environment["QIYU_THEME"]?.lowercased(),
           let builtIn = builtInThemes.first(where: { $0.id == requested }) {
            return builtIn
        }
        let selected = store.value.selected
        if selected == "custom", let custom = customTheme() {
            return custom
        }
        return builtInThemes.first(where: { $0.id == selected }) ?? builtInThemes[0]
    }

    static func customTheme() -> QiyuActiveTheme? {
        guard let definition = store.value.custom,
              ThemeBridge.validate(definition)?.valid == true,
              let palette = QiyuPalette(definition: definition) else {
            return nil
        }
        return QiyuActiveTheme(
            id: "custom",
            name: definition.name,
            palette: palette,
            definition: definition,
            isCustom: true
        )
    }

    static func saveCustom(name: String, colors: [String: String]) -> QiyuActiveTheme? {
        let definition = QiyuThemeDefinition(name: name, colors: colors)
        guard let palette = QiyuPalette(definition: definition) else { return nil }
        store.update { $0 = Selection(selected: "custom", custom: definition) }
        return QiyuActiveTheme(
            id: "custom",
            name: definition.name,
            palette: palette,
            definition: definition,
            isCustom: true
        )
    }

    static func select(_ theme: QiyuActiveTheme) {
        store.update { $0.selected = theme.isCustom ? "custom" : theme.id }
    }
}

extension QiyuPalette {
    init?(definition: QiyuThemeDefinition) {
        guard let surface = NSColor(hex: definition.color(.surface)),
              let surfaceRaised = NSColor(hex: definition.color(.surfaceRaised)),
              let rim = NSColor(hex: definition.color(.rim)),
              let textPrimary = NSColor(hex: definition.color(.textPrimary)),
              let textSecondary = NSColor(hex: definition.color(.textSecondary)),
              let accent = NSColor(hex: definition.color(.accent)),
              let success = NSColor(hex: definition.color(.success)),
              let warning = NSColor(hex: definition.color(.warning)),
              let danger = NSColor(hex: definition.color(.danger)) else {
            return nil
        }
        self.init(
            surface: surface,
            surfaceRaised: surfaceRaised,
            rim: rim,
            textPrimary: textPrimary,
            textSecondary: textSecondary,
            accent: accent,
            success: success,
            warning: warning,
            danger: danger
        )
    }

    var themeHexColors: [String: String] {
        [
            QiyuThemeRole.surface.rawValue: surface.hexString,
            QiyuThemeRole.surfaceRaised.rawValue: surfaceRaised.hexString,
            QiyuThemeRole.rim.rawValue: rim.hexString,
            QiyuThemeRole.textPrimary.rawValue: textPrimary.hexString,
            QiyuThemeRole.textSecondary.rawValue: textSecondary.hexString,
            QiyuThemeRole.accent.rawValue: accent.hexString,
            QiyuThemeRole.success.rawValue: success.hexString,
            QiyuThemeRole.warning.rawValue: warning.hexString,
            QiyuThemeRole.danger.rawValue: danger.hexString,
        ]
    }

    func color(_ role: String) -> NSColor {
        switch role {
        case "surface": return surface
        case "surface.raised": return surfaceRaised
        case "rim": return rim
        case "text.primary": return textPrimary
        case "text.secondary": return textSecondary
        case "accent": return accent
        case "success": return success
        case "warning": return warning
        case "danger": return danger
        default: return textSecondary
        }
    }
}

extension QiyuActiveTheme {
    func color(_ role: String) -> NSColor { palette.color(role) }
}

extension NSColor {
    convenience init?(hex: String) {
        let value = hex.trimmingCharacters(in: .whitespacesAndNewlines).uppercased()
        guard value.count == 7, value.first == "#" else { return nil }
        let raw = String(value.dropFirst())
        guard let rgb = UInt64(raw, radix: 16) else { return nil }
        self.init(
            srgbRed: CGFloat((rgb >> 16) & 0xFF) / 255.0,
            green: CGFloat((rgb >> 8) & 0xFF) / 255.0,
            blue: CGFloat(rgb & 0xFF) / 255.0,
            alpha: 1.0
        )
    }

    var hexString: String {
        guard let rgb = usingColorSpace(.sRGB) else { return "#000000" }
        return String(
            format: "#%02X%02X%02X",
            Int(round(rgb.redComponent * 255.0)),
            Int(round(rgb.greenComponent * 255.0)),
            Int(round(rgb.blueComponent * 255.0))
        )
    }
}

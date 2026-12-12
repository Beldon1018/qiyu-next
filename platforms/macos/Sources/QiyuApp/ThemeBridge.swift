import CQiyuFFI
import Foundation

struct QiyuThemeValidation: Decodable {
    let valid: Bool
    let errors: [String]
    let warnings: [String]
}

enum ThemeBridge {
    static func validate(_ definition: QiyuThemeDefinition) -> QiyuThemeValidation? {
        guard let data = try? JSONEncoder().encode(definition),
              let json = String(data: data, encoding: .utf8) else {
            return nil
        }
        guard let raw = json.withCString({ qiyu_theme_validate_json($0) }) else {
            return nil
        }
        defer { qiyu_string_free(raw) }
        return try? JSONDecoder().decode(
            QiyuThemeValidation.self,
            from: Data(String(cString: raw).utf8)
        )
    }
}

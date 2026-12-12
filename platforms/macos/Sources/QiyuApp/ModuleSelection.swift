import Foundation

enum QiyuModule: UInt32, CaseIterable, Codable {
    case music = 0
    case focus = 1
    case tasks = 2
    case today = 3
    case shelf = 4
    case mail = 5

    var key: String {
        switch self {
        case .music: return "music"
        case .focus: return "focus"
        case .tasks: return "tasks"
        case .today: return "today"
        case .shelf: return "shelf"
        case .mail: return "mail"
        }
    }

    init?(key: String) {
        guard let module = Self.allCases.first(where: { $0.key == key.lowercased() }) else {
            return nil
        }
        self = module
    }

    var title: String {
        switch self {
        case .music: return L10n.text("Music")
        case .focus: return L10n.text("Focus")
        case .tasks: return L10n.text("Tasks")
        case .today: return L10n.text("Today")
        case .shelf: return L10n.text("Shelf")
        case .mail: return L10n.text("Mail")
        }
    }

    static var environmentOverride: QiyuModule? {
        guard let raw = ProcessInfo.processInfo.environment["QIYU_MODULE"]?.lowercased() else {
            return nil
        }
        return QiyuModule(key: raw)
    }

    func next(in modules: [QiyuModule], forward: Bool = true) -> QiyuModule {
        let visible = modules.isEmpty ? [.music] : modules
        guard let index = visible.firstIndex(of: self) else { return visible[0] }
        let offset = forward ? 1 : visible.count - 1
        return visible[(index + offset) % visible.count]
    }

    init(from decoder: Decoder) throws {
        let key = try decoder.singleValueContainer().decode(String.self)
        guard let module = QiyuModule(key: key) else {
            throw DecodingError.dataCorrupted(
                .init(codingPath: decoder.codingPath, debugDescription: "Unknown module \(key)")
            )
        }
        self = module
    }

    func encode(to encoder: Encoder) throws {
        var container = encoder.singleValueContainer()
        try container.encode(key)
    }
}

struct QiyuModulePreference: Codable, Equatable {
    var module: QiyuModule
    var enabled: Bool
}

struct QiyuModulePreferences: Codable, Equatable {
    var modules: [QiyuModulePreference]

    static var standard: QiyuModulePreferences {
        QiyuModulePreferences(
            modules: QiyuModule.allCases.map {
                QiyuModulePreference(
                    module: $0,
                    enabled: $0 != .shelf && $0 != .mail
                )
            }
        )
    }

    var jsonString: String? {
        guard let data = try? JSONEncoder().encode(normalized()) else { return nil }
        return String(data: data, encoding: .utf8)
    }

    var visibleModules: [QiyuModule] {
        let result = normalized().modules.filter(\.enabled).map(\.module)
        return result.isEmpty ? [.music] : result
    }

    func isEnabled(_ module: QiyuModule) -> Bool {
        normalized().modules.first(where: { $0.module == module })?.enabled == true
    }

    func selectedModule(_ requested: QiyuModule) -> QiyuModule {
        visibleModules.contains(requested) ? requested : visibleModules[0]
    }

    mutating func setEnabled(_ enabled: Bool, for module: QiyuModule) {
        var value = normalized()
        guard let index = value.modules.firstIndex(where: { $0.module == module }) else { return }
        value.modules[index].enabled = enabled
        self = value.normalized()
    }

    mutating func move(_ module: QiyuModule, by offset: Int) {
        var value = normalized()
        guard let index = value.modules.firstIndex(where: { $0.module == module }) else { return }
        let target = min(max(0, index + offset), value.modules.count - 1)
        guard target != index else { return }
        let item = value.modules.remove(at: index)
        value.modules.insert(item, at: target)
        self = value
    }

    func normalized() -> QiyuModulePreferences {
        var values: [QiyuModulePreference] = []
        for preference in modules where !values.contains(where: { $0.module == preference.module }) {
            values.append(preference)
        }
        for module in QiyuModule.allCases where !values.contains(where: { $0.module == module }) {
            values.append(QiyuModulePreference(
                module: module,
                enabled: module != .shelf && module != .mail
            ))
        }
        if values.allSatisfy({ !$0.enabled }) {
            values[0].enabled = true
        }
        return QiyuModulePreferences(modules: values)
    }

    static func environmentConfiguration(base: QiyuModulePreferences) -> QiyuModulePreferences {
        let environment = ProcessInfo.processInfo.environment
        var value = base.normalized()
        if let rawOrder = environment["QIYU_MODULE_ORDER"] {
            let ordered = rawOrder
                .split(separator: ",")
                .compactMap { QiyuModule(key: String($0).trimmingCharacters(in: .whitespaces)) }
            var seen = Set<QiyuModule>()
            let orderedUnique = ordered.filter { seen.insert($0).inserted }
            let remaining = value.modules
                .map(\.module)
                .filter { !orderedUnique.contains($0) }
            value.modules = (orderedUnique + remaining).map { module in
                QiyuModulePreference(
                    module: module,
                    enabled: value.modules.first(where: { $0.module == module })?.enabled ?? true
                )
            }
        }
        if let rawEnabled = environment["QIYU_MODULES"] {
            let enabled = Set(
                rawEnabled
                    .split(separator: ",")
                    .compactMap { QiyuModule(key: String($0).trimmingCharacters(in: .whitespaces)) }
            )
            for index in value.modules.indices {
                value.modules[index].enabled = enabled.contains(value.modules[index].module)
            }
            value = value.normalized()
        }
        return value
    }
}

extension QiyuModule: Hashable {}

import CQiyuFFI
import Foundation

enum QiyuDock: UInt32, CaseIterable {
    case top = 0
    case bottom = 1
    case left = 2
    case right = 3

    static func fromEnvironment() -> QiyuDock {
        let value = ProcessInfo.processInfo.environment["QIYU_DOCK"]?
            .trimmingCharacters(in: .whitespacesAndNewlines)
            .lowercased()
        switch value {
        case "bottom", "1": return .bottom
        case "left", "2": return .left
        case "right", "3": return .right
        default: return .top
        }
    }
}

struct QiyuRect: Decodable {
    let x: Double
    let y: Double
    let width: Double
    let height: Double
}

struct QiyuPanelPlacement: Decodable {
    let dock: String
    let window: QiyuRect
    let island: QiyuRect
}

enum PanelBridge {
    static func placement(
        workX: Double,
        workY: Double,
        workWidth: Double,
        workHeight: Double,
        dock: QiyuDock = .top,
        mode: QiyuMode = .collapsed
    ) -> QiyuPanelPlacement {
        guard let raw = qiyu_panel_json(
            Float(workX),
            Float(workY),
            Float(workWidth),
            Float(workHeight),
            dock.rawValue,
            mode.rawValue
        ) else {
            fatalError("qiyu_panel_json returned null")
        }
        defer { qiyu_string_free(raw) }
        return decode(String(cString: raw), as: QiyuPanelPlacement.self, label: "panel placement")
    }

    static func nearestDock(
        workX: Double,
        workY: Double,
        workWidth: Double,
        workHeight: Double,
        pointerX: Double,
        pointerY: Double,
        current: QiyuDock
    ) -> QiyuDock {
        let value = qiyu_nearest_dock(
            Float(workX),
            Float(workY),
            Float(workWidth),
            Float(workHeight),
            Float(pointerX),
            Float(pointerY),
            current.rawValue
        )
        return QiyuDock(rawValue: value) ?? .top
    }

    static func clampWindow(
        windowX: Double,
        windowY: Double,
        windowWidth: Double,
        windowHeight: Double,
        workX: Double,
        workY: Double,
        workWidth: Double,
        workHeight: Double
    ) -> QiyuRect {
        guard let raw = qiyu_clamp_window_json(
            Float(windowX),
            Float(windowY),
            Float(windowWidth),
            Float(windowHeight),
            Float(workX),
            Float(workY),
            Float(workWidth),
            Float(workHeight)
        ) else {
            fatalError("qiyu_clamp_window_json returned null")
        }
        defer { qiyu_string_free(raw) }
        return decode(String(cString: raw), as: QiyuRect.self, label: "clamped window")
    }

    private static func decode<T: Decodable>(_ json: String, as type: T.Type, label: String) -> T {
        do {
            return try JSONDecoder().decode(type, from: Data(json.utf8))
        } catch {
            fatalError("invalid \(label) from Rust: \(error)")
        }
    }
}

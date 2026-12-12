import CQiyuFFI
import Foundation

enum QiyuScale {
    static var current: CGFloat {
        let raw = ProcessInfo.processInfo.environment["QIYU_SCALE"]
            .flatMap(Double.init) ?? Double(QiyuSettingsStore.scale)
        return CGFloat(min(1.4, max(0.8, raw)))
    }
}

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
        case "top", "0": return .top
        case "bottom", "1": return .bottom
        case "left", "2": return .left
        case "right", "3": return .right
        default: return QiyuSettingsStore.dock
        }
    }

    var title: String {
        switch self {
        case .top: return L10n.text("Top")
        case .bottom: return L10n.text("Bottom")
        case .left: return L10n.text("Left")
        case .right: return L10n.text("Right")
        }
    }
}

struct QiyuOffset: Decodable {
    let x: Double
    let y: Double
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

extension QiyuDock: Decodable {
    init(from decoder: Decoder) throws {
        let value = try decoder.singleValueContainer()
        switch try value.decode(String.self) {
        case "top": self = .top
        case "bottom": self = .bottom
        case "left": self = .left
        case "right": self = .right
        default: throw DecodingError.dataCorruptedError(in: value, debugDescription: "Invalid dock")
        }
    }
}

struct QiyuFloatingPlacement: Decodable {
    let dock: QiyuDock
    let window: QiyuRect
    let shiftX: Double
    let shiftY: Double
}

enum PanelBridge {
    static func floating(work: NSRect, capsule: NSRect, dock: QiyuDock, scale: CGFloat) -> QiyuFloatingPlacement {
        // Use a work-area-relative, top-down coordinate system on every display.
        guard let raw = qiyu_floating_placement_json(
            0, 0, Float(work.width), Float(work.height),
            Float(capsule.minX - work.minX), Float(work.maxY - capsule.maxY),
            dock.rawValue, Float(scale)
        ) else { fatalError("invalid floating placement") }
        defer { qiyu_string_free(raw) }
        return decode(String(cString: raw), as: QiyuFloatingPlacement.self, label: "floating placement")
    }

    static func placement(
        workX: Double,
        workY: Double,
        workWidth: Double,
        workHeight: Double,
        dock: QiyuDock = .top,
        mode: QiyuMode = .collapsed,
        scale: CGFloat = 1.0
    ) -> QiyuPanelPlacement {
        guard let raw = qiyu_panel_scaled_json(
            Float(workX),
            Float(workY),
            Float(workWidth),
            Float(workHeight),
            dock.rawValue,
            mode.rawValue,
            Float(scale)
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
        pointerY: Double
    ) -> QiyuDock? {
        let value = qiyu_nearest_dock_optional(
            Float(workX),
            Float(workY),
            Float(workWidth),
            Float(workHeight),
            Float(pointerX),
            Float(pointerY)
        )
        guard value != UInt32.max else { return nil }
        return QiyuDock(rawValue: value)
    }

    static func oledOffset(seconds: Double) -> QiyuOffset {
        guard let raw = qiyu_oled_offset_json(seconds) else {
            fatalError("qiyu_oled_offset_json returned null")
        }
        defer { qiyu_string_free(raw) }
        return decode(String(cString: raw), as: QiyuOffset.self, label: "OLED offset")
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

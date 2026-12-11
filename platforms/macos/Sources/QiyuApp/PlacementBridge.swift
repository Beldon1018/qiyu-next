import CQiyuFFI
import Foundation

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
        dock: UInt32 = 0,
        mode: QiyuMode = .collapsed
    ) -> QiyuPanelPlacement {
        guard let raw = qiyu_panel_json(
            Float(workX),
            Float(workY),
            Float(workWidth),
            Float(workHeight),
            dock,
            mode.rawValue
        ) else {
            fatalError("qiyu_panel_json returned null")
        }
        defer { qiyu_string_free(raw) }
        let json = String(cString: raw)
        do {
            return try JSONDecoder().decode(QiyuPanelPlacement.self, from: Data(json.utf8))
        } catch {
            fatalError("invalid panel placement from Rust: \(error)")
        }
    }
}

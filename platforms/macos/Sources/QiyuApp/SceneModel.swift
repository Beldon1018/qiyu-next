import Foundation

struct QiyuPageInsets: Decodable, Equatable {
    let top: CGFloat
    let bottom: CGFloat
    static let zero = QiyuPageInsets(top: 0, bottom: 0)

    func interpolated(to end: Self, progress: CGFloat) -> Self {
        Self(top: top + (end.top - top) * progress, bottom: bottom + (end.bottom - bottom) * progress)
    }
}

struct QiyuScene: Decodable {
    let activity: String?
    let pageInsets: QiyuPageInsets?
    let width: Double
    let height: Double
    let mode: String
    let elements: [QiyuElement]
}

struct QiyuElement: Decodable {
    let id: String
    let kind: String
    let role: String
    let x: Double
    let y: Double
    let width: Double
    let height: Double
    let radius: Double
    let opacity: Double
    let strokeWidth: Double
    let text: String?
    let semibold: Bool?
    let musicBar: UInt32?
    let fontSize: Double
    let align: String
    let points: [[Double]]?
    let closed: Bool?
    let shadow: Bool?
    let imageRef: String?
}

enum QiyuMode: UInt32 {
    case collapsed = 0
    case expanded = 1
}

struct QiyuGlance: Encodable, Equatable {
    let time: String
    let date: String
    let title: String
    let playing: Bool
    let artwork: Bool
    let focus: String
    let temperature: String
    let focusPhase: String
    let focusProgress: Double
    let headsetName: String
    let battery: [QiyuBatteryPart]
    let notificationApp: String
    let unread: Int
}

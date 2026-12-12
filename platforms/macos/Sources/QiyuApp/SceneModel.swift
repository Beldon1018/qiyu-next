import Foundation

struct QiyuScene: Decodable {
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
}

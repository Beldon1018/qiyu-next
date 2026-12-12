import AppKit
import ApplicationServices
import Foundation

struct QiyuAxMediaResult {
    let session: QiyuMediaSession
    let artworkURL: URL?
    let artworkRect: CGRect?
    let artworkWindowID: CGWindowID?
    let artworkWindowRect: CGRect?
}

final class SodaAccessibilityAdapter {
    static let bundleIdentifier = "com.soda.music"
    private var lastTreeRefresh = Date.distantPast

    var isAvailable: Bool {
        AXIsProcessTrusted() &&
            !NSRunningApplication.runningApplications(withBundleIdentifier: Self.bundleIdentifier).isEmpty
    }

    func query() -> QiyuAxMediaResult? {
        guard isAvailable,
              let application = NSRunningApplication.runningApplications(
                withBundleIdentifier: Self.bundleIdentifier
              ).first else {
            return nil
        }
        let root = AXUIElementCreateApplication(application.processIdentifier)
        if Date().timeIntervalSince(lastTreeRefresh) > 1.0 {
            AXUIElementSetAttributeValue(
                root,
                "AXManualAccessibility" as CFString,
                kCFBooleanFalse
            )
            usleep(40_000)
            AXUIElementSetAttributeValue(
                root,
                "AXManualAccessibility" as CFString,
                kCFBooleanTrue
            )
            lastTreeRefresh = Date()
        }
        AXUIElementSetAttributeValue(
            root,
            "AXEnhancedUserInterface" as CFString,
            kCFBooleanTrue
        )
        let elements = descendants(of: root)
        let playing = elements.contains { classes(of: $0).contains("playing") }
        let timeCandidates = elements.compactMap { element -> (Double, Double, CGRect, Set<String>)? in
            guard let value = textValue(element),
                  let parsed = parseTime(value),
                  let frame = frame(of: element) else {
                return nil
            }
            return (parsed.position, parsed.duration, frame, classes(of: element))
        }
        let progressFrame = elements.first(where: {
            classes(of: $0).contains("progress")
        }).flatMap(frame)
        let bottomTimeCandidates = timeCandidates.filter { candidate in
            guard let progressFrame else { return true }
            return candidate.2.minY >= progressFrame.minY
        }
        guard let timeText = bottomTimeCandidates.min(by: { $0.2.minX < $1.2.minX }) else {
            return nil
        }
        guard let playerBox = elements.first(where: {
            classes(of: $0).contains("player-box")
        }) else {
            return nil
        }
        let playerElements = descendants(of: playerBox)
        let title = playerElements
            .filter { classes(of: $0).contains("marquee") }
            .flatMap(descendants)
            .filter { role(of: $0) == kAXStaticTextRole as String }
            .compactMap(textValue)
            .first ?? ""
        let artist = playerElements
            .filter { classes(of: $0).contains("artist-link") }
            .flatMap(descendants)
            .compactMap(textValue)
            .first ?? ""
        let artworkURL = playerElements
            .filter { role(of: $0) == kAXImageRole as String }
            .compactMap(textValue)
            .compactMap(URL.init(string:))
            .first { $0.scheme?.hasPrefix("http") == true }
        let artworkFrame = playerElements
            .filter {
                role(of: $0) == kAXImageRole as String &&
                    (attribute($0, kAXDescriptionAttribute) as? String)?.hasPrefix("/") == true &&
                    classes(of: $0).contains("visible") &&
                    classes(of: $0).contains("real-image")
            }
            .compactMap { frame(of: $0) }
            .max { first, second in
                let firstScore = first.width * first.height
                let secondScore = second.width * second.height
                return firstScore < secondScore
            }
        let artworkWindow = artworkFrame.flatMap {
            window(for: application.processIdentifier, containing: $0)
        }
        if ProcessInfo.processInfo.environment["QIYU_MEDIA_DEBUG"] == "1" {
            let timeDebug = timeCandidates.map {
                "frame=\(Self.describe($0.2)) classes=[\($0.3.sorted().joined(separator: ","))] value=\(Self.formatTime($0.0)) / \(Self.formatTime($0.1))"
            }
            Self.appendDebug("QIYU_AX_TIME_CANDIDATES\n" + timeDebug.joined(separator: "\n") + "\n")
            let candidates = playerElements
                .filter { role(of: $0) == kAXImageRole as String }
                .map { element in
                    let frame = frame(of: element).map(Self.describe) ?? "nil"
                    let classes = classes(of: element).sorted().joined(separator: ",")
                    let description = attribute(element, kAXDescriptionAttribute) as? String ?? ""
                    let value = textValue(element) ?? ""
                    return "frame=\(frame) classes=[\(classes)] description=\(description) value=\(value)"
                }
            let screenPermission = CGPreflightScreenCaptureAccess()
            Self.appendDebug(
                "QIYU_AX_IMAGE_CANDIDATES count=\(candidates.count) screenCapture=\(screenPermission)\n" +
                    candidates.joined(separator: "\n") + "\n"
            )
            let progressElements = elements.compactMap { element -> String? in
                let role = role(of: element) ?? ""
                let classes = classes(of: element).sorted().joined(separator: ",")
                let content = "\(role) [\(classes)]"
                guard content.localizedCaseInsensitiveContains("slider") ||
                    content.localizedCaseInsensitiveContains("progress") ||
                    content.localizedCaseInsensitiveContains("seek") else {
                    return nil
                }
                let frame = frame(of: element).map(Self.describe) ?? "nil"
                let value = textValue(element) ?? ""
                return "frame=\(frame) \(content) value=\(value)"
            }
            Self.appendDebug("QIYU_AX_SEEK_CANDIDATES\n" + progressElements.joined(separator: "\n") + "\n")
        }
        let canCaptureArtwork = artworkFrame != nil &&
            artworkWindow != nil &&
            CGPreflightScreenCaptureAccess()
        guard !title.isEmpty else { return nil }
        return QiyuAxMediaResult(
            session: QiyuMediaSession(
                id: "soda-accessibility",
                source: "汽水音乐",
                title: title,
                artist: artist,
                album: "",
                durationMs: timeText.1 * 1000,
                positionMs: timeText.0 * 1000,
                state: playing ? "playing" : "paused",
                canPrevious: true,
                canNext: true,
                artworkRef: artworkURL == nil && !canCaptureArtwork ? nil : "media-artwork-v1",
                lyricLine: nil,
                systemVolume: nil,
                systemMuted: nil
            ),
            artworkURL: artworkURL,
            artworkRect: canCaptureArtwork ? artworkFrame : nil,
            artworkWindowID: canCaptureArtwork ? artworkWindow?.id : nil,
            artworkWindowRect: canCaptureArtwork ? artworkWindow?.rect : nil
        )
    }

    func press(_ command: MediaSessionManager.Command) {
        guard let application = NSRunningApplication.runningApplications(
            withBundleIdentifier: Self.bundleIdentifier
        ).first else { return }
        let root = AXUIElementCreateApplication(application.processIdentifier)
        let elements = descendants(of: root)
        guard let controls = elements.first(where: {
            let values = classes(of: $0)
            return values.contains("controls") && values.contains("center")
        }) else { return }
        let buttons = descendants(of: controls).filter {
            role(of: $0) == kAXGroupRole as String && classes(of: $0).contains("button")
        }
        let target: AXUIElement?
        switch command {
        case .previous:
            target = buttons.first
        case .next:
            target = buttons.last
        case .toggle, .play, .pause:
            target = buttons.count >= 2 ? buttons[1] : nil
        case .seek:
            target = nil
        }
        if let target {
            AXUIElementPerformAction(target, kAXPressAction as CFString)
        }
    }

    private func descendants(of root: AXUIElement) -> [AXUIElement] {
        var result: [AXUIElement] = []
        var queue = [root]
        var visited = 0
        while !queue.isEmpty && visited < 5000 {
            let element = queue.removeFirst()
            visited += 1
            result.append(element)
            if let children = attribute(element, kAXChildrenAttribute) as? [AXUIElement] {
                queue.append(contentsOf: children)
            }
        }
        return result
    }

    private func role(of element: AXUIElement) -> String? {
        attribute(element, kAXRoleAttribute) as? String
    }

    private func textValue(_ element: AXUIElement) -> String? {
        if let value = attribute(element, kAXValueAttribute) as? String, !value.isEmpty {
            return value
        }
        if let title = attribute(element, kAXTitleAttribute) as? String, !title.isEmpty {
            return title
        }
        return nil
    }

    private func classes(of element: AXUIElement) -> Set<String> {
        Set((attribute(element, "AXDOMClassList") as? [String]) ?? [])
    }

    private func attribute(_ element: AXUIElement, _ name: String) -> AnyObject? {
        var value: CFTypeRef?
        guard AXUIElementCopyAttributeValue(element, name as CFString, &value) == .success else {
            return nil
        }
        return value
    }

    private func parseTime(_ value: String) -> (position: Double, duration: Double)? {
        let pattern = #"(\d{1,2}):(\d{2})\s*/\s*(\d{1,2}):(\d{2})"#
        guard let regex = try? NSRegularExpression(pattern: pattern),
              let match = regex.firstMatch(
                in: value,
                range: NSRange(value.startIndex..., in: value)
              ),
              let p1 = Range(match.range(at: 1), in: value),
              let p2 = Range(match.range(at: 2), in: value),
              let d1 = Range(match.range(at: 3), in: value),
              let d2 = Range(match.range(at: 4), in: value) else {
            return nil
        }
        let position = (Double(value[p1]) ?? 0) * 60 + (Double(value[p2]) ?? 0)
        let duration = (Double(value[d1]) ?? 0) * 60 + (Double(value[d2]) ?? 0)
        return duration > 0 ? (position, duration) : nil
    }

    private func frame(of element: AXUIElement) -> CGRect? {
        guard let raw = attribute(element, "AXFrame"),
              CFGetTypeID(raw) == AXValueGetTypeID() else {
            return nil
        }
        let value = raw as! AXValue
        var rect = CGRect.zero
        return AXValueGetValue(value, .cgRect, &rect) ? rect : nil
    }

    private func window(
        for processIdentifier: pid_t,
        containing artwork: CGRect
    ) -> (id: CGWindowID, rect: CGRect)? {
        let options: CGWindowListOption = [.optionOnScreenOnly, .excludeDesktopElements]
        guard let windows = CGWindowListCopyWindowInfo(options, kCGNullWindowID)
            as? [[String: Any]] else {
            return nil
        }
        return windows.compactMap { raw -> (CGWindowID, CGRect)? in
            guard (raw[kCGWindowOwnerPID as String] as? pid_t) == processIdentifier,
                  (raw[kCGWindowLayer as String] as? Int) == 0,
                  let id = raw[kCGWindowNumber as String] as? CGWindowID,
                  let bounds = raw[kCGWindowBounds as String] as? [String: Any],
                  let rect = CGRect(dictionaryRepresentation: bounds as CFDictionary),
                  rect.contains(artwork) else {
                return nil
            }
            return (id, rect)
        }.min { first, second in
            first.1.width * first.1.height < second.1.width * second.1.height
        }.map { (id: $0.0, rect: $0.1) }
    }

    private static func describe(_ rect: CGRect) -> String {
        String(format: "%.1f,%.1f,%.1f,%.1f", rect.minX, rect.minY, rect.width, rect.height)
    }

    private static func formatTime(_ seconds: Double) -> String {
        let value = max(0, Int(seconds.rounded()))
        return String(format: "%d:%02d", value / 60, value % 60)
    }

    private static func appendDebug(_ text: String) {
        let path = "/tmp/qiyu-media-ax.log"
        if !FileManager.default.fileExists(atPath: path) {
            FileManager.default.createFile(atPath: path, contents: nil)
        }
        guard let handle = FileHandle(forWritingAtPath: path) else { return }
        handle.seekToEndOfFile()
        handle.write(Data(text.utf8))
        try? handle.close()
    }
}

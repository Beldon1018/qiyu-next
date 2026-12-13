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
    private var preparedProcessIdentifier: pid_t = 0
    private var lastTreePreparation = Date.distantPast

    var isRunning: Bool {
        !NSRunningApplication.runningApplications(withBundleIdentifier: Self.bundleIdentifier).isEmpty
    }

    var isAvailable: Bool {
        AXIsProcessTrusted() && isRunning
    }

    func query() -> QiyuAxMediaResult? {
        guard isAvailable,
              let application = NSRunningApplication.runningApplications(
                withBundleIdentifier: Self.bundleIdentifier
              ).first else {
            return nil
        }
        let root = AXUIElementCreateApplication(application.processIdentifier)
        prepareAccessibilityTree(root, processIdentifier: application.processIdentifier)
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
        let textCandidates = playerElements
            .filter { role(of: $0) == kAXStaticTextRole as String }
            .compactMap(textValue)
        let artist = playerElements
            .filter { classes(of: $0).contains("artist-link") }
            .flatMap(descendants)
            .compactMap(textValue)
            .first ?? ""
        let title = playerElements
            .filter { classes(of: $0).contains("marquee") }
            .flatMap(descendants)
            .filter { role(of: $0) == kAXStaticTextRole as String }
            .compactMap(textValue)
            .first ?? textCandidates.first {
                !$0.isEmpty && $0 != artist && parseTime($0) == nil
            } ?? ""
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
        let controls = elements.first(where: {
            let values = classes(of: $0)
            return values.contains("controls") && values.contains("center")
        })
        let controlButtons = controls.map(controlButtons(in:)) ?? []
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
            let textDebug = playerElements
                .filter { role(of: $0) == kAXStaticTextRole as String }
                .map { element in
                    "classes=[\(classes(of: element).sorted().joined(separator: ","))] value=\(textValue(element) ?? "")"
                }
            Self.appendDebug("QIYU_AX_PLAYER_TEXT\n" + textDebug.joined(separator: "\n") + "\n")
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
                let actions = actionNames(of: element).sorted().joined(separator: ",")
                let valueSettable = isAttributeSettable(element, kAXValueAttribute)
                return "frame=\(frame) \(content) value=\(value) actions=[\(actions)] valueSettable=\(valueSettable)"
            }
            Self.appendDebug("QIYU_AX_SEEK_CANDIDATES\n" + progressElements.joined(separator: "\n") + "\n")
            let controlDebug = controlButtons.enumerated().map { index, element in
                let frame = frame(of: element).map(Self.describe) ?? "nil"
                let labels = controlLabels(of: element).joined(separator: "|")
                let classes = classes(of: element).sorted().joined(separator: ",")
                let actions = actionNames(of: element).sorted().joined(separator: ",")
                return "#\(index) frame=\(frame) classes=[\(classes)] labels=[\(labels)] actions=[\(actions)]"
            }
            Self.appendDebug(
                "QIYU_AX_CONTROLS playing=\(playing)\n" +
                    controlDebug.joined(separator: "\n") + "\n"
            )
            let buttonStateDebug = controlButtons.enumerated().flatMap { index, button in
                descendants(of: button).map { element in
                    let role = role(of: element) ?? ""
                    let classes = classes(of: element).sorted().joined(separator: ",")
                    let labels = controlLabels(of: element).joined(separator: "|")
                    return "button=\(index) role=\(role) classes=[\(classes)] labels=[\(labels)]"
                }
            }
            Self.appendDebug(
                "QIYU_AX_PLAYBACK_STATE\n" +
                    buttonStateDebug.joined(separator: "\n") + "\n"
            )
            let stateElements = elements.compactMap { element -> String? in
                let allClasses = classes(of: element)
                let values = Set(allClasses.filter {
                    $0.localizedCaseInsensitiveContains("play") ||
                        $0.localizedCaseInsensitiveContains("pause")
                })
                guard !values.isEmpty else { return nil }
                let role = role(of: element) ?? ""
                let frame = frame(of: element).map(Self.describe) ?? "nil"
                return "role=\(role) frame=\(frame) classes=[\(values.sorted().joined(separator: ","))] labels=[\(controlLabels(of: element).joined(separator: "|"))]"
            }
            Self.appendDebug(
                "QIYU_AX_STATE_ELEMENTS\n" +
                    stateElements.joined(separator: "\n") + "\n"
            )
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
        _ = perform(command)
    }

    @discardableResult
    func perform(_ command: MediaSessionManager.Command) -> Bool {
        guard let application = NSRunningApplication.runningApplications(
            withBundleIdentifier: Self.bundleIdentifier
        ).first else { return false }
        let root = AXUIElementCreateApplication(application.processIdentifier)
        prepareAccessibilityTree(root, processIdentifier: application.processIdentifier)
        let elements = descendants(of: root)
        guard let controls = elements.first(where: { element in
            let values = classes(of: element)
            return values.contains("controls") && values.contains("center")
        }) else {
            return false
        }
        let buttons = controlButtons(in: controls)
        let playing = elements.contains { classes(of: $0).contains("playing") }
        let target: AXUIElement?
        switch command {
        case .previous:
            target = semanticButton(
                in: buttons,
                words: ["previous", "prev", "上一首", "上一曲"]
            ) ?? buttons.first
        case .next:
            target = semanticButton(
                in: buttons,
                words: ["next", "下一首", "下一曲"]
            ) ?? buttons.last
        case .toggle:
            target = semanticButton(
                in: buttons,
                words: playing
                    ? ["pause", "暂停"]
                    : ["play", "播放"]
            ) ?? centerButton(in: buttons)
        case .play:
            target = semanticButton(in: buttons, words: ["play", "播放"]) ??
                centerButton(in: buttons)
        case .pause:
            target = semanticButton(in: buttons, words: ["pause", "暂停"]) ??
                centerButton(in: buttons)
        case .seek(let milliseconds):
            application.activate(options: [.activateAllWindows])
            return seek(in: elements, to: milliseconds)
        }
        guard let target else { return false }
        return AXUIElementPerformAction(target, kAXPressAction as CFString) == .success
    }

    /// Soda's renderer does not expose the play controls as native buttons. It
    /// marks the interactive nodes through AXDOMClassList, so keep the DOM
    /// class list as the primary signal and use labels/order only as fallbacks.
    private func controlButtons(in controls: AXUIElement) -> [AXUIElement] {
        descendants(of: controls)
            .filter { element in
                let values = classes(of: element)
                let isButton = role(of: element) == kAXButtonRole as String ||
                    role(of: element) == kAXGroupRole as String ||
                    values.contains("button")
                guard isButton else { return false }
                return values.contains("button") ||
                    actionNames(of: element).contains(kAXPressAction as String)
            }
            .sorted { first, second in
                (frame(of: first)?.minX ?? .greatestFiniteMagnitude) <
                    (frame(of: second)?.minX ?? .greatestFiniteMagnitude)
            }
    }

    private func seek(in elements: [AXUIElement], to milliseconds: Double) -> Bool {
        guard let progress = elements.first(where: {
            classes(of: $0).contains("progress")
        }), let progressFrame = frame(of: progress) else {
            return false
        }
        let progressY = progressFrame.minY
        let candidates = elements.compactMap { element -> (Double, Double, CGRect)? in
            guard let value = textValue(element),
                  let parsed = parseTime(value),
                  let elementFrame = frame(of: element),
                  elementFrame.minY >= progressY else {
                return nil
            }
            return (parsed.position, parsed.duration, elementFrame)
        }
        guard let mainTime = candidates.min(by: { first, second in
            abs(first.2.midX - progressFrame.midX) < abs(second.2.midX - progressFrame.midX)
        }), mainTime.1 > 0 else {
            return false
        }
        guard let point = Self.seekPoint(
            progressFrame: progressFrame,
            milliseconds: milliseconds,
            durationMs: mainTime.1 * 1000.0
        ) else {
            return false
        }
        guard let source = CGEventSource(stateID: .hidSystemState),
              let down = CGEvent(
                mouseEventSource: source,
                mouseType: .leftMouseDown,
                mouseCursorPosition: point,
                mouseButton: .left
              ),
              let up = CGEvent(
                mouseEventSource: source,
                mouseType: .leftMouseUp,
                mouseCursorPosition: point,
                mouseButton: .left
              ) else {
            return false
        }
        down.post(tap: .cghidEventTap)
        usleep(30_000)
        up.post(tap: .cghidEventTap)
        return true
    }

    static func seekPoint(
        progressFrame: CGRect,
        milliseconds: Double,
        durationMs: Double
    ) -> CGPoint? {
        guard durationMs > 0, progressFrame.width > 0 else { return nil }
        let ratio = min(1, max(0, milliseconds / durationMs))
        return CGPoint(
            x: progressFrame.minX + progressFrame.width * ratio,
            y: progressFrame.midY
        )
    }

    static func smokeTest() -> Bool {
        let frame = CGRect(x: 100, y: 200, width: 400, height: 20)
        guard let middle = seekPoint(
            progressFrame: frame,
            milliseconds: 60_000,
            durationMs: 120_000
        ), let clamped = seekPoint(
            progressFrame: frame,
            milliseconds: 999_000,
            durationMs: 120_000
        ) else {
            return false
        }
        return abs(middle.x - 300) < 0.01
            && abs(middle.y - 210) < 0.01
            && abs(clamped.x - 500) < 0.01
            && seekPoint(progressFrame: frame, milliseconds: 1, durationMs: 0) == nil
    }

    private func semanticButton(in buttons: [AXUIElement], words: [String]) -> AXUIElement? {
        buttons.first { element in
            let haystack = controlLabels(of: element)
                .joined(separator: " ")
                .lowercased()
            return words.contains { haystack.contains($0.lowercased()) }
        }
    }

    private func centerButton(in buttons: [AXUIElement]) -> AXUIElement? {
        guard !buttons.isEmpty else { return nil }
        return buttons.sorted { first, second in
            let firstDistance = abs((frame(of: first)?.midX ?? 0) - centerX(of: buttons))
            let secondDistance = abs((frame(of: second)?.midX ?? 0) - centerX(of: buttons))
            return firstDistance < secondDistance
        }.first
    }

    private func centerX(of buttons: [AXUIElement]) -> CGFloat {
        let frames = buttons.compactMap(frame(of:))
        guard let first = frames.first, let last = frames.last else { return 0 }
        return (first.minX + last.maxX) / 2
    }

    private func controlLabels(of element: AXUIElement) -> [String] {
        [
            kAXDescriptionAttribute,
            kAXTitleAttribute,
            kAXHelpAttribute,
            kAXIdentifierAttribute,
            kAXValueAttribute,
        ].compactMap { attribute(element, $0) as? String }
            .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
            .filter { !$0.isEmpty }
    }

    private func actionNames(of element: AXUIElement) -> [String] {
        var value: CFArray?
        guard AXUIElementCopyActionNames(element, &value) == .success,
              let actions = value as? [String] else {
            return []
        }
        return actions
    }

    private func isAttributeSettable(_ element: AXUIElement, _ name: String) -> Bool {
        var settable = DarwinBoolean(false)
        return AXUIElementIsAttributeSettable(
            element,
            name as CFString,
            &settable
        ) == .success && settable.boolValue
    }

    private func prepareAccessibilityTree(_ root: AXUIElement, processIdentifier: pid_t) {
        let now = Date()
        let processChanged = processIdentifier != preparedProcessIdentifier
        let stale = now.timeIntervalSince(lastTreePreparation) > 12
        guard processChanged || stale else { return }

        AXUIElementSetAttributeValue(
            root,
            "AXEnhancedUserInterface" as CFString,
            kCFBooleanTrue
        )
        // Rebuilding the tree is expensive. Do it only when Soda changes
        // process or the renderer has stopped exposing the player for a while.
        AXUIElementSetAttributeValue(
            root,
            "AXManualAccessibility" as CFString,
            kCFBooleanFalse
        )
        usleep(20_000)
        AXUIElementSetAttributeValue(
            root,
            "AXManualAccessibility" as CFString,
            kCFBooleanTrue
        )
        preparedProcessIdentifier = processIdentifier
        lastTreePreparation = now
    }

    func resetTreeCache() {
        preparedProcessIdentifier = 0
        lastTreePreparation = .distantPast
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
        QiyuDebugLog.append(file: "qiyu-media-ax.log", text)
    }
}

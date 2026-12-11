import AppKit

final class IslandPanel: NSPanel {
    private let islandView: IslandView
    private var trackingArea: NSTrackingArea?

    init() {
        let frame = NSRect(
            x: 0,
            y: 0,
            width: QiyuTokens.canvasWidth,
            height: QiyuTokens.canvasHeight
        )
        islandView = IslandView(frame: frame)
        super.init(
            contentRect: frame,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )

        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        level = .statusBar
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
        hidesOnDeactivate = false
        isMovable = false
        isReleasedWhenClosed = false
        acceptsMouseMovedEvents = true
        ignoresMouseEvents = true
        contentView = islandView
        positionAtTopCenter()
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    func positionAtTopCenter() {
        guard let screen = NSScreen.main else { return }
        let work = screen.visibleFrame
        let target = NSRect(
            x: work.midX - frame.width / 2,
            y: work.maxY - frame.height,
            width: frame.width,
            height: frame.height
        )
        setFrame(target, display: true)
    }

    func updateMousePassthrough(at screenPoint: NSPoint) {
        let inside = islandView.islandRectInScreen(window: self).contains(screenPoint)
        ignoresMouseEvents = !inside
    }

    func updateHover(at screenPoint: NSPoint) {
        guard !ignoresMouseEvents else { return }
        let inside = islandView.islandRectInScreen(window: self).contains(screenPoint)
        islandView.setExpanded(inside)
    }
}

final class IslandView: NSView {
    private let collapsedScene = SceneBridge.scene(.collapsed)
    private let expandedScene = SceneBridge.scene(.expanded)
    private var progress: CGFloat = 0
    private var targetProgress: CGFloat = 0
    private var animation: Timer?
    private var animationStartedAt = Date()
    private var animationStartProgress: CGFloat = 0
    private var trackingArea: NSTrackingArea?

    override var isFlipped: Bool { true }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let trackingArea {
            removeTrackingArea(trackingArea)
        }
        let area = NSTrackingArea(
            rect: .zero,
            options: [.mouseMoved, .mouseEnteredAndExited, .activeAlways, .inVisibleRect],
            owner: self,
            userInfo: nil
        )
        addTrackingArea(area)
        trackingArea = area
    }

    override func hitTest(_ point: NSPoint) -> NSView? {
        let local = convert(point, from: superview)
        return currentIslandRect.contains(local) ? self : nil
    }

    override func mouseEntered(with event: NSEvent) {
        setExpanded(true)
    }

    override func mouseExited(with event: NSEvent) {
        setExpanded(false)
    }

    override func mouseMoved(with event: NSEvent) {
        let local = convert(event.locationInWindow, from: nil)
        setExpanded(currentIslandRect.contains(local))
    }

    func setExpanded(_ expanded: Bool) {
        let target: CGFloat = expanded ? 1 : 0
        guard target != targetProgress else { return }
        targetProgress = target
        animationStartProgress = progress
        animationStartedAt = Date()
        animation?.invalidate()
        let duration = max(QiyuTokens.expandMs, QiyuTokens.collapseMs) / 1000.0
        let timer = Timer(timeInterval: 1.0 / 60.0, repeats: true) { [weak self] timer in
            guard let self else {
                timer.invalidate()
                return
            }
            let elapsed = Date().timeIntervalSince(self.animationStartedAt)
            let t = min(1, elapsed / duration)
            let eased = 1 - pow(1 - t, 3)
            self.progress = self.animationStartProgress + (self.targetProgress - self.animationStartProgress) * CGFloat(eased)
            self.needsDisplay = true
            if t >= 1 {
                timer.invalidate()
                self.animation = nil
            }
        }
        animation = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    var currentIslandRect: NSRect {
        let p = progress
        let collapsed = NSRect(x: 200, y: 8, width: 360, height: 42)
        let expanded = NSRect(x: 20, y: 8, width: 720, height: 440)
        return NSRect(
            x: collapsed.origin.x + (expanded.origin.x - collapsed.origin.x) * p,
            y: collapsed.origin.y + (expanded.origin.y - collapsed.origin.y) * p,
            width: collapsed.width + (expanded.width - collapsed.width) * p,
            height: collapsed.height + (expanded.height - collapsed.height) * p
        )
    }

    func islandRectInScreen(window: NSWindow) -> NSRect {
        let local = currentIslandRect
        return NSRect(
            x: window.frame.minX + local.origin.x,
            y: window.frame.maxY - local.maxY,
            width: local.width,
            height: local.height
        )
    }

    override func draw(_ dirtyRect: NSRect) {
        NSColor.clear.setFill()
        dirtyRect.fill()
        guard let context = NSGraphicsContext.current?.cgContext else { return }
        context.saveGState()
        context.setShouldAntialias(true)
        if progress < 0.999 {
            draw(scene: collapsedScene, alpha: 1 - progress)
        }
        if progress > 0.001 {
            draw(scene: expandedScene, alpha: progress)
        }
        context.restoreGState()
    }

    private func draw(scene: QiyuScene, alpha: CGFloat) {
        for element in scene.elements {
            let color = QiyuTokens.color(element.role).withAlphaComponent(CGFloat(element.opacity) * alpha)
            switch element.kind {
            case "rect":
                let rect = NSRect(x: element.x, y: element.y, width: element.width, height: element.height)
                let path = NSBezierPath(roundedRect: rect, xRadius: element.radius, yRadius: element.radius)
                color.setFill()
                path.fill()
                if element.strokeWidth > 0 {
                    color.setStroke()
                    path.lineWidth = element.strokeWidth
                    path.stroke()
                }
            case "circle":
                let rect = NSRect(x: element.x, y: element.y, width: element.width, height: element.height)
                let path = NSBezierPath(ovalIn: rect)
                color.setFill()
                path.fill()
            case "line":
                let rect = NSRect(x: element.x, y: element.y, width: element.width, height: max(element.height, element.strokeWidth))
                color.setFill()
                rect.fill()
            case "text":
                guard let text = element.text else { continue }
                let paragraph = NSMutableParagraphStyle()
                paragraph.alignment = element.align == "center" ? .center : (element.align == "right" ? .right : .left)
                let font = NSFont.systemFont(ofSize: element.fontSize, weight: .medium)
                let attrs: [NSAttributedString.Key: Any] = [
                    .font: font,
                    .foregroundColor: color,
                    .paragraphStyle: paragraph
                ]
                NSString(string: text).draw(
                    in: NSRect(x: element.x, y: element.y, width: element.width, height: element.height),
                    withAttributes: attrs
                )
            default:
                continue
            }
        }
    }
}

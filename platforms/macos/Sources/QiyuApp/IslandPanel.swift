import AppKit

final class IslandPanel: NSPanel {
    private let islandView: IslandView
    private(set) var dock: QiyuDock
    private var activeScreen: NSScreen?
    private var screenTimer: Timer?
    private var isDragging = false
    private var freePlacement = false
    private let pinnedScreenIndex: Int? = {
        guard let raw = ProcessInfo.processInfo.environment["QIYU_SCREEN"],
              let index = Int(raw) else { return nil }
        return index
    }()

    init() {
        let frame = NSRect(
            x: 0,
            y: 0,
            width: QiyuTokens.canvasWidth,
            height: QiyuTokens.canvasHeight
        )
        let initialDock = QiyuDock.fromEnvironment()
        dock = initialDock
        islandView = IslandView(frame: frame, dock: initialDock)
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
        islandView.onDragBegan = { [weak self] in self?.beginDrag() }
        islandView.onDragMoved = { [weak self] delta in self?.drag(by: delta) }
        islandView.onDragEnded = { [weak self] point in self?.endDrag(at: point) }
        let initialScreen = preferredScreen()
        activeScreen = initialScreen
        position(on: initialScreen)
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    func position(on screen: NSScreen?) {
        guard let screen else { return }
        activeScreen = screen
        let work = screen.visibleFrame
        let placement = PanelBridge.placement(
            workX: work.minX,
            workY: screen.frame.maxY - work.maxY,
            workWidth: work.width,
            workHeight: work.height,
            dock: dock
        )
        let target = NSRect(
            x: placement.window.x,
            y: screen.frame.maxY - (placement.window.y + placement.window.height),
            width: placement.window.width,
            height: placement.window.height
        )
        setFrame(target, display: true)
    }

    func startScreenTracking() {
        screenTimer?.invalidate()
        let timer = Timer(timeInterval: 0.5, repeats: true) { [weak self] _ in
            guard let self, !self.isDragging, !self.freePlacement else { return }
            self.updateActiveScreen(at: NSEvent.mouseLocation)
        }
        screenTimer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stopScreenTracking() {
        screenTimer?.invalidate()
        screenTimer = nil
    }

    func repositionForCurrentScreen() {
        guard !freePlacement else { return }
        position(on: preferredScreen())
    }

    func updateMousePassthrough(at screenPoint: NSPoint) {
        guard !isDragging else { return }
        updateActiveScreen(at: screenPoint)
        let inside = islandView.islandRectInScreen(window: self).contains(screenPoint)
        ignoresMouseEvents = !inside
    }

    func updateHover(at screenPoint: NSPoint) {
        guard !isDragging, !ignoresMouseEvents else { return }
        updateActiveScreen(at: screenPoint)
        let inside = islandView.islandRectInScreen(window: self).contains(screenPoint)
        islandView.setExpanded(inside)
    }

    private func beginDrag() {
        isDragging = true
        freePlacement = false
        ignoresMouseEvents = false
        islandView.collapseForDrag()
    }

    private func drag(by delta: NSPoint) {
        guard isDragging, let screen = activeScreen else { return }
        let work = screen.visibleFrame
        let proposedX = frame.minX + delta.x
        let proposedBottomY = frame.minY + delta.y
        let workTop = screen.frame.maxY - work.maxY
        let proposedTopY = screen.frame.maxY - (proposedBottomY + frame.height)
        let clamped = PanelBridge.clampWindow(
            windowX: proposedX,
            windowY: proposedTopY,
            windowWidth: frame.width,
            windowHeight: frame.height,
            workX: work.minX,
            workY: workTop,
            workWidth: work.width,
            workHeight: work.height
        )
        setFrameOrigin(NSPoint(
            x: clamped.x,
            y: screen.frame.maxY - (clamped.y + clamped.height)
        ))
    }

    private func endDrag(at screenPoint: NSPoint) {
        guard isDragging else { return }
        isDragging = false
        guard let screen = screen(at: screenPoint) ?? activeScreen else { return }
        let work = screen.visibleFrame
        let nearest = PanelBridge.nearestDock(
            workX: work.minX,
            workY: screen.frame.maxY - work.maxY,
            workWidth: work.width,
            workHeight: work.height,
            pointerX: screenPoint.x,
            pointerY: screen.frame.maxY - screenPoint.y
        )
        if let nearest {
            freePlacement = false
            setDock(nearest)
        } else {
            // Keep the manually dropped window position instead of snapping it
            // back to an edge. This is the free-placement mode.
            freePlacement = true
        }
        updateMousePassthrough(at: screenPoint)
    }

    /// Deterministic shell smoke test used by scripts/macos-smoke.sh.
    /// It exercises the same hit-region and drag/snap code paths as the UI.
    func runSmokeTest() -> Bool {
        guard let screen = activeScreen else { return false }
        let island = islandView.islandRectInScreen(window: self)
        updateMousePassthrough(at: NSPoint(x: island.midX, y: island.midY))
        guard !ignoresMouseEvents else { return false }

        let outside = NSPoint(x: screen.frame.midX, y: screen.frame.midY)
        updateMousePassthrough(at: outside)
        guard ignoresMouseEvents else { return false }

        let work = screen.visibleFrame
        let original = frame.origin
        beginDrag()
        drag(by: NSPoint(x: 90, y: -70))
        endDrag(at: NSPoint(x: work.midX, y: work.midY))
        guard frame.origin != original else { return false }

        beginDrag()
        endDrag(at: NSPoint(x: work.midX, y: work.maxY - 12))
        guard dock == .top else { return false }
        let placement = PanelBridge.placement(
            workX: work.minX,
            workY: screen.frame.maxY - work.maxY,
            workWidth: work.width,
            workHeight: work.height,
            dock: .top
        )
        let expectedY = screen.frame.maxY - (placement.window.y + placement.window.height)
        guard abs(frame.minX - placement.window.x) < 1.0,
              abs(frame.minY - expectedY) < 1.0 else { return false }
        suspend()
        guard !isVisible else { return false }
        resume()
        guard isVisible else { return false }
        return true
    }

    func suspend() {
        stopScreenTracking()
        ignoresMouseEvents = true
        orderOut(nil)
    }

    func resume() {
        orderFrontRegardless()
        startScreenTracking()
        position(on: activeScreen ?? preferredScreen())
    }

    private func setDock(_ newDock: QiyuDock) {
        dock = newDock
        islandView.setDock(newDock)
        position(on: activeScreen ?? preferredScreen())
    }

    private func updateActiveScreen(at screenPoint: NSPoint) {
        guard pinnedScreenIndex == nil, !isDragging, !freePlacement,
              let screen = screen(at: screenPoint) else { return }
        if activeScreen?.frame != screen.frame {
            position(on: screen)
        }
    }

    private func screen(at point: NSPoint) -> NSScreen? {
        NSScreen.screens.first { $0.frame.contains(point) }
    }

    private func preferredScreen() -> NSScreen? {
        if let index = pinnedScreenIndex, NSScreen.screens.indices.contains(index) {
            return NSScreen.screens[index]
        }
        return screen(at: NSEvent.mouseLocation)
            ?? NSScreen.screens.first { $0.frame.origin == .zero }
            ?? NSScreen.main
    }
}

final class IslandView: NSView {
    private var dock: QiyuDock
    private var collapsedScene: QiyuScene
    private var expandedScene: QiyuScene
    private var collapsedPlacement: QiyuPanelPlacement
    private var expandedPlacement: QiyuPanelPlacement
    private var progress: CGFloat = 0
    private var targetProgress: CGFloat = 0
    private var animation: Timer?
    private var animationStartedAt = Date()
    private var animationStartProgress: CGFloat = 0
    private var trackingArea: NSTrackingArea?
    private var dragStart: NSPoint?
    private var dragLast: NSPoint?
    private var isDragging = false
    var onDragBegan: (() -> Void)?
    var onDragMoved: ((NSPoint) -> Void)?
    var onDragEnded: ((NSPoint) -> Void)?

    init(frame: NSRect, dock: QiyuDock) {
        self.dock = dock
        collapsedScene = SceneBridge.scene(.collapsed, dock: dock)
        expandedScene = SceneBridge.scene(.expanded, dock: dock)
        collapsedPlacement = PanelBridge.placement(
            workX: 0,
            workY: 0,
            workWidth: QiyuTokens.canvasWidth,
            workHeight: QiyuTokens.canvasHeight,
            dock: dock,
            mode: .collapsed
        )
        expandedPlacement = PanelBridge.placement(
            workX: 0,
            workY: 0,
            workWidth: QiyuTokens.canvasWidth,
            workHeight: QiyuTokens.canvasHeight,
            dock: dock,
            mode: .expanded
        )
        super.init(frame: frame)
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) is not supported")
    }

    override var isFlipped: Bool { true }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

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
        if !isDragging { setExpanded(true) }
    }

    override func mouseExited(with event: NSEvent) {
        if !isDragging { setExpanded(false) }
    }

    override func mouseMoved(with event: NSEvent) {
        guard !isDragging else { return }
        let local = convert(event.locationInWindow, from: nil)
        setExpanded(currentIslandRect.contains(local))
    }

    override func mouseDown(with event: NSEvent) {
        let local = convert(event.locationInWindow, from: nil)
        guard currentIslandRect.contains(local) else { return }
        dragStart = local
        dragLast = local
        isDragging = false
    }

    override func mouseDragged(with event: NSEvent) {
        guard let start = dragStart, let last = dragLast else { return }
        let local = convert(event.locationInWindow, from: nil)
        if !isDragging && hypot(local.x - start.x, local.y - start.y) > 4 {
            isDragging = true
            onDragBegan?()
        }
        guard isDragging else { return }
        let delta = NSPoint(x: local.x - last.x, y: -(local.y - last.y))
        dragLast = local
        onDragMoved?(delta)
    }

    override func mouseUp(with event: NSEvent) {
        if isDragging {
            onDragEnded?(NSEvent.mouseLocation)
        }
        dragStart = nil
        dragLast = nil
        isDragging = false
    }

    func collapseForDrag() {
        animation?.invalidate()
        animation = nil
        targetProgress = 0
        progress = 0
        needsDisplay = true
    }

    func setExpanded(_ expanded: Bool) {
        guard !isDragging else { return }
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

    func setDock(_ newDock: QiyuDock) {
        guard newDock != dock else { return }
        dock = newDock
        collapsedScene = SceneBridge.scene(.collapsed, dock: dock)
        expandedScene = SceneBridge.scene(.expanded, dock: dock)
        collapsedPlacement = PanelBridge.placement(
            workX: 0,
            workY: 0,
            workWidth: QiyuTokens.canvasWidth,
            workHeight: QiyuTokens.canvasHeight,
            dock: dock,
            mode: .collapsed
        )
        expandedPlacement = PanelBridge.placement(
            workX: 0,
            workY: 0,
            workWidth: QiyuTokens.canvasWidth,
            workHeight: QiyuTokens.canvasHeight,
            dock: dock,
            mode: .expanded
        )
        needsDisplay = true
    }

    var currentIslandRect: NSRect {
        let p = progress
        let collapsed = nsRect(collapsedPlacement.island)
        let expanded = nsRect(expandedPlacement.island)
        return NSRect(
            x: collapsed.origin.x + (expanded.origin.x - collapsed.origin.x) * p,
            y: collapsed.origin.y + (expanded.origin.y - collapsed.origin.y) * p,
            width: collapsed.width + (expanded.width - collapsed.width) * p,
            height: collapsed.height + (expanded.height - collapsed.height) * p
        )
    }

    private func nsRect(_ rect: QiyuRect) -> NSRect {
        NSRect(x: rect.x, y: rect.y, width: rect.width, height: rect.height)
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

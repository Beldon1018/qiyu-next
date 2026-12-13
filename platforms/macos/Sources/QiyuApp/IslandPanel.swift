import AppKit

struct QiyuFrameStats {
    let frames: Int
    let p95IntervalMs: Double
    let p95RenderMs: Double
    let maxIntervalMs: Double
}

final class IslandPanel: NSPanel {
    private let islandView: IslandView
    private let backdrop: MaterialBackdropView
    private(set) var dock: QiyuDock
    private(set) var theme: QiyuActiveTheme
    private let scale: CGFloat
    private var activeScreen: NSScreen?
    private var screenTimer: Timer?
    private var dragAnchor: NSPoint?
    private var isDragging: Bool { dragAnchor != nil }
    private var lastPointerBounds: NSRect?
    private var keyboardFocused = false
    private var freePlacement = false
    private let pinnedScreenIndex: Int? = {
        guard let raw = ProcessInfo.processInfo.environment["QIYU_SCREEN"],
              let index = Int(raw) else { return nil }
        return index
    }()

    init() {
        let scale = QiyuScale.current
        let frame = NSRect(
            x: 0,
            y: 0,
            width: QiyuTokens.canvasWidth * scale,
            height: QiyuTokens.canvasHeight * scale
        )
        let initialDock = QiyuDock.fromEnvironment()
        let initialTheme = QiyuThemeStore.initialTheme()
        dock = initialDock
        theme = initialTheme
        self.scale = scale
        islandView = IslandView(frame: frame, dock: initialDock, scale: scale, theme: initialTheme)
        backdrop = MaterialBackdropView(frame: frame)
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
        let container = NSView(frame: frame)
        container.addSubview(backdrop)
        container.addSubview(islandView)
        contentView = container
        islandView.onVisualUpdate = { [weak self] rect, radius in
            guard let self else { return }
            self.backdrop.updateMask(rect: rect, radius: radius)
            // A shorter page can uncover a stationary pointer without a mouse move.
            guard self.lastPointerBounds != rect, !self.isDragging, !self.islandView.pressPending,
                  !LocalStorage.isolated, self.isVisible else { return }
            self.lastPointerBounds = rect
            let inside = self.islandView.containsScreenPoint(NSEvent.mouseLocation, in: self, includeNotification: true)
            if self.ignoresMouseEvents == inside { self.ignoresMouseEvents = !inside }
        }
        islandView.onDragBegan = { [weak self] start in self?.beginDrag(at: start) }
        islandView.onDragMoved = { [weak self] point in self?.drag(to: point) }
        islandView.onDragEnded = { [weak self] point in self?.endDrag(at: point) }
        islandView.onRequestSettings = { [weak self] in self?.onRequestSettings?() }
        islandView.onRequestThemeEditor = { [weak self] in self?.onRequestThemeEditor?() }
        islandView.onEngageKeyboardFocus = { [weak self] in self?.engageKeyboardFocus() }
        islandView.onExitKeyboardFocus = { [weak self] in self?.releaseKeyboardFocus() }
        let initialScreen = preferredScreen()
        activeScreen = initialScreen
        position(on: initialScreen)
    }

    override var canBecomeKey: Bool { keyboardFocused }
    override var canBecomeMain: Bool { false }

    var onRequestThemeEditor: (() -> Void)?
    var onRequestSettings: (() -> Void)?
    var onDockChanged: ((QiyuDock) -> Void)?

    func applyTheme(_ theme: QiyuActiveTheme) {
        self.theme = theme
        islandView.setTheme(theme)
    }

    func handlePointerEvent(_ event: NSEvent) {
        guard keyboardFocused,
              event.type == .leftMouseDown || event.type == .rightMouseDown else {
            return
        }
        let inside = islandView.containsScreenPoint(NSEvent.mouseLocation, in: self)
        if !inside {
            releaseKeyboardFocus()
        }
    }

    func position(on screen: NSScreen?) {
        guard let screen else { return }
        activeScreen = screen
        let work = screen.visibleFrame
        let placement = PanelBridge.placement(
            workX: work.minX,
            workY: screen.frame.maxY - work.maxY,
            workWidth: work.width,
            workHeight: work.height,
            dock: dock,
            scale: scale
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
            guard let self, !self.isDragging, !self.islandView.pressPending else { return }
            self.islandView.refreshClock()
            guard !self.freePlacement else { return }
            self.updateActiveScreen(at: NSEvent.mouseLocation)
            self.updateOledOffset()
        }
        screenTimer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stopScreenTracking() {
        screenTimer?.invalidate()
        screenTimer = nil
    }

    func repositionForCurrentScreen() {
        guard !isDragging, !islandView.pressPending else { return }
        if freePlacement {
            let rect = islandView.compactRectInScreen(window: self)
            if let target = screen(at: NSPoint(x: rect.midX, y: rect.midY)) ?? preferredScreen() {
                activeScreen = target
                placeFloating(in: target.visibleFrame)
            }
        } else { position(on: preferredScreen()) }
    }

    func updateMousePassthrough(at screenPoint: NSPoint) {
        guard !isDragging, !islandView.pressPending else { return }
        updateActiveScreen(at: screenPoint)
        let inside = islandView.containsScreenPoint(screenPoint, in: self, includeNotification: true)
        ignoresMouseEvents = !inside
    }

    func updateHover(at screenPoint: NSPoint) {
        guard !isDragging, !islandView.pressPending else { return }
        updateActiveScreen(at: screenPoint)
        let inside = islandView.containsScreenPoint(screenPoint, in: self)
        islandView.requestExpanded(inside)
        if !inside { islandView.clearHover() }
    }

    func refreshMotionPreference() {
        islandView.refreshMotionPreference()
    }

    func applyMascotPreference(_ expression: QiyuMascotExpression?) {
        islandView.applyMascotPreference(expression)
    }

    func setMediaArtwork(_ image: NSImage?) {
        islandView.setMediaArtwork(image)
    }

    var onMediaToggle: (() -> Void)? {
        get { islandView.onMediaToggle }
        set { islandView.onMediaToggle = newValue }
    }

    var onMediaPrevious: (() -> Void)? {
        get { islandView.onMediaPrevious }
        set { islandView.onMediaPrevious = newValue }
    }

    var onMediaNext: (() -> Void)? {
        get { islandView.onMediaNext }
        set { islandView.onMediaNext = newValue }
    }

    var onMediaSeek: ((Double) -> Void)? {
        get { islandView.onMediaSeek }
        set { islandView.onMediaSeek = newValue }
    }

    var onMediaToggleMute: (() -> Void)? {
        get { islandView.onMediaToggleMute }
        set { islandView.onMediaToggleMute = newValue }
    }

    var onMediaVolumeAdjust: ((Double) -> Void)? {
        get { islandView.onMediaVolumeAdjust }
        set { islandView.onMediaVolumeAdjust = newValue }
    }

    func applyMediaSession(_ session: QiyuMediaSession?) {
        islandView.applyMediaSession(session)
    }

    func applyNotificationSnapshot(_ snapshot: QiyuNotificationSnapshot?) {
        lastPointerBounds = nil
        islandView.applyNotificationSnapshot(snapshot)
    }

    func setNotificationIcon(_ image: NSImage?) {
        islandView.setNotificationIcon(image)
    }

    func applyWirelessSnapshot(_ snapshot: QiyuWirelessSnapshot?) {
        islandView.applyWirelessSnapshot(snapshot)
    }

    func applyTelemetrySnapshot(_ snapshot: QiyuTelemetrySnapshot?) {
        islandView.applyTelemetrySnapshot(snapshot)
    }

    func applyDailySnapshot(_ snapshot: QiyuDailySnapshot?) {
        islandView.applyDailySnapshot(snapshot)
    }

    func applyProductivitySnapshot(_ snapshot: QiyuProductivitySnapshot?) {
        islandView.applyProductivitySnapshot(snapshot)
    }

    func applyShelfSnapshot(_ snapshot: QiyuShelfSnapshot?) {
        islandView.applyShelfSnapshot(snapshot)
    }

    func applyModulePreferences(_ preferences: QiyuModulePreferences) {
        islandView.applyModulePreferences(preferences)
    }

    var visibleModules: [QiyuModule] {
        islandView.visibleModules
    }

    var onCopyShelfItem: ((String) -> Void)? {
        get { islandView.onCopyShelfItem }
        set { islandView.onCopyShelfItem = newValue }
    }

    var onToggleShelfPin: ((String) -> Void)? {
        get { islandView.onToggleShelfPin }
        set { islandView.onToggleShelfPin = newValue }
    }

    var onDeleteShelfItem: ((String) -> Void)? {
        get { islandView.onDeleteShelfItem }
        set { islandView.onDeleteShelfItem = newValue }
    }

    var onClearShelf: (() -> Void)? {
        get { islandView.onClearShelf }
        set { islandView.onClearShelf = newValue }
    }

    func applyMailSnapshot(_ snapshot: QiyuMailSnapshot?) {
        islandView.applyMailSnapshot(snapshot)
    }

    var onRefreshMail: (() -> Void)? {
        get { islandView.onRefreshMail }
        set { islandView.onRefreshMail = newValue }
    }

    var onCopyMailCode: (() -> Void)? {
        get { islandView.onCopyMailCode }
        set { islandView.onCopyMailCode = newValue }
    }

    var onAddTask: (() -> Void)? {
        get { islandView.onAddTask }
        set { islandView.onAddTask = newValue }
    }

    var onToggleTask: ((String) -> Void)? {
        get { islandView.onToggleTask }
        set { islandView.onToggleTask = newValue }
    }

    var onDeleteTask: ((String) -> Void)? {
        get { islandView.onDeleteTask }
        set { islandView.onDeleteTask = newValue }
    }

    var onFocusToggle: (() -> Void)? {
        get { islandView.onFocusToggle }
        set { islandView.onFocusToggle = newValue }
    }

    var onFocusReset: (() -> Void)? {
        get { islandView.onFocusReset }
        set { islandView.onFocusReset = newValue }
    }

    var onNotificationOpen: (() -> Void)? {
        get { islandView.onNotificationOpen }
        set { islandView.onNotificationOpen = newValue }
    }

    var onNotificationDismiss: (() -> Void)? {
        get { islandView.onNotificationDismiss }
        set { islandView.onNotificationDismiss = newValue }
    }

    var onNotificationClearAll: (() -> Void)? {
        get { islandView.onNotificationClearAll }
        set { islandView.onNotificationClearAll = newValue }
    }

    private func engageKeyboardFocus() {
        keyboardFocused = true
        islandView.setKeyboardFocusMode(true)
        makeKey()
        makeFirstResponder(islandView)
    }

    private func releaseKeyboardFocus() {
        guard keyboardFocused else { return }
        keyboardFocused = false
        islandView.setKeyboardFocusMode(false)
        islandView.setExpanded(false)
        if firstResponder === islandView {
            makeFirstResponder(nil)
        }
        resignKey()
    }

    override func resignKey() {
        keyboardFocused = false
        islandView.setKeyboardFocusMode(false)
        islandView.setExpanded(false)
        super.resignKey()
    }

    private func beginDrag(at press: NSPoint) {
        // Capture the grab point once. An expanded control may be outside the
        // capsule, in which case collapse under the pointer at its center.
        let compact = islandView.compactRectInScreen(window: self)
        let grab = compact.contains(press) ? press : NSPoint(x: compact.midX, y: compact.midY)
        dragAnchor = NSPoint(x: grab.x - compact.minX, y: grab.y - compact.minY)
        ignoresMouseEvents = false
        islandView.collapseForDrag()
        islandView.displayIfNeeded()
        backdrop.isHidden = true
    }

    private func drag(to point: NSPoint) {
        guard let anchor = dragAnchor, let screen = screen(at: point) ?? activeScreen else { return }
        activeScreen = screen
        let work = screen.visibleFrame
        let compact = islandView.compactRectInScreen(window: self)
        let clamped = PanelBridge.clampWindow(
            windowX: point.x - anchor.x, windowY: point.y - anchor.y,
            windowWidth: compact.width, windowHeight: compact.height,
            workX: work.minX, workY: work.minY, workWidth: work.width, workHeight: work.height
        )
        let next = NSPoint(x: clamped.x - (compact.minX - frame.minX),
                           y: clamped.y - (compact.minY - frame.minY))
        if hypot(next.x - frame.minX, next.y - frame.minY) >= 0.25 { setFrameOrigin(next) }
    }

    private func endDrag(at screenPoint: NSPoint) {
        guard isDragging else { return }
        drag(to: screenPoint)
        defer {
            dragAnchor = nil
            backdrop.isHidden = false
            lastPointerBounds = nil
            updateMousePassthrough(at: screenPoint)
        }
        guard let screen = screen(at: screenPoint) ?? activeScreen else { return }
        activeScreen = screen
        let work = screen.visibleFrame
        let nearest = PanelBridge.nearestDock(
            workX: work.minX, workY: screen.frame.maxY - work.maxY,
            workWidth: work.width, workHeight: work.height,
            pointerX: screenPoint.x, pointerY: screen.frame.maxY - screenPoint.y
        )
        if let nearest { changeDock(nearest) }
        else { placeFloating(in: work) }
    }

    private func placeFloating(in work: NSRect) {
        let capsule = islandView.compactRectInScreen(window: self)
        let fit = PanelBridge.floating(work: work, capsule: capsule, dock: dock, scale: scale)
        freePlacement = true
        // This is a temporary growth direction, not a change to the user's dock preference.
        dock = fit.dock
        islandView.setDock(dock)
        islandView.setFloatingShift(x: fit.shiftX, y: fit.shiftY)
        let next = NSPoint(x: work.minX + fit.window.x, y: work.maxY - fit.window.y - frame.height)
        if hypot(next.x - frame.minX, next.y - frame.minY) >= 0.5 { setFrameOrigin(next) }
    }

    // Use the production press/move/release path without posting system events.
    private func runDragSmokeTest(work: NSRect) -> Bool {
        let view = islandView
        view.setProgressForVisual(0)
        let capsule = view.compactRectInScreen(window: self)
        var dragFrame: Data?
        let incoming = QiyuNotificationSnapshot(items: [QiyuNotificationItem(
            id: "drag-test", sourceId: "fixture", appName: "Chat", title: "Private",
            body: "Private", receivedAtMs: 1, priority: .normal, hasAppIcon: false
        )], previewMode: .hidden, doNotDisturb: false)
        let start = NSPoint(x: capsule.midX + 6, y: capsule.midY - 4)
        view.requestExpanded(true)
        view.armPress(at: start)
        view.movePress(to: NSPoint(x: start.x + 2, y: start.y))
        pumpRunLoop(for: QiyuTokens.hoverIntentMs / 1000 + 0.03)
        guard !isDragging, view.currentProgress == 0, !keyboardFocused else { return false }
        for step in 0..<32 {
            let point = NSPoint(x: work.midX + CGFloat(step) * 2, y: work.midY + CGFloat(step))
            view.movePress(to: point)
            view.requestExpanded(true)
            let actual = view.islandRectInScreen(window: self)
            guard isDragging, !ignoresMouseEvents, view.currentProgress == 0,
                  abs(actual.midX + 6 - point.x) < 1.1, abs(actual.midY - 4 - point.y) < 1.1 else { return false }
            if step == 8 { view.applyMediaSession(IslandView.smokeMedia) }
            if step == 16 { view.applyNotificationSnapshot(incoming) }
            guard let rendered = view.pngData(), dragFrame == nil || rendered == dragFrame else {
                print("QIYU_DRAG_FRAME_CHANGED step=\(step)")
                return false
            }
            dragFrame = rendered
            let settled = frame.origin
            view.movePress(to: point)
            guard frame.origin == settled else { return false }
        }
        let end = NSPoint(x: work.midX, y: work.midY)
        view.finishPress(at: end, local: .zero)
        view.requestExpanded(true)
        pumpRunLoop(for: QiyuTokens.hoverIntentMs / 1000 + 0.05)
        guard !isDragging, freePlacement, view.currentProgress == 0, !keyboardFocused,
              view.compactActivity == "message" else { return false }
        view.applyNotificationSnapshot(nil)
        guard view.compactActivity == "playing" else { return false }
        view.applyMediaSession(nil)
        view.requestExpanded(false)
        view.armPress(at: end)
        view.finishPress(at: end, local: .zero)
        guard keyboardFocused else { return false }
        releaseKeyboardFocus()
        view.setProgressForVisual(0)
        view.armPress(at: end)
        let edge = NSPoint(x: work.midX, y: work.maxY - 12)
        view.movePress(to: edge)
        view.finishPress(at: edge, local: .zero)
        view.requestExpanded(false)
        guard !isDragging && !freePlacement && dock == .top else { return false }
        // A free drop just outside the snap zone must keep the overview and
        // shifted controls on the usable display. Also simulate a lost press.
        let corner = NSPoint(x: work.minX + 96, y: work.minY + 100)
        let from = view.compactRectInScreen(window: self)
        view.armPress(at: NSPoint(x: from.midX, y: from.midY))
        view.movePress(to: corner)
        view.finishPress(at: corner, local: .zero)
        guard freePlacement, dock == .bottom, !view.pressPending else { return false }
        view.setProgressForVisual(1)
        view.toggleOverview(animated: false)
        let expanded = view.islandRectInScreen(window: self)
        guard work.insetBy(dx: -2, dy: -2).contains(expanded) else {
            print("QIYU_DRAG_OVERFLOW \(expanded) work=\(work)")
            return false
        }
        view.toggleOverview(animated: false)
        view.setProgressForVisual(0)
        view.armPress(at: corner)
        view.movePress(to: end)
        guard isDragging else { return false }
        suspend()
        resume()
        guard !isDragging, !view.pressPending, !backdrop.isHidden else { return false }
        let restored = view.compactRectInScreen(window: self)
        let click = NSPoint(x: restored.midX, y: restored.midY)
        updateMousePassthrough(at: click)
        guard !ignoresMouseEvents else { return false }
        view.armPress(at: click)
        view.finishPress(at: click, local: .zero)
        guard keyboardFocused else { return false }
        releaseKeyboardFocus()
        view.setProgressForVisual(0)
        changeDock(.top)
        for side in [QiyuDock.left, .right] {
            changeDock(side)
            let origin = view.compactRectInScreen(window: self)
            let destination = NSPoint(x: work.midX, y: work.minY + 92)
            view.armPress(at: NSPoint(x: origin.midX, y: origin.midY))
            view.movePress(to: destination)
            view.finishPress(at: destination, local: .zero)
            let dropped = view.compactRectInScreen(window: self)
            view.setProgressForVisual(1)
            let shortPage = view.islandRectInScreen(window: self)
            guard freePlacement, shortPage.insetBy(dx: -0.01, dy: -0.01).contains(dropped),
                  work.insetBy(dx: -2, dy: -2).contains(shortPage) else { return false }
            view.setProgressForVisual(0)
            view.requestExpanded(false)
        }
        changeDock(.top)
        print("QIYU_DRAG_OK stableFrames=32 edgeFit=ok interrupted=ok sides=ok")
        return true
    }

    /// Deterministic shell smoke test used by scripts/macos-smoke.sh.
    /// It exercises the same hit-region and drag/snap code paths as the UI.
    func runSmokeTest() -> Bool {
        func fail(_ reason: String) -> Bool {
            print("QIYU_SMOKE_FAIL: \(reason)")
            return false
        }
        guard let screen = activeScreen else { return fail("no active screen") }
        guard QiyuFonts.font(size: 12).fontName.lowercased().contains("inter") else {
            return fail("Inter font is not registered")
        }
        guard BluetoothDeviceManager.smokeTest() else {
            return fail("Bluetooth battery parsing failed")
        }
        let island = islandView.islandRectInScreen(window: self)
        updateMousePassthrough(at: NSPoint(x: island.midX, y: island.midY))
        guard !ignoresMouseEvents else { return fail("inside hit region ignored") }
        updateMousePassthrough(at: NSPoint(x: island.minX + 1, y: island.maxY - 1))
        guard ignoresMouseEvents else { return fail("transparent capsule corner captured") }

        let outside = NSPoint(x: screen.frame.minX + 2, y: screen.frame.minY + 2)
        updateMousePassthrough(at: outside)
        guard ignoresMouseEvents else { return fail("outside hit region captured") }

        let beforeOffset = islandView.currentIslandRect
        islandView.setOledOffset(QiyuOffset(x: 1, y: 0))
        guard islandView.currentIslandRect.minX > beforeOffset.minX else {
            return fail("OLED offset did not move hit region")
        }
        islandView.setOledOffset(QiyuOffset(x: 0, y: 0))

        let work = screen.visibleFrame
        guard runDragSmokeTest(work: work) else { return fail("compact drag, click or release") }
        guard dock == .top else { return fail("top snap did not select top") }
        let placement = PanelBridge.placement(
            workX: work.minX,
            workY: screen.frame.maxY - work.maxY,
            workWidth: work.width,
            workHeight: work.height,
            dock: .top,
            scale: scale
        )
        let expectedY = screen.frame.maxY - (placement.window.y + placement.window.height)
        guard abs(frame.minX - placement.window.x) < 1.0,
              abs(frame.minY - expectedY) < 1.0 else {
            return fail("scaled top placement mismatch")
        }
        if islandView.isReducedMotion {
            islandView.setProgressForVisual(0)
            islandView.setExpanded(true)
            guard abs(islandView.currentProgress - 1) < 0.0001,
                  !islandView.isAnimating else {
                return fail("reduced motion did not resolve expansion immediately")
            }
            islandView.setExpanded(false)
            guard abs(islandView.currentProgress) < 0.0001,
                  !islandView.isAnimating else {
                return fail("reduced motion did not resolve collapse immediately")
            }
        } else {
            islandView.cancelPress()
            islandView.setProgressForVisual(0)
            islandView.setExpanded(true)
            pumpRunLoop(for: 0.08)
            guard islandView.currentProgress > 0.01 else {
                return fail("expansion did not begin")
            }

            islandView.setProgressForVisual(0)
            islandView.setExpanded(true)
            pumpRunLoop(for: 0.08)
            let interruptedAt = islandView.currentProgress
            guard interruptedAt > 0.01, interruptedAt < 0.99 else {
                return fail("expansion did not reach an interruptible midpoint")
            }
            islandView.setExpanded(false)
            let reverseDeadline = Date().addingTimeInterval(0.12)
            while islandView.currentProgress == interruptedAt, Date() < reverseDeadline {
                pumpRunLoop(for: 0.01)
            }
            guard islandView.currentProgress > 0.001,
                  islandView.currentProgress < interruptedAt else {
                return fail(
                    "reversed transition jumped or failed to move " +
                    "(\(interruptedAt) -> \(islandView.currentProgress))"
                )
            }
            islandView.setProgressForVisual(0)

            // Measure the same expansion and sustained redraws against a live
            // waveform. Static module pages no longer run a perpetual timer.
            islandView.applyMediaSession(IslandView.smokeMedia)
            islandView.beginFrameProbe()
            islandView.setExpanded(true)
            pumpRunLoop(for: 0.9)
            let frameStats = islandView.endFrameProbe()
            print(
                String(
                    format: "QIYU_FRAME_BASELINE frames=%d p95=%.2fms render95=%.2fms max=%.2fms",
                    frameStats.frames,
                    frameStats.p95IntervalMs,
                    frameStats.p95RenderMs,
                    frameStats.maxIntervalMs
                )
            )
            let renderBudget = QiyuLocale.current == .zhCn ? 18.0 : 15.0
            guard frameStats.frames > 0,
                  (islandView.accessibilityChildren()?.count ?? 0) >= 5 else {
                return fail("frame-time baseline regressed")
            }
            if ProcessInfo.processInfo.environment["QIYU_STRICT_FRAME_BASELINE"] == "1" {
                guard frameStats.frames >= 40,
                      frameStats.p95IntervalMs <= 30.0,
                      frameStats.p95RenderMs <= renderBudget,
                      islandView.isAnimating else {
                    return fail("strict frame-time baseline regressed")
                }
            }

            islandView.applyMediaSession(nil)
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.08)
            guard !islandView.isAnimating else { return fail("idle page kept redrawing") }
            islandView.selectModule(.focus)
            guard islandView.currentModule == .focus,
                  islandView.isModuleAnimating else {
                return fail("module switch animation did not start")
            }
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
            guard !islandView.isModuleAnimating else {
                return fail("module switch animation did not settle")
            }

            let initialFocusState = islandView.primaryActive(for: .focus)
            guard islandView.performKeyboardAction(keyCode: 49) else {
                return fail("Space key action was not accepted")
            }
            let toggledFocusState = islandView.primaryActive(for: .focus)
            guard toggledFocusState != initialFocusState else {
                return fail("Space did not toggle module primary state")
            }
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)

            islandView.selectModule(.tasks)
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
            islandView.selectModule(.focus)
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
            guard islandView.primaryActive(for: .focus) == toggledFocusState else {
                return fail("module primary state was not retained")
            }

            let expectedNext = islandView.currentModule.next(in: islandView.visibleModules)
            guard islandView.performKeyboardAction(keyCode: 48),
                  islandView.currentModule == expectedNext else {
                return fail("Tab did not cycle modules")
            }
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
            guard islandView.performKeyboardAction(keyCode: 20),
                  islandView.currentModule == .tasks else {
                return fail("number key 3 did not select Tasks")
            }
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
            guard islandView.performKeyboardAction(keyCode: 21),
                  islandView.currentModule == .today else {
                return fail("number key 4 did not select Today")
            }
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
            guard islandView.performKeyboardAction(keyCode: 18),
                  islandView.currentModule == .music else {
                return fail("number key 1 did not select Music")
            }
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
            var shelfPreferences = QiyuModulePreferences.standard
            shelfPreferences.setEnabled(true, for: .shelf)
            islandView.applyModulePreferences(shelfPreferences)
            guard islandView.performKeyboardAction(keyCode: 23),
                  islandView.currentModule == .shelf else {
                return fail("number key 5 did not select Shelf")
            }
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
            shelfPreferences.setEnabled(true, for: .mail)
            islandView.applyModulePreferences(shelfPreferences)
            guard islandView.performKeyboardAction(keyCode: 22),
                  islandView.currentModule == .mail else {
                return fail("number key 6 did not select Mail")
            }
            pumpRunLoop(for: QiyuTokens.moduleSwitchMs / 1000.0 + 0.04)
        }

        engageKeyboardFocus()
        guard canBecomeKey, firstResponder === islandView else {
            return fail("keyboard focus was not transferred to the island")
        }
        guard islandView.performKeyboardAction(keyCode: 53), !canBecomeKey else {
            return fail("Escape did not release keyboard focus")
        }
        pumpRunLoop(for: 0.25)

        islandView.setProgressForVisual(0)
        islandView.setOledOffset(QiyuOffset(x: 0, y: 0))
        islandView.displayIfNeeded()
        let idleFrames = islandView.renderedFrames
        pumpRunLoop(for: 0.7)
        guard islandView.renderedFrames == idleFrames else {
            return fail("static state redrew unexpectedly")
        }
        guard !islandView.isAnimating else { return fail("animation timer still active") }

        guard islandView.runAdaptiveLayoutSmokeTest() else { return fail("adaptive placement, resizing or hit targets") }
        guard islandView.runDeckSmokeTest() else { return fail("deck settings, navigation or playback hit targets") }
        guard islandView.runNotificationSmokeTest() else {
            return fail("notification banner hit-testing failed")
        }
        guard islandView.runProductivityHitSmokeTest() else {
            return fail("productivity controls hit-testing failed")
        }
        guard islandView.runShelfHitSmokeTest() else {
            return fail("shelf controls hit-testing failed")
        }
        guard islandView.runMailHitSmokeTest() else {
            return fail("mail controls hit-testing failed")
        }

        suspend()
        guard !isVisible else { return fail("suspend left panel visible") }
        resume()
        guard isVisible else { return fail("resume left panel hidden") }
        return true
    }

    private func pumpRunLoop(for duration: TimeInterval) {
        let deadline = Date().addingTimeInterval(duration)
        while Date() < deadline {
            RunLoop.main.run(
                mode: .default,
                before: min(deadline, Date().addingTimeInterval(0.02))
            )
        }
    }

    func exportVisualFixtures(to directory: URL) -> Bool {
        do {
            try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
            let pixelScale = CGFloat(Double(ProcessInfo.processInfo.environment["QIYU_CAPTURE_SCALE"] ?? "1") ?? 1.0)
            islandView.setProgressForVisual(0)
            guard let collapsed = islandView.pngData(pixelScale: pixelScale) else { return false }
            try collapsed.write(to: directory.appendingPathComponent("collapsed.png"))
            islandView.setProgressForVisual(1)
            if ProcessInfo.processInfo.environment["QIYU_OVERVIEW"] == "1" {
                islandView.toggleOverview(animated: false)
            }
            guard let expanded = islandView.pngData(pixelScale: pixelScale) else { return false }
            try expanded.write(to: directory.appendingPathComponent("expanded.png"))
            return true
        } catch {
            print("QIYU_VISUAL_ERROR: \(error)")
            return false
        }
    }

    func suspend() {
        if isDragging { freePlacement = true }
        dragAnchor = nil
        backdrop.isHidden = false
        islandView.cancelPress()
        stopScreenTracking()
        islandView.suspendMascotAnimation()
        ignoresMouseEvents = true
        orderOut(nil)
    }

    func resume() {
        orderFrontRegardless()
        startScreenTracking()
        islandView.resumeMascotAnimation()
        if freePlacement { repositionForCurrentScreen() }
        else { position(on: activeScreen ?? preferredScreen()) }
    }

    func changeDock(_ newDock: QiyuDock) {
        freePlacement = false
        islandView.setFloatingShift(x: 0, y: 0)
        dock = newDock
        islandView.setDock(newDock)
        position(on: activeScreen ?? preferredScreen())
        onDockChanged?(newDock)
    }

    private func updateOledOffset() {
        let enabled = ProcessInfo.processInfo.environment["QIYU_OLED_SHIFT"] != "0"
        let offset = enabled ? PanelBridge.oledOffset(seconds: Date().timeIntervalSince1970) : QiyuOffset(x: 0, y: 0)
        islandView.setOledOffset(offset)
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
    private var theme: QiyuActiveTheme
    private let scale: CGFloat
    private var hoveredControl: String?
    private var glance: QiyuGlance?
    private var clockText = "--:--"
    private var minute: Int?
    private var collapsedScene: QiyuScene
    private var expandedScene: QiyuScene
    private var outgoingModuleScene: QiyuScene?
    private var outgoingDetailScene: QiyuScene?
    private var module: QiyuModule
    private var primaryState: [QiyuModule: Bool]
    private var moduleProgress: CGFloat = 1
    private var resizeStart = QiyuPageInsets.zero
    private var targetInsets: QiyuPageInsets {
        if showingOverview { return .zero }
        return (detailScene(for: module) ?? expandedScene).pageInsets ?? .zero
    }
    private var pageInsets: QiyuPageInsets {
        resizeStart.interpolated(to: targetInsets, progress: moduleProgress)
    }
    private var floatingShift = NSPoint.zero
    private var pageOriginX: CGFloat { oledOffset.x + floatingShift.x }
    private var noticeOriginY: CGFloat { oledOffset.y + floatingShift.y }
    // When a side page gets shorter its inset absorbs the edge correction.
    private var pageTranslationY: CGFloat {
        let insets = pageInsets
        let shift = floatingShift.y
        return insets.top + max(0, shift - insets.top) + min(0, shift + insets.bottom)
    }
    private var pageOriginY: CGFloat { oledOffset.y + pageTranslationY }

    func setFloatingShift(x: CGFloat, y: CGFloat) {
        floatingShift = NSPoint(x: x, y: y)
        needsDisplay = true
    }

    private var moduleAnimation: Timer?
    private var moduleAnimationStartedAt = Date()
    private var keepsExpandedForKeyboard = false
    private var collapsedPlacement: QiyuPanelPlacement
    private var expandedPlacement: QiyuPanelPlacement
    private var progress: CGFloat = 0
    private var targetProgress: CGFloat = 0
    private var animation: Timer?
    private var animationStartedAt = Date()
    private var mascotScene: QiyuScene
    private var mascotExpression: QiyuMascotExpression
    private let mascotEnvironmentPinned: Bool
    private var hasMascotOverride: Bool
    private var mascotAnimation: Timer?
    private var barSeconds: TimeInterval?
    private var compactPlaying = false
    private var previousGlance: QiyuScene?
    private var activityStart: TimeInterval = 0
    private var activityProgress: CGFloat = 1
    private var headsetNotice: QiyuWirelessDevice?
    private var headsetExpiry: Timer?
    private var dragArtwork: NSImage?
    private let fixtureMode = ProcessInfo.processInfo.environment["QIYU_VISUAL_DIR"] != nil
    private var mascotEpoch = Date()
    private var mascotPaused = false
    private var hoverIntent: Timer?
    private(set) var reduceMotion: Bool
    private var expressionReset: DispatchWorkItem?
    private var mediaArtwork: NSImage?
    private var mediaSession: QiyuMediaSession?
    private var mediaSeekPreviewMs: Double?
    private var isSeekingMedia = false
    private var mediaPositionAnchor: (key: String, positionMs: Double, uptime: TimeInterval)?
    private var lastMediaSceneRefreshAt: TimeInterval = 0
    private var notificationSnapshot: QiyuNotificationSnapshot?
    private var notificationScene: QiyuScene?
    private var notificationIcon: NSImage?
    private var notificationClickArmed = false
    private var wirelessSnapshot: QiyuWirelessSnapshot?
    private var wirelessScene: QiyuScene?
    private var telemetrySnapshot: QiyuTelemetrySnapshot?
    private var telemetryScene: QiyuScene?
    private var temporalScene: QiyuScene?
    private var dailySnapshot: QiyuDailySnapshot?
    private var todayScene: QiyuScene?
    private var productivitySnapshot: QiyuProductivitySnapshot?
    private var tasksScene: QiyuScene?
    private var focusScene: QiyuScene?
    private var shelfSnapshot: QiyuShelfSnapshot?
    private var shelfScene: QiyuScene?
    private var mailSnapshot: QiyuMailSnapshot?
    private var mailScene: QiyuScene?
    private var modulePreferences: QiyuModulePreferences
    private var showingOverview = false
    private var outgoingOverview = false
    private var frameProbeTimestamps: [TimeInterval] = []
    private var frameProbeRenderMs: [Double] = []
    private var frameProbeActive = false
    private var trackingArea: NSTrackingArea?
    private(set) var renderedFrames = 0
    private var oledOffset = QiyuOffset(x: 0, y: 0)
    private var dragStart: NSPoint?
    private var pressedExpanded = false
    private var isDragging = false
    private var awaitingPointerExit = false
    var pressPending: Bool { dragStart != nil }
    var onDragBegan: ((NSPoint) -> Void)?
    var onDragMoved: ((NSPoint) -> Void)?
    var onDragEnded: ((NSPoint) -> Void)?
    var onRequestThemeEditor: (() -> Void)?
    var onRequestSettings: (() -> Void)?
    var onEngageKeyboardFocus: (() -> Void)?
    var onExitKeyboardFocus: (() -> Void)?
    var onMediaToggle: (() -> Void)?
    var onMediaPrevious: (() -> Void)?
    var onMediaNext: (() -> Void)?
    var onMediaSeek: ((Double) -> Void)?
    var onMediaToggleMute: (() -> Void)?
    var onMediaVolumeAdjust: ((Double) -> Void)?
    var onNotificationOpen: (() -> Void)?
    var onNotificationDismiss: (() -> Void)?
    var onNotificationClearAll: (() -> Void)?
    var onAddTask: (() -> Void)?
    var onToggleTask: ((String) -> Void)?
    var onDeleteTask: ((String) -> Void)?
    var onFocusToggle: (() -> Void)?
    var onFocusReset: (() -> Void)?
    var onCopyShelfItem: ((String) -> Void)?
    var onToggleShelfPin: ((String) -> Void)?
    var onDeleteShelfItem: ((String) -> Void)?
    var onClearShelf: (() -> Void)?
    var onRefreshMail: (() -> Void)?
    var onCopyMailCode: (() -> Void)?
    var onVisualUpdate: ((NSRect, CGFloat) -> Void)?

    init(frame: NSRect, dock: QiyuDock, scale: CGFloat, theme: QiyuActiveTheme) {
        let mascotOverride = QiyuMascotExpression.environmentOverride
        let mascotPreference = QiyuSettingsStore.mascot.expression
        let mascotExpression = mascotOverride ?? mascotPreference ?? .idle
        let preferences = QiyuSettingsStore.modulePreferences
        let requestedModule = QiyuModule.environmentOverride
            ?? preferences.visibleModules.first
            ?? .music
        let initialModule = preferences.selectedModule(requestedModule)
        self.dock = dock
        self.theme = theme
        self.scale = scale
        self.modulePreferences = preferences
        module = initialModule
        primaryState = Dictionary(
            uniqueKeysWithValues: QiyuModule.allCases.map { ($0, false) }
        )
        self.mascotExpression = mascotExpression
        self.mascotEnvironmentPinned = mascotOverride != nil
        self.hasMascotOverride = mascotOverride != nil || mascotPreference != nil
        reduceMotion = QiyuMotionPreferences.reduceMotion
        collapsedScene = SceneBridge.scene(.collapsed, dock: dock)
        expandedScene = SceneBridge.scene(
            .expanded,
            dock: dock,
            module: initialModule,
            primaryActive: false,
            preferences: preferences
        )
        mascotScene = SceneBridge.mascot(dock: dock, expression: mascotExpression, seconds: 0)
        collapsedPlacement = PanelBridge.placement(
            workX: 0,
            workY: 0,
            workWidth: QiyuTokens.canvasWidth * scale,
            workHeight: QiyuTokens.canvasHeight * scale,
            dock: dock,
            mode: .collapsed,
            scale: scale
        )
        expandedPlacement = PanelBridge.placement(
            workX: 0,
            workY: 0,
            workWidth: QiyuTokens.canvasWidth * scale,
            workHeight: QiyuTokens.canvasHeight * scale,
            dock: dock,
            mode: .expanded,
            scale: scale
        )
        super.init(frame: frame)
        refreshClock()
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) is not supported")
    }

    override var isFlipped: Bool { true }
    override var acceptsFirstResponder: Bool { true }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    override func isAccessibilityElement() -> Bool { true }

    override func accessibilityRole() -> NSAccessibility.Role? { .group }

    override func accessibilityLabel() -> String? {
        L10n.text("Qiyu Next Island")
    }

    override func accessibilityHelp() -> String? {
        L10n.text("Module navigation")
    }

    override func accessibilityChildren() -> [Any]? {
        guard progress > 0.35 else { return [] }
        var children: [Any] = []
        for module in modulePreferences.visibleModules {
            guard let frame = accessibilityFrame(forSceneID: "nav-hit-" + module.key) else { continue }
            let item = IslandAccessibilityAction(
                role: .button,
                label: module.title,
                help: !showingOverview && currentModule == module ? L10n.text("Selected") : nil,
                frame: frame
            ) { [weak self] in
                self?.selectModule(module)
            }
            children.append(item)
        }
        if let frame = accessibilityFrame(forSceneID: "overview-hit") {
            children.append(IslandAccessibilityAction(role: .button, label: L10n.text("System & devices"),
                help: showingOverview ? L10n.text("Selected") : nil, frame: frame) { [weak self] in
                self?.toggleOverview()
            })
        }
        if let frame = accessibilityFrame(forSceneID: "settings-hit") {
            children.append(IslandAccessibilityAction(role: .button, label: L10n.text("Qiyu Settings"),
                                                      help: nil, frame: frame) { [weak self] in self?.onRequestSettings?() })
        }
        if showingOverview { return children }
        let primary = ["media-toggle", "focus-toggle-hit", "task-add-hit", "shelf-copy-0", "mail-copy-code-hit", "mail-refresh-hit"]
        if let frame = primary.compactMap({ accessibilityFrame(forSceneID: $0) }).first {
            let item = IslandAccessibilityAction(
                role: .button,
                label: L10n.text("Primary action"),
                help: currentModule.title,
                frame: frame
            ) { [weak self] in
                self?.togglePrimaryAction()
            }
            children.append(item)
        }
        return children
    }

    private func accessibilityFrame(
        forSceneID id: String,
        minimumHeight: CGFloat = 0
    ) -> NSRect? {
        guard let window else { return nil }
        let candidates = (detailScene(for: module)?.elements ?? []) + expandedScene.elements
        guard let element = candidates.first(where: { $0.id == id }) else {
            return nil
        }
        let local = NSRect(
            x: CGFloat(element.x) * scale + pageOriginX * scale,
            y: (CGFloat(element.y) + pageOriginY) * scale,
            width: max(1, CGFloat(element.width) * scale),
            height: max(minimumHeight, CGFloat(element.height) * scale)
        )
        let windowRect = convert(local, to: nil)
        return window.convertToScreen(windowRect)
    }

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
        return islandOutline.contains(local) || notificationContains(local) ? self : nil
    }

    override func mouseEntered(with event: NSEvent) {
        guard !isDragging, !pressPending, !awaitingPointerExit, islandOutline.contains(convert(event.locationInWindow, from: nil)) else { return }
        requestExpanded(true)
        showTransientExpression(.curious, duration: 0.8)
    }

    override func mouseExited(with event: NSEvent) {
        clearHover()
        guard !keepsExpandedForKeyboard else { return }
        if !isDragging && !pressPending {
            if awaitingPointerExit, let window, containsScreenPoint(NSEvent.mouseLocation, in: window) { return }
            requestExpanded(false)
            setMascotExpression(.idle)
        }
    }

    func clearHover() {
        guard hoveredControl != nil else { return }
        hoveredControl = nil
        toolTip = nil
        needsDisplay = true
    }

    override func mouseMoved(with event: NSEvent) {
        guard !isDragging, !pressPending else { return }
        let local = convert(event.locationInWindow, from: nil)
        requestExpanded(islandOutline.contains(local))
        guard progress > 0.9 else { return }
        let scenePoint = NSPoint(x: local.x / scale - pageOriginX, y: local.y / scale - pageOriginY)
        let controls = (detailScene(for: module)?.elements ?? []) + expandedScene.elements
        let hovered = controls.first { item in
            item.id != "main-card" && (!showingOverview || item.id.hasPrefix("nav-hit-") ||
                item.id == "overview-hit" || item.id == "settings-hit") &&
                (item.opacity == 0 || item.id.hasSuffix("-hit") || item.id == "media-toggle") &&
                NSRect(x: item.x, y: item.y, width: item.width, height: item.height).contains(scenePoint)
        }?.id
        if hovered != hoveredControl {
            hoveredControl = hovered
            switch hovered {
            case "overview-hit": toolTip = L10n.text("System & devices") + "  (0)"
            case "settings-hit": toolTip = L10n.text("Qiyu Settings")
            default: toolTip = visibleModules.first { "nav-hit-" + $0.key == hovered }?.title
            }
            needsDisplay = true
        }
    }

    override func rightMouseDown(with event: NSEvent) {
        let local = convert(event.locationInWindow, from: nil)
        guard islandOutline.contains(local) else { return }
        onRequestThemeEditor?()
    }

    override func scrollWheel(with event: NSEvent) {
        guard !showingOverview, module == .music, mediaSession != nil, progress > 0.8 else {
            super.scrollWheel(with: event)
            return
        }
        let amount = event.scrollingDeltaY > 0 ? 0.04 : -0.04
        onMediaVolumeAdjust?(amount)
    }

    override func mouseDown(with event: NSEvent) {
        let local = convert(event.locationInWindow, from: nil)
        if notificationContains(local) {
            notificationClickArmed = true
            return
        }
        guard islandOutline.contains(local) else { return }
        cancelHoverIntent()
        if let position = mediaSeekPosition(at: local) {
            onEngageKeyboardFocus?()
            isSeekingMedia = true
            updateMediaSeekPreview(position)
            return
        }
        armPress(at: NSEvent.mouseLocation)
    }

    func cancelPress() {
        dragStart = nil
        dragArtwork = nil
        isDragging = false
        awaitingPointerExit = false
        notificationClickArmed = false
        if isSeekingMedia {
            isSeekingMedia = false
            mediaSeekPreviewMs = nil
            expandedScene = sceneForModule(.music)
        }
        cancelHoverIntent()
        if !keepsExpandedForKeyboard { setProgressForVisual(0) }
        refreshGlance()
    }

    func armPress(at point: NSPoint) {
        cancelHoverIntent()
        awaitingPointerExit = false
        pressedExpanded = progress > 0.8
        dragStart = point
        // Freeze an in-flight hover while deciding between a click and a drag.
        animation?.invalidate()
        animation = nil
        targetProgress = progress
    }

    override func mouseDragged(with event: NSEvent) {
        if isSeekingMedia {
            let local = convert(event.locationInWindow, from: nil)
            if let position = mediaSeekPosition(at: local, requiresHit: false) {
                updateMediaSeekPreview(position)
            }
            return
        }
        movePress(to: NSEvent.mouseLocation)
    }

    func movePress(to point: NSPoint) {
        guard let start = dragStart else { return }
        if !isDragging {
            guard hypot(point.x - start.x, point.y - start.y) > 4 else { return }
            isDragging = true
            clearHover()
            onExitKeyboardFocus?()
            onDragBegan?(start)
        }
        onDragMoved?(point)
    }

    override func mouseUp(with event: NSEvent) {
        if notificationClickArmed {
            notificationClickArmed = false
            handleNotificationClick(at: convert(event.locationInWindow, from: nil))
            return
        }
        if isSeekingMedia {
            let position = mediaSeekPreviewMs
            isSeekingMedia = false
            mediaSeekPreviewMs = nil
            if let position {
                onMediaSeek?(position)
            }
            expandedScene = sceneForModule(.music)
            needsDisplay = true
            showTransientExpression(.happy, duration: 0.75)
            return
        }
        finishPress(at: NSEvent.mouseLocation, local: convert(event.locationInWindow, from: nil))
    }

    func finishPress(at point: NSPoint, local: NSPoint) {
        guard dragStart != nil else { return }
        if !isDragging { movePress(to: point) }
        dragStart = nil
        if isDragging {
            onDragEnded?(point)
            isDragging = false
            dragArtwork = nil
            awaitingPointerExit = window.map { containsScreenPoint(point, in: $0) } ?? false
            refreshGlance()
            if compactPlaying { startMascotAnimation() }
            needsDisplay = true
            return
        }
        onEngageKeyboardFocus?()
        setExpanded(true)
        if pressedExpanded { handleNonDragClick(at: local) }
        showTransientExpression(.happy, duration: 0.75)
    }

    override func keyDown(with event: NSEvent) {
        guard performKeyboardAction(keyCode: event.keyCode, modifiers: event.modifierFlags) else {
            super.keyDown(with: event)
            return
        }
    }

    func collapseForDrag() {
        dragArtwork = mediaArtwork
        showingOverview = false
        cancelHoverIntent()
        animation?.invalidate()
        animation = nil
        stopModuleAnimation()
        outgoingModuleScene = nil
        outgoingDetailScene = nil
        moduleProgress = 1
        stopMascotAnimation()
        targetProgress = 0
        progress = 0
        needsDisplay = true
    }

    // Reuse the module crossfade for row insertions and removals. Retarget
    // from the current interpolated outline, even during a rapid second edit.
    private func updateDetail(_ update: () -> Void) {
        let old = detailScene(for: module)
        let oldTarget = targetInsets
        let start = pageInsets
        update()
        if oldTarget != targetInsets && progress > 0.9 && !reduceMotion && !fixtureMode {
            clearHover()
            resizeStart = start
            outgoingOverview = false
            outgoingModuleScene = expandedScene
            outgoingDetailScene = old
            moduleProgress = 0
            startModuleAnimation()
        }
        needsDisplay = true
    }

    func applyProductivitySnapshot(_ snapshot: QiyuProductivitySnapshot?) {
        updateDetail {
            productivitySnapshot = snapshot
            refreshGlance()
            if let json = snapshot?.jsonString {
                tasksScene = SceneBridge.tasksScene(dock: dock, snapshotJSON: json)
                focusScene = SceneBridge.focusScene(dock: dock, snapshotJSON: json)
            } else {
                tasksScene = nil
                focusScene = nil
            }
        }
    }

    func applyShelfSnapshot(_ snapshot: QiyuShelfSnapshot?) {
        updateDetail {
            shelfSnapshot = snapshot
            if let json = snapshot?.jsonString {
                shelfScene = SceneBridge.shelfScene(dock: dock, snapshotJSON: json)
            } else {
                shelfScene = nil
            }
        }
    }

    func applyMailSnapshot(_ snapshot: QiyuMailSnapshot?) {
        updateDetail {
            mailSnapshot = snapshot
            if let json = snapshot?.jsonString {
                mailScene = SceneBridge.mailScene(dock: dock, snapshotJSON: json)
            } else {
                mailScene = nil
            }
        }
    }

    func applyModulePreferences(_ preferences: QiyuModulePreferences) {
        modulePreferences = preferences.normalized()
        refreshGlance()
        stopModuleAnimation()
        outgoingModuleScene = nil
        outgoingDetailScene = nil
        moduleProgress = 1
        module = modulePreferences.selectedModule(module)
        expandedScene = sceneForModule(module)
        needsDisplay = true
    }

    var visibleModules: [QiyuModule] {
        modulePreferences.visibleModules
    }

    func selectModule(_ newModule: QiyuModule, animated: Bool = true) {
        showPage(newModule, overview: false, animated: animated)
    }

    func toggleOverview(animated: Bool = true) {
        showPage(module, overview: !showingOverview, animated: animated)
    }

    private func showPage(_ newModule: QiyuModule, overview: Bool, animated: Bool) {
        guard (newModule != module || overview != showingOverview),
              modulePreferences.isEnabled(newModule) else { return }
        resizeStart = pageInsets
        outgoingOverview = showingOverview
        showingOverview = overview
        if overview {
            refreshOverview()
            startMascotAnimation()
        }
        let outgoing = expandedScene
        let outgoingDetail = detailScene(for: module)
        clearHover()
        module = newModule
        if module == .music && mediaSession?.state == "playing" { startMascotAnimation() }
        let incoming = sceneForModule(module)
        if animated, !reduceMotion, progress > 0.9 {
            outgoingModuleScene = outgoing
            outgoingDetailScene = outgoingDetail
            expandedScene = incoming
            moduleProgress = 0
            startModuleAnimation()
        } else {
            stopModuleAnimation()
            outgoingModuleScene = nil
            outgoingDetailScene = nil
            moduleProgress = 1
            expandedScene = incoming
        }
        needsDisplay = true
    }

    func cycleModule(forward: Bool = true) {
        selectModule(module.next(in: modulePreferences.visibleModules, forward: forward))
    }

    func togglePrimaryAction() {
        guard !showingOverview else { return }
        if module == .music {
            if mediaSession != nil { onMediaToggle?() }
            return
        }
        if module == .focus, productivitySnapshot != nil {
            onFocusToggle?()
            return
        }
        if module == .tasks, productivitySnapshot != nil {
            onAddTask?()
            return
        }
        if module == .shelf, let first = shelfSnapshot?.items.first {
            onCopyShelfItem?(first.id)
            return
        }
        if module == .mail {
            if mailSnapshot?.verificationCode != nil {
                onCopyMailCode?()
            } else {
                onRefreshMail?()
            }
            return
        }
        guard module == .focus else { return }
        let updated = !(primaryState[module] ?? false)
        primaryState[module] = updated
        let outgoing = expandedScene
        resizeStart = pageInsets
        expandedScene = sceneForModule(module)
        if !reduceMotion, progress > 0.9 {
            outgoingOverview = false
            outgoingModuleScene = outgoing
            moduleProgress = 0
            startModuleAnimation()
        }
        needsDisplay = true
    }

    @discardableResult
    func performKeyboardAction(
        keyCode: UInt16,
        modifiers: NSEvent.ModifierFlags = []
    ) -> Bool {
        switch keyCode {
        case 29, 82:
            toggleOverview()
            return true
        case 53:
            onExitKeyboardFocus?()
            return true
        case 49:
            togglePrimaryAction()
            return true
        case 48:
            cycleModule(forward: !modifiers.contains(.shift))
            return true
        case 18, 19, 20, 21, 22, 23:
            let visible = modulePreferences.visibleModules
            let index = [18, 19, 20, 21, 23, 22].firstIndex(of: keyCode) ?? 0
            guard visible.indices.contains(index) else { return true }
            selectModule(visible[index])
            return true
        case 123:
            if !showingOverview { onMediaPrevious?() }
            return true
        case 124:
            if !showingOverview { onMediaNext?() }
            return true
        default:
            return false
        }
    }

    func setKeyboardFocusMode(_ active: Bool) {
        keepsExpandedForKeyboard = active
        if active {
            setExpanded(true)
        }
    }

    func setExpanded(_ expanded: Bool) {
        guard !isDragging else { return }
        cancelHoverIntent()
        let target: CGFloat = expanded ? 1 : 0
        guard target != targetProgress else { return }
        targetProgress = target
        finishGlanceTransition()
        let start = progress
        animation?.invalidate()
        animation = nil

        if reduceMotion {
            if !expanded { showingOverview = false }
            progress = target
            if expanded {
                refreshMascot(seconds: 0)
            } else {
                stopMascotAnimation()
            }
            needsDisplay = true
            return
        }

        if expanded || compactPlaying {
            startMascotAnimation()
        }
        let baseDuration = expanded ? QiyuTokens.expandMs : QiyuTokens.collapseMs
        let duration = MotionBridge.retargetDuration(
            baseMs: baseDuration,
            current: start,
            target: target
        )
        let easing = expanded ? QiyuTokens.expandEasing : QiyuTokens.collapseEasing
        animationStartedAt = Date()
        let timer = Timer(
            timeInterval: QiyuTokens.frameIntervalMs / 1000.0,
            repeats: true
        ) { [weak self] timer in
            guard let self else {
                timer.invalidate()
                return
            }
            let elapsed = Date().timeIntervalSince(self.animationStartedAt)
            self.progress = MotionBridge.value(
                start: start,
                target: target,
                elapsed: elapsed,
                duration: duration,
                easing: easing,
                reduceMotion: false
            )
            self.needsDisplay = true
            self.displayIfNeeded()
            if elapsed >= duration {
                self.progress = target
                timer.invalidate()
                self.animation = nil
                if target == 0 { self.showingOverview = false }
                if target == 0 && !self.compactPlaying {
                    self.stopMascotAnimation()
                }
            }
        }
        animation = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func requestExpanded(_ expanded: Bool) {
        guard !isDragging, !pressPending else { return }
        if awaitingPointerExit {
            if expanded { return }
            awaitingPointerExit = false
        }
        guard expanded else {
            if keepsExpandedForKeyboard { return }
            cancelHoverIntent()
            setExpanded(false)
            return
        }
        if targetProgress == 1 {
            cancelHoverIntent()
            return
        }
        if progress > 0.001 {
            cancelHoverIntent()
            setExpanded(true)
            return
        }
        guard hoverIntent == nil else { return }
        let timer = Timer(
            timeInterval: QiyuTokens.hoverIntentMs / 1000.0,
            repeats: false
        ) { [weak self] _ in
            guard let self else { return }
            self.hoverIntent = nil
            self.setExpanded(true)
        }
        hoverIntent = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func refreshMotionPreference() {
        let updated = QiyuMotionPreferences.reduceMotion
        guard updated != reduceMotion else { return }
        reduceMotion = updated
        if updated {
            cancelHoverIntent()
            animation?.invalidate()
            animation = nil
            stopModuleAnimation()
            outgoingModuleScene = nil
            outgoingDetailScene = nil
            moduleProgress = 1
            progress = targetProgress
            stopMascotAnimation()
            refreshMascot(seconds: 0)
        } else if progress > 0.001 || compactPlaying {
            startMascotAnimation()
        }
        needsDisplay = true
    }

    private func cancelHoverIntent() {
        hoverIntent?.invalidate()
        hoverIntent = nil
    }

    func setTheme(_ newTheme: QiyuActiveTheme) {
        theme = newTheme
        needsDisplay = true
    }

    var isAnimating: Bool {
        animation != nil || mascotAnimation != nil || moduleAnimation != nil
    }
    var isReducedMotion: Bool { reduceMotion }
    var currentProgress: CGFloat { progress }
    var compactActivity: String? { collapsedScene.activity }
    var currentModule: QiyuModule { module }
    var isModuleAnimating: Bool { moduleAnimation != nil }

    func primaryActive(for module: QiyuModule) -> Bool {
        if module == .music, let mediaSession {
            return mediaSession.state == "playing"
        }
        if module == .focus, let productivitySnapshot {
            return productivitySnapshot.focus.phase == "focus" ||
                productivitySnapshot.focus.phase == "break"
        }
        return primaryState[module] ?? false
    }

    func refreshClock() {
        let now = Date()
        let current = Int(now.timeIntervalSince1970 / 60)
        guard minute != current else { return }
        minute = current
        let env = ProcessInfo.processInfo.environment
        if env["QIYU_VISUAL_DIR"] != nil || env["QIYU_SMOKE"] == "1" {
            clockText = "09:41"
        } else {
            let parts = Calendar.current.dateComponents([.hour, .minute], from: now)
            clockText = String(format: "%02d:%02d", parts.hour ?? 0, parts.minute ?? 0)
        }
        refreshGlance()
    }

    private func refreshGlance(dockChanged: Bool = false) {
        guard !isDragging || dockChanged else { return }
        let media = modulePreferences.isEnabled(.music) ? mediaSession : nil
        let focus = productivitySnapshot?.focus
        let remaining: String
        if let focus, modulePreferences.isEnabled(.focus), ["focus", "break", "paused"].contains(focus.phase) {
            remaining = String(format: "%02llu:%02llu", focus.remainingSeconds / 60, focus.remainingSeconds % 60)
        } else { remaining = "" }
        let weather = modulePreferences.isEnabled(.today) ? dailySnapshot?.weather : nil
        let total = Double(focus?.totalSeconds ?? 0)
        let elapsed = total > 0 ? 1 - Double(focus?.remainingSeconds ?? 0) / total : 0
        let app = notificationScene?.elements.first { $0.id == "notification-app" }?.text ?? ""
        let count = notificationScene?.elements.first { $0.id == "notification-count" }?.text.flatMap(Int.init)
        let value = QiyuGlance(time: clockText, date: telemetrySnapshot?.dateLabel ?? "",
                               title: media?.title ?? "", playing: media?.state == "playing",
                               artwork: media?.artworkRef != nil, focus: remaining,
                               temperature: weather.map { String(format: "%.0f°", $0.temperatureC) } ?? "",
                               focusPhase: remaining.isEmpty ? "" : focus?.phase ?? "",
                               focusProgress: remaining.isEmpty ? 0 : elapsed,
                               headsetName: headsetNotice?.name ?? "", battery: headsetNotice?.batteryParts ?? [],
                               notificationApp: app, unread: app.isEmpty ? 0 : count ?? 1)
        guard value != glance, let scene = SceneBridge.glance(dock: dock, value: value) else { return }
        let changingTrack = scene.activity == "playing" || scene.activity == "paused"
        if glance != nil, !fixtureMode, !reduceMotion, !mascotPaused, !pressPending,
           progress == 0, targetProgress == 0,
           scene.activity != collapsedScene.activity || (changingTrack && glance?.title != value.title) {
            previousGlance = collapsedScene
            activityProgress = 0
            activityStart = ProcessInfo.processInfo.systemUptime
        }
        glance = value
        collapsedScene = scene
        compactPlaying = scene.elements.contains { $0.musicBar != nil }
        if previousGlance != nil || (compactPlaying && progress < 1) { startMascotAnimation() }
        else if progress == 0 && targetProgress == 0 { stopMascotAnimation() }
        needsDisplay = true
    }

    func applyMediaSession(_ session: QiyuMediaSession?) {
        let previous = mediaSession
        mediaSession = session
        if let session, session.state == "playing" {
            let key = "\(session.id)|\(session.title)|\(session.artist)|\(session.state)"
            let anchor = mediaPositionAnchor
            if anchor == nil || anchor?.key != key ||
                session.positionMs < (anchor?.positionMs ?? 0) - 250 ||
                session.positionMs > (anchor?.positionMs ?? 0) + 1_200 {
                mediaPositionAnchor = (
                    key: key,
                    positionMs: session.positionMs,
                    uptime: ProcessInfo.processInfo.systemUptime
                )
            }
        } else {
            mediaPositionAnchor = nil
        }
        refreshGlance()
        guard module == .music else { return }
        if progress > 0.001 && session?.state == "playing" { startMascotAnimation() }
        if isSeekingMedia {
            return
        }
        let outgoing = expandedScene
        let incoming = sceneForModule(.music)
        let metadataChanged = previous?.id != session?.id ||
            previous?.title != session?.title ||
            previous?.artist != session?.artist
        if metadataChanged || incoming.pageInsets != outgoing.pageInsets,
           !showingOverview, !reduceMotion, !fixtureMode, progress > 0.9 {
            resizeStart = pageInsets
            clearHover()
            outgoingOverview = false
            outgoingModuleScene = outgoing
            outgoingDetailScene = nil
            expandedScene = incoming
            moduleProgress = 0
            startModuleAnimation()
        } else {
            expandedScene = incoming
        }
        needsDisplay = true
    }

    func applyNotificationSnapshot(_ snapshot: QiyuNotificationSnapshot?) {
        notificationSnapshot = snapshot
        if let json = snapshot?.jsonString {
            notificationScene = SceneBridge.notificationScene(
                dock: dock,
                snapshotJSON: json
            )
        } else {
            notificationScene = nil
        }
        refreshGlance()
        needsDisplay = true
    }

    func setNotificationIcon(_ image: NSImage?) {
        notificationIcon = image
        needsDisplay = true
    }

    func applyWirelessSnapshot(_ snapshot: QiyuWirelessSnapshot?) {
        let prior = Set((wirelessSnapshot?.devices ?? []).filter(\.connected).map(\.id))
        let audio = (snapshot?.devices ?? []).filter {
            $0.connected && ($0.kind == .earbuds || $0.kind == .headphones)
        }
        wirelessSnapshot = snapshot
        if let added = audio.first(where: { !prior.contains($0.id) }) {
            headsetNotice = added
            headsetExpiry?.invalidate()
            if !fixtureMode {
                headsetExpiry = Timer.scheduledTimer(withTimeInterval: QiyuTokens.headsetNoticeMs / 1000,
                                                      repeats: false) { [weak self] _ in
                    self?.headsetNotice = nil
                    self?.headsetExpiry = nil
                    self?.refreshGlance()
                }
            }
        } else if let id = headsetNotice?.id {
            headsetNotice = audio.first { $0.id == id }
            if headsetNotice == nil { headsetExpiry?.invalidate(); headsetExpiry = nil }
        }
        refreshGlance()
        guard showingOverview else { return }
        wirelessScene = SceneBridge.wirelessScene(dock: dock, snapshotJSON: snapshot?.jsonString ?? "{}")
        needsDisplay = true
    }

    func applyTelemetrySnapshot(_ snapshot: QiyuTelemetrySnapshot?) {
        telemetrySnapshot = snapshot
        refreshGlance()
        guard showingOverview else { return }
        refreshTelemetry()
        needsDisplay = true
    }

    private func refreshTelemetry() {
        let json = telemetrySnapshot?.jsonString ?? "{}"
        telemetryScene = SceneBridge.telemetryScene(dock: dock, snapshotJSON: json)
        temporalScene = SceneBridge.temporalScene(dock: dock, snapshotJSON: json)
    }

    private func refreshOverview() {
        refreshTelemetry()
        wirelessScene = SceneBridge.wirelessScene(dock: dock, snapshotJSON: wirelessSnapshot?.jsonString ?? "{}")
    }

    func applyDailySnapshot(_ snapshot: QiyuDailySnapshot?) {
        updateDetail {
            dailySnapshot = snapshot
            refreshGlance()
            todayScene = snapshot.flatMap {
                guard let json = $0.jsonString else { return nil }
                return SceneBridge.todayScene(dock: dock, snapshotJSON: json)
            }
        }
    }

    static let smokeMedia = QiyuMediaSession(id: "demo", source: "Sample", title: "Long title · 长歌名", artist: "Artist",
                                      album: "", durationMs: 1000, positionMs: 500, state: "playing",
                                      canPrevious: true, canNext: true, artworkRef: nil, lyricLine: nil,
                                      systemVolume: 0.5, systemMuted: false)

    func runAdaptiveLayoutSmokeTest() -> Bool {
        let saved = (dock, module, modulePreferences, mediaSession, oledOffset)
        let savedToggle = onMediaToggle
        var toggles = 0
        onMediaToggle = { toggles += 1 }
        defer {
            onMediaToggle = savedToggle
            setProgressForVisual(0)
            setDock(saved.0)
            applyModulePreferences(saved.2)
            selectModule(saved.1, animated: false)
            applyMediaSession(saved.3)
            setOledOffset(saved.4)
        }
        applyModulePreferences(.standard)
        selectModule(.music, animated: false)
        setOledOffset(QiyuOffset(x: 1, y: -1))
        for edge in QiyuDock.allCases {
            func fail(_ message: String) -> Bool {
                print("QIYU_ADAPTIVE_FAIL \(edge) \(message)")
                return false
            }
            setProgressForVisual(0)
            setDock(edge)
            applyMediaSession(nil)
            let capsule = currentIslandRect
            setProgressForVisual(1)
            let idle = currentIslandRect
            // Placement crosses the ABI as f32, then AppKit interpolates in CGFloat.
            guard idle.insetBy(dx: -0.001, dy: -0.001).contains(capsule),
                  !islandOutline.contains(NSPoint(x: idle.midX, y: idle.maxY + 1))
            else { return fail("bounds \(capsule) to \(idle)") }
            applyMediaSession(Self.smokeMedia)
            if !reduceMotion {
                guard currentIslandRect == idle, isModuleAnimating else { return fail("transition start") }
                moduleProgress = 0.45
                let midway = currentIslandRect
                toggleOverview()
                guard currentIslandRect == midway else { return fail("resize interruption") }
                toggleOverview(animated: false)
            }
            let playing = currentIslandRect
            guard playing.height > idle.height else { return fail("player height") }
            let anchor: (NSRect) -> CGFloat = { rect in
                switch edge {
                case .top: return rect.minY
                case .bottom: return rect.maxY
                case .left, .right: return rect.midY
                }
            }
            guard abs(anchor(playing) - anchor(idle)) < 0.01,
                  let track = expandedScene.elements.first(where: { $0.id == "media-progress-track" }),
                  let window, let frame = accessibilityFrame(forSceneID: "media-toggle"),
                  islandRectInScreen(window: window).contains(frame) else { return fail("anchor, track, or accessibility frame") }
            let seekPoint = NSPoint(x: playing.midX,
                y: playing.minY + (track.y - CGFloat(expandedPlacement.island.y) / scale + track.height / 2) * scale)
            guard let position = mediaSeekPosition(at: seekPoint), abs(position - 500) < 0.1 else { return fail("seek at \(seekPoint)") }
            let local = window.convertFromScreen(frame)
            let before = toggles
            handleNonDragClick(at: convert(NSPoint(x: local.midX, y: local.midY), from: nil))
            guard toggles == before + 1 else { return fail("play button") }
        }
        return toggles == QiyuDock.allCases.count
    }

    func runDeckSmokeTest() -> Bool {
        let previousPreferences = modulePreferences
        let previousModule = module
        let previousMedia = mediaSession
        let callbacks = (onRequestSettings, onMediaToggle, onMediaNext, onMediaPrevious, onMediaToggleMute)
        var invoked: [String] = []
        onRequestSettings = { invoked.append("settings") }
        onMediaToggle = { invoked.append("toggle") }
        onMediaNext = { invoked.append("next") }
        onMediaPrevious = { invoked.append("previous") }
        onMediaToggleMute = { invoked.append("mute") }
        defer {
            setProgressForVisual(0)
            (onRequestSettings, onMediaToggle, onMediaNext, onMediaPrevious, onMediaToggleMute) = callbacks
            applyMediaSession(previousMedia)
            applyModulePreferences(previousPreferences)
            selectModule(previousModule, animated: false)
        }
        applyModulePreferences(.standard)
        let sample = Self.smokeMedia
        applyMediaSession(sample)
        setProgressForVisual(1)
        guard clickSceneElement(id: "nav-hit-music", scene: expandedScene), module == .music,
              collapsedScene.elements.contains(where: { $0.id == "status" && $0.text == sample.title }) else { return false }
        guard clickSceneElement(id: "overview-hit", scene: expandedScene), showingOverview,
              clickSceneElement(id: "media-toggle", scene: expandedScene), invoked.isEmpty,
              performKeyboardAction(keyCode: 49), performKeyboardAction(keyCode: 123),
              performKeyboardAction(keyCode: 124), invoked.isEmpty,
              mediaSeekPosition(at: .zero, requiresHit: false) == nil,
              performKeyboardAction(keyCode: 29), !showingOverview,
              clickSceneElement(id: "overview-hit", scene: expandedScene), showingOverview,
              clickSceneElement(id: "nav-hit-music", scene: expandedScene), !showingOverview else { return false }
        for id in ["settings-hit", "media-toggle", "media-next", "media-previous", "media-volume"] {
            guard clickSceneElement(id: id, scene: expandedScene) else { return false }
        }
        setProgressForVisual(0)
        applyMediaSession(nil)
        applyMediaSession(sample)
        guard compactPlaying, (mascotAnimation != nil) == !reduceMotion else { return false }
        applyMediaSession(nil)
        guard !compactPlaying, (previousGlance != nil) == !reduceMotion else { return false }
        return invoked == ["settings", "toggle", "next", "previous", "mute"]
    }

    func runNotificationSmokeTest() -> Bool {
        let snapshot = QiyuNotificationSnapshot(
            items: [
                QiyuNotificationItem(
                    id: "smoke-notification",
                    sourceId: "com.tencent.xinwechat",
                    appName: "微信",
                    title: "Smoke",
                    body: "Notification",
                    receivedAtMs: 1,
                    priority: .high,
                    hasAppIcon: false
                ),
            ],
            previewMode: .full,
            doNotDisturb: false
        )
        applyNotificationSnapshot(snapshot)
        setProgressForVisual(0)
        var opened = false
        var dismissed = false
        let previousOpen = onNotificationOpen
        let previousDismiss = onNotificationDismiss
        onNotificationOpen = { opened = true }
        onNotificationDismiss = { dismissed = true }
        defer {
            onNotificationOpen = previousOpen
            onNotificationDismiss = previousDismiss
            applyNotificationSnapshot(nil)
            setProgressForVisual(0)
        }
        let surface = notificationHitRect
        guard !surface.isEmpty, !notificationContains(NSPoint(x: surface.minX + 1, y: surface.minY + 1)) else {
            return false
        }
        applyNotificationSnapshot(QiyuNotificationSnapshot(items: snapshot.items, previewMode: .hidden, doNotDisturb: false))
        let compact = notificationHitRect
        guard compact.height < surface.height,
              !notificationContains(NSPoint(x: surface.midX, y: surface.maxY - 1)) else { return false }
        handleNotificationClick(at: NSPoint(x: compact.midX, y: compact.midY))
        guard let dismiss = notificationScene?.elements.first(where: {
            $0.id == "notification-dismiss-hit"
        }) else { return false }
        handleNotificationClick(at: NSPoint(
            x: CGFloat(dismiss.x + dismiss.width / 2) * scale + pageOriginX * scale,
            y: CGFloat(dismiss.y + dismiss.height / 2) * scale + noticeOriginY * scale
        ))
        return opened && dismissed
    }

    func runProductivityHitSmokeTest() -> Bool {
        let snapshot = QiyuProductivitySnapshot(
            tasks: [
                QiyuProductivityTask(
                    id: "smoke-one",
                    title: "Smoke one",
                    dueAtMs: nil,
                    dueLabel: "Today 16:00",
                    completed: false,
                    reminded: false
                ),
                QiyuProductivityTask(
                    id: "smoke-two",
                    title: "Smoke two",
                    dueAtMs: nil,
                    dueLabel: "",
                    completed: true,
                    reminded: true
                ),
            ],
            focus: QiyuProductivityFocus(
                phase: "focus",
                remainingSeconds: 900,
                totalSeconds: 1500
            )
        )
        let previousAdd = onAddTask
        let previousToggle = onToggleTask
        let previousDelete = onDeleteTask
        let previousFocus = onFocusToggle
        let previousReset = onFocusReset
        let previousSnapshot = productivitySnapshot
        let previousModule = module
        var added = false
        var toggled = ""
        var deleted = ""
        var focusToggled = false
        var focusReset = false
        onAddTask = { added = true }
        onToggleTask = { toggled = $0 }
        onDeleteTask = { deleted = $0 }
        onFocusToggle = { focusToggled = true }
        onFocusReset = { focusReset = true }
        defer {
            onAddTask = previousAdd
            onToggleTask = previousToggle
            onDeleteTask = previousDelete
            onFocusToggle = previousFocus
            onFocusReset = previousReset
            if let previousSnapshot {
                applyProductivitySnapshot(previousSnapshot)
            } else {
                applyProductivitySnapshot(nil)
            }
            selectModule(previousModule, animated: false)
            setProgressForVisual(0)
        }

        applyProductivitySnapshot(snapshot)
        selectModule(.tasks, animated: false)
        setProgressForVisual(1)
        guard clickSceneElement(id: "task-add-hit", scene: tasksScene),
              clickSceneElement(id: "task-toggle-0", scene: tasksScene),
              clickSceneElement(id: "task-delete-1", scene: tasksScene) else {
            return false
        }
        selectModule(.focus, animated: false)
        guard clickSceneElement(id: "focus-toggle-hit", scene: focusScene),
              clickSceneElement(id: "focus-reset-hit", scene: focusScene) else {
            return false
        }
        return added && toggled == "smoke-one" && deleted == "smoke-two" &&
            focusToggled && focusReset
    }

    func runShelfHitSmokeTest() -> Bool {
        let snapshot = QiyuShelfSnapshot(items: [
            QiyuClipboardItem(
                id: "shelf-one",
                text: "cargo test --workspace",
                pinned: false,
                createdAt: 2
            ),
            QiyuClipboardItem(
                id: "shelf-two",
                text: "https://github.com/example/qiyu",
                pinned: true,
                createdAt: 1
            ),
        ])
        let previousSnapshot = shelfSnapshot
        let previousPreferences = modulePreferences
        let previousModule = module
        let previousCopy = onCopyShelfItem
        let previousPin = onToggleShelfPin
        let previousDelete = onDeleteShelfItem
        let previousClear = onClearShelf
        var copied = ""
        var pinned = ""
        var deleted = ""
        var cleared = false
        onCopyShelfItem = { copied = $0 }
        onToggleShelfPin = { pinned = $0 }
        onDeleteShelfItem = { deleted = $0 }
        onClearShelf = { cleared = true }
        defer {
            onCopyShelfItem = previousCopy
            onToggleShelfPin = previousPin
            onDeleteShelfItem = previousDelete
            onClearShelf = previousClear
            applyShelfSnapshot(previousSnapshot)
            applyModulePreferences(previousPreferences)
            selectModule(previousModule, animated: false)
            setProgressForVisual(0)
        }

        var preferences = QiyuModulePreferences.standard
        preferences.setEnabled(true, for: .shelf)
        preferences.move(.shelf, by: -4)
        applyModulePreferences(preferences)
        applyShelfSnapshot(snapshot)
        selectModule(.shelf, animated: false)
        setProgressForVisual(1)
        guard clickSceneElement(id: "shelf-copy-0", scene: shelfScene),
              clickSceneElement(id: "shelf-pin-1", scene: shelfScene),
              clickSceneElement(id: "shelf-delete-1", scene: shelfScene),
              clickSceneElement(id: "shelf-clear-hit", scene: shelfScene) else {
            return false
        }
        return copied == "shelf-one" && pinned == "shelf-two" &&
            deleted == "shelf-two" && cleared
    }

    func runMailHitSmokeTest() -> Bool {
        let snapshot = QiyuMailSnapshot(
            state: .ready,
            accountLabel: "me@example.com",
            messages: [],
            verificationCode: "482193",
            error: nil
        )
        let previousSnapshot = mailSnapshot
        let previousPreferences = modulePreferences
        let previousModule = module
        let previousRefresh = onRefreshMail
        let previousCopy = onCopyMailCode
        var refreshed = false
        var copied = false
        onRefreshMail = { refreshed = true }
        onCopyMailCode = { copied = true }
        defer {
            onRefreshMail = previousRefresh
            onCopyMailCode = previousCopy
            applyMailSnapshot(previousSnapshot)
            applyModulePreferences(previousPreferences)
            selectModule(previousModule, animated: false)
            setProgressForVisual(0)
        }

        var preferences = QiyuModulePreferences.standard
        preferences.setEnabled(true, for: .mail)
        preferences.move(.mail, by: -5)
        applyModulePreferences(preferences)
        applyMailSnapshot(snapshot)
        selectModule(.mail, animated: false)
        setProgressForVisual(1)
        guard clickSceneElement(id: "mail-refresh-hit", scene: mailScene),
              clickSceneElement(id: "mail-copy-code-hit", scene: mailScene) else {
            return false
        }
        return refreshed && copied
    }

    private func clickSceneElement(id: String, scene: QiyuScene?) -> Bool {
        guard let element = scene?.elements.first(where: { $0.id == id }) else { return false }
        let point = NSPoint(
            x: (CGFloat(element.x) + CGFloat(element.width) / 2) * scale +
                pageOriginX * scale,
            y: (CGFloat(element.y) + CGFloat(element.height) / 2) * scale +
                pageOriginY * scale
        )
        let sceneX = point.x / scale - pageOriginX
        let sceneY = point.y / scale - pageOriginY
        guard elementContains(id: id, point: point, minimumSize: 1),
              sceneX >= element.x,
              sceneY >= element.y else {
            return false
        }
        handleNonDragClick(at: point)
        return true
    }

    private func sceneForModule(_ module: QiyuModule) -> QiyuScene {
        if module == .music, let mediaSession,
           let json = displayedMediaSession(mediaSession).jsonString,
           let scene = SceneBridge.mediaScene(
               dock: dock,
               sessionJSON: json,
               preferences: modulePreferences
           ) {
            return scene
        }
        return SceneBridge.scene(
            .expanded,
            dock: dock,
            module: module,
            primaryActive: primaryState[module] ?? false,
            preferences: modulePreferences
        )
    }

    private func detailScene(for module: QiyuModule) -> QiyuScene? {
        switch module {
        case .today:
            return todayScene
        case .tasks:
            return tasksScene
        case .focus:
            return focusScene
        case .shelf:
            return shelfScene
        case .mail:
            return mailScene
        default:
            return nil
        }
    }

    private func displayedMediaSession(_ session: QiyuMediaSession) -> QiyuMediaSession {
        if let mediaSeekPreviewMs {
            return session.replacingPosition(milliseconds: mediaSeekPreviewMs)
        }
        guard !fixtureMode,
              session.state == "playing",
              let anchor = mediaPositionAnchor,
              anchor.key == "\(session.id)|\(session.title)|\(session.artist)|\(session.state)"
        else {
            return session
        }
        let elapsed = max(0, ProcessInfo.processInfo.systemUptime - anchor.uptime)
        return session.replacingPosition(
            milliseconds: anchor.positionMs + elapsed * 1_000
        )
    }

    private func mediaSeekPosition(
        at point: NSPoint,
        requiresHit: Bool = true
    ) -> Double? {
        guard !showingOverview, progress > 0.8, module == .music,
              let session = mediaSession,
              session.durationMs > 0,
              let track = expandedScene.elements.first(where: {
                  $0.id == "media-progress-track"
              }) else {
            return nil
        }
        let sceneX = point.x / scale - pageOriginX
        let sceneY = point.y / scale - pageOriginY
        if requiresHit {
            let hit = NSRect(
                x: CGFloat(track.x) - 8,
                y: CGFloat(track.y) - 10,
                width: CGFloat(track.width) + 16,
                height: max(24, CGFloat(track.height) + 20)
            )
            guard hit.contains(NSPoint(x: sceneX, y: sceneY)) else { return nil }
        }
        let ratio = min(
            1,
            max(0, (sceneX - CGFloat(track.x)) / max(1, CGFloat(track.width)))
        )
        return Double(ratio) * session.durationMs
    }

    private func updateMediaSeekPreview(_ position: Double) {
        mediaSeekPreviewMs = position
        expandedScene = sceneForModule(.music)
        needsDisplay = true
    }

    private func handleNonDragClick(at point: NSPoint) {
        if progress < 0.2, notificationContains(point) {
            handleNotificationClick(at: point)
            return
        }
        guard progress > 0.8 else { return }
        if elementContains(id: "overview-hit", point: point, minimumSize: 32) {
            toggleOverview()
            return
        }
        if elementContains(id: "settings-hit", point: point, minimumSize: 32) {
            onRequestSettings?()
            return
        }
        for module in modulePreferences.visibleModules {
            if elementContains(id: "nav-hit-" + module.key, point: point, minimumSize: 24) {
                selectModule(module)
                return
            }
        }
        guard !showingOverview else { return }
        if module == .tasks, let snapshot = productivitySnapshot {
            if elementContains(id: "task-add-hit", point: point, minimumSize: 30) {
                onAddTask?()
                return
            }
            for (index, task) in snapshot.tasks.prefix(5).enumerated() {
                if elementContains(
                    id: "task-delete-\(index)",
                    point: point,
                    minimumSize: 28
                ) {
                    onDeleteTask?(task.id)
                    return
                }
                if elementContains(
                    id: "task-toggle-\(index)",
                    point: point,
                    minimumSize: 32
                ) {
                    onToggleTask?(task.id)
                    return
                }
            }
        }
        if module == .focus, productivitySnapshot != nil {
            if elementContains(id: "focus-toggle-hit", point: point, minimumSize: 38) ||
                elementContains(id: "focus-toggle", point: point, minimumSize: 38) {
                onFocusToggle?()
                return
            }
            if elementContains(id: "focus-reset-hit", point: point, minimumSize: 32) {
                onFocusReset?()
                return
            }
        }
        if module == .shelf, let snapshot = shelfSnapshot {
            if elementContains(id: "shelf-clear-hit", point: point, minimumSize: 28) {
                onClearShelf?()
                return
            }
            for (index, item) in snapshot.items.prefix(5).enumerated() {
                if elementContains(id: "shelf-pin-\(index)", point: point, minimumSize: 28) {
                    onToggleShelfPin?(item.id)
                    return
                }
                if elementContains(id: "shelf-delete-\(index)", point: point, minimumSize: 28) {
                    onDeleteShelfItem?(item.id)
                    return
                }
                if elementContains(id: "shelf-copy-\(index)", point: point, minimumSize: 32) {
                    onCopyShelfItem?(item.id)
                    return
                }
            }
        }
        if module == .mail, mailSnapshot != nil {
            if elementContains(id: "mail-refresh-hit", point: point, minimumSize: 28) {
                onRefreshMail?()
                return
            }
            if elementContains(id: "mail-copy-code-hit", point: point, minimumSize: 30) {
                onCopyMailCode?()
                return
            }
        }
        guard module == .music, mediaSession != nil else { return }
        if elementContains(id: "media-toggle", point: point, minimumSize: 34) {
            onMediaToggle?()
        } else if elementContains(id: "media-volume", point: point, minimumSize: 28) {
            onMediaToggleMute?()
        } else if elementContains(id: "media-previous", point: point, minimumSize: 28) {
            onMediaPrevious?()
        } else if elementContains(id: "media-next", point: point, minimumSize: 28) {
            onMediaNext?()
        }
    }

    private func handleNotificationClick(at point: NSPoint) {
        guard notificationContains(point),
              let scene = notificationScene,
              let dismiss = scene.elements.first(where: {
                  $0.id == "notification-dismiss-hit"
              }) else {
            return
        }
        let sceneX = point.x / scale - pageOriginX
        let sceneY = point.y / scale - noticeOriginY
        let dismissRect = NSRect(
            x: CGFloat(dismiss.x),
            y: CGFloat(dismiss.y),
            width: max(28, CGFloat(dismiss.width)),
            height: max(28, CGFloat(dismiss.height))
        )
        if dismissRect.contains(NSPoint(x: sceneX, y: sceneY)) {
            onNotificationDismiss?()
        } else {
            onNotificationOpen?()
        }
    }

    private func notificationContains(_ point: NSPoint) -> Bool {
        let rect = notificationHitRect
        guard rect.contains(point), let surface = notificationScene?.elements.first(where: {
            $0.id == "notification-surface"
        }) else { return false }
        let radius = CGFloat(surface.radius) * scale
        return NSBezierPath(roundedRect: rect, xRadius: radius, yRadius: radius).contains(point)
    }

    private var notificationHitRect: NSRect {
        guard !isDragging, progress < 0.2,
              let scene = notificationScene,
              let element = scene.elements.first(where: {
                  $0.id == "notification-surface"
              }) else {
            return .zero
        }
        return NSRect(
            x: CGFloat(element.x) * scale + pageOriginX * scale,
            y: CGFloat(element.y) * scale + noticeOriginY * scale,
            width: CGFloat(element.width) * scale,
            height: CGFloat(element.height) * scale
        )
    }

    private func elementContains(
        id: String,
        point: NSPoint,
        minimumSize: CGFloat
    ) -> Bool {
        let candidates = (detailScene(for: module)?.elements ?? []) + expandedScene.elements
        guard let element = candidates.first(where: { element in
            element.id == id
        }) else { return false }
        let sceneX = point.x / scale - pageOriginX
        let sceneY = point.y / scale - pageOriginY
        let width = max(minimumSize, CGFloat(element.width))
        let height = max(minimumSize, CGFloat(element.height))
        let rect = NSRect(
            x: CGFloat(element.x) - (width - CGFloat(element.width)) / 2,
            y: CGFloat(element.y) - (height - CGFloat(element.height)) / 2,
            width: width,
            height: height
        )
        return rect.contains(NSPoint(x: sceneX, y: sceneY))
    }

    func beginFrameProbe() {
        frameProbeTimestamps.removeAll(keepingCapacity: true)
        frameProbeRenderMs.removeAll(keepingCapacity: true)
        frameProbeActive = true
    }

    func endFrameProbe() -> QiyuFrameStats {
        frameProbeActive = false
        let intervals = zip(frameProbeTimestamps.dropFirst(), frameProbeTimestamps).map {
            ($0 - $1) * 1000.0
        }
        return QiyuFrameStats(
            frames: frameProbeTimestamps.count,
            p95IntervalMs: percentile(intervals, fraction: 0.95),
            p95RenderMs: percentile(frameProbeRenderMs, fraction: 0.95),
            maxIntervalMs: intervals.max() ?? 0
        )
    }

    func setProgressForVisual(_ value: CGFloat) {
        animation?.invalidate()
        animation = nil
        stopModuleAnimation()
        outgoingModuleScene = nil
        outgoingDetailScene = nil
        moduleProgress = 1
        stopMascotAnimation()
        refreshMascot(seconds: 0)
        progress = value
        targetProgress = value
        needsDisplay = true
    }

    func pngData(pixelScale: CGFloat = 1.0) -> Data? {
        let scale = max(1.0, pixelScale)
        let width = Int(bounds.width * scale)
        let height = Int(bounds.height * scale)
        guard let rep = NSBitmapImageRep(
            bitmapDataPlanes: nil,
            pixelsWide: width,
            pixelsHigh: height,
            bitsPerSample: 8,
            samplesPerPixel: 4,
            hasAlpha: true,
            isPlanar: false,
            colorSpaceName: .deviceRGB,
            bytesPerRow: 0,
            bitsPerPixel: 0
        ) else { return nil }
        rep.size = bounds.size
        cacheDisplay(in: bounds, to: rep)
        return rep.representation(using: .png, properties: [:])
    }

    func setOledOffset(_ offset: QiyuOffset) {
        guard offset.x != oledOffset.x || offset.y != oledOffset.y else { return }
        oledOffset = offset
        needsDisplay = true
    }

    func setDock(_ newDock: QiyuDock) {
        guard newDock != dock else { return }
        dock = newDock
        finishGlanceTransition()
        glance = nil
        refreshGlance(dockChanged: true)
        if showingOverview { refreshOverview() }
        stopModuleAnimation()
        outgoingModuleScene = nil
        outgoingDetailScene = nil
        moduleProgress = 1
        expandedScene = sceneForModule(module)
        refreshMascot(seconds: 0)
        if let snapshot = notificationSnapshot, let json = snapshot.jsonString {
            notificationScene = SceneBridge.notificationScene(
                dock: dock,
                snapshotJSON: json
            )
        }
        if let snapshot = dailySnapshot, let json = snapshot.jsonString {
            todayScene = SceneBridge.todayScene(dock: dock, snapshotJSON: json)
        }
        if let snapshot = productivitySnapshot, let json = snapshot.jsonString {
            tasksScene = SceneBridge.tasksScene(dock: dock, snapshotJSON: json)
            focusScene = SceneBridge.focusScene(dock: dock, snapshotJSON: json)
        }
        if let snapshot = shelfSnapshot, let json = snapshot.jsonString {
            shelfScene = SceneBridge.shelfScene(dock: dock, snapshotJSON: json)
        }
        if let snapshot = mailSnapshot, let json = snapshot.jsonString {
            mailScene = SceneBridge.mailScene(dock: dock, snapshotJSON: json)
        }
        collapsedPlacement = PanelBridge.placement(
            workX: 0,
            workY: 0,
            workWidth: QiyuTokens.canvasWidth * scale,
            workHeight: QiyuTokens.canvasHeight * scale,
            dock: dock,
            mode: .collapsed,
            scale: scale
        )
        expandedPlacement = PanelBridge.placement(
            workX: 0,
            workY: 0,
            workWidth: QiyuTokens.canvasWidth * scale,
            workHeight: QiyuTokens.canvasHeight * scale,
            dock: dock,
            mode: .expanded,
            scale: scale
        )
        needsDisplay = true
    }

    func setMascotExpression(_ expression: QiyuMascotExpression) {
        expressionReset?.cancel()
        guard !hasMascotOverride else { return }
        guard expression != mascotExpression else {
            return
        }
        mascotExpression = expression
        mascotEpoch = Date()
        refreshMascot(seconds: 0)
        needsDisplay = true
    }

    func applyMascotPreference(_ expression: QiyuMascotExpression?) {
        guard !mascotEnvironmentPinned else { return }
        hasMascotOverride = expression != nil
        expressionReset?.cancel()
        mascotExpression = expression ?? .idle
        mascotEpoch = Date()
        refreshMascot(seconds: 0)
        needsDisplay = true
    }

    func setMediaArtwork(_ image: NSImage?) {
        guard image !== mediaArtwork else { return }
        mediaArtwork = image
        needsDisplay = true
    }

    func suspendMascotAnimation() {
        mascotPaused = true
        stopMascotAnimation()
    }

    func resumeMascotAnimation() {
        mascotPaused = false
        if progress > 0.001 || compactPlaying {
            startMascotAnimation()
        }
    }

    private func showTransientExpression(
        _ expression: QiyuMascotExpression,
        duration: TimeInterval
    ) {
        guard !hasMascotOverride else { return }
        setMascotExpression(expression)
        let reset = DispatchWorkItem { [weak self] in
            guard let self, !self.isDragging else { return }
            self.setMascotExpression(.idle)
        }
        expressionReset = reset
        DispatchQueue.main.asyncAfter(deadline: .now() + duration, execute: reset)
    }

    private func startModuleAnimation() {
        stopModuleAnimation()
        moduleAnimationStartedAt = Date()
        let duration = QiyuTokens.moduleSwitchMs / 1000.0
        let timer = Timer(
            timeInterval: QiyuTokens.frameIntervalMs / 1000.0,
            repeats: true
        ) { [weak self] timer in
            guard let self else {
                timer.invalidate()
                return
            }
            let elapsed = Date().timeIntervalSince(self.moduleAnimationStartedAt)
            self.moduleProgress = MotionBridge.value(
                start: 0,
                target: 1,
                elapsed: elapsed,
                duration: duration,
                easing: QiyuTokens.moduleEasing,
                reduceMotion: false
            )
            self.needsDisplay = true
            self.displayIfNeeded()
            if elapsed >= duration {
                self.moduleProgress = 1
                self.outgoingModuleScene = nil
                self.outgoingDetailScene = nil
                timer.invalidate()
                self.moduleAnimation = nil
            }
        }
        moduleAnimation = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    private func stopModuleAnimation() {
        moduleAnimation?.invalidate()
        moduleAnimation = nil
    }

    private var needsWaveAnimation: Bool {
        if progress < 1 && compactPlaying { return true }
        return progress > 0 && module == .music && mediaSession?.state == "playing"
    }

    private func startMascotAnimation() {
        guard !fixtureMode, !reduceMotion, !mascotPaused, !isDragging, mascotAnimation == nil else { return }
        mascotEpoch = Date()
        let timer = Timer(
            timeInterval: QiyuTokens.frameIntervalMs / 1000.0,
            repeats: true
        ) { [weak self] timer in
            guard let self else {
                timer.invalidate()
                return
            }
            if self.previousGlance != nil {
                let elapsed = ProcessInfo.processInfo.systemUptime - self.activityStart
                let duration = QiyuTokens.activitySwitchMs / 1000
                self.activityProgress = MotionBridge.value(start: 0, target: 1, elapsed: elapsed,
                    duration: duration, easing: QiyuTokens.moduleEasing, reduceMotion: self.reduceMotion)
                if elapsed >= duration {
                    self.finishGlanceTransition()
                    self.needsDisplay = true
                }
            }
            if self.showingOverview {
                self.refreshMascot(seconds: Date().timeIntervalSince(self.mascotEpoch))
            } else if !self.needsWaveAnimation && self.previousGlance == nil {
                self.stopMascotAnimation()
                return
            }
            self.barSeconds = ProcessInfo.processInfo.systemUptime
            if self.progress > 0.9,
               self.module == .music,
               self.mediaSession?.state == "playing",
               self.mediaSeekPreviewMs == nil,
               !self.showingOverview {
                let now = ProcessInfo.processInfo.systemUptime
                if now - self.lastMediaSceneRefreshAt >= 0.1 {
                    self.lastMediaSceneRefreshAt = now
                    self.expandedScene = self.sceneForModule(.music)
                }
            }
            // An active transition already schedules a repaint on this frame.
            if self.animation == nil && self.moduleAnimation == nil {
                self.needsDisplay = true
                self.displayIfNeeded()
            }
        }
        mascotAnimation = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    private func finishGlanceTransition() {
        previousGlance = nil
        activityProgress = 1
    }

    private func stopMascotAnimation() {
        finishGlanceTransition()
        mascotAnimation?.invalidate()
        mascotAnimation = nil
        barSeconds = nil
    }

    private func refreshMascot(seconds: TimeInterval) {
        mascotScene = SceneBridge.mascot(
            dock: dock,
            expression: mascotExpression,
            seconds: seconds
        )
    }

    var currentIslandRect: NSRect {
        let p = progress
        let collapsed = nsRect(collapsedPlacement.island)
        var expanded = nsRect(expandedPlacement.island)
        let insets = pageInsets
        expanded.origin.x += floatingShift.x * scale
        expanded.origin.y += pageTranslationY * scale
        expanded.size.height -= (insets.top + insets.bottom) * scale
        return NSRect(
            x: collapsed.origin.x + (expanded.origin.x - collapsed.origin.x) * p + oledOffset.x * scale,
            y: collapsed.origin.y + (expanded.origin.y - collapsed.origin.y) * p + oledOffset.y * scale,
            width: collapsed.width + (expanded.width - collapsed.width) * p,
            height: collapsed.height + (expanded.height - collapsed.height) * p
        )
    }

    private func lerp(_ a: CGFloat, _ b: CGFloat, _ t: CGFloat) -> CGFloat {
        a + (b - a) * t
    }

    private func nsRect(_ rect: QiyuRect) -> NSRect {
        NSRect(x: rect.x, y: rect.y, width: rect.width, height: rect.height)
    }

    func compactRectInScreen(window: NSWindow) -> NSRect {
        let rect = nsRect(collapsedPlacement.island)
        return NSRect(x: window.frame.minX + rect.minX + oledOffset.x * scale,
                      y: window.frame.maxY - rect.maxY - oledOffset.y * scale,
                      width: rect.width, height: rect.height)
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

    private var islandOutline: NSBezierPath {
        NSBezierPath(roundedRect: currentIslandRect, xRadius: currentIslandCornerRadius,
                     yRadius: currentIslandCornerRadius)
    }

    func containsScreenPoint(_ point: NSPoint, in window: NSWindow, includeNotification: Bool = false) -> Bool {
        let local = NSPoint(x: point.x - window.frame.minX, y: window.frame.maxY - point.y)
        return islandOutline.contains(local) || (includeNotification && notificationContains(local))
    }

    override func draw(_ dirtyRect: NSRect) {
        let drawStartedAt = Date.timeIntervalSinceReferenceDate
        renderedFrames += 1
        defer {
            if frameProbeActive {
                frameProbeTimestamps.append(drawStartedAt)
                frameProbeRenderMs.append(
                    (Date.timeIntervalSinceReferenceDate - drawStartedAt) * 1000.0
                )
            }
        }
        NSColor.clear.setFill()
        dirtyRect.fill()
        guard let context = NSGraphicsContext.current?.cgContext else { return }
        // The same path drives painting, animated clipping, and pointer hit testing.
        let outline = islandOutline
        context.saveGState()
        context.setShadow(offset: CGSize(width: 0, height: -2), blur: 7,
                          color: NSColor.black.withAlphaComponent(0.22).cgColor)
        theme.palette.surface.withAlphaComponent(isDragging ? 1 : 0.97).setFill()
        outline.fill()
        context.restoreGState()
        context.saveGState()
        outline.addClip()
        context.scaleBy(x: scale, y: scale)
        context.translateBy(x: oledOffset.x, y: oledOffset.y)
        let compact = max(0, 1 - progress / QiyuTokens.compactFadeEnd)
        let expanded = max(0, (progress - QiyuTokens.contentFadeStart) / (1 - QiyuTokens.contentFadeStart))
        if compact > 0 {
            if let previousGlance { draw(scene: previousGlance, alpha: compact * (1 - activityProgress)) }
            draw(scene: collapsedScene, alpha: compact * activityProgress)
        }
        if expanded > 0 {
            context.translateBy(x: floatingShift.x, y: pageTranslationY)
            if let outgoingModuleScene, moduleProgress < 1 {
                drawModule(outgoingModuleScene, detail: outgoingDetailScene, overview: outgoingOverview,
                           alpha: expanded * (1 - moduleProgress))
            }
            drawModule(expandedScene, detail: detailScene(for: module), overview: showingOverview,
                       alpha: expanded * moduleProgress)
        }
        context.restoreGState()
        if !isDragging, let notificationScene, progress < 0.2 {
            context.saveGState()
            context.scaleBy(x: scale, y: scale)
            context.translateBy(x: pageOriginX, y: noticeOriginY)
            draw(scene: notificationScene, alpha: 1 - progress / 0.2)
            context.restoreGState()
        }
        onVisualUpdate?(currentIslandRect, currentIslandCornerRadius)
    }

    private func percentile(_ values: [Double], fraction: Double) -> Double {
        guard !values.isEmpty else { return .infinity }
        let sorted = values.sorted()
        let index = min(sorted.count - 1, Int(ceil(Double(sorted.count) * fraction)) - 1)
        return sorted[max(0, index)]
    }

    private var currentIslandCornerRadius: CGFloat {
        lerp(QiyuTokens.collapsedRadius * scale, QiyuTokens.expandedRadius * scale, progress)
    }

    private func drawModule(_ scene: QiyuScene, detail: QiyuScene?, overview: Bool, alpha: CGFloat) {
        draw(scene: scene, alpha: alpha, chromeOnly: overview || detail != nil, overview: overview)
        if overview {
            for layer in [telemetryScene, wirelessScene, temporalScene, mascotScene].compactMap({ $0 }) {
                draw(scene: layer, alpha: alpha)
            }
        } else if let detail {
            draw(scene: detail, alpha: alpha)
        }
    }

    private func draw(scene: QiyuScene, alpha: CGFloat, chromeOnly: Bool = false, overview: Bool = false) {
        guard alpha > 0 else { return }
        for element in scene.elements {
            if chromeOnly && element.id == "main-card" { break }
            if element.id == "surface" || (overview && element.id == "nav-selection") { continue }
            if element.id == hoveredControl && progress > 0.9 {
                let bounds = NSRect(x: element.x, y: element.y, width: element.width, height: element.height)
                theme.palette.textPrimary.withAlphaComponent(0.10 * alpha).setFill()
                NSBezierPath(roundedRect: bounds, xRadius: element.radius, yRadius: element.radius).fill()
            }
            if element.opacity == 0 { continue }
            let role = overview && element.role == "accent" ? "text.secondary" : element.role
            let base = theme.color(overview && element.id == "clock" ? "accent" : role)
            let tint = element.id == hoveredControl ? base.blended(withFraction: 0.16, of: theme.palette.textPrimary) ?? base : base
            let color = tint.withAlphaComponent(CGFloat(element.opacity) * alpha)
            switch element.kind {
            case "rect":
                var rect = NSRect(x: element.x, y: element.y, width: element.width, height: element.height)
                if let index = element.musicBar, let barSeconds {
                    let height = MotionBridge.barHeight(index: index, seconds: barSeconds)
                    rect.origin.y = rect.midY - height / 2
                    rect.size.height = height
                }
                let path = NSBezierPath(roundedRect: rect, xRadius: element.radius, yRadius: element.radius)
                if element.strokeWidth > 0 {
                    color.setStroke()
                    path.lineWidth = element.strokeWidth
                    path.stroke()
                } else if element.shadow == true {
                    NSGraphicsContext.saveGraphicsState()
                    NSGraphicsContext.current?.cgContext.setShadow(
                        offset: CGSize(width: 0, height: 3),
                        blur: 8,
                        color: NSColor.black.withAlphaComponent(0.28).cgColor
                    )
                    color.setFill()
                    path.fill()
                    NSGraphicsContext.restoreGraphicsState()
                } else {
                    color.setFill()
                    path.fill()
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
            case "path":
                guard let points = element.points, let first = points.first else { continue }
                let path = NSBezierPath()
                path.move(to: NSPoint(x: element.x + first[0], y: element.y + first[1]))
                for point in points.dropFirst() {
                    path.line(to: NSPoint(x: element.x + point[0], y: element.y + point[1]))
                }
                if overview && element.id == "clock-chevron" {
                    path.transform(using: AffineTransform(m11: 1, m12: 0, m21: 0, m22: -1, tX: 0, tY: 2 * path.bounds.midY))
                }
                if element.closed == true { path.close() }
                if element.strokeWidth > 0 {
                    path.lineCapStyle = .round
                    path.lineJoinStyle = .round
                    color.setStroke()
                    path.lineWidth = element.strokeWidth
                    path.stroke()
                } else {
                    color.setFill()
                    path.fill()
                }
            case "image":
                let image = element.imageRef == "notification-icon"
                    ? notificationIcon
                    : (isDragging ? dragArtwork : mediaArtwork)
                guard let image else { continue }
                let rect = NSRect(
                    x: element.x,
                    y: element.y,
                    width: element.width,
                    height: element.height
                )
                NSGraphicsContext.saveGraphicsState()
                NSBezierPath(
                    roundedRect: rect,
                    xRadius: element.radius,
                    yRadius: element.radius
                ).addClip()
                image.draw(
                    in: rect,
                    from: .zero,
                    operation: .sourceOver,
                    fraction: CGFloat(element.opacity) * alpha,
                    respectFlipped: true,
                    hints: nil
                )
                NSGraphicsContext.restoreGraphicsState()
            case "text":
                guard let text = element.id == "clock" ? clockText : element.text else { continue }
                let paragraph = NSMutableParagraphStyle()
                paragraph.alignment = element.align == "center" ? .center : (element.align == "right" ? .right : .left)
                paragraph.lineBreakMode = .byTruncatingTail
                let font = QiyuFonts.font(size: element.fontSize, weight: element.semibold == true ? .semibold : .regular)
                let attrs: [NSAttributedString.Key: Any] = [
                    .font: font,
                    .foregroundColor: color,
                    .paragraphStyle: paragraph
                ]
                NSString(string: text.replacingOccurrences(of: "\n", with: " ")).draw(
                    in: NSRect(x: element.x, y: element.y, width: element.width, height: element.height),
                    withAttributes: attrs
                )
            default:
                continue
            }
        }
    }
}

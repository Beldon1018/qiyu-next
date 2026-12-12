import AppKit

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var panel: IslandPanel?
    private var globalMonitor: Any?
    private var localMonitor: Any?
    private var screenObserver: NSObjectProtocol?
    private var workspaceObservers: [NSObjectProtocol] = []
    private var accessibilityObserver: NSObjectProtocol?
    private var fullscreenMonitor: FullscreenMonitor?
    private var themeEditor: ThemeEditorWindow?

    func applicationDidFinishLaunching(_ notification: Notification) {
        QiyuFonts.register()
        let panel = IslandPanel()
        self.panel = panel
        panel.onRequestThemeEditor = { [weak self] in
            self?.openThemeEditor()
        }
        panel.orderFrontRegardless()
        panel.startScreenTracking()
        installPointerMonitors()
        let fullscreen = FullscreenMonitor()
        fullscreen.onChange = { [weak self] active in
            if active {
                self?.panel?.suspend()
            } else {
                self?.panel?.resume()
            }
        }
        fullscreen.start()
        fullscreenMonitor = fullscreen
        if ProcessInfo.processInfo.environment["QIYU_SMOKE"] == "1" {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.2) { [weak self] in
                let editorOK = self?.panel.map {
                    ThemeEditorWindow.smokeTest(current: $0.theme)
                } ?? false
                let ok = (self?.panel?.runSmokeTest() ?? false) && editorOK
                print(ok ? "QIYU_SMOKE_OK" : "QIYU_SMOKE_FAIL")
                NSApplication.shared.terminate(nil)
            }
        } else if let directory = ProcessInfo.processInfo.environment["QIYU_VISUAL_DIR"] {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.25) { [weak self] in
                let ok = self?.panel?.exportVisualFixtures(
                    to: URL(fileURLWithPath: directory)
                ) ?? false
                print(ok ? "QIYU_VISUAL_OK" : "QIYU_VISUAL_FAIL")
                NSApplication.shared.terminate(nil)
            }
        }
        screenObserver = NotificationCenter.default.addObserver(
            forName: NSApplication.didChangeScreenParametersNotification,
            object: nil,
            queue: .main
        ) { [weak self] _ in
            self?.panel?.repositionForCurrentScreen()
        }
        let workspaceCenter = NSWorkspace.shared.notificationCenter
        accessibilityObserver = workspaceCenter.addObserver(
            forName: NSWorkspace.accessibilityDisplayOptionsDidChangeNotification,
            object: nil,
            queue: .main
        ) { [weak self] _ in
            self?.panel?.refreshMotionPreference()
        }
        for name in [NSWorkspace.sessionDidResignActiveNotification, NSWorkspace.willSleepNotification] {
            workspaceObservers.append(workspaceCenter.addObserver(
                forName: name,
                object: nil,
                queue: .main
            ) { [weak self] _ in
                self?.panel?.suspend()
            })
        }
        for name in [NSWorkspace.sessionDidBecomeActiveNotification, NSWorkspace.didWakeNotification] {
            workspaceObservers.append(workspaceCenter.addObserver(
                forName: name,
                object: nil,
                queue: .main
            ) { [weak self] _ in
                self?.panel?.resume()
            })
        }
    }

    func applicationWillTerminate(_ notification: Notification) {
        if let globalMonitor {
            NSEvent.removeMonitor(globalMonitor)
        }
        if let localMonitor {
            NSEvent.removeMonitor(localMonitor)
        }
        if let screenObserver {
            NotificationCenter.default.removeObserver(screenObserver)
        }
        if let accessibilityObserver {
            NSWorkspace.shared.notificationCenter.removeObserver(accessibilityObserver)
        }
        for observer in workspaceObservers {
            NSWorkspace.shared.notificationCenter.removeObserver(observer)
        }
        panel?.stopScreenTracking()
        fullscreenMonitor?.stop()
    }

    private func openThemeEditor() {
        guard let panel else { return }
        if let themeEditor {
            themeEditor.present()
            return
        }
        let editor = ThemeEditorWindow(
            current: panel.theme,
            onPreview: { [weak panel] theme in panel?.applyTheme(theme) },
            onSave: { [weak panel] theme in panel?.applyTheme(theme) },
            onCancel: { [weak panel] theme in panel?.applyTheme(theme) }
        )
        editor.onClosed = { [weak self] in self?.themeEditor = nil }
        themeEditor = editor
        editor.present()
    }

    private func installPointerMonitors() {
        globalMonitor = NSEvent.addGlobalMonitorForEvents(
            matching: [.mouseMoved, .leftMouseDown, .rightMouseDown]
        ) { [weak self] event in
            guard let self, let panel = self.panel else { return }
            panel.updateMousePassthrough(at: NSEvent.mouseLocation)
            panel.handlePointerEvent(event)
        }

        localMonitor = NSEvent.addLocalMonitorForEvents(
            matching: [.mouseMoved, .leftMouseDown, .rightMouseDown]
        ) { [weak self] event in
            guard let self, let panel = self.panel else { return event }
            panel.updateMousePassthrough(at: NSEvent.mouseLocation)
            panel.updateHover(at: NSEvent.mouseLocation)
            panel.handlePointerEvent(event)
            return event
        }
    }
}

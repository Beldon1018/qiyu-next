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
    private var settingsWindow: SettingsWindow?
    private var onboardingWindow: OnboardingWindow?
    private var statusBar: StatusBarController?
    private var userVisibleIsland = true
    private var fullscreenActive = false
    private var sessionSuspended = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        QiyuFonts.register()
        let panel = IslandPanel()
        self.panel = panel
        panel.onRequestThemeEditor = { [weak self] in
            self?.openThemeEditor()
        }
        panel.onDockChanged = { dock in QiyuSettingsStore.dock = dock }
        reconcileIslandVisibility()
        let headless = ProcessInfo.processInfo.environment["QIYU_SMOKE"] == "1" ||
            ProcessInfo.processInfo.environment["QIYU_VISUAL_DIR"] != nil
        if !headless {
            statusBar = StatusBarController(
                onToggleVisibility: { [weak self] in self?.toggleIslandVisibility() },
                onSettings: { [weak self] in self?.openSettings() },
                onThemeEditor: { [weak self] in self?.openThemeEditor() },
                onQuit: { NSApplication.shared.terminate(nil) }
            )
            statusBar?.updateVisibility(userVisibleIsland)
            if !QiyuSettingsStore.onboardingCompleted {
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.4) { [weak self] in
                    self?.showOnboarding()
                }
            }
        }
        installPointerMonitors()
        let fullscreen = FullscreenMonitor()
        fullscreen.onChange = { [weak self] active in
            self?.fullscreenActive = active
            self?.reconcileIslandVisibility()
        }
        fullscreen.start()
        fullscreenMonitor = fullscreen
        if ProcessInfo.processInfo.environment["QIYU_SMOKE"] == "1" {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.2) { [weak self] in
                let panelOK = self?.panel?.runSmokeTest() ?? false
                let editorOK = self?.panel.map {
                    ThemeEditorWindow.smokeTest(current: $0.theme)
                } ?? false
                let settingsOK = self?.panel.map {
                    SettingsWindow.smokeTest(
                        currentTheme: $0.theme,
                        dock: $0.dock,
                        visible: self?.userVisibleIsland ?? true
                    )
                } ?? false
                let statusOK = StatusBarController.smokeTest()
                let onboardingOK = OnboardingWindow.smokeTest()
                let storeOK = QiyuSettingsStore.smokeTest()
                let ok = panelOK && editorOK && settingsOK && statusOK &&
                    onboardingOK && storeOK
                if !ok {
                    print(
                        "QIYU_SMOKE_COMPONENTS panel=\(panelOK) theme=\(editorOK) " +
                        "settings=\(settingsOK) status=\(statusOK) " +
                        "onboarding=\(onboardingOK) store=\(storeOK)"
                    )
                }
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
                self?.sessionSuspended = true
                self?.reconcileIslandVisibility()
            })
        }
        for name in [NSWorkspace.sessionDidBecomeActiveNotification, NSWorkspace.didWakeNotification] {
            workspaceObservers.append(workspaceCenter.addObserver(
                forName: name,
                object: nil,
                queue: .main
            ) { [weak self] _ in
                self?.sessionSuspended = false
                self?.reconcileIslandVisibility()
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
        statusBar = nil
        settingsWindow = nil
        onboardingWindow = nil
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

    private func openSettings() {
        guard let panel else { return }
        if let settingsWindow {
            settingsWindow.present()
            return
        }
        let settings = SettingsWindow(
            currentTheme: panel.theme,
            currentDock: panel.dock,
            scale: QiyuScale.current,
            reduceMotionMode: QiyuSettingsStore.reduceMotionMode,
            mascot: QiyuSettingsStore.mascot,
            language: QiyuSettingsStore.language,
            visible: userVisibleIsland,
            onTheme: { [weak panel] theme in panel?.applyTheme(theme) },
            onDock: { [weak panel] dock in
                QiyuSettingsStore.dock = dock
                panel?.changeDock(dock)
            },
            onScale: { scale in QiyuSettingsStore.scale = scale },
            onReduceMotion: { _ in panel.refreshMotionPreference() },
            onMascot: { [weak panel] preference in
                QiyuSettingsStore.mascot = preference
                panel?.applyMascotPreference(preference.expression)
            },
            onLanguage: { _ in },
            onVisibility: { [weak self] visible in self?.setIslandVisible(visible) },
            onEditTheme: { [weak self] in self?.openThemeEditor() }
        )
        settings.onClosed = { [weak self] in self?.settingsWindow = nil }
        settingsWindow = settings
        settings.present()
    }

    private func showOnboarding() {
        if let onboardingWindow {
            onboardingWindow.present()
            return
        }
        let onboarding = OnboardingWindow(
            onContinue: {
                QiyuSettingsStore.onboardingCompleted = true
            },
            onOpenSettings: { [weak self] in self?.openSettings() }
        )
        onboarding.onClosed = { [weak self] in self?.onboardingWindow = nil }
        onboardingWindow = onboarding
        onboarding.present()
    }

    private func toggleIslandVisibility() {
        setIslandVisible(!userVisibleIsland)
    }

    private func setIslandVisible(_ visible: Bool) {
        userVisibleIsland = visible
        statusBar?.updateVisibility(visible)
        reconcileIslandVisibility()
    }

    private func reconcileIslandVisibility() {
        guard let panel else { return }
        if userVisibleIsland && !fullscreenActive && !sessionSuspended {
            panel.resume()
        } else {
            panel.suspend()
        }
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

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
    private var aboutWindow: AboutWindow?
    private var mediaManager: MediaSessionManager?
    private var notificationManager: NotificationCenterManager?
    private var bluetoothManager: BluetoothDeviceManager?
    private var telemetryManager: SystemTelemetryManager?
    private var dailyManager: DailyBriefingManager?
    private var productivityManager: ProductivityManager?
    private var clipboardManager: ClipboardHistoryManager?
    private var mailManager: MailManager?
    private let productivityReminderNotifier = ProductivityReminderNotifier()
    private var moduleSettingsWindow: ModuleSettingsWindow?
    private var mailAccountWindow: MailAccountWindow?
    private var permissionWindow: PermissionCenterWindow?
    private var lyricsSmoke: LyricsService?
    private var statusBar: StatusBarController?
    private var userVisibleIsland = true
    private var fullscreenActive = false
    private var sessionSuspended = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        if terminateForExistingInstance() {
            return
        }
        QiyuLaunchRecovery.begin()
        if ProcessInfo.processInfo.environment["QIYU_PRODUCTIVITY_SMOKE"] == "1" {
            let ok = ProductivityManager.smokeTest()
            print(ok ? "QIYU_PRODUCTIVITY_SMOKE_OK" : "QIYU_PRODUCTIVITY_SMOKE_FAIL")
            NSApplication.shared.terminate(nil)
            return
        }
        if ProcessInfo.processInfo.environment["QIYU_CLIPBOARD_SMOKE"] == "1" {
            let ok = ClipboardHistoryManager.smokeTest()
            print(ok ? "QIYU_CLIPBOARD_SMOKE_OK" : "QIYU_CLIPBOARD_SMOKE_FAIL")
            NSApplication.shared.terminate(nil)
            return
        }
        if ProcessInfo.processInfo.environment["QIYU_MAIL_CREDENTIAL_SMOKE"] == "1" {
            let ok = MailCredentialStore.smokeTest()
            print(ok ? "QIYU_MAIL_CREDENTIAL_SMOKE_OK" : "QIYU_MAIL_CREDENTIAL_SMOKE_FAIL")
            NSApplication.shared.terminate(nil)
            return
        }
        if ProcessInfo.processInfo.environment["QIYU_LYRICS_SMOKE"] == "1" {
            runLyricsSmoke()
            return
        }
        QiyuFonts.register()
        let panel = IslandPanel()
        self.panel = panel
        let headless = ProcessInfo.processInfo.environment["QIYU_SMOKE"] == "1" ||
            ProcessInfo.processInfo.environment["QIYU_VISUAL_DIR"] != nil
        panel.onRequestSettings = { [weak self] in self?.openSettings() }
        panel.onRequestThemeEditor = { [weak self] in
            self?.openThemeEditor()
        }
        if !headless { panel.onDockChanged = { dock in QiyuSettingsStore.dock = dock } }
        let media = MediaSessionManager()
        media.onChange = { [weak panel] session, artwork in
            panel?.applyMediaSession(session)
            panel?.setMediaArtwork(artwork)
        }
        panel.onMediaToggle = { media.send(.toggle) }
        panel.onMediaPrevious = { media.send(.previous) }
        panel.onMediaNext = { media.send(.next) }
        panel.onMediaSeek = { media.send(.seek(milliseconds: $0)) }
        panel.onMediaToggleMute = { media.toggleSystemMute() }
        panel.onMediaVolumeAdjust = { media.adjustSystemVolume(by: $0) }
        if !headless {
            media.start()
        }
        mediaManager = media
        let notifications = NotificationCenterManager()
        notifications.onChange = { [weak panel] snapshot, icon in
            panel?.applyNotificationSnapshot(snapshot)
            panel?.setNotificationIcon(icon)
        }
        panel.onNotificationOpen = { notifications.openLatest() }
        panel.onNotificationDismiss = { notifications.dismissLatest() }
        panel.onNotificationClearAll = { notifications.clearAll() }
        if !headless {
            notifications.start()
        }
        notificationManager = notifications
        let bluetooth = BluetoothDeviceManager()
        bluetooth.onChange = { [weak panel] snapshot in
            panel?.applyWirelessSnapshot(snapshot)
        }
        if !headless {
            panel.applyWirelessSnapshot(
                QiyuWirelessSnapshot(devices: [], bluetoothAvailable: true)
            )
            bluetooth.start()
        }
        bluetoothManager = bluetooth
        let telemetry = SystemTelemetryManager()
        telemetry.onChange = { [weak panel] snapshot in
            panel?.applyTelemetrySnapshot(snapshot)
        }
        if !headless {
            telemetry.start()
        }
        telemetryManager = telemetry
        let daily = DailyBriefingManager()
        daily.onChange = { [weak panel] snapshot in
            panel?.applyDailySnapshot(snapshot)
        }
        if !headless {
            daily.start()
        }
        dailyManager = daily
        let productivity = ProductivityManager()
        productivity.onChange = { [weak panel] snapshot in
            panel?.applyProductivitySnapshot(snapshot)
        }
        productivity.onReminder = { [weak self] title, body in
            self?.productivityReminderNotifier.notify(title: title, body: body)
        }
        panel.onAddTask = { [weak self] in self?.promptForNewTask() }
        panel.onToggleTask = { [weak self] id in self?.productivityManager?.toggleTask(id: id) }
        panel.onDeleteTask = { [weak self] id in self?.productivityManager?.deleteTask(id: id) }
        panel.onFocusToggle = { [weak self] in self?.productivityManager?.toggleFocus() }
        panel.onFocusReset = { [weak self] in self?.productivityManager?.resetFocus() }
        if !headless {
            productivity.start()
        }
        productivityManager = productivity

        let preferences = QiyuSettingsStore.modulePreferences
        panel.applyModulePreferences(preferences)
        let clipboard = ClipboardHistoryManager()
        clipboard.onChange = { [weak panel] snapshot in
            panel?.applyShelfSnapshot(snapshot)
        }
        panel.onCopyShelfItem = { [weak clipboard] id in clipboard?.copyItem(id: id) }
        panel.onToggleShelfPin = { [weak clipboard] id in clipboard?.togglePin(id: id) }
        panel.onDeleteShelfItem = { [weak clipboard] id in clipboard?.deleteItem(id: id) }
        panel.onClearShelf = { [weak clipboard] in clipboard?.clearUnpinned() }
        if !headless {
            clipboard.setMonitoringEnabled(preferences.isEnabled(.shelf))
        }
        clipboardManager = clipboard

        let mail = MailManager()
        mail.onChange = { [weak panel] snapshot in
            panel?.applyMailSnapshot(snapshot)
        }
        mail.onReminder = { [weak self] title, body in
            self?.productivityReminderNotifier.notify(title: title, body: body)
        }
        panel.onRefreshMail = { [weak mail] in mail?.refresh(force: true) }
        panel.onCopyMailCode = { [weak self] in self?.copyMailCode() }
        if !headless {
            mail.setModuleEnabled(preferences.isEnabled(.mail))
        }
        mailManager = mail

        if let fixture = ProcessInfo.processInfo.environment["QIYU_MEDIA_FIXTURE_JSON"],
           let data = fixture.data(using: .utf8),
           let session = try? JSONDecoder().decode(QiyuMediaSession.self, from: data) {
            panel.applyMediaSession(session)
            if let artworkPath = ProcessInfo.processInfo.environment["QIYU_MEDIA_ARTWORK_FILE"] {
                panel.setMediaArtwork(NSImage(contentsOfFile: artworkPath))
            }
        }
        if let fixture = ProcessInfo.processInfo.environment["QIYU_NOTIFICATION_FIXTURE_JSON"],
           let data = fixture.data(using: .utf8),
           let snapshot = try? JSONDecoder().decode(
               QiyuNotificationSnapshot.self,
               from: data
           ) {
            panel.applyNotificationSnapshot(snapshot)
            if let iconPath = ProcessInfo.processInfo.environment["QIYU_NOTIFICATION_ICON_FILE"] {
                panel.setNotificationIcon(NSImage(contentsOfFile: iconPath))
            }
        }
        if let fixture = ProcessInfo.processInfo.environment["QIYU_WIRELESS_FIXTURE_JSON"],
           let data = fixture.data(using: .utf8),
           let snapshot = try? JSONDecoder().decode(
               QiyuWirelessSnapshot.self,
               from: data
           ) {
            panel.applyWirelessSnapshot(snapshot)
        }
        if let fixture = ProcessInfo.processInfo.environment["QIYU_TELEMETRY_FIXTURE_JSON"],
           let data = fixture.data(using: .utf8),
           let snapshot = try? JSONDecoder().decode(
               QiyuTelemetrySnapshot.self,
               from: data
           ) {
            panel.applyTelemetrySnapshot(snapshot)
        }
        if let fixture = ProcessInfo.processInfo.environment["QIYU_DAILY_FIXTURE_JSON"],
           let data = fixture.data(using: .utf8),
           let snapshot = try? JSONDecoder().decode(
               QiyuDailySnapshot.self,
               from: data
           ) {
            panel.applyDailySnapshot(snapshot)
        }
        if let fixture = ProcessInfo.processInfo.environment["QIYU_PRODUCTIVITY_FIXTURE_JSON"],
           let data = fixture.data(using: .utf8),
           let snapshot = try? JSONDecoder().decode(
               QiyuProductivitySnapshot.self,
               from: data
           ) {
            panel.applyProductivitySnapshot(snapshot)
        }
        if let fixture = ProcessInfo.processInfo.environment["QIYU_SHELF_FIXTURE_JSON"],
           let data = fixture.data(using: .utf8),
           let snapshot = try? JSONDecoder().decode(QiyuShelfSnapshot.self, from: data) {
            panel.applyShelfSnapshot(snapshot)
        }
        if let fixture = ProcessInfo.processInfo.environment["QIYU_MAIL_FIXTURE_JSON"],
           let data = fixture.data(using: .utf8),
           let snapshot = try? JSONDecoder().decode(QiyuMailSnapshot.self, from: data) {
            panel.applyMailSnapshot(snapshot)
        }
        if !headless || ProcessInfo.processInfo.environment["QIYU_SMOKE"] == "1" { reconcileIslandVisibility() }
        if !headless {
            statusBar = StatusBarController(
                onToggleVisibility: { [weak self] in self?.toggleIslandVisibility() },
                onSettings: { [weak self] in self?.openSettings() },
                onThemeEditor: { [weak self] in self?.openThemeEditor() },
                onCheckUpdates: { [weak self] in self?.openAbout(checkForUpdates: true) },
                onAbout: { [weak self] in self?.openAbout() },
                onQuit: { NSApplication.shared.terminate(nil) }
            )
            statusBar?.updateVisibility(userVisibleIsland)
            if !QiyuSettingsStore.onboardingCompleted {
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.4) { [weak self] in
                    self?.showOnboarding()
                }
            }
        }
        if !headless {
            installPointerMonitors()
            let fullscreen = FullscreenMonitor()
            fullscreen.onChange = { [weak self] active in
                self?.fullscreenActive = active
                self?.reconcileIslandVisibility()
            }
            fullscreen.start()
            fullscreenMonitor = fullscreen
        }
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
                let moduleSettingsOK = ModuleSettingsWindow.smokeTest()
                let mailAccountOK = MailAccountWindow.smokeTest()
                let clipboardOK = ClipboardHistoryManager.smokeTest()
                let permissionPolicyOK = QiyuPermissionCenter.smokeTest()
                let permissionWindowOK = PermissionCenterWindow.smokeTest()
                let networkPolicyOK = QiyuNetworkPolicy.smokeTest()
                let debugLogOK = QiyuDebugLog.smokeTest()
                let updateManifestOK = QiyuUpdateService.smokeTest()
                let aboutOK = self?.panel == nil
                    ? false
                    : AboutWindow.smokeTest(
                        diagnostics: { self?.diagnosticsReport() ?? "" }
                    )
                let storeOK = QiyuSettingsStore.smokeTest()
                let ok = panelOK && editorOK && settingsOK && statusOK &&
                    onboardingOK && aboutOK && moduleSettingsOK &&
                    mailAccountOK && clipboardOK && permissionPolicyOK &&
                    permissionWindowOK && networkPolicyOK && debugLogOK &&
                    updateManifestOK && storeOK
                if !ok {
                    print(
                        "QIYU_SMOKE_COMPONENTS panel=\(panelOK) theme=\(editorOK) " +
                        "settings=\(settingsOK) status=\(statusOK) " +
                        "onboarding=\(onboardingOK) about=\(aboutOK) " +
                        "modules=\(moduleSettingsOK) mailAccount=\(mailAccountOK) " +
                        "clipboard=\(clipboardOK) permissionPolicy=\(permissionPolicyOK) " +
                        "permissionWindow=\(permissionWindowOK) network=\(networkPolicyOK) " +
                        "debugLog=\(debugLogOK) updateManifest=\(updateManifestOK) " +
                        "store=\(storeOK)"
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

    private func terminateForExistingInstance() -> Bool {
        let environment = ProcessInfo.processInfo.environment
        let testMode = environment["QIYU_ALLOW_MULTIPLE_INSTANCES"] == "1" ||
            environment["QIYU_SMOKE"] == "1" ||
            environment["QIYU_VISUAL_DIR"] != nil ||
            environment["QIYU_PRODUCTIVITY_SMOKE"] == "1" ||
            environment["QIYU_CLIPBOARD_SMOKE"] == "1" ||
            environment["QIYU_MAIL_CREDENTIAL_SMOKE"] == "1" ||
            environment["QIYU_LYRICS_SMOKE"] == "1"
        guard !testMode else {
            return false
        }
        let bundleIdentifier = Bundle.main.bundleIdentifier ??
            "io.github.beldon1018.qiyu.next"
        let selfPID = ProcessInfo.processInfo.processIdentifier
        let existing = NSRunningApplication.runningApplications(
            withBundleIdentifier: bundleIdentifier
        ).first { $0.processIdentifier != selfPID }
        guard let existing else { return false }
        existing.activate(options: [.activateAllWindows])
        NSApplication.shared.terminate(nil)
        return true
    }

    func applicationWillTerminate(_ notification: Notification) {
        QiyuLaunchRecovery.complete()
        defer { if LocalStorage.isolated { try? FileManager.default.removeItem(at: LocalStorage.root) } }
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
        mediaManager?.stop()
        mediaManager = nil
        notificationManager?.stop()
        notificationManager = nil
        bluetoothManager?.stop()
        bluetoothManager = nil
        telemetryManager?.stop()
        telemetryManager = nil
        dailyManager?.stop()
        dailyManager = nil
        productivityManager?.stop()
        productivityManager = nil
        clipboardManager?.stop()
        clipboardManager = nil
        mailManager?.stop()
        mailManager = nil
        moduleSettingsWindow = nil
        mailAccountWindow = nil
        statusBar = nil
        settingsWindow = nil
        onboardingWindow = nil
        aboutWindow = nil
    }

    private func runLyricsSmoke() {
        let fixture = QiyuMediaSession(
            id: "lyrics-smoke",
            source: "Fixture",
            title: "Yellow",
            artist: "Coldplay",
            album: "Yellow - Single",
            durationMs: 266_773,
            positionMs: 50_000,
            state: "playing",
            canPrevious: true,
            canNext: true,
            artworkRef: nil,
            lyricLine: nil,
            systemVolume: nil,
            systemMuted: nil
        )
        let service = LyricsService()
        lyricsSmoke = service
        service.onTimelineUpdated = { [weak self] in
            let line = service.line(for: fixture)
            print("QIYU_LYRICS_SMOKE_LINE \(line ?? "")")
            print(line == nil ? "QIYU_LYRICS_SMOKE_FAIL" : "QIYU_LYRICS_SMOKE_OK")
            self?.lyricsSmoke = nil
            NSApplication.shared.terminate(nil)
        }
        _ = service.line(for: fixture)
        DispatchQueue.main.asyncAfter(deadline: .now() + 25) { [weak self] in
            print("QIYU_LYRICS_SMOKE_FAIL timeout")
            self?.lyricsSmoke = nil
            NSApplication.shared.terminate(nil)
        }
    }

    private func promptForNewTask() {
        NSApp.activate(ignoringOtherApps: true)
        let alert = NSAlert()
        alert.alertStyle = .informational
        alert.messageText = L10n.text("New task")
        alert.informativeText = L10n.text("Add a task and choose when Qiyu should remind you.")
        alert.addButton(withTitle: L10n.text("Add"))
        alert.addButton(withTitle: L10n.text("Cancel"))

        let titleField = NSTextField()
        titleField.placeholderString = L10n.text("What needs to be done?")
        titleField.widthAnchor.constraint(equalToConstant: 320).isActive = true

        let duePopup = NSPopUpButton()
        duePopup.addItems(withTitles: [
            L10n.text("No reminder"),
            L10n.text("In one hour"),
            L10n.text("Today at 18:00"),
            L10n.text("Tomorrow at 09:00"),
        ])
        duePopup.widthAnchor.constraint(equalToConstant: 180).isActive = true

        let stack = NSStackView(views: [titleField, duePopup])
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 10
        stack.frame = NSRect(x: 0, y: 0, width: 330, height: 72)
        alert.accessoryView = stack
        alert.window.initialFirstResponder = titleField
        guard alert.runModal() == .alertFirstButtonReturn else { return }
        let title = titleField.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !title.isEmpty else { return }
        productivityManager?.addTask(title: title, dueAt: taskReminderDate(for: duePopup.indexOfSelectedItem))
    }

    private func taskReminderDate(for index: Int) -> Date? {
        let now = Date()
        let calendar = Calendar.current
        switch index {
        case 1:
            return now.addingTimeInterval(60 * 60)
        case 2:
            let today = calendar.date(bySettingHour: 18, minute: 0, second: 0, of: now)
            if let today, today > now.addingTimeInterval(5 * 60) { return today }
            return calendar.date(byAdding: .day, value: 1, to: today ?? now)
        case 3:
            let tomorrow = calendar.date(byAdding: .day, value: 1, to: now) ?? now
            return calendar.date(bySettingHour: 9, minute: 0, second: 0, of: tomorrow)
        default:
            return nil
        }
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

    private func openModuleSettings() {
        guard panel != nil else { return }
        if let moduleSettingsWindow {
            moduleSettingsWindow.present()
            return
        }
        let controller = ModuleSettingsWindow(preferences: QiyuSettingsStore.modulePreferences) {
            [weak self] preferences in
            self?.applyModulePreferences(preferences)
        }
        controller.onClosed = { [weak self] in self?.moduleSettingsWindow = nil }
        moduleSettingsWindow = controller
        controller.present()
    }

    private func applyModulePreferences(_ preferences: QiyuModulePreferences) {
        QiyuSettingsStore.modulePreferences = preferences
        let value = QiyuSettingsStore.modulePreferences
        panel?.applyModulePreferences(value)
        clipboardManager?.setMonitoringEnabled(value.isEnabled(.shelf))
        mailManager?.setModuleEnabled(value.isEnabled(.mail))
    }

    private func openMailAccount() {
        guard panel != nil else { return }
        if let mailAccountWindow {
            mailAccountWindow.present()
            return
        }
        let settings = QiyuSettingsStore.mailAccount
        let hasPassword = MailCredentialStore.loadPassword(
            account: settings.credentialAccount
        )?.isEmpty == false
        let controller = MailAccountWindow(
            settings: settings,
            hasStoredPassword: hasPassword,
            onSave: { [weak self] settings, password in
                QiyuSettingsStore.mailAccount = settings
                if let password, !password.isEmpty {
                    _ = MailCredentialStore.savePassword(
                        password,
                        account: settings.credentialAccount
                    )
                }
                self?.mailManager?.settingsDidChange()
                self?.permissionWindow?.refresh()
            },
            onRemove: { [weak self] in
                _ = MailCredentialStore.deletePassword(account: settings.credentialAccount)
                QiyuSettingsStore.mailAccount = .empty
                self?.mailManager?.settingsDidChange()
                self?.permissionWindow?.refresh()
            },
            onTest: { [weak self] settings, password, completion in
                self?.mailManager?.testConnection(
                    settings: settings,
                    password: password,
                    completion: completion
                ) ?? completion("Mail manager unavailable.")
            }
        )
        controller.onClosed = { [weak self] in self?.mailAccountWindow = nil }
        mailAccountWindow = controller
        controller.present()
    }

    private func copyMailCode() {
        guard let code = mailManager?.currentCode, !code.isEmpty else { return }
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(code, forType: .string)
    }

    private func openPermissions() {
        if let permissionWindow {
            permissionWindow.present()
            return
        }
        let controller = PermissionCenterWindow(
            onOpenMailAccount: { [weak self] in
                self?.openMailAccount()
            },
            onPermissionChanged: { [weak self] kind in
                switch kind {
                case .calendar:
                    self?.dailyManager?.settingsDidChange()
                case .chatNotifications:
                    self?.notificationManager?.settingsDidChange()
                default:
                    break
                }
            }
        )
        controller.onClosed = { [weak self] in self?.permissionWindow = nil }
        permissionWindow = controller
        controller.present()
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
            notificationSettings: QiyuSettingsStore.notificationSettings,
            weatherCity: QiyuSettingsStore.weatherCity,
            calendarEnabled: QiyuSettingsStore.calendarEnabled,
            waterReminders: QiyuSettingsStore.waterRemindersEnabled,
            standReminders: QiyuSettingsStore.standRemindersEnabled,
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
            onNotificationSettings: { [weak self] _ in
                self?.notificationManager?.settingsDidChange()
                self?.permissionWindow?.refresh()
            },
            onDailySettings: { [weak self] calendarChanged in
                self?.dailyManager?.settingsDidChange(calendarUserInitiated: calendarChanged)
            },
            onProductivitySettings: { [weak self] in
                self?.productivityManager?.settingsDidChange()
                if QiyuSettingsStore.waterRemindersEnabled ||
                    QiyuSettingsStore.standRemindersEnabled {
                    QiyuPermissionCenter.shared.requestIfNeeded(.reminderNotifications) { _ in
                        self?.permissionWindow?.refresh()
                    }
                }
            },
            onModules: { [weak self] in self?.openModuleSettings() },
            onMailAccount: { [weak self] in self?.openMailAccount() },
            onPermissions: { [weak self] in self?.openPermissions() },
            onVisibility: { [weak self] visible in self?.setIslandVisible(visible) },
            onEditTheme: { [weak self] in self?.openThemeEditor() },
            onAbout: { [weak self] in self?.openAbout() }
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
            onOpenSettings: { [weak self] in self?.openSettings() },
            onOpenPermissions: { [weak self] in self?.openPermissions() }
        )
        onboarding.onClosed = { [weak self] in self?.onboardingWindow = nil }
        onboardingWindow = onboarding
        onboarding.present()
    }

    private func openAbout(checkForUpdates: Bool = false) {
        if let aboutWindow {
            aboutWindow.present()
            if checkForUpdates { aboutWindow.checkForUpdates() }
            return
        }
        let about = AboutWindow(
            diagnostics: { [weak self] in self?.diagnosticsReport() ?? "" },
            bundle: { [weak self] in self?.diagnosticsBundle() },
            onRestart: { [weak self] in self?.restartApplication() }
        )
        about.onClosed = { [weak self] in self?.aboutWindow = nil }
        aboutWindow = about
        about.present()
        if checkForUpdates { about.checkForUpdates() }
    }

    private func diagnosticsReport() -> String {
        guard let panel else { return "Qiyu Next Diagnostics\nApp unavailable" }
        return QiyuDiagnosticsService.report(diagnosticSnapshot(panel: panel))
    }

    private func diagnosticsBundle() -> Data? {
        guard let panel else { return nil }
        return QiyuDiagnosticsService.bundle(diagnosticSnapshot(panel: panel))
    }

    private func diagnosticSnapshot(panel: IslandPanel) -> QiyuDiagnosticSnapshot {
        QiyuDiagnosticSnapshot(
            theme: panel.theme.isCustom ? "custom" : panel.theme.id,
            dock: panel.dock.title,
            scale: QiyuScale.current,
            motion: QiyuSettingsStore.reduceMotionMode,
            mascot: QiyuSettingsStore.mascot,
            language: QiyuSettingsStore.language,
            visible: userVisibleIsland,
            modules: QiyuSettingsStore.modulePreferences.visibleModules.map(\.key).joined(separator: ","),
            clipboardEnabled: QiyuSettingsStore.modulePreferences.isEnabled(.shelf),
            mailConfigured: QiyuSettingsStore.mailAccount.isConfigured
        )
    }

    private func restartApplication() {
        guard let executable = Bundle.main.executableURL else { return }
        let process = Process()
        process.executableURL = executable
        do {
            try process.run()
            NSApplication.shared.terminate(nil)
        } catch {
            NSLog("Unable to restart Qiyu Next: %@", error.localizedDescription)
        }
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
            if event.type == .mouseMoved { panel.updateHover(at: NSEvent.mouseLocation) }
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

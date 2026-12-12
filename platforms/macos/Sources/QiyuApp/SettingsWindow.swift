import AppKit
import UniformTypeIdentifiers

final class SettingsWindow: NSWindowController, NSWindowDelegate {
    private let storageWarning = NSTextField(labelWithString: L10n.text("Some changes may not be saved"))
    private let backupStatus = NSTextField(wrappingLabelWithString: "")
    private let themePopup = NSPopUpButton()
    private let dockPopup = NSPopUpButton()
    private let scalePopup = NSPopUpButton()
    private let motionPopup = NSPopUpButton()
    private let mascotPopup = NSPopUpButton()
    private let languagePopup = NSPopUpButton()
    private let notificationPreviewPopup = NSPopUpButton()
    private let pages = [NSStackView(), NSStackView(), NSStackView()]
    private let preview = NSView()
    private let notificationEnabledCheck = NSSwitch()
    private let notificationDndCheck = NSSwitch()
    private let calendarCheck = NSSwitch()
    private let waterReminderCheck = NSSwitch()
    private let standReminderCheck = NSSwitch()
    private let visibilityCheck = NSSwitch()
    private let weatherCityField = NSTextField()
    private let onTheme: (QiyuActiveTheme) -> Void
    private let onDock: (QiyuDock) -> Void
    private let onScale: (CGFloat) -> Void
    private let onReduceMotion: (QiyuReduceMotionMode) -> Void
    private let onMascot: (QiyuMascotPreference) -> Void
    private let onLanguage: (QiyuLanguageMode) -> Void
    private let onNotificationSettings: (QiyuNotificationSettings) -> Void
    private let onDailySettings: (Bool) -> Void
    private let onProductivitySettings: () -> Void
    private let onModules: () -> Void
    private let onMailAccount: () -> Void
    private let onPermissions: () -> Void
    private let onVisibility: (Bool) -> Void
    private let onEditTheme: () -> Void
    private let onAbout: () -> Void
    private var themes: [QiyuActiveTheme]
    private let scales: [CGFloat] = [0.8, 1.0, 1.2, 1.4]
    var onClosed: (() -> Void)?

    init(
        currentTheme: QiyuActiveTheme,
        currentDock: QiyuDock,
        scale: CGFloat,
        reduceMotionMode: QiyuReduceMotionMode,
        mascot: QiyuMascotPreference,
        language: QiyuLanguageMode,
        notificationSettings: QiyuNotificationSettings,
        weatherCity: String,
        calendarEnabled: Bool,
        waterReminders: Bool,
        standReminders: Bool,
        visible: Bool,
        onTheme: @escaping (QiyuActiveTheme) -> Void,
        onDock: @escaping (QiyuDock) -> Void,
        onScale: @escaping (CGFloat) -> Void,
        onReduceMotion: @escaping (QiyuReduceMotionMode) -> Void,
        onMascot: @escaping (QiyuMascotPreference) -> Void,
        onLanguage: @escaping (QiyuLanguageMode) -> Void,
        onNotificationSettings: @escaping (QiyuNotificationSettings) -> Void,
        onDailySettings: @escaping (Bool) -> Void,
        onProductivitySettings: @escaping () -> Void,
        onModules: @escaping () -> Void,
        onMailAccount: @escaping () -> Void,
        onPermissions: @escaping () -> Void,
        onVisibility: @escaping (Bool) -> Void,
        onEditTheme: @escaping () -> Void,
        onAbout: @escaping () -> Void
    ) {
        self.onTheme = onTheme
        self.onDock = onDock
        self.onScale = onScale
        self.onReduceMotion = onReduceMotion
        self.onMascot = onMascot
        self.onLanguage = onLanguage
        self.onNotificationSettings = onNotificationSettings
        self.onDailySettings = onDailySettings
        self.onProductivitySettings = onProductivitySettings
        self.onModules = onModules
        self.onMailAccount = onMailAccount
        self.onPermissions = onPermissions
        self.onVisibility = onVisibility
        self.onEditTheme = onEditTheme
        self.onAbout = onAbout
        themes = QiyuThemeStore.builtInThemes
        if let custom = QiyuThemeStore.customTheme() {
            themes.append(custom)
        }
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 560, height: 650),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false
        )
        window.title = L10n.text("Qiyu Settings")
        window.isReleasedWhenClosed = false
        window.center()
        super.init(window: window)
        window.delegate = self
        buildInterface(
            currentTheme: currentTheme,
            currentDock: currentDock,
            scale: scale,
            reduceMotionMode: reduceMotionMode,
            mascot: mascot,
            language: language,
            notificationSettings: notificationSettings,
            weatherCity: weatherCity,
            calendarEnabled: calendarEnabled,
            waterReminders: waterReminders,
            standReminders: standReminders,
            visible: visible
        )
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) is not supported")
    }

    @objc private func updateStorageWarning(_ notification: Notification? = nil) {
        storageWarning.isHidden = !LocalStorage.hasFailures
    }

    func present() {
        guard let window else { return }
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    func windowWillClose(_ notification: Notification) {
        onClosed?()
    }

    static func smokeTest(
        currentTheme: QiyuActiveTheme,
        dock: QiyuDock,
        visible: Bool
    ) -> Bool {
        let window = SettingsWindow(
            currentTheme: currentTheme,
            currentDock: dock,
            scale: QiyuScale.current,
            reduceMotionMode: QiyuSettingsStore.reduceMotionMode,
            mascot: QiyuSettingsStore.mascot,
            language: QiyuSettingsStore.language,
            notificationSettings: QiyuSettingsStore.notificationSettings,
            weatherCity: QiyuSettingsStore.weatherCity,
            calendarEnabled: QiyuSettingsStore.calendarEnabled,
            waterReminders: QiyuSettingsStore.waterRemindersEnabled,
            standReminders: QiyuSettingsStore.standRemindersEnabled,
            visible: visible,
            onTheme: { _ in },
            onDock: { _ in },
            onScale: { _ in },
            onReduceMotion: { _ in },
            onMascot: { _ in },
            onLanguage: { _ in },
            onNotificationSettings: { _ in },
            onDailySettings: { _ in },
            onProductivitySettings: {},
            onModules: {},
            onMailAccount: {},
            onPermissions: {},
            onVisibility: { _ in },
            onEditTheme: {},
            onAbout: {}
        )
        guard let content = window.window?.contentView else { return false }
        for page in window.pages {
            page.layoutSubtreeIfNeeded()
            guard !page.arrangedSubviews.isEmpty else { return false }
        }
        guard Self.containsIdentifier("backup.export", in: window.pages[1]),
              Self.containsIdentifier("backup.import", in: window.pages[1]),
              Self.containsIdentifier("legacy.import", in: window.pages[1]) else {
            return false
        }
        if let directory = ProcessInfo.processInfo.environment["QIYU_SETTINGS_DIR"] {
            if let tab = Int(ProcessInfo.processInfo.environment["QIYU_SETTINGS_PAGE"] ?? ""),
               window.pages.indices.contains(tab),
               let selector = content.subviews.compactMap({ $0 as? NSSegmentedControl }).first {
                selector.selectedSegment = tab
                window.selectPage(selector)
            }
            content.layoutSubtreeIfNeeded()
            content.displayIfNeeded()
            guard let rep = content.bitmapImageRepForCachingDisplay(in: content.bounds) else {
                return false
            }
            content.cacheDisplay(in: content.bounds, to: rep)
            do {
                try FileManager.default.createDirectory(
                    at: URL(fileURLWithPath: directory),
                    withIntermediateDirectories: true
                )
                guard let data = rep.representation(using: .png, properties: [:]) else {
                    return false
                }
                try data.write(
                    to: URL(fileURLWithPath: directory).appendingPathComponent("settings.png")
                )
            } catch {
                return false
            }
        }
        return true
    }

    private func buildInterface(
        currentTheme: QiyuActiveTheme,
        currentDock: QiyuDock,
        scale: CGFloat,
        reduceMotionMode: QiyuReduceMotionMode,
        mascot: QiyuMascotPreference,
        language: QiyuLanguageMode,
        notificationSettings: QiyuNotificationSettings,
        weatherCity: String,
        calendarEnabled: Bool,
        waterReminders: Bool,
        standReminders: Bool,
        visible: Bool
    ) {
        guard let content = window?.contentView else { return }
        content.wantsLayer = true
        content.layer?.backgroundColor = NSColor.windowBackgroundColor.cgColor
        let title = NSTextField(labelWithString: L10n.text("Qiyu Settings"))
        title.font = QiyuFonts.font(size: 23, weight: .semibold)
        let tabs = NSSegmentedControl(labels: ["Appearance", "Modules & Services", "Alerts"].map(L10n.text),
                                      trackingMode: .selectOne, target: self, action: #selector(selectPage(_:)))
        tabs.selectedSegment = 0
        tabs.segmentStyle = .rounded
        tabs.segmentDistribution = .fillEqually
        let about = NSButton(title: L10n.text("About & Diagnostics…"), target: self, action: #selector(openAbout))
        let close = NSButton(title: L10n.text("Close"), target: self, action: #selector(closeSettings))
        close.keyEquivalent = "\u{1b}"
        storageWarning.font = .systemFont(ofSize: 12, weight: .medium)
        storageWarning.textColor = .systemRed
        NotificationCenter.default.addObserver(self, selector: #selector(updateStorageWarning(_:)),
                                               name: LocalStorage.statusChanged, object: nil)
        updateStorageWarning()
        for view in [title, tabs, about, close, storageWarning] as [NSView] {
            view.translatesAutoresizingMaskIntoConstraints = false
            content.addSubview(view)
        }
        NSLayoutConstraint.activate([
            title.topAnchor.constraint(equalTo: content.topAnchor, constant: 22),
            title.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 28),
            storageWarning.centerYAnchor.constraint(equalTo: title.centerYAnchor),
            storageWarning.trailingAnchor.constraint(equalTo: tabs.trailingAnchor),
            storageWarning.leadingAnchor.constraint(greaterThanOrEqualTo: title.trailingAnchor, constant: 12),
            tabs.topAnchor.constraint(equalTo: title.bottomAnchor, constant: 17),
            tabs.leadingAnchor.constraint(equalTo: title.leadingAnchor),
            tabs.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -28),
            close.bottomAnchor.constraint(equalTo: content.bottomAnchor, constant: -20),
            close.trailingAnchor.constraint(equalTo: tabs.trailingAnchor),
            about.leadingAnchor.constraint(equalTo: title.leadingAnchor),
            about.centerYAnchor.constraint(equalTo: close.centerYAnchor),
        ])
        for (index, page) in pages.enumerated() {
            page.orientation = .vertical
            page.alignment = .leading
            page.spacing = 14
            page.translatesAutoresizingMaskIntoConstraints = false
            content.addSubview(page)
            NSLayoutConstraint.activate([
                page.topAnchor.constraint(equalTo: tabs.bottomAnchor, constant: 20),
                page.leadingAnchor.constraint(equalTo: tabs.leadingAnchor),
                page.trailingAnchor.constraint(equalTo: tabs.trailingAnchor),
            ])
            page.isHidden = index != 0
        }

        func menu(_ popup: NSPopUpButton, _ choices: [String], _ index: Int, _ action: Selector) {
            popup.addItems(withTitles: choices)
            popup.selectItem(at: index)
            popup.target = self
            popup.action = action
            popup.widthAnchor.constraint(equalToConstant: 186).isActive = true
        }
        func toggle(_ control: NSSwitch, _ enabled: Bool, _ action: Selector) {
            control.state = enabled ? .on : .off
            control.target = self
            control.action = action
        }
        menu(themePopup, themes.map(\.name), themes.firstIndex { $0.id == currentTheme.id } ?? 0, #selector(themeChanged))
        menu(dockPopup, QiyuDock.allCases.map(\.title), QiyuDock.allCases.firstIndex(of: currentDock) ?? 0, #selector(dockChanged))
        let scaleIndex = scales.indices.min { abs(scales[$0] - scale) < abs(scales[$1] - scale) } ?? 1
        menu(scalePopup, scales.map { "\(Int($0 * 100))%" }, scaleIndex, #selector(scaleChanged))
        menu(motionPopup, QiyuReduceMotionMode.allCases.map(\.title), QiyuReduceMotionMode.allCases.firstIndex(of: reduceMotionMode) ?? 0, #selector(motionChanged))
        menu(mascotPopup, QiyuMascotPreference.allCases.map(\.title), QiyuMascotPreference.allCases.firstIndex(of: mascot) ?? 0, #selector(mascotChanged))
        menu(languagePopup, QiyuLanguageMode.allCases.map(\.title), QiyuLanguageMode.allCases.firstIndex(of: language) ?? 0, #selector(languageChanged))
        menu(notificationPreviewPopup, QiyuNotificationPreviewMode.allCases.map(\.title), QiyuNotificationPreviewMode.allCases.firstIndex(of: notificationSettings.previewMode) ?? 0, #selector(notificationPreviewChanged))
        toggle(notificationEnabledCheck, notificationSettings.enabled, #selector(notificationEnabledChanged))
        toggle(notificationDndCheck, notificationSettings.doNotDisturb, #selector(notificationDndChanged))
        toggle(calendarCheck, calendarEnabled, #selector(calendarEnabledChanged))
        toggle(waterReminderCheck, waterReminders, #selector(productivityReminderChanged))
        toggle(standReminderCheck, standReminders, #selector(productivityReminderChanged))
        toggle(visibilityCheck, visible, #selector(visibilityChanged))
        weatherCityField.stringValue = weatherCity
        weatherCityField.placeholderString = L10n.text("Shanghai")
        weatherCityField.target = self
        weatherCityField.action = #selector(weatherCityChanged)
        weatherCityField.cell?.sendsActionOnEndEditing = true
        weatherCityField.widthAnchor.constraint(equalToConstant: 186).isActive = true
        let edit = NSButton(title: L10n.text("Edit…"), target: self, action: #selector(editTheme))
        let modules = NSButton(title: L10n.text("Manage Modules…"), target: self, action: #selector(openModules))
        let mail = NSButton(title: L10n.text("Mail account…"), target: self, action: #selector(openMailAccount))
        let permissions = NSButton(
            title: L10n.text("Permissions…"),
            target: self,
            action: #selector(openPermissions)
        )
        let exportBackup = NSButton(
            title: L10n.text("Export Backup…"),
            target: self,
            action: #selector(exportBackup)
        )
        exportBackup.identifier = NSUserInterfaceItemIdentifier("backup.export")
        exportBackup.widthAnchor.constraint(equalToConstant: 128).isActive = true
        let importBackup = NSButton(
            title: L10n.text("Import Backup…"),
            target: self,
            action: #selector(importBackup)
        )
        importBackup.identifier = NSUserInterfaceItemIdentifier("backup.import")
        importBackup.widthAnchor.constraint(equalToConstant: 128).isActive = true
        let legacyImport = NSButton(
            title: L10n.text("Import Old Qiyu Data…"),
            target: self,
            action: #selector(importLegacySettings)
        )
        legacyImport.identifier = NSUserInterfaceItemIdentifier("legacy.import")
        backupStatus.font = QiyuFonts.font(size: 12)
        backupStatus.textColor = .secondaryLabelColor
        backupStatus.isHidden = true
        backupStatus.widthAnchor.constraint(equalToConstant: 496).isActive = true
        backupStatus.setAccessibilityLabel(L10n.text("Backup status"))

        updatePreview(currentTheme)
        preview.widthAnchor.constraint(equalToConstant: 504).isActive = true
        preview.heightAnchor.constraint(equalToConstant: 69).isActive = true
        pages[0].addArrangedSubview(preview)
        group(0, [row("Theme", themePopup, edit), row("Dock", dockPopup), row("Scale", scalePopup),
                  row("Motion", motionPopup), row("Mascot", mascotPopup), row("Language", languagePopup),
                  row("Show Island", visibilityCheck)])
        note(0, "Scale and language apply after restart.")
        group(1, [row("Modules", modules), row("Mail", mail), row("Permissions", permissions)])
        note(1, "Enable Shelf to save copied text locally. Mail requires an account and an enabled module.")
        group(1, [row("Weather city", weatherCityField), row("Enable calendar", calendarCheck)])
        note(1, "Today uses your city for weather. Calendar access is optional.")
        group(1, [row("Backup", exportBackup, importBackup), row("Old Qiyu Data", legacyImport)])
        note(1, "Backup exports include settings, themes, tasks, focus state, Shelf text, and mail account metadata. Legacy import only includes allowlisted preferences; credentials, logs, notifications, caches, and messages are always excluded.")
        pages[1].addArrangedSubview(backupStatus)
        group(2, [row("Enable notifications", notificationEnabledCheck), row("Notification preview", notificationPreviewPopup),
                  row("Do not disturb", notificationDndCheck)])
        note(2, "These options control chat messages shown on the island.")
        group(2, [row("Water reminders", waterReminderCheck), row("Stand reminders", standReminderCheck)])
        note(2, "Water every 60 minutes and standing every 45 minutes while Qiyu is running.")
    }

    private func updatePreview(_ theme: QiyuActiveTheme) {
        let palette = theme.palette
        preview.wantsLayer = true
        preview.layer?.backgroundColor = palette.surface.cgColor
        preview.layer?.cornerRadius = 18
        preview.subviews.forEach { $0.removeFromSuperview() }
        let name = NSTextField(labelWithString: theme.name)
        name.font = QiyuFonts.font(size: 18, weight: .semibold)
        name.textColor = palette.textPrimary
        name.frame = NSRect(x: 20, y: 23, width: 252, height: 24)
        preview.addSubview(name)
        for (index, color) in [palette.accent, palette.success, palette.warning, palette.danger, palette.textPrimary].enumerated() {
            let dot = NSView(frame: NSRect(x: 312 + index * 36, y: 21, width: 27, height: 27))
            dot.wantsLayer = true
            dot.layer?.cornerRadius = 13.5
            dot.layer?.backgroundColor = color.cgColor
            preview.addSubview(dot)
        }
    }

    @objc private func selectPage(_ sender: NSSegmentedControl) {
        for (index, page) in pages.enumerated() { page.isHidden = index != sender.selectedSegment }
    }

    private func note(_ index: Int, _ key: String) {
        let label = NSTextField(wrappingLabelWithString: L10n.text(key))
        label.textColor = .secondaryLabelColor
        label.font = QiyuFonts.font(size: 13)
        label.widthAnchor.constraint(equalToConstant: 496).isActive = true
        pages[index].addArrangedSubview(label)
    }

    private func group(_ index: Int, _ rows: [NSView]) {
        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 0
        stack.edgeInsets = NSEdgeInsets(top: 5, left: 18, bottom: 5, right: 18)
        stack.wantsLayer = true
        stack.layer?.backgroundColor = NSColor.controlBackgroundColor.cgColor
        stack.layer?.cornerRadius = 15
        for (i, row) in rows.enumerated() {
            if i > 0 {
                let rule = NSBox()
                rule.boxType = .separator
                rule.widthAnchor.constraint(equalToConstant: 468).isActive = true
                stack.addArrangedSubview(rule)
            }
            stack.addArrangedSubview(row)
        }
        pages[index].addArrangedSubview(stack)
    }

    private func row(_ key: String, _ controls: NSControl...) -> NSStackView {
        let caption = NSTextField(labelWithString: L10n.text(key))
        caption.font = QiyuFonts.font(size: 14)
        controls.first?.setAccessibilityLabel(caption.stringValue)
        let row = NSStackView(views: [caption, NSView()] + controls)
        row.orientation = .horizontal
        row.alignment = .centerY
        row.spacing = 8
        row.widthAnchor.constraint(equalToConstant: 468).isActive = true
        row.heightAnchor.constraint(equalToConstant: 42).isActive = true
        return row
    }

    @objc private func themeChanged() {
        guard themes.indices.contains(themePopup.indexOfSelectedItem) else { return }
        let theme = themes[themePopup.indexOfSelectedItem]
        updatePreview(theme)
        QiyuThemeStore.select(theme)
        onTheme(theme)
    }

    @objc private func editTheme() {
        onEditTheme()
    }

    @objc private func dockChanged() {
        let docks = QiyuDock.allCases
        guard docks.indices.contains(dockPopup.indexOfSelectedItem) else { return }
        let dock = docks[dockPopup.indexOfSelectedItem]
        QiyuSettingsStore.dock = dock
        onDock(dock)
    }

    @objc private func scaleChanged() {
        guard scales.indices.contains(scalePopup.indexOfSelectedItem) else { return }
        let scale = scales[scalePopup.indexOfSelectedItem]
        QiyuSettingsStore.scale = scale
        onScale(scale)
    }

    @objc private func motionChanged() {
        let modes = QiyuReduceMotionMode.allCases
        guard modes.indices.contains(motionPopup.indexOfSelectedItem) else { return }
        let mode = modes[motionPopup.indexOfSelectedItem]
        QiyuSettingsStore.reduceMotionMode = mode
        onReduceMotion(mode)
    }

    @objc private func mascotChanged() {
        let preferences = QiyuMascotPreference.allCases
        guard preferences.indices.contains(mascotPopup.indexOfSelectedItem) else { return }
        let preference = preferences[mascotPopup.indexOfSelectedItem]
        QiyuSettingsStore.mascot = preference
        onMascot(preference)
    }

    @objc private func languageChanged() {
        let modes = QiyuLanguageMode.allCases
        guard modes.indices.contains(languagePopup.indexOfSelectedItem) else { return }
        let mode = modes[languagePopup.indexOfSelectedItem]
        QiyuSettingsStore.language = mode
        onLanguage(mode)
    }

    @objc private func notificationPreviewChanged() {
        let modes = QiyuNotificationPreviewMode.allCases
        guard modes.indices.contains(notificationPreviewPopup.indexOfSelectedItem) else {
            return
        }
        let settings = QiyuNotificationSettings(
            enabled: notificationEnabledCheck.state == .on,
            previewMode: modes[notificationPreviewPopup.indexOfSelectedItem],
            doNotDisturb: notificationDndCheck.state == .on
        )
        QiyuSettingsStore.notificationSettings = settings
        onNotificationSettings(settings)
    }

    @objc private func notificationDndChanged() {
        let settings = QiyuNotificationSettings(
            enabled: notificationEnabledCheck.state == .on,
            previewMode: QiyuNotificationPreviewMode.allCases[
                max(0, notificationPreviewPopup.indexOfSelectedItem)
            ],
            doNotDisturb: notificationDndCheck.state == .on
        )
        QiyuSettingsStore.notificationSettings = settings
        onNotificationSettings(settings)
    }

    @objc private func weatherCityChanged() {
        QiyuSettingsStore.weatherCity = weatherCityField.stringValue
        weatherCityField.stringValue = QiyuSettingsStore.weatherCity
        onDailySettings(false)
    }

    @objc private func calendarEnabledChanged() {
        QiyuSettingsStore.calendarEnabled = calendarCheck.state == .on
        onDailySettings(true)
    }

    @objc private func productivityReminderChanged() {
        QiyuSettingsStore.waterRemindersEnabled = waterReminderCheck.state == .on
        QiyuSettingsStore.standRemindersEnabled = standReminderCheck.state == .on
        onProductivitySettings()
    }

    @objc private func notificationEnabledChanged() {
        let modes = QiyuNotificationPreviewMode.allCases
        let settings = QiyuNotificationSettings(
            enabled: notificationEnabledCheck.state == .on,
            previewMode: modes[max(0, notificationPreviewPopup.indexOfSelectedItem)],
            doNotDisturb: notificationDndCheck.state == .on
        )
        QiyuSettingsStore.notificationSettings = settings
        onNotificationSettings(settings)
    }

    @objc private func openModules() {
        onModules()
    }

    @objc private func openMailAccount() {
        onMailAccount()
    }

    @objc private func openPermissions() {
        onPermissions()
    }

    @objc private func exportBackup() {
        let panel = NSSavePanel()
        panel.allowedContentTypes = [.json]
        panel.canCreateDirectories = true
        panel.nameFieldStringValue = "QiyuNext-backup-\(Self.backupDateStamp()).json"
        panel.title = L10n.text("Export Backup…")
        panel.prompt = L10n.text("Export")
        guard panel.runModal() == .OK, let url = panel.url else { return }
        do {
            let data = try LocalStorage.exportBackupData()
            try data.write(to: url, options: .atomic)
            try? FileManager.default.setAttributes(
                [.posixPermissions: 0o600],
                ofItemAtPath: url.path
            )
            showBackupStatus(L10n.text("Backup exported."), error: false)
        } catch {
            showBackupStatus(backupErrorMessage(error, fallback: "Unable to export backup."), error: true)
        }
    }

    @objc private func importLegacySettings() {
        do {
            let preview = try LocalStorage.previewLegacyMigration()
            if preview.alreadyImported {
                showBackupStatus(L10n.text("Old Qiyu settings were already imported."), error: false)
                return
            }
            guard preview.available, let source = preview.source else {
                showBackupStatus(
                    L10n.text("No old Qiyu or Jarvis preferences were found."),
                    error: true
                )
                return
            }
            let sourceName = source == "jarvis" ? "Jarvis" : "Qiyu"
            let alert = NSAlert()
            alert.messageText = L10n.text("Import old Qiyu preferences?")
            alert.informativeText = String(
                format: L10n.text(
                    "Found %d legacy preferences in %@. Credentials, logs, notifications, and caches are not imported."
                ),
                preview.settingsCount,
                sourceName
            )
            alert.addButton(withTitle: L10n.text("Import"))
            alert.addButton(withTitle: L10n.text("Cancel"))
            guard alert.runModal() == .alertFirstButtonReturn else { return }
            let result = try LocalStorage.importLegacyMigration(source: source)
            showBackupStatus(
                String(
                    format: L10n.text("Imported %d old preferences. Restart Qiyu to apply."),
                    result.settingsCount
                ),
                error: false
            )
        } catch LocalStorage.Failure.alreadyDone {
            showBackupStatus(L10n.text("Old Qiyu settings were already imported."), error: false)
        } catch {
            showBackupStatus(
                backupErrorMessage(error, fallback: "Unable to import old Qiyu settings."),
                error: true
            )
        }
    }

    @objc private func importBackup() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.json]
        panel.allowsMultipleSelection = false
        panel.canChooseDirectories = false
        panel.canChooseFiles = true
        panel.title = L10n.text("Import Backup…")
        panel.prompt = L10n.text("Import")
        guard panel.runModal() == .OK, let url = panel.url else { return }
        do {
            let data = try Data(contentsOf: url, options: .mappedIfSafe)
            try LocalStorage.importBackupData(data)
            showBackupStatus(
                L10n.text("Backup imported. Restart Qiyu to apply."),
                error: false
            )
        } catch {
            showBackupStatus(backupErrorMessage(error, fallback: "Unable to import backup."), error: true)
        }
    }

    private func showBackupStatus(_ message: String, error: Bool) {
        backupStatus.stringValue = message
        backupStatus.textColor = error ? .systemRed : .systemGreen
        backupStatus.isHidden = false
        backupStatus.setAccessibilityValue(message)
    }

    private func backupErrorMessage(_ error: Error, fallback: String) -> String {
        guard let failure = error as? LocalStorage.Failure else { return L10n.text(fallback) }
        switch failure {
        case .incompatible:
            return L10n.text("This backup was created by a newer version of Qiyu.")
        case .tooLarge:
            return L10n.text("The selected backup is too large.")
        case .busy, .unavailable:
            return L10n.text("Qiyu storage is unavailable. Close other copies of Qiyu and try again.")
        case .invalid, .conflict, .alreadyDone:
            return L10n.text("This backup is invalid or damaged.")
        }
    }

    private static func backupDateStamp() -> String {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = "yyyy-MM-dd"
        return formatter.string(from: Date())
    }

    private static func containsIdentifier(_ identifier: String, in view: NSView) -> Bool {
        if view.identifier?.rawValue == identifier { return true }
        return view.subviews.contains { containsIdentifier(identifier, in: $0) }
    }

    @objc private func visibilityChanged() {
        onVisibility(visibilityCheck.state == .on)
    }

    @objc private func closeSettings() {
        close()
    }

    @objc private func openAbout() {
        onAbout()
    }
}

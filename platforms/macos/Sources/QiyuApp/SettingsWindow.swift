import AppKit

final class SettingsWindow: NSWindowController, NSWindowDelegate {
    private let themePopup = NSPopUpButton()
    private let dockPopup = NSPopUpButton()
    private let scalePopup = NSPopUpButton()
    private let motionPopup = NSPopUpButton()
    private let mascotPopup = NSPopUpButton()
    private let languagePopup = NSPopUpButton()
    private let notificationPreviewPopup = NSPopUpButton()
    private let notificationEnabledCheck = NSButton(
        checkboxWithTitle: L10n.text("Enable notifications"),
        target: nil,
        action: nil
    )
    private let notificationDndCheck = NSButton(
        checkboxWithTitle: L10n.text("Do not disturb"),
        target: nil,
        action: nil
    )
    private let weatherCityField = NSTextField()
    private let calendarCheck = NSButton(
        checkboxWithTitle: L10n.text("Enable calendar"),
        target: nil,
        action: nil
    )
    private let waterReminderCheck = NSButton(
        checkboxWithTitle: L10n.text("Water reminders"),
        target: nil,
        action: nil
    )
    private let standReminderCheck = NSButton(
        checkboxWithTitle: L10n.text("Stand reminders"),
        target: nil,
        action: nil
    )
    private let visibilityCheck = NSButton(
        checkboxWithTitle: L10n.text("Show Island"),
        target: nil,
        action: nil
    )
    private let onTheme: (QiyuActiveTheme) -> Void
    private let onDock: (QiyuDock) -> Void
    private let onScale: (CGFloat) -> Void
    private let onReduceMotion: (QiyuReduceMotionMode) -> Void
    private let onMascot: (QiyuMascotPreference) -> Void
    private let onLanguage: (QiyuLanguageMode) -> Void
    private let onNotificationSettings: (QiyuNotificationSettings) -> Void
    private let onDailySettings: () -> Void
    private let onProductivitySettings: () -> Void
    private let onModules: () -> Void
    private let onMailAccount: () -> Void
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
        onDailySettings: @escaping () -> Void,
        onProductivitySettings: @escaping () -> Void,
        onModules: @escaping () -> Void,
        onMailAccount: @escaping () -> Void,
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
        self.onVisibility = onVisibility
        self.onEditTheme = onEditTheme
        self.onAbout = onAbout
        themes = QiyuThemeStore.builtInThemes
        if let custom = QiyuThemeStore.customTheme() {
            themes.append(custom)
        }
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 560, height: 890),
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
            onDailySettings: {},
            onProductivitySettings: {},
            onModules: {},
            onMailAccount: {},
            onVisibility: { _ in },
            onEditTheme: {},
            onAbout: {}
        )
        guard let content = window.window?.contentView else { return false }
        if let directory = ProcessInfo.processInfo.environment["QIYU_SETTINGS_DIR"] {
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
        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 14
        stack.translatesAutoresizingMaskIntoConstraints = false
        content.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 30),
            stack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -30),
            stack.topAnchor.constraint(equalTo: content.topAnchor, constant: 24),
        ])

        let title = NSTextField(labelWithString: L10n.text("Qiyu Settings"))
        title.font = QiyuFonts.font(size: 24, weight: .semibold)
        stack.addArrangedSubview(title)

        themePopup.addItems(withTitles: themes.map(\.name))
        if let index = themes.firstIndex(where: { $0.id == currentTheme.id }) {
            themePopup.selectItem(at: index)
        }
        themePopup.target = self
        themePopup.action = #selector(themeChanged)
        themePopup.widthAnchor.constraint(equalToConstant: 230).isActive = true
        let editTheme = NSButton(title: L10n.text("Edit…"), target: self, action: #selector(editTheme))
        let themeRow = row(label: L10n.text("Theme"), controls: [themePopup, editTheme])
        stack.addArrangedSubview(themeRow)

        dockPopup.addItems(withTitles: QiyuDock.allCases.map(\.title))
        dockPopup.selectItem(at: QiyuDock.allCases.firstIndex(of: currentDock) ?? 0)
        dockPopup.target = self
        dockPopup.action = #selector(dockChanged)
        dockPopup.widthAnchor.constraint(equalToConstant: 150).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Dock"), controls: [dockPopup]))

        scalePopup.addItems(withTitles: scales.map { "\(Int($0 * 100))%" })
        let scaleIndex = scales.enumerated().min {
            abs($0.element - scale) < abs($1.element - scale)
        }?.offset ?? 1
        scalePopup.selectItem(at: scaleIndex)
        scalePopup.target = self
        scalePopup.action = #selector(scaleChanged)
        scalePopup.widthAnchor.constraint(equalToConstant: 150).isActive = true
        let restart = NSTextField(labelWithString: L10n.text("Applies after restart"))
        restart.textColor = .secondaryLabelColor
        stack.addArrangedSubview(row(label: L10n.text("Scale"), controls: [scalePopup, restart]))

        motionPopup.addItems(withTitles: QiyuReduceMotionMode.allCases.map(\.title))
        motionPopup.selectItem(
            at: QiyuReduceMotionMode.allCases.firstIndex(of: reduceMotionMode) ?? 0
        )
        motionPopup.target = self
        motionPopup.action = #selector(motionChanged)
        motionPopup.widthAnchor.constraint(equalToConstant: 190).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Motion"), controls: [motionPopup]))

        mascotPopup.addItems(withTitles: QiyuMascotPreference.allCases.map(\.title))
        mascotPopup.selectItem(at: QiyuMascotPreference.allCases.firstIndex(of: mascot) ?? 0)
        mascotPopup.target = self
        mascotPopup.action = #selector(mascotChanged)
        mascotPopup.widthAnchor.constraint(equalToConstant: 190).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Mascot"), controls: [mascotPopup]))

        languagePopup.addItems(withTitles: QiyuLanguageMode.allCases.map(\.title))
        languagePopup.selectItem(at: QiyuLanguageMode.allCases.firstIndex(of: language) ?? 0)
        languagePopup.target = self
        languagePopup.action = #selector(languageChanged)
        languagePopup.widthAnchor.constraint(equalToConstant: 190).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Language"), controls: [languagePopup]))

        notificationPreviewPopup.addItems(
            withTitles: QiyuNotificationPreviewMode.allCases.map(\.title)
        )
        notificationPreviewPopup.selectItem(
            at: QiyuNotificationPreviewMode.allCases.firstIndex(
                of: notificationSettings.previewMode
            ) ?? 0
        )
        notificationPreviewPopup.target = self
        notificationPreviewPopup.action = #selector(notificationPreviewChanged)
        notificationPreviewPopup.widthAnchor.constraint(equalToConstant: 190).isActive = true
        stack.addArrangedSubview(
            row(label: L10n.text("Notification preview"), controls: [notificationPreviewPopup])
        )

        notificationDndCheck.state = notificationSettings.doNotDisturb ? .on : .off
        notificationDndCheck.target = self
        notificationDndCheck.action = #selector(notificationDndChanged)
        stack.addArrangedSubview(
            row(label: L10n.text("Do not disturb"), controls: [notificationDndCheck])
        )

        notificationEnabledCheck.state = notificationSettings.enabled ? .on : .off
        notificationEnabledCheck.target = self
        notificationEnabledCheck.action = #selector(notificationEnabledChanged)
        stack.addArrangedSubview(
            row(label: L10n.text("Notifications"), controls: [notificationEnabledCheck])
        )

        weatherCityField.stringValue = weatherCity
        weatherCityField.placeholderString = L10n.text("Shanghai")
        weatherCityField.target = self
        weatherCityField.action = #selector(weatherCityChanged)
        weatherCityField.widthAnchor.constraint(equalToConstant: 190).isActive = true
        stack.addArrangedSubview(
            row(label: L10n.text("Weather city"), controls: [weatherCityField])
        )

        calendarCheck.state = calendarEnabled ? .on : .off
        calendarCheck.target = self
        calendarCheck.action = #selector(calendarEnabledChanged)
        stack.addArrangedSubview(
            row(label: L10n.text("Calendar"), controls: [calendarCheck])
        )

        waterReminderCheck.state = waterReminders ? .on : .off
        waterReminderCheck.target = self
        waterReminderCheck.action = #selector(productivityReminderChanged)
        stack.addArrangedSubview(
            row(label: L10n.text("Water"), controls: [waterReminderCheck])
        )

        standReminderCheck.state = standReminders ? .on : .off
        standReminderCheck.target = self
        standReminderCheck.action = #selector(productivityReminderChanged)
        stack.addArrangedSubview(
            row(label: L10n.text("Stand"), controls: [standReminderCheck])
        )

        let manageModules = NSButton(
            title: L10n.text("Manage Modules…"),
            target: self,
            action: #selector(openModules)
        )
        stack.addArrangedSubview(
            row(label: L10n.text("Modules"), controls: [manageModules])
        )

        let mailAccount = NSButton(
            title: L10n.text("Mail account…"),
            target: self,
            action: #selector(openMailAccount)
        )
        stack.addArrangedSubview(
            row(label: L10n.text("Mail"), controls: [mailAccount])
        )

        visibilityCheck.state = visible ? .on : .off
        visibilityCheck.target = self
        visibilityCheck.action = #selector(visibilityChanged)
        stack.addArrangedSubview(row(label: L10n.text("Visibility"), controls: [visibilityCheck]))

        let note = NSTextField(
            wrappingLabelWithString: L10n.text(
                "Theme, dock, motion, mascot, notification, and language changes are saved. Scale and language apply after restart."
            )
        )
        note.textColor = .secondaryLabelColor
        note.widthAnchor.constraint(equalToConstant: 490).isActive = true
        stack.addArrangedSubview(note)

        let about = NSButton(
            title: L10n.text("About & Diagnostics…"),
            target: self,
            action: #selector(openAbout)
        )
        let close = NSButton(title: L10n.text("Close"), target: self, action: #selector(closeSettings))
        close.bezelStyle = .rounded
        close.keyEquivalent = "\r"
        let closeRow = NSStackView(views: [about, NSView(), close])
        closeRow.orientation = .horizontal
        closeRow.translatesAutoresizingMaskIntoConstraints = false
        closeRow.widthAnchor.constraint(equalToConstant: 500).isActive = true
        stack.addArrangedSubview(closeRow)
    }

    private func row(label: String, controls: [NSView]) -> NSStackView {
        let caption = NSTextField(labelWithString: label)
        caption.alignment = .right
        caption.translatesAutoresizingMaskIntoConstraints = false
        caption.widthAnchor.constraint(equalToConstant: 130).isActive = true
        let row = NSStackView(views: [caption] + controls)
        row.orientation = .horizontal
        row.alignment = .centerY
        row.spacing = 10
        return row
    }

    @objc private func themeChanged() {
        guard themes.indices.contains(themePopup.indexOfSelectedItem) else { return }
        let theme = themes[themePopup.indexOfSelectedItem]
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
        onDailySettings()
    }

    @objc private func calendarEnabledChanged() {
        QiyuSettingsStore.calendarEnabled = calendarCheck.state == .on
        onDailySettings()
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

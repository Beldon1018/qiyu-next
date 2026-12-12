import AppKit

final class ThemeEditorWindow: NSWindowController, NSWindowDelegate, NSTextFieldDelegate {
    private let originalTheme: QiyuActiveTheme
    private let onPreview: (QiyuActiveTheme) -> Void
    private let onSave: (QiyuActiveTheme) -> Void
    private let onCancel: (QiyuActiveTheme) -> Void
    private let presetPopup = NSPopUpButton()
    private let nameField = NSTextField()
    private let statusLabel = NSTextField(labelWithString: "")
    private let saveButton = NSButton(title: L10n.text("Save"), target: nil, action: nil)
    private var colorWells: [QiyuThemeRole: NSColorWell] = [:]
    private var hexFields: [QiyuThemeRole: NSTextField] = [:]
    private var selectedPresetID: String
    private var isCustomEdited: Bool
    private var didFinish = false
    var onClosed: (() -> Void)?

    init(
        current: QiyuActiveTheme,
        onPreview: @escaping (QiyuActiveTheme) -> Void,
        onSave: @escaping (QiyuActiveTheme) -> Void,
        onCancel: @escaping (QiyuActiveTheme) -> Void
    ) {
        originalTheme = current
        self.onPreview = onPreview
        self.onSave = onSave
        self.onCancel = onCancel
        selectedPresetID = current.isCustom ? "custom" : current.id
        isCustomEdited = current.isCustom
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 600, height: 590),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false
        )
        window.title = L10n.text("Theme Editor…")
        window.isReleasedWhenClosed = false
        window.center()
        super.init(window: window)
        window.delegate = self
        buildInterface()
        syncPresetPopup()
        load(definition: current.editorDefinition)
        refreshPreview()
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) is not supported")
    }

    func present() {
        guard let window else { return }
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    static func smokeTest(current: QiyuActiveTheme) -> Bool {
        var previewed = false
        let editor = ThemeEditorWindow(
            current: current,
            onPreview: { _ in previewed = true },
            onSave: { _ in },
            onCancel: { _ in }
        )
        guard previewed, let window = editor.window, let content = window.contentView else {
            return false
        }
        if let directory = ProcessInfo.processInfo.environment["QIYU_THEME_EDITOR_DIR"] {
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
                try data.write(to: URL(fileURLWithPath: directory).appendingPathComponent("theme-editor.png"))
            } catch {
                return false
            }
        }
        return true
    }

    func windowWillClose(_ notification: Notification) {
        if !didFinish {
            onCancel(originalTheme)
        }
        onClosed?()
    }

    private func buildInterface() {
        guard let content = window?.contentView else { return }
        let root = NSView()
        root.translatesAutoresizingMaskIntoConstraints = false
        content.addSubview(root)
        NSLayoutConstraint.activate([
            root.leadingAnchor.constraint(equalTo: content.leadingAnchor),
            root.trailingAnchor.constraint(equalTo: content.trailingAnchor),
            root.topAnchor.constraint(equalTo: content.topAnchor),
            root.bottomAnchor.constraint(equalTo: content.bottomAnchor),
        ])

        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 14
        stack.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: root.leadingAnchor, constant: 28),
            stack.trailingAnchor.constraint(equalTo: root.trailingAnchor, constant: -28),
            stack.topAnchor.constraint(equalTo: root.topAnchor, constant: 24),
        ])

        let title = NSTextField(labelWithString: L10n.text("Theme Tokens"))
        title.font = QiyuFonts.font(size: 24, weight: .semibold)
        stack.addArrangedSubview(title)
        let subtitle = NSTextField(
            labelWithString: L10n.text("Choose a built-in palette or tune every semantic color.")
        )
        subtitle.textColor = .secondaryLabelColor
        stack.addArrangedSubview(subtitle)

        presetPopup.addItems(withTitles: QiyuThemeStore.builtInThemes.map(\.name) + [L10n.text("Custom")])
        presetPopup.target = self
        presetPopup.action = #selector(presetChanged)
        presetPopup.translatesAutoresizingMaskIntoConstraints = false
        presetPopup.widthAnchor.constraint(equalToConstant: 220).isActive = true
        stack.addArrangedSubview(formRow(label: L10n.text("Preset"), control: presetPopup))

        nameField.stringValue = originalTheme.name
        nameField.delegate = self
        nameField.translatesAutoresizingMaskIntoConstraints = false
        nameField.widthAnchor.constraint(equalToConstant: 320).isActive = true
        stack.addArrangedSubview(formRow(label: L10n.text("Name"), control: nameField))

        let grid = NSGridView(numberOfColumns: 3, rows: 0)
        grid.rowSpacing = 8
        grid.columnSpacing = 12
        grid.column(at: 0).xPlacement = .trailing
        for role in QiyuThemeRole.allCases {
            let label = NSTextField(labelWithString: role.label)
            let well = NSColorWell()
            well.target = self
            well.action = #selector(colorChanged(_:))
            well.identifier = NSUserInterfaceItemIdentifier(role.rawValue)
            well.translatesAutoresizingMaskIntoConstraints = false
            well.widthAnchor.constraint(equalToConstant: 54).isActive = true
            well.heightAnchor.constraint(equalToConstant: 26).isActive = true
            let hex = NSTextField()
            hex.delegate = self
            hex.identifier = NSUserInterfaceItemIdentifier(role.rawValue)
            hex.font = NSFont.monospacedSystemFont(ofSize: 12, weight: .regular)
            hex.translatesAutoresizingMaskIntoConstraints = false
            hex.widthAnchor.constraint(equalToConstant: 130).isActive = true
            colorWells[role] = well
            hexFields[role] = hex
            grid.addRow(with: [label, well, hex])
        }
        stack.addArrangedSubview(grid)

        statusLabel.maximumNumberOfLines = 3
        statusLabel.lineBreakMode = .byWordWrapping
        statusLabel.font = QiyuFonts.font(size: 11)
        statusLabel.translatesAutoresizingMaskIntoConstraints = false
        statusLabel.widthAnchor.constraint(equalToConstant: 540).isActive = true
        stack.addArrangedSubview(statusLabel)

        let spacer = NSView()
        spacer.translatesAutoresizingMaskIntoConstraints = false
        spacer.heightAnchor.constraint(equalToConstant: 2).isActive = true
        stack.addArrangedSubview(spacer)

        let reset = NSButton(title: L10n.text("Reset Preset"), target: self, action: #selector(resetPreset))
        let cancel = NSButton(title: L10n.text("Cancel"), target: self, action: #selector(cancel))
        saveButton.target = self
        saveButton.action = #selector(save)
        saveButton.keyEquivalent = "\r"
        saveButton.bezelStyle = .rounded
        let buttons = NSStackView(views: [reset, NSView(), cancel, saveButton])
        buttons.orientation = .horizontal
        buttons.spacing = 8
        buttons.translatesAutoresizingMaskIntoConstraints = false
        buttons.widthAnchor.constraint(equalToConstant: 544).isActive = true
        stack.addArrangedSubview(buttons)
    }

    private func formRow(label: String, control: NSView) -> NSStackView {
        let caption = NSTextField(labelWithString: label)
        caption.alignment = .right
        caption.translatesAutoresizingMaskIntoConstraints = false
        caption.widthAnchor.constraint(equalToConstant: 92).isActive = true
        let row = NSStackView(views: [caption, control])
        row.orientation = .horizontal
        row.alignment = .centerY
        row.spacing = 12
        return row
    }

    private func syncPresetPopup() {
        if let index = QiyuThemeStore.builtInThemes.firstIndex(where: { $0.id == selectedPresetID }) {
            presetPopup.selectItem(at: index)
        } else {
            presetPopup.selectItem(at: QiyuThemeStore.builtInThemes.count)
        }
    }

    private func load(definition: QiyuThemeDefinition) {
        nameField.stringValue = definition.name
        for role in QiyuThemeRole.allCases {
            let hex = definition.color(role)
            hexFields[role]?.stringValue = hex
            colorWells[role]?.color = NSColor(hex: hex) ?? .black
        }
    }

    @objc private func presetChanged() {
        let index = presetPopup.indexOfSelectedItem
        selectedPresetID = index < QiyuThemeStore.builtInThemes.count
            ? QiyuThemeStore.builtInThemes[index].id
            : "custom"
        if let builtIn = QiyuThemeStore.builtInThemes.first(where: { $0.id == selectedPresetID }) {
            isCustomEdited = false
            load(definition: builtIn.editorDefinition)
        } else {
            isCustomEdited = true
            load(definition: QiyuThemeStore.customTheme()?.editorDefinition ?? originalTheme.editorDefinition)
        }
        refreshPreview()
    }

    @objc private func colorChanged(_ sender: NSColorWell) {
        guard let role = sender.identifier.flatMap({ QiyuThemeRole(rawValue: $0.rawValue) }) else {
            return
        }
        hexFields[role]?.stringValue = sender.color.hexString
        markCustom()
    }

    func controlTextDidChange(_ notification: Notification) {
        guard let field = notification.object as? NSTextField else { return }
        if field === nameField {
            markCustom()
            return
        }
        if let rawRole = field.identifier?.rawValue,
           let role = QiyuThemeRole(rawValue: rawRole),
           let color = NSColor(hex: field.stringValue) {
            colorWells[role]?.color = color
        }
        markCustom()
    }

    private func markCustom() {
        isCustomEdited = true
        selectedPresetID = "custom"
        if let customIndex = presetPopup.itemArray.firstIndex(where: { $0.title == "Custom" }) {
            presetPopup.selectItem(at: customIndex)
        }
        refreshPreview()
    }

    private var definition: QiyuThemeDefinition {
        var colors: [String: String] = [:]
        for role in QiyuThemeRole.allCases {
            colors[role.rawValue] = hexFields[role]?.stringValue
                .trimmingCharacters(in: .whitespacesAndNewlines)
                .uppercased() ?? ""
        }
        return QiyuThemeDefinition(name: nameField.stringValue, colors: colors)
    }

    private func refreshPreview() {
        let definition = definition
        guard let validation = ThemeBridge.validate(definition) else {
            statusLabel.stringValue = L10n.text("Unable to validate the theme.")
            statusLabel.textColor = .systemRed
            saveButton.isEnabled = false
            return
        }
        saveButton.isEnabled = validation.valid
        if !validation.valid {
            statusLabel.stringValue = validation.errors.joined(separator: "\n")
            statusLabel.textColor = .systemRed
        } else if !validation.warnings.isEmpty {
            statusLabel.stringValue = validation.warnings.joined(separator: "\n")
            statusLabel.textColor = .systemOrange
        } else {
            statusLabel.stringValue = L10n.text("Contrast and required tokens are valid.")
            statusLabel.textColor = .secondaryLabelColor
        }
        guard validation.valid, let palette = QiyuPalette(definition: definition) else { return }
        let active = QiyuActiveTheme(
            id: isCustomEdited ? "custom" : selectedPresetID,
            name: definition.name,
            palette: palette,
            definition: isCustomEdited ? definition : nil,
            isCustom: isCustomEdited
        )
        onPreview(active)
    }

    @objc private func resetPreset() {
        if let builtIn = QiyuThemeStore.builtInThemes.first(where: { $0.id == selectedPresetID }) {
            isCustomEdited = false
            load(definition: builtIn.editorDefinition)
        } else if let custom = QiyuThemeStore.customTheme() {
            isCustomEdited = true
            load(definition: custom.editorDefinition)
        }
        refreshPreview()
    }

    @objc private func save() {
        let definition = definition
        guard let validation = ThemeBridge.validate(definition), validation.valid else { return }
        if isCustomEdited {
            guard let custom = QiyuThemeStore.saveCustom(name: definition.name, colors: definition.colors) else {
                return
            }
            didFinish = true
            onSave(custom)
        } else if let builtIn = QiyuThemeStore.builtInThemes.first(where: { $0.id == selectedPresetID }) {
            QiyuThemeStore.select(builtIn)
            didFinish = true
            onSave(builtIn)
        }
        close()
    }

    @objc private func cancel() {
        close()
    }
}

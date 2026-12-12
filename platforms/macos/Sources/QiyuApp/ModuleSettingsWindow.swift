import AppKit

final class ModuleSettingsWindow: NSWindowController, NSWindowDelegate {
    private var preferences: QiyuModulePreferences
    private let contentStack = NSStackView()
    private let onChange: (QiyuModulePreferences) -> Void
    var onClosed: (() -> Void)?

    init(preferences: QiyuModulePreferences, onChange: @escaping (QiyuModulePreferences) -> Void) {
        self.preferences = preferences.normalized()
        self.onChange = onChange
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 520, height: 470),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false
        )
        window.title = L10n.text("Modules")
        window.isReleasedWhenClosed = false
        window.center()
        super.init(window: window)
        window.delegate = self
        buildInterface()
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

    private func buildInterface() {
        guard let content = window?.contentView else { return }
        contentStack.orientation = .vertical
        contentStack.alignment = .leading
        contentStack.spacing = 10
        contentStack.translatesAutoresizingMaskIntoConstraints = false
        for view in contentStack.arrangedSubviews {
            contentStack.removeArrangedSubview(view)
            view.removeFromSuperview()
        }
        content.wantsLayer = true
        content.layer?.backgroundColor = NSColor.windowBackgroundColor.cgColor
        if contentStack.superview == nil {
            content.addSubview(contentStack)
            NSLayoutConstraint.activate([
                contentStack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 28),
                contentStack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -28),
                contentStack.topAnchor.constraint(equalTo: content.topAnchor, constant: 24),
            ])
        }

        let title = NSTextField(labelWithString: L10n.text("Modules"))
        title.font = QiyuFonts.font(size: 22, weight: .semibold)
        contentStack.addArrangedSubview(title)

        let help = NSTextField(
            wrappingLabelWithString: L10n.text(
                "Choose which modules appear in the island and use the arrows to set their order. At least one module stays enabled."
            )
        )
        help.textColor = .secondaryLabelColor
        help.widthAnchor.constraint(equalToConstant: 464).isActive = true
        contentStack.addArrangedSubview(help)

        for preference in preferences.modules {
            contentStack.addArrangedSubview(row(for: preference))
        }

        let reset = NSButton(
            title: L10n.text("Reset Defaults"),
            target: self,
            action: #selector(resetDefaults)
        )
        let close = NSButton(
            title: L10n.text("Close"),
            target: self,
            action: #selector(closeWindow)
        )
        close.bezelStyle = .rounded
        close.keyEquivalent = "\r"
        let actions = NSStackView(views: [reset, NSView(), close])
        actions.orientation = .horizontal
        actions.widthAnchor.constraint(equalToConstant: 464).isActive = true
        contentStack.addArrangedSubview(actions)
    }

    private func row(for preference: QiyuModulePreference) -> NSView {
        let checkbox = NSButton(
            checkboxWithTitle: preference.module.title,
            target: self,
            action: #selector(toggleModule(_:))
        )
        checkbox.tag = Int(preference.module.rawValue) + 1
        checkbox.state = preference.enabled ? .on : .off
        checkbox.widthAnchor.constraint(equalToConstant: 180).isActive = true

        let up = NSButton(title: "↑", target: self, action: #selector(moveModuleUp(_:)))
        up.tag = Int(preference.module.rawValue) + 1
        up.toolTip = L10n.text("Move Up")
        up.isEnabled = preferences.modules.first?.module != preference.module

        let down = NSButton(title: "↓", target: self, action: #selector(moveModuleDown(_:)))
        down.tag = Int(preference.module.rawValue) + 1
        down.toolTip = L10n.text("Move Down")
        down.isEnabled = preferences.modules.last?.module != preference.module

        let row = NSStackView(views: [checkbox, NSView(), up, down])
        row.orientation = NSUserInterfaceLayoutOrientation.horizontal
        row.spacing = 8
        row.widthAnchor.constraint(equalToConstant: 464).isActive = true
        return row
    }

    private func module(for sender: NSButton) -> QiyuModule? {
        QiyuModule(rawValue: UInt32(sender.tag - 1))
    }

    private func apply(_ update: (inout QiyuModulePreferences) -> Void) {
        update(&preferences)
        preferences = preferences.normalized()
        onChange(preferences)
        buildInterface()
    }

    @objc private func toggleModule(_ sender: NSButton) {
        guard let module = module(for: sender) else { return }
        apply { value in
            value.setEnabled(sender.state == .on, for: module)
        }
    }

    @objc private func moveModuleUp(_ sender: NSButton) {
        guard let module = module(for: sender) else { return }
        apply { $0.move(module, by: -1) }
    }

    @objc private func moveModuleDown(_ sender: NSButton) {
        guard let module = module(for: sender) else { return }
        apply { $0.move(module, by: 1) }
    }

    @objc private func resetDefaults() {
        preferences = .standard
        onChange(preferences)
        buildInterface()
    }

    @objc private func closeWindow() {
        close()
    }

    static func smokeTest() -> Bool {
        var changed: QiyuModulePreferences?
        let controller = ModuleSettingsWindow(preferences: .standard) { changed = $0 }
        let window = controller.window
        guard let content = window?.contentView else { return false }
        content.layoutSubtreeIfNeeded()
        controller.preferences.setEnabled(true, for: .shelf)
        controller.preferences.move(.shelf, by: -4)
        controller.onChange(controller.preferences)
        controller.buildInterface()
        content.layoutSubtreeIfNeeded()
        content.displayIfNeeded()
        if let directory = ProcessInfo.processInfo.environment["QIYU_MODULE_SETTINGS_DIR"] {
            do {
                try FileManager.default.createDirectory(
                    at: URL(fileURLWithPath: directory),
                    withIntermediateDirectories: true
                )
                guard let rep = content.bitmapImageRepForCachingDisplay(in: content.bounds) else {
                    return false
                }
                content.cacheDisplay(in: content.bounds, to: rep)
                guard let data = rep.representation(using: .png, properties: [:]) else {
                    return false
                }
                try data.write(
                    to: URL(fileURLWithPath: directory).appendingPathComponent("modules.png")
                )
            } catch {
                return false
            }
        }
        return changed?.visibleModules.first == .shelf && window?.title == L10n.text("Modules")
    }
}

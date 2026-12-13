import AppKit

final class MailAccountWindow: NSWindowController, NSWindowDelegate {
    private struct Preset {
        let name: String
        let host: String
        let port: UInt16
    }

    private static let presets = [
        Preset(name: "Custom", host: "", port: 993),
        Preset(name: "iCloud", host: "imap.mail.me.com", port: 993),
        Preset(name: "Gmail / Google Workspace", host: "imap.gmail.com", port: 993),
        Preset(name: "Outlook / Microsoft 365", host: "outlook.office365.com", port: 993),
        Preset(name: "QQ Mail", host: "imap.qq.com", port: 993),
        Preset(name: "163 Mail", host: "imap.163.com", port: 993),
    ]

    private let providerPopup = NSPopUpButton()
    private let hostField = NSTextField()
    private let portField = NSTextField()
    private let usernameField = NSTextField()
    private let passwordField = NSSecureTextField()
    private let mailboxField = NSTextField()
    private let statusLabel = NSTextField(wrappingLabelWithString: "")
    private let testButton = NSButton()
    private let initialSettings: QiyuMailAccountSettings
    private let hasStoredPassword: Bool
    private let onSave: (QiyuMailAccountSettings, String?) -> Void
    private let onRemove: () -> Void
    private let onTest: (QiyuMailAccountSettings, String, @escaping (String?) -> Void) -> Void
    var onClosed: (() -> Void)?

    init(
        settings: QiyuMailAccountSettings,
        hasStoredPassword: Bool,
        onSave: @escaping (QiyuMailAccountSettings, String?) -> Void,
        onRemove: @escaping () -> Void,
        onTest: @escaping (QiyuMailAccountSettings, String, @escaping (String?) -> Void) -> Void
    ) {
        initialSettings = settings
        self.hasStoredPassword = hasStoredPassword
        self.onSave = onSave
        self.onRemove = onRemove
        self.onTest = onTest
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 540, height: 470),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false
        )
        window.title = L10n.text("Mail account…")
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
        content.wantsLayer = true
        content.layer?.backgroundColor = NSColor.windowBackgroundColor.cgColor
        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 12
        stack.translatesAutoresizingMaskIntoConstraints = false
        content.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 28),
            stack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -28),
            stack.topAnchor.constraint(equalTo: content.topAnchor, constant: 24),
        ])

        let title = NSTextField(labelWithString: L10n.text("IMAP Mail"))
        title.font = QiyuFonts.font(size: 22, weight: .semibold)
        stack.addArrangedSubview(title)

        let help = NSTextField(
            wrappingLabelWithString: L10n.text(
                "Use an app password from your mail provider. Credentials are stored in Keychain and are never written to diagnostics."
            )
        )
        help.textColor = .secondaryLabelColor
        help.widthAnchor.constraint(equalToConstant: 480).isActive = true
        stack.addArrangedSubview(help)

        providerPopup.addItems(withTitles: Self.presets.map(\.name))
        providerPopup.selectItem(at: presetIndex(for: initialSettings.host))
        providerPopup.target = self
        providerPopup.action = #selector(providerChanged)
        providerPopup.widthAnchor.constraint(equalToConstant: 250).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Provider"), control: providerPopup))

        hostField.stringValue = initialSettings.host
        hostField.placeholderString = "imap.example.com"
        hostField.widthAnchor.constraint(equalToConstant: 300).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("IMAP host"), control: hostField))

        portField.stringValue = String(initialSettings.port)
        portField.widthAnchor.constraint(equalToConstant: 100).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Port"), control: portField))

        usernameField.stringValue = initialSettings.username
        usernameField.placeholderString = "me@example.com"
        usernameField.widthAnchor.constraint(equalToConstant: 300).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Username"), control: usernameField))

        passwordField.placeholderString = hasStoredPassword
            ? L10n.text("Leave blank to keep the saved password")
            : L10n.text("App password")
        passwordField.widthAnchor.constraint(equalToConstant: 300).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Password"), control: passwordField))

        mailboxField.stringValue = initialSettings.mailbox
        mailboxField.placeholderString = "INBOX"
        mailboxField.widthAnchor.constraint(equalToConstant: 200).isActive = true
        stack.addArrangedSubview(row(label: L10n.text("Mailbox"), control: mailboxField))

        statusLabel.textColor = .secondaryLabelColor
        statusLabel.widthAnchor.constraint(equalToConstant: 480).isActive = true
        stack.addArrangedSubview(statusLabel)

        testButton.title = L10n.text("Test Connection")
        testButton.target = self
        testButton.action = #selector(testConnection)
        let remove = NSButton(
            title: L10n.text("Remove Account"),
            target: self,
            action: #selector(removeAccount)
        )
        remove.isEnabled = initialSettings.isConfigured
        let cancel = NSButton(
            title: L10n.text("Cancel"),
            target: self,
            action: #selector(cancelWindow)
        )
        cancel.keyEquivalent = "\u{1b}"
        let save = NSButton(
            title: L10n.text("Save"),
            target: self,
            action: #selector(saveAccount)
        )
        save.bezelStyle = .rounded
        save.keyEquivalent = "\r"
        let actions = NSStackView(views: [testButton, remove, NSView(), cancel, save])
        actions.orientation = .horizontal
        actions.spacing = 10
        actions.widthAnchor.constraint(equalToConstant: 480).isActive = true
        stack.addArrangedSubview(actions)
    }

    private func row(label: String, control: NSView) -> NSStackView {
        let caption = NSTextField(labelWithString: label)
        caption.alignment = .right
        caption.widthAnchor.constraint(equalToConstant: 110).isActive = true
        let row = NSStackView(views: [caption, control])
        row.orientation = .horizontal
        row.alignment = .centerY
        row.spacing = 10
        return row
    }

    private func presetIndex(for host: String) -> Int {
        Self.presets.firstIndex(where: {
            !$0.host.isEmpty && $0.host.caseInsensitiveCompare(host) == .orderedSame
        }) ?? 0
    }

    @objc private func providerChanged() {
        let preset = Self.presets[providerPopup.indexOfSelectedItem]
        guard !preset.host.isEmpty else { return }
        hostField.stringValue = preset.host
        portField.stringValue = String(preset.port)
    }

    private func currentSettings() -> QiyuMailAccountSettings? {
        let host = hostField.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        let username = usernameField.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        let mailbox = mailboxField.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !host.isEmpty, !username.isEmpty, !mailbox.isEmpty,
              let port = UInt16(portField.stringValue), port > 0 else {
            statusLabel.stringValue = L10n.text("Host, port, username, and mailbox are required.")
            return nil
        }
        return QiyuMailAccountSettings(
            host: host,
            port: port,
            username: username,
            mailbox: mailbox
        )
    }

    private func effectivePassword(for settings: QiyuMailAccountSettings) -> String? {
        let typed = passwordField.stringValue
        if !typed.isEmpty { return typed }
        return MailCredentialStore.loadPassword(account: settings.credentialAccount)
    }

    @objc private func testConnection() {
        guard let settings = currentSettings() else { return }
        let password = effectivePassword(for: settings) ?? ""
        let oauthToken = ProcessInfo.processInfo.environment["QIYU_MAIL_OAUTH_TOKEN"]?
            .trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        guard !password.isEmpty || !oauthToken.isEmpty else {
            statusLabel.stringValue = L10n.text("Enter an app password before testing.")
            return
        }
        testButton.isEnabled = false
        statusLabel.stringValue = L10n.text("Testing connection…")
        onTest(settings, password) { [weak self] error in
            guard let self else { return }
            self.testButton.isEnabled = true
            self.statusLabel.stringValue = error?.isEmpty == false
                ? error ?? ""
                : L10n.text("Connection successful.")
        }
    }

    @objc private func saveAccount() {
        guard let settings = currentSettings() else { return }
        let password = passwordField.stringValue.isEmpty ? nil : passwordField.stringValue
        onSave(settings, password)
        close()
    }

    @objc private func removeAccount() {
        onRemove()
        close()
    }

    @objc private func cancelWindow() {
        close()
    }

    static func smokeTest() -> Bool {
        let controller = MailAccountWindow(
            settings: .empty,
            hasStoredPassword: false,
            onSave: { _, _ in },
            onRemove: {},
            onTest: { _, _, completion in completion(nil) }
        )
        guard let window = controller.window,
              let content = window.contentView else { return false }
        content.layoutSubtreeIfNeeded()
        content.displayIfNeeded()
        if let directory = ProcessInfo.processInfo.environment["QIYU_MAIL_ACCOUNT_DIR"] {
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
                    to: URL(fileURLWithPath: directory).appendingPathComponent("mail-account.png")
                )
            } catch {
                return false
            }
        }
        return window.title == L10n.text("Mail account…")
    }
}

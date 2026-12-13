import AppKit

final class AboutWindow: NSWindowController, NSWindowDelegate {
    private let diagnostics: () -> String
    private let diagnosticBundle: () -> Data?
    private let onRestart: () -> Void
    private let statusLabel = NSTextField(labelWithString: "")
    private let releaseButton = NSButton(title: "", target: nil, action: nil)
    private let installButton = NSButton(title: L10n.text("Download & Install"), target: nil, action: nil)
    private let checkButton = NSButton(title: L10n.text("Check for Updates"), target: nil, action: nil)
    private var releaseURL: URL?
    private var updateManifest: QiyuUpdateManifest?
    var onClosed: (() -> Void)?

    init(
        diagnostics: @escaping () -> String,
        bundle: @escaping () -> Data?,
        onRestart: @escaping () -> Void
    ) {
        self.diagnostics = diagnostics
        self.diagnosticBundle = bundle
        self.onRestart = onRestart
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 620, height: 400),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false
        )
        window.title = L10n.text("About Qiyu Next")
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

    func checkForUpdates() {
        checkButton.isEnabled = false
        statusLabel.stringValue = L10n.text("Checking…")
        statusLabel.textColor = .secondaryLabelColor
        QiyuUpdateService.check(currentVersion: QiyuAppInfo.version) { [weak self] result in
            guard let self else { return }
            self.checkButton.isEnabled = true
            switch result {
            case .notConfigured:
                self.statusLabel.stringValue = L10n.text("Update channel not configured")
            case .current:
                self.statusLabel.stringValue = L10n.text("Up to date")
            case .available(let manifest):
                self.statusLabel.stringValue =
                    "\(L10n.text("Update available")): \(manifest.version)"
                self.releaseURL = manifest.url
                self.updateManifest = manifest
                self.releaseButton.title = L10n.text("Open Release")
                self.releaseButton.isHidden = false
                self.installButton.isHidden = !QiyuUpdateInstaller.canInstall(manifest)
            case .failed:
                self.statusLabel.stringValue = L10n.text("Unable to check updates")
            }
        }
    }

    static func smokeTest(diagnostics: @escaping () -> String) -> Bool {
        let window = AboutWindow(diagnostics: diagnostics, bundle: { nil }, onRestart: {})
        guard let content = window.window?.contentView else { return false }
        if let directory = ProcessInfo.processInfo.environment["QIYU_ABOUT_DIR"] {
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
                    to: URL(fileURLWithPath: directory).appendingPathComponent("about.png")
                )
            } catch {
                return false
            }
        }
        return QiyuDiagnosticsService.smokeTest() && QiyuUpdateInstaller.smokeTest()
    }

    private func buildInterface() {
        guard let content = window?.contentView else { return }
        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 13
        stack.translatesAutoresizingMaskIntoConstraints = false
        content.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 34),
            stack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -34),
            stack.topAnchor.constraint(equalTo: content.topAnchor, constant: 28),
        ])

        let title = NSTextField(labelWithString: "Qiyu Next")
        title.font = QiyuFonts.font(size: 27, weight: .semibold)
        stack.addArrangedSubview(title)

        let version = NSTextField(
            labelWithString: "\(L10n.text("Version")) \(QiyuAppInfo.version) (\(QiyuAppInfo.build))"
        )
        version.textColor = .secondaryLabelColor
        stack.addArrangedSubview(version)

        let tagline = NSTextField(
            wrappingLabelWithString: L10n.text(
                "A native desktop island for music, focus, tasks, and quick system controls."
            )
        )
        tagline.widthAnchor.constraint(equalToConstant: 550).isActive = true
        stack.addArrangedSubview(tagline)

        let license = NSTextField(
            labelWithString: "\(L10n.text("License")): MIT OR Apache-2.0"
        )
        license.textColor = .secondaryLabelColor
        stack.addArrangedSubview(license)

        if let repository = QiyuAppInfo.repositoryURL {
            let link = NSButton(
                title: "\(L10n.text("Repository")): \(repository.host ?? repository.absoluteString)",
                target: self,
                action: #selector(openRepository)
            )
            link.isBordered = false
            link.contentTintColor = .linkColor
            stack.addArrangedSubview(link)
        }

        let separator = NSBox()
        separator.boxType = .separator
        separator.translatesAutoresizingMaskIntoConstraints = false
        separator.widthAnchor.constraint(equalToConstant: 550).isActive = true
        stack.addArrangedSubview(separator)

        checkButton.target = self
        checkButton.action = #selector(checkUpdates)
        releaseButton.target = self
        releaseButton.action = #selector(openRelease)
        releaseButton.title = L10n.text("Open Release")
        releaseButton.isHidden = true
        installButton.target = self
        installButton.action = #selector(installUpdate)
        installButton.isHidden = true
        stack.addArrangedSubview(NSStackView(views: [checkButton, releaseButton, installButton]))

        statusLabel.textColor = .secondaryLabelColor
        stack.addArrangedSubview(statusLabel)

        let copy = NSButton(
            title: L10n.text("Copy Diagnostics"),
            target: self,
            action: #selector(copyDiagnostics)
        )
        let save = NSButton(
            title: L10n.text("Save Diagnostic Bundle…"),
            target: self,
            action: #selector(saveDiagnostics)
        )
        let restart = NSButton(
            title: L10n.text("Restart"),
            target: self,
            action: #selector(restart)
        )
        let buttons = NSStackView(views: [copy, save, NSView(), restart])
        buttons.orientation = .horizontal
        buttons.translatesAutoresizingMaskIntoConstraints = false
        buttons.widthAnchor.constraint(equalToConstant: 550).isActive = true
        stack.addArrangedSubview(buttons)
    }

    @objc private func checkUpdates() {
        checkForUpdates()
    }

    @objc private func openRelease() {
        guard let releaseURL else { return }
        NSWorkspace.shared.open(releaseURL)
    }

    @objc private func installUpdate() {
        guard let manifest = updateManifest,
              let window,
              QiyuUpdateInstaller.canInstall(manifest) else {
            return
        }
        let alert = NSAlert()
        alert.messageText = L10n.text("Install update?")
        alert.informativeText = L10n.text(
            "Qiyu Next will download the package, verify its SHA-256 digest, quit, and restart after installation."
        )
        alert.addButton(withTitle: L10n.text("Install"))
        alert.addButton(withTitle: L10n.text("Cancel"))
        alert.beginSheetModal(for: window) { [weak self] response in
            guard response == .alertFirstButtonReturn, let self else { return }
            self.installButton.isEnabled = false
            self.checkButton.isEnabled = false
            self.statusLabel.stringValue = L10n.text("Downloading update…")
            QiyuUpdateInstaller.install(manifest) { result in
                self.installButton.isEnabled = true
                self.checkButton.isEnabled = true
                switch result {
                case .installed:
                    self.statusLabel.stringValue = L10n.text("Update verified. Restarting…")
                    DispatchQueue.main.asyncAfter(deadline: .now() + 0.4) {
                        NSApplication.shared.terminate(nil)
                    }
                case .unavailable:
                    self.statusLabel.stringValue = L10n.text("Automatic installation is unavailable")
                case .failed(let message):
                    self.statusLabel.stringValue = message
                }
            }
        }
    }

    @objc private func openRepository() {
        guard let repository = QiyuAppInfo.repositoryURL else { return }
        NSWorkspace.shared.open(repository)
    }

    @objc private func copyDiagnostics() {
        let pasteboard = NSPasteboard.general
        pasteboard.clearContents()
        pasteboard.setString(diagnostics(), forType: .string)
        statusLabel.stringValue = L10n.text("Diagnostics copied")
    }

    @objc private func saveDiagnostics() {
        guard let window else { return }
        let panel = NSSavePanel()
        panel.nameFieldStringValue = "qiyu-diagnostics.qiyudiag.json"
        panel.beginSheetModal(for: window) { [weak self] response in
            guard response == .OK, let url = panel.url, let self else { return }
            guard let bundle = self.diagnosticBundle() else {
                self.statusLabel.stringValue = L10n.text("Unable to save Diagnostics")
                return
            }
            do {
                try bundle.write(to: url, options: .atomic)
                try? FileManager.default.setAttributes(
                    [.posixPermissions: 0o600],
                    ofItemAtPath: url.path
                )
                self.statusLabel.stringValue = L10n.text("Diagnostic bundle saved")
            } catch {
                self.statusLabel.stringValue = L10n.text("Unable to save Diagnostics")
            }
        }
    }

    @objc private func restart() {
        onRestart()
    }
}

import AppKit

final class OnboardingWindow: NSWindowController, NSWindowDelegate {
    private let onContinue: () -> Void
    private let onOpenSettings: () -> Void
    private let onOpenPermissions: () -> Void
    private var finished = false
    var onClosed: (() -> Void)?

    init(
        onContinue: @escaping () -> Void,
        onOpenSettings: @escaping () -> Void,
        onOpenPermissions: @escaping () -> Void
    ) {
        self.onContinue = onContinue
        self.onOpenSettings = onOpenSettings
        self.onOpenPermissions = onOpenPermissions
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 620, height: 480),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false
        )
        window.title = L10n.text("Welcome to Qiyu Next")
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
        if !finished {
            finish()
        }
        onClosed?()
    }

    static func smokeTest() -> Bool {
        let window = OnboardingWindow(
            onContinue: {},
            onOpenSettings: {},
            onOpenPermissions: {}
        )
        guard let content = window.window?.contentView else { return false }
        if let directory = ProcessInfo.processInfo.environment["QIYU_ONBOARDING_DIR"] {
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
                    to: URL(fileURLWithPath: directory).appendingPathComponent("onboarding.png")
                )
            } catch {
                return false
            }
        }
        return true
    }

    private func buildInterface() {
        guard let content = window?.contentView else { return }
        content.wantsLayer = true
        content.layer?.backgroundColor = NSColor.windowBackgroundColor.cgColor
        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 14
        stack.translatesAutoresizingMaskIntoConstraints = false
        content.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 36),
            stack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -36),
            stack.topAnchor.constraint(equalTo: content.topAnchor, constant: 30),
        ])

        let icon = NSImageView()
        icon.image = NSImage(
            systemSymbolName: "circle.hexagongrid.fill",
            accessibilityDescription: L10n.text("Qiyu Next Island")
        )
        icon.contentTintColor = .controlAccentColor
        icon.translatesAutoresizingMaskIntoConstraints = false
        icon.widthAnchor.constraint(equalToConstant: 42).isActive = true
        icon.heightAnchor.constraint(equalToConstant: 42).isActive = true
        stack.addArrangedSubview(icon)

        let title = NSTextField(labelWithString: L10n.text("Welcome to Qiyu Next"))
        title.font = QiyuFonts.font(size: 26, weight: .semibold)
        stack.addArrangedSubview(title)

        let subtitle = NSTextField(
            wrappingLabelWithString: L10n.text(
                "A native desktop island for music, focus, tasks, and quick system controls."
            )
        )
        subtitle.textColor = .secondaryLabelColor
        subtitle.widthAnchor.constraint(equalToConstant: 540).isActive = true
        stack.addArrangedSubview(subtitle)

        for key in [
            "Native on macOS and Windows",
            "Shared visuals without a web view",
            "Keyboard and accessibility friendly",
        ] {
            let row = NSTextField(labelWithString: "✓  \(L10n.text(key))")
            row.font = QiyuFonts.font(size: 13, weight: .medium)
            stack.addArrangedSubview(row)
        }

        let permission = NSTextField(
            wrappingLabelWithString: L10n.text(
                "This build does not request Accessibility, Notifications, or Microphone access during onboarding."
            )
        )
        permission.textColor = .secondaryLabelColor
        permission.widthAnchor.constraint(equalToConstant: 540).isActive = true
        stack.addArrangedSubview(permission)

        let privacy = NSTextField(
            labelWithString: L10n.text(
                "Permissions are requested only when a feature actually needs them."
            )
        )
        privacy.textColor = .secondaryLabelColor
        stack.addArrangedSubview(privacy)

        let permissions = NSButton(
            title: L10n.text("Review Permissions…"),
            target: self,
            action: #selector(openPermissions)
        )
        let settings = NSButton(
            title: L10n.text("Open Settings"),
            target: self,
            action: #selector(openSettings)
        )
        let cont = NSButton(
            title: L10n.text("Continue"),
            target: self,
            action: #selector(continueOnboarding)
        )
        cont.keyEquivalent = "\r"
        let buttons = NSStackView(views: [permissions, settings, NSView(), cont])
        buttons.orientation = .horizontal
        buttons.translatesAutoresizingMaskIntoConstraints = false
        buttons.widthAnchor.constraint(equalToConstant: 540).isActive = true
        stack.addArrangedSubview(buttons)
    }

    @objc private func openSettings() {
        onOpenSettings()
    }

    @objc private func openPermissions() {
        onOpenPermissions()
    }

    @objc private func continueOnboarding() {
        finish()
        close()
    }

    private func finish() {
        guard !finished else { return }
        finished = true
        onContinue()
    }
}

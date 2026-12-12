import AppKit

final class PermissionCenterWindow: NSWindowController, NSWindowDelegate {
    private let center: QiyuPermissionCenter
    private let onOpenMailAccount: () -> Void
    private let onPermissionChanged: ((QiyuPermissionKind) -> Void)?
    private let rowsStack = NSStackView()
    private var rows: [QiyuPermissionRow] = []
    var onClosed: (() -> Void)?

    init(
        center: QiyuPermissionCenter = .shared,
        onOpenMailAccount: @escaping () -> Void,
        onPermissionChanged: ((QiyuPermissionKind) -> Void)? = nil
    ) {
        self.center = center
        self.onOpenMailAccount = onOpenMailAccount
        self.onPermissionChanged = onPermissionChanged
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 680, height: 500),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false
        )
        window.title = L10n.text("Permissions")
        window.isReleasedWhenClosed = false
        window.center()
        super.init(window: window)
        window.delegate = self
        buildInterface()
        refresh()
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) is not supported")
    }

    func present() {
        guard let window else { return }
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
        refresh()
    }

    func refresh() {
        center.refresh { [weak self] rows in
            guard let self else { return }
            self.rows = rows
            self.rebuildRows()
        }
    }

    func windowWillClose(_ notification: Notification) {
        onClosed?()
    }

    static func smokeTest() -> Bool {
        let probe = QiyuMockPermissionProbe()
        let center = QiyuPermissionCenter(
            probe: probe,
            attempts: QiyuMemoryPermissionAttemptStore()
        )
        let window = PermissionCenterWindow(center: center, onOpenMailAccount: {})
        let deadline = Date().addingTimeInterval(2)
        while window.rows.count != QiyuPermissionKind.allCases.count, Date() < deadline {
            RunLoop.current.run(until: Date().addingTimeInterval(0.01))
        }
        guard let content = window.window?.contentView,
              window.rows.count == QiyuPermissionKind.allCases.count else {
            return false
        }
        for kind in QiyuPermissionKind.allCases {
            guard containsIdentifier("permission.\(kind.rawValue)", in: content) else {
                return false
            }
        }
        if let directory = ProcessInfo.processInfo.environment["QIYU_PERMISSION_DIR"] {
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
                    to: URL(fileURLWithPath: directory).appendingPathComponent("permissions.png")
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
            stack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 28),
            stack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -28),
            stack.topAnchor.constraint(equalTo: content.topAnchor, constant: 24),
        ])

        let title = NSTextField(labelWithString: L10n.text("Permissions"))
        title.font = QiyuFonts.font(size: 23, weight: .semibold)
        stack.addArrangedSubview(title)

        let note = NSTextField(wrappingLabelWithString: L10n.text(
            "Qiyu never requests permission at startup. Each capability is requested only after you enable its feature or press Request Access."
        ))
        note.textColor = .secondaryLabelColor
        note.font = QiyuFonts.font(size: 13)
        note.widthAnchor.constraint(equalToConstant: 624).isActive = true
        stack.addArrangedSubview(note)

        rowsStack.orientation = .vertical
        rowsStack.alignment = .leading
        rowsStack.spacing = 9
        rowsStack.widthAnchor.constraint(equalToConstant: 624).isActive = true
        stack.addArrangedSubview(rowsStack)

        let refresh = NSButton(
            title: L10n.text("Refresh"),
            target: self,
            action: #selector(refreshPressed)
        )
        let close = NSButton(
            title: L10n.text("Close"),
            target: self,
            action: #selector(closeWindow)
        )
        close.keyEquivalent = "\u{1b}"
        let footer = NSStackView(views: [refresh, NSView(), close])
        footer.orientation = .horizontal
        footer.widthAnchor.constraint(equalToConstant: 624).isActive = true
        stack.addArrangedSubview(footer)
    }

    private func rebuildRows() {
        for view in rowsStack.arrangedSubviews {
            rowsStack.removeArrangedSubview(view)
            view.removeFromSuperview()
        }
        for row in rows {
            rowsStack.addArrangedSubview(view(for: row))
        }
    }

    private func view(for row: QiyuPermissionRow) -> NSView {
        let title = NSTextField(labelWithString: row.kind.title)
        title.font = QiyuFonts.font(size: 14, weight: .semibold)
        let status = NSTextField(labelWithString: row.status.title)
        status.font = QiyuFonts.font(size: 12, weight: .medium)
        status.textColor = row.status.color
        status.alignment = .right
        let heading = NSStackView(views: [title, NSView(), status])
        heading.orientation = .horizontal
        heading.widthAnchor.constraint(equalToConstant: 438).isActive = true

        let detail = NSTextField(wrappingLabelWithString: row.kind.detail)
        detail.font = QiyuFonts.font(size: 12)
        detail.textColor = .secondaryLabelColor
        detail.widthAnchor.constraint(equalToConstant: 438).isActive = true
        let text = NSStackView(views: [heading, detail])
        text.orientation = .vertical
        text.alignment = .leading
        text.spacing = 4
        text.widthAnchor.constraint(equalToConstant: 438).isActive = true

        let button = NSButton(
            title: buttonTitle(for: row),
            target: self,
            action: #selector(permissionPressed(_:))
        )
        button.identifier = NSUserInterfaceItemIdentifier("permission.\(row.kind.rawValue)")
        button.tag = (QiyuPermissionKind.allCases.firstIndex(of: row.kind) ?? 0) + 1
        button.widthAnchor.constraint(equalToConstant: 156).isActive = true
        button.isEnabled = buttonEnabled(for: row)
        button.setAccessibilityLabel("\(row.kind.title), \(buttonTitle(for: row))")

        let container = NSStackView(views: [text, button])
        container.orientation = .horizontal
        container.alignment = .centerY
        container.spacing = 14
        container.edgeInsets = NSEdgeInsets(top: 12, left: 14, bottom: 12, right: 14)
        container.widthAnchor.constraint(equalToConstant: 624).isActive = true
        container.wantsLayer = true
        container.layer?.backgroundColor = NSColor.controlBackgroundColor.cgColor
        container.layer?.cornerRadius = 14
        return container
    }

    private func buttonTitle(for row: QiyuPermissionRow) -> String {
        if row.kind == .mailCredentials {
            switch row.status {
            case .authorized: return L10n.text("Enabled")
            case .notDetermined: return L10n.text("Set Up Mail…")
            default: return L10n.text("Fix Mail Account…")
            }
        }
        switch row.action {
        case .request: return L10n.text("Request Access")
        case .openSettings: return L10n.text("Open System Settings")
        case .none:
            if row.status == .restricted { return L10n.text("Managed by System") }
            return row.status.title
        }
    }

    private func buttonEnabled(for row: QiyuPermissionRow) -> Bool {
        if row.kind == .mailCredentials {
            return row.status != .authorized && row.status != .restricted
        }
        return row.action != .none
    }

    @objc private func permissionPressed(_ sender: NSButton) {
        let index = sender.tag - 1
        guard QiyuPermissionKind.allCases.indices.contains(index) else { return }
        let kind = QiyuPermissionKind.allCases[index]
        if kind == .mailCredentials {
            onOpenMailAccount()
            return
        }
        center.perform(kind) { [weak self] _ in
            self?.onPermissionChanged?(kind)
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) {
                self?.refresh()
            }
        }
    }

    @objc private func refreshPressed() {
        refresh()
    }

    @objc private func closeWindow() {
        close()
    }

    private static func containsIdentifier(_ identifier: String, in view: NSView) -> Bool {
        if view.identifier?.rawValue == identifier { return true }
        return view.subviews.contains { containsIdentifier(identifier, in: $0) }
    }
}

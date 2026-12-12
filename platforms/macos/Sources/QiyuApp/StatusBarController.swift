import AppKit

final class StatusBarController: NSObject {
    private let statusItem: NSStatusItem
    private let visibilityItem: NSMenuItem
    private let onToggleVisibility: () -> Void
    private let onSettings: () -> Void
    private let onThemeEditor: () -> Void
    private let onCheckUpdates: () -> Void
    private let onAbout: () -> Void
    private let onQuit: () -> Void

    init(
        onToggleVisibility: @escaping () -> Void,
        onSettings: @escaping () -> Void,
        onThemeEditor: @escaping () -> Void,
        onCheckUpdates: @escaping () -> Void,
        onAbout: @escaping () -> Void,
        onQuit: @escaping () -> Void
    ) {
        self.onToggleVisibility = onToggleVisibility
        self.onSettings = onSettings
        self.onThemeEditor = onThemeEditor
        self.onCheckUpdates = onCheckUpdates
        self.onAbout = onAbout
        self.onQuit = onQuit
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        visibilityItem = NSMenuItem(
            title: L10n.text("Hide Island"),
            action: nil,
            keyEquivalent: ""
        )
        super.init()

        if let button = statusItem.button {
            button.image = NSImage(
                systemSymbolName: "circle.hexagongrid.fill",
                accessibilityDescription: "Qiyu Next"
            )
            button.image?.isTemplate = true
        }

        let menu = NSMenu()
        visibilityItem.target = self
        visibilityItem.action = #selector(toggleVisibility)
        menu.addItem(visibilityItem)
        menu.addItem(.separator())

        let settings = NSMenuItem(
            title: L10n.text("Settings…"),
            action: #selector(openSettings),
            keyEquivalent: ","
        )
        settings.target = self
        menu.addItem(settings)

        let theme = NSMenuItem(
            title: L10n.text("Theme Editor…"),
            action: #selector(openThemeEditor),
            keyEquivalent: ""
        )
        theme.target = self
        menu.addItem(theme)
        let updates = NSMenuItem(
            title: L10n.text("Check for Updates"),
            action: #selector(checkUpdates),
            keyEquivalent: ""
        )
        updates.target = self
        menu.addItem(updates)
        let about = NSMenuItem(
            title: L10n.text("About Qiyu Next"),
            action: #selector(openAbout),
            keyEquivalent: ""
        )
        about.target = self
        menu.addItem(about)
        menu.addItem(.separator())

        let quit = NSMenuItem(
            title: L10n.text("Quit Qiyu Next"),
            action: #selector(quit),
            keyEquivalent: "q"
        )
        quit.target = self
        menu.addItem(quit)
        statusItem.menu = menu
    }

    func updateVisibility(_ visible: Bool) {
        visibilityItem.title = L10n.text(visible ? "Hide Island" : "Show Island")
    }

    static func smokeTest() -> Bool {
        let controller = StatusBarController(
            onToggleVisibility: {},
            onSettings: {},
            onThemeEditor: {},
            onCheckUpdates: {},
            onAbout: {},
            onQuit: {}
        )
        controller.updateVisibility(false)
        let hiddenTitle = controller.visibilityItem.title
        controller.updateVisibility(true)
        return hiddenTitle == L10n.text("Show Island") &&
            controller.visibilityItem.title == L10n.text("Hide Island") &&
            (controller.statusItem.menu?.items.count ?? 0) == 8
    }

    deinit {
        NSStatusBar.system.removeStatusItem(statusItem)
    }

    @objc private func toggleVisibility() {
        onToggleVisibility()
    }

    @objc private func openSettings() {
        onSettings()
    }

    @objc private func openThemeEditor() {
        onThemeEditor()
    }

    @objc private func checkUpdates() {
        onCheckUpdates()
    }

    @objc private func openAbout() {
        onAbout()
    }

    @objc private func quit() {
        onQuit()
    }
}

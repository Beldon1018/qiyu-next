import AppKit

final class StatusBarController: NSObject {
    private let statusItem: NSStatusItem
    private let visibilityItem: NSMenuItem
    private let onToggleVisibility: () -> Void
    private let onSettings: () -> Void
    private let onThemeEditor: () -> Void
    private let onQuit: () -> Void

    init(
        onToggleVisibility: @escaping () -> Void,
        onSettings: @escaping () -> Void,
        onThemeEditor: @escaping () -> Void,
        onQuit: @escaping () -> Void
    ) {
        self.onToggleVisibility = onToggleVisibility
        self.onSettings = onSettings
        self.onThemeEditor = onThemeEditor
        self.onQuit = onQuit
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        visibilityItem = NSMenuItem(
            title: "Hide Island",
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

        let settings = NSMenuItem(title: "Settings…", action: #selector(openSettings), keyEquivalent: ",")
        settings.target = self
        menu.addItem(settings)

        let theme = NSMenuItem(title: "Theme Editor…", action: #selector(openThemeEditor), keyEquivalent: "")
        theme.target = self
        menu.addItem(theme)
        menu.addItem(.separator())

        let quit = NSMenuItem(title: "Quit Qiyu Next", action: #selector(quit), keyEquivalent: "q")
        quit.target = self
        menu.addItem(quit)
        statusItem.menu = menu
    }

    func updateVisibility(_ visible: Bool) {
        visibilityItem.title = visible ? "Hide Island" : "Show Island"
    }

    static func smokeTest() -> Bool {
        let controller = StatusBarController(
            onToggleVisibility: {},
            onSettings: {},
            onThemeEditor: {},
            onQuit: {}
        )
        controller.updateVisibility(false)
        let hiddenTitle = controller.visibilityItem.title
        controller.updateVisibility(true)
        return hiddenTitle == "Show Island" &&
            controller.visibilityItem.title == "Hide Island" &&
            (controller.statusItem.menu?.items.count ?? 0) == 6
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

    @objc private func quit() {
        onQuit()
    }
}

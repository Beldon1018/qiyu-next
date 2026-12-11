import AppKit

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var panel: IslandPanel?
    private var globalMonitor: Any?
    private var localMonitor: Any?

    func applicationDidFinishLaunching(_ notification: Notification) {
        let panel = IslandPanel()
        self.panel = panel
        panel.orderFrontRegardless()
        installPointerMonitors()
    }

    func applicationWillTerminate(_ notification: Notification) {
        if let globalMonitor {
            NSEvent.removeMonitor(globalMonitor)
        }
        if let localMonitor {
            NSEvent.removeMonitor(localMonitor)
        }
    }

    private func installPointerMonitors() {
        globalMonitor = NSEvent.addGlobalMonitorForEvents(
            matching: [.mouseMoved, .leftMouseDown, .rightMouseDown]
        ) { [weak self] _ in
            guard let self, let panel = self.panel else { return }
            panel.updateMousePassthrough(at: NSEvent.mouseLocation)
        }

        localMonitor = NSEvent.addLocalMonitorForEvents(
            matching: [.mouseMoved, .leftMouseDown, .rightMouseDown]
        ) { [weak self] event in
            guard let self, let panel = self.panel else { return event }
            panel.updateMousePassthrough(at: NSEvent.mouseLocation)
            panel.updateHover(at: NSEvent.mouseLocation)
            return event
        }
    }
}

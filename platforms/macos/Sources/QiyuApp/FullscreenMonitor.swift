import AppKit
import CoreGraphics

/// Hides the island while another app's window covers an entire display.
/// Spaces support is already provided by the panel's collection behavior.
final class FullscreenMonitor {
    var onChange: ((Bool) -> Void)?
    private var timer: Timer?
    private var active = false

    func start() {
        timer?.invalidate()
        let timer = Timer(timeInterval: 0.5, repeats: true) { [weak self] _ in
            self?.poll()
        }
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stop() {
        timer?.invalidate()
        timer = nil
    }

    private func poll() {
        guard ProcessInfo.processInfo.environment["QIYU_KEEP_FULLSCREEN"] != "1" else {
            update(false)
            return
        }
        guard let app = NSWorkspace.shared.frontmostApplication,
              app.processIdentifier != getpid() else {
            update(false)
            return
        }

        let windows = CGWindowListCopyWindowInfo(
            [.optionOnScreenOnly, .excludeDesktopElements],
            kCGNullWindowID
        ) as? [[String: Any]] ?? []
        let frontmost = app.processIdentifier
        let coversDisplay = windows.contains { info in
            let owner = (info[kCGWindowOwnerPID as String] as? NSNumber)?.int32Value
            let layer = (info[kCGWindowLayer as String] as? NSNumber)?.intValue ?? -1
            guard owner == frontmost, layer == 0,
                  let bounds = info[kCGWindowBounds as String] as? NSDictionary,
                  let width = (bounds["Width"] as? NSNumber)?.doubleValue,
                  let height = (bounds["Height"] as? NSNumber)?.doubleValue else {
                return false
            }
            return NSScreen.screens.contains {
                width >= $0.frame.width - 2 && height >= $0.frame.height - 2
            }
        }
        update(coversDisplay)
    }

    private func update(_ next: Bool) {
        if active != next {
            active = next
            onChange?(next)
        }
    }
}

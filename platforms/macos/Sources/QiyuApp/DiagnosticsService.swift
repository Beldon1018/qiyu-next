import AppKit
import CQiyuFFI
import Foundation

struct QiyuDiagnosticSnapshot {
    let theme: String
    let dock: String
    let scale: CGFloat
    let motion: QiyuReduceMotionMode
    let mascot: QiyuMascotPreference
    let language: QiyuLanguageMode
    let visible: Bool
    let modules: String
    let clipboardEnabled: Bool
    let mailConfigured: Bool
}

enum QiyuDiagnosticsService {
    static func report(_ snapshot: QiyuDiagnosticSnapshot) -> String {
        let system = ProcessInfo.processInfo.operatingSystemVersionString
        let screens = NSScreen.screens.enumerated().map { index, screen in
            let frame = screen.frame
            return "Screen \(index): \(Int(frame.width))x\(Int(frame.height)) @\(screen.backingScaleFactor)x"
        }.joined(separator: "\n")
        return """
        Qiyu Next Diagnostics
        App Version: \(QiyuAppInfo.version) (\(QiyuAppInfo.build))
        FFI ABI: \(qiyu_abi_version())
        Platform: macOS \(system)
        Locale: \(QiyuLocale.current == .zhCn ? "zh-CN" : "en")
        Language Mode: \(snapshot.language.rawValue)
        Theme: \(snapshot.theme)
        Dock: \(snapshot.dock)
        Scale: \(Int(snapshot.scale * 100))%
        Motion: \(snapshot.motion.rawValue)
        Mascot: \(snapshot.mascot.rawValue)
        Modules: \(snapshot.modules)
        Clipboard Capture: \(snapshot.clipboardEnabled)
        Mail Account Configured: \(snapshot.mailConfigured)
        Visible: \(snapshot.visible)
        Update Feed Configured: \(QiyuUpdateService.feedURL != nil)
        \(screens)
        """
    }

    static func temporaryFile(report: String) -> URL? {
        let formatter = DateFormatter()
        formatter.dateFormat = "yyyyMMdd-HHmmss"
        let name = "qiyu-diagnostics-\(formatter.string(from: Date())).txt"
        let url = FileManager.default.temporaryDirectory.appendingPathComponent(name)
        do {
            try report.write(to: url, atomically: true, encoding: .utf8)
            return url
        } catch {
            return nil
        }
    }

    static func smokeTest() -> Bool {
        let report = report(QiyuDiagnosticSnapshot(
            theme: "graphite",
            dock: "top",
            scale: 1,
            motion: .automatic,
            mascot: .adaptive,
            language: .system,
            visible: true,
            modules: "music,focus,tasks,today",
            clipboardEnabled: false,
            mailConfigured: false
        ))
        guard report.contains("Qiyu Next Diagnostics"),
              report.contains("App Version:"),
              !report.contains(NSHomeDirectory()) else {
            return false
        }
        guard let url = temporaryFile(report: report) else { return false }
        try? FileManager.default.removeItem(at: url)
        return true
    }
}

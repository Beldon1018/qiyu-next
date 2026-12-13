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
    private struct Sanitized: Decodable {
        let text: String
        let truncated: Bool
        let redacted: Bool
    }

    static let maximumBundleBytes = 256 * 1024
    private static let maximumReportBytes = 64 * 1024
    private static let maximumLogEntryBytes = 16 * 1024

    static func report(_ snapshot: QiyuDiagnosticSnapshot) -> String {
        sanitize(rawReport(snapshot), maxBytes: maximumReportBytes).text
    }

    static func bundle(
        _ snapshot: QiyuDiagnosticSnapshot,
        includeLogs: Bool = true
    ) -> Data? {
        let report = sanitize(rawReport(snapshot), maxBytes: maximumReportBytes)
        var logs: [[String: Any]] = []
        if includeLogs {
            for excerpt in QiyuDebugLog.excerpts() {
                let sanitized = sanitize(excerpt.text, maxBytes: maximumLogEntryBytes)
                var entry: [String: Any] = [
                    "name": excerpt.name,
                    "originalBytes": excerpt.originalBytes,
                    "truncated": sanitized.truncated,
                    "redacted": sanitized.redacted,
                    "text": sanitized.text,
                ]
                if entry["text"] as? String == "" {
                    entry["text"] = nil
                }
                logs.append(entry)
            }
        }
        var root: [String: Any] = [
            "format": "qiyu-next-diagnostics",
            "schemaVersion": 1,
            "generatedAt": ISO8601DateFormatter().string(from: Date()),
            "report": report.text,
            "reportTruncated": report.truncated,
            "reportRedacted": report.redacted,
            "logs": logs,
            "limits": [
                "bundleBytes": maximumBundleBytes,
                "logEntryBytes": maximumLogEntryBytes,
            ],
        ]
        guard var data = encode(root) else { return nil }
        if data.count > maximumBundleBytes {
            root["logs"] = []
            root["logsDroppedForSize"] = true
            guard let reduced = encode(root), reduced.count <= maximumBundleBytes else {
                return nil
            }
            data = reduced
        }
        return data
    }

    static func temporaryFile(bundle: Data) -> URL? {
        let formatter = DateFormatter()
        formatter.dateFormat = "yyyyMMdd-HHmmss"
        let name = "qiyu-diagnostics-\(formatter.string(from: Date())).qiyudiag.json"
        let url = FileManager.default.temporaryDirectory.appendingPathComponent(name)
        do {
            try bundle.write(to: url, options: .atomic)
            try? FileManager.default.setAttributes(
                [.posixPermissions: 0o600],
                ofItemAtPath: url.path
            )
            return url
        } catch {
            return nil
        }
    }

    static func smokeTest() -> Bool {
        let snapshot = QiyuDiagnosticSnapshot(
            theme: "/Users/alice/custom alice@example.com",
            dock: "top",
            scale: 1,
            motion: .automatic,
            mascot: .adaptive,
            language: .system,
            visible: true,
            modules: "music,focus,tasks,today",
            clipboardEnabled: false,
            mailConfigured: false
        )
        let report = report(snapshot)
        guard report.contains("Qiyu Next Diagnostics"),
              report.contains("App Version:"),
              !report.contains(NSHomeDirectory()),
              !report.contains("alice@example.com"),
              !report.contains("password=") else {
            return false
        }
        guard let bundle = bundle(snapshot, includeLogs: false),
              bundle.count <= maximumBundleBytes,
              let object = try? JSONSerialization.jsonObject(with: bundle) as? [String: Any],
              object["format"] as? String == "qiyu-next-diagnostics",
              !String(decoding: bundle, as: UTF8.self).contains("alice@example.com"),
              !String(decoding: bundle, as: UTF8.self).contains(NSHomeDirectory()) else {
            return false
        }
        guard let url = temporaryFile(bundle: bundle) else { return false }
        try? FileManager.default.removeItem(at: url)
        if let directory = ProcessInfo.processInfo.environment["QIYU_DIAGNOSTICS_DIR"] {
            do {
                try FileManager.default.createDirectory(
                    at: URL(fileURLWithPath: directory),
                    withIntermediateDirectories: true
                )
                let url = URL(fileURLWithPath: directory)
                    .appendingPathComponent("qiyu-sample.qiyudiag.json")
                try bundle.write(to: url, options: .atomic)
                try? FileManager.default.setAttributes(
                    [.posixPermissions: 0o600],
                    ofItemAtPath: url.path
                )
            } catch {
                return false
            }
        }
        return true
    }

    private static func rawReport(_ snapshot: QiyuDiagnosticSnapshot) -> String {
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
        Crash Reporting Opt-In: \(ProcessInfo.processInfo.environment["QIYU_CRASH_REPORTING"] == "1")
        \(screens)
        """
    }

    private static func sanitize(_ text: String, maxBytes: Int) -> Sanitized {
        let homes = [NSHomeDirectory()]
        let homeData = (try? JSONSerialization.data(withJSONObject: homes)) ?? Data("[]".utf8)
        let pointer = text.withCString { textPointer in
            String(decoding: homeData, as: UTF8.self).withCString { homePointer in
                qiyu_diagnostics_sanitize(textPointer, homePointer, UInt32(maxBytes))
            }
        }
        guard let pointer else {
            let bytes = Data(text.utf8)
            return Sanitized(
                text: String(decoding: bytes.prefix(maxBytes), as: UTF8.self),
                truncated: bytes.count > maxBytes,
                redacted: true
            )
        }
        defer { qiyu_string_free(pointer) }
        let data = Data(bytes: pointer, count: strlen(pointer))
        return (try? JSONDecoder().decode(Sanitized.self, from: data))
            ?? Sanitized(text: "", truncated: true, redacted: true)
    }

    private static func encode(_ object: [String: Any]) -> Data? {
        try? JSONSerialization.data(
            withJSONObject: object,
            options: [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
        )
    }
}

import Foundation

enum QiyuLaunchRecovery {
    private static var markerURL: URL {
        LocalStorage.root.appendingPathComponent("launch-in-progress.json")
    }

    static func begin() {
        let fileManager = FileManager.default
        try? fileManager.createDirectory(
            at: LocalStorage.root,
            withIntermediateDirectories: true
        )
        if fileManager.fileExists(atPath: markerURL.path) {
            QiyuDebugLog.append(
                file: "qiyu-recovery.log",
                "previous launch did not terminate cleanly\n"
            )
        }
        let payload: [String: Any] = [
            "pid": ProcessInfo.processInfo.processIdentifier,
            "startedAt": ISO8601DateFormatter().string(from: Date()),
            "version": QiyuAppInfo.version,
        ]
        guard let data = try? JSONSerialization.data(withJSONObject: payload, options: [.sortedKeys]) else {
            return
        }
        try? data.write(to: markerURL, options: .atomic)
    }

    static func complete() {
        try? FileManager.default.removeItem(at: markerURL)
    }

    static func smokeTest() -> Bool {
        let previousRoot = LocalStorage.root
        try? FileManager.default.createDirectory(
            at: previousRoot,
            withIntermediateDirectories: true
        )
        let url = previousRoot.appendingPathComponent("launch-in-progress.json")
        let data = Data("{\"pid\":1}".utf8)
        guard (try? data.write(to: url, options: .atomic)) != nil else { return false }
        begin()
        let markerExists = FileManager.default.fileExists(atPath: url.path)
        complete()
        return markerExists && !FileManager.default.fileExists(atPath: url.path)
    }
}

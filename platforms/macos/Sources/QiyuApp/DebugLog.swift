import Foundation

enum QiyuDebugLog {
    struct Excerpt {
        let name: String
        let originalBytes: Int
        let text: String
    }

    static let maximumCurrentBytes = 256 * 1024
    static let maximumPreviousBytes = 256 * 1024
    static let maximumExcerptBytesPerFile = 16 * 1024
    static let maximumExcerptBytesTotal = 64 * 1024
    static let allowedNames: Set<String> = [
        "qiyu-daily-debug.log",
        "qiyu-media-ax.log",
        "qiyu-media-debug.log",
        "qiyu-notification-debug.log",
        "qiyu-productivity-debug.log",
        "qiyu-recovery.log",
        "qiyu-wireless-debug.log",
    ]
    private static let directory = URL(fileURLWithPath: "/tmp", isDirectory: true)
    private static let queue = DispatchQueue(label: "io.github.beldon1018.qiyu.debug-log")

    static func append(file name: String, _ text: String) {
        guard allowedNames.contains(name) else { return }
        _ = append(name: name, text: text)
    }

    static func smokeTest() -> Bool {
        let name = "qiyu-debug-smoke.log"
        let current = directory.appendingPathComponent(name)
        let previous = directory.appendingPathComponent(name + ".previous")
        defer {
            try? FileManager.default.removeItem(at: current)
            try? FileManager.default.removeItem(at: previous)
        }
        guard append(name: name, text: String(repeating: "x", count: maximumCurrentBytes)),
              append(name: name, text: "rotate") else {
            return false
        }
        let currentSize = (try? current.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? Int.max
        let previousSize = (try? previous.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0
        return currentSize <= maximumCurrentBytes &&
            previousSize <= maximumPreviousBytes &&
            previousSize > 0
    }

    private static func append(name: String, text: String) -> Bool {
        guard !text.isEmpty else { return false }
        return queue.sync {
            var payload = Data(text.utf8)
            if payload.count > maximumCurrentBytes {
                payload = payload.suffix(maximumCurrentBytes)
            }
            let current = directory.appendingPathComponent(name)
            let previous = directory.appendingPathComponent(name + ".previous")
            let size = (try? current.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0
            if size + payload.count > maximumCurrentBytes {
                try? FileManager.default.removeItem(at: previous)
                try? FileManager.default.moveItem(at: current, to: previous)
                if let size = try? previous.resourceValues(forKeys: [.fileSizeKey]).fileSize,
                   size > maximumPreviousBytes {
                    if let data = try? Data(contentsOf: previous) {
                        try? Data(data.suffix(maximumPreviousBytes)).write(to: previous, options: .atomic)
                    }
                }
            }
            if !FileManager.default.fileExists(atPath: current.path) {
                _ = FileManager.default.createFile(
                    atPath: current.path,
                    contents: nil,
                    attributes: [.posixPermissions: 0o600]
                )
            }
            guard let handle = FileHandle(forWritingAtPath: current.path) else { return false }
            defer { try? handle.close() }
            do {
                try handle.seekToEnd()
                try handle.write(contentsOf: payload)
                return true
            } catch {
                return false
            }
        }
    }

    static func excerpts() -> [Excerpt] {
        queue.sync {
            var remaining = maximumExcerptBytesTotal
            var result: [Excerpt] = []
            for name in allowedNames.sorted() {
                guard remaining > 0 else { break }
                let url = directory.appendingPathComponent(name)
                guard let data = try? Data(contentsOf: url), !data.isEmpty else { continue }
                let limit = min(maximumExcerptBytesPerFile, remaining)
                let suffix = data.suffix(limit)
                let text = String(decoding: suffix, as: UTF8.self)
                result.append(Excerpt(
                    name: name,
                    originalBytes: data.count,
                    text: text
                ))
                remaining -= min(suffix.count, remaining)
            }
            return result
        }
    }
}

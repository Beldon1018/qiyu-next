import CryptoKit
import Foundation

enum QiyuUpdateInstallResult {
    case installed
    case unavailable
    case failed(String)
}

enum QiyuUpdateInstaller {
    static func canInstall(_ manifest: QiyuUpdateManifest) -> Bool {
        guard manifest.sha256?.count == 64,
              manifest.url.pathExtension.lowercased() == "dmg" else {
            return false
        }
        return true
    }

    static func smokeTest() -> Bool {
        let data = Data("qiyu-update-smoke".utf8)
        let file = FileManager.default.temporaryDirectory
            .appendingPathComponent("qiyu-update-smoke-\(UUID().uuidString).dmg")
        defer { try? FileManager.default.removeItem(at: file) }
        let hash = SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
        let manifest = QiyuUpdateManifest(
            version: "0.2.0",
            url: URL(string: "https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg")!,
            notes: nil,
            sha256: hash,
            size: UInt64(data.count)
        )
        do {
            try data.write(to: file, options: .atomic)
            try verify(file, manifest: manifest)
            let bad = QiyuUpdateManifest(
                version: manifest.version,
                url: manifest.url,
                notes: nil,
                sha256: String(repeating: "0", count: 64),
                size: manifest.size
            )
            do {
                try verify(file, manifest: bad)
                return false
            } catch {
                return true
            }
        } catch {
            return false
        }
    }

    static func install(
        _ manifest: QiyuUpdateManifest,
        completion: @escaping (QiyuUpdateInstallResult) -> Void
    ) {
        guard canInstall(manifest),
              let request = QiyuNetworkPolicy.request(
                url: manifest.url,
                purpose: .update,
                timeout: 30
              ) else {
            completion(.unavailable)
            return
        }

        let configuration = URLSessionConfiguration.ephemeral
        configuration.timeoutIntervalForResource = 300
        configuration.waitsForConnectivity = false
        let session = URLSession(configuration: configuration)
        session.downloadTask(with: request) { location, response, error in
            defer { session.finishTasksAndInvalidate() }
            guard error == nil,
                  let http = response as? HTTPURLResponse,
                  (200..<300).contains(http.statusCode),
                  QiyuNetworkPolicy.allows(http.url ?? manifest.url, purpose: .update),
                  let location else {
                DispatchQueue.main.async {
                    completion(.failed("download failed"))
                }
                return
            }
            do {
                let work = FileManager.default.temporaryDirectory
                    .appendingPathComponent("qiyu-update-\(UUID().uuidString)", isDirectory: true)
                try FileManager.default.createDirectory(
                    at: work,
                    withIntermediateDirectories: true
                )
                let package = work.appendingPathComponent(manifest.url.lastPathComponent)
                try FileManager.default.copyItem(at: location, to: package)
                try verify(package, manifest: manifest)
                let app = try extractApplication(from: package, in: work)
                try launchInstaller(stagedApplication: app, work: work)
                DispatchQueue.main.async {
                    completion(.installed)
                }
            } catch {
                DispatchQueue.main.async {
                    completion(.failed(error.localizedDescription))
                }
            }
        }.resume()
    }

    static func verify(_ file: URL, manifest: QiyuUpdateManifest) throws {
        let values = try file.resourceValues(forKeys: [.fileSizeKey])
        if let expected = manifest.size,
           UInt64(values.fileSize ?? 0) != expected {
            throw UpdateInstallError.invalidSize
        }
        guard let expectedHash = manifest.sha256?.lowercased(),
              expectedHash.count == 64,
              expectedHash.allSatisfy(\.isHexDigit) else {
            throw UpdateInstallError.invalidHash
        }
        let handle = try FileHandle(forReadingFrom: file)
        defer { try? handle.close() }
        var hasher = SHA256()
        while autoreleasepool(invoking: {
            let data = try? handle.read(upToCount: 1_048_576)
            if let data, !data.isEmpty {
                hasher.update(data: data)
                return true
            }
            return false
        }) {}
        let digest = hasher.finalize().map { String(format: "%02x", $0) }.joined()
        guard digest == expectedHash else {
            throw UpdateInstallError.hashMismatch
        }
    }

    private static func extractApplication(from package: URL, in work: URL) throws -> URL {
        guard package.pathExtension.lowercased() == "dmg" else {
            throw UpdateInstallError.unsupportedPackage
        }
        let mount = work.appendingPathComponent("mount", isDirectory: true)
        try FileManager.default.createDirectory(at: mount, withIntermediateDirectories: true)
        defer { run("/usr/bin/hdiutil", ["detach", mount.path, "-quiet"]) }
        try runChecked(
            "/usr/bin/hdiutil",
            ["attach", package.path, "-nobrowse", "-readonly", "-mountpoint", mount.path]
        )
        guard let app = try FileManager.default.contentsOfDirectory(
            at: mount,
            includingPropertiesForKeys: [.isDirectoryKey],
            options: [.skipsHiddenFiles]
        ).first(where: { $0.pathExtension.lowercased() == "app" }) else {
            throw UpdateInstallError.missingApplication
        }
        let staged = work.appendingPathComponent("Qiyu Next.app", isDirectory: true)
        try runChecked("/usr/bin/ditto", [app.path, staged.path])
        return staged
    }

    private static func launchInstaller(stagedApplication: URL, work: URL) throws {
        let target = Bundle.main.bundleURL
        guard target.pathExtension.lowercased() == "app" else {
            throw UpdateInstallError.missingApplication
        }
        let helper = work.appendingPathComponent("install.zsh")
        let previous = target.deletingLastPathComponent()
            .appendingPathComponent(".\(target.lastPathComponent).previous-\(UUID().uuidString)")
        let incoming = target.deletingLastPathComponent()
            .appendingPathComponent(".\(target.lastPathComponent).incoming-\(UUID().uuidString)")
        let log = work.appendingPathComponent("install.log")
        let script = """
        #!/bin/zsh
        set -e
        while /bin/kill -0 \(ProcessInfo.processInfo.processIdentifier) 2>/dev/null; do
          /bin/sleep 0.25
        done
        /usr/bin/ditto \(quote(stagedApplication.path)) \(quote(incoming.path))
        /bin/mv \(quote(target.path)) \(quote(previous.path))
        if /bin/mv \(quote(incoming.path)) \(quote(target.path)); then
          /bin/rm -rf \(quote(previous.path))
          /usr/bin/open \(quote(target.path))
          /bin/rm -rf \(quote(work.path))
        else
          /bin/mv \(quote(previous.path)) \(quote(target.path))
        fi
        """
        try script.write(to: helper, atomically: true, encoding: .utf8)
        try FileManager.default.setAttributes(
            [.posixPermissions: 0o700],
            ofItemAtPath: helper.path
        )
        let logHandle = FileManager.default.createFile(atPath: log.path, contents: nil)
        guard logHandle else { throw UpdateInstallError.helperFailed }
        let process = Process()
        process.executableURL = URL(fileURLWithPath: "/bin/zsh")
        process.arguments = [helper.path]
        process.standardOutput = try FileHandle(forWritingTo: log)
        process.standardError = process.standardOutput
        try process.run()
    }

    @discardableResult
    private static func run(_ executable: String, _ arguments: [String]) -> Int32 {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: executable)
        process.arguments = arguments
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice
        do {
            try process.run()
            process.waitUntilExit()
            return process.terminationStatus
        } catch {
            return -1
        }
    }

    private static func runChecked(_ executable: String, _ arguments: [String]) throws {
        guard run(executable, arguments) == 0 else {
            throw UpdateInstallError.commandFailed
        }
    }

    private static func quote(_ value: String) -> String {
        "'" + value.replacingOccurrences(of: "'", with: "'\\''") + "'"
    }

    private enum UpdateInstallError: LocalizedError {
        case invalidSize
        case invalidHash
        case hashMismatch
        case unsupportedPackage
        case missingApplication
        case commandFailed
        case helperFailed

        var errorDescription: String? {
            switch self {
            case .invalidSize: return "download size mismatch"
            case .invalidHash: return "manifest hash is invalid"
            case .hashMismatch: return "download hash mismatch"
            case .unsupportedPackage: return "unsupported update package"
            case .missingApplication: return "application bundle is missing"
            case .commandFailed: return "installer command failed"
            case .helperFailed: return "installer helper could not start"
            }
        }
    }
}

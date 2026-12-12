import AppKit
import CMediaRemote
import Foundation

struct QiyuMediaSession: Codable, Equatable {
    let id: String
    let source: String
    let title: String
    let artist: String
    let album: String
    let durationMs: Double
    let positionMs: Double
    let state: String
    let canPrevious: Bool
    let canNext: Bool
    let artworkRef: String?
    let lyricLine: String?
    let systemVolume: Double?
    let systemMuted: Bool?
    var hasTimedLyrics: Bool? = nil

    var jsonString: String? {
        guard let data = try? JSONEncoder().encode(self) else { return nil }
        return String(data: data, encoding: .utf8)
    }

    func replacingPosition(milliseconds: Double) -> QiyuMediaSession {
        QiyuMediaSession(
            id: id,
            source: source,
            title: title,
            artist: artist,
            album: album,
            durationMs: durationMs,
            positionMs: min(max(0, milliseconds), max(0, durationMs)),
            state: state,
            canPrevious: canPrevious,
            canNext: canNext,
            artworkRef: artworkRef,
            lyricLine: lyricLine,
            systemVolume: systemVolume,
            systemMuted: systemMuted,
            hasTimedLyrics: hasTimedLyrics
        )
    }

    func replacingPresentation(
        lyricLine: String?,
        hasTimedLyrics: Bool,
        systemVolume: Double?,
        systemMuted: Bool?
    ) -> QiyuMediaSession {
        QiyuMediaSession(
            id: id,
            source: source,
            title: title,
            artist: artist,
            album: album,
            durationMs: durationMs,
            positionMs: positionMs,
            state: state,
            canPrevious: canPrevious,
            canNext: canNext,
            artworkRef: artworkRef,
            lyricLine: lyricLine,
            systemVolume: systemVolume,
            systemMuted: systemMuted,
            hasTimedLyrics: hasTimedLyrics
        )
    }
}

final class MediaSessionManager {
    enum Command {
        case play
        case pause
        case toggle
        case previous
        case next
        case seek(milliseconds: Double)
    }

    private enum Adapter {
        case mediaRemote
        case appleMusic
        case spotify
        case sodaAccessibility
    }

    private var timer: Timer?
    private var fetching = false
    private var adapter: Adapter = .mediaRemote
    private var artworkPath: String?
    private var remoteArtworkPath: String?
    private var artwork: NSImage?
    private let sodaAdapter = SodaAccessibilityAdapter()
    private let lyricsService = LyricsService()
    private let systemAudio = SystemAudioManager()
    private var axArtworkKey: String?
    private var axArtwork: NSImage?
    private var lastSodaResult: QiyuAxMediaResult?
    private var sodaMissCount = 0
    private var lastPublishedSession: QiyuMediaSession?
    private var lastPublishedArtwork: NSImage?
    private var hasPublished = false
    var onChange: ((QiyuMediaSession?, NSImage?) -> Void)?

    func start() {
        stop()
        lyricsService.onTimelineUpdated = { [weak self] in
            self?.refresh()
        }
        refresh()
        let timer = Timer(timeInterval: 0.75, repeats: true) { [weak self] _ in
            self?.refresh()
        }
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stop() {
        timer?.invalidate()
        timer = nil
        lyricsService.onTimelineUpdated = nil
    }

    func toggleSystemMute() {
        _ = systemAudio.toggleMute()
        refresh()
    }

    func adjustSystemVolume(by delta: Double) {
        guard let state = systemAudio.state() else { return }
        _ = systemAudio.setVolume(state.volume + delta)
        refresh()
    }

    func refresh() {
        guard !fetching else { return }
        if querySodaAdapter() { return }
        fetching = true
        let context = Unmanaged.passRetained(self).toOpaque()
        qiyu_media_remote_fetch(context) { context, raw in
            let json = raw.map { String(cString: $0) } ?? "null"
            DispatchQueue.main.async {
                guard let context else { return }
                let manager = Unmanaged<MediaSessionManager>
                    .fromOpaque(context)
                    .takeRetainedValue()
                if let session = manager.decodeRemote(json) {
                    manager.adapter = .mediaRemote
                    manager.publish(session)
                    manager.fetching = false
                    return
                }
                manager.queryNativeFallbacks()
            }
        }
    }

    func send(_ command: Command) {
        if ProcessInfo.processInfo.environment["QIYU_MEDIA_DEBUG"] == "1" {
            Self.appendDebug("QIYU_MEDIA_COMMAND \(command)\n")
        }
        if adapter == .appleMusic || adapter == .spotify {
            sendAppleScript(command)
            return
        }
        if adapter == .sodaAccessibility {
            sodaAdapter.press(command)
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) { [weak self] in
                self?.refresh()
            }
            return
        }
        let remoteCommand: Int32
        let position: Double
        switch command {
        case .play:
            remoteCommand = 0
            position = 0
        case .pause:
            remoteCommand = 1
            position = 0
        case .toggle:
            remoteCommand = 2
            position = 0
        case .next:
            remoteCommand = 4
            position = 0
        case .previous:
            remoteCommand = 5
            position = 0
        case .seek(let milliseconds):
            remoteCommand = 15
            position = milliseconds / 1000.0
        }
        _ = qiyu_media_remote_command(remoteCommand, position)
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) { [weak self] in
            self?.refresh()
        }
    }

    private func decodeRemote(_ json: String) -> QiyuMediaSession? {
        guard json != "null", let data = json.data(using: .utf8),
              let raw = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let title = raw["title"] as? String,
              !title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
            return nil
        }
        let path = raw["artworkPath"] as? String
        remoteArtworkPath = path
        let ref = path?.isEmpty == false ? "media-artwork-v1" : nil
        return QiyuMediaSession(
            id: raw["id"] as? String ?? "system-media",
            source: raw["source"] as? String ?? "System Media",
            title: title,
            artist: raw["artist"] as? String ?? "",
            album: raw["album"] as? String ?? "",
            durationMs: raw["durationMs"] as? Double ?? 0,
            positionMs: raw["positionMs"] as? Double ?? 0,
            state: raw["state"] as? String ?? "paused",
            canPrevious: raw["canPrevious"] as? Bool ?? true,
            canNext: raw["canNext"] as? Bool ?? true,
            artworkRef: ref,
            lyricLine: nil,
            systemVolume: nil,
            systemMuted: nil
        )
    }

    private func querySodaAdapter() -> Bool {
        if sodaAdapter.isAvailable {
            if let soda = sodaAdapter.query() {
                lastSodaResult = soda
                sodaMissCount = 0
                adapter = .sodaAccessibility
                let artworkIdentity = soda.artworkURL?.absoluteString ?? soda.artworkRect.map {
                    "rect:\($0.minX),\($0.minY),\($0.width),\($0.height)"
                }
                let artworkKey = artworkIdentity.map { "\(soda.session.title)|\($0)" }
                if axArtworkKey != artworkKey {
                    axArtworkKey = artworkKey
                    axArtwork = nil
                    downloadArtwork(soda, key: artworkKey)
                }
                publish(soda.session, image: axArtwork)
                return true
            } else if let lastSodaResult, sodaMissCount < 3 {
                sodaMissCount += 1
                adapter = .sodaAccessibility
                publish(lastSodaResult.session, image: axArtwork)
                return true
            }
        } else {
            lastSodaResult = nil
            sodaMissCount = 0
        }
        return false
    }

    private func queryNativeFallbacks() {
        guard ProcessInfo.processInfo.environment["QIYU_ENABLE_APPLESCRIPT_MEDIA"] == "1" else {
            adapter = .mediaRemote
            publish(nil)
            fetching = false
            return
        }
        let music = NSRunningApplication.runningApplications(
            withBundleIdentifier: "com.apple.Music"
        ).first
        let spotify = NSRunningApplication.runningApplications(
            withBundleIdentifier: "com.spotify.client"
        ).first
        if let musicSession = music == nil ? nil : queryAppleMusic() {
            adapter = .appleMusic
            publish(musicSession)
            fetching = false
        } else if let spotifySession = spotify == nil ? nil : querySpotify() {
            adapter = .spotify
            publish(spotifySession)
            fetching = false
        } else {
            adapter = .mediaRemote
            publish(nil)
            fetching = false
        }
    }

    private func queryAppleMusic() -> QiyuMediaSession? {
        let script = """
        if application "Music" is running then
          tell application "Music"
            if player state is stopped then return ""
            set t to current track
            return (name of t) & "\t" & (artist of t) & "\t" & (album of t) & "\t" & (duration of t) & "\t" & (player position) & "\t" & (player state as string)
          end tell
        end if
        return ""
        """
        guard let result = executeAppleScript(script), !result.isEmpty else { return nil }
        let parts = result.components(separatedBy: "\t")
        guard parts.count >= 6 else { return nil }
        return QiyuMediaSession(
            id: "apple-music",
            source: "Music",
            title: parts[0],
            artist: parts[1],
            album: parts[2],
            durationMs: (Double(parts[3]) ?? 0) * 1000,
            positionMs: (Double(parts[4]) ?? 0) * 1000,
            state: parts[5].contains("playing") ? "playing" : "paused",
            canPrevious: true,
            canNext: true,
            artworkRef: nil,
            lyricLine: nil,
            systemVolume: nil,
            systemMuted: nil
        )
    }

    private func querySpotify() -> QiyuMediaSession? {
        let script = """
        if application "Spotify" is running then
          tell application "Spotify"
            if player state is stopped then return ""
            return (name of current track) & "\t" & (artist of current track) & "\t" & (album of current track) & "\t" & (duration of current track) & "\t" & player position & "\t" & (player state as string)
          end tell
        end if
        return ""
        """
        guard let result = executeAppleScript(script), !result.isEmpty else { return nil }
        let parts = result.components(separatedBy: "\t")
        guard parts.count >= 6 else { return nil }
        return QiyuMediaSession(
            id: "spotify",
            source: "Spotify",
            title: parts[0],
            artist: parts[1],
            album: parts[2],
            durationMs: Double(parts[3]) ?? 0,
            positionMs: (Double(parts[4]) ?? 0) * 1000,
            state: parts[5].contains("playing") ? "playing" : "paused",
            canPrevious: true,
            canNext: true,
            artworkRef: nil,
            lyricLine: nil,
            systemVolume: nil,
            systemMuted: nil
        )
    }

    private func sendAppleScript(_ command: Command) {
        let app = adapter == .appleMusic ? "Music" : "Spotify"
        let statement: String
        switch command {
        case .play: statement = "play"
        case .pause: statement = "pause"
        case .toggle: statement = "playpause"
        case .previous: statement = "previous track"
        case .next: statement = "next track"
        case .seek(let milliseconds):
            statement = "set player position to \(milliseconds / 1000.0)"
        }
        _ = executeAppleScript("tell application \"\(app)\" to \(statement)")
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) { [weak self] in
            self?.refresh()
        }
    }

    private func executeAppleScript(_ source: String) -> String? {
        guard let script = NSAppleScript(source: source) else { return nil }
        var error: NSDictionary?
        let result = script.executeAndReturnError(&error)
        guard error == nil else { return nil }
        return result.stringValue
    }

    private func publish(_ session: QiyuMediaSession?) {
        publish(session, image: nil)
    }

    private func publish(_ session: QiyuMediaSession?, image overrideImage: NSImage?) {
        let displaySession = session.map { session in
            let audio = systemAudio.state()
            let line = lyricsService.line(for: session)
            return session.replacingPresentation(
                lyricLine: line,
                hasTimedLyrics: lyricsService.hasTimeline(for: session),
                systemVolume: audio?.volume,
                systemMuted: audio?.muted
            )
        }
        var image: NSImage?
        if let overrideImage {
            image = overrideImage
        } else if adapter == .mediaRemote, let displaySession, displaySession.artworkRef != nil {
            if artworkPath != remoteArtworkPath {
                artworkPath = remoteArtworkPath
                artwork = newestArtwork()
            }
            image = artwork
        } else {
            artworkPath = nil
            artwork = nil
        }
        if hasPublished,
           lastPublishedSession == displaySession,
           lastPublishedArtwork === image {
            return
        }
        if ProcessInfo.processInfo.environment["QIYU_MEDIA_DEBUG"] == "1" {
            let line: String
            if let displaySession {
                line = "QIYU_MEDIA_SESSION source=\(displaySession.source) title=\(displaySession.title) artist=\(displaySession.artist) state=\(displaySession.state) position=\(displaySession.positionMs) artwork=\(image != nil) artworkRef=\(displaySession.artworkRef != nil) lyric=\(displaySession.lyricLine != nil) volume=\(displaySession.systemVolume ?? -1) muted=\(displaySession.systemMuted ?? false)\n"
            } else {
                line = "QIYU_MEDIA_SESSION none\n"
            }
            Self.appendDebug(line)
        }
        hasPublished = true
        lastPublishedSession = displaySession
        lastPublishedArtwork = image
        onChange?(displaySession, image)
    }

    private func downloadArtwork(_ result: QiyuAxMediaResult, key: String?) {
        if let url = result.artworkURL,
           let request = QiyuNetworkPolicy.request(
               url: url,
               purpose: .mediaArtwork,
               timeout: 10
           ) {
            QiyuNetworkPolicy.session.dataTask(with: request) { [weak self] data, response, _ in
                guard let self,
                      let http = response as? HTTPURLResponse,
                      (200..<300).contains(http.statusCode),
                      QiyuNetworkPolicy.allows(http.url ?? url, purpose: .mediaArtwork),
                      let mime = http.mimeType,
                      mime.hasPrefix("image/"),
                      let data,
                      data.count <= 10 * 1024 * 1024,
                      let image = NSImage(data: data) else { return }
                DispatchQueue.main.async {
                    guard self.adapter == .sodaAccessibility,
                          self.axArtworkKey == key else { return }
                    self.axArtwork = image
                    self.publish(result.session, image: image)
                }
            }.resume()
        } else if let windowID = result.artworkWindowID,
                  let rect = result.artworkRect,
                  let windowRect = result.artworkWindowRect {
            DispatchQueue.global(qos: .utility).async { [weak self] in
                let identifier = UUID().uuidString
                let directory = FileManager.default.temporaryDirectory
                let path = directory.appendingPathComponent("qiyu-soda-window-\(identifier).png").path
                defer { try? FileManager.default.removeItem(atPath: path) }
                let process = Process()
                process.executableURL = URL(fileURLWithPath: "/usr/sbin/screencapture")
                process.arguments = [
                    "-x",
                    "-o",
                    "-l\(windowID)",
                    path,
                ]
                do {
                    try process.run()
                    process.waitUntilExit()
                    guard process.terminationStatus == 0,
                          let windowImage = NSImage(contentsOfFile: path),
                          let cgImage = windowImage.cgImage(
                            forProposedRect: nil,
                            context: nil,
                            hints: nil
                          ) else { return }
                    let scaleX = CGFloat(cgImage.width) / windowRect.width
                    let scaleY = CGFloat(cgImage.height) / windowRect.height
                    let crop = CGRect(
                        x: (rect.minX - windowRect.minX) * scaleX,
                        y: (rect.minY - windowRect.minY) * scaleY,
                        width: rect.width * scaleX,
                        height: rect.height * scaleY
                    ).integral
                    guard crop.width > 1,
                          crop.height > 1,
                          let cropped = cgImage.cropping(to: crop) else { return }
                    let image = NSImage(
                        cgImage: cropped,
                        size: NSSize(width: rect.width, height: rect.height)
                    )
                    DispatchQueue.main.async {
                        guard let self,
                              self.adapter == .sodaAccessibility,
                              self.axArtworkKey == key else { return }
                        self.axArtwork = image
                        self.publish(result.session, image: image)
                    }
                } catch {
                    return
                }
            }
        }
    }

    private func newestArtwork() -> NSImage? {
        let directory = FileManager.default.temporaryDirectory
        guard let files = try? FileManager.default.contentsOfDirectory(
            at: directory,
            includingPropertiesForKeys: [.contentModificationDateKey],
            options: [.skipsHiddenFiles]
        ) else { return nil }
        let artworkFile = files
            .filter { $0.lastPathComponent.hasPrefix("qiyu-media-artwork-") }
            .max { first, second in
                let firstDate = (try? first.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? .distantPast
                let secondDate = (try? second.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? .distantPast
                return firstDate < secondDate
            }
        guard let artworkFile else { return nil }
        return NSImage(contentsOf: artworkFile)
    }

    private static func appendDebug(_ text: String) {
        let path = "/tmp/qiyu-media-debug.log"
        if !FileManager.default.fileExists(atPath: path) {
            FileManager.default.createFile(atPath: path, contents: nil)
        }
        guard let handle = FileHandle(forWritingAtPath: path) else { return }
        handle.seekToEndOfFile()
        handle.write(Data(text.utf8))
        try? handle.close()
    }
}

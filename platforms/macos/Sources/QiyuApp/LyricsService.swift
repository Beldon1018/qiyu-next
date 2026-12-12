import CryptoKit
import Foundation

struct QiyuLyricsLine: Codable, Equatable {
    let timeMs: Double
    let text: String
}

final class LyricsService {
    private struct CacheEntry: Codable {
        let syncedLyrics: String?
        let plainLyrics: String?
        let fetchedAt: Double
        let source: String
    }

    private struct ApiResponse: Decodable {
        let syncedLyrics: String?
        let plainLyrics: String?
        let trackName: String?
        let artistName: String?
        let duration: Double?
    }

    private let cacheLifetime: TimeInterval = 30 * 24 * 60 * 60
    private let retryLifetime: TimeInterval = 60
    private var currentKey: String?
    private var currentLines: [QiyuLyricsLine] = []
    private var requestGeneration = 0
    private var retryAfter: [String: Date] = [:]
    private var activeTask: URLSessionDataTask?

    var onTimelineUpdated: (() -> Void)?

    deinit {
        activeTask?.cancel()
    }

    func hasTimeline(for session: QiyuMediaSession) -> Bool {
        currentKey == Self.key(for: session) && !currentLines.isEmpty
    }

    func line(for session: QiyuMediaSession) -> String? {
        guard !session.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty,
              !session.artist.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
            return nil
        }
        let key = Self.key(for: session)
        if key != currentKey {
            begin(key: key, session: session)
        }
        let position = session.positionMs
        guard let index = currentLines.lastIndex(where: { $0.timeMs <= position }) else {
            return nil
        }
        let text = currentLines[index].text.trimmingCharacters(in: .whitespacesAndNewlines)
        return text.isEmpty ? nil : text
    }

    private func begin(key: String, session: QiyuMediaSession) {
        activeTask?.cancel()
        activeTask = nil
        requestGeneration += 1
        currentKey = key
        currentLines = []

        if let cached = readCache(key: key) {
            currentLines = Self.parse(cached.syncedLyrics)
            if Date().timeIntervalSince1970 - cached.fetchedAt < cacheLifetime {
                DispatchQueue.main.async { [weak self] in self?.onTimelineUpdated?() }
                return
            }
            DispatchQueue.main.async { [weak self] in self?.onTimelineUpdated?() }
        }

        guard retryAfter[key, default: .distantPast] <= Date() else { return }
        let generation = requestGeneration
        fetch(session: session) { [weak self] response in
            guard let self, self.currentKey == key, self.requestGeneration == generation else {
                return
            }
            guard let response else {
                self.retryAfter[key] = Date().addingTimeInterval(self.retryLifetime)
                return
            }
            let entry = CacheEntry(
                syncedLyrics: response.syncedLyrics,
                plainLyrics: response.plainLyrics,
                fetchedAt: Date().timeIntervalSince1970,
                source: "LRCLIB"
            )
            self.writeCache(entry, key: key)
            self.currentLines = Self.parse(response.syncedLyrics)
            self.onTimelineUpdated?()
        }
    }

    private func fetch(
        session: QiyuMediaSession,
        completion: @escaping (ApiResponse?) -> Void
    ) {
        var components = URLComponents(string: "https://lrclib.net/api/get")!
        var query = [
            URLQueryItem(name: "track_name", value: session.title),
            URLQueryItem(name: "artist_name", value: session.artist),
        ]
        if !session.album.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            query.append(URLQueryItem(name: "album_name", value: session.album))
        }
        if session.durationMs > 0 {
            query.append(URLQueryItem(
                name: "duration",
                value: String(format: "%.3f", session.durationMs / 1000.0)
            ))
        }
        components.queryItems = query
        request(url: components.url) { [weak self] response in
            guard let self else { return }
            if let response = response as? ApiResponse {
                completion(response)
                return
            }
            self.fetchSearch(session: session, completion: completion)
        }
    }

    private func fetchSearch(
        session: QiyuMediaSession,
        completion: @escaping (ApiResponse?) -> Void
    ) {
        var components = URLComponents(string: "https://lrclib.net/api/search")!
        components.queryItems = [
            URLQueryItem(name: "track_name", value: session.title),
            URLQueryItem(name: "artist_name", value: session.artist),
        ]
        request(url: components.url, expectsArray: true) { results in
            guard let results = results as? [ApiResponse] else {
                completion(nil)
                return
            }
            let targetDuration = session.durationMs / 1000.0
            let best = results.min { first, second in
                abs((first.duration ?? 0) - targetDuration) <
                    abs((second.duration ?? 0) - targetDuration)
            }
            completion(best)
        }
    }

    private func request(
        url: URL?,
        expectsArray: Bool = false,
        completion: @escaping (Any?) -> Void
    ) {
        guard let url,
              var request = QiyuNetworkPolicy.request(
                url: url,
                purpose: .lyrics,
                timeout: 12
              ) else {
            completion(nil)
            return
        }
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        request.setValue("QiyuNext/0.1 (LRCLIB lyrics adapter)", forHTTPHeaderField: "User-Agent")
        activeTask = QiyuNetworkPolicy.session.dataTask(with: request) { data, response, error in
            guard error == nil,
                  let response = response as? HTTPURLResponse,
                  (200...299).contains(response.statusCode),
                  QiyuNetworkPolicy.allows(response.url ?? url, purpose: .lyrics),
                  let data else {
                DispatchQueue.main.async { completion(nil) }
                return
            }
            let decoded: Any?
            if expectsArray {
                decoded = try? JSONDecoder().decode([ApiResponse].self, from: data)
            } else {
                decoded = try? JSONDecoder().decode(ApiResponse.self, from: data)
            }
            DispatchQueue.main.async { completion(decoded) }
        }
        activeTask?.resume()
    }

    private static func parse(_ source: String?) -> [QiyuLyricsLine] {
        guard let source, !source.isEmpty else { return [] }
        return SceneBridge.lyricsTimeline(source)
    }

    private static func key(for session: QiyuMediaSession) -> String {
        "\(session.title)|\(session.artist)|\(session.album)|\(Int(session.durationMs.rounded()))"
    }

    private func digest(_ key: String) -> String {
        SHA256.hash(data: Data(key.utf8)).map { String(format: "%02x", $0) }.joined()
    }

    private func readCache(key: String) -> CacheEntry? {
        let hash = digest(key)
        guard let reply: LocalStorage.Reply<CacheEntry> = try? LocalStorage.request([
            "op": "readLyrics", "digest": hash
        ]) else { return nil }
        if let entry = reply.value { return entry }
        // Import on demand so a large legacy cache never delays startup.
        let file = LocalStorage.legacyLyrics.appendingPathComponent("\(hash).json")
        guard let data = try? Data(contentsOf: file),
              let entry = try? JSONDecoder().decode(CacheEntry.self, from: data) else { return nil }
        return writeCache(entry, key: key) ? entry : nil
    }

    @discardableResult
    private func writeCache(_ entry: CacheEntry, key: String) -> Bool {
        let reply: LocalStorage.Reply<CacheEntry>? = try? LocalStorage.request([
            "op": "putLyrics", "digest": digest(key), "value": try LocalStorage.object(entry)
        ])
        return reply != nil
    }

    static func storageSmokeTest() throws -> Bool {
        guard LocalStorage.isolated else { return false }
        let service = LyricsService()
        let key = "fixture|artist|album|1000"
        let file = LocalStorage.legacyLyrics.appendingPathComponent("\(service.digest(key)).json")
        try FileManager.default.createDirectory(at: LocalStorage.legacyLyrics, withIntermediateDirectories: true)
        let now = Date().timeIntervalSince1970
        let entry = CacheEntry(syncedLyrics: "[00:00.00]测试", plainLyrics: nil,
                               fetchedAt: now - 100, source: "fixture")
        let bytes = try JSONEncoder().encode(entry)
        try bytes.write(to: file)
        guard service.readCache(key: key)?.syncedLyrics == entry.syncedLyrics else { return false }
        let replacement = CacheEntry(syncedLyrics: "new", plainLyrics: nil, fetchedAt: now, source: "fixture")
        guard service.writeCache(replacement, key: key) else { return false }
        let original = try Data(contentsOf: file)
        return original == bytes && LyricsService().readCache(key: key)?.syncedLyrics == "new"
    }
}

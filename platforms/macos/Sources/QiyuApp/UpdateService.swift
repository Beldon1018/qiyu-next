import Foundation

struct QiyuUpdateManifest: Decodable {
    let version: String
    let url: URL
    let notes: String?
}

enum QiyuUpdateResult {
    case notConfigured
    case current
    case available(QiyuUpdateManifest)
    case failed(String)
}

enum QiyuUpdateService {
    static var feedURL: URL? {
        guard let raw = ProcessInfo.processInfo.environment["QIYU_UPDATE_FEED"],
              !raw.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
            return nil
        }
        return URL(string: raw)
    }

    static func parse(_ data: Data) -> QiyuUpdateManifest? {
        try? JSONDecoder().decode(QiyuUpdateManifest.self, from: data)
    }

    static func check(currentVersion: String, completion: @escaping (QiyuUpdateResult) -> Void) {
        guard let feedURL else {
            DispatchQueue.main.async { completion(.notConfigured) }
            return
        }
        var request = URLRequest(url: feedURL)
        request.timeoutInterval = 8
        URLSession.shared.dataTask(with: request) { data, response, error in
            if let error {
                DispatchQueue.main.async { completion(.failed(error.localizedDescription)) }
                return
            }
            guard let http = response as? HTTPURLResponse,
                  (200..<300).contains(http.statusCode),
                  let data,
                  let manifest = parse(data) else {
                DispatchQueue.main.async { completion(.failed("invalid update feed")) }
                return
            }
            guard let ordering = QiyuAppInfo.compareVersions(
                manifest.version,
                currentVersion
            ) else {
                DispatchQueue.main.async { completion(.failed("invalid version")) }
                return
            }
            DispatchQueue.main.async {
                completion(ordering > 0 ? .available(manifest) : .current)
            }
        }.resume()
    }
}

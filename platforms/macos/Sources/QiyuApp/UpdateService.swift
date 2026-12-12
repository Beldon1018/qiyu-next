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
        guard let url = URL(string: raw),
              QiyuNetworkPolicy.allows(url, purpose: .update) else {
            return nil
        }
        return url
    }

    static func parse(_ data: Data) -> QiyuUpdateManifest? {
        guard let manifest = try? JSONDecoder().decode(QiyuUpdateManifest.self, from: data),
              QiyuNetworkPolicy.allows(manifest.url, purpose: .update) else {
            return nil
        }
        return manifest
    }

    static func check(currentVersion: String, completion: @escaping (QiyuUpdateResult) -> Void) {
        guard let feedURL else {
            DispatchQueue.main.async { completion(.notConfigured) }
            return
        }
        guard var request = QiyuNetworkPolicy.request(
            url: feedURL,
            purpose: .update,
            timeout: 8
        ) else {
            DispatchQueue.main.async { completion(.failed("update URL not allowed")) }
            return
        }
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        QiyuNetworkPolicy.session.dataTask(with: request) { data, response, error in
            if let error {
                DispatchQueue.main.async { completion(.failed(error.localizedDescription)) }
                return
            }
            guard let http = response as? HTTPURLResponse,
                  (200..<300).contains(http.statusCode),
                  QiyuNetworkPolicy.allows(http.url ?? feedURL, purpose: .update),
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

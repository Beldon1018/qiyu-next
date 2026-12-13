import CQiyuFFI
import Foundation

struct QiyuUpdateManifest: Decodable {
    let version: String
    let url: URL
    let notes: String?
    let sha256: String?
    let size: UInt64?
}

private struct QiyuUpdateManifestValidation: Decodable {
    let valid: Bool
    let artifactUrl: Bool
    let sha256Required: Bool
    let errors: [String]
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
        guard validateManifest(data),
              let manifest = try? JSONDecoder().decode(QiyuUpdateManifest.self, from: data),
              QiyuNetworkPolicy.allows(manifest.url, purpose: .update) else {
            return nil
        }
        return manifest
    }

    static func smokeTest() -> Bool {
        let release = Data(#"{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/tag/v0.2.0","notes":"Release"}"#.utf8)
        let missingHash = Data(#"{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg"}"#.utf8)
        let signed = Data(#"{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg","sha256":"0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef","size":1234}"#.utf8)
        return parse(release) != nil && parse(missingHash) == nil && parse(signed) != nil
    }

    private static func validateManifest(_ data: Data) -> Bool {
        guard let raw = String(data: data, encoding: .utf8) else { return false }
        let extraHosts = QiyuNetworkPolicy.updateAllowedHosts
        let pointer = raw.withCString { manifestPointer in
            extraHosts.withCString { hostPointer in
                qiyu_update_manifest_validate_json(manifestPointer, hostPointer)
            }
        }
        guard let pointer else { return false }
        defer { qiyu_string_free(pointer) }
        let response = Data(bytes: pointer, count: strlen(pointer))
        return (try? JSONDecoder().decode(
            QiyuUpdateManifestValidation.self,
            from: response
        ))?.valid == true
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

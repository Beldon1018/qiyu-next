import CQiyuFFI
import Foundation
import Security

enum QiyuNetworkPurpose: UInt32 {
    case weather = 0
    case lyrics = 1
    case update = 2
    case mediaArtwork = 3
}

enum QiyuNetworkPolicy {
    static let session: URLSession = {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.httpCookieStorage = nil
        configuration.urlCache = nil
        configuration.requestCachePolicy = .reloadIgnoringLocalCacheData
        configuration.tlsMinimumSupportedProtocolVersion = .TLSv12
        return URLSession(
            configuration: configuration,
            delegate: QiyuNetworkRedirectBlocker(),
            delegateQueue: nil
        )
    }()

    static var updateAllowedHosts: String {
        ProcessInfo.processInfo.environment["QIYU_UPDATE_ALLOWED_HOSTS"] ?? ""
    }

    static func allows(_ url: URL, purpose: QiyuNetworkPurpose) -> Bool {
        let extraHosts = purpose == .update ? updateAllowedHosts : ""
        return url.absoluteString.withCString { urlPointer in
            extraHosts.withCString { hostPointer in
                qiyu_network_url_allowed(urlPointer, purpose.rawValue, hostPointer) != 0
            }
        }
    }

    static func request(
        url: URL,
        purpose: QiyuNetworkPurpose,
        timeout: TimeInterval
    ) -> URLRequest? {
        guard allows(url, purpose: purpose) else { return nil }
        var request = URLRequest(url: url)
        request.timeoutInterval = timeout
        request.cachePolicy = .reloadIgnoringLocalCacheData
        return request
    }

    static func smokeTest() -> Bool {
        guard let weather = URL(string: "https://api.open-meteo.com/v1/forecast"),
              let artwork = URL(string: "https://p3-sign.douyinpic.com/cover.jpg"),
              let customUpdate = URL(string: "https://updates.example.com/qiyu.json"),
              allows(weather, purpose: .weather),
              allows(artwork, purpose: .mediaArtwork),
              !allows(URL(string: "http://api.open-meteo.com/v1/forecast")!, purpose: .weather),
              !allows(URL(string: "https://api.open-meteo.com.evil.example/")!, purpose: .weather) else {
            return false
        }
        let extra = "updates.example.com"
        return customUpdate.absoluteString.withCString { urlPointer in
            extra.withCString { hostsPointer in
                qiyu_network_url_allowed(urlPointer, QiyuNetworkPurpose.update.rawValue, hostsPointer) != 0
            }
        }
    }
}

private final class QiyuNetworkRedirectBlocker: NSObject, URLSessionTaskDelegate {
    func urlSession(
        _ session: URLSession,
        task: URLSessionTask,
        willPerformHTTPRedirection response: HTTPURLResponse,
        newRequest request: URLRequest,
        completionHandler: @escaping (URLRequest?) -> Void
    ) {
        // A redirect must never bypass the shared host allowlist.
        completionHandler(nil)
    }
}

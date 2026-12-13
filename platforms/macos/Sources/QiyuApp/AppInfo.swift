import CQiyuFFI
import Foundation

enum QiyuAppInfo {
    static var version: String {
        Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "0.1.0"
    }

    static var build: String {
        Bundle.main.infoDictionary?["CFBundleVersion"] as? String ?? "1"
    }

    static var repositoryURL: URL? {
        let raw = ProcessInfo.processInfo.environment["QIYU_REPOSITORY_URL"]
            ?? "https://github.com/Beldon1018/qiyu-next"
        guard let url = URL(string: raw),
              QiyuNetworkPolicy.allows(url, purpose: .update) else {
            return nil
        }
        return url
    }

    static func compareVersions(_ left: String, _ right: String) -> Int? {
        let result = left.withCString { leftPointer in
            right.withCString { rightPointer in
                qiyu_version_compare(leftPointer, rightPointer)
            }
        }
        return result == Int32.min ? nil : Int(result)
    }
}

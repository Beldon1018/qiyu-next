import Foundation
import Security

enum MailCredentialStore {
    private static let service = "io.github.beldon1018.qiyu.next.mail"

    static func loadPassword(account: String) -> String? {
        guard !account.isEmpty else { return nil }
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne,
        ]
        var result: CFTypeRef?
        guard SecItemCopyMatching(query as CFDictionary, &result) == errSecSuccess,
              let data = result as? Data else {
            return nil
        }
        return String(data: data, encoding: .utf8)
    }

    @discardableResult
    static func savePassword(_ password: String, account: String) -> Bool {
        guard !account.isEmpty else { return false }
        let data = Data(password.utf8)
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
        ]
        let attributes: [String: Any] = [
            kSecValueData as String: data,
            kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlock,
        ]
        let updateStatus = SecItemUpdate(query as CFDictionary, attributes as CFDictionary)
        if updateStatus == errSecSuccess { return true }
        guard updateStatus == errSecItemNotFound else { return false }
        var add = query
        for (key, value) in attributes { add[key] = value }
        return SecItemAdd(add as CFDictionary, nil) == errSecSuccess
    }

    static func smokeTest() -> Bool {
        let account = "qiyu-smoke-\(UUID().uuidString)"
        defer { _ = deletePassword(account: account) }
        guard savePassword("smoke-secret", account: account),
              loadPassword(account: account) == "smoke-secret" else {
            return false
        }
        return deletePassword(account: account) && loadPassword(account: account) == nil
    }

    @discardableResult
    static func deletePassword(account: String) -> Bool {
        guard !account.isEmpty else { return false }
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
        ]
        let status = SecItemDelete(query as CFDictionary)
        return status == errSecSuccess || status == errSecItemNotFound
    }
}

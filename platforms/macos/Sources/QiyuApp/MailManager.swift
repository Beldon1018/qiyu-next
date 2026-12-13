import Foundation

struct QiyuMailAccountSettings: Codable, Equatable {
    var host: String
    var port: UInt16
    var username: String
    var mailbox: String

    static let empty = QiyuMailAccountSettings(
        host: "",
        port: 993,
        username: "",
        mailbox: "INBOX"
    )

    var isConfigured: Bool {
        !host.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty &&
            port > 0 &&
            !username.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty &&
            !mailbox.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
    }

    var credentialAccount: String {
        "\(host.trimmingCharacters(in: .whitespacesAndNewlines))|\(username.trimmingCharacters(in: .whitespacesAndNewlines))"
    }
}

enum QiyuMailState: String, Codable {
    case disabled
    case needsSetup
    case loading
    case ready
    case error
}

struct QiyuMailMessage: Codable, Equatable {
    let id: String
    let from: String
    let subject: String
    let snippet: String
    let receivedLabel: String
    let unread: Bool
    let verificationCode: String?
}

struct QiyuMailSnapshot: Codable, Equatable {
    let state: QiyuMailState
    let accountLabel: String
    let messages: [QiyuMailMessage]
    let verificationCode: String?
    let error: String?

    static let disabled = QiyuMailSnapshot(
        state: .disabled,
        accountLabel: "",
        messages: [],
        verificationCode: nil,
        error: nil
    )

    var jsonString: String? {
        guard let data = try? JSONEncoder().encode(self) else { return nil }
        return String(data: data, encoding: .utf8)
    }
}

struct QiyuMailFetchResult: Decodable {
    let accountLabel: String
    let messages: [QiyuMailMessage]
    let verificationCode: String?
}

struct QiyuMailFetchResponse: Decodable {
    let result: QiyuMailFetchResult?
    let error: String?
}

private struct QiyuMailFetchConfig: Encodable {
    let host: String
    let port: UInt16
    let username: String
    let password: String
    let oauthAccessToken: String?
    let mailbox: String
    let limit: Int
}

final class MailManager {
    private var timer: Timer?
    private var moduleEnabled = false
    private var isFetching = false
    private var generation = 0
    private var lastPublished = QiyuMailSnapshot.disabled
    private var lastNotifiedCode: String?
    private let notifiedCodeKey = "qiyu.mail.lastNotifiedCode"
    var onChange: ((QiyuMailSnapshot) -> Void)?
    var onReminder: ((String, String) -> Void)?

    init() {
        if !LocalStorage.isolated { lastNotifiedCode = UserDefaults.standard.string(forKey: notifiedCodeKey) }
    }

    var currentCode: String? {
        lastPublished.verificationCode
    }

    func start() {
        stop()
        refresh(force: true)
        let timer = Timer(timeInterval: 120, repeats: true) { [weak self] _ in
            self?.refresh(force: false)
        }
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stop() {
        timer?.invalidate()
        timer = nil
        generation += 1
        isFetching = false
    }

    func setModuleEnabled(_ enabled: Bool) {
        guard moduleEnabled != enabled else { return }
        moduleEnabled = enabled
        if enabled {
            start()
        } else {
            stop()
            publish(.disabled)
        }
    }

    func settingsDidChange() {
        lastNotifiedCode = nil
        UserDefaults.standard.removeObject(forKey: notifiedCodeKey)
        if moduleEnabled {
            refresh(force: true)
        } else {
            publish(.disabled)
        }
    }

    func refresh(force: Bool) {
        guard moduleEnabled else {
            publish(.disabled)
            return
        }
        guard force || !isFetching else { return }
        let settings = QiyuSettingsStore.mailAccount
        let password = MailCredentialStore.loadPassword(account: settings.credentialAccount) ?? ""
        let oauthToken = Self.oauthToken
        guard settings.isConfigured, !password.isEmpty || oauthToken != nil else {
            publish(QiyuMailSnapshot(
                state: .needsSetup,
                accountLabel: settings.username,
                messages: [],
                verificationCode: nil,
                error: nil
            ))
            return
        }
        let config = QiyuMailFetchConfig(
            host: settings.host.trimmingCharacters(in: .whitespacesAndNewlines),
            port: settings.port,
            username: settings.username.trimmingCharacters(in: .whitespacesAndNewlines),
            password: password,
            oauthAccessToken: oauthToken,
            mailbox: settings.mailbox.trimmingCharacters(in: .whitespacesAndNewlines),
            limit: 5
        )
        guard let data = try? JSONEncoder().encode(config),
              let configJSON = String(data: data, encoding: .utf8) else {
            publishError("Unable to encode the mail account.")
            return
        }
        isFetching = true
        generation += 1
        let requestGeneration = generation
        publish(QiyuMailSnapshot(
            state: .loading,
            accountLabel: settings.username,
            messages: lastPublished.messages,
            verificationCode: lastPublished.verificationCode,
            error: nil
        ))
        DispatchQueue.global(qos: .utility).async { [weak self] in
            let response = SceneBridge.mailFetch(configJSON: configJSON)
            DispatchQueue.main.async {
                guard let self, requestGeneration == self.generation else { return }
                self.isFetching = false
                guard let response else {
                    self.publishError("Mail bridge returned no response.")
                    return
                }
                if let error = response.error, !error.isEmpty {
                    self.publishError(error)
                    return
                }
                guard let result = response.result else {
                    self.publishError("Mail returned no result.")
                    return
                }
                let messages = result.messages
                let snapshot = QiyuMailSnapshot(
                    state: .ready,
                    accountLabel: result.accountLabel,
                    messages: messages,
                    verificationCode: result.verificationCode,
                    error: nil
                )
                self.publish(snapshot)
                if let code = result.verificationCode,
                   !code.isEmpty,
                   code != self.lastNotifiedCode {
                    self.lastNotifiedCode = code
                    UserDefaults.standard.set(code, forKey: self.notifiedCodeKey)
                    self.onReminder?(
                        L10n.text("Verification code"),
                        "\(L10n.text("Mail verification code")) \(code)"
                    )
                }
            }
        }
    }

    func testConnection(
        settings: QiyuMailAccountSettings,
        password: String,
        completion: @escaping (String?) -> Void
    ) {
        let config = QiyuMailFetchConfig(
            host: settings.host.trimmingCharacters(in: .whitespacesAndNewlines),
            port: settings.port,
            username: settings.username.trimmingCharacters(in: .whitespacesAndNewlines),
            password: password,
            oauthAccessToken: Self.oauthToken,
            mailbox: settings.mailbox.trimmingCharacters(in: .whitespacesAndNewlines),
            limit: 1
        )
        guard let data = try? JSONEncoder().encode(config),
              let configJSON = String(data: data, encoding: .utf8) else {
            completion("Unable to encode the mail account.")
            return
        }
        DispatchQueue.global(qos: .utility).async {
            let response = SceneBridge.mailFetch(configJSON: configJSON)
            DispatchQueue.main.async {
                guard let response else {
                    completion(L10n.text("Mail bridge returned no response."))
                    return
                }
                completion(response.error)
            }
        }
    }

    private static var oauthToken: String? {
        let value = ProcessInfo.processInfo.environment["QIYU_MAIL_OAUTH_TOKEN"]?
            .trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        return value.isEmpty ? nil : value
    }

    private func publishError(_ message: String) {
        publish(QiyuMailSnapshot(
            state: .error,
            accountLabel: lastPublished.accountLabel,
            messages: [],
            verificationCode: nil,
            error: message
        ))
    }

    private func publish(_ snapshot: QiyuMailSnapshot) {
        guard snapshot != lastPublished else { return }
        lastPublished = snapshot
        onChange?(snapshot)
    }
}

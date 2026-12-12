import Foundation
import UserNotifications

final class ProductivityReminderNotifier {
    private var authorizationRequested = false

    func notify(title: String, body: String) {
        guard !title.isEmpty, !body.isEmpty else { return }
        let center = UNUserNotificationCenter.current()
        center.getNotificationSettings { [weak self] settings in
            switch settings.authorizationStatus {
            case .authorized, .provisional, .ephemeral:
                Self.deliver(title: title, body: body)
            case .notDetermined:
                self?.requestAuthorization(center: center, title: title, body: body)
            default:
                break
            }
        }
    }

    private func requestAuthorization(
        center: UNUserNotificationCenter,
        title: String,
        body: String
    ) {
        guard !authorizationRequested else { return }
        authorizationRequested = true
        center.requestAuthorization(options: [.alert, .sound]) { granted, _ in
            guard granted else { return }
            Self.deliver(title: title, body: body)
        }
    }

    private static func deliver(title: String, body: String) {
        let content = UNMutableNotificationContent()
        content.title = title
        content.body = body
        content.sound = .default
        let request = UNNotificationRequest(
            identifier: UUID().uuidString,
            content: content,
            trigger: nil
        )
        UNUserNotificationCenter.current().add(request)
    }
}

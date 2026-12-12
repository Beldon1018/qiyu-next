import Foundation

struct QiyuProductivityTask: Codable, Equatable {
    let id: String
    let title: String
    let dueAtMs: Double?
    let dueLabel: String
    let completed: Bool
    let reminded: Bool
}

struct QiyuProductivityFocus: Codable, Equatable {
    let phase: String
    let remainingSeconds: UInt64
    let totalSeconds: UInt64
}

struct QiyuProductivitySnapshot: Codable, Equatable {
    let tasks: [QiyuProductivityTask]
    let focus: QiyuProductivityFocus

    var jsonString: String? {
        guard let data = try? JSONEncoder().encode(self) else { return nil }
        return String(data: data, encoding: .utf8)
    }
}

final class ProductivityManager {
    private struct Persisted: Codable {
        var tasks: [PersistedTask]
        var focusPhase: String
        var focusPausedFrom: String?
        var focusRemainingSeconds: Double
        var focusTotalSeconds: Double
        var focusEndsAt: Double?
        var waterEnabled: Bool
        var standEnabled: Bool
        var lastWaterAt: Double
        var lastStandAt: Double

        static var empty: Persisted {
            let now = Date().timeIntervalSince1970
            return Persisted(
                tasks: [],
                focusPhase: "idle",
                focusPausedFrom: nil,
                focusRemainingSeconds: 25 * 60,
                focusTotalSeconds: 25 * 60,
                focusEndsAt: nil,
                waterEnabled: false,
                standEnabled: false,
                lastWaterAt: now,
                lastStandAt: now
            )
        }
    }

    private struct PersistedTask: Codable, Equatable {
        var id: String
        var title: String
        var dueAt: Double?
        var completed: Bool
        var reminded: Bool
    }

    private let path: URL
    private var state = Persisted.empty
    private var timer: Timer?
    private var lastPublished: QiyuProductivitySnapshot?
    private var hasPublished = false
    private let workSeconds: Double
    private let breakSeconds: Double
    private let waterInterval: Double
    private let standInterval: Double
    var onChange: ((QiyuProductivitySnapshot) -> Void)?
    var onReminder: ((String, String) -> Void)?

    init(persistenceURL: URL? = nil) {
        path = persistenceURL ?? FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/Application Support/QiyuNext/productivity.json")
        let environment = ProcessInfo.processInfo.environment
        workSeconds = Self.positiveSeconds(environment["QIYU_FOCUS_WORK_SECONDS"], fallback: 25 * 60)
        breakSeconds = Self.positiveSeconds(environment["QIYU_FOCUS_BREAK_SECONDS"], fallback: 5 * 60)
        waterInterval = Self.positiveSeconds(environment["QIYU_WATER_INTERVAL_SECONDS"], fallback: 60 * 60)
        standInterval = Self.positiveSeconds(environment["QIYU_STAND_INTERVAL_SECONDS"], fallback: 45 * 60)
        load()
        state.waterEnabled = QiyuSettingsStore.waterRemindersEnabled
        state.standEnabled = QiyuSettingsStore.standRemindersEnabled
        if state.focusPhase == "idle" {
            state.focusRemainingSeconds = workSeconds
            state.focusTotalSeconds = workSeconds
        }
    }

    func start() {
        stop()
        refresh()
        let timer = Timer(timeInterval: 1.0, repeats: true) { [weak self] _ in
            self?.refresh()
        }
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stop() {
        timer?.invalidate()
        timer = nil
    }

    func settingsDidChange() {
        let now = Date().timeIntervalSince1970
        let water = QiyuSettingsStore.waterRemindersEnabled
        let stand = QiyuSettingsStore.standRemindersEnabled
        if water && !state.waterEnabled { state.lastWaterAt = now }
        if stand && !state.standEnabled { state.lastStandAt = now }
        state.waterEnabled = water
        state.standEnabled = stand
        persist()
        publish()
    }

    func addTask(title: String, dueAt: Date?) {
        let value = title.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !value.isEmpty else { return }
        let task = PersistedTask(
            id: UUID().uuidString,
            title: String(value.prefix(120)),
            dueAt: dueAt?.timeIntervalSince1970,
            completed: false,
            reminded: false
        )
        state.tasks.insert(task, at: 0)
        persist()
        publish()
    }

    func toggleTask(id: String) {
        guard let index = state.tasks.firstIndex(where: { $0.id == id }) else { return }
        state.tasks[index].completed.toggle()
        state.tasks[index].reminded = false
        persist()
        publish()
    }

    func deleteTask(id: String) {
        state.tasks.removeAll { $0.id == id }
        persist()
        publish()
    }

    func toggleFocus() {
        let now = Date()
        switch state.focusPhase {
        case "focus", "break":
            state.focusRemainingSeconds = remainingFocus(now: now)
            state.focusPausedFrom = state.focusPhase
            state.focusPhase = "paused"
            state.focusEndsAt = nil
        case "paused":
            state.focusPhase = state.focusPausedFrom ?? "focus"
            state.focusEndsAt = now.addingTimeInterval(state.focusRemainingSeconds).timeIntervalSince1970
        default:
            state.focusPhase = "focus"
            state.focusPausedFrom = nil
            state.focusTotalSeconds = workSeconds
            state.focusRemainingSeconds = workSeconds
            state.focusEndsAt = now.addingTimeInterval(workSeconds).timeIntervalSince1970
        }
        persist()
        publish()
    }

    func resetFocus() {
        state.focusPhase = "idle"
        state.focusPausedFrom = nil
        state.focusRemainingSeconds = workSeconds
        state.focusTotalSeconds = workSeconds
        state.focusEndsAt = nil
        persist()
        publish()
    }

    func refreshNow(now: Date = Date()) {
        refresh(now: now)
    }

    func currentSnapshot() -> QiyuProductivitySnapshot {
        snapshot(now: Date())
    }

    private func refresh(now: Date = Date()) {
        let current = remainingFocus(now: now)
        if state.focusEndsAt != nil && current == 0 {
            let finishedPhase = state.focusPhase
            state.focusEndsAt = nil
            if finishedPhase == "focus" {
                state.focusPhase = "break"
                state.focusPausedFrom = nil
                state.focusTotalSeconds = breakSeconds
                state.focusRemainingSeconds = breakSeconds
                state.focusEndsAt = now.addingTimeInterval(breakSeconds).timeIntervalSince1970
                onReminder?(
                    L10n.text("Focus complete"),
                    L10n.text("Take a five minute break.")
                )
            } else {
                state.focusPhase = "complete"
                state.focusPausedFrom = nil
                state.focusRemainingSeconds = 0
                state.focusTotalSeconds = 0
                onReminder?(
                    L10n.text("Break complete"),
                    L10n.text("Ready for the next focus session.")
                )
            }
            persist()
        }
        checkTaskReminders(now: now)
        checkWellness(now: now)
        publish(now: now)
    }

    private func remainingFocus(now: Date) -> Double {
        guard let endsAt = state.focusEndsAt else { return max(0, state.focusRemainingSeconds) }
        return max(0, endsAt - now.timeIntervalSince1970)
    }

    private func checkTaskReminders(now: Date) {
        for index in state.tasks.indices {
            let task = state.tasks[index]
            guard !task.completed, !task.reminded, let dueAt = task.dueAt,
                  dueAt <= now.timeIntervalSince1970 else {
                continue
            }
            state.tasks[index].reminded = true
            persist()
            onReminder?(L10n.text("Task reminder"), task.title)
        }
    }

    private func checkWellness(now: Date) {
        let current = now.timeIntervalSince1970
        if state.waterEnabled && current - state.lastWaterAt >= waterInterval {
            state.lastWaterAt = current
            persist()
            onReminder?(
                L10n.text("Water break"),
                L10n.text("Take a sip and reset your attention.")
            )
        }
        if state.standEnabled && current - state.lastStandAt >= standInterval {
            state.lastStandAt = current
            persist()
            onReminder?(
                L10n.text("Stand up"),
                L10n.text("Walk for a minute and relax your shoulders.")
            )
        }
    }

    private func publish(now: Date = Date()) {
        let snapshot = snapshot(now: now)
        guard !hasPublished || lastPublished != snapshot else { return }
        hasPublished = true
        lastPublished = snapshot
        if ProcessInfo.processInfo.environment["QIYU_PRODUCTIVITY_DEBUG"] == "1" {
            Self.appendDebug(
                "QIYU_PRODUCTIVITY tasks=\(snapshot.tasks.count) focus=\(snapshot.focus.phase) " +
                    "remaining=\(snapshot.focus.remainingSeconds)\n"
            )
        }
        onChange?(snapshot)
    }

    private func snapshot(now: Date) -> QiyuProductivitySnapshot {
        let tasks = state.tasks.map { task in
            QiyuProductivityTask(
                id: task.id,
                title: task.title,
                dueAtMs: task.dueAt.map { $0 * 1000 },
                dueLabel: dueLabel(task.dueAt),
                completed: task.completed,
                reminded: task.reminded
            )
        }
        let focus = QiyuProductivityFocus(
            phase: state.focusPhase,
            remainingSeconds: UInt64(max(0, remainingFocus(now: now)).rounded(.down)),
            totalSeconds: UInt64(max(0, state.focusTotalSeconds).rounded(.down))
        )
        return QiyuProductivitySnapshot(tasks: tasks, focus: focus)
    }

    private func dueLabel(_ dueAt: Double?) -> String {
        guard let dueAt else { return "" }
        let date = Date(timeIntervalSince1970: dueAt)
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: QiyuLocale.current == .zhCn ? "zh_CN" : "en_US")
        if Calendar.current.isDateInToday(date) {
            formatter.dateFormat = QiyuLocale.current == .zhCn ? "今天 HH:mm" : "'Today' HH:mm"
        } else if Calendar.current.isDateInTomorrow(date) {
            formatter.dateFormat = QiyuLocale.current == .zhCn ? "明天 HH:mm" : "'Tomorrow' HH:mm"
        } else {
            formatter.dateFormat = QiyuLocale.current == .zhCn ? "M月d日 HH:mm" : "MMM d HH:mm"
        }
        return formatter.string(from: date)
    }

    private func load() {
        guard let data = try? Data(contentsOf: path),
              let decoded = try? JSONDecoder().decode(Persisted.self, from: data) else {
            state = Persisted.empty
            return
        }
        state = decoded
    }

    private func persist() {
        do {
            try FileManager.default.createDirectory(
                at: path.deletingLastPathComponent(),
                withIntermediateDirectories: true
            )
            let data = try JSONEncoder().encode(state)
            try data.write(to: path, options: .atomic)
        } catch {
            // Persistence is best-effort; the live session remains usable in memory.
        }
    }

    static func smokeTest() -> Bool {
        let directory = FileManager.default.temporaryDirectory
            .appendingPathComponent("qiyu-productivity-smoke-\(UUID().uuidString)")
        let file = directory.appendingPathComponent("productivity.json")
        defer { try? FileManager.default.removeItem(at: directory) }
        let manager = ProductivityManager(persistenceURL: file)
        var reminders: [(String, String)] = []
        manager.onReminder = { reminders.append(($0, $1)) }
        manager.addTask(title: "Smoke task", dueAt: Date().addingTimeInterval(-1))
        guard manager.currentSnapshot().tasks.count == 1,
              let task = manager.currentSnapshot().tasks.first else {
            return false
        }
        manager.toggleFocus()
        guard manager.currentSnapshot().focus.phase == "focus" else { return false }
        Thread.sleep(forTimeInterval: 1.1)
        manager.refreshNow()
        let focus = manager.currentSnapshot().focus
        guard focus.phase == "break",
              reminders.contains(where: { $0.0 == L10n.text("Task reminder") }),
              FileManager.default.fileExists(atPath: file.path) else {
            return false
        }
        manager.toggleTask(id: task.id)
        guard manager.currentSnapshot().tasks.first?.completed == true else { return false }
        let restored = ProductivityManager(persistenceURL: file)
        guard restored.currentSnapshot().tasks.first?.completed == true else { return false }
        restored.stop()
        manager.deleteTask(id: task.id)
        manager.resetFocus()
        guard manager.currentSnapshot().tasks.isEmpty,
              manager.currentSnapshot().focus.phase == "idle" else {
            return false
        }
        manager.stop()
        return true
    }

    private static func positiveSeconds(_ raw: String?, fallback: Double) -> Double {
        guard let raw, let value = Double(raw), value > 0 else { return fallback }
        return value
    }

    private static func appendDebug(_ text: String) {
        let path = "/tmp/qiyu-productivity-debug.log"
        if !FileManager.default.fileExists(atPath: path) {
            FileManager.default.createFile(atPath: path, contents: nil)
        }
        guard let handle = FileHandle(forWritingAtPath: path) else { return }
        handle.seekToEndOfFile()
        handle.write(Data(text.utf8))
        try? handle.close()
    }
}

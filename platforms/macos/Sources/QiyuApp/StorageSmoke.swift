import Foundation

// Runs before AppKit startup. Never access the user's preference domain,
// pasteboard, system calendars, credentials or live media in this test.
enum StorageSmoke {
    static func run() throws -> Bool {
        guard LocalStorage.isolated else { return false }
        let root = LocalStorage.root
        let domain = "io.qiyu.fixture.\(UUID().uuidString)"
        guard let defaults = UserDefaults(suiteName: domain) else { return false }
        defer {
            defaults.removePersistentDomain(forName: domain)
            try? FileManager.default.removeItem(at: root)
        }
        defaults.set("left", forKey: "qiyu.settings.dock")
        defaults.set(true, forKey: "qiyu.settings.calendarEnabled")
        defaults.set(true, forKey: "qiyu.settings.waterReminders")
        defaults.set("测试城市", forKey: "qiyu.settings.weatherCity")
        defaults.set("excluded-fixture", forKey: "qiyu.mail.lastNotifiedCode")
        defaults.set("custom", forKey: "qiyu.theme.selected")
        let custom = QiyuThemeDefinition(name: "蓝色", colors: QiyuTokens.palette(.nord).themeHexColors)
        defaults.set(try JSONEncoder().encode(custom), forKey: "qiyu.theme.custom")
        let seed = QiyuSettingsStore.legacySettings(defaults)
        guard seed.count == 4 else { return false }
        let settings = StoredDocument("settings", fallback: QiyuSettingsStore.Settings()) { seed }
        let theme = StoredDocument("theme", fallback: QiyuThemeStore.Selection()) {
            try QiyuThemeStore.legacyTheme(defaults)
        }
        guard settings.isPersistent, settings.value.dock == "left", settings.value.calendarEnabled == true,
              settings.value.waterRemindersEnabled == true, settings.value.weatherCity == "测试城市",
              theme.value.custom == custom, QiyuThemeStore.customTheme()?.name == "蓝色",
              QiyuSettingsStore.calendarEnabled, QiyuSettingsStore.smokeTest() else { return false }

        let tasks = root.appendingPathComponent("productivity.json")
        let oldTasks = Data("""
            {"tasks":[{"id":"id1","title":"复习","completed":false,"reminded":false}],
            "focusPhase":"paused","focusPausedFrom":"focus","focusRemainingSeconds":100,
            "focusTotalSeconds":1500,"waterEnabled":true,"standEnabled":false,"lastWaterAt":1,"lastStandAt":2}
            """.utf8)
        try oldTasks.write(to: tasks)
        let manager = ProductivityManager()
        guard manager.currentSnapshot().tasks.first?.title == "复习",
              manager.currentSnapshot().focus.remainingSeconds == 100 else { return false }
        manager.deleteTask(id: "id1")
        guard ProductivityManager().currentSnapshot().tasks.isEmpty,
              try Data(contentsOf: tasks) == oldTasks else { return false }

        let file = root.appendingPathComponent("clipboard.json")
        try Data("broken".utf8).write(to: file)
        ClipboardHistoryManager().ingestForTesting("memory only")
        guard LocalStorage.hasFailures, try Data(contentsOf: file) == Data("broken".utf8) else { return false }
        let oldShelf = Data(#"{"items":[{"id":"1","text":"置顶","pinned":true,"createdAt":123}]}"#.utf8)
        try oldShelf.write(to: file)
        let shelf = ClipboardHistoryManager()
        guard !LocalStorage.hasFailures, shelf.currentSnapshot().items.first?.pinned == true else { return false }
        shelf.deleteItem(id: "1")
        guard ClipboardHistoryManager().currentSnapshot().items.isEmpty,
              try Data(contentsOf: file) == oldShelf else { return false }

        let backup = try LocalStorage.exportBackupData()
        guard var object = try JSONSerialization.jsonObject(with: backup) as? [String: Any],
              object["format"] as? String == "qiyu-next-backup",
              object["schemaVersion"] as? Int == 1,
              let documents = object["documents"] as? [String: Any],
              Set(documents.keys) == ["settings", "theme", "productivity", "clipboard"],
              let encoded = String(data: backup, encoding: .utf8),
              !encoded.contains("mailPassword"),
              !encoded.contains("verificationCode"),
              !encoded.contains("credential") else { return false }
        try LocalStorage.importBackupData(backup)
        let recoveryDirectory = root.appendingPathComponent("backups")
        let recoveryFiles = try FileManager.default.contentsOfDirectory(
            at: recoveryDirectory,
            includingPropertiesForKeys: nil
        ).filter { $0.pathExtension == "json" }
        let validRecoveryFiles = try recoveryFiles.allSatisfy { url in
            let value = try JSONSerialization.jsonObject(with: Data(contentsOf: url))
            return value is [String: Any]
        }
        guard !recoveryFiles.isEmpty, validRecoveryFiles else { return false }
        object["schemaVersion"] = 2
        let future = try JSONSerialization.data(withJSONObject: object)
        do {
            try LocalStorage.importBackupData(future)
            return false
        } catch LocalStorage.Failure.incompatible {
            // Newer backup versions must be rejected without a write.
        }

        let migrationParent = FileManager.default.temporaryDirectory
            .appendingPathComponent("qiyu-legacy-smoke-\(UUID().uuidString)")
        let migrationRoot = migrationParent.appendingPathComponent("QiyuNext")
        defer { try? FileManager.default.removeItem(at: migrationParent) }
        let legacyDirectory = migrationParent.appendingPathComponent("Jarvis")
        try FileManager.default.createDirectory(
            at: legacyDirectory,
            withIntermediateDirectories: true
        )
        let legacySettings = """
            language=zh-CN
            dock=right
            island_size=140
            skin=glass
            read_notifications=1
            calendar_auto_sync=1
            water_minutes=45
            water_start=9
            water_end=22
            sit_remind=1
            weather_city=杭州
            mail_password=excluded
            """
        try Data(legacySettings.utf8).write(
            to: legacyDirectory.appendingPathComponent("settings.txt")
        )
        let migrationPreview = try LocalStorage.previewLegacyMigration(root: migrationRoot)
        guard migrationPreview.available, migrationPreview.source == "jarvis",
              migrationPreview.settingsCount >= 8 else { return false }
        let migration = try LocalStorage.importLegacyMigration(
            source: "jarvis",
            root: migrationRoot
        )
        guard migration.imported, migration.restartRequired else { return false }
        let migrated = StoredDocument(
            "settings",
            root: migrationRoot,
            fallback: QiyuSettingsStore.Settings()
        )
        guard migrated.value.dock == "right",
              migrated.value.scale == 1.4,
              migrated.value.calendarEnabled == true,
              migrated.value.waterRemindersEnabled == true,
              migrated.value.standRemindersEnabled == true,
              migrated.value.weatherCity == "杭州",
              try LocalStorage.previewLegacyMigration(root: migrationRoot).alreadyImported else {
            return false
        }
        return try LyricsService.storageSmokeTest()
    }
}

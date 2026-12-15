using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Qiyu.Next;

static void Check(bool success, string operation)
{
    if (!success) throw new InvalidOperationException(operation);
}

var directory = Directory.CreateTempSubdirectory("qiyu-storage-");
try
{
    var root = directory.CreateSubdirectory("中文 ' fixture").FullName;
    var file = Path.Combine(root, "settings.json");
    const string legacy = """{"Dock":"bottom","Language":"simplifiedchinese","CalendarEnabled":true,"NotificationPreview":"titleonly","WeatherCity":"杭州"}""";
    File.WriteAllText(file, legacy);
    var defaults = new QiyuSettingsData("top", 1, "automatic", "adaptive", "system", false);
    StoredDocument<QiyuSettingsData> Open() => new("settings", defaults, root);
    var first = Open();
    Check(first.IsPersistent && first.Value is { Dock: "bottom", Language: "simplifiedChinese",
        CalendarEnabled: true, Scale: 1, MailPort: 993, WeatherCity: "杭州", NotificationPreview: "titleOnly" }, "import");
    var stale = Open();
    Check(first.Value is { FrameRateLimit: 60, Notch: false }, "legacy display defaults");
    var placement = new IslandPosition("DISPLAY2", true, .125, .78);
    Check(first.Save(first.Value with { Dock = "right", ModuleOrder = ["today", "tasks"], FrameRateLimit = 144,
        Notch = true, MinimalNotch = true, Placement = placement }), "save");
    Check(!stale.Save(defaults) && LocalStorage.HasFailures, "stale writer");
    Check(Open().Value is { Dock: "right", ModuleOrder: ["today", "tasks"] }, "reopen");
    Check(File.ReadAllText(file) == legacy, "preserve original");

    var shelfFile = Path.Combine(root, "clipboard.json");
    File.WriteAllText(shelfFile, "broken");
    StoredDocument<Shelf> OpenShelf() => new("clipboard", new Shelf([]), root);
    Check(!OpenShelf().Save(new Shelf([])) && File.ReadAllText(shelfFile) == "broken", "bad input");
    File.WriteAllText(shelfFile, """{"items":[{"id":"1","text":"你好","pinned":true,"createdAt":2}]}""");
    var shelf = OpenShelf();
    Check(!LocalStorage.HasFailures && shelf.Value.Items.Single().Text == "你好" && shelf.Save(new Shelf([])), "clear");
    Check(OpenShelf().Value.Items.Length == 0, "empty stays empty");

    var backup = LocalStorage.ExportBackupData(root);
    var backupText = Encoding.UTF8.GetString(backup);
    var backupNode = JsonNode.Parse(backup)!.AsObject();
    Check(backupNode["format"]?.GetValue<string>() == "qiyu-next-backup", "backup format");
    Check(backupNode["schemaVersion"]?.GetValue<int>() == 1, "backup schema");
    Check(backupNode["documents"]?.AsObject().Select(pair => pair.Key).ToHashSet()
        .SetEquals(["settings", "theme", "productivity", "clipboard"]) ?? false, "backup documents");
    Check(!backupText.Contains("mailPassword", StringComparison.Ordinal)
        && !backupText.Contains("verificationCode", StringComparison.Ordinal)
        && !backupText.Contains("credential", StringComparison.Ordinal), "backup privacy");
    var change = Open();
    Check(change.Save(change.Value with { FrameRateLimit = 0, Notch = false, MinimalNotch = false, Placement = null }), "select match display");
    Check(Open().Value is { FrameRateLimit: 0, Notch: false }, "reopen display sync");
    LocalStorage.ImportBackupData(backup, root);
    Check(Open().Value is { FrameRateLimit: 144, Notch: true }, "display preferences backup");
    Check(Open().Value is { MinimalNotch: true } restored && restored.Placement == placement, "island position restore");
    Check(Directory.GetFiles(Path.Combine(root, "backups"), "*.json").Length > 0, "recovery backup");
    backupNode["schemaVersion"] = 2;
    var future = JsonSerializer.SerializeToUtf8Bytes(backupNode);
    try
    {
        LocalStorage.ImportBackupData(future, root);
        throw new InvalidOperationException("future backup");
    }
    catch (StorageException ex) when (ex.Code == "incompatible") { }

    var migrationParent = directory.CreateSubdirectory("migration-").FullName;
    var migrationRoot = Path.Combine(migrationParent, "QiyuNext");
    var legacyDirectory = Directory.CreateDirectory(Path.Combine(migrationParent, "Jarvis")).FullName;
    File.WriteAllText(Path.Combine(legacyDirectory, "settings.txt"), """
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
        """);
    var migrationPreview = LocalStorage.PreviewLegacyMigration(migrationRoot);
    Check(migrationPreview.Available && migrationPreview.Source == "jarvis" &&
        migrationPreview.SettingsCount >= 8, "legacy preview");
    var migration = LocalStorage.ImportLegacyMigration("jarvis", migrationRoot);
    Check(migration.Imported && migration.RestartRequired, "legacy import");
    var migrated = new StoredDocument<QiyuSettingsData>(
        "settings", defaults, migrationRoot).Value;
    Check(migrated is { Dock: "right", Scale: 1.4, CalendarEnabled: true,
        WaterRemindersEnabled: true, StandRemindersEnabled: true, WeatherCity: "杭州" },
        "legacy mapping");
    Check(LocalStorage.PreviewLegacyMigration(migrationRoot).AlreadyImported,
        "legacy one time");
    Console.WriteLine("QIYU_DOTNET_STORAGE_OK");
}
finally { directory.Delete(true); }

internal sealed record Shelf(Item[] Items);
internal sealed record Item(string Id, string Text, bool Pinned, double CreatedAt);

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
    Check(first.Save(first.Value with { Dock = "right", ModuleOrder = ["today", "tasks"] }), "save");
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
    Console.WriteLine("QIYU_DOTNET_STORAGE_OK");
}
finally { directory.Delete(true); }

internal sealed record Shelf(Item[] Items);
internal sealed record Item(string Id, string Text, bool Pinned, double CreatedAt);

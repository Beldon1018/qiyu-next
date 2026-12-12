using System.IO;
using System.Text.Json;

namespace Qiyu.Next;

internal enum QiyuReduceMotionMode
{
    Automatic,
    On,
    Off
}

internal enum QiyuMascotPreference
{
    Adaptive,
    Idle,
    Happy,
    Curious,
    Sleepy,
    Alert,
    Focus
}

internal sealed record QiyuSettingsData(
    string Dock,
    double Scale,
    string ReduceMotion,
    string Mascot,
    string Language,
    bool OnboardingCompleted,
    bool NotificationEnabled = false,
    string NotificationPreview = "full",
    bool NotificationDnd = false,
    string WeatherCity = "上海",
    bool CalendarEnabled = false,
    bool WaterRemindersEnabled = false,
    bool StandRemindersEnabled = false,
    List<string>? ModuleOrder = null,
    List<string>? ModuleEnabled = null,
    string MailHost = "",
    ushort MailPort = 993,
    string MailUsername = "",
    string MailMailbox = "INBOX");

internal static class QiyuSettingsStore
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QiyuNext",
        "settings.json");

    private static QiyuSettingsData Data
    {
        get
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var loaded = JsonSerializer.Deserialize<QiyuSettingsData>(
                        File.ReadAllText(SettingsPath));
                    if (loaded is not null)
                    {
                        return loaded with
                        {
                            Dock = loaded.Dock ?? "top",
                            ReduceMotion = loaded.ReduceMotion ?? "automatic",
                            Mascot = loaded.Mascot ?? "adaptive",
                            Language = loaded.Language ?? "system",
                            NotificationPreview = loaded.NotificationPreview ?? "full",
                            WeatherCity = loaded.WeatherCity ?? "上海",
                            MailHost = loaded.MailHost ?? "",
                            MailUsername = loaded.MailUsername ?? "",
                            MailMailbox = string.IsNullOrWhiteSpace(loaded.MailMailbox)
                                ? "INBOX"
                                : loaded.MailMailbox
                        };
                    }
                }
            }
            catch
            {
                // Corrupt settings fall back to deterministic defaults.
            }
            return Defaults;
        }
    }

    private static QiyuSettingsData Defaults =>
        new("top", 1.0, "automatic", "adaptive", "system", false, false, "full", false, "上海", false, false, false,
            null, null, "", 993, "", "INBOX");

    public static string Dock
    {
        get => Data.Dock;
        set => Save(Data with { Dock = value });
    }

    public static double Scale
    {
        get => Math.Clamp(Data.Scale, 0.8, 1.4);
        set => Save(Data with { Scale = Math.Clamp(value, 0.8, 1.4) });
    }

    public static QiyuReduceMotionMode ReduceMotionMode
    {
        get => Data.ReduceMotion switch
        {
            "on" => QiyuReduceMotionMode.On,
            "off" => QiyuReduceMotionMode.Off,
            _ => QiyuReduceMotionMode.Automatic
        };
        set => Save(Data with { ReduceMotion = value.ToString().ToLowerInvariant() });
    }

    public static QiyuMascotPreference Mascot
    {
        get => Enum.TryParse<QiyuMascotPreference>(Data.Mascot, true, out var preference)
            ? preference
            : QiyuMascotPreference.Adaptive;
        set => Save(Data with { Mascot = value.ToString().ToLowerInvariant() });
    }

    public static QiyuLanguageMode Language
    {
        get => Data.Language.ToLowerInvariant() switch
        {
            "english" => QiyuLanguageMode.English,
            "simplifiedchinese" => QiyuLanguageMode.SimplifiedChinese,
            _ => QiyuLanguageMode.System
        };
        set => Save(Data with { Language = value.ToString().ToLowerInvariant() });
    }

    public static bool OnboardingCompleted
    {
        get => Data.OnboardingCompleted;
        set => Save(Data with { OnboardingCompleted = value });
    }

    public static QiyuNotificationSettings NotificationSettings
    {
        get
        {
            var data = Data;
            var preview = data.NotificationPreview.ToLowerInvariant() switch
            {
                "titleonly" => QiyuNotificationPreviewMode.TitleOnly,
                "hidden" => QiyuNotificationPreviewMode.Hidden,
                _ => QiyuNotificationPreviewMode.Full
            };
            return new QiyuNotificationSettings(
                data.NotificationEnabled,
                preview,
                data.NotificationDnd);
        }
        set => Save(Data with
        {
            NotificationEnabled = value.Enabled,
            NotificationPreview = value.PreviewMode.ToString().ToLowerInvariant(),
            NotificationDnd = value.DoNotDisturb
        });
    }

    public static string WeatherCity
    {
        get
        {
            var value = Data.WeatherCity?.Trim();
            return string.IsNullOrWhiteSpace(value) ? "上海" : value;
        }
        set => Save(Data with
        {
            WeatherCity = string.IsNullOrWhiteSpace(value) ? "上海" : value.Trim()
        });
    }

    public static bool CalendarEnabled
    {
        get => Data.CalendarEnabled;
        set => Save(Data with { CalendarEnabled = value });
    }

    public static bool WaterRemindersEnabled
    {
        get => Data.WaterRemindersEnabled;
        set => Save(Data with { WaterRemindersEnabled = value });
    }

    public static bool StandRemindersEnabled
    {
        get => Data.StandRemindersEnabled;
        set => Save(Data with { StandRemindersEnabled = value });
    }

    public static QiyuMailAccountSettings MailAccount
    {
        get
        {
            var data = Data;
            return new QiyuMailAccountSettings(
                data.MailHost ?? "",
                data.MailPort == 0 ? (ushort)993 : data.MailPort,
                data.MailUsername ?? "",
                string.IsNullOrWhiteSpace(data.MailMailbox) ? "INBOX" : data.MailMailbox);
        }
        set => Save(Data with
        {
            MailHost = value.Host,
            MailPort = value.Port,
            MailUsername = value.Username,
            MailMailbox = value.Mailbox
        });
    }

    public static QiyuModulePreferences ModulePreferences
    {
        get
        {
            var data = Data;
            QiyuModulePreferences baseValue;
            if (data.ModuleOrder is not { Count: > 0 } order)
            {
                baseValue = QiyuModulePreferences.Standard;
            }
            else
            {
                var enabled = (data.ModuleEnabled ?? new List<string>()).ToHashSet();
                var modules = new List<QiyuModulePreference>();
                foreach (var key in order)
                {
                    if (QiyuModulePreferences.ParseModule(key) is { } module)
                    {
                        modules.Add(new QiyuModulePreference(module, enabled.Contains(key)));
                    }
                }
                foreach (var module in Enum.GetValues<QiyuModule>())
                {
                    if (modules.All(item => item.Module != module))
                    {
                        modules.Add(new QiyuModulePreference(
                            module,
                            module != QiyuModule.Shelf && module != QiyuModule.Mail));
                    }
                }
                baseValue = new QiyuModulePreferences { Modules = modules }.Normalized();
            }
            return QiyuModulePreferences.EnvironmentConfiguration(baseValue);
        }
        set
        {
            var normalized = value.Normalized();
            Save(Data with
            {
                ModuleOrder = normalized.Modules.Select(item => item.Module.Key()).ToList(),
                ModuleEnabled = normalized.Modules
                    .Where(item => item.Enabled)
                    .Select(item => item.Module.Key())
                    .ToList()
            });
        }
    }

    private static void Save(QiyuSettingsData data)
    {
        var directory = Path.GetDirectoryName(SettingsPath);
        if (directory is not null) Directory.CreateDirectory(directory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(data));
    }
}

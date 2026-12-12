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
    string Mascot);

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
                    return JsonSerializer.Deserialize<QiyuSettingsData>(File.ReadAllText(SettingsPath))
                        ?? Defaults;
                }
            }
            catch
            {
                // Corrupt settings fall back to deterministic defaults.
            }
            return Defaults;
        }
    }

    private static QiyuSettingsData Defaults => new("top", 1.0, "automatic", "adaptive");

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

    private static void Save(QiyuSettingsData data)
    {
        var directory = Path.GetDirectoryName(SettingsPath);
        if (directory is not null) Directory.CreateDirectory(directory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(data));
    }
}

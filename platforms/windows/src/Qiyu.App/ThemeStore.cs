using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace Qiyu.Next;

internal enum QiyuThemeRole
{
    Surface,
    SurfaceRaised,
    Rim,
    TextPrimary,
    TextSecondary,
    Accent,
    Success,
    Warning,
    Danger
}

internal static class QiyuThemeRoles
{
    public static readonly QiyuThemeRole[] All = Enum.GetValues<QiyuThemeRole>();

    public static string Key(this QiyuThemeRole role) => role switch
    {
        QiyuThemeRole.Surface => "surface",
        QiyuThemeRole.SurfaceRaised => "surface.raised",
        QiyuThemeRole.Rim => "rim",
        QiyuThemeRole.TextPrimary => "text.primary",
        QiyuThemeRole.TextSecondary => "text.secondary",
        QiyuThemeRole.Accent => "accent",
        QiyuThemeRole.Success => "success",
        QiyuThemeRole.Warning => "warning",
        QiyuThemeRole.Danger => "danger",
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    public static string Label(this QiyuThemeRole role) => role switch
    {
        QiyuThemeRole.Surface => L10n.T("Surface"),
        QiyuThemeRole.SurfaceRaised => L10n.T("Raised Surface"),
        QiyuThemeRole.Rim => L10n.T("Rim"),
        QiyuThemeRole.TextPrimary => L10n.T("Primary Text"),
        QiyuThemeRole.TextSecondary => L10n.T("Secondary Text"),
        QiyuThemeRole.Accent => L10n.T("Accent"),
        QiyuThemeRole.Success => L10n.T("Success"),
        QiyuThemeRole.Warning => L10n.T("Warning"),
        QiyuThemeRole.Danger => L10n.T("Danger"),
        _ => role.ToString()
    };
}

internal sealed record QiyuThemeDefinition(string Name, Dictionary<string, string> Colors)
{
    public string Color(QiyuThemeRole role) => Colors.GetValueOrDefault(role.Key(), "#000000");
}

internal sealed record QiyuActiveTheme(
    string Id,
    string Name,
    QiyuPalette Palette,
    QiyuThemeDefinition? Definition,
    bool IsCustom)
{
    public QiyuThemeDefinition EditorDefinition =>
        Definition ?? new QiyuThemeDefinition(Name, Palette.ThemeHexColors());
}

internal sealed record ThemeSettings(string Selected, QiyuThemeDefinition? Custom);

internal static class ThemeStore
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QiyuNext",
        "theme.json");

    public static readonly IReadOnlyList<QiyuActiveTheme> BuiltIns =
        Enum.GetValues<QiyuTheme>().Select(theme => new QiyuActiveTheme(
            theme.ToString().ToLowerInvariant(),
            theme.ToString(),
            QiyuTokens.Palette(theme),
            null,
            false)).ToArray();

    public static QiyuActiveTheme Current { get; private set; } = LoadCurrent();

    public static QiyuActiveTheme? CustomTheme(ThemeSettings? settings = null)
    {
        settings ??= LoadSettings();
        if (settings?.Custom is not { } definition) return null;
        if (ThemeBridge.Validate(definition) is not { Valid: true }) return null;
        var palette = QiyuPaletteExtensions.FromDefinition(definition);
        return palette is null
            ? null
            : new QiyuActiveTheme("custom", definition.Name, palette, definition, true);
    }

    public static QiyuActiveTheme SelectBuiltIn(QiyuActiveTheme theme)
    {
        SaveSettings(new ThemeSettings(theme.Id, LoadSettings()?.Custom));
        Current = theme;
        return theme;
    }

    public static QiyuActiveTheme? SaveCustom(string name, Dictionary<string, string> colors)
    {
        var definition = new QiyuThemeDefinition(name, new Dictionary<string, string>(colors));
        var palette = QiyuPaletteExtensions.FromDefinition(definition);
        if (palette is null) return null;
        SaveSettings(new ThemeSettings("custom", definition));
        Current = new QiyuActiveTheme("custom", definition.Name, palette, definition, true);
        return Current;
    }

    private static QiyuActiveTheme LoadCurrent()
    {
        var requested = Environment.GetEnvironmentVariable("QIYU_THEME")?.Trim().ToLowerInvariant();
        if (requested is not null)
        {
            var forced = BuiltIns.FirstOrDefault(theme => theme.Id == requested);
            if (forced is not null) return forced;
        }
        var settings = LoadSettings();
        if (settings?.Selected == "custom" && CustomTheme(settings) is { } custom)
        {
            return custom;
        }
        return BuiltIns.FirstOrDefault(theme => theme.Id == settings?.Selected) ?? BuiltIns[0];
    }

    private static ThemeSettings? LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return null;
            return JsonSerializer.Deserialize<ThemeSettings>(File.ReadAllText(SettingsPath));
        }
        catch
        {
            return null;
        }
    }

    private static void SaveSettings(ThemeSettings settings)
    {
        var directory = Path.GetDirectoryName(SettingsPath);
        if (directory is not null) Directory.CreateDirectory(directory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings));
    }
}

internal static class QiyuPaletteExtensions
{
    public static QiyuPalette? FromDefinition(QiyuThemeDefinition definition)
    {
        var colors = QiyuThemeRoles.All
            .Select(role => QiyuColor.Parse(definition.Color(role)))
            .ToArray();
        return colors.Any(color => color is null)
            ? null
            : new QiyuPalette(colors[0]!.Value, colors[1]!.Value, colors[2]!.Value,
                colors[3]!.Value, colors[4]!.Value, colors[5]!.Value, colors[6]!.Value,
                colors[7]!.Value, colors[8]!.Value);
    }

    public static Dictionary<string, string> ThemeHexColors(this QiyuPalette palette)
    {
        return new Dictionary<string, string>
        {
            [QiyuThemeRole.Surface.Key()] = palette.Surface.ToHex(),
            [QiyuThemeRole.SurfaceRaised.Key()] = palette.SurfaceRaised.ToHex(),
            [QiyuThemeRole.Rim.Key()] = palette.Rim.ToHex(),
            [QiyuThemeRole.TextPrimary.Key()] = palette.TextPrimary.ToHex(),
            [QiyuThemeRole.TextSecondary.Key()] = palette.TextSecondary.ToHex(),
            [QiyuThemeRole.Accent.Key()] = palette.Accent.ToHex(),
            [QiyuThemeRole.Success.Key()] = palette.Success.ToHex(),
            [QiyuThemeRole.Warning.Key()] = palette.Warning.ToHex(),
            [QiyuThemeRole.Danger.Key()] = palette.Danger.ToHex()
        };
    }
}

internal static class QiyuColor
{
    public static Color? Parse(string value)
    {
        var raw = value.Trim().TrimStart('#');
        if (raw.Length != 6 || !uint.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return null;
        }
        return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    public static string ToHex(this Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}

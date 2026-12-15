using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Qiyu.Next;

internal enum IslandSkin
{
    ClassicBlack,
    Cream,
    FrostedLight,
    FrostedDark,
    FloatingCloud
}

internal enum MascotAvatar
{
    PeekingCat,
    MonoCore,
    PixelMailer
}

internal sealed record SkinVisuals(
    Color SurfaceTop,
    Color SurfaceBottom,
    Color CardFill,
    Color Border,
    Color TextPrimary,
    Color TextSecondary,
    Color Accent,
    Color AccentSoft,
    Color MascotEye,
    Color MascotBlush,
    bool IsLight);

internal static class IslandSkinCatalog
{
    public static readonly IslandSkin[] All =
    [
        IslandSkin.ClassicBlack,
        IslandSkin.Cream,
        IslandSkin.FrostedLight,
        IslandSkin.FrostedDark,
        IslandSkin.FloatingCloud
    ];

    public static readonly MascotAvatar[] AllAvatars =
    [
        MascotAvatar.PeekingCat,
        MascotAvatar.MonoCore,
        MascotAvatar.PixelMailer
    ];

    public static string DisplayName(IslandSkin skin) => skin switch
    {
        IslandSkin.ClassicBlack => L10n.T("Classic Black"),
        IslandSkin.Cream => L10n.T("Cream"),
        IslandSkin.FrostedLight => L10n.T("Frosted Light"),
        IslandSkin.FrostedDark => L10n.T("Frosted Dark"),
        IslandSkin.FloatingCloud => L10n.T("Floating Cloud"),
        _ => L10n.T("Classic Black")
    };

    public static string AvatarName(MascotAvatar avatar) => avatar switch
    {
        MascotAvatar.PeekingCat => L10n.T("Peeking Cat"),
        MascotAvatar.MonoCore => L10n.T("Mono Core"),
        MascotAvatar.PixelMailer => L10n.T("Pixel Mailer"),
        _ => L10n.T("Peeking Cat")
    };

    public static SkinVisuals Resolve(IslandSkin skin, QiyuPalette? fallbackPalette, Color? artworkPrimary = null)
    {
        var accent = artworkPrimary ?? Color.FromRgb(0xF2, 0x35, 0x5B);
        return skin switch
        {
            IslandSkin.Cream => new SkinVisuals(
                SurfaceTop: Color.FromRgb(0xFB, 0xF5, 0xEC),
                SurfaceBottom: Color.FromRgb(0xF6, 0xED, 0xDF),
                CardFill: Color.FromArgb(220, 0xEA, 0xDF, 0xCE),
                Border: Color.FromArgb(120, 0xD2, 0xC4, 0xB0),
                TextPrimary: Color.FromRgb(0x1E, 0x1A, 0x16),
                TextSecondary: Color.FromRgb(0x73, 0x67, 0x5A),
                Accent: Color.FromRgb(0xE8, 0x3B, 0x52),
                AccentSoft: Color.FromArgb(34, 0xE8, 0x3B, 0x52),
                MascotEye: Color.FromRgb(0x23, 0x1E, 0x19),
                MascotBlush: Color.FromArgb(120, 0xF0, 0x8A, 0x7A),
                IsLight: true),

            IslandSkin.FrostedLight => new SkinVisuals(
                SurfaceTop: Color.FromArgb(232, 0xFA, 0xFC, 0xFF),
                SurfaceBottom: Color.FromArgb(220, 0xEC, 0xF2, 0xF9),
                CardFill: Color.FromArgb(150, 0xFF, 0xFF, 0xFF),
                Border: Color.FromArgb(160, 0xFF, 0xFF, 0xFF),
                TextPrimary: Color.FromRgb(0x16, 0x1B, 0x24),
                TextSecondary: Color.FromRgb(0x55, 0x62, 0x74),
                Accent: Color.FromRgb(0xE8, 0x3B, 0x52),
                AccentSoft: Color.FromArgb(32, 0xE8, 0x3B, 0x52),
                MascotEye: Color.FromRgb(0x18, 0x20, 0x2C),
                MascotBlush: Color.FromArgb(115, 0xF2, 0x88, 0x98),
                IsLight: true),

            IslandSkin.FrostedDark => new SkinVisuals(
                SurfaceTop: Color.FromArgb(228, 0x22, 0x25, 0x2E),
                SurfaceBottom: Color.FromArgb(234, 0x14, 0x17, 0x1E),
                CardFill: Color.FromArgb(95, 0x38, 0x3F, 0x4E),
                Border: Color.FromArgb(58, 0xFF, 0xFF, 0xFF),
                TextPrimary: Color.FromRgb(0xF8, 0xFA, 0xFC),
                TextSecondary: Color.FromRgb(0x9E, 0xA8, 0xB8),
                Accent: Color.FromRgb(0xF2, 0x35, 0x5B),
                AccentSoft: Color.FromArgb(44, 0xF2, 0x35, 0x5B),
                MascotEye: Color.FromRgb(0xFF, 0xFF, 0xFF),
                MascotBlush: Color.FromArgb(120, 0xFF, 0x8A, 0x9E),
                IsLight: false),

            IslandSkin.FloatingCloud => new SkinVisuals(
                SurfaceTop: Color.FromArgb(242, 0x12, 0x13, 0x18),
                SurfaceBottom: Color.FromArgb(248, 0x08, 0x09, 0x0D),
                CardFill: Color.FromArgb(28, 0xFF, 0xFF, 0xFF),
                Border: Color.FromArgb(65, accent.R, accent.G, accent.B),
                TextPrimary: Color.FromRgb(0xFF, 0xFF, 0xFF),
                TextSecondary: Color.FromRgb(0xB4, 0xBC, 0xCA),
                Accent: accent,
                AccentSoft: Color.FromArgb(48, accent.R, accent.G, accent.B),
                MascotEye: Color.FromRgb(0xFF, 0xFF, 0xFF),
                MascotBlush: Color.FromArgb(130, accent.R, accent.G, accent.B),
                IsLight: false),

            // Pure obsidian black matching jarvis-desktop / Qiyu screenshots
            _ => new SkinVisuals(
                SurfaceTop: Color.FromRgb(0x00, 0x00, 0x00),
                SurfaceBottom: Color.FromRgb(0x00, 0x00, 0x00),
                CardFill: Color.FromRgb(0x1C, 0x1C, 0x1F),
                Border: Color.FromArgb(32, 0xFF, 0xFF, 0xFF),
                TextPrimary: Color.FromRgb(0xFF, 0xFF, 0xFF),
                TextSecondary: Color.FromRgb(0x8E, 0x8E, 0x93),
                Accent: Color.FromRgb(0xF2, 0x2F, 0x58),
                AccentSoft: Color.FromArgb(48, 0xF2, 0x2F, 0x58),
                MascotEye: Color.FromRgb(0xFF, 0xFF, 0xFF),
                MascotBlush: Color.FromArgb(128, 0xFF, 0x7A, 0x90),
                IsLight: false)
        };
    }

    public static (Color Primary, Color Secondary) ExtractArtworkColors(ImageSource? source)
    {
        var defaultPrimary = Color.FromRgb(0xD9, 0x46, 0xEF);
        var defaultSecondary = Color.FromRgb(0x63, 0x66, 0xF1);
        if (source is not BitmapSource bitmap) return (defaultPrimary, defaultSecondary);
        try
        {
            var small = new TransformedBitmap(bitmap, new ScaleTransform(
                12.0 / Math.Max(1, bitmap.PixelWidth),
                12.0 / Math.Max(1, bitmap.PixelHeight)));
            var formatted = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
            var w = formatted.PixelWidth;
            var h = formatted.PixelHeight;
            var pixels = new byte[w * h * 4];
            formatted.CopyPixels(pixels, w * 4, 0);
            double r1 = 0, g1 = 0, b1 = 0, w1 = 0;
            double r2 = 0, g2 = 0, b2 = 0, w2 = 0;
            for (var i = 0; i < pixels.Length; i += 4)
            {
                var b = pixels[i];
                var g = pixels[i + 1];
                var r = pixels[i + 2];
                var a = pixels[i + 3];
                if (a < 128) continue;
                var max = Math.Max(r, Math.Max(g, b));
                var min = Math.Min(r, Math.Min(g, b));
                var sat = max == 0 ? 0.0 : (max - min) / (double)max;
                var weight = 0.25 + sat * 1.75;
                if (i < pixels.Length / 2)
                {
                    r1 += r * weight; g1 += g * weight; b1 += b * weight; w1 += weight;
                }
                else
                {
                    r2 += r * weight; g2 += g * weight; b2 += b * weight; w2 += weight;
                }
            }
            if (w1 <= 0) return (defaultPrimary, defaultSecondary);
            var c1 = Brighten(Color.FromRgb((byte)(r1 / w1), (byte)(g1 / w1), (byte)(b1 / w1)));
            var c2 = w2 > 0
                ? Brighten(Color.FromRgb((byte)(r2 / w2), (byte)(g2 / w2), (byte)(b2 / w2)))
                : defaultSecondary;
            return (c1, c2);
        }
        catch
        {
            return (defaultPrimary, defaultSecondary);
        }
    }

    private static Color Brighten(Color c)
    {
        var max = Math.Max(c.R, Math.Max(c.G, c.B));
        if (max >= 160) return c;
        var boost = max < 30 ? 140.0 / 30.0 : 185.0 / max;
        return Color.FromRgb(
            (byte)Math.Clamp(c.R * boost, 60, 245),
            (byte)Math.Clamp(c.G * boost, 60, 245),
            (byte)Math.Clamp(c.B * boost, 60, 245));
    }
}

internal sealed record IslandUiPrefs(
    string Skin = "ClassicBlack",
    bool IslandLyrics = true,
    bool HideFromCapture = false,
    string Avatar = "PeekingCat");

internal static class IslandUiPrefsStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QiyuNext",
        "island-ui-prefs.json");

    private static IslandUiPrefs? _cached;

    private static IslandUiPrefs Current
    {
        get
        {
            if (_cached != null) return _cached;
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = JsonSerializer.Deserialize<IslandUiPrefs>(File.ReadAllText(FilePath));
                    if (loaded != null)
                    {
                        _cached = loaded;
                        return loaded;
                    }
                }
            }
            catch
            {
            }
            _cached = new IslandUiPrefs();
            return _cached;
        }
    }

    public static IslandSkin Skin
    {
        get => Enum.TryParse<IslandSkin>(Current.Skin, true, out var skin) ? skin : IslandSkin.ClassicBlack;
        set => Save(Current with { Skin = value.ToString() });
    }

    public static MascotAvatar Avatar
    {
        get => Enum.TryParse<MascotAvatar>(Current.Avatar, true, out var avatar) ? avatar : MascotAvatar.PeekingCat;
        set => Save(Current with { Avatar = value.ToString() });
    }

    public static bool IslandLyrics
    {
        get => Current.IslandLyrics;
        set => Save(Current with { IslandLyrics = value });
    }

    public static bool HideFromCapture
    {
        get => Current.HideFromCapture;
        set => Save(Current with { HideFromCapture = value });
    }

    private static void Save(IslandUiPrefs prefs)
    {
        _cached = prefs;
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(prefs));
        }
        catch
        {
        }
    }
}

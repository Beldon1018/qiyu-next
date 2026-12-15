using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Qiyu.Next;

// Sprite-based living pet engine. Each sheet is 144x1440 = 10 vertical frames.
// Frames come from the hand-drawn pet art (MIT, originally from xiaotang-daozai,
// maintained in the owner's jarvis-desktop repository).
internal static class LivingMascot
{
    private const int FrameSize = 144;
    private const int FrameCount = 10;

    private static readonly Dictionary<string, CroppedBitmap[]> Cache = new(StringComparer.Ordinal);

    private static string SheetFor(QiyuMascotExpression mood, bool hovered, bool playing, bool notification)
    {
        if (notification) return "09-scan";
        if (playing) return mood == QiyuMascotExpression.Focus ? "01-smug" : "03-delighted";
        return mood switch
        {
            QiyuMascotExpression.Happy => "07-giggle",
            QiyuMascotExpression.Curious => hovered ? "08-shy-peek" : "04-side-glance",
            QiyuMascotExpression.Sleepy => "00-wink",
            QiyuMascotExpression.Alert => "09-scan",
            QiyuMascotExpression.Focus => "01-smug",
            _ => hovered ? "02-blush" : "10-peek"
        };
    }

    private static CroppedBitmap[] Load(string name)
    {
        if (Cache.TryGetValue(name, out var cached)) return cached;
        BitmapImage sheet = new();
        try
        {
            sheet.BeginInit();
            sheet.CacheOption = BitmapCacheOption.OnLoad;
            sheet.UriSource = new Uri($"pack://application:,,,/Assets/Pet/{name}.png", UriKind.Absolute);
            sheet.EndInit();
            sheet.Freeze();
        }
        catch
        {
            Cache[name] = Array.Empty<CroppedBitmap>();
            return Array.Empty<CroppedBitmap>();
        }

        var frames = new CroppedBitmap[FrameCount];
        for (var i = 0; i < FrameCount; i++)
        {
            var frame = new CroppedBitmap(sheet, new Int32Rect(0, i * FrameSize, FrameSize, FrameSize));
            frame.Freeze();
            frames[i] = frame;
        }
        Cache[name] = frames;
        return frames;
    }

    public static void Draw(
        DrawingContext dc,
        Rect bounds,
        QiyuMascotExpression mood,
        SkinVisuals visuals,
        double seconds,
        bool hovered = false,
        bool playingMusic = false,
        bool reduceMotion = false,
        bool notification = false,
        MascotAvatar? avatarOverride = null)
    {
        _ = visuals;
        _ = avatarOverride;
        var frames = Load(SheetFor(mood, hovered, playingMusic, notification));
        if (frames.Length == 0) return;
        var frame = reduceMotion ? 0 : (int)(Math.Max(0, seconds) * 9) % FrameCount;
        dc.DrawImage(frames[frame], bounds);
    }

    public static DrawingImage PreviewImage(QiyuMascotExpression mood, SkinVisuals visuals, MascotAvatar? avatar = null)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 24, 24));
            var frames = Load(SheetFor(mood, false, false, false));
            if (frames.Length > 0) dc.DrawImage(frames[0], new Rect(-3, -3, 30, 30));
        }
        var img = new DrawingImage(group);
        img.Freeze();
        return img;
    }
}

using System.Windows;
using System.Windows.Media;

namespace Qiyu.Next;

internal static class QiyuFonts
{
    public static FontFamily Family { get; } = new(
        new Uri("pack://application:,,,/"),
        "./Assets/Fonts/#Inter");

    public static Typeface Semibold { get; } = new(
        Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public static Typeface Typeface { get; } = new(
        Family,
        FontStyles.Normal,
        FontWeights.Normal,
        FontStretches.Normal);
}

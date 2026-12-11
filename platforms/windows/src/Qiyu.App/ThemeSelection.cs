namespace Qiyu.Next;

internal static class ThemeSelection
{
    public static QiyuTheme Value
    {
        get
        {
            var value = Environment.GetEnvironmentVariable("QIYU_THEME")?.Trim().ToLowerInvariant();
            return value switch
            {
                "paper" => QiyuTheme.Paper,
                "nord" => QiyuTheme.Nord,
                "solar" => QiyuTheme.Solar,
                _ => QiyuTheme.Graphite
            };
        }
    }
}

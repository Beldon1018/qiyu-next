namespace Qiyu.Next;

internal static class DockSelection
{
    public static uint Value
    {
        get
        {
            var value = Environment.GetEnvironmentVariable("QIYU_DOCK")?.Trim().ToLowerInvariant();
            return value switch
            {
                "bottom" or "1" => 1,
                "left" or "2" => 2,
                "right" or "3" => 3,
                _ => 0
            };
        }
    }
}

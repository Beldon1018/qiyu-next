namespace Qiyu.Next;

internal enum QiyuMascotExpression : uint
{
    Idle = 0,
    Happy = 1,
    Curious = 2,
    Sleepy = 3,
    Alert = 4,
    Focus = 5
}

internal static class MascotSelection
{
    public static readonly QiyuMascotExpression? ExplicitValue = Parse(
        Environment.GetEnvironmentVariable("QIYU_MASCOT"));

    public static QiyuMascotExpression Value => ExplicitValue ?? QiyuMascotExpression.Idle;

    private static QiyuMascotExpression? Parse(string? raw)
    {
        return raw?.Trim().ToLowerInvariant() switch
        {
            "idle" => QiyuMascotExpression.Idle,
            "happy" => QiyuMascotExpression.Happy,
            "curious" => QiyuMascotExpression.Curious,
            "sleepy" => QiyuMascotExpression.Sleepy,
            "alert" => QiyuMascotExpression.Alert,
            "focus" => QiyuMascotExpression.Focus,
            _ => null
        };
    }
}

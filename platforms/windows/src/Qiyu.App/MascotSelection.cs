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
    public static readonly bool EnvironmentPinned =
        Environment.GetEnvironmentVariable("QIYU_MASCOT") is not null;

    public static readonly QiyuMascotExpression? ExplicitValue = Parse(
        Environment.GetEnvironmentVariable("QIYU_MASCOT"));

    public static QiyuMascotExpression? PreferredValue => ExpressionFor(QiyuSettingsStore.Mascot);

    public static QiyuMascotExpression? ExpressionFor(QiyuMascotPreference preference) => preference switch
    {
        QiyuMascotPreference.Idle => QiyuMascotExpression.Idle,
        QiyuMascotPreference.Happy => QiyuMascotExpression.Happy,
        QiyuMascotPreference.Curious => QiyuMascotExpression.Curious,
        QiyuMascotPreference.Sleepy => QiyuMascotExpression.Sleepy,
        QiyuMascotPreference.Alert => QiyuMascotExpression.Alert,
        QiyuMascotPreference.Focus => QiyuMascotExpression.Focus,
        _ => null
    };

    public static bool IsPinned => EnvironmentPinned || PreferredValue is not null;

    public static QiyuMascotExpression Value => ExplicitValue ?? PreferredValue ?? QiyuMascotExpression.Idle;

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

namespace Qiyu.Next;

internal static class QiyuScale
{
    public static double Value
    {
        get
        {
            var raw = Environment.GetEnvironmentVariable("QIYU_SCALE");
            var parsed = double.TryParse(raw, out var value) ? value : QiyuSettingsStore.Scale;
            return Math.Clamp(parsed, 0.8, 1.4);
        }
    }
}

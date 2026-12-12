using System.Runtime.InteropServices;

namespace Qiyu.Next;

internal static class MotionBridge
{
    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern float qiyu_motion_value(
        float start,
        float target,
        double elapsedMs,
        double durationMs,
        uint easing,
        float springStiffness,
        uint reduceMotion);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern double qiyu_motion_retarget_duration(
        double baseDurationMs,
        double minimumDurationMs,
        float current,
        float target);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl, EntryPoint = "qiyu_music_bar_height")]
    public static extern float BarHeight(uint index, double seconds);

    public static double Value(
        double start,
        double target,
        DateTime startedAt,
        double durationMs,
        uint easing,
        bool reduceMotion)
    {
        var elapsedMs = (DateTime.UtcNow - startedAt).TotalMilliseconds;
        return qiyu_motion_value(
            (float)start,
            (float)target,
            elapsedMs,
            durationMs,
            easing,
            (float)QiyuTokens.SpringStiffness,
            reduceMotion ? 1u : 0u);
    }

    public static double RetargetDuration(double baseMs, double current, double target)
    {
        return qiyu_motion_retarget_duration(
            baseMs,
            QiyuTokens.MinimumInterruptMs,
            (float)current,
            (float)target);
    }
}

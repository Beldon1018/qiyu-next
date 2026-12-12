using System.Windows;

namespace Qiyu.Next;

internal static class MotionPreferences
{
    public static bool ReduceMotion
    {
        get
        {
            var raw = Environment.GetEnvironmentVariable("QIYU_REDUCE_MOTION");
            if (raw is not null)
            {
                switch (raw.Trim().ToLowerInvariant())
                {
                    case "1":
                    case "true":
                    case "yes":
                    case "on":
                        return true;
                    case "0":
                    case "false":
                    case "no":
                    case "off":
                        return false;
                }
            }
            switch (QiyuSettingsStore.ReduceMotionMode)
            {
                case QiyuReduceMotionMode.On:
                    return true;
                case QiyuReduceMotionMode.Off:
                    return false;
            }
            return !SystemParameters.ClientAreaAnimation;
        }
    }
}

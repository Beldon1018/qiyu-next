using System;

namespace Qiyu.Next;

// Edge offsets are fractions of the safe travel of the expanded page. Free positions
// are fractions of the whole work area. Neither depends on the virtual desktop origin.
internal static class IslandPlacement
{
    public static double EdgeShift(double fraction, double extent, double expanded) =>
        (Math.Clamp(fraction, 0, 1) - .5) * Math.Max(0, extent - expanded);

    public static double EdgeFraction(double center, double extent, double expanded) =>
        extent <= expanded ? .5 : Math.Clamp((center - expanded / 2) / (extent - expanded), 0, 1);

    public static uint? Snap(double x, double y, double width, double height, double scale)
    {
        var shortest = 32 * scale;
        uint? edge = null;
        void Consider(double distance, uint candidate)
        {
            if (Math.Abs(distance) > shortest) return;
            shortest = Math.Abs(distance);
            edge = candidate;
        }
        Consider(y, 0);
        Consider(height - y, 1);
        Consider(x, 2);
        Consider(width - x, 3);
        return edge;
    }
}

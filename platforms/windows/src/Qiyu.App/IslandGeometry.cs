using System.Windows;
using System.Windows.Media;

namespace Qiyu.Next;

internal static class IslandGeometry
{
    public static Geometry BuildOutline(Rect rect, double cornerRadius, uint? attachedEdge, double earRadius = 11)
    {
        if (attachedEdge is null)
        {
            var r = Math.Min(cornerRadius, Math.Min(rect.Width, rect.Height) / 2);
            var capsule = new RectangleGeometry(rect, r, r);
            capsule.Freeze();
            return capsule;
        }

        var edge = attachedEdge.Value;
        var horizontal = edge < 2;
        var width = horizontal ? rect.Width : rect.Height;
        var height = horizontal ? rect.Height : rect.Width;
        var rBottom = Math.Clamp(cornerRadius, 6, Math.Min(width / 2 - 1, height - 1));
        var ear = Math.Clamp(earRadius, 0, Math.Min(height * 0.48, 16));

        Point P(double u, double v) => edge switch
        {
            1 => new Point(rect.Left + u, rect.Bottom - v),
            2 => new Point(rect.Left + v, rect.Top + u),
            3 => new Point(rect.Right - v, rect.Top + u),
            _ => new Point(rect.Left + u, rect.Top + v)
        };

        var geo = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(P(-ear, 0), true, true);
            ctx.LineTo(P(width + ear, 0), true, false);
            if (ear > 0.5)
            {
                ctx.QuadraticBezierTo(P(width, 0), P(width, ear), true, false);
            }
            ctx.LineTo(P(width, height - rBottom), true, false);
            ctx.QuadraticBezierTo(P(width, height), P(width - rBottom, height), true, false);
            ctx.LineTo(P(rBottom, height), true, false);
            ctx.QuadraticBezierTo(P(0, height), P(0, height - rBottom), true, false);
            ctx.LineTo(P(0, ear), true, false);
            if (ear > 0.5)
            {
                ctx.QuadraticBezierTo(P(0, 0), P(-ear, 0), true, false);
            }
        }
        geo.Freeze();
        return geo;
    }

    public static void DrawSurface(
        DrawingContext dc,
        Geometry outline,
        Rect rect,
        IslandSkin skin,
        SkinVisuals visuals,
        bool attached,
        Color cloudPrimary,
        Color cloudSecondary,
        Point pointerUv)
    {
        // Clean, crisp surface fill — ZERO artificial offset shadow or muddy halo.
        var fill = new LinearGradientBrush(visuals.SurfaceTop, visuals.SurfaceBottom, 90);
        fill.Freeze();
        dc.DrawGeometry(fill, null, outline);

        // Skin-specific atmospheric layers strictly clipped inside the island outline.
        dc.PushClip(outline);
        if (skin == IslandSkin.FloatingCloud)
        {
            // Daozai FloatingCloud: album-tinted ambient halo that gently follows the cursor!
            var ux = Math.Clamp(pointerUv.X, 0.15, 0.85);
            var uy = Math.Clamp(pointerUv.Y, 0.15, 0.85);
            var blob1 = new RadialGradientBrush(
                Color.FromArgb(148, cloudPrimary.R, cloudPrimary.G, cloudPrimary.B),
                Color.FromArgb(0, cloudPrimary.R, cloudPrimary.G, cloudPrimary.B))
            {
                Center = new Point(ux, uy),
                GradientOrigin = new Point(ux, uy),
                RadiusX = 0.62,
                RadiusY = 0.78
            };
            blob1.Freeze();
            dc.DrawRectangle(blob1, null, rect);

            var blob2 = new RadialGradientBrush(
                Color.FromArgb(112, cloudSecondary.R, cloudSecondary.G, cloudSecondary.B),
                Color.FromArgb(0, cloudSecondary.R, cloudSecondary.G, cloudSecondary.B))
            {
                Center = new Point(1.0 - ux * 0.6, 1.0 - uy * 0.5),
                GradientOrigin = new Point(1.0 - ux * 0.6, 1.0 - uy * 0.5),
                RadiusX = 0.56,
                RadiusY = 0.72
            };
            blob2.Freeze();
            dc.DrawRectangle(blob2, null, rect);
        }
        else if (skin is IslandSkin.FrostedLight or IslandSkin.FrostedDark)
        {
            var sheen = new LinearGradientBrush(
                Color.FromArgb(visuals.IsLight ? (byte)85 : (byte)28, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255),
                90);
            sheen.Freeze();
            dc.DrawRectangle(sheen, null, new Rect(rect.X, rect.Y, rect.Width, rect.Height * 0.40));
        }

        // Subtle inner rim ONLY for light/frosted/floating surfaces (never a harsh seam on attached ClassicBlack notch!).
        if (!attached || skin != IslandSkin.ClassicBlack)
        {
            var rimColor = visuals.Border;
            if (attached) rimColor.A = (byte)(rimColor.A * 0.45);
            var rimPen = new Pen(new SolidColorBrush(rimColor), 1.0);
            rimPen.Freeze();
            dc.DrawGeometry(null, rimPen, outline);
        }

        dc.Pop();
    }
}

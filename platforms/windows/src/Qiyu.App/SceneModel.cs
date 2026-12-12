namespace Qiyu.Next;

internal sealed record QiyuScene(
    double Width,
    double Height,
    string Mode,
    List<QiyuElement> Elements);

internal sealed record QiyuElement(
    string Id,
    string Kind,
    string Role,
    double X,
    double Y,
    double Width,
    double Height,
    double Radius,
    double Opacity,
    double StrokeWidth,
    string? Text,
    double FontSize,
    string Align,
    List<double[]>? Points = null,
    bool Closed = false,
    bool Shadow = false,
    string? ImageRef = null,
    bool Semibold = false,
    uint? MusicBar = null);

internal sealed record QiyuRect(double X, double Y, double Width, double Height);

internal sealed record QiyuOffset(double X, double Y);

internal sealed record QiyuGlance(
    string Time, string Date, string Title, bool Playing, bool Artwork, string Focus, string Temperature);

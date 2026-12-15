using Qiyu.Next;

static void Check(bool condition, string test)
{
    if (!condition) throw new InvalidOperationException(test);
}

foreach (var hz in new[] { 60, 120, 144, 165, 240 })
foreach (var limit in new[] { 0, 15, 24, 30, 45, 60, 90, 120, 144, 165, 240 })
{
    var clock = new FramePacer();
    var produced = 0;
    for (var i = 0; i < hz * 10; i++)
    {
        var time = TimeSpan.FromSeconds((double)i / hz);
        if (clock.Accept(time, limit)) produced++;
        Check(!clock.Accept(time, limit), "duplicate frame");
    }
    var expected = (limit == 0 ? hz : Math.Min(hz, limit)) * 10;
    Check(Math.Abs(produced - expected) <= 1, $"{hz} Hz / {limit} FPS: {produced} instead of {expected}");
    clock.Reset();
    Check(clock.Accept(TimeSpan.Zero, 15), "resume");
    Check(clock.Accept(TimeSpan.FromMilliseconds(6), 120), "live rate switch");
    Check(clock.Accept(TimeSpan.FromSeconds(10), 120), "after sleep");
}

var spring = new IslandSpring();
spring.Begin(0, 1, 260, false);
var middle = spring.At(65, out var done);
var speed = spring.Velocity;
Check(!done && middle is > 0 and < 1 && speed > 0, "expand");
spring.Begin(middle, 0, 170, true);
Check(Math.Abs(spring.At(0, out _) - middle) < 1e-6 && Math.Abs(spring.Velocity - speed) < 1e-6, "reversal");
Check(spring.At(170, out done) == 0 && done && spring.Velocity == 0, "settle");
Console.WriteLine("QIYU_FRAME_PACING_OK");

foreach (var extent in new[] { 900, 1080, 1920, 3840 })
foreach (var scale in new[] { .8, 1, 1.2, 1.4 })
foreach (var offset in new[] { 0, .13, .5, .87, 1 })
{
    var width = 416 * scale;
    var center = extent / 2d + IslandPlacement.EdgeShift(offset, extent, width);
    Check(center >= width / 2 - 1e-6 && center <= extent - width / 2 + 1e-6, "expanded bounds");
    Check(Math.Abs(IslandPlacement.EdgeFraction(center, extent, width) - offset) < 1e-6, "placement round trip");
}
Check(IslandPlacement.Snap(540, 8, 1920, 1080, 1) == 0, "snap top");
Check(IslandPlacement.Snap(1500, 1078, 1920, 1080, 1) == 1, "snap bottom");
Check(IslandPlacement.Snap(10, 900, 1920, 1080, 1) == 2, "snap left");
Check(IslandPlacement.Snap(1900, 300, 1920, 1080, 1) == 3, "snap right");
Check(IslandPlacement.Snap(100, 100, 1920, 1080, 1) == null, "free placement");
Console.WriteLine("QIYU_PLACEMENT_OK");

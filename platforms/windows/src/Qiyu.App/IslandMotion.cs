using System;

namespace Qiyu.Next;

// A fixed cadence on the compositor timeline avoids rounding 60 FPS down to 48 on 144 Hz.
internal sealed class FramePacer
{
    private long? _last;
    private long _origin;
    private long _slot;
    private int _rate;

    internal void Reset() => _last = null;

    internal bool Accept(TimeSpan timestamp, int fps)
    {
        var now = timestamp.Ticks;
        if (_last == now) return false;
        if (!_last.HasValue || now < _last || _rate != fps || now - _last > TimeSpan.TicksPerSecond)
        {
            _origin = now;
            _rate = fps;
            _slot = -1;
        }
        _last = now;
        if (fps == 0) return true;
        // WPF can report integer millisecond frame timestamps. Allow half a millisecond of jitter.
        var slot = (now - _origin + TimeSpan.TicksPerMillisecond / 2) * fps / TimeSpan.TicksPerSecond;
        if (slot == _slot) return false;
        _slot = slot;
        return true;
    }
}

// Closed-form critically damped travel. Retargeting keeps the instantaneous velocity.
internal sealed class IslandSpring
{
    private double _start, _initialVelocity, _duration, _target;
    internal double Velocity { get; private set; }

    internal void Begin(double start, double target, double durationMs, bool reversing)
    {
        _start = start;
        _target = target;
        _initialVelocity = reversing ? Velocity : 0;
        _duration = durationMs;
    }

    internal double At(double elapsedMs, out bool finished)
    {
        finished = elapsedMs >= _duration;
        if (finished)
        {
            Velocity = 0;
            return _target;
        }
        var frequency = 8.5 / _duration;
        var offset = _start - _target;
        var slope = _initialVelocity + frequency * offset;
        var displacement = offset + slope * elapsedMs;
        var decay = Math.Exp(-frequency * elapsedMs);
        Velocity = (slope - frequency * displacement) * decay;
        return Math.Clamp(_target + displacement * decay, 0, 1);
    }
}

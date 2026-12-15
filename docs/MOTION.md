# Shared Motion Contract

## Source of truth

`design/tokens.json` owns the shared motion defaults:

- hover intent delay
- expand and collapse durations
- module-switch duration
- frame cadence
- minimum interrupted-transition duration
- easing identifiers
- critically damped spring stiffness

The generated Swift and C# token files expose those values. Windows applies a
local frame limit and a velocity-preserving spring to the expanding outline.

## Curves

`qiyu-core/src/motion.rs` implements the canonical curves:

- `linear`
- `standard` cubic Bézier `(0.4, 0, 0.2, 1)`
- `emphasized` cubic Bézier `(0.2, 0, 0, 1)`
- critically damped spring

The macOS shell and Windows module and activity transitions sample `qiyu_motion_value` through the C ABI with
the current value, target, elapsed time, duration, curve, spring stiffness, and
reduced-motion flag.

On Windows, **Settings → Motion & FPS** selects either the WPF display cadence
(`frameRateLimit = 0`) or a manual 15–240 FPS animation ceiling (default 60).
Frame slots are measured against the compositor timeline, not rounded to a
whole number of refresh cycles. Size transitions carry velocity across reversals
and resolve in elapsed time even when display frames are skipped. The slider
applies during dragging and persists on release. Hidden or static islands do
not keep a rendering subscription. A seek gesture coalesces pointer updates
until the next frame, while release always uses the latest pointer position.

## Hover and interruptions

- Pointing at the collapsed island starts the expand transition only after the
  shared hover-intent delay.
- A press cancels hover intent. Moving more than four logical points starts a
  drag. A release below the threshold activates the click. Seeking has its own
  gesture and never starts a window drag.
- Dragging freezes the compact activity, cover and waveform. New data is applied
  on release. Hover resumes once the pointer leaves and re-enters the island.
  A click can still open the island immediately.
- Reversing an in-flight transition starts from the current rendered value; it
  never snaps to either endpoint.
- Interrupted duration is proportional to the remaining distance and never
  shorter than the shared minimum.

## Compact activity and transitions

`glance.rs` selects one activity in priority order. A visible notification wins,
followed by a brief headphone connection notice, focus or break, playback and
finally the idle date. The capsule stays the same size. Activity changes and
song changes use a 180 ms crossfade. Countdown ticks keep the same scene type.

The compact and expanded content use separate opacity ranges inside a single
animated outline. The clock changes at minute boundaries. While a song is
playing, both shells sample `qiyu_music_bar_height` using monotonic time. The
rounded bars indicate playback and do not sample the audio signal.
A paused or inactive compact island has no decorative frame timer. Reduced
motion and visual fixtures keep bars at their static heights.

## Reduced motion

The macOS shell reads `NSWorkspace.accessibilityDisplayShouldReduceMotion` and
updates when accessibility display options change. The Windows shell reads the
system client-area animation preference and reacts to
`SystemParameters.StaticPropertyChanged`.

When reduced motion is enabled:

- expand and collapse resolve immediately
- the hover delay still distinguishes a press from a hover, then expansion resolves immediately
- mascot blinking, gaze, sway, and breathing stop at a stable pose
- all timers used only for decorative motion stop

`QIYU_REDUCE_MOTION=0|1` is available for deterministic smoke tests.

## Content height

Page changes and row insertions or removals use the module crossfade timer to
interpolate the outline trims. A second resize starts from the displayed
shape. Reduced motion resolves the new size immediately. Repeated snapshots of
the same height leave the timer alone. A timed lyric track keeps its line slot
during the intro and instrumental gaps.

## Verification

```bash
./scripts/macos-smoke.sh
./scripts/macos-reduced-motion-smoke.sh
./scripts/macos-frame-baseline.sh
```

The macOS drag smoke moves a real panel using simulated screen positions.
It checks 32 identical offscreen renders while injecting media and chat updates,
repeated pointer coordinates, release, edge fitting, interrupted drags and both
side docks. It cannot verify compositor flicker or physical mixed-DPI displays.

The normal smoke checks hover delay, reversal without a jump, sustained frame
updates, and settled zero-redraw behavior. The reduced-motion smoke checks
immediate endpoints and confirms that animation timers remain stopped.

The frame baseline samples real run-loop timestamps and CPU render time for a
0.9 second expansion with an active media waveform. The smoke then clears
playback and checks that continuous drawing stops on the idle page. The current local gate requires at least
40 frames, p95 frame interval at or below 30 ms, and p95 render time at or below
15 ms. The latest measured values are emitted as `QIYU_FRAME_BASELINE`.

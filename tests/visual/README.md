# Visual Fixtures

This directory will contain shared scene snapshots and platform render
comparisons.

Required initial fixtures:

- `collapsed-idle`
- `expanded-music`
- `expanded-focus`
- `notification-banner`
- `wireless-device`
- six mascot expressions
- four built-in themes

Each fixture records the scene hash and the rendered PNG for macOS and Windows.
The deterministic scene snapshots live in `tests/visual/scenes`. There are
eight snapshots: collapsed/expanded for top, bottom, left, and right docks.
Regenerate them with `./scripts/export_scenes.sh`; `cargo test --workspace`
fails when the shared scene contract drifts without a reviewed snapshot update.

Rendered PNG comparisons are the next step. They must consume these snapshots
rather than keeping separate layout definitions per platform.

The macOS mascot expression matrix is stored in `tests/visual/golden/mascot`.
It is generated and checked by `scripts/macos-mascot-matrix.sh` and
`scripts/macos-mascot-regression.sh`.

The theme editor has a structural capture smoke in
`scripts/macos-theme-editor-capture.sh`. Animation cadence and render time are
gated by `scripts/macos-frame-baseline.sh`.

Music, Focus, Tasks, and Today pages are stored in `tests/visual/golden/modules` and
checked by `scripts/macos-module-regression.sh`.

The media fixture uses deterministic metadata, local album art, a lyric line,
and system-volume state:

```bash
./scripts/macos-media-fixture.sh
./scripts/macos-media-regression.sh
```

The notification fixture uses a deterministic WeChat snapshot:

```bash
./scripts/macos-notification-fixture.sh
./scripts/macos-notification-regression.sh
```

The wireless fixture uses an AirPods-style device with independent left, right,
and charging-case battery values:

```bash
./scripts/macos-wireless-fixture.sh
./scripts/macos-wireless-regression.sh
```

The telemetry fixture renders live system values plus the date/lunar/solar-term
header:

```bash
./scripts/macos-telemetry-fixture.sh
./scripts/macos-telemetry-regression.sh
```

The Today fixture renders a deterministic forecast and upcoming calendar events:

```bash
./scripts/macos-today-fixture.sh
./scripts/macos-today-regression.sh
```

The general settings window has a structural capture smoke:

```bash
./scripts/macos-settings-capture.sh
```

First-run and Chinese-localization captures:

```bash
./scripts/macos-onboarding-capture.sh
./scripts/macos-localization-capture.sh
./scripts/macos-localization-regression.sh
```

About, update, diagnostics, and restart UI capture:

```bash
./scripts/macos-about-capture.sh
```

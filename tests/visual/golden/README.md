# macOS Visual Golden

`default/` contains the deterministic offscreen PNG fixtures for the default
graphite theme, top dock, 100% canvas scale.

Generate a fresh capture:

```bash
./scripts/macos-visual-capture.sh tests/visual/golden/default
```

Run the current default regression:

```bash
./scripts/macos-visual-regression.sh
```

`matrix/` includes four themes, four docks, the supported 80/100/120/140%
canvas scales, and 100/125/150/200% pixel-density captures. Regenerate or compare the matrix with:

```bash
./scripts/macos-visual-matrix.sh
./scripts/macos-visual-matrix-regression.sh
```

`mascot/` contains the six deterministic mascot expressions. Regenerate or
compare them with:

```bash
./scripts/macos-mascot-matrix.sh
./scripts/macos-mascot-regression.sh
```

`modules/` contains the Music, Focus, Tasks, Today, Shelf and Mail pages:

```bash
./scripts/macos-module-matrix.sh
./scripts/macos-module-regression.sh
```

`media/` contains the dynamic now-playing scene with deterministic metadata,
album art, lyrics, and system-volume state:

```bash
./scripts/macos-media-fixture.sh
./scripts/macos-media-regression.sh
```

`notification/` contains the persistent collapsed notification banner:

```bash
./scripts/macos-notification-fixture.sh
./scripts/macos-notification-regression.sh
```

`wireless/` contains the expanded wireless battery overlay:

```bash
./scripts/macos-wireless-fixture.sh
./scripts/macos-wireless-regression.sh
```

`telemetry/` contains the live system telemetry rail and clock and calendar
card:

```bash
./scripts/macos-telemetry-fixture.sh
./scripts/macos-telemetry-regression.sh
```

`today/` contains the Today weather and calendar card:

```bash
./scripts/macos-today-fixture.sh
./scripts/macos-today-regression.sh
```

`localization/zh-cn` contains the Chinese island plus structural onboarding,
settings, theme-editor, and About captures.

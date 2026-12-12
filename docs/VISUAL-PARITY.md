# Visual Parity Rules

## Source of truth

- `design/tokens.json` owns colors, typography, spacing, radii, theme palettes, and motion timing.
- Both shells bundle the same Inter variable font; system fonts are fallback only.
- Island surfaces use one centered rounded rectangle with equal corner radii and no outer shoulder flare.
- Surface shadow and rim are semantic Scene properties, not renderer-specific defaults.
- macOS offscreen golden captures are stored in `tests/visual/golden/` and checked by `scripts/macos-visual-regression.sh`.
- The macOS shell smoke asserts that a settled collapsed state does not redraw for 0.7 seconds.
- The matrix golden set covers four themes, four docks, and 80/100/120/140% scales.
- The mascot is a separate core-owned scene layer with six reviewed expressions.
- Blink, gaze, sway, tilt, breathing, and expression geometry are deterministic in Rust;
  native shells only request a timestamped mascot scene and composite it over the HUD.
- Golden captures pin `QIYU_MASCOT` and timestamp zero so pointer hover cannot change fixtures.
- Native shells receive a selected theme and never hard-code palette values.
- Custom themes must provide all nine semantic roles and use the shared
  `#RRGGBB` validation and contrast-warning contract.
- Expansion, collapse, hover intent, frame cadence, curve identifiers, and
  interruption duration come from shared motion tokens.
- Reduced motion resolves transitions immediately and freezes mascot idle loops.
- `crates/qiyu-core` owns island rectangles, element geometry, ordering, panel placement,
  dock translation, drag clamping, and nearest-edge snapping.
- `tests/visual/scenes` contains reviewed deterministic snapshots for every mode and dock.
- Native shells own only drawing and native system behavior.

## Canvas

Both shells use the same logical canvas:

```text
760 × 480 logical points
collapsed island: top/bottom horizontal 360 × 42; left/right vertical 42 × 360
expanded island: horizontal 720 × 440, anchored to the selected edge
```

## Forbidden

- Shell-specific hard-coded island widths
- Shell-specific shadows or rim widths
- Platform default spring animations
- Shell-local easing formulas, frame rates, or interruption thresholds
- Shell-local custom-theme schemas or missing/renamed semantic roles
- Different font sizes or spacing values
- A Windows-only or macOS-only layout branch for product content
- Platform-specific mascot geometry, expression rules, or hard-coded animation offsets

## Required visual fixtures

Each fixture must render in both shells:

- collapsed idle
- expanded music
- expanded focus
- notification banner
- wireless device state
- Music, Focus, Tasks, Today, Shelf, and Mail module pages
- Custom module order with disabled modules
- mascot idle, happy, curious, sleepy, alert, and focus
- four themes
- top, bottom, left, and right dock

The comparison tolerance is `1 logical pixel`; shoulder symmetry tolerance is
`0.5 physical pixel`.

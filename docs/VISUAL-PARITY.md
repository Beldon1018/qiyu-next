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
collapsed island: top/bottom horizontal 248 × 44, left/right vertical 44 × 248
expanded island: 416 wide, up to 352 high, anchored to the selected edge
```

## Layout and rendering

The top strip contains one to six tabs, the clock button and Settings. The
selected module uses a 396-point-wide content area. Rust measures the bottom of
visible content and hit targets, including path extents. The first task or
clipboard item replaces the empty hint without resizing the page. Clicking the
clock swaps that area for a date and mascot header
and two equal panels for system metrics and Bluetooth. `ui.rs` resolves these
slots from the dock and generated geometry.

`pageInsets` in a module scene gives the top and bottom trims in unscaled
points relative to the maximum expanded placement. Use the active detail
scene when it replaces fallback content. Missing insets and the overview
use zero trims. Translate the controls by the top trim, including hit tests,
seek tracks and accessibility frames. Compact content and notifications have
their own coordinates. The native window keeps its fixed canvas size.

Top and bottom docks hold their nearest edge fixed. Side docks split the trim
equally and keep at least 272 points of height with the current tokens. That
covers the entire 248-point vertical capsule including the extra space needed
for both larger corner radii. The adaptive layout tests sample the capsule
boundary throughout expansion.

Both native renderers interpolate one surface, clip its contents to the rounded
outline and keep the notification banner outside the clip. The first `main-card`
element separates navigation and clock from fallback content. A live module
replaces this content as a unit. A stroked rectangle draws an outline only.
Text uses single-line tail truncation and the optional `semibold` flag.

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

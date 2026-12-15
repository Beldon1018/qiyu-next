# Modules and Keyboard Navigation

## Modules

The shared core owns six module scenes:

- `Music`
- `Focus`
- `Tasks`
- `Today`
- `Shelf`
- `Mail`

Each module fills the shared content area and can expose a primary action.
The state is retained when switching away and back. Module geometry and copy
originate in `qiyu-core`. Windows adapts the scene for its compact icon strip,
player and horizontal focus timer before drawing, hit testing and accessibility.

Modules can be enabled, disabled, and reordered from **Settings → Modules & Services → Manage Modules…**.
The shared core receives the complete order and filters disabled modules before
drawing the top tab strip. Each tab has a hit region that includes its icon.
Windows always shows icons with tooltips and accessible names; its gear opens
Settings. macOS shows labels for up to four modules and uses the sliders button
for Settings. At least one module stays enabled.

Click the clock to show **System & devices**. It displays the date, mascot,
performance and Bluetooth battery levels together. Click the clock again to
return or select any tab to leave the overview. Collapsing the island returns
to the selected module on the next expansion. The overview hides module controls
from pointer, keyboard and accessibility actions. `QIYU_OVERVIEW=1` captures
this view in macOS visual fixtures.

`QIYU_MODULE=music|focus|tasks|today|shelf|mail` pins the initial module for visual
fixtures. `QIYU_MODULES` and `QIYU_MODULE_ORDER` provide deterministic enabled
sets and orderings for tests.

## Module switching

Switching modules crossfades the outgoing and incoming core scenes using the
shared `moduleSwitchMs` duration and `moduleEasing` curve. If reduced motion is
enabled, the switch resolves immediately.

## Keyboard mode

The island remains non-activating during normal hover and pointer operation.
Clicking the island explicitly engages keyboard mode:

- `Tab` cycles forward
- `Shift+Tab` cycles backward
- `1`–`6` select the first through sixth currently visible modules
- `0` toggles System & devices
- `Space` performs the current module's primary action
- number-key selection follows visible module position, not a fixed hard-coded identity
- `Esc` collapses the island and releases keyboard focus

Clicking outside the island or a normal window deactivation also releases
keyboard mode. Dragging releases keyboard mode before the drag begins.

On macOS this is implemented by making the non-activating `NSPanel` key only
while keyboard mode is engaged. On Windows the `WS_EX_NOACTIVATE` flag is
temporarily removed for the same explicit keyboard session.

## Verification

The macOS smoke test covers:

- module switch animation start and settle
- clock and `0` toggling the overview and blocking hidden media controls
- Space toggling primary state
- state retention after switching modules
- dynamic module filtering/order and number-key selection
- Shelf copy/pin/delete/clear hit regions
- Mail refresh and verification-code copy hit regions
- Tab cycling
- Esc releasing keyboard focus

All six module scenes also have a PNG regression matrix:

```bash
./scripts/macos-module-matrix.sh
./scripts/macos-module-regression.sh
```

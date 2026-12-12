# Modules and Keyboard Navigation

## Modules

The shared core owns four module scenes:

- `Music`
- `Focus`
- `Tasks`
- `Today`

Each module has its own main-card content and a boolean primary-action state.
The state is retained when switching away and back. Module geometry and copy
remain in `qiyu-core`; native shells only request the selected module scene and
composite it.

`QIYU_MODULE=music|focus|tasks|today` pins the initial module for visual fixtures.

## Module switching

Switching modules crossfades the outgoing and incoming core scenes using the
shared `moduleSwitchMs` duration and `moduleEasing` curve. If reduced motion is
enabled, the switch resolves immediately.

## Keyboard mode

The island remains non-activating during normal hover and pointer operation.
Clicking the island explicitly engages keyboard mode:

- `Tab` cycles forward
- `Shift+Tab` cycles backward
- `1` selects Music
- `2` selects Focus
- `3` selects Tasks
- `4` selects Today
- `Space` toggles the current module's primary state
- `Esc` collapses the island and releases keyboard focus

Clicking outside the island or a normal window deactivation also releases
keyboard mode. Dragging releases keyboard mode before the drag begins.

On macOS this is implemented by making the non-activating `NSPanel` key only
while keyboard mode is engaged. On Windows the `WS_EX_NOACTIVATE` flag is
temporarily removed for the same explicit keyboard session.

## Verification

The macOS smoke test covers:

- module switch animation start and settle
- Space toggling primary state
- state retention after switching modules
- Tab cycling
- Esc releasing keyboard focus

The four module scenes also have a PNG regression matrix:

```bash
./scripts/macos-module-matrix.sh
./scripts/macos-module-regression.sh
```

# Accessibility

## macOS

The custom-drawn island exposes itself as an accessibility group. While expanded,
it publishes child button elements for:

- Music, Focus, Tasks, Today, Shelf, and Mail module selection when enabled
- System & devices and Settings
- the current primary action when available and visible

Each child has a localized label, selection help, screen-space frame, and press
action. The underlying NSPanel becomes key only during explicit keyboard mode.

## Windows

`IslandCanvas` creates a custom UI Automation peer. The peer exposes an island
group plus invoke-capable button peers for the same module and primary-action
surface. Bounding rectangles use physical screen coordinates and remain aligned
with shared Scene geometry.

## Keyboard

Keyboard actions are documented in `NAVIGATION.md` and cover Tab, Shift+Tab,
number keys including `0` for System & devices, Space, and Escape.

## Current limits

- Settings and onboarding use native controls with native accessibility support.
- Live telemetry and notification banners are still visual-only; they do not yet
  expose separate screen-reader actions.
- macOS smoke asserts that at least five actionable accessibility children exist
  while the island is expanded. The default strip has four modules, System & devices and Settings.

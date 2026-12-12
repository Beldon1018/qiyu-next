# Accessibility

## macOS

The custom-drawn island exposes itself as an accessibility group. While expanded,
it publishes child button elements for:

- Music, Focus, and Tasks module selection
- the current module's primary action

Each child has a localized label, selection help, screen-space frame, and press
action. The underlying NSPanel becomes key only during explicit keyboard mode.

## Windows

`IslandCanvas` creates a custom UI Automation peer. The peer exposes an island
group plus invoke-capable button peers for the same module and primary-action
surface. Bounding rectangles use physical screen coordinates and remain aligned
with shared Scene geometry.

## Keyboard

Keyboard actions are documented in `NAVIGATION.md` and cover Tab, Shift+Tab,
number keys, Space, and Escape.

## Current limits

- Settings and onboarding use native controls with native accessibility support.
- The custom island currently exposes module and primary-action semantics; richer
  live telemetry and notification semantics arrive with those modules.
- macOS smoke asserts that four actionable accessibility children exist while the
  island is expanded.

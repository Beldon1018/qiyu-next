# Accessibility, Localization and Release Acceptance

## Automated checks

- `scripts/macos-smoke.sh` checks scene accessibility children, keyboard focus,
  module navigation, hit targets and static-frame behavior.
- `scripts/macos-localization-regression.sh` checks both localized layouts.
- Windows `IslandAutomationPeer` exposes the same semantic controls to UI
  Automation; the .NET solution must build with the Windows runner.

## Manual acceptance

Perform and record the following on both platforms:

1. Launch with VoiceOver/Narrator enabled and navigate every visible module.
2. Change language to Simplified Chinese and English and restart.
3. Use keyboard-only navigation: Tab, Shift+Tab, 1–6, 0, Space and Escape.
4. Verify reduced motion does not remove essential state feedback.
5. Verify the island remains usable while a screen reader is active.
6. Record any unavoidable hardware or permission limitation in the release notes.

“Real user acceptance” is a release owner decision, not something a build script
can certify on behalf of users.

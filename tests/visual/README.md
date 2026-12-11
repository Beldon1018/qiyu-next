# Visual Fixtures

This directory will contain shared scene snapshots and platform render
comparisons.

Required initial fixtures:

- `collapsed-idle`
- `expanded-music`
- `expanded-focus`
- `notification-banner`
- `wireless-device`
- four built-in themes

Each fixture records the scene hash and the rendered PNG for macOS and Windows.
The first implementation step is to add a deterministic scene export command;
until then, the Rust scene contract tests are the source of truth.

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

Additional theme, dock, and scale fixtures are added as the native renderers
are stabilized.

# Design Source

`tokens.json` is the only source of truth for colors, spacing, radii, motion
durations, frame cadence, easing identifiers, spring stiffness, and interruption
minimums. Both shells sample the resulting curves through the shared C ABI.

Run:

```bash
python3 scripts/generate_tokens.py
python3 scripts/generate_tokens.py --check
```

Generated files

- `crates/qiyu-core/src/tokens.rs`
- `platforms/macos/Sources/QiyuApp/DesignTokens.generated.swift`
- `platforms/windows/src/Qiyu.App/DesignTokens.generated.cs`

The custom theme editor does not modify generated files. It edits the same nine
semantic roles at runtime and validates the resulting definition through the
shared Rust theme contract.

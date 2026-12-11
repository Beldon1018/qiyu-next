# Design Source

`tokens.json` is the only source of truth for colors, spacing, radii, motion
durations, frame cadence, easing identifiers, spring stiffness, and interruption
minimums. Both shells sample the resulting curves through the shared C ABI.

Run:

```bash
python3 scripts/generate_tokens.py
python3 scripts/generate_tokens.py --check
```

Generated files:

- `platforms/macos/Sources/QiyuApp/DesignTokens.generated.swift`
- `platforms/windows/src/Qiyu.App/DesignTokens.generated.cs`

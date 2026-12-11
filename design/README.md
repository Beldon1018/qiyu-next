# Design Source

`tokens.json` is the only source of truth for colors, spacing, radii, and
motion timing.

Run:

```bash
python3 scripts/generate_tokens.py
python3 scripts/generate_tokens.py --check
```

Generated files:

- `platforms/macos/Sources/QiyuApp/DesignTokens.generated.swift`
- `platforms/windows/src/Qiyu.App/DesignTokens.generated.cs`

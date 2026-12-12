# Themes

## Built-in themes

The source palettes are `graphite`, `paper`, `nord`, and `solar` in
`design/tokens.json`. Generated native tokens provide their colors.

## Editor

Right-click the island to open the native theme editor. Both shells expose the
same operations:

- select a built-in preset
- edit all semantic colors
- edit the custom theme name
- preview changes live on the island
- reset to the selected preset
- save a custom theme or select a built-in theme

## Semantic roles

A theme is complete only when all roles exist:

- `surface`
- `surface.raised`
- `rim`
- `text.primary`
- `text.secondary`
- `accent`
- `success`
- `warning`
- `danger`

Colors use opaque `#RRGGBB` values. Native color wells and hex fields remain in
sync during editing.

## Validation

`crates/qiyu-core/src/theme.rs` owns validation. The editor calls it through
`qiyu_theme_validate_json`.

Hard errors:

- empty or excessively long theme name
- missing or unknown role
- malformed `#RRGGBB` value

Warnings:

- primary text below `4.5:1` contrast against the surface
- secondary text below `3.0:1` contrast against the surface

Warnings do not block saving, but the save button is disabled while hard errors
exist.

## Persistence

- macOS stores the selected theme and custom definition in `UserDefaults`
- Windows stores them in `%LOCALAPPDATA%\QiyuNext\theme.json`

`QIYU_THEME=graphite|paper|nord|solar` temporarily overrides persisted selection
for deterministic screenshots and tests.

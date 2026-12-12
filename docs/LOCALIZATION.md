# Localization

## Supported languages

- English
- Simplified Chinese

The language can follow the system, be forced to English, or be forced to
Simplified Chinese from Settings. Language changes are saved immediately and
apply after restart.

`QIYU_LOCALE=en|zh-cn` overrides the setting for screenshots and smoke tests.

## Shared scene text

`crates/qiyu-core/src/localization.rs` owns all visible text generated into the
island Scene. Both native shells request localized scenes through
`qiyu_scene_for_dock_module_localized_json`.

The checked-in Chinese scene snapshot is:

```text
tests/visual/scenes/expanded-zh-cn.json
```

## Native UI text

macOS and Windows each have a small localization catalog for menus, settings,
theme editing, onboarding, and accessibility labels. Platform controls use native
font fallback for Chinese while shared canvas typography still starts with Inter.

## Verification

```bash
./scripts/macos-localization-capture.sh
./scripts/macos-localization-regression.sh
```

The capture set includes the Chinese island, onboarding, settings, and theme
editor. Chinese canvas rendering has an 18 ms P95 render budget; English remains
at 15 ms.

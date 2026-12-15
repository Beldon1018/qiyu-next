# Architecture

## Product rule

The old repository is a compatibility reference only. This repository is a
clean-room implementation with new code, new history, new bundle identifiers,
and new data paths.

## Layers

```text
desktop UI shell (shared)
    macOS + Windows: Rust + egui (platforms/windows-shell)
    legacy reference: Swift + AppKit / C# + WPF
        │
        │ JSON scene, storage and connector ABI
        ▼
qiyu-ffi
        │
        ├───────────────┬────────────────────┐
        ▼               ▼                    ▼
qiyu-core          qiyu-mail            qiyu-storage
    domain state      IMAP/TLS connector   SQLite documents
    layout engine     message parsing      lyrics cache
    scene model
```

`qiyu-core` must not depend on AppKit, Win32, WPF, web views, network services,
or the filesystem. Network-backed connectors live in separate crates such as
`qiyu-mail`; they may depend on `qiyu-core` but never the reverse. Native shells
must not calculate island geometry themselves.

The [local storage contract](STORAGE.md) covers schema initialization,
legacy data and the revision checks used by both shells.

## Scene contract

Rust returns a scene containing primitive elements:

- rounded rectangle
- circle
- line
- text
- image reference

Each element carries a semantic role, not a platform color. The native shell
maps the role through generated design tokens. This gives both platforms the
same layout while preserving native text input, accessibility, and system
window behavior.

## FFI rule

The first ABI version exposes:

```c
uint32_t qiyu_abi_version(void);
char *qiyu_scene_json(uint32_t mode);
char *qiyu_scene_for_dock_json(uint32_t mode, uint32_t dock);
char *qiyu_media_scene_for_dock_json(uint32_t dock, uint32_t locale,
                                     const char *session_json);
char *qiyu_lyrics_timeline_json(const char *lrc);
char *qiyu_notification_scene_for_dock_json(uint32_t dock, uint32_t locale,
                                             const char *snapshot_json);
char *qiyu_wireless_scene_for_dock_json(uint32_t dock, uint32_t locale,
                                        const char *snapshot_json);
char *qiyu_telemetry_scene_for_dock_json(uint32_t dock, uint32_t locale,
                                         const char *snapshot_json);
char *qiyu_temporal_scene_for_dock_json(uint32_t dock, uint32_t locale,
                                        const char *snapshot_json);
char *qiyu_mail_scene_for_dock_json(uint32_t dock, uint32_t locale,
                                    const char *snapshot_json);
char *qiyu_storage_json(const char *root, const char *request_json);
char *qiyu_mail_fetch_json(const char *config_json);
char *qiyu_panel_json(float work_x, float work_y, float work_width, float work_height,
                      uint32_t dock, uint32_t mode);
uint32_t qiyu_nearest_dock(float work_x, float work_y, float work_width, float work_height,
                           float pointer_x, float pointer_y, uint32_t current_dock);
char *qiyu_floating_placement_json(float work_x, float work_y, float work_width, float work_height,
                                    float x, float y, uint32_t dock, float scale);
char *qiyu_clamp_window_json(float window_x, float window_y, float window_width, float window_height,
                             float work_x, float work_y, float work_width, float work_height);
void qiyu_string_free(char *ptr);
```

The scene is UTF-8 JSON in the foundation. If profiling shows serialization is
a bottleneck, switch to a compact binary format without changing the native
renderer contract.

## Window rule

The island uses a fixed transparent canvas. On press the shell cancels hover
intent and records a screen-space anchor. Dragging clamps the visible capsule
to the work area under the pointer. Release resolves edge snapping or a free
placement. The core returns the canvas origin, growth direction and a logical
shift for the expanded page and notification. A free drop can reverse growth
without persisting a new dock preference. The compact island stays at the drop
point where possible. The shell applies the same shift to drawing, hit tests,
media seeking and accessibility frames. Do not resize a top-level window for each
animation frame. The platform shell is responsible for:

- non-activating behavior
- topmost/status-bar level
- transparent composition
- per-region hit testing
- multi-monitor coordinate conversion
- PerMonitorV2 DPI conversion through `GetDpiForWindow`
- display-change and DPI-change re-placement
- session/sleep/wake suspension and restoration
- shared 80%–140% canvas scaling with physical/logical coordinate conversion
- deterministic OLED burn-in displacement shared by both shells

## Native UI rule

Core product surfaces use custom components and shared geometry. Avoid native
form controls inside the island and HUD. Native controls are reserved for
settings, permissions, file pickers, and system dialogs.

## Open-source rule

Do not copy source from the old project into this repository. Implement behavior
from written specifications and tests. Third-party dependencies are tracked with
their own licenses.

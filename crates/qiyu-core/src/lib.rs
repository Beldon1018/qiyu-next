//! Platform-independent domain and scene contracts for Qiyu.
//!
//! This crate deliberately knows nothing about Swift, WPF, Win32, AppKit,
//! databases, network transports, or UI frameworks.

pub mod app_state;
pub mod diagnostics;
pub mod glance;
pub mod layout;
pub mod localization;
pub mod lyrics;
pub mod mail;
pub mod mascot;
pub mod media;
pub mod module_preferences;
pub mod motion;
pub mod network;
pub mod notification;
pub mod oled;
pub mod permission;
pub mod placement;
pub mod productivity;
pub mod scene;
pub mod shelf;
pub mod telemetry;
pub mod theme;
pub mod today;
mod tokens;
mod ui;
pub mod update;
pub mod version;
pub mod wireless;

pub use app_state::{
    app_command_json, apply_app_command, apply_app_snapshot_patch, initial_app_snapshot,
    ActiveCommand, AppCommand, AppCommandError, AppCommandRequest, AppCommandResponse,
    AppErrorCode, AppEvent, AppEventKind, AppRunState, AppSnapshot, AppSnapshotChanges,
    AppSnapshotPatch, CommandStatus, ModuleLifecycle, ModuleRuntime, PresentationState,
    APP_EVENT_LIMIT, APP_STATE_SCHEMA_VERSION,
};
pub use diagnostics::{sanitize_diagnostics, SanitizedDiagnostics};
pub use layout::{
    island_rect, scene, scene_for_dock, scene_for_dock_module,
    scene_for_dock_module_configured_localized, scene_for_dock_module_localized, scene_for_module,
    scene_for_module_localized, CANVAS_HEIGHT, CANVAS_WIDTH,
};
pub use localization::{text as localized_text, Locale};
pub use lyrics::{active_line_index, parse_lrc, LyricsLine};
pub use mail::{
    extract_verification_code, mail_scene_for_dock, MailMessage, MailSnapshot, MailState,
};
pub use mascot::{mascot_pose_at, mascot_scene, MascotExpression, MascotPose};
pub use media::{
    media_scene_for_dock, media_scene_for_dock_configured, media_scene_for_dock_configured_json,
    media_scene_for_dock_json, scene_control_frame, MediaCommand, MediaSession, PlaybackState,
};
pub use module_preferences::{module_key, ModulePreference, ModulePreferences};
pub use motion::{retarget_duration, sample as sample_easing, value as motion_value, Easing};
pub use network::{network_url_allowed, NetworkPurpose};
pub use notification::{
    normalize_notifications, notification_card_rect, notification_scene_for_dock,
    notification_scene_for_dock_json, NotificationItem, NotificationPreviewMode,
    NotificationPriority, NotificationSnapshot, NOTIFICATION_QUEUE_LIMIT,
};
pub use oled::{offset as oled_offset, OledOffset};
pub use permission::{permission_action, PermissionAction, PermissionStatus};
pub use placement::{
    clamp_window, nearest_dock, nearest_dock_optional, panel_placement, panel_placement_scaled,
    Dock, PanelPlacement, SNAP_THRESHOLD,
};
pub use productivity::{
    focus_scene_for_dock, tasks_scene_for_dock, FocusPhase, FocusState, ProductivitySnapshot,
    TaskItem,
};
pub use scene::{Align, Element, ElementKind, IslandMode, IslandModule, PageInsets, Rect, Scene};
pub use shelf::{shelf_scene_for_dock, ClipboardItem, ShelfSnapshot};
pub use telemetry::{
    telemetry_scene_for_dock, telemetry_scene_for_dock_json, temporal_scene_for_dock,
    temporal_scene_for_dock_json, TelemetrySnapshot,
};
pub use theme::{
    validate_theme, validate_theme_json, ThemeDefinition, ThemeValidation, THEME_ROLES,
};
pub use today::{
    today_scene_for_dock, today_scene_for_dock_json, CalendarEntry, CalendarSnapshot,
    DailySnapshot, WeatherHour, WeatherSnapshot,
};
pub use update::{validate_update_manifest_json, UpdateManifestValidation};
pub use version::compare_versions;
pub use wireless::{
    wireless_scene_for_dock, wireless_scene_for_dock_json, BatteryPart, WirelessDevice,
    WirelessKind, WirelessSnapshot,
};

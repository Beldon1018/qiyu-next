//! Minimal C ABI for native shells. The ABI returns an owned UTF-8 JSON scene;
//! callers must release it with `qiyu_string_free`.

use std::cmp::Ordering;
use std::ffi::CString;
use std::os::raw::c_char;

use qiyu_core::{
    app_command_json, apply_app_snapshot_patch, clamp_window, initial_app_snapshot, nearest_dock,
    nearest_dock_optional, oled_offset, panel_placement, panel_placement_scaled, permission_action,
    retarget_duration, scene, scene_for_dock, AppSnapshot, AppSnapshotPatch, Dock, Easing,
    IslandMode, IslandModule, Locale, MascotExpression, ModulePreferences, NetworkPurpose,
    PermissionStatus, Rect, ThemeValidation,
};

/// Runs a storage request in the shell's application data directory.
///
/// # Safety
/// Both arguments must be valid NUL-terminated UTF-8 or null. Release the
/// returned string once with `qiyu_string_free`.
#[no_mangle]
pub unsafe extern "C" fn qiyu_storage_json(
    root: *const c_char,
    request: *const c_char,
) -> *mut c_char {
    if root.is_null() || request.is_null() {
        return std::ptr::null_mut();
    }
    let (Ok(root), Ok(request)) = (
        std::ffi::CStr::from_ptr(root).to_str(),
        std::ffi::CStr::from_ptr(request).to_str(),
    ) else {
        return std::ptr::null_mut();
    };
    let response = qiyu_storage::request_json(std::path::Path::new(root), request);
    CString::new(response)
        .expect("JSON has no raw NUL bytes")
        .into_raw()
}

fn dock(value: u32) -> Dock {
    match value {
        1 => Dock::Bottom,
        2 => Dock::Left,
        3 => Dock::Right,
        _ => Dock::Top,
    }
}

fn mode(value: u32) -> IslandMode {
    if value == 0 {
        IslandMode::Collapsed
    } else {
        IslandMode::Expanded
    }
}

fn module(value: u32) -> IslandModule {
    IslandModule::from_code(value)
}

fn panel_json(
    work_x: f32,
    work_y: f32,
    work_width: f32,
    work_height: f32,
    dock_value: u32,
    mode_value: u32,
) -> String {
    let work = Rect::new(work_x, work_y, work_width, work_height);
    let placement = panel_placement(work, dock(dock_value), mode(mode_value));
    serde_json::to_string(&placement).expect("placement serialization cannot fail")
}

fn scene_json(mode_value: u32) -> String {
    serde_json::to_string(&scene(mode(mode_value))).expect("scene serialization cannot fail")
}

fn scene_for_dock_json(mode_value: u32, dock_value: u32) -> String {
    serde_json::to_string(&scene_for_dock(mode(mode_value), dock(dock_value)))
        .expect("docked scene serialization cannot fail")
}

fn scene_for_dock_module_json(
    mode_value: u32,
    dock_value: u32,
    module_value: u32,
    primary_active: u32,
) -> String {
    serde_json::to_string(&qiyu_core::scene_for_dock_module(
        mode(mode_value),
        dock(dock_value),
        module(module_value),
        primary_active != 0,
    ))
    .expect("module scene serialization cannot fail")
}

fn scene_for_dock_module_localized_json(
    mode_value: u32,
    dock_value: u32,
    module_value: u32,
    primary_active: u32,
    locale_value: u32,
) -> String {
    serde_json::to_string(&qiyu_core::scene_for_dock_module_localized(
        mode(mode_value),
        dock(dock_value),
        module(module_value),
        primary_active != 0,
        Locale::from_code(locale_value),
    ))
    .expect("localized module scene serialization cannot fail")
}

fn scene_for_dock_module_configured_json(
    mode_value: u32,
    dock_value: u32,
    module_value: u32,
    primary_active: u32,
    locale_value: u32,
    preferences_json: &str,
) -> Result<String, serde_json::Error> {
    let preferences = serde_json::from_str::<ModulePreferences>(preferences_json)?;
    Ok(
        serde_json::to_string(&qiyu_core::scene_for_dock_module_configured_localized(
            mode(mode_value),
            dock(dock_value),
            module(module_value),
            primary_active != 0,
            Locale::from_code(locale_value),
            &preferences,
        ))
        .expect("configured module scene serialization cannot fail"),
    )
}

fn error_json(code: &str, message: impl Into<String>) -> String {
    serde_json::json!({
        "ok": false,
        "status": "rejected",
        "error": {
            "code": code,
            "message": message.into()
        }
    })
    .to_string()
}

fn mascot_scene_json(dock_value: u32, expression_value: u32, seconds: f64) -> String {
    serde_json::to_string(&qiyu_core::mascot_scene(
        dock(dock_value),
        MascotExpression::from_code(expression_value),
        seconds,
    ))
    .expect("mascot scene serialization cannot fail")
}

#[allow(clippy::too_many_arguments)]
fn clamp_window_json(
    window_x: f32,
    window_y: f32,
    window_width: f32,
    window_height: f32,
    work_x: f32,
    work_y: f32,
    work_width: f32,
    work_height: f32,
) -> String {
    let window = Rect::new(window_x, window_y, window_width, window_height);
    let work = Rect::new(work_x, work_y, work_width, work_height);
    serde_json::to_string(&clamp_window(window, work))
        .expect("clamped window serialization cannot fail")
}

/// Returns an owned NUL-terminated JSON string. `mode`: 0 collapsed, 1 expanded.
#[no_mangle]
pub extern "C" fn qiyu_scene_json(mode: u32) -> *mut c_char {
    CString::new(scene_json(mode))
        .expect("scene JSON cannot contain NUL")
        .into_raw()
}

/// Returns the initial versioned application snapshot.
#[no_mangle]
pub extern "C" fn qiyu_app_snapshot_json() -> *mut c_char {
    CString::new(
        serde_json::to_string(&initial_app_snapshot())
            .expect("app snapshot serialization cannot fail"),
    )
    .expect("app snapshot JSON cannot contain NUL")
    .into_raw()
}

/// Applies a versioned command to an application snapshot.
///
/// # Safety
/// Both arguments must point to valid NUL-terminated UTF-8 JSON.
#[no_mangle]
pub unsafe extern "C" fn qiyu_app_command_json(
    snapshot_json: *const c_char,
    request_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() || request_json.is_null() {
        return std::ptr::null_mut();
    }
    let (Ok(snapshot), Ok(request)) = (
        std::ffi::CStr::from_ptr(snapshot_json).to_str(),
        std::ffi::CStr::from_ptr(request_json).to_str(),
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(app_command_json(snapshot, request))
        .expect("app command JSON cannot contain NUL")
        .into_raw()
}

/// Applies one contiguous incremental snapshot patch.
///
/// # Safety
/// Both arguments must point to valid NUL-terminated UTF-8 JSON.
#[no_mangle]
pub unsafe extern "C" fn qiyu_app_patch_json(
    snapshot_json: *const c_char,
    patch_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() || patch_json.is_null() {
        return std::ptr::null_mut();
    }
    let (Ok(snapshot), Ok(patch)) = (
        std::ffi::CStr::from_ptr(snapshot_json).to_str(),
        std::ffi::CStr::from_ptr(patch_json).to_str(),
    ) else {
        return std::ptr::null_mut();
    };
    let response = match (
        serde_json::from_str::<AppSnapshot>(snapshot),
        serde_json::from_str::<AppSnapshotPatch>(patch),
    ) {
        (Ok(snapshot), Ok(patch)) => match apply_app_snapshot_patch(&snapshot, &patch) {
            Ok(next) => serde_json::json!({"ok": true, "snapshot": next}).to_string(),
            Err(error) => error_json("patchMismatch", error.message),
        },
        _ => error_json("invalidRequest", "invalid snapshot or patch JSON"),
    };
    CString::new(response)
        .expect("app patch JSON cannot contain NUL")
        .into_raw()
}

/// Returns the deterministic OLED displacement for a timestamp.
#[no_mangle]
pub extern "C" fn qiyu_oled_offset_json(seconds: f64) -> *mut c_char {
    CString::new(
        serde_json::to_string(&oled_offset(seconds))
            .expect("OLED offset serialization cannot fail"),
    )
    .expect("OLED offset JSON cannot contain NUL")
    .into_raw()
}

/// Returns a scene translated to the requested dock.
#[no_mangle]
pub extern "C" fn qiyu_scene_for_dock_json(mode_value: u32, dock_value: u32) -> *mut c_char {
    CString::new(scene_for_dock_json(mode_value, dock_value))
        .expect("docked scene JSON cannot contain NUL")
        .into_raw()
}

/// Returns a docked scene for the selected product module and primary state.
#[no_mangle]
pub extern "C" fn qiyu_scene_for_dock_module_json(
    mode_value: u32,
    dock_value: u32,
    module_value: u32,
    primary_active: u32,
) -> *mut c_char {
    CString::new(scene_for_dock_module_json(
        mode_value,
        dock_value,
        module_value,
        primary_active,
    ))
    .expect("module scene JSON cannot contain NUL")
    .into_raw()
}

/// Returns a localized docked scene for the selected product module.
#[no_mangle]
pub extern "C" fn qiyu_scene_for_dock_module_localized_json(
    mode_value: u32,
    dock_value: u32,
    module_value: u32,
    primary_active: u32,
    locale_value: u32,
) -> *mut c_char {
    CString::new(scene_for_dock_module_localized_json(
        mode_value,
        dock_value,
        module_value,
        primary_active,
        locale_value,
    ))
    .expect("localized module scene JSON cannot contain NUL")
    .into_raw()
}

/// Returns a localized module scene using the configured visible module order.
///
/// # Safety
///
/// `preferences_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_scene_for_dock_module_configured_json(
    mode_value: u32,
    dock_value: u32,
    module_value: u32,
    primary_active: u32,
    locale_value: u32,
    preferences_json: *const c_char,
) -> *mut c_char {
    if preferences_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(preferences_json) = std::ffi::CStr::from_ptr(preferences_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(scene) = scene_for_dock_module_configured_json(
        mode_value,
        dock_value,
        module_value,
        primary_active,
        locale_value,
        preferences_json,
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(scene)
        .expect("configured module scene JSON cannot contain NUL")
        .into_raw()
}

/// Returns a dynamic Music scene for the supplied MediaSession JSON.
///
/// # Safety
///
/// `session_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_media_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    session_json: *const c_char,
) -> *mut c_char {
    if session_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(session_json) = std::ffi::CStr::from_ptr(session_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(scene) = qiyu_core::media_scene_for_dock_json(
        dock(dock_value),
        Locale::from_code(locale_value),
        session_json,
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(serde_json::to_string(&scene).expect("media scene serialization cannot fail"))
        .expect("media scene JSON cannot contain NUL")
        .into_raw()
}

/// Returns a configured dynamic Music scene for the supplied session and module order.
///
/// # Safety
///
/// `session_json` and `preferences_json` must point to valid NUL-terminated UTF-8 strings.
#[no_mangle]
pub unsafe extern "C" fn qiyu_media_scene_for_dock_configured_json(
    dock_value: u32,
    locale_value: u32,
    session_json: *const c_char,
    preferences_json: *const c_char,
) -> *mut c_char {
    if session_json.is_null() || preferences_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(session_json) = std::ffi::CStr::from_ptr(session_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(preferences_json) = std::ffi::CStr::from_ptr(preferences_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(scene) = qiyu_core::media_scene_for_dock_configured_json(
        dock(dock_value),
        Locale::from_code(locale_value),
        session_json,
        preferences_json,
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(serde_json::to_string(&scene).expect("media scene serialization cannot fail"))
        .expect("media scene JSON cannot contain NUL")
        .into_raw()
}

/// Parses an LRC document into a normalized lyrics timeline.
///
/// # Safety
///
/// `lrc` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_lyrics_timeline_json(lrc: *const c_char) -> *mut c_char {
    if lrc.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(lrc) = std::ffi::CStr::from_ptr(lrc).to_str() else {
        return std::ptr::null_mut();
    };
    let lines = qiyu_core::parse_lrc(lrc);
    CString::new(serde_json::to_string(&lines).expect("lyrics serialization cannot fail"))
        .expect("lyrics JSON cannot contain NUL")
        .into_raw()
}

/// Returns the compact notification overlay scene for a dock and snapshot.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_notification_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(scene) = qiyu_core::notification_scene_for_dock_json(
        dock(dock_value),
        Locale::from_code(locale_value),
        snapshot_json,
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(
        serde_json::to_string(&scene).expect("notification scene serialization cannot fail"),
    )
    .expect("notification scene JSON cannot contain NUL")
    .into_raw()
}

/// Returns the animated mascot-only scene for a dock and expression.
///
/// `expression`: 0 idle, 1 happy, 2 curious, 3 sleepy, 4 alert, 5 focus.
#[no_mangle]
pub extern "C" fn qiyu_mascot_scene_json(
    dock_value: u32,
    expression_value: u32,
    seconds: f64,
) -> *mut c_char {
    CString::new(mascot_scene_json(dock_value, expression_value, seconds))
        .expect("mascot scene JSON cannot contain NUL")
        .into_raw()
}

/// Returns the wireless-device telemetry overlay for a dock and snapshot.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_wireless_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(scene) = qiyu_core::wireless_scene_for_dock_json(
        dock(dock_value),
        Locale::from_code(locale_value),
        snapshot_json,
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(serde_json::to_string(&scene).expect("wireless scene serialization cannot fail"))
        .expect("wireless scene JSON cannot contain NUL")
        .into_raw()
}

/// Returns the live-system telemetry overlay for a dock and snapshot.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_telemetry_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(scene) = qiyu_core::telemetry_scene_for_dock_json(
        dock(dock_value),
        Locale::from_code(locale_value),
        snapshot_json,
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(serde_json::to_string(&scene).expect("telemetry scene serialization cannot fail"))
        .expect("telemetry scene JSON cannot contain NUL")
        .into_raw()
}

/// Returns the date/lunar/solar-term header overlay for a dock and snapshot.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_temporal_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(scene) = qiyu_core::temporal_scene_for_dock_json(
        dock(dock_value),
        Locale::from_code(locale_value),
        snapshot_json,
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(serde_json::to_string(&scene).expect("temporal scene serialization cannot fail"))
        .expect("temporal scene JSON cannot contain NUL")
        .into_raw()
}

/// Returns the Today weather/calendar overlay for a dock and snapshot.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_today_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(scene) = qiyu_core::today_scene_for_dock_json(
        dock(dock_value),
        Locale::from_code(locale_value),
        snapshot_json,
    ) else {
        return std::ptr::null_mut();
    };
    CString::new(serde_json::to_string(&scene).expect("today scene serialization cannot fail"))
        .expect("today scene JSON cannot contain NUL")
        .into_raw()
}

/// Height for one bar of the now-playing indicator, in logical points.
#[no_mangle]
pub extern "C" fn qiyu_music_bar_height(index: u32, seconds: f64) -> f32 {
    qiyu_core::motion::music_bar_height(index, seconds)
}

/// Renders the compact island from a minute-resolution local clock and optional activity.
///
/// # Safety
/// `json` must be null or a NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_glance_json(
    dock_value: u32,
    locale: u32,
    json: *const c_char,
) -> *mut c_char {
    if json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot) = serde_json::from_slice(std::ffi::CStr::from_ptr(json).to_bytes()) else {
        return std::ptr::null_mut();
    };
    let scene =
        qiyu_core::layout::glance_scene(dock(dock_value), Locale::from_code(locale), &snapshot);
    CString::new(serde_json::to_vec(&scene).expect("glance scene is serializable"))
        .expect("escaped JSON")
        .into_raw()
}

/// Returns the dynamic Tasks module overlay.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_tasks_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(snapshot) = serde_json::from_str::<qiyu_core::ProductivitySnapshot>(snapshot_json)
    else {
        return std::ptr::null_mut();
    };
    CString::new(
        serde_json::to_string(&qiyu_core::tasks_scene_for_dock(
            dock(dock_value),
            Locale::from_code(locale_value),
            &snapshot,
        ))
        .expect("tasks scene serialization cannot fail"),
    )
    .expect("tasks scene JSON cannot contain NUL")
    .into_raw()
}

/// Returns the dynamic Focus module overlay.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_focus_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(snapshot) = serde_json::from_str::<qiyu_core::ProductivitySnapshot>(snapshot_json)
    else {
        return std::ptr::null_mut();
    };
    CString::new(
        serde_json::to_string(&qiyu_core::focus_scene_for_dock(
            dock(dock_value),
            Locale::from_code(locale_value),
            &snapshot,
        ))
        .expect("focus scene serialization cannot fail"),
    )
    .expect("focus scene JSON cannot contain NUL")
    .into_raw()
}

/// Returns the local clipboard shelf overlay for a snapshot.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_shelf_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(snapshot) = serde_json::from_str::<qiyu_core::ShelfSnapshot>(snapshot_json) else {
        return std::ptr::null_mut();
    };
    CString::new(
        serde_json::to_string(&qiyu_core::shelf_scene_for_dock(
            dock(dock_value),
            Locale::from_code(locale_value),
            &snapshot,
        ))
        .expect("shelf scene serialization cannot fail"),
    )
    .expect("shelf scene JSON cannot contain NUL")
    .into_raw()
}

/// Fetches recent IMAP messages and verification codes.
///
/// # Safety
///
/// `config_json` must point to a valid NUL-terminated UTF-8 string. The JSON
/// contains the account password; callers must pass it from secure storage and
/// must never log the payload.
#[no_mangle]
pub unsafe extern "C" fn qiyu_mail_fetch_json(config_json: *const c_char) -> *mut c_char {
    if config_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(config_json) = std::ffi::CStr::from_ptr(config_json).to_str() else {
        return std::ptr::null_mut();
    };
    let response = match serde_json::from_str::<qiyu_mail::MailFetchConfig>(config_json) {
        Ok(config) => qiyu_mail::fetch_mail(&config),
        Err(error) => qiyu_mail::MailFetchResponse {
            result: None,
            error: Some(format!("Invalid mail configuration: {error}")),
        },
    };
    CString::new(serde_json::to_string(&response).expect("mail response serialization cannot fail"))
        .expect("mail response JSON cannot contain NUL")
        .into_raw()
}

/// Returns the Mail module overlay for a snapshot.
///
/// # Safety
///
/// `snapshot_json` must point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_mail_scene_for_dock_json(
    dock_value: u32,
    locale_value: u32,
    snapshot_json: *const c_char,
) -> *mut c_char {
    if snapshot_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(snapshot_json) = std::ffi::CStr::from_ptr(snapshot_json).to_str() else {
        return std::ptr::null_mut();
    };
    let Ok(snapshot) = serde_json::from_str::<qiyu_core::MailSnapshot>(snapshot_json) else {
        return std::ptr::null_mut();
    };
    CString::new(
        serde_json::to_string(&qiyu_core::mail_scene_for_dock(
            dock(dock_value),
            Locale::from_code(locale_value),
            &snapshot,
        ))
        .expect("mail scene serialization cannot fail"),
    )
    .expect("mail scene JSON cannot contain NUL")
    .into_raw()
}

fn dock_number(dock: Dock) -> u32 {
    match dock {
        Dock::Top => 0,
        Dock::Bottom => 1,
        Dock::Left => 2,
        Dock::Right => 3,
    }
}

/// Returns the nearest dock, or `UINT32_MAX` when the pointer is not near an edge.
#[no_mangle]
pub extern "C" fn qiyu_nearest_dock_optional(
    work_x: f32,
    work_y: f32,
    work_width: f32,
    work_height: f32,
    pointer_x: f32,
    pointer_y: f32,
) -> u32 {
    nearest_dock_optional(
        Rect::new(work_x, work_y, work_width, work_height),
        [pointer_x, pointer_y],
    )
    .map_or(u32::MAX, dock_number)
}

/// Returns the nearest dock for a pointer inside a top-left work area.
#[no_mangle]
pub extern "C" fn qiyu_nearest_dock(
    work_x: f32,
    work_y: f32,
    work_width: f32,
    work_height: f32,
    pointer_x: f32,
    pointer_y: f32,
    current_dock: u32,
) -> u32 {
    let dock = nearest_dock(
        Rect::new(work_x, work_y, work_width, work_height),
        [pointer_x, pointer_y],
        dock(current_dock),
    );
    dock_number(dock)
}

/// Computes one free-drop placement from the visible capsule's top-left origin.
#[no_mangle]
#[allow(clippy::too_many_arguments)]
pub extern "C" fn qiyu_floating_placement_json(
    work_x: f32,
    work_y: f32,
    work_width: f32,
    work_height: f32,
    x: f32,
    y: f32,
    dock_value: u32,
    scale: f32,
) -> *mut c_char {
    let fit = qiyu_core::placement::floating_placement(
        Rect::new(work_x, work_y, work_width, work_height),
        [x, y],
        dock(dock_value),
        scale,
    );
    CString::new(serde_json::to_vec(&fit).expect("placement is serializable"))
        .expect("JSON contains no NUL")
        .into_raw()
}

/// Returns a window rectangle clamped to a top-left work area.
#[no_mangle]
#[allow(clippy::too_many_arguments)]
pub extern "C" fn qiyu_clamp_window_json(
    window_x: f32,
    window_y: f32,
    window_width: f32,
    window_height: f32,
    work_x: f32,
    work_y: f32,
    work_width: f32,
    work_height: f32,
) -> *mut c_char {
    CString::new(clamp_window_json(
        window_x,
        window_y,
        window_width,
        window_height,
        work_x,
        work_y,
        work_width,
        work_height,
    ))
    .expect("clamped window JSON cannot contain NUL")
    .into_raw()
}

/// Samples a shared easing transition. `easing`: 0 linear, 1 standard,
/// 2 emphasized, 3 critically damped spring.
#[no_mangle]
#[allow(clippy::too_many_arguments)]
pub extern "C" fn qiyu_motion_value(
    start: f32,
    target: f32,
    elapsed_ms: f64,
    duration_ms: f64,
    easing: u32,
    spring_stiffness: f32,
    reduce_motion: u32,
) -> f32 {
    qiyu_core::motion_value(
        start,
        target,
        elapsed_ms,
        duration_ms,
        Easing::from_code(easing),
        spring_stiffness,
        reduce_motion != 0,
    )
}

/// Returns the remaining duration after an in-flight transition is reversed.
#[no_mangle]
pub extern "C" fn qiyu_motion_retarget_duration(
    base_duration_ms: f64,
    minimum_duration_ms: f64,
    current: f32,
    target: f32,
) -> f64 {
    retarget_duration(base_duration_ms, minimum_duration_ms, current, target)
}

/// Validates a custom theme definition and returns a structured JSON result.
///
/// # Safety
///
/// `theme_json` must be null or point to a valid NUL-terminated UTF-8 string.
#[no_mangle]
pub unsafe extern "C" fn qiyu_theme_validate_json(theme_json: *const c_char) -> *mut c_char {
    let validation = if theme_json.is_null() {
        ThemeValidation {
            valid: false,
            errors: vec!["theme JSON pointer is null".into()],
            warnings: Vec::new(),
        }
    } else {
        let raw = std::ffi::CStr::from_ptr(theme_json);
        match raw.to_str() {
            Ok(json) => qiyu_core::validate_theme_json(json),
            Err(error) => ThemeValidation {
                valid: false,
                errors: vec![format!("theme JSON is not UTF-8: {error}")],
                warnings: Vec::new(),
            },
        }
    };
    CString::new(serde_json::to_string(&validation).expect("theme validation serialization"))
        .expect("theme validation JSON cannot contain NUL")
        .into_raw()
}

/// Compares two semantic version strings.
///
/// Returns -1, 0, or 1, and `INT32_MIN` for malformed input.
///
/// # Safety
///
/// Both pointers must point to valid NUL-terminated UTF-8 strings.
#[no_mangle]
pub unsafe extern "C" fn qiyu_version_compare(left: *const c_char, right: *const c_char) -> i32 {
    if left.is_null() || right.is_null() {
        return i32::MIN;
    }
    let left = match std::ffi::CStr::from_ptr(left).to_str() {
        Ok(value) => value,
        Err(_) => return i32::MIN,
    };
    let right = match std::ffi::CStr::from_ptr(right).to_str() {
        Ok(value) => value,
        Err(_) => return i32::MIN,
    };
    match qiyu_core::compare_versions(left, right) {
        Some(Ordering::Less) => -1,
        Some(Ordering::Equal) => 0,
        Some(Ordering::Greater) => 1,
        None => i32::MIN,
    }
}

/// Returns the shared scaled panel placement for a top-left screen work area.
///
/// `dock`: 0 top, 1 bottom, 2 left, 3 right. `mode`: 0 collapsed, 1 expanded.
#[no_mangle]
#[allow(clippy::too_many_arguments)]
pub extern "C" fn qiyu_panel_scaled_json(
    work_x: f32,
    work_y: f32,
    work_width: f32,
    work_height: f32,
    dock_value: u32,
    mode_value: u32,
    scale: f32,
) -> *mut c_char {
    let work = Rect::new(work_x, work_y, work_width, work_height);
    let placement = panel_placement_scaled(work, dock(dock_value), mode(mode_value), scale);
    CString::new(
        serde_json::to_string(&placement).expect("scaled placement serialization cannot fail"),
    )
    .expect("scaled placement JSON cannot contain NUL")
    .into_raw()
}

/// Returns the shared panel placement for a top-left screen work area.
///
/// `dock`: 0 top, 1 bottom, 2 left, 3 right. `mode`: 0 collapsed, 1 expanded.
#[no_mangle]
pub extern "C" fn qiyu_panel_json(
    work_x: f32,
    work_y: f32,
    work_width: f32,
    work_height: f32,
    dock_value: u32,
    mode_value: u32,
) -> *mut c_char {
    CString::new(panel_json(
        work_x,
        work_y,
        work_width,
        work_height,
        dock_value,
        mode_value,
    ))
    .expect("placement JSON cannot contain NUL")
    .into_raw()
}

/// Releases a string returned by `qiyu_scene_json`.
///
/// # Safety
///
/// `ptr` must be a pointer returned by `qiyu_scene_json` and must not have
/// already been freed.
#[no_mangle]
pub unsafe extern "C" fn qiyu_string_free(ptr: *mut c_char) {
    if !ptr.is_null() {
        drop(CString::from_raw(ptr));
    }
}

/// Validates a versioned update manifest, including host policy, semantic
/// version and SHA-256 requirements for direct package URLs.
///
/// # Safety
/// Both pointers must be valid NUL-terminated UTF-8 strings.
#[no_mangle]
pub unsafe extern "C" fn qiyu_update_manifest_validate_json(
    manifest_json: *const c_char,
    extra_hosts: *const c_char,
) -> *mut c_char {
    if manifest_json.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(manifest) = std::ffi::CStr::from_ptr(manifest_json).to_str() else {
        return std::ptr::null_mut();
    };
    let extra_hosts = if extra_hosts.is_null() {
        ""
    } else {
        let Ok(value) = std::ffi::CStr::from_ptr(extra_hosts).to_str() else {
            return std::ptr::null_mut();
        };
        value
    };
    let result = qiyu_core::validate_update_manifest_json(manifest, extra_hosts);
    CString::new(serde_json::to_string(&result).expect("update validation serialization"))
        .expect("update validation cannot contain NUL")
        .into_raw()
}

/// Sanitizes diagnostics and caps the UTF-8 payload.
///
/// `home_paths_json` is a JSON array of local home/profile paths to replace.
/// Returns a JSON object containing `text`, `truncated`, and `redacted`.
///
/// # Safety
/// Pointers must be valid NUL-terminated UTF-8 strings.
#[no_mangle]
pub unsafe extern "C" fn qiyu_diagnostics_sanitize(
    text: *const c_char,
    home_paths_json: *const c_char,
    max_bytes: u32,
) -> *mut c_char {
    if text.is_null() {
        return std::ptr::null_mut();
    }
    let Ok(text) = std::ffi::CStr::from_ptr(text).to_str() else {
        return std::ptr::null_mut();
    };
    let home_paths = if home_paths_json.is_null() {
        Vec::new()
    } else {
        let Ok(value) = std::ffi::CStr::from_ptr(home_paths_json).to_str() else {
            return std::ptr::null_mut();
        };
        serde_json::from_str::<Vec<String>>(value).unwrap_or_default()
    };
    let result = qiyu_core::sanitize_diagnostics(
        text,
        &home_paths,
        if max_bytes == 0 {
            256 * 1024
        } else {
            max_bytes as usize
        },
    );
    CString::new(serde_json::to_string(&result).expect("diagnostics serialization"))
        .expect("sanitized diagnostics cannot contain NUL")
        .into_raw()
}

/// Returns 1 only when a URL passes the shared HTTPS host allowlist.
///
/// `extra_hosts` is a comma-separated exact-host list used by the update
/// channel. Redirects must still be blocked by the native HTTP client.
///
/// # Safety
/// All pointers must be null or valid NUL-terminated UTF-8 strings.
#[no_mangle]
pub unsafe extern "C" fn qiyu_network_url_allowed(
    url: *const c_char,
    purpose: u32,
    extra_hosts: *const c_char,
) -> u32 {
    if url.is_null() {
        return 0;
    }
    let Ok(url) = std::ffi::CStr::from_ptr(url).to_str() else {
        return 0;
    };
    let extra_hosts = if extra_hosts.is_null() {
        ""
    } else {
        let Ok(value) = std::ffi::CStr::from_ptr(extra_hosts).to_str() else {
            return 0;
        };
        value
    };
    qiyu_core::network_url_allowed(url, NetworkPurpose::from_code(purpose), extra_hosts) as u32
}

/// Returns the shared permission action. Startup callers must pass
/// `user_initiated = 0`; native shells persist `request_attempted`.
#[no_mangle]
pub extern "C" fn qiyu_permission_action(
    status: u32,
    request_attempted: u32,
    can_request: u32,
    user_initiated: u32,
) -> u32 {
    permission_action(
        PermissionStatus::from_code(status),
        request_attempted != 0,
        can_request != 0,
        user_initiated != 0,
    ) as u32
}

/// Returns the ABI version for a shell or installer to verify.
#[no_mangle]
pub extern "C" fn qiyu_abi_version() -> u32 {
    1
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn app_state_ffi_applies_commands_and_patches() {
        let initial = qiyu_app_snapshot_json();
        assert!(!initial.is_null());
        let initial = unsafe { CString::from_raw(initial) };
        let request = CString::new(r#"{"commandId":"start","command":{"type":"start"}}"#).unwrap();
        let response = unsafe { qiyu_app_command_json(initial.as_ptr(), request.as_ptr()) };
        assert!(!response.is_null());
        let response = unsafe { CString::from_raw(response) };
        let value: serde_json::Value = serde_json::from_str(response.to_str().unwrap()).unwrap();
        assert_eq!(value["ok"], true);
        assert_eq!(value["snapshot"]["runState"], "running");
        let snapshot = CString::new(value["snapshot"].to_string()).unwrap();
        let patch = CString::new(value["patch"].to_string()).unwrap();
        let restored = unsafe { qiyu_app_patch_json(initial.as_ptr(), patch.as_ptr()) };
        assert!(!restored.is_null());
        let restored = unsafe { CString::from_raw(restored) };
        let restored: serde_json::Value = serde_json::from_str(restored.to_str().unwrap()).unwrap();
        assert_eq!(restored["ok"], true);
        assert_eq!(restored["snapshot"]["revision"], 1);
        let _ = snapshot;
    }

    #[test]
    fn storage_rejects_bad_pointers_and_returns_owned_error_json() {
        let root = c"relative";
        let request = c"{}";
        unsafe {
            assert!(qiyu_storage_json(std::ptr::null(), request.as_ptr()).is_null());
            assert!(qiyu_storage_json(root.as_ptr(), std::ptr::null()).is_null());
            assert!(qiyu_storage_json(root.as_ptr(), c"\xff".as_ptr()).is_null());
            let pointer = qiyu_storage_json(root.as_ptr(), request.as_ptr());
            assert!(!pointer.is_null());
            let result = std::ffi::CStr::from_ptr(pointer).to_str().unwrap();
            assert_eq!(result, r#"{"error":"invalid"}"#);
            qiyu_string_free(pointer);
        }
    }

    #[test]
    fn scene_json_round_trips() {
        let json = scene_json(1);
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert_eq!(value["mode"], "expanded");
        assert_eq!(value["elements"][0]["id"], "surface");
    }

    #[test]
    fn compact_scene_accepts_live_activity_and_rejects_invalid_input() {
        let input =
            CString::new(r#"{"time":"21:32","title":"海岸线","playing":true,"artwork":true}"#)
                .unwrap();
        let pointer = unsafe { qiyu_glance_json(0, 1, input.as_ptr()) };
        assert!(!pointer.is_null());
        let raw = unsafe { CString::from_raw(pointer) };
        let scene: qiyu_core::Scene = serde_json::from_slice(raw.as_bytes()).unwrap();
        for value in ["海岸线", "21:32"] {
            assert!(scene
                .elements
                .iter()
                .any(|e| e.text.as_deref() == Some(value)));
        }
        assert!(scene.elements.iter().any(|e| e.id == "glance-cover"));
        let invalid = CString::new("bad").unwrap();
        assert!(unsafe { qiyu_glance_json(0, 1, invalid.as_ptr()) }.is_null());
        assert!(unsafe { qiyu_glance_json(0, 1, std::ptr::null()) }.is_null());
    }

    #[test]
    fn abi_version_is_stable() {
        assert_eq!(qiyu_abi_version(), 1);
    }

    #[test]
    fn free_placement_reports_no_dock() {
        assert_eq!(
            qiyu_nearest_dock_optional(0.0, 0.0, 1600.0, 900.0, 800.0, 450.0),
            u32::MAX
        );
    }

    #[test]
    fn docked_scene_json_matches_the_dock() {
        let json = scene_for_dock_json(0, 1);
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert_eq!(value["elements"][0]["y"], 428.0);
    }

    #[test]
    fn module_scene_json_changes_module_content() {
        let focus = scene_for_dock_module_json(1, 0, IslandModule::Focus.code(), 0);
        let value: serde_json::Value = serde_json::from_str(&focus).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "focus-time-large"));
    }

    #[test]
    fn localized_scene_json_returns_chinese_copy() {
        let json = scene_for_dock_module_localized_json(
            1,
            0,
            IslandModule::Music.code(),
            0,
            Locale::ZhCn.code(),
        );
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["text"] == "暂无播放"));
    }

    #[test]
    fn configured_module_scene_respects_order_and_visibility() {
        let preferences = CString::new(
            r#"{"modules":[{"module":"shelf","enabled":true},{"module":"music","enabled":true},{"module":"focus","enabled":false},{"module":"tasks","enabled":false},{"module":"today","enabled":false}]}"#,
        )
        .unwrap();
        let output = unsafe {
            qiyu_scene_for_dock_module_configured_json(
                1,
                0,
                IslandModule::Shelf.code(),
                0,
                Locale::En.code(),
                preferences.as_ptr(),
            )
        };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        let elements = value["elements"].as_array().unwrap();
        let shelf = elements
            .iter()
            .find(|element| element["id"] == "shelf")
            .unwrap();
        let music = elements
            .iter()
            .find(|element| element["id"] == "music")
            .unwrap();
        assert!(shelf["x"].as_f64().unwrap() < music["x"].as_f64().unwrap());
        assert!(!elements.iter().any(|element| element["id"] == "focus"));
    }

    #[test]
    fn shelf_scene_json_contains_copy_pin_and_delete_actions() {
        let snapshot = CString::new(
            r#"{"items":[{"id":"c1","text":"cargo test --workspace","pinned":true},{"id":"c2","text":"https://example.com","pinned":false}]}"#,
        )
        .unwrap();
        let output = unsafe { qiyu_shelf_scene_for_dock_json(0, 0, snapshot.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "shelf-copy-0"));
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "shelf-pin-1"));
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "shelf-delete-1"));
    }

    #[test]
    fn mail_scene_json_contains_code_and_messages() {
        let snapshot = CString::new(
            r#"{"state":"ready","accountLabel":"me@example.com","messages":[{"id":"m1","from":"GitHub","subject":"Your verification code","snippet":"Use 482193 to sign in","receivedLabel":"12:40","unread":true,"verificationCode":"482193"}],"verificationCode":"482193"}"#,
        )
        .unwrap();
        let output = unsafe { qiyu_mail_scene_for_dock_json(0, 1, snapshot.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "mail-code"));
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "mail-subject-0"));
    }

    #[test]
    fn mail_fetch_rejects_invalid_config_without_network() {
        let config = CString::new(r#"{"host":"https://invalid","port":993,"username":"me","password":"secret","mailbox":"INBOX"}"#)
            .unwrap();
        let output = unsafe { qiyu_mail_fetch_json(config.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["error"]
            .as_str()
            .unwrap()
            .contains("without a URL scheme"));
        assert!(!value["error"].as_str().unwrap().contains("secret"));
    }

    #[test]
    fn semantic_version_comparison_round_trips_through_the_abi() {
        let left = CString::new("0.1.0").unwrap();
        let right = CString::new("0.2.0").unwrap();
        assert_eq!(
            unsafe { qiyu_version_compare(left.as_ptr(), right.as_ptr()) },
            -1
        );
        assert_eq!(
            unsafe { qiyu_version_compare(right.as_ptr(), left.as_ptr()) },
            1
        );
    }

    #[test]
    fn media_scene_json_uses_dynamic_metadata() {
        let session = CString::new(
            "{\"id\":\"system\",\"source\":\"Spotify\",\"title\":\"Track\",\"artist\":\"Artist\",\"durationMs\":1000,\"positionMs\":500,\"state\":\"playing\",\"canPrevious\":true,\"canNext\":true}",
        )
        .unwrap();
        let output = unsafe { qiyu_media_scene_for_dock_json(0, 0, session.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["text"] == "Track"));
    }

    #[test]
    fn media_scene_json_rejects_invalid_session_json() {
        let invalid = CString::new("{not-json}").unwrap();
        let output = unsafe { qiyu_media_scene_for_dock_json(0, 0, invalid.as_ptr()) };
        assert!(output.is_null());
    }

    #[test]
    fn lyrics_json_returns_normalized_timeline() {
        let lrc = CString::new("[00:01.00]One\n[00:03.00]Two").unwrap();
        let output = unsafe { qiyu_lyrics_timeline_json(lrc.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert_eq!(value[0]["timeMs"], 1000.0);
        assert_eq!(value[1]["text"], "Two");
    }

    #[test]
    fn notification_scene_json_contains_persistent_banner() {
        let snapshot = CString::new(
            "{\"items\":[{\"id\":\"n1\",\"sourceId\":\"com.tencent.xinwechat\",\"appName\":\"微信\",\"title\":\"Alice\",\"body\":\"Hello\",\"receivedAtMs\":1,\"priority\":\"high\",\"hasAppIcon\":false}],\"previewMode\":\"full\",\"doNotDisturb\":false}",
        )
        .unwrap();
        let output = unsafe { qiyu_notification_scene_for_dock_json(0, 1, snapshot.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "notification-surface"));
    }

    #[test]
    fn wireless_scene_json_contains_three_battery_parts() {
        let snapshot = CString::new(
            "{\"devices\":[{\"id\":\"airpods\",\"name\":\"AirPods Pro\",\"kind\":\"earbuds\",\"connected\":true,\"batteryParts\":[{\"id\":\"left\",\"label\":\"L\",\"level\":82},{\"id\":\"right\",\"label\":\"R\",\"level\":77},{\"id\":\"case\",\"label\":\"Case\",\"level\":61}]}],\"bluetoothAvailable\":true}",
        )
        .unwrap();
        let output = unsafe { qiyu_wireless_scene_for_dock_json(0, 0, snapshot.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "wireless-battery-label-2"));
    }

    #[test]
    fn telemetry_and_temporal_json_use_live_values() {
        let snapshot = CString::new(
            "{\"cpuPercent\":18.0,\"gpuPercent\":42.0,\"memoryUsedBytes\":8589934592,\"memoryTotalBytes\":17179869184,\"networkRxBps\":2097152,\"networkTxBps\":1024,\"temperatureC\":52.0,\"dateLabel\":\"Dec 12\",\"lunarLabel\":\"Winter\",\"solarTerm\":\"Solstice\"}",
        )
        .unwrap();
        let telemetry = unsafe { qiyu_telemetry_scene_for_dock_json(0, 0, snapshot.as_ptr()) };
        assert!(!telemetry.is_null());
        let raw = unsafe { CString::from_raw(telemetry) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "telemetry-value-0"));

        let temporal = unsafe { qiyu_temporal_scene_for_dock_json(0, 0, snapshot.as_ptr()) };
        assert!(!temporal.is_null());
        let raw = unsafe { CString::from_raw(temporal) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "temporal-line"));
    }

    #[test]
    fn today_json_contains_weather_and_calendar() {
        let snapshot = CString::new(
            "{\"weather\":{\"location\":\"Shanghai\",\"temperatureC\":18,\"apparentC\":17,\"humidity\":62,\"windKph\":12,\"highC\":21,\"lowC\":13,\"weatherCode\":1,\"hourly\":[{\"time\":\"10:00\",\"temperatureC\":18,\"weatherCode\":1}]},\"calendar\":{\"authorized\":true,\"entries\":[{\"id\":\"e1\",\"title\":\"Review\",\"timeLabel\":\"14:00\",\"allDay\":false}]}}",
        )
        .unwrap();
        let output = unsafe { qiyu_today_scene_for_dock_json(0, 0, snapshot.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["text"] == "Review"));
    }

    #[test]
    fn productivity_json_contains_task_and_focus_controls() {
        let snapshot = CString::new(
            "{\"tasks\":[{\"id\":\"t1\",\"title\":\"Review\",\"dueLabel\":\"16:00\",\"completed\":false}],\"focus\":{\"phase\":\"focus\",\"remainingSeconds\":900,\"totalSeconds\":1500}}",
        )
        .unwrap();
        let tasks = unsafe { qiyu_tasks_scene_for_dock_json(0, 0, snapshot.as_ptr()) };
        let focus = unsafe { qiyu_focus_scene_for_dock_json(0, 0, snapshot.as_ptr()) };
        assert!(!tasks.is_null());
        assert!(!focus.is_null());
        let tasks = unsafe { CString::from_raw(tasks) };
        let focus = unsafe { CString::from_raw(focus) };
        let tasks: serde_json::Value = serde_json::from_str(tasks.to_str().unwrap()).unwrap();
        let focus: serde_json::Value = serde_json::from_str(focus.to_str().unwrap()).unwrap();
        assert!(tasks["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "task-toggle-0"));
        assert!(focus["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "focus-toggle-hit"));
    }

    #[test]
    fn mascot_scene_json_contains_expression_parts() {
        let json = mascot_scene_json(0, MascotExpression::Happy.code(), 0.09);
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert_eq!(value["mode"], "expanded");
        assert!(value["elements"]
            .as_array()
            .unwrap()
            .iter()
            .any(|element| element["id"] == "mascot-head"));
    }

    #[test]
    fn motion_value_uses_shared_endpoints_and_reduced_motion() {
        assert_eq!(qiyu_motion_value(0.0, 1.0, 0.0, 260.0, 3, 7.0, 0), 0.0);
        assert_eq!(qiyu_motion_value(0.0, 1.0, 260.0, 260.0, 3, 7.0, 0), 1.0);
        assert_eq!(qiyu_motion_value(0.2, 1.0, 0.0, 260.0, 3, 7.0, 1), 1.0);
    }

    #[test]
    fn motion_retarget_duration_honors_the_shared_minimum() {
        let duration = qiyu_motion_retarget_duration(260.0, 72.0, 0.99, 1.0);
        assert!((duration - 72.0).abs() < 0.001);
    }

    #[test]
    fn theme_validation_round_trips_through_the_abi() {
        let json = CString::new("{\"name\":\"Mine\",\"colors\":{}}").unwrap();
        let output = unsafe { qiyu_theme_validate_json(json.as_ptr()) };
        assert!(!output.is_null());
        let raw = unsafe { CString::from_raw(output) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert_eq!(value["valid"], false);
        assert!(value["errors"].as_array().unwrap().len() >= 9);
    }

    #[test]
    fn window_clamp_json_keeps_window_inside_work_area() {
        let json = clamp_window_json(-20.0, -20.0, 760.0, 480.0, 0.0, 0.0, 1920.0, 1080.0);
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert_eq!(value["x"], 0.0);
        assert_eq!(value["y"], 0.0);
    }

    #[test]
    fn scaled_panel_json_returns_scaled_geometry() {
        let json = qiyu_panel_scaled_json(0.0, 0.0, 1920.0, 1080.0, 0, 1, 1.2);
        assert!(!json.is_null());
        let raw = unsafe { CString::from_raw(json) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        let window_width = value["window"]["width"].as_f64().unwrap();
        let island_width = value["island"]["width"].as_f64().unwrap();
        assert!((window_width - 912.0).abs() < 0.01);
        assert!((island_width - 499.2).abs() < 0.01);
    }

    #[test]
    fn panel_json_returns_shared_placement() {
        let json = panel_json(100.0, 40.0, 1600.0, 900.0, 0, 1);
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert_eq!(value["dock"], "top");
        assert_eq!(value["window"]["width"], 760.0);
        assert_eq!(value["island"]["width"], 416.0);
    }
    #[test]
    fn permission_policy_round_trips_through_abi() {
        assert_eq!(
            qiyu_permission_action(0, 0, 1, 1),
            qiyu_core::PermissionAction::Request as u32
        );
        assert_eq!(
            qiyu_permission_action(0, 1, 1, 1),
            qiyu_core::PermissionAction::OpenSettings as u32
        );
        assert_eq!(
            qiyu_permission_action(0, 0, 1, 0),
            qiyu_core::PermissionAction::None as u32
        );
        assert_eq!(
            qiyu_permission_action(3, 0, 1, 1),
            qiyu_core::PermissionAction::None as u32
        );
    }
    #[test]
    fn network_policy_round_trips_through_abi() {
        let allowed = c"https://api.open-meteo.com/v1/forecast";
        let blocked = c"http://api.open-meteo.com/v1/forecast";
        let extra = c"updates.example.com";
        assert_eq!(
            unsafe { qiyu_network_url_allowed(allowed.as_ptr(), 0, std::ptr::null()) },
            1
        );
        assert_eq!(
            unsafe { qiyu_network_url_allowed(blocked.as_ptr(), 0, std::ptr::null()) },
            0
        );
        let custom = c"https://updates.example.com/qiyu.json";
        assert_eq!(
            unsafe { qiyu_network_url_allowed(custom.as_ptr(), 2, extra.as_ptr()) },
            1
        );
        assert_eq!(
            unsafe { qiyu_network_url_allowed(std::ptr::null(), 0, std::ptr::null()) },
            0
        );
    }
    #[test]
    fn diagnostics_sanitizer_round_trips_through_abi() {
        let text = c"home /Users/alice password=secret";
        let homes = c"[\"/Users/alice\"]";
        let pointer = unsafe { qiyu_diagnostics_sanitize(text.as_ptr(), homes.as_ptr(), 1024) };
        assert!(!pointer.is_null());
        let raw = unsafe { CString::from_raw(pointer) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert_eq!(value["text"], "home ~ password=[redacted]");
        assert_eq!(value["redacted"], true);
    }
    #[test]
    fn update_manifest_validation_round_trips_through_abi() {
        let hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        let json = CString::new(format!(
            r#"{{"version":"0.2.0","url":"https://github.com/example/Qiyu.dmg","sha256":"{hash}","size":123}}"#
        ))
        .unwrap();
        let pointer =
            unsafe { qiyu_update_manifest_validate_json(json.as_ptr(), std::ptr::null()) };
        assert!(!pointer.is_null());
        let raw = unsafe { CString::from_raw(pointer) };
        let value: serde_json::Value = serde_json::from_str(raw.to_str().unwrap()).unwrap();
        assert_eq!(value["valid"], true);
        assert_eq!(value["artifactUrl"], true);
        assert_eq!(
            unsafe { qiyu_update_manifest_validate_json(std::ptr::null(), std::ptr::null()) },
            std::ptr::null_mut()
        );
    }
}

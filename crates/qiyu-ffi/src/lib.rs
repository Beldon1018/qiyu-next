//! Minimal C ABI for native shells. The ABI returns an owned UTF-8 JSON scene;
//! callers must release it with `qiyu_string_free`.

use std::ffi::CString;
use std::os::raw::c_char;

use qiyu_core::{panel_placement, scene, Dock, IslandMode, Rect};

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

/// Returns an owned NUL-terminated JSON string. `mode`: 0 collapsed, 1 expanded.
#[no_mangle]
pub extern "C" fn qiyu_scene_json(mode: u32) -> *mut c_char {
    CString::new(scene_json(mode))
        .expect("scene JSON cannot contain NUL")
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

/// Returns the ABI version for a shell or installer to verify.
#[no_mangle]
pub extern "C" fn qiyu_abi_version() -> u32 {
    1
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn scene_json_round_trips() {
        let json = scene_json(1);
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert_eq!(value["mode"], "expanded");
        assert_eq!(value["elements"][0]["id"], "surface");
    }

    #[test]
    fn abi_version_is_stable() {
        assert_eq!(qiyu_abi_version(), 1);
    }

    #[test]
    fn panel_json_returns_shared_placement() {
        let json = panel_json(100.0, 40.0, 1600.0, 900.0, 0, 1);
        let value: serde_json::Value = serde_json::from_str(&json).unwrap();
        assert_eq!(value["dock"], "top");
        assert_eq!(value["window"]["width"], 760.0);
        assert_eq!(value["island"]["width"], 720.0);
    }
}

//! Minimal C ABI for native shells. The ABI returns an owned UTF-8 JSON scene;
//! callers must release it with `qiyu_string_free`.

use std::ffi::CString;
use std::os::raw::c_char;

use qiyu_core::{scene, IslandMode};

fn scene_json(mode: u32) -> String {
    let mode = if mode == 0 {
        IslandMode::Collapsed
    } else {
        IslandMode::Expanded
    };
    serde_json::to_string(&scene(mode)).expect("scene serialization cannot fail")
}

/// Returns an owned NUL-terminated JSON string. `mode`: 0 collapsed, 1 expanded.
#[no_mangle]
pub extern "C" fn qiyu_scene_json(mode: u32) -> *mut c_char {
    CString::new(scene_json(mode))
        .expect("scene JSON cannot contain NUL")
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
}

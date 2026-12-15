use std::env;
use std::fs;
use std::path::{Path, PathBuf};

fn main() {
    let manifest = PathBuf::from(env::var("CARGO_MANIFEST_DIR").unwrap());
    let native = manifest.join("native");
    let target_os = env::var("CARGO_CFG_TARGET_OS").unwrap_or_default();
    println!("cargo:rerun-if-changed={}", native.display());

    match target_os.as_str() {
        "windows" => {
            let dll = native.join("qiyu_ffi.dll");
            let import_lib = native.join("qiyu_ffi.lib");
            if !dll.is_file() || !import_lib.is_file() {
                panic!("qiyu-next Windows backend artifacts are missing; run scripts/prepare-windows-shell-backend.ps1 -Release");
            }
            println!("cargo:rustc-link-search=native={}", native.display());
            println!("cargo:rustc-link-lib=qiyu_ffi");
            println!("cargo:rerun-if-changed={}", dll.display());
            println!("cargo:rerun-if-changed={}", import_lib.display());
            copy_to_profile(&dll, "qiyu_ffi.dll");
        }
        "macos" => {
            let dylib = native.join("libqiyu_ffi.dylib");
            if !dylib.is_file() {
                panic!("qiyu-next macOS backend library is missing; run scripts/prepare-macos-shell-backend.sh");
            }
            println!("cargo:rustc-link-search=native={}", native.display());
            // Dynamic linking mirrors qiyu_ffi.dll on Windows and avoids duplicating
            // bundled SQLite symbols with the shell's own rusqlite dependency.
            println!("cargo:rustc-link-lib=dylib=qiyu_ffi");
            println!("cargo:rerun-if-changed={}", dylib.display());
            copy_to_profile(&dylib, "libqiyu_ffi.dylib");
        }
        _ => {}
    }
}

fn copy_to_profile(source: &Path, filename: &str) {
    let Ok(out) = env::var("OUT_DIR") else { return };
    let out = PathBuf::from(out);
    let Some(profile) = out.ancestors().nth(3) else {
        return;
    };
    for dir in [
        profile.to_path_buf(),
        profile.join("deps"),
        profile.join("examples"),
    ] {
        if dir.is_dir() {
            let _ = fs::copy(source, dir.join(filename));
        }
    }
}

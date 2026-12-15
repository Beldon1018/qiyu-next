//! 桥接层：通过 qiyu-next 新后端导出的稳定 C ABI（Windows `qiyu_ffi.dll` / macOS `libqiyu_ffi.dylib`）访问数据。
//!
//! 提供类型化的文档存取与备份导出/导入，供桌面壳的设置同步与数据迁移使用。

use serde_json::{json, Value};
use std::ffi::{CStr, CString};
use std::os::raw::c_char;
use std::path::Path;

extern "C" {
    fn qiyu_abi_version() -> u32;
    fn qiyu_storage_json(root: *const c_char, request: *const c_char) -> *mut c_char;
    fn qiyu_string_free(ptr: *mut c_char);
}

pub const KIND_SETTINGS: &str = "settings";
pub const KIND_THEME: &str = "theme";
pub const KIND_PRODUCTIVITY: &str = "productivity";
pub const KIND_CLIPBOARD: &str = "clipboard";

pub fn abi_version() -> u32 {
    unsafe { qiyu_abi_version() }
}

/// 调用一次存储接口，返回原始 JSON 文本。
pub fn storage_raw(root: &Path, request: &str) -> String {
    let Ok(root_c) = CString::new(root.to_string_lossy().as_bytes()) else {
        return json!({"error":"invalid"}).to_string();
    };
    let Ok(req_c) = CString::new(request) else {
        return json!({"error":"invalid"}).to_string();
    };
    unsafe {
        let ptr = qiyu_storage_json(root_c.as_ptr(), req_c.as_ptr());
        if ptr.is_null() {
            return json!({"error":"unavailable"}).to_string();
        }
        let text = CStr::from_ptr(ptr).to_string_lossy().into_owned();
        qiyu_string_free(ptr);
        text
    }
}

fn call(root: &Path, request: Value) -> Result<Value, String> {
    let raw = storage_raw(root, &request.to_string());
    let reply: Value = serde_json::from_str(&raw).map_err(|_| "invalid reply".to_string())?;
    match reply.get("error").and_then(Value::as_str) {
        Some(code) => Err(code.to_string()),
        None => Ok(reply),
    }
}

#[derive(Clone, Debug, PartialEq)]
pub struct StoredDoc {
    pub revision: i64,
    pub value: Option<Value>,
}

pub fn load(root: &Path, kind: &str) -> Result<StoredDoc, String> {
    let reply = call(root, json!({"op":"load","kind":kind}))?;
    Ok(StoredDoc {
        revision: reply.get("revision").and_then(Value::as_i64).unwrap_or(0),
        value: reply.get("value").cloned().filter(|v| !v.is_null()),
    })
}

/// 保存文档；返回新的 revision。revision=0 表示首次写入。
pub fn save(root: &Path, kind: &str, revision: i64, value: Value) -> Result<i64, String> {
    let reply = call(root, json!({"op":"save","kind":kind,"revision":revision,"value":value}))?;
    Ok(reply.get("revision").and_then(Value::as_i64).unwrap_or(revision + 1))
}

pub fn export_backup(root: &Path) -> Result<Value, String> {
    call(root, json!({"op":"exportBackup"}))
}

pub fn import_backup(root: &Path, backup: Value) -> Result<(), String> {
    call(root, json!({"op":"importBackup","backup":backup}))?;
    Ok(())
}

/// 启动探针：用真实 SQLite 加载验证新后端可用。
pub fn probe(root: &Path) -> String {
    let probe_dir = root.join("next-backend-probe");
    if std::fs::create_dir_all(&probe_dir).is_err() {
        return "qiyu-next backend: probe dir unavailable".into();
    }
    match load(&probe_dir, KIND_SETTINGS) {
        Ok(doc) => format!(
            "qiyu-next backend: linked via FFI (abi={}), sqlite schema ok (revision={})",
            abi_version(),
            doc.revision
        ),
        Err(code) => format!("qiyu-next backend: unavailable (abi={}, {code})", abi_version()),
    }
}
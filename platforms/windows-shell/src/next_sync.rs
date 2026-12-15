//! qiyu-next 存储后端同步（Windows / macOS）。
//!
//! 壳自己的 settings.txt 仍是完整设置的载体；产品级共享偏好（停靠、缩放、形态、
//! 语言、形象、通知、健康提醒）同时镜像到 qiyu-next 的 SQLite settings 文档，
//! 与 WPF/Swift 壳共享同一份数据（Windows：%LOCALAPPDATA%\\QiyuNext；
//! macOS：~/Library/Application Support/QiyuNext）。

use crate::locale::Language;
use crate::model::{Dock, IslandShape, Settings};
use qiyu_backend_bridge as bridge;
use serde_json::{json, Map, Value};
use std::path::{Path, PathBuf};

const SYNC_ENV: &str = "QIYU_NEXT_SYNC";
const ROOT_ENV: &str = "QIYU_NEXT_DATA_DIR";
const MAX_BACKUP_BYTES: u64 = 8 * 1024 * 1024;

/// 与 qiyu-next 其他壳一致的数据根目录（可用 QIYU_NEXT_DATA_DIR 覆盖）：
/// Windows `%LOCALAPPDATA%\\QiyuNext`，macOS `~/Library/Application Support/QiyuNext`。
pub(crate) fn shared_root() -> Option<PathBuf> {
    if let Some(value) = std::env::var_os(ROOT_ENV) {
        let path = PathBuf::from(value);
        return Some(if path.is_absolute() { path } else { std::env::current_dir().ok()?.join(path) });
    }
    #[cfg(windows)]
    {
        let local = std::env::var_os("LOCALAPPDATA")?;
        return Some(PathBuf::from(local).join("QiyuNext"));
    }
    #[cfg(target_os = "macos")]
    {
        let home = std::env::var_os("HOME")?;
        return Some(PathBuf::from(home).join("Library/Application Support/QiyuNext"));
    }
    #[cfg(not(any(windows, target_os = "macos")))]
    {
        None
    }
}

fn enabled() -> bool {
    if cfg!(test) {
        return false;
    }
    !matches!(std::env::var(SYNC_ENV).as_deref(), Ok("0" | "off" | "false"))
}

#[derive(Clone, Debug, Default, PartialEq)]
pub(crate) struct SharedPrefs {
    pub dock: Option<String>,
    pub scale: Option<f64>,
    pub notch: Option<bool>,
    pub minimal_notch: Option<bool>,
    pub language: Option<String>,
    pub mascot: Option<String>,
    pub notification_enabled: Option<bool>,
    pub notification_preview: Option<String>,
    pub stand_reminders: Option<bool>,
    pub water_reminders: Option<bool>,
}

fn language_key(language: Language) -> &'static str {
    match language {
        Language::English => "english",
        Language::Chinese => "simplifiedChinese",
    }
}

pub(crate) fn prefs_from_settings(s: &Settings) -> SharedPrefs {
    let notch = s.island_shape == IslandShape::Notch;
    SharedPrefs {
        dock: Some(s.dock.key().to_string()),
        scale: Some((crate::model::island_size_value(s.island_size) as f64 / 100.0).clamp(0.8, 1.4)),
        notch: Some(notch),
        minimal_notch: Some(notch && s.minimal),
        language: Some(language_key(s.language).to_string()),
        mascot: Some(if s.pet { "adaptive" } else { "hidden" }.to_string()),
        notification_enabled: Some(s.notifications),
        notification_preview: Some(if s.notification_preview { "full" } else { "hidden" }.to_string()),
        stand_reminders: Some(s.sit_remind),
        water_reminders: Some(s.water_minutes > 0),
    }
}

pub(crate) fn prefs_from_value(value: &Value) -> SharedPrefs {
    let get_str = |key: &str| value.get(key).and_then(Value::as_str).map(str::to_string);
    let get_bool = |key: &str| value.get(key).and_then(Value::as_bool);
    SharedPrefs {
        dock: get_str("dock"),
        scale: value.get("scale").and_then(Value::as_f64),
        notch: get_bool("notch"),
        minimal_notch: get_bool("minimalNotch"),
        language: get_str("language"),
        mascot: get_str("mascot"),
        notification_enabled: get_bool("notificationEnabled"),
        notification_preview: get_str("notificationPreview"),
        stand_reminders: get_bool("standRemindersEnabled"),
        water_reminders: get_bool("waterRemindersEnabled"),
    }
}

pub(crate) fn apply_prefs(prefs: &SharedPrefs, s: &mut Settings) {
    if let Some(dock) = prefs.dock.as_deref() {
        s.dock = Dock::parse(dock);
    }
    if let Some(scale) = prefs.scale {
        if scale.is_finite() {
            s.island_size = crate::model::island_size_value((scale * 100.0).round() as u32);
        }
    }
    if let Some(notch) = prefs.notch {
        s.island_shape = if notch { IslandShape::Notch } else { IslandShape::Pill };
        if !notch {
            s.minimal = false;
        }
    }
    if let Some(minimal) = prefs.minimal_notch {
        if s.island_shape == IslandShape::Notch {
            s.minimal = minimal;
        }
    }
    match prefs.language.as_deref() {
        Some("english") => s.language = Language::English,
        Some("simplifiedChinese") => s.language = Language::Chinese,
        _ => {}
    }
    match prefs.mascot.as_deref() {
        Some("hidden") => s.pet = false,
        Some(_) => s.pet = true,
        None => {}
    }
    if let Some(enabled) = prefs.notification_enabled {
        s.notifications = enabled;
    }
    if let Some(preview) = prefs.notification_preview.as_deref() {
        s.notification_preview = !matches!(preview, "hidden" | "titleOnly");
    }
    if let Some(stand) = prefs.stand_reminders {
        s.sit_remind = stand;
    }
    if let Some(water) = prefs.water_reminders {
        if water {
            if s.water_minutes == 0 {
                s.water_minutes = 60;
            }
        } else {
            s.water_minutes = 0;
        }
    }
}

/// qiyu-next settings 文档的完整默认值（契约要求全字段，且 deny_unknown_fields）。
pub(crate) fn default_document() -> Value {
    json!({
        "dock": "top",
        "scale": 1.0,
        "frameRateLimit": 60,
        "notch": false,
        "minimalNotch": false,
        "placement": Value::Null,
        "reduceMotion": "automatic",
        "mascot": "adaptive",
        "language": "system",
        "onboardingCompleted": false,
        "notificationEnabled": false,
        "notificationPreview": "full",
        "notificationDnd": false,
        "weatherCity": "上海",
        "calendarEnabled": false,
        "waterRemindersEnabled": false,
        "standRemindersEnabled": false,
        "moduleOrder": Value::Null,
        "moduleEnabled": Value::Null,
        "mailHost": "",
        "mailPort": 993,
        "mailUsername": "",
        "mailMailbox": "INBOX"
    })
}

/// 在已有文档上只覆盖共享字段，保留 WPF 壳写入的其它设置。
pub(crate) fn merge_into_value(existing: Option<Value>, s: &Settings) -> Value {
    let mut document = match existing {
        Some(Value::Object(map)) => Value::Object(map),
        _ => default_document(),
    };
    let prefs = prefs_from_settings(s);
    if let Some(map) = document.as_object_mut() {
        if let Some(dock) = prefs.dock {
            map.insert("dock".into(), Value::String(dock));
        }
        if let Some(scale) = prefs.scale {
            map.insert("scale".into(), json!(scale));
        }
        if let Some(notch) = prefs.notch {
            map.insert("notch".into(), json!(notch));
        }
        if let Some(minimal) = prefs.minimal_notch {
            map.insert("minimalNotch".into(), json!(minimal));
        }
        if let Some(language) = prefs.language {
            map.insert("language".into(), Value::String(language));
        }
        if let Some(mascot) = prefs.mascot {
            map.insert("mascot".into(), Value::String(mascot));
        }
        if let Some(enabled) = prefs.notification_enabled {
            map.insert("notificationEnabled".into(), json!(enabled));
        }
        if let Some(preview) = prefs.notification_preview {
            map.insert("notificationPreview".into(), Value::String(preview));
        }
        if let Some(stand) = prefs.stand_reminders {
            map.insert("standRemindersEnabled".into(), json!(stand));
        }
        if let Some(water) = prefs.water_reminders {
            map.insert("waterRemindersEnabled".into(), json!(water));
        }
    }
    document
}

/// 启动时把新后端里的共享偏好叠加到壳设置上（存储里有才覆盖，避免默认值反向污染）。
pub(crate) fn apply_from_store(s: &mut Settings) {
    if !enabled() {
        return;
    }
    let Some(root) = shared_root() else {
        return;
    };
    let Ok(document) = bridge::load(&root, bridge::KIND_SETTINGS) else {
        return;
    };
    let Some(value) = document.value else {
        return;
    };
    apply_prefs(&prefs_from_value(&value), s);
}

/// 壳设置保存时，把共享字段镜像进新后端（乐观并发 + 冲突重试）。
pub(crate) fn persist(s: &Settings) {
    if !enabled() {
        return;
    }
    let Some(root) = shared_root() else {
        return;
    };
    for _ in 0..2 {
        let document = bridge::load(&root, bridge::KIND_SETTINGS).unwrap_or(bridge::StoredDoc {
            revision: 0,
            value: None,
        });
        let merged = merge_into_value(document.value, s);
        if bridge::save(&root, bridge::KIND_SETTINGS, document.revision, merged).is_ok() {
            return;
        }
    }
}

pub fn export_backup_file(path: &Path) -> Result<usize, String> {
    let root = shared_root().ok_or("找不到 qiyu-next 数据目录")?;
    let backup = bridge::export_backup(&root)?;
    let bytes = serde_json::to_vec_pretty(&backup).map_err(|_| "备份序列化失败".to_string())?;
    if let Some(parent) = path.parent() {
        if !parent.as_os_str().is_empty() {
            std::fs::create_dir_all(parent).map_err(|_| "无法创建备份目录".to_string())?;
        }
    }
    std::fs::write(path, &bytes).map_err(|_| "无法写入备份文件".to_string())?;
    Ok(bytes.len())
}

pub fn import_backup_file(path: &Path) -> Result<(), String> {
    let root = shared_root().ok_or("找不到 qiyu-next 数据目录")?;
    let meta = std::fs::metadata(path).map_err(|_| "无法读取备份文件".to_string())?;
    if meta.len() > MAX_BACKUP_BYTES {
        return Err("备份文件过大".into());
    }
    let raw = std::fs::read(path).map_err(|_| "无法读取备份文件".to_string())?;
    let backup: Value = serde_json::from_slice(&raw).map_err(|_| "备份不是有效的 JSON".to_string())?;
    bridge::import_backup(&root, backup)
}

/// 钩子链路自测：走 Settings::save / Settings::load 的真实路径（需要 QIYU_DATA_DIR 指向临时目录）。
pub fn hook_self_test() -> Result<String, String> {
    let mut settings = Settings::default();
    settings.dock = Dock::Left;
    settings.island_size = 120;
    settings.language = Language::English;
    settings.save();
    let loaded = Settings::load();
    let problems = [
        (loaded.dock == Dock::Left, "dock"),
        (crate::model::island_size_value(loaded.island_size) == 120, "scale"),
        (loaded.language == Language::English, "language"),
    ];
    for (ok, name) in problems {
        if !ok {
            return Err(format!("钩子链路回读失败：{name}"));
        }
    }
    Ok("hook sync ok (dock/scale/language 已通过 SQLite 往返)".into())
}

/// 端到端自测：真实 FFI + SQLite 写入/读回一次共享设置。
pub fn self_test(root: &Path) -> Result<String, String> {
    let document = bridge::load(root, bridge::KIND_SETTINGS)?;
    let settings = Settings::default();
    let merged = merge_into_value(document.value, &settings);
    let revision = bridge::save(root, bridge::KIND_SETTINGS, document.revision, merged)?;
    let reloaded = bridge::load(root, bridge::KIND_SETTINGS)?;
    let value = reloaded.value.ok_or("自测读回为空".to_string())?;
    let stored = prefs_from_value(&value);
    let expected = prefs_from_settings(&settings);
    if stored != expected {
        return Err(format!("共享字段回读不一致: {stored:?} != {expected:?}"));
    }
    Ok(format!(
        "selftest ok revision={revision} dock={} scale={:?}",
        value.get("dock").and_then(Value::as_str).unwrap_or("?"),
        value.get("scale").and_then(Value::as_f64)
    ))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn roundtrip_keeps_shared_fields() {
        let mut s = Settings::default();
        s.dock = Dock::Left;
        s.island_shape = IslandShape::Notch;
        s.minimal = true;
        s.island_size = 120;
        s.language = Language::English;
        s.pet = false;
        s.notifications = true;
        s.notification_preview = false;
        s.sit_remind = true;
        s.water_minutes = 90;
        let merged = merge_into_value(None, &s);
        let prefs = prefs_from_value(&merged);
        assert_eq!(prefs, prefs_from_settings(&s));
    }

    #[test]
    fn apply_overrides_shell_settings() {
        let mut s = Settings::default();
        let prefs = SharedPrefs {
            dock: Some("bottom".into()),
            scale: Some(1.4),
            notch: Some(false),
            minimal_notch: Some(true),
            language: Some("english".into()),
            mascot: Some("hidden".into()),
            notification_enabled: Some(true),
            notification_preview: Some("hidden".into()),
            stand_reminders: Some(true),
            water_reminders: Some(true),
        };
        apply_prefs(&prefs, &mut s);
        assert_eq!(s.dock, Dock::Bottom);
        assert_eq!(crate::model::island_size_value(s.island_size), 140);
        assert_eq!(s.island_shape, IslandShape::Pill);
        assert!(!s.minimal, "胶囊形态下不应保留极简刘海");
        assert_eq!(s.language, Language::English);
        assert!(!s.pet);
        assert!(s.notifications);
        assert!(!s.notification_preview);
        assert!(s.sit_remind);
        assert!(s.water_minutes > 0);
    }

    #[test]
    fn merge_preserves_unmapped_document_fields() {
        let existing = json!({"mailHost":"imap.example.com","notificationDnd":true,"scale":0.9});
        let s = Settings::default();
        let merged = merge_into_value(Some(existing), &s);
        assert_eq!(merged.get("mailHost").and_then(Value::as_str), Some("imap.example.com"));
        assert_eq!(merged.get("notificationDnd").and_then(Value::as_bool), Some(true));
    }
}
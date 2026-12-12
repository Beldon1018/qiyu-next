use crate::model::Document;
use crate::{backup, Error};
use rusqlite::{params, Connection, OptionalExtension, TransactionBehavior};
use serde::{Deserialize, Serialize};
use serde_json::{json, Value};
use std::collections::BTreeMap;
use std::fs;
use std::path::{Path, PathBuf};
use std::time::{SystemTime, UNIX_EPOCH};

const MARKER_KEY: &str = "legacy_qiyu_migration_v1";
const MAX_SETTINGS_BYTES: u64 = 64 * 1024;
const MAX_SETTINGS_LINES: usize = 1024;

#[derive(Clone, Copy, Debug, Deserialize, Serialize)]
#[serde(rename_all = "camelCase")]
pub(crate) enum LegacySource {
    Qiyu,
    Jarvis,
}

impl LegacySource {
    fn name(self) -> &'static str {
        match self {
            Self::Qiyu => "qiyu",
            Self::Jarvis => "jarvis",
        }
    }

    fn directory(self) -> &'static str {
        match self {
            Self::Qiyu => "Qiyu",
            Self::Jarvis => "Jarvis",
        }
    }
}

struct Candidate {
    source: LegacySource,
    path: PathBuf,
    modified_at: f64,
    settings: LegacySettings,
}

#[derive(Default)]
struct LegacySettings {
    values: BTreeMap<String, String>,
}

pub(crate) fn preview(db: &Connection, root: &Path) -> Result<Value, Error> {
    if already_imported(db)? {
        return Ok(json!({
            "available": false,
            "alreadyImported": true,
            "settingsCount": 0,
            "fields": []
        }));
    }
    let Some(candidate) = find_candidate(root)? else {
        return Ok(json!({
            "available": false,
            "alreadyImported": false,
            "settingsCount": 0,
            "fields": []
        }));
    };
    let settings = merged_documents(db, &candidate.settings)?;
    if settings.fields.is_empty() {
        return Ok(json!({
            "available": false,
            "alreadyImported": false,
            "settingsCount": 0,
            "fields": []
        }));
    }
    Ok(json!({
        "available": true,
        "alreadyImported": false,
        "source": candidate.source.name(),
        "modifiedAt": candidate.modified_at,
        "settingsCount": settings.fields.len(),
        "fields": settings.fields
    }))
}

pub(crate) fn import(
    db: &mut Connection,
    root: &Path,
    source: LegacySource,
) -> Result<Value, Error> {
    if already_imported(db)? {
        return Err(Error::AlreadyDone);
    }
    let candidate = find_candidate(root)?.ok_or(Error::Invalid)?;
    if !same_source(candidate.source, source) {
        return Err(Error::Invalid);
    }
    let merged = merged_documents(db, &candidate.settings)?;
    if merged.fields.is_empty() {
        return Err(Error::Invalid);
    }
    let tx = db.transaction_with_behavior(TransactionBehavior::Immediate)?;
    if already_imported(&tx)? {
        return Err(Error::AlreadyDone);
    }
    let before = backup::export(&tx)?;
    backup::write_pre_import_backup(root, &before)?;
    write_document(&tx, Document::Settings, &merged.settings)?;
    if let Some(theme) = &merged.theme {
        write_document(&tx, Document::Theme, theme)?;
    }
    let marker = json!({
        "source": candidate.source.name(),
        "importedAt": unix_seconds(),
        "settingsCount": merged.fields.len()
    });
    tx.execute(
        "INSERT INTO metadata(key, value) VALUES (?1, ?2)",
        params![MARKER_KEY, serde_json::to_string(&marker)?],
    )?;
    tx.commit()?;
    Ok(json!({
        "imported": true,
        "restartRequired": true,
        "source": candidate.source.name(),
        "settingsCount": merged.fields.len(),
        "fields": merged.fields
    }))
}

struct MergedDocuments {
    settings: Value,
    theme: Option<Value>,
    fields: Vec<&'static str>,
}

fn merged_documents(db: &Connection, legacy: &LegacySettings) -> Result<MergedDocuments, Error> {
    let mut settings = current_or_default(db, Document::Settings, json!({}))?;
    let mut theme = current_or_default(
        db,
        Document::Theme,
        json!({"selected":"graphite","custom":null}),
    )?;
    let mut fields = Vec::new();

    if let Some(dock) = legacy.values.get("dock").and_then(|value| {
        match value.trim().to_ascii_lowercase().as_str() {
            value @ ("top" | "bottom" | "left" | "right") => Some(value.to_string()),
            _ => None,
        }
    }) {
        settings["dock"] = Value::String(dock);
        fields.push("dock");
    }
    if let Some(language) = legacy.values.get("language").and_then(|value| {
        let value = value.trim().to_ascii_lowercase();
        if value.starts_with("zh") {
            Some("simplifiedChinese")
        } else if value.starts_with("en") {
            Some("english")
        } else if value == "system" {
            Some("system")
        } else {
            None
        }
    }) {
        settings["language"] = Value::String(language.into());
        fields.push("language");
    }
    if let Some(scale) = legacy
        .values
        .get("island_size")
        .and_then(|value| value.trim().parse::<f64>().ok())
        .map(|value| if value > 10.0 { value / 100.0 } else { value })
        .filter(|value| value.is_finite())
    {
        let scale = nearest_scale(scale);
        settings["scale"] = json!(scale);
        fields.push("scale");
    }
    if let Some(enabled) = legacy_bool(&legacy.values, "read_notifications") {
        settings["notificationEnabled"] = Value::Bool(enabled);
        fields.push("notificationEnabled");
    }
    if let Some(enabled) = legacy_bool(&legacy.values, "calendar_auto_sync") {
        settings["calendarEnabled"] = Value::Bool(enabled);
        fields.push("calendarEnabled");
    }
    if water_reminders_enabled(&legacy.values) {
        settings["waterRemindersEnabled"] = Value::Bool(true);
        fields.push("waterRemindersEnabled");
    }
    if let Some(enabled) = legacy_bool(&legacy.values, "sit_remind") {
        settings["standRemindersEnabled"] = Value::Bool(enabled);
        fields.push("standRemindersEnabled");
    }
    if let Some(city) = legacy
        .values
        .get("weather_city")
        .map(|value| value.trim())
        .filter(|value| !value.is_empty() && value.len() <= 120)
    {
        settings["weatherCity"] = Value::String(city.into());
        fields.push("weatherCity");
    }

    let selected_theme = legacy.values.get("skin").and_then(|value| map_theme(value));
    if let Some(selected) = selected_theme {
        theme["selected"] = Value::String(selected.into());
        fields.push("theme");
    }

    let settings = Document::Settings.validate(settings)?;
    let theme = selected_theme
        .map(|_| Document::Theme.validate(theme))
        .transpose()?;
    Ok(MergedDocuments {
        settings,
        theme,
        fields,
    })
}

fn current_or_default(db: &Connection, kind: Document, default: Value) -> Result<Value, Error> {
    let current: Option<String> = db
        .query_row(
            "SELECT payload FROM documents WHERE kind = ?1",
            [kind.name()],
            |row| row.get(0),
        )
        .optional()?;
    let value = match current {
        Some(payload) => serde_json::from_str::<Value>(&payload)?,
        None => default,
    };
    kind.validate(value)
}

fn write_document(
    tx: &rusqlite::Transaction<'_>,
    kind: Document,
    value: &Value,
) -> Result<(), Error> {
    let value = kind.validate(value.clone())?;
    let payload = serde_json::to_string(&value)?;
    tx.execute(
        "INSERT INTO documents(kind, revision, payload) VALUES (?1, 1, ?2)
         ON CONFLICT(kind) DO UPDATE SET
             revision = documents.revision + 1,
             payload = excluded.payload",
        params![kind.name(), payload],
    )?;
    Ok(())
}

fn already_imported(db: &Connection) -> Result<bool, Error> {
    Ok(db.query_row(
        "SELECT EXISTS(SELECT 1 FROM metadata WHERE key = ?1)",
        [MARKER_KEY],
        |row| row.get(0),
    )?)
}

fn find_candidate(root: &Path) -> Result<Option<Candidate>, Error> {
    let mut candidates = Vec::new();
    for (source, path) in candidate_paths(root) {
        if path.is_symlink() {
            continue;
        }
        let Ok(metadata) = fs::metadata(&path) else {
            continue;
        };
        if !metadata.is_file() || metadata.len() > MAX_SETTINGS_BYTES {
            continue;
        }
        let modified_at = metadata
            .modified()
            .ok()
            .and_then(|value| value.duration_since(UNIX_EPOCH).ok())
            .map(|value| value.as_secs_f64())
            .unwrap_or(0.0);
        let Ok(bytes) = fs::read(&path) else {
            continue;
        };
        let Ok(settings) = parse_settings(&bytes) else {
            continue;
        };
        candidates.push(Candidate {
            source,
            path,
            modified_at,
            settings,
        });
    }
    candidates.sort_by(|left, right| {
        right
            .modified_at
            .total_cmp(&left.modified_at)
            .then_with(|| left.path.cmp(&right.path))
    });
    Ok(candidates.into_iter().next())
}

fn candidate_paths(root: &Path) -> Vec<(LegacySource, PathBuf)> {
    let mut paths = Vec::new();
    if let Some(parent) = root.parent() {
        for source in [LegacySource::Qiyu, LegacySource::Jarvis] {
            paths.push((source, parent.join(source.directory()).join("settings.txt")));
        }
    }
    #[cfg(windows)]
    if let Some(app_data) = std::env::var_os("APPDATA") {
        let app_data = PathBuf::from(app_data);
        for source in [LegacySource::Qiyu, LegacySource::Jarvis] {
            paths.push((
                source,
                app_data.join(source.directory()).join("settings.txt"),
            ));
        }
    }
    paths.sort_by(|left, right| left.1.cmp(&right.1));
    paths.dedup_by(|left, right| left.1 == right.1);
    paths
}

fn parse_settings(bytes: &[u8]) -> Result<LegacySettings, Error> {
    if bytes.len() as u64 > MAX_SETTINGS_BYTES || bytes.contains(&0) {
        return Err(Error::Invalid);
    }
    let text = std::str::from_utf8(bytes).map_err(|_| Error::Invalid)?;
    let mut values = BTreeMap::new();
    for line in text.lines().take(MAX_SETTINGS_LINES) {
        let line = line.trim();
        if line.is_empty() || line.starts_with('#') {
            continue;
        }
        let Some((key, value)) = line.split_once('=') else {
            continue;
        };
        let key = key.trim();
        let value = value.trim();
        if key.is_empty() || key.len() > 64 || value.len() > 4096 {
            continue;
        }
        values.insert(key.to_string(), value.to_string());
    }
    if values.is_empty() {
        return Err(Error::Invalid);
    }
    Ok(LegacySettings { values })
}

fn legacy_bool(values: &BTreeMap<String, String>, key: &str) -> Option<bool> {
    values
        .get(key)
        .and_then(|value| match value.trim().to_ascii_lowercase().as_str() {
            "1" | "true" | "yes" | "on" => Some(true),
            "0" | "false" | "no" | "off" => Some(false),
            _ => None,
        })
}

fn water_reminders_enabled(values: &BTreeMap<String, String>) -> bool {
    let interval = values
        .get("water_minutes")
        .and_then(|value| value.parse::<u32>().ok())
        .unwrap_or(0);
    let start = values
        .get("water_start")
        .and_then(|value| value.parse::<u32>().ok())
        .unwrap_or(0);
    let end = values
        .get("water_end")
        .and_then(|value| value.parse::<u32>().ok())
        .unwrap_or(0);
    interval > 0 && start < end && end <= 24
}

fn nearest_scale(value: f64) -> f64 {
    [0.8, 1.0, 1.2, 1.4]
        .into_iter()
        .min_by(|left, right| (left - value).abs().total_cmp(&(right - value).abs()))
        .unwrap_or(1.0)
}

fn map_theme(value: &str) -> Option<&'static str> {
    match value.trim().to_ascii_lowercase().as_str() {
        "glass" | "dark" | "graphite" => Some("graphite"),
        "paper" | "light" => Some("paper"),
        "nord" => Some("nord"),
        "solar" | "sunrise" => Some("solar"),
        _ => None,
    }
}

fn same_source(left: LegacySource, right: LegacySource) -> bool {
    matches!(
        (left, right),
        (LegacySource::Qiyu, LegacySource::Qiyu) | (LegacySource::Jarvis, LegacySource::Jarvis)
    )
}

fn unix_seconds() -> f64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|value| value.as_secs_f64())
        .unwrap_or(0.0)
}

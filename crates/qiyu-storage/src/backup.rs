use crate::model::Document;
use crate::Error;
use rusqlite::{params, Connection, OptionalExtension, TransactionBehavior};
use serde::{Deserialize, Serialize};
use serde_json::{json, Value};
use std::fs;
use std::io::Write;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicU64, Ordering};
use std::time::{SystemTime, UNIX_EPOCH};

const FORMAT: &str = "qiyu-next-backup";
const SCHEMA: u32 = 1;
const MAX_BACKUP_BYTES: usize = 16 * 1024 * 1024;
const BACKUP_DIRECTORY: &str = "backups";
static BACKUP_SEQUENCE: AtomicU64 = AtomicU64::new(0);
type ImportedDocument = (Document, Option<(i64, Value)>);

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
struct Backup {
    format: String,
    schema_version: u32,
    application_version: String,
    exported_at: f64,
    documents: BackupDocuments,
    cache: CacheMetadata,
}

#[derive(Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
struct BackupDocuments {
    settings: Option<DocumentSnapshot>,
    theme: Option<DocumentSnapshot>,
    productivity: Option<DocumentSnapshot>,
    clipboard: Option<DocumentSnapshot>,
}

#[derive(Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
struct DocumentSnapshot {
    revision: i64,
    value: Value,
}

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
struct CacheMetadata {
    lyrics_entries: u64,
    lyrics_bytes: u64,
}

pub(crate) fn export(db: &Connection) -> Result<Value, Error> {
    let backup = serde_json::to_value(snapshot(db)?)?;
    if serde_json::to_vec(&backup)?.len() > MAX_BACKUP_BYTES {
        return Err(Error::TooLarge);
    }
    Ok(backup)
}

pub(crate) fn import(db: &mut Connection, root: &Path, value: Value) -> Result<Value, Error> {
    // Read the identity and version before strict deserialization so a newer
    // schema can add fields without being misreported as a damaged file.
    let object = value.as_object().ok_or(Error::Invalid)?;
    if object.get("format").and_then(Value::as_str) != Some(FORMAT) {
        return Err(Error::Invalid);
    }
    let schema_version = object
        .get("schemaVersion")
        .and_then(Value::as_u64)
        .ok_or(Error::Invalid)?;
    if schema_version > u64::from(SCHEMA) {
        return Err(Error::Incompatible);
    }
    if schema_version != u64::from(SCHEMA) {
        return Err(Error::Invalid);
    }

    let backup: Backup = serde_json::from_value(value)?;
    if backup.application_version.is_empty()
        || backup.application_version.len() > 64
        || !(0.0..=253_402_300_800.0).contains(&backup.exported_at)
    {
        return Err(Error::Invalid);
    }
    if serde_json::to_vec(&backup)?.len() > MAX_BACKUP_BYTES {
        return Err(Error::TooLarge);
    }

    let imported = validated_documents(backup.documents)?;
    let tx = db.transaction_with_behavior(TransactionBehavior::Immediate)?;
    let before = export(&tx)?;
    write_pre_import_backup(root, &before)?;

    for (kind, snapshot) in imported {
        match snapshot {
            None => {
                tx.execute("DELETE FROM documents WHERE kind = ?1", [kind.name()])?;
            }
            Some((revision, value)) => {
                let payload = serde_json::to_string(&value)?;
                tx.execute(
                    "INSERT INTO documents(kind, revision, payload) VALUES (?1, ?2, ?3)
                     ON CONFLICT(kind) DO UPDATE SET
                         revision = documents.revision + 1,
                         payload = excluded.payload",
                    params![kind.name(), revision, payload],
                )?;
            }
        }
    }
    tx.commit()?;
    Ok(json!({
        "imported": true,
        "restartRequired": true,
        "preImportBackupCreated": true
    }))
}

fn snapshot(db: &Connection) -> Result<Backup, Error> {
    let documents = BackupDocuments {
        settings: snapshot_document(db, Document::Settings)?,
        theme: snapshot_document(db, Document::Theme)?,
        productivity: snapshot_document(db, Document::Productivity)?,
        clipboard: snapshot_document(db, Document::Clipboard)?,
    };
    let (lyrics_entries, lyrics_bytes): (i64, i64) = db.query_row(
        "SELECT COUNT(*), COALESCE(SUM(size_bytes), 0) FROM lyrics",
        [],
        |row| Ok((row.get(0)?, row.get(1)?)),
    )?;
    if lyrics_entries < 0 || lyrics_bytes < 0 {
        return Err(Error::Invalid);
    }
    Ok(Backup {
        format: FORMAT.into(),
        schema_version: SCHEMA,
        application_version: env!("CARGO_PKG_VERSION").into(),
        exported_at: unix_seconds(),
        documents,
        cache: CacheMetadata {
            lyrics_entries: lyrics_entries as u64,
            lyrics_bytes: lyrics_bytes as u64,
        },
    })
}

fn snapshot_document(db: &Connection, kind: Document) -> Result<Option<DocumentSnapshot>, Error> {
    let stored: Option<(i64, String)> = db
        .query_row(
            "SELECT revision, payload FROM documents WHERE kind = ?1",
            [kind.name()],
            |row| Ok((row.get(0)?, row.get(1)?)),
        )
        .optional()?;
    match stored {
        Some((revision, payload)) if revision > 0 => Ok(Some(DocumentSnapshot {
            revision,
            value: kind.validate(serde_json::from_str(&payload)?)?,
        })),
        Some(_) => Err(Error::Invalid),
        None => Ok(None),
    }
}

fn validated_documents(documents: BackupDocuments) -> Result<Vec<ImportedDocument>, Error> {
    [
        (Document::Settings, documents.settings),
        (Document::Theme, documents.theme),
        (Document::Productivity, documents.productivity),
        (Document::Clipboard, documents.clipboard),
    ]
    .into_iter()
    .map(|(kind, snapshot)| {
        let snapshot = match snapshot {
            Some(snapshot) if (1..i64::MAX).contains(&snapshot.revision) => {
                Some((snapshot.revision, kind.validate(snapshot.value)?))
            }
            Some(_) => return Err(Error::Invalid),
            None => None,
        };
        Ok((kind, snapshot))
    })
    .collect()
}

fn unix_seconds() -> f64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|elapsed| elapsed.as_secs_f64())
        .unwrap_or(0.0)
}

pub(crate) fn write_pre_import_backup(root: &Path, backup: &Value) -> Result<(), Error> {
    let directory = private_backup_directory(root)?;
    let payload = serde_json::to_vec_pretty(backup)?;
    let stamp = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|elapsed| elapsed.as_millis())
        .unwrap_or(0);
    for _ in 0..100 {
        let sequence = BACKUP_SEQUENCE.fetch_add(1, Ordering::Relaxed);
        let final_path = directory.join(format!("pre-import-{stamp}-{sequence}.json"));
        if final_path.exists() {
            continue;
        }
        write_private_atomic(&directory, &final_path, &payload)?;
        return Ok(());
    }
    Err(Error::Unavailable)
}

fn private_backup_directory(root: &Path) -> Result<PathBuf, Error> {
    let directory = root.join(BACKUP_DIRECTORY);
    if directory.is_symlink() {
        return Err(Error::Unavailable);
    }
    let mut builder = fs::DirBuilder::new();
    builder.recursive(true);
    #[cfg(unix)]
    {
        use std::os::unix::fs::DirBuilderExt;
        builder.mode(0o700);
    }
    match builder.create(&directory) {
        Ok(()) => (),
        Err(error) if error.kind() == std::io::ErrorKind::AlreadyExists => (),
        Err(_) => return Err(Error::Unavailable),
    }
    if directory.is_symlink() || !directory.is_dir() {
        return Err(Error::Unavailable);
    }
    #[cfg(unix)]
    {
        use std::os::unix::fs::PermissionsExt;
        fs::set_permissions(&directory, fs::Permissions::from_mode(0o700))
            .map_err(|_| Error::Unavailable)?;
    }
    Ok(directory)
}

fn write_private_atomic(directory: &Path, final_path: &Path, payload: &[u8]) -> Result<(), Error> {
    let temporary = directory.join(format!(
        ".{}.{}.tmp",
        final_path
            .file_name()
            .and_then(|name| name.to_str())
            .unwrap_or("backup"),
        BACKUP_SEQUENCE.fetch_add(1, Ordering::Relaxed)
    ));
    let result = (|| {
        let mut options = fs::OpenOptions::new();
        options.write(true).create_new(true);
        #[cfg(unix)]
        {
            use std::os::unix::fs::OpenOptionsExt;
            options.mode(0o600);
        }
        let mut file = options.open(&temporary).map_err(|_| Error::Unavailable)?;
        file.write_all(payload).map_err(|_| Error::Unavailable)?;
        file.sync_all().map_err(|_| Error::Unavailable)?;
        fs::rename(&temporary, final_path).map_err(|_| Error::Unavailable)?;
        #[cfg(unix)]
        {
            fs::File::open(directory)
                .and_then(|directory| directory.sync_all())
                .map_err(|_| Error::Unavailable)?;
        }
        Ok(())
    })();
    if result.is_err() {
        let _ = fs::remove_file(&temporary);
    }
    result
}

//! Storage for Qiyu Next. Neither SQL nor arbitrary file names cross the ABI.
mod backup;
mod cache;
mod legacy;
mod model;

use legacy::LegacySource;
use model::Document;
use rusqlite::{params, Connection, ErrorCode, OptionalExtension, TransactionBehavior};
use serde::Deserialize;
use serde_json::{json, Value};
use std::{fs, path::Path, time::Duration};

const APPLICATION_ID: i32 = 0x51495955; // QIYU
const SCHEMA: i32 = 2;
const LEGACY_SCHEMA: i32 = 1;
const DATABASE: &str = "qiyu.sqlite3";

#[derive(Deserialize)]
#[serde(tag = "op", rename_all = "camelCase", deny_unknown_fields)]
enum Request {
    Load {
        kind: Document,
    },
    Save {
        kind: Document,
        revision: i64,
        value: Value,
    },
    ReadLyrics {
        digest: String,
    },
    PutLyrics {
        digest: String,
        value: Value,
    },
    ExportBackup,
    ImportBackup {
        backup: Value,
    },
    LegacyMigrationPreview,
    LegacyMigrationImport {
        source: LegacySource,
    },
}

#[derive(Debug, PartialEq)]
enum Error {
    Invalid,
    Unavailable,
    Busy,
    Incompatible,
    Conflict,
    TooLarge,
    AlreadyDone,
}

impl From<rusqlite::Error> for Error {
    fn from(error: rusqlite::Error) -> Self {
        match error.sqlite_error_code() {
            Some(ErrorCode::DatabaseBusy | ErrorCode::DatabaseLocked) => Self::Busy,
            _ => Self::Unavailable,
        }
    }
}
impl From<serde_json::Error> for Error {
    fn from(_: serde_json::Error) -> Self {
        Self::Invalid
    }
}

fn prepare(root: &Path) -> Result<Connection, Error> {
    if !root.is_absolute() {
        return Err(Error::Invalid);
    }
    let mut directory = fs::DirBuilder::new();
    directory.recursive(true);
    #[cfg(unix)]
    {
        use std::os::unix::fs::DirBuilderExt;
        directory.mode(0o700);
    }
    directory.create(root).map_err(|_| Error::Unavailable)?;
    let path = root.join(DATABASE);
    #[cfg(unix)]
    {
        use std::os::unix::fs::OpenOptionsExt;
        match fs::OpenOptions::new()
            .write(true)
            .create_new(true)
            .mode(0o600)
            .open(&path)
        {
            Ok(_) => (),
            Err(e) if e.kind() == std::io::ErrorKind::AlreadyExists => (),
            Err(_) => return Err(Error::Unavailable),
        }
    }
    if path.is_symlink() {
        return Err(Error::Unavailable);
    }
    let mut db = Connection::open(path)?;
    db.busy_timeout(Duration::from_millis(80))?;
    db.pragma_update(None, "secure_delete", true)?;
    let version = |db: &Connection| -> rusqlite::Result<(i32, i32)> {
        Ok((
            db.pragma_query_value(None, "application_id", |row| row.get(0))?,
            db.pragma_query_value(None, "user_version", |row| row.get(0))?,
        ))
    };
    match version(&db)? {
        (APPLICATION_ID, SCHEMA) => (),
        (APPLICATION_ID, LEGACY_SCHEMA) => {
            let tx = db.transaction_with_behavior(TransactionBehavior::Immediate)?;
            match version(&tx)? {
                (APPLICATION_ID, SCHEMA) => (), // A concurrent launch upgraded it.
                (APPLICATION_ID, LEGACY_SCHEMA) => {
                    let expected_tables: bool = tx.query_row(
                        "SELECT
                           EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'documents')
                           AND EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'lyrics')",
                        [],
                        |row| row.get(0),
                    )?;
                    if !expected_tables {
                        return Err(Error::Incompatible);
                    }
                    tx.execute_batch(
                        "CREATE TABLE IF NOT EXISTS metadata (
                            key TEXT PRIMARY KEY NOT NULL,
                            value TEXT NOT NULL
                        );",
                    )?;
                    tx.pragma_update(None, "user_version", SCHEMA)?;
                }
                _ => return Err(Error::Incompatible),
            }
            tx.commit()?;
        }
        (0, 0) => {
            let tx = db.transaction_with_behavior(TransactionBehavior::Immediate)?;
            match version(&tx)? {
                (APPLICATION_ID, SCHEMA) => (), // A concurrent launch initialized it.
                (0, 0) => {
                    let populated: bool =
                        tx.query_row("SELECT EXISTS(SELECT 1 FROM sqlite_master)", [], |r| {
                            r.get(0)
                        })?;
                    if populated {
                        return Err(Error::Incompatible);
                    }
                    tx.execute_batch(include_str!("schema.sql"))?;
                    tx.pragma_update(None, "application_id", APPLICATION_ID)?;
                    tx.pragma_update(None, "user_version", SCHEMA)?;
                }
                _ => return Err(Error::Incompatible),
            }
            tx.commit()?;
        }
        _ => return Err(Error::Incompatible),
    }
    Ok(db)
}

fn execute(root: &Path, request: Request) -> Result<Value, Error> {
    let mut db = prepare(root)?;
    match request {
        Request::Load { kind } => {
            let stored: Option<(i64, String)> = db
                .query_row(
                    "SELECT revision, payload FROM documents WHERE kind = ?1",
                    [kind.name()],
                    |row| Ok((row.get(0)?, row.get(1)?)),
                )
                .optional()?;
            match stored {
                Some((revision, payload)) => {
                    let value = kind.validate(serde_json::from_str(&payload)?)?;
                    Ok(json!({"revision":revision,"value":value}))
                }
                None => Ok(json!({"revision":0})),
            }
        }
        Request::Save {
            kind,
            revision,
            value,
        } => {
            if !(0..i64::MAX).contains(&revision) {
                return Err(Error::Invalid);
            }
            let value = kind.validate(value)?;
            let payload = serde_json::to_string(&value)?;
            // Revision one IS the migration marker, including for an empty shelf.
            // Each single-statement commit rejects stale sessions and racing imports.
            let changed = if revision == 0 {
                db.execute(
                    "INSERT INTO documents(kind, revision, payload) VALUES (?1, 1, ?2)
                     ON CONFLICT(kind) DO NOTHING",
                    params![kind.name(), payload],
                )?
            } else {
                db.execute(
                    "UPDATE documents SET revision = revision + 1, payload = ?2
                     WHERE kind = ?1 AND revision = ?3",
                    params![kind.name(), payload, revision],
                )?
            };
            if changed != 1 {
                return Err(Error::Conflict);
            }
            if revision == 0 {
                Ok(json!({"revision":1,"value":value}))
            } else {
                Ok(json!({"revision":revision+1}))
            }
        }
        Request::ReadLyrics { digest } => cache::read(&db, digest),
        Request::PutLyrics { digest, value } => cache::put(&mut db, digest, value),
        Request::ExportBackup => backup::export(&db),
        Request::ImportBackup { backup: value } => backup::import(&mut db, root, value),
        Request::LegacyMigrationPreview => legacy::preview(&db, root),
        Request::LegacyMigrationImport { source } => legacy::import(&mut db, root, source),
    }
}

/// Only stable error codes are returned. Never include paths, SQL or user data.
pub fn request_json(root: &Path, input: &str) -> String {
    let result = serde_json::from_str(input)
        .map_err(Error::from)
        .and_then(|r| execute(root, r));
    match result {
        Ok(response) => response,
        Err(error) => json!({"error":match error {
            Error::Invalid => "invalid", Error::Unavailable => "unavailable", Error::Busy => "busy",
            Error::Incompatible => "incompatible", Error::Conflict => "conflict",
            Error::TooLarge => "tooLarge", Error::AlreadyDone => "alreadyDone",
        }}),
    }
    .to_string()
}

#[cfg(test)]
mod tests;

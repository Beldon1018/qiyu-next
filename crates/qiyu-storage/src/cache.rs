use crate::{model::Lyrics, Error};
use rusqlite::{params, Connection, OptionalExtension};
use serde_json::{json, Value};
use std::time::{SystemTime, UNIX_EPOCH};

const DAY: f64 = 86400.0;
const MAX_AGE: f64 = 90.0 * DAY;
const MAX_ENTRIES: i64 = 512;
const MAX_BYTES: i64 = 16 * 1024 * 1024;
const MAX_ENTRY_BYTES: usize = 512 * 1024;

fn now() -> Result<f64, Error> {
    Ok(SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map_err(|_| Error::Unavailable)?
        .as_secs_f64())
}

fn key(digest: String) -> Result<String, Error> {
    if digest.len() != 64 || !digest.bytes().all(|b| b.is_ascii_hexdigit()) {
        return Err(Error::Invalid);
    }
    Ok(digest.to_ascii_lowercase())
}

pub fn read(db: &Connection, digest: String) -> Result<Value, Error> {
    let digest = key(digest)?;
    let cutoff = now()? - MAX_AGE;
    let expired: bool = db.query_row(
        "SELECT EXISTS(SELECT 1 FROM lyrics WHERE fetched_at <= ?1)",
        [cutoff],
        |r| r.get(0),
    )?;
    if expired {
        db.execute("DELETE FROM lyrics WHERE fetched_at <= ?1", [cutoff])?;
    }
    let payload: Option<String> = db
        .query_row(
            "SELECT payload FROM lyrics WHERE digest = ?1",
            [digest],
            |r| r.get(0),
        )
        .optional()?;
    let entry = payload
        .map(|s| Lyrics::parse(serde_json::from_str(&s)?))
        .transpose()?;
    Ok(json!({"value":entry}))
}

pub fn put(db: &mut Connection, digest: String, value: Value) -> Result<Value, Error> {
    let digest = key(digest)?;
    let entry = Lyrics::parse(value)?;
    let timestamp = now()?;
    let payload = serde_json::to_string(&entry)?;
    if payload.len() > MAX_ENTRY_BYTES
        || entry.fetched_at <= timestamp - MAX_AGE
        || entry.fetched_at > timestamp + DAY
    {
        return Err(Error::Invalid);
    }
    let tx = db.transaction()?;
    tx.execute(
        "INSERT INTO lyrics(digest, fetched_at, payload, size_bytes) VALUES (?1, ?2, ?3, ?4)
         ON CONFLICT(digest) DO UPDATE SET fetched_at = excluded.fetched_at,
             payload = excluded.payload, size_bytes = excluded.size_bytes
         WHERE excluded.fetched_at > lyrics.fetched_at",
        params![digest, entry.fetched_at, payload, payload.len() as i64],
    )?;
    prune(&tx, timestamp, MAX_ENTRIES, MAX_BYTES)?;
    tx.commit()?;
    Ok(json!({}))
}

// Newest first, with a stable cutoff for ties. Count encoded payload bytes
// without reading every lyric back into memory. Documents are never evicted.
fn prune(db: &Connection, timestamp: f64, entries: i64, bytes: i64) -> Result<(), Error> {
    db.execute(
        "DELETE FROM lyrics WHERE fetched_at <= ?1 OR digest IN (
            SELECT digest FROM (
                SELECT digest, ROW_NUMBER() OVER newest AS position,
                    SUM(size_bytes) OVER newest AS used
                FROM lyrics WINDOW newest AS (ORDER BY fetched_at DESC, digest)
            ) WHERE position > ?2 OR used > ?3
        )",
        params![timestamp - MAX_AGE, entries, bytes],
    )?;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    use tempfile::tempdir;

    #[test]
    fn byte_and_count_limits_preserve_newest_and_break_ties() {
        let tmp = tempdir().unwrap();
        let db = crate::prepare(tmp.path()).unwrap();
        for i in 0..5 {
            db.execute(
                "INSERT INTO lyrics VALUES (?1, ?2, '{}', 2)",
                params![format!("{i:064x}"), i / 2],
            )
            .unwrap();
        }
        prune(&db, 10.0, 3, 100).unwrap();
        let count = || {
            db.query_row("SELECT count(*) FROM lyrics", [], |r| r.get::<_, i64>(0))
                .unwrap()
        };
        assert_eq!(count(), 3);
        prune(&db, 10.0, 3, 4).unwrap();
        assert_eq!(count(), 2);
        let digests: Vec<String> = db
            .prepare("SELECT digest FROM lyrics ORDER BY digest")
            .unwrap()
            .query_map([], |r| r.get(0))
            .unwrap()
            .collect::<Result<_, _>>()
            .unwrap();
        assert_eq!(digests, [format!("{:064x}", 2), format!("{:064x}", 4)]);
    }

    #[test]
    fn reads_prune_expired_entries_and_legacy_cannot_repopulate_them() {
        let tmp = tempdir().unwrap();
        let mut db = crate::prepare(tmp.path()).unwrap();
        let digest = "ab".repeat(32);
        db.execute("INSERT INTO lyrics VALUES (?1, 100, '{}', 2)", [&digest])
            .unwrap();
        assert_eq!(read(&db, digest.clone()).unwrap(), json!({"value":null}));
        assert_eq!(
            put(
                &mut db,
                digest.clone(),
                json!({"source":"fixture","fetchedAt":100})
            ),
            Err(Error::Invalid)
        );
        assert_eq!(
            put(
                &mut db,
                digest.clone(),
                json!({"source":"fixture","fetchedAt":now().unwrap(),"plainLyrics":"a".repeat(MAX_ENTRY_BYTES)})
            ),
            Err(Error::Invalid)
        );
        assert_eq!(read(&db, digest).unwrap(), json!({"value":null}));
    }
}

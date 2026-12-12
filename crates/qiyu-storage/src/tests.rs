use super::*;
use tempfile::tempdir;

fn run(root: &Path, value: Value) -> Value {
    serde_json::from_str(&request_json(root, &value.to_string())).unwrap()
}

fn load(root: &Path, kind: &str) -> Value {
    run(root, json!({"op":"load","kind":kind}))
}

fn save(root: &Path, kind: &str, revision: i64, value: Value) -> Value {
    run(
        root,
        json!({"op":"save","kind":kind,"revision":revision,"value":value}),
    )
}

#[test]
fn initializes_private_versioned_file_in_new_directory() {
    let tmp = tempdir().unwrap();
    let root = tmp.path().join("测试 ' 新目录");
    assert_eq!(load(&root, "settings"), json!({"revision":0}));
    let db = Connection::open(root.join(DATABASE)).unwrap();
    for (key, expected) in [("application_id", APPLICATION_ID), ("user_version", SCHEMA)] {
        let actual: i32 = db.pragma_query_value(None, key, |row| row.get(0)).unwrap();
        assert_eq!(actual, expected);
    }
    #[cfg(unix)]
    {
        use std::os::unix::fs::PermissionsExt;
        assert_eq!(
            fs::metadata(root.join(DATABASE))
                .unwrap()
                .permissions()
                .mode()
                & 0o077,
            0
        );
    }
}

#[test]
fn refuses_unknown_databases_and_newer_schemas_without_changes() {
    let dir = tempdir().unwrap();
    let root = dir.path();
    let file = root.join(DATABASE);
    let db = Connection::open(&file).unwrap();
    db.execute_batch("CREATE TABLE unrelated(value INTEGER)")
        .unwrap();
    for version in [0, SCHEMA + 1] {
        if version != 0 {
            db.pragma_update(None, "application_id", APPLICATION_ID)
                .unwrap();
        }
        db.pragma_update(None, "user_version", version).unwrap();
        let bytes = fs::read(&file).unwrap();
        assert_eq!(
            save(root, "settings", 0, json!({})),
            json!({"error":"incompatible"})
        );
        assert_eq!(fs::read(&file).unwrap(), bytes);
    }
}

#[test]
fn unreadable_database_is_preserved() {
    let dir = tempdir().unwrap();
    let file = dir.path().join(DATABASE);
    fs::write(&file, b"bad data").unwrap();
    assert_eq!(load(dir.path(), "settings"), json!({"error":"unavailable"}));
    assert_eq!(fs::read(file).unwrap(), b"bad data");
}

#[test]
fn mac_and_windows_preferences_converge_with_safe_defaults() {
    let mac = tempdir().unwrap();
    let win = tempdir().unwrap();
    let a = save(
        mac.path(),
        "settings",
        0,
        json!({"language":"simplifiedChinese","notificationPreview":"titleOnly","calendarEnabled":true,"scale":1.4,"moduleOrder":["music","today"]}),
    );
    let b = save(
        win.path(),
        "settings",
        0,
        json!({"Language":"simplifiedchinese","NotificationPreview":"titleonly","CalendarEnabled":true,"Scale":2.2,"ModuleOrder":["music","today"],"MailPort":0}),
    );
    assert_eq!(a, b);
    assert_eq!(a["value"]["notificationEnabled"], false);
    assert_eq!(a["value"]["mailPort"], 993);
    assert_eq!(a["value"]["calendarEnabled"], true);
    assert_eq!(a["value"]["moduleEnabled"], Value::Null);
    assert_eq!(load(mac.path(), "settings"), a);
    let theme = save(
        win.path(),
        "theme",
        0,
        json!({"Selected":"custom","Custom":{"Name":"晴","Colors":{"text.primary":"#123456"}}}),
    );
    assert_eq!(
        theme["value"]["custom"]["colors"]["text.primary"],
        "#123456"
    );
}

#[test]
fn rejects_credentials_unknown_documents_and_ambiguous_keys() {
    let dir = tempdir().unwrap();
    let root = dir.path();
    for key in ["password", "mailPassword", "verificationCode", "body"] {
        assert_eq!(
            save(root, "settings", 0, json!({key:"sensitive"})),
            json!({"error":"invalid"})
        );
    }
    assert_eq!(
        save(root, "settings", 0, json!({"Dock":"left","dock":"right"})),
        json!({"error":"invalid"})
    );
    assert_eq!(load(root, "mail"), json!({"error":"invalid"}));
    assert_eq!(load(root, "settings"), json!({"revision":0}));
}

#[test]
fn empty_shelf_stays_empty_after_stale_writes_and_repeat_import() {
    let dir = tempdir().unwrap();
    let root = dir.path();
    let old = json!({"items":[{"id":"1","text":"你好！'\n\u{0}🧪","pinned":true,"createdAt":1.5}]});
    assert_eq!(save(root, "clipboard", 0, old.clone())["revision"], 1);
    assert_eq!(load(root, "clipboard")["value"], old);
    assert_eq!(
        save(root, "clipboard", 1, json!({"items":[]}))["revision"],
        2
    );
    for revision in [0, 1] {
        assert_eq!(
            save(root, "clipboard", revision, old.clone()),
            json!({"error":"conflict"})
        );
    }
    assert_eq!(
        load(root, "clipboard"),
        json!({"revision":2,"value":{"items":[]}})
    );
}

#[test]
fn a_failed_write_rolls_back_revision_and_data() {
    let dir = tempdir().unwrap();
    let root = dir.path();
    let original = save(root, "settings", 0, json!({"dock":"left"}));
    let db = prepare(root).unwrap();
    db.execute_batch("CREATE TRIGGER fail AFTER UPDATE ON documents BEGIN SELECT RAISE(ABORT,'synthetic failure'); END;").unwrap();
    assert_eq!(
        save(root, "settings", 1, json!({"dock":"right"})),
        json!({"error":"unavailable"})
    );
    assert_eq!(load(root, "settings"), original);
}

#[test]
fn failed_import_leaves_room_for_repaired_data() {
    let dir = tempdir().unwrap();
    let root = dir.path();
    let mut state = json!({"tasks":[{"id":"a","title":"报告","completed":false,"reminded":true}],
        "focusPhase":"paused","focusRemainingSeconds":1e100,"focusTotalSeconds":1500,
        "waterEnabled":true,"standEnabled":false,"lastWaterAt":1,"lastStandAt":2});
    assert_eq!(
        save(root, "productivity", 0, state.clone()),
        json!({"error":"invalid"})
    );
    assert_eq!(load(root, "productivity")["revision"], 0);
    state["focusRemainingSeconds"] = json!(120);
    assert_eq!(save(root, "productivity", 0, state)["revision"], 1);
    assert_eq!(
        load(root, "productivity")["value"]["tasks"][0]["title"],
        "报告"
    );
}

#[test]
fn writer_lock_is_bounded_and_retry_succeeds() {
    let dir = tempdir().unwrap();
    let root = dir.path();
    let db = prepare(root).unwrap();
    db.execute_batch("BEGIN IMMEDIATE").unwrap();
    assert_eq!(
        save(root, "settings", 0, json!({})),
        json!({"error":"busy"})
    );
    db.execute_batch("ROLLBACK").unwrap();
    assert_eq!(save(root, "settings", 0, json!({}))["revision"], 1);
}

#[test]
fn hash_case_and_stale_legacy_lyrics_cannot_replace_newer_cache() {
    let dir = tempdir().unwrap();
    let root = dir.path();
    let digest = "ab".repeat(32);
    let read = json!({"op":"readLyrics","digest":digest});
    assert_eq!(run(root, read.clone()), json!({"value":null}));
    let now = std::time::SystemTime::now()
        .duration_since(std::time::UNIX_EPOCH)
        .unwrap()
        .as_secs();
    for time in [now - 50, now, now - 100] {
        assert_eq!(
            run(
                root,
                json!({"op":"putLyrics","digest":digest.to_uppercase(),"value":{"Source":"fixture","FetchedAt":time,"SyncedLyrics":"测试"}})
            ),
            json!({})
        );
    }
    assert_eq!(run(root, read)["value"]["fetchedAt"], now as f64);
    assert_eq!(
        run(root, json!({"op":"readLyrics","digest":"invalid"})),
        json!({"error":"invalid"})
    );
}

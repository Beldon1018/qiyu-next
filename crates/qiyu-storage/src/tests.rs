use super::*;
use std::path::PathBuf;
use std::time::{Duration, SystemTime, UNIX_EPOCH};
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
fn display_preferences_default_and_clamp_without_losing_refresh_sync() {
    let dir = tempdir().unwrap();
    let root = dir.path();
    let defaults = save(root, "settings", 0, json!({}));
    assert_eq!(defaults["value"]["frameRateLimit"], 60);
    assert_eq!(defaults["value"]["notch"], false);
    for (revision, (rate, expected)) in [(0, 0), (10, 15), (144, 144), (480, 240)]
        .into_iter()
        .enumerate()
    {
        let value = json!({"FrameRateLimit":rate,"Notch":true});
        let saved = save(root, "settings", revision as i64 + 1, value);
        let result = load(root, "settings");
        assert_eq!(saved["revision"], result["revision"]);
        assert_eq!(result["value"]["frameRateLimit"], expected);
        assert_eq!(result["value"]["notch"], true);
    }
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

fn populated_backup(root: &Path) -> Value {
    assert_eq!(
        save(
            root,
            "settings",
            0,
            json!({"dock":"left","language":"simplifiedChinese","mailHost":"imap.example.test","mailUsername":"小黑","mailPort":993,"mailMailbox":"INBOX"})
        )["revision"],
        1
    );
    assert_eq!(
        save(
            root,
            "theme",
            0,
            json!({"selected":"custom","custom":{"name":"海盐蓝","colors":{"accent":"#55CCFF"}}})
        )["revision"],
        1
    );
    assert_eq!(
        save(
            root,
            "productivity",
            0,
            json!({
                "tasks":[{"id":"任务-1","title":"完成备份 🧪","dueAt":null,"completed":false,"reminded":false}],
                "focusPhase":"paused","focusPausedFrom":"focus","focusRemainingSeconds":120,
                "focusTotalSeconds":1500,"focusEndsAt":null,"waterEnabled":true,"standEnabled":false,
                "lastWaterAt":10,"lastStandAt":20
            })
        )["revision"],
        1
    );
    assert_eq!(
        save(
            root,
            "clipboard",
            0,
            json!({"items":[{"id":"架-1","text":"你好！'\n🧪","pinned":true,"createdAt":1.5}]})
        )["revision"],
        1
    );
    let digest = "cd".repeat(32);
    let now = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .unwrap()
        .as_secs() as f64;
    assert_eq!(
        run(
            root,
            json!({"op":"putLyrics","digest":digest,"value":{"source":"fixture","fetchedAt":now,"syncedLyrics":"[00:00]你好"}})
        ),
        json!({})
    );
    run(root, json!({"op":"exportBackup"}))
}

fn import(root: &Path, backup: Value) -> Value {
    run(root, json!({"op":"importBackup","backup":backup}))
}

fn pre_import_files(root: &Path) -> Vec<PathBuf> {
    let mut files: Vec<_> = fs::read_dir(root.join("backups"))
        .unwrap()
        .map(|entry| entry.unwrap().path())
        .filter(|path| {
            path.extension()
                .is_some_and(|extension| extension == "json")
        })
        .collect();
    files.sort();
    files
}

#[test]
fn backup_round_trip_preserves_unicode_documents_and_cache_metadata() {
    let source = tempdir().unwrap();
    let target = tempdir().unwrap();
    let backup = populated_backup(source.path());
    assert_eq!(backup["format"], "qiyu-next-backup");
    assert_eq!(backup["schemaVersion"], 1);
    assert_eq!(backup["documents"]["settings"]["value"]["dock"], "left");
    assert_eq!(
        backup["documents"]["productivity"]["value"]["tasks"][0]["title"],
        "完成备份 🧪"
    );
    assert_eq!(
        backup["documents"]["clipboard"]["value"]["items"][0]["text"],
        "你好！'\n🧪"
    );
    assert_eq!(backup["cache"]["lyricsEntries"], 1);
    assert!(backup["cache"]["lyricsBytes"].as_u64().unwrap() > 0);
    let encoded = serde_json::to_string(&backup).unwrap();
    for forbidden in [
        "\"password\"",
        "\"mailPassword\"",
        "\"verificationCode\"",
        "\"body\"",
        "\"credential\"",
    ] {
        assert!(!encoded.contains(forbidden), "{forbidden}");
    }

    assert_eq!(
        import(target.path(), backup),
        json!({
            "imported":true,
            "restartRequired":true,
            "preImportBackupCreated":true
        })
    );
    for kind in ["settings", "theme", "productivity", "clipboard"] {
        assert_eq!(
            load(target.path(), kind)["value"],
            load(source.path(), kind)["value"]
        );
    }
}

#[test]
fn backup_rejects_corrupt_future_unknown_and_sensitive_payloads_without_changes() {
    let source = tempdir().unwrap();
    let target = tempdir().unwrap();
    let original = save(target.path(), "settings", 0, json!({"dock":"bottom"}));
    let valid = populated_backup(source.path());
    let mut cases = Vec::new();

    let mut future = valid.clone();
    future["schemaVersion"] = json!(2);
    future["futureOnlyField"] = json!({"added":"later"});
    cases.push((future, "incompatible"));

    let mut wrong_format = valid.clone();
    wrong_format["format"] = json!("another-app");
    cases.push((wrong_format, "invalid"));

    let mut unknown_document = valid.clone();
    unknown_document["documents"]["mail"] = Value::Null;
    cases.push((unknown_document, "invalid"));

    let mut credential = valid.clone();
    credential["documents"]["settings"]["value"]["mailPassword"] = json!("secret");
    cases.push((credential, "invalid"));

    let mut bad_date = valid.clone();
    bad_date["exportedAt"] = json!(-1);
    cases.push((bad_date, "invalid"));

    let mut bad_revision = valid;
    bad_revision["documents"]["clipboard"]["revision"] = json!(0);
    cases.push((bad_revision, "invalid"));

    for (backup, code) in cases {
        assert_eq!(import(target.path(), backup), json!({"error":code}));
        assert_eq!(load(target.path(), "settings"), original);
    }
    assert!(!target.path().join("backups").exists());
}

#[test]
fn failed_backup_import_rolls_back_and_keeps_a_readable_pre_import_snapshot() {
    let source = tempdir().unwrap();
    let target = tempdir().unwrap();
    let backup = populated_backup(source.path());
    let original = save(target.path(), "settings", 0, json!({"dock":"bottom"})).clone();
    let db = prepare(target.path()).unwrap();
    db.execute_batch(
        "CREATE TRIGGER fail_import AFTER UPDATE ON documents BEGIN
             SELECT RAISE(ABORT, 'synthetic import failure');
         END;",
    )
    .unwrap();

    assert_eq!(
        import(target.path(), backup),
        json!({"error":"unavailable"})
    );
    assert_eq!(load(target.path(), "settings"), original);
    let files = pre_import_files(target.path());
    assert_eq!(files.len(), 1);
    let snapshot: Value = serde_json::from_slice(&fs::read(&files[0]).unwrap()).unwrap();
    assert_eq!(snapshot["documents"]["settings"]["value"]["dock"], "bottom");
}

#[test]
fn repeated_import_is_idempotent_and_retains_older_pre_import_files() {
    let source = tempdir().unwrap();
    let target = tempdir().unwrap();
    let backup = populated_backup(source.path());
    assert_eq!(import(target.path(), backup.clone())["imported"], true);
    let first_files = pre_import_files(target.path());
    let first_value = load(target.path(), "settings")["value"].clone();
    let first_revision = load(target.path(), "settings")["revision"]
        .as_i64()
        .unwrap();
    assert_eq!(import(target.path(), backup)["imported"], true);
    let second_files = pre_import_files(target.path());
    assert_eq!(second_files.len(), first_files.len() + 1);
    for path in first_files {
        assert!(path.exists());
    }
    assert_eq!(load(target.path(), "settings")["value"], first_value);
    assert!(
        load(target.path(), "settings")["revision"]
            .as_i64()
            .unwrap()
            > first_revision
    );
}

#[test]
fn empty_backup_clears_documents_without_deleting_the_lyrics_cache() {
    let empty = tempdir().unwrap();
    let backup = run(empty.path(), json!({"op":"exportBackup"}));
    let target = tempdir().unwrap();
    populated_backup(target.path());
    let digest = "cd".repeat(32);
    let before_lyrics = run(target.path(), json!({"op":"readLyrics","digest":digest}));
    assert!(before_lyrics["value"].is_object());
    assert_eq!(import(target.path(), backup)["imported"], true);
    for kind in ["settings", "theme", "productivity", "clipboard"] {
        assert_eq!(load(target.path(), kind), json!({"revision":0}));
    }
    assert_eq!(
        run(target.path(), json!({"op":"readLyrics","digest":digest}),),
        before_lyrics
    );
}

#[test]
fn oversized_backup_is_rejected_without_writing() {
    let source = tempdir().unwrap();
    let target = tempdir().unwrap();
    let original = save(target.path(), "settings", 0, json!({"dock":"left"}));
    let mut backup = populated_backup(source.path());
    backup["documents"]["settings"]["value"]["weatherCity"] = json!("超".repeat(6 * 1024 * 1024));
    assert_eq!(import(target.path(), backup), json!({"error":"tooLarge"}));
    assert_eq!(load(target.path(), "settings"), original);
    assert!(!target.path().join("backups").exists());
}

fn create_v1_database(root: &Path) {
    fs::create_dir_all(root).unwrap();
    let db = Connection::open(root.join(DATABASE)).unwrap();
    db.execute_batch(
        "CREATE TABLE documents (
            kind TEXT PRIMARY KEY NOT NULL CHECK (kind IN ('settings','theme','productivity','clipboard')),
            revision INTEGER NOT NULL CHECK (revision > 0),
            payload TEXT NOT NULL
        );
        CREATE TABLE lyrics (
            digest TEXT PRIMARY KEY NOT NULL CHECK (length(digest) = 64),
            fetched_at REAL NOT NULL,
            payload TEXT NOT NULL,
            size_bytes INTEGER NOT NULL CHECK (size_bytes > 0)
        );
        CREATE INDEX lyrics_by_age ON lyrics(fetched_at);",
    )
    .unwrap();
    db.pragma_update(None, "application_id", APPLICATION_ID)
        .unwrap();
    db.pragma_update(None, "user_version", 1).unwrap();
    let value = Document::Settings.validate(json!({"dock":"left"})).unwrap();
    db.execute(
        "INSERT INTO documents(kind, revision, payload) VALUES ('settings', 4, ?1)",
        [serde_json::to_string(&value).unwrap()],
    )
    .unwrap();
}

fn write_legacy_settings(root: &Path, source: &str, contents: &str) -> PathBuf {
    let directory = root.parent().unwrap().join(source);
    fs::create_dir_all(&directory).unwrap();
    let path = directory.join("settings.txt");
    fs::write(&path, contents).unwrap();
    path
}

fn preview_legacy(root: &Path) -> Value {
    run(root, json!({"op":"legacyMigrationPreview"}))
}

#[test]
fn upgrades_v1_database_and_preserves_documents() {
    let dir = tempdir().unwrap();
    let root = dir.path().join("QiyuNext");
    create_v1_database(&root);
    let loaded = load(&root, "settings");
    assert_eq!(loaded["revision"], 4);
    assert_eq!(loaded["value"]["dock"], "left");
    let db = Connection::open(root.join(DATABASE)).unwrap();
    let version: i32 = db
        .pragma_query_value(None, "user_version", |row| row.get(0))
        .unwrap();
    assert_eq!(version, SCHEMA);
    let metadata: bool = db
        .query_row(
            "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type='table' AND name='metadata')",
            [],
            |row| row.get(0),
        )
        .unwrap();
    assert!(metadata);
}

#[test]
fn legacy_migration_maps_allowlisted_preferences_once_and_preserves_current_data() {
    let dir = tempdir().unwrap();
    let root = dir.path().join("QiyuNext");
    let original = save(
        &root,
        "settings",
        0,
        json!({"dock":"bottom","mailHost":"imap.example.test","mailUsername":"keep-me"}),
    );
    let legacy_path = write_legacy_settings(
        &root,
        "Qiyu",
        "language=zh-CN\n\
         dock=left\n\
         island_size=120\n\
         skin=glass\n\
         read_notifications=1\n\
         calendar_auto_sync=1\n\
         water_minutes=45\n\
         water_start=9\n\
         water_end=22\n\
         sit_remind=1\n\
         weather_city=杭州\n\
         mail_password=must-not-migrate\n\
         token=must-not-migrate\n",
    );
    let legacy_bytes = fs::read(&legacy_path).unwrap();
    let preview = preview_legacy(&root);
    assert_eq!(preview["available"], true);
    assert_eq!(preview["source"], "qiyu");
    assert!(preview["settingsCount"].as_u64().unwrap() >= 8);
    assert!(!preview.to_string().contains("must-not-migrate"));
    assert!(!preview.to_string().contains("imap.example.test"));

    let imported = run(&root, json!({"op":"legacyMigrationImport","source":"qiyu"}));
    assert_eq!(imported["imported"], true);
    assert_eq!(imported["restartRequired"], true);
    let settings = load(&root, "settings")["value"].clone();
    assert_eq!(settings["dock"], "left");
    assert_eq!(settings["scale"], 1.2);
    assert_eq!(settings["language"], "simplifiedChinese");
    assert_eq!(settings["notificationEnabled"], true);
    assert_eq!(settings["calendarEnabled"], true);
    assert_eq!(settings["waterRemindersEnabled"], true);
    assert_eq!(settings["standRemindersEnabled"], true);
    assert_eq!(settings["weatherCity"], "杭州");
    assert_eq!(settings["mailHost"], "imap.example.test");
    assert_eq!(settings["mailUsername"], "keep-me");
    assert_eq!(load(&root, "theme")["value"]["selected"], "graphite");
    assert_eq!(fs::read(&legacy_path).unwrap(), legacy_bytes);
    assert!(!load(&root, "settings")["revision"].is_null());
    assert_ne!(load(&root, "settings")["revision"], original["revision"]);
    assert!(!pre_import_files(&root).is_empty());

    assert_eq!(preview_legacy(&root)["alreadyImported"], true);
    assert_eq!(
        run(&root, json!({"op":"legacyMigrationImport","source":"qiyu"})),
        json!({"error":"alreadyDone"})
    );
}

#[test]
fn legacy_migration_chooses_newest_source_and_rejects_the_other_source() {
    let dir = tempdir().unwrap();
    let root = dir.path().join("QiyuNext");
    write_legacy_settings(&root, "Qiyu", "dock=left\n");
    std::thread::sleep(Duration::from_millis(20));
    write_legacy_settings(&root, "Jarvis", "dock=right\n");
    let preview = preview_legacy(&root);
    assert_eq!(preview["source"], "jarvis");
    assert_eq!(
        run(&root, json!({"op":"legacyMigrationImport","source":"qiyu"})),
        json!({"error":"invalid"})
    );
    assert_eq!(
        run(
            &root,
            json!({"op":"legacyMigrationImport","source":"jarvis"})
        )["imported"],
        true
    );
    assert_eq!(load(&root, "settings")["value"]["dock"], "right");
}

#[test]
fn failed_legacy_migration_rolls_back_without_writing_the_one_time_marker() {
    let dir = tempdir().unwrap();
    let root = dir.path().join("QiyuNext");
    let original = save(&root, "settings", 0, json!({"dock":"bottom"}));
    write_legacy_settings(&root, "Qiyu", "dock=left\n");
    let db = prepare(&root).unwrap();
    db.execute_batch(
        "CREATE TRIGGER fail_legacy AFTER UPDATE ON documents BEGIN
             SELECT RAISE(ABORT, 'synthetic legacy failure');
         END;",
    )
    .unwrap();
    assert_eq!(
        run(&root, json!({"op":"legacyMigrationImport","source":"qiyu"})),
        json!({"error":"unavailable"})
    );
    assert_eq!(load(&root, "settings"), original);
    assert_eq!(preview_legacy(&root)["alreadyImported"], false);
    db.execute_batch("DROP TRIGGER fail_legacy").unwrap();
    assert_eq!(
        run(&root, json!({"op":"legacyMigrationImport","source":"qiyu"}))["imported"],
        true
    );
}

#[test]
fn malformed_or_empty_legacy_settings_are_not_offered() {
    let dir = tempdir().unwrap();
    let root = dir.path().join("QiyuNext");
    write_legacy_settings(&root, "Qiyu", "not a key value file\n# only comments\n");
    let preview = preview_legacy(&root);
    assert_eq!(preview["available"], false);
    assert_eq!(preview["alreadyImported"], false);
    assert!(preview.get("source").is_none());
}

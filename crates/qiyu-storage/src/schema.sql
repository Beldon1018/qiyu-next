CREATE TABLE documents (
    kind TEXT PRIMARY KEY NOT NULL CHECK (kind IN ('settings', 'theme', 'productivity', 'clipboard')),
    revision INTEGER NOT NULL CHECK (revision > 0),
    payload TEXT NOT NULL
);
CREATE TABLE lyrics (
    digest TEXT PRIMARY KEY NOT NULL CHECK (length(digest) = 64),
    fetched_at REAL NOT NULL,
    payload TEXT NOT NULL,
    size_bytes INTEGER NOT NULL CHECK (size_bytes > 0)
);
CREATE INDEX lyrics_by_age ON lyrics(fetched_at);
CREATE TABLE metadata (
    key TEXT PRIMARY KEY NOT NULL,
    value TEXT NOT NULL
);

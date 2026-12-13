# IMAP Mail and Verification Codes

## Scope

The optional `Mail` module reads the latest messages from an IMAP inbox and
surfaces verification codes in the shared island scene.

- Mail is disabled by default.
- Enable it from **Settings → Modules & Services → Manage Modules…**.
- Configure an account from **Settings → Modules & Services → Mail account…**.
- Configured provider presets include iCloud, Gmail / Google Workspace,
  Outlook / Microsoft 365, QQ Mail, and 163 Mail.
- Custom IMAP hosts are supported.

## Connection protocol

The network client lives in the separate Rust crate `qiyu-mail`, keeping
`qiyu-core` filesystem/network-free.

- Direct TLS IMAP, default port `993`
- Certificate and hostname verification through platform-native TLS, TLS 1.2+
- DNS hostname validation with URL schemes, ports, user-info and IP literals rejected
- 10-second TCP connect timeout and 15-second read/write timeout
- Latest five messages from the configured mailbox
- Header fetch plus the first 16 KiB of message text
- No attachments are downloaded
- Passwords are never included in diagnostics or scene JSON

The Mail scene shows:

- unread indicators
- sender, subject, time, and a short text snippet
- a highlighted verification code when one is detected
- copy-code and manual-refresh actions
- setup, loading, empty, and authentication-error states

## Verification code detection

The shared parser recognizes common English and Chinese phrases such as:

- verification code
- security code
- one-time code
- OTP
- 验证码
- 校验码
- 动态码
- 认证码

Only 4–8 digit runs near one of those phrases are accepted. The first detected
code is also sent through the native reminder surface once per changed value.

## Credential storage

- macOS uses the system Keychain through `Security.framework`.
- Windows uses Windows Credential Manager (`CredWriteW` / `CredReadW`).
- Non-secret server, port, mailbox, and username settings use the normal app
  settings store.
- Passwords are read only when a fetch or explicit connection test is required.

Removing an account deletes its stored password.

## Provider notes

Many providers require an app-specific password rather than the normal account
password. Some accounts or organizations disable password-based IMAP entirely.
OAuth2/XOAUTH2 is supported by supplying an access token through the
`QIYU_MAIL_OAUTH_TOKEN` environment variable and using the provider's IMAP
host. The native shells send the token only to the selected IMAP connection and
redact it from errors; it is not written to scene JSON or diagnostics.

Microsoft Graph and Exchange Web Services are not implemented as separate
connectors yet. Exchange Online accounts that expose IMAP use the same OAuth2
path; organizations that disable IMAP must use a Graph connector in a future
release.

## Verification

```bash
./scripts/macos-mail-credential-smoke.sh
./scripts/macos-mail-regression.sh
./scripts/macos-mail-account-capture.sh
cargo test -p qiyu-mail
cargo test -p qiyu-core mail
```

The smoke test writes and removes a temporary Keychain item. The visual fixtures
cover a populated Mail card and the IMAP account sheet. Network login itself
requires a real account and is not run in CI.

## Known limits

- IMAP only; no OAuth2 or Microsoft Graph
- no message body viewer, reply, delete, archive, or mark-read actions
- no attachment or image handling
- no background fetch after the app quits
- Windows Credential Manager and live IMAP behavior still need native Windows
  runtime verification
- the stable `imap` 2.4 dependency currently emits a future-incompatibility warning
  from `imap-proto`; `chrono` is also now marked unmaintained through this
  connector stack. Both are explicitly recorded in `deny.toml` tracking and
  must disappear when the IMAP connector is replaced

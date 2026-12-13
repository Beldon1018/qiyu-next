# Network security

## Shared URL policy

All HTTP clients call the Rust ABI `qiyu_network_url_allowed` before a request.
The policy is intentionally small and fails closed:

- HTTPS only
- TLS port 443 only, or the implicit default port
- no URL usernames or passwords
- no URL fragments
- ASCII DNS hostnames only; lookalike IPs, user-info tricks and malformed
  authorities are rejected
- exact provider hostname or an explicitly scoped provider suffix
- every redirect is blocked by the native client, so a 30x response cannot
  escape the allowlist

Both native clients require TLS 1.2 or newer and use the operating system's
certificate trust and hostname verification. There is no certificate-bypass
callback and no plaintext downgrade path.

## Allowed destinations

| Purpose | Hosts |
| --- | --- |
| Weather geocoding | `geocoding-api.open-meteo.com` |
| Weather forecast | `api.open-meteo.com` |
| Lyrics | `lrclib.net`, `www.lrclib.net` |
| Media artwork | `y.gtimg.cn` plus suffixes `bytecdn.cn`, `byteimg.com`, `douyincdn.com`, `douyinpic.com`, `gtimg.cn`, `kugou.com`, `kuwo.cn`, `music.126.net` |
| Updates | `api.github.com`, `github.com`, `github-releases.githubusercontent.com`, `objects.githubusercontent.com`, `raw.githubusercontent.com`, plus configured exact hosts |

Suffix matching accepts the suffix itself or a subdomain, so
`p3.douyinpic.com` is allowed while `douyinpic.com.evil.example` and
`evil-douyinpic.com` are not.

## Update channel

`QIYU_UPDATE_FEED` must be an HTTPS URL on one of the default GitHub hosts or an
exact host listed in `QIYU_UPDATE_ALLOWED_HOSTS`:

```sh
export QIYU_UPDATE_FEED="https://updates.example.com/qiyu.json"
export QIYU_UPDATE_ALLOWED_HOSTS="updates.example.com,objects.githubusercontent.com"
```

The release URL inside the update manifest is checked by the same policy before
the About window stores or opens it. Direct package URLs additionally require a
valid SHA-256 digest and optional bounded size; see
[`SUPPLY-CHAIN.md`](SUPPLY-CHAIN.md). An invalid or redirected feed is reported
as unavailable rather than silently following an unapproved location.

`QIYU_REPOSITORY_URL` is also opened only when it passes the HTTPS update-host
policy.

## Media artwork

Soda Music may expose a signed artwork URL. Qiyu downloads it only when its host
matches the media allowlist, the MIME type starts with `image/`, the response is
2xx, and the payload is at most 10 MiB. Otherwise it falls back to the existing
window-only capture path or the placeholder artwork. Redirects are never
followed for artwork.

MediaRemote artwork is read from a local cache file and is not a network
request. Windows SMTC thumbnails arrive through the system media contract and
are not fetched from arbitrary URLs.

## Mail exception

IMAP account hosts are user-configured rather than part of the HTTP allowlist.
They are constrained separately:

- a DNS hostname with at least one dot
- no scheme, port, user-info, IP literal, localhost or malformed label
- native TLS with certificate and hostname verification enabled
- TLS 1.2 minimum
- no invalid-certificate or invalid-hostname bypass

Passwords stay in Keychain or Credential Manager and are never written to
network diagnostics.

## Verification

```bash
./scripts/macos-network-smoke.sh
cargo test --locked -p qiyu-core -p qiyu-mail -p qiyu-ffi
dotnet run --project platforms/windows/tests/PermissionSmoke -c Release
```

The smoke tests use synthetic URLs and do not make external network requests.
They cover scheme/host/port/user-info rejection, suffix lookalikes, custom update
hosts, embedded credentials and the native ABI. `macos-lyrics-smoke.sh` remains a
separate optional live-network check.

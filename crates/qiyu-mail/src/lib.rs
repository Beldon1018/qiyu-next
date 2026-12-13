use std::net::{TcpStream, ToSocketAddrs};
use std::time::Duration;

use chrono::{DateTime, Local};
use imap::types::Flag;
use qiyu_core::{extract_verification_code, MailMessage};
use serde::{Deserialize, Serialize};

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct MailFetchConfig {
    #[serde(default)]
    pub host: String,
    #[serde(default = "default_port")]
    pub port: u16,
    #[serde(default)]
    pub username: String,
    #[serde(default)]
    pub password: String,
    #[serde(default)]
    pub oauth_access_token: String,
    #[serde(default = "default_mailbox")]
    pub mailbox: String,
    #[serde(default = "default_limit")]
    pub limit: usize,
}

#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct MailFetchResult {
    pub account_label: String,
    pub messages: Vec<MailMessage>,
    pub verification_code: Option<String>,
}

#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct MailFetchResponse {
    pub result: Option<MailFetchResult>,
    pub error: Option<String>,
}

pub fn fetch_mail(config: &MailFetchConfig) -> MailFetchResponse {
    match fetch_mail_inner(config) {
        Ok(result) => MailFetchResponse {
            result: Some(result),
            error: None,
        },
        Err(error) => MailFetchResponse {
            result: None,
            error: Some(sanitize_error(
                &error,
                &config.password,
                &config.oauth_access_token,
            )),
        },
    }
}

fn fetch_mail_inner(config: &MailFetchConfig) -> Result<MailFetchResult, String> {
    validate(config)?;
    let tcp = connect_tcp(&config.host, config.port)?;
    tcp.set_read_timeout(Some(Duration::from_secs(15)))
        .map_err(|error| format!("Unable to set IMAP read timeout: {error}"))?;
    tcp.set_write_timeout(Some(Duration::from_secs(15)))
        .map_err(|error| format!("Unable to set IMAP write timeout: {error}"))?;
    let tls = native_tls::TlsConnector::builder()
        .min_protocol_version(Some(native_tls::Protocol::Tlsv12))
        .danger_accept_invalid_certs(false)
        .danger_accept_invalid_hostnames(false)
        .build()
        .map_err(|error| format!("Unable to initialise TLS: {error}"))?;
    let stream = tls
        .connect(&config.host, tcp)
        .map_err(|error| format!("TLS connection failed: {error}"))?;
    let mut client = imap::Client::new(stream);
    client
        .read_greeting()
        .map_err(|error| format!("IMAP greeting failed: {error}"))?;
    let mut session = if config.oauth_access_token.is_empty() {
        client
            .login(&config.username, &config.password)
            .map_err(|error| format!("IMAP login failed: {}", error.0))?
    } else {
        let auth = XOAuth2 {
            user: config.username.clone(),
            access_token: config.oauth_access_token.clone(),
        };
        client
            .authenticate("XOAUTH2", &auth)
            .map_err(|error| format!("IMAP OAuth login failed: {}", error.0))?
    };
    session
        .select(&config.mailbox)
        .map_err(|error| format!("Unable to select mailbox: {error}"))?;
    let mut sequences: Vec<u32> = session
        .search("ALL")
        .map_err(|error| format!("IMAP search failed: {error}"))?
        .into_iter()
        .collect();
    sequences.sort_unstable();
    let limit = config.limit.clamp(1, 10);
    let start = sequences.len().saturating_sub(limit);
    let selected = &sequences[start..];
    if selected.is_empty() {
        let _ = session.logout();
        return Ok(MailFetchResult {
            account_label: config.username.clone(),
            messages: Vec::new(),
            verification_code: None,
        });
    }
    let ids = selected
        .iter()
        .map(u32::to_string)
        .collect::<Vec<_>>()
        .join(",");
    let fetched = session
        .fetch(
            ids,
            "(UID FLAGS BODY.PEEK[HEADER] BODY.PEEK[TEXT]<0.16384>)",
        )
        .map_err(|error| format!("IMAP fetch failed: {error}"))?;
    let mut messages: Vec<MailMessage> = fetched.iter().filter_map(parse_fetch).collect();
    messages.sort_by(|left, right| right.id.cmp(&left.id));
    messages.truncate(limit);
    let verification_code = messages
        .iter()
        .find_map(|message| message.verification_code.clone());
    let _ = session.logout();
    Ok(MailFetchResult {
        account_label: config.username.clone(),
        messages,
        verification_code,
    })
}

fn parse_fetch(message: &imap::types::Fetch) -> Option<MailMessage> {
    let header = message.header()?;
    let (headers, _) = mailparse::parse_headers(header).ok()?;
    let subject = header_value(&headers, "Subject");
    let from = header_value(&headers, "From");
    let date = header_value(&headers, "Date");
    let raw_text = message.text().unwrap_or_default();
    let mut raw = Vec::with_capacity(header.len() + raw_text.len() + 4);
    raw.extend_from_slice(header);
    raw.extend_from_slice(b"\r\n\r\n");
    raw.extend_from_slice(raw_text);
    let body = mailparse::parse_mail(&raw)
        .ok()
        .and_then(|mail| mail.get_body().ok())
        .unwrap_or_else(|| String::from_utf8_lossy(raw_text).into_owned());
    let context = format!("{subject}\n{from}\n{body}");
    let verification_code = extract_verification_code(&context);
    let unread = !message.flags().contains(&Flag::Seen);
    Some(MailMessage {
        id: message
            .uid
            .map(|uid| format!("uid-{uid}"))
            .unwrap_or_else(|| format!("seq-{}", message.message)),
        from: normalize_header(&from),
        subject: normalize_header(&subject),
        snippet: snippet(&body),
        received_label: format_received(&date),
        unread,
        verification_code,
    })
}

fn validate(config: &MailFetchConfig) -> Result<(), String> {
    let host = config.host.trim();
    if host.is_empty() {
        return Err("IMAP host is required".into());
    }
    if !valid_imap_hostname(host) {
        return Err("IMAP host must be a DNS hostname without a URL scheme or port".into());
    }
    if config.port == 0 {
        return Err("IMAP port is invalid".into());
    }
    if config.username.trim().is_empty() {
        return Err("IMAP username is required".into());
    }
    if config.password.is_empty() && config.oauth_access_token.is_empty() {
        return Err("IMAP password or OAuth access token is required".into());
    }
    if config.mailbox.trim().is_empty() {
        return Err("IMAP mailbox is required".into());
    }
    Ok(())
}

fn valid_imap_hostname(host: &str) -> bool {
    if host.is_empty()
        || host.len() > 253
        || host.parse::<std::net::IpAddr>().is_ok()
        || !host.contains('.')
        || host.starts_with('.')
        || host.ends_with('.')
    {
        return false;
    }
    host.split('.').all(|label| {
        !label.is_empty()
            && label.len() <= 63
            && !label.starts_with('-')
            && !label.ends_with('-')
            && label
                .bytes()
                .all(|byte| byte.is_ascii_alphanumeric() || byte == b'-')
    })
}

fn connect_tcp(host: &str, port: u16) -> Result<TcpStream, String> {
    let addresses = (host, port)
        .to_socket_addrs()
        .map_err(|error| format!("Unable to resolve IMAP host: {error}"))?;
    let mut last_error = String::from("No IMAP address resolved");
    for address in addresses {
        match TcpStream::connect_timeout(&address, Duration::from_secs(10)) {
            Ok(stream) => return Ok(stream),
            Err(error) => last_error = format!("Unable to connect to {address}: {error}"),
        }
    }
    Err(last_error)
}

fn header_value(headers: &[mailparse::MailHeader<'_>], name: &str) -> String {
    headers
        .iter()
        .find(|header| header.get_key_ref().eq_ignore_ascii_case(name))
        .map(|header| header.get_value())
        .unwrap_or_default()
}

fn normalize_header(value: &str) -> String {
    value.split_whitespace().collect::<Vec<_>>().join(" ")
}

fn snippet(value: &str) -> String {
    let normalized = value.split_whitespace().collect::<Vec<_>>().join(" ");
    let mut chars = normalized.chars();
    let snippet: String = chars.by_ref().take(120).collect();
    if chars.next().is_some() {
        format!("{snippet}…")
    } else {
        snippet
    }
}

fn format_received(value: &str) -> String {
    DateTime::parse_from_rfc2822(value)
        .map(|date| date.with_timezone(&Local).format("%H:%M").to_string())
        .unwrap_or_else(|_| {
            let mut chars = value.chars();
            chars.by_ref().take(20).collect()
        })
}

fn sanitize_error(error: &str, password: &str, oauth_access_token: &str) -> String {
    let mut value = error.to_owned();
    for secret in [password, oauth_access_token] {
        if !secret.is_empty() {
            value = value.replace(secret, "***");
        }
    }
    value
}

struct XOAuth2 {
    user: String,
    access_token: String,
}

impl imap::Authenticator for XOAuth2 {
    type Response = String;

    fn process(&self, _data: &[u8]) -> Self::Response {
        format!(
            "user={}\x01auth=Bearer {}\x01\x01",
            self.user, self.access_token
        )
    }
}

const fn default_port() -> u16 {
    993
}

fn default_mailbox() -> String {
    "INBOX".into()
}

const fn default_limit() -> usize {
    5
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn validates_host_and_credentials() {
        let mut config = MailFetchConfig {
            host: String::new(),
            port: 993,
            username: "me@example.com".into(),
            password: "secret".into(),
            oauth_access_token: String::new(),
            mailbox: "INBOX".into(),
            limit: 5,
        };
        assert!(validate(&config).is_err());
        config.host = "imap.example.com".into();
        assert!(validate(&config).is_ok());
        for invalid in [
            "https://imap.example.com",
            "imap.example.com:993",
            "user@imap.example.com",
            "127.0.0.1",
            "localhost",
            "-imap.example.com",
            "imap..example.com",
        ] {
            config.host = invalid.into();
            assert!(validate(&config).is_err(), "{invalid}");
        }
    }

    #[test]
    fn parses_verification_code_and_snippet_from_message() {
        let header = b"From: GitHub <noreply@github.com>\r\nSubject: Your verification code\r\nDate: Tue, 12 Dec 2026 12:40:00 +0800\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n";
        let text = b"Use 482193 to finish signing in. This code expires shortly.";
        let (headers, _) = mailparse::parse_headers(header).unwrap();
        let subject = header_value(&headers, "Subject");
        let raw = [header.as_slice(), text.as_slice()].concat();
        let body = mailparse::parse_mail(&raw).unwrap().get_body().unwrap();
        assert_eq!(
            extract_verification_code(&format!("{subject}\n{body}")),
            Some("482193".into())
        );
        assert!(snippet(&body).contains("482193"));
    }

    #[test]
    fn removes_password_from_errors() {
        assert_eq!(
            sanitize_error("login failed for secret", "secret", ""),
            "login failed for ***"
        );
    }

    #[test]
    fn oauth_token_can_replace_a_password_and_is_redacted() {
        let mut config = MailFetchConfig {
            host: "imap.example.com".into(),
            port: 993,
            username: "me@example.com".into(),
            password: String::new(),
            oauth_access_token: "oauth-secret".into(),
            mailbox: "INBOX".into(),
            limit: 5,
        };
        assert!(validate(&config).is_ok());
        config.password = "password-secret".into();
        assert_eq!(
            sanitize_error(
                "password-secret oauth-secret",
                &config.password,
                &config.oauth_access_token
            ),
            "*** ***"
        );
    }
}

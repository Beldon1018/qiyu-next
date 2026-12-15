//! IMAP transport shared by the snapshot fetcher and the desktop IDLE workers.
//! The caller may supply a direct socket or an HTTP CONNECT tunnel. TLS always
//! authenticates the mailbox host, never the proxy. No server login text escapes.
use std::io::{self, Read, Write};
use std::net::TcpStream;
use std::time::Duration;

const IO_TIMEOUT: Duration = Duration::from_secs(15);

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum SessionError {
    Host,
    Port,
    Username,
    Credential,
    Timeout,
    Tls,
    Greeting,
    ClientId,
    Rejected,
    Disconnected,
    Login,
}

impl std::fmt::Display for SessionError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        f.write_str(match self {
            Self::Host => "IMAP host must be a DNS hostname without a URL scheme or port",
            Self::Port => "IMAP requires an implicit TLS port (usually 993)",
            Self::Username => "Invalid IMAP username",
            Self::Credential => "IMAP password or OAuth access token is required",
            Self::Timeout => "Unable to set IMAP timeouts",
            Self::Tls => "IMAP TLS handshake or certificate validation failed",
            Self::Greeting => "Unexpected IMAP greeting",
            Self::ClientId => "IMAP server rejected the ID command",
            Self::Rejected => "IMAP login rejected",
            Self::Disconnected => "Connection dropped during IMAP login",
            Self::Login => "IMAP login failed",
        })
    }
}

impl std::error::Error for SessionError {}

pub fn validate_endpoint(host: &str, port: u16, username: &str) -> Result<(), SessionError> {
    if !super::valid_imap_hostname(host) {
        return Err(SessionError::Host);
    }
    if matches!(port, 0 | 143) {
        return Err(SessionError::Port);
    }
    if username.trim().is_empty() || username.len() > 256 || username.chars().any(char::is_control)
    {
        return Err(SessionError::Username);
    }
    Ok(())
}

/// Borrow the secret for authentication only; never include it in Debug or errors.
pub enum Auth<'a> {
    Password(&'a str),
    OAuth(&'a str),
}

impl Auth<'_> {
    pub fn validate(&self) -> Result<(), SessionError> {
        let (Self::Password(value) | Self::OAuth(value)) = self;
        if value.is_empty() || value.chars().any(char::is_control) {
            return Err(SessionError::Credential);
        }
        Ok(())
    }
}

pub struct MailStream(native_tls::TlsStream<TcpStream>);

impl Read for MailStream {
    fn read(&mut self, buf: &mut [u8]) -> io::Result<usize> {
        self.0.read(buf)
    }
}

impl Write for MailStream {
    fn write(&mut self, buf: &[u8]) -> io::Result<usize> {
        self.0.write(buf)
    }
    fn flush(&mut self) -> io::Result<()> {
        self.0.flush()
    }
}

impl imap::extensions::idle::SetReadTimeout for MailStream {
    fn set_read_timeout(&mut self, timeout: Option<Duration>) -> imap::Result<()> {
        // IDLE passes None on exit. Restore the ordinary command deadline.
        self.0
            .get_ref()
            .set_read_timeout(timeout.or(Some(IO_TIMEOUT)))
            .map_err(imap::Error::Io)
    }
}

pub fn needs_client_id(host: &str) -> bool {
    host.eq_ignore_ascii_case("imap.163.com") || host.eq_ignore_ascii_case("imap.126.com")
}

/// Authenticate a connected socket. Validate before dialing as well, so invalid
/// profiles never trigger a DNS lookup, a proxy request or a vault lookup.
pub fn open_session(
    tcp: TcpStream,
    host: &str,
    port: u16,
    username: &str,
    auth: Auth<'_>,
) -> Result<imap::Session<MailStream>, SessionError> {
    validate_endpoint(host, port, username)?;
    auth.validate()?;
    tcp.set_read_timeout(Some(IO_TIMEOUT))
        .and_then(|_| tcp.set_write_timeout(Some(IO_TIMEOUT)))
        .map_err(|_| SessionError::Timeout)?;
    let tls = native_tls::TlsConnector::builder()
        .min_protocol_version(Some(native_tls::Protocol::Tlsv12))
        .danger_accept_invalid_certs(false)
        .danger_accept_invalid_hostnames(false)
        .build()
        .map_err(|_| SessionError::Tls)?;
    let stream = tls.connect(host, tcp).map_err(|_| SessionError::Tls)?;
    login(MailStream(stream), username, auth, needs_client_id(host))
}

// Read without buffering past a line: the same stream then belongs to imap.
fn line(stream: &mut impl Read) -> io::Result<Vec<u8>> {
    let mut result = Vec::new();
    let mut byte = [0];
    while result.len() < 8192 {
        stream.read_exact(&mut byte)?;
        result.push(byte[0]);
        if result.ends_with(b"\r\n") {
            result.make_ascii_uppercase();
            return Ok(result);
        }
    }
    Err(io::ErrorKind::InvalidData.into())
}

fn client_id(stream: &mut (impl Read + Write)) -> io::Result<()> {
    stream.write_all(b"QI1 ID (\"name\" \"qiyu\" \"version\" \"0.1\" \"vendor\" \"qiyu\")\r\n")?;
    stream.flush()?;
    for _ in 0..20 {
        let reply = line(stream)?;
        if reply.starts_with(b"QI1 OK ") || reply == b"QI1 OK\r\n" {
            return Ok(());
        }
        if !reply.starts_with(b"* ") || reply.starts_with(b"* BYE") {
            break;
        }
    }
    Err(io::ErrorKind::InvalidData.into())
}

fn login<S: Read + Write>(
    mut stream: S,
    username: &str,
    auth: Auth<'_>,
    send_id: bool,
) -> Result<imap::Session<S>, SessionError> {
    let greeting = line(&mut stream).map_err(|_| SessionError::Greeting)?;
    if !greeting.starts_with(b"* OK ") && greeting != b"* OK\r\n" {
        return Err(SessionError::Greeting);
    }
    // NetEase requires RFC 2971 before LOGIN. imap 2.4 exposes ID only after login.
    if send_id {
        client_id(&mut stream).map_err(|_| SessionError::ClientId)?;
    }
    let client = imap::Client::new(stream);
    match auth {
        Auth::Password(password) => client.login(username, password),
        Auth::OAuth(access_token) => client.authenticate(
            "XOAUTH2",
            &XOAuth2 {
                user: username,
                access_token,
            },
        ),
    }
    .map_err(|(err, _)| match err {
        imap::Error::No(_) | imap::Error::Bad(_) => SessionError::Rejected,
        imap::Error::Io(_) => SessionError::Disconnected,
        _ => SessionError::Login,
    })
}

struct XOAuth2<'a> {
    user: &'a str,
    access_token: &'a str,
}

impl imap::Authenticator for XOAuth2<'_> {
    type Response = String;
    fn process(&self, _data: &[u8]) -> Self::Response {
        format!(
            "user={}\x01auth=Bearer {}\x01\x01",
            self.user, self.access_token
        )
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::io::Cursor;

    struct Wire<'a>(Cursor<&'a [u8]>, &'a mut Vec<u8>);
    impl Read for Wire<'_> {
        fn read(&mut self, buf: &mut [u8]) -> io::Result<usize> {
            self.0.read(buf)
        }
    }
    impl Write for Wire<'_> {
        fn write(&mut self, buf: &[u8]) -> io::Result<usize> {
            self.1.write(buf)
        }
        fn flush(&mut self) -> io::Result<()> {
            Ok(())
        }
    }
    #[test]
    fn invalid_identity_port_or_secret_never_reaches_transport() {
        for host in [
            "localhost",
            "127.0.0.1",
            "127.1",
            "user@server.com",
            "imap.invalid:993",
            "bad\n.name",
        ] {
            assert_eq!(
                validate_endpoint(host, 993, "user"),
                Err(SessionError::Host)
            );
        }
        for port in [0, 143] {
            assert_eq!(
                validate_endpoint("mail.example", port, "user"),
                Err(SessionError::Port)
            );
        }
        for user in ["", "   ", "me\r\nother", "a\x01b"] {
            assert_eq!(
                validate_endpoint("mail.example", 993, user),
                Err(SessionError::Username)
            );
        }
        assert_eq!(Auth::Password("").validate(), Err(SessionError::Credential));
        assert_eq!(
            Auth::OAuth("a\x01b").validate(),
            Err(SessionError::Credential)
        );
        assert!(validate_endpoint("mail.example", 1993, "student-id").is_ok());
    }
    #[test]
    fn id_precedes_login_and_invalid_id_stops_it() {
        let mut out = vec![];
        let wire = Wire(
            Cursor::new(b"* OK ready\r\n* ID NIL\r\nQI1 OK ID\r\na1 OK login\r\n"),
            &mut out,
        );
        assert!(login(wire, "test", Auth::Password("synthetic"), true).is_ok());
        let transcript = String::from_utf8(out).unwrap();
        assert!(transcript.starts_with("QI1 ID "));
        assert!(transcript.contains("\r\na1 LOGIN "));
        let mut out = vec![];
        let wire = Wire(Cursor::new(b"* OK ready\r\nQI1 NO not OK\r\n"), &mut out);
        assert!(matches!(
            login(wire, "test", Auth::Password("synthetic"), true),
            Err(SessionError::ClientId)
        ));
        assert!(!String::from_utf8(out).unwrap().contains("LOGIN"));
    }
    #[test]
    fn login_errors_never_echo_server_text() {
        let mut out = vec![];
        let wire = Wire(
            Cursor::new(b"* OK ready\r\na1 NO rejected synthetic\r\n"),
            &mut out,
        );
        let err = login(wire, "test", Auth::Password("synthetic"), false)
            .err()
            .unwrap();
        assert_eq!(err, SessionError::Rejected);
        assert!(!err.to_string().contains("synthetic"));
    }
    #[test]
    fn bad_or_oversized_greeting_stops_before_writing() {
        for input in [
            b"* BYE\r\n".to_vec(),
            b"* OKAY\r\n".to_vec(),
            vec![b'x'; 8200],
        ] {
            let mut out = vec![];
            let wire = Wire(Cursor::new(&input), &mut out);
            assert!(matches!(
                login(wire, "test", Auth::Password("synthetic"), false),
                Err(SessionError::Greeting)
            ));
            assert!(out.is_empty());
        }
    }
}

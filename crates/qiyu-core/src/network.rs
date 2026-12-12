const MAX_URL_BYTES: usize = 4096;
const MAX_EXTRA_HOSTS: usize = 32;
const MAX_HOST_BYTES: usize = 253;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(u32)]
pub enum NetworkPurpose {
    Weather = 0,
    Lyrics = 1,
    Update = 2,
    MediaArtwork = 3,
}

impl NetworkPurpose {
    pub const fn from_code(value: u32) -> Self {
        match value {
            1 => Self::Lyrics,
            2 => Self::Update,
            3 => Self::MediaArtwork,
            _ => Self::Weather,
        }
    }
}

/// Validates a network URL before a native HTTP client is allowed to use it.
///
/// The policy requires HTTPS, the default TLS port, no embedded credentials and
/// an exact or explicitly scoped provider hostname. Redirects are intentionally
/// blocked by native clients instead of silently bypassing this check.
pub fn network_url_allowed(url: &str, purpose: NetworkPurpose, extra_hosts: &str) -> bool {
    let Some(host) = parse_https_host(url) else {
        return false;
    };
    match purpose {
        NetworkPurpose::Weather => matches!(
            host.as_str(),
            "geocoding-api.open-meteo.com" | "api.open-meteo.com"
        ),
        NetworkPurpose::Lyrics => matches!(host.as_str(), "lrclib.net" | "www.lrclib.net"),
        NetworkPurpose::Update => update_hosts(extra_hosts).contains(&host),
        NetworkPurpose::MediaArtwork => media_artwork_host(&host),
    }
}

fn parse_https_host(url: &str) -> Option<String> {
    if url.is_empty() || url.len() > MAX_URL_BYTES || url.trim() != url || url.contains('#') {
        return None;
    }
    let (scheme, rest) = url.split_once("://")?;
    if !scheme.eq_ignore_ascii_case("https") || rest.is_empty() {
        return None;
    }
    let authority_end = rest.find(['/', '?']).unwrap_or(rest.len());
    let authority = &rest[..authority_end];
    if authority.is_empty()
        || authority.contains('@')
        || authority.contains('[')
        || authority.contains(']')
        || authority.contains('\\')
        || authority.chars().any(char::is_whitespace)
    {
        return None;
    }
    let (host, port) = match authority.split_once(':') {
        Some((host, port)) if !host.contains(':') && !port.contains(':') => {
            if port.parse::<u16>().ok() != Some(443) {
                return None;
            }
            (host, Some(443))
        }
        Some(_) => return None,
        None => (authority, None),
    };
    let host = host.to_ascii_lowercase();
    if !valid_dns_host(&host) {
        return None;
    }
    let _ = port;
    Some(host)
}

fn valid_dns_host(host: &str) -> bool {
    if host.is_empty()
        || host.len() > MAX_HOST_BYTES
        || host.starts_with('.')
        || host.ends_with('.')
        || !host.contains('.')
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

fn update_hosts(extra_hosts: &str) -> Vec<String> {
    let mut hosts = vec![
        "api.github.com".into(),
        "github.com".into(),
        "github-releases.githubusercontent.com".into(),
        "objects.githubusercontent.com".into(),
        "raw.githubusercontent.com".into(),
    ];
    for token in extra_hosts.split(',').take(MAX_EXTRA_HOSTS) {
        let token = token.trim().to_ascii_lowercase();
        if valid_dns_host(&token) {
            hosts.push(token);
        }
    }
    hosts.sort();
    hosts.dedup();
    hosts
}

fn media_artwork_host(host: &str) -> bool {
    const EXACT: &[&str] = &["y.gtimg.cn"];
    const SUFFIXES: &[&str] = &[
        "bytecdn.cn",
        "byteimg.com",
        "douyincdn.com",
        "douyinpic.com",
        "gtimg.cn",
        "kugou.com",
        "kuwo.cn",
        "music.126.net",
    ];
    EXACT.contains(&host)
        || SUFFIXES
            .iter()
            .any(|suffix| host == *suffix || host.ends_with(&format!(".{suffix}")))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn weather_and_lyrics_require_exact_https_hosts() {
        for (url, purpose) in [
            (
                "https://geocoding-api.open-meteo.com/v1/search?name=Shanghai",
                NetworkPurpose::Weather,
            ),
            (
                "https://api.open-meteo.com/v1/forecast?latitude=1",
                NetworkPurpose::Weather,
            ),
            (
                "https://lrclib.net/api/get?track_name=Song",
                NetworkPurpose::Lyrics,
            ),
        ] {
            assert!(network_url_allowed(url, purpose, ""));
        }
        for url in [
            "http://api.open-meteo.com/v1/forecast",
            "https://api.open-meteo.com.evil.example/v1/forecast",
            "https://user:pass@api.open-meteo.com/v1/forecast",
            "https://api.open-meteo.com:8443/v1/forecast",
            "https://api.open-meteo.com/v1/forecast#fragment",
            "https://api.open-meteo.com./v1/forecast",
            "https://api.open-meteo.com\\@evil.example/v1/forecast",
        ] {
            assert!(!network_url_allowed(url, NetworkPurpose::Weather, ""));
        }
    }

    #[test]
    fn artwork_allows_known_suffixes_but_not_lookalikes() {
        for url in [
            "https://p3-sign.douyinpic.com/cover.jpg",
            "https://p2.music.126.net/cover.jpg",
            "https://y.gtimg.cn/music/cover.jpg",
            "https://imge.kugou.com/cover.jpg",
        ] {
            assert!(network_url_allowed(url, NetworkPurpose::MediaArtwork, ""));
        }
        for url in [
            "https://douyinpic.com.evil.example/cover.jpg",
            "https://evil-douyinpic.com/cover.jpg",
            "http://p3.douyinpic.com/cover.jpg",
        ] {
            assert!(!network_url_allowed(url, NetworkPurpose::MediaArtwork, ""));
        }
    }

    #[test]
    fn update_hosts_are_explicit_and_configurable() {
        assert!(network_url_allowed(
            "https://github.com/example/qiyu/releases",
            NetworkPurpose::Update,
            ""
        ));
        assert!(!network_url_allowed(
            "https://updates.example.com/qiyu.json",
            NetworkPurpose::Update,
            ""
        ));
        assert!(network_url_allowed(
            "https://updates.example.com/qiyu.json",
            NetworkPurpose::Update,
            "github.com, updates.example.com"
        ));
        assert!(!network_url_allowed(
            "https://cdn.updates.example.com/qiyu.json",
            NetworkPurpose::Update,
            "updates.example.com"
        ));
        assert!(!network_url_allowed(
            "https://updates.example.com/qiyu.json",
            NetworkPurpose::Update,
            "https://updates.example.com"
        ));
    }

    #[test]
    fn unknown_purposes_default_to_strict_weather_policy() {
        assert!(network_url_allowed(
            "https://api.open-meteo.com/v1/forecast",
            NetworkPurpose::from_code(99),
            ""
        ));
        assert!(!network_url_allowed(
            "https://github.com/example",
            NetworkPurpose::from_code(99),
            ""
        ));
    }
}

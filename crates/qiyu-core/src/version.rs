use std::cmp::Ordering;

/// Compares two semantic version strings. Build metadata is ignored and
/// prerelease identifiers follow semver precedence.
pub fn compare_versions(left: &str, right: &str) -> Option<Ordering> {
    let left = ParsedVersion::parse(left)?;
    let right = ParsedVersion::parse(right)?;
    Some(left.cmp(&right))
}

#[derive(Clone, Debug, Eq, PartialEq)]
struct ParsedVersion {
    core: Vec<u64>,
    prerelease: Vec<String>,
}

impl ParsedVersion {
    fn parse(value: &str) -> Option<Self> {
        let trimmed = value.trim().trim_start_matches('v');
        let without_build = trimmed.split('+').next()?;
        let (core, prerelease) = match without_build.split_once('-') {
            Some((core, prerelease)) => (core, Some(prerelease)),
            None => (without_build, None),
        };
        let mut numbers = core
            .split('.')
            .map(|part| part.parse::<u64>().ok())
            .collect::<Option<Vec<_>>>()?;
        if numbers.is_empty() || numbers.len() > 4 {
            return None;
        }
        while numbers.len() < 4 {
            numbers.push(0);
        }
        let prerelease = prerelease
            .map(|value| value.split('.').map(str::to_owned).collect())
            .unwrap_or_default();
        Some(Self {
            core: numbers,
            prerelease,
        })
    }
}

impl Ord for ParsedVersion {
    fn cmp(&self, other: &Self) -> Ordering {
        match self.core.cmp(&other.core) {
            Ordering::Equal => compare_prerelease(&self.prerelease, &other.prerelease),
            ordering => ordering,
        }
    }
}

impl PartialOrd for ParsedVersion {
    fn partial_cmp(&self, other: &Self) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

fn compare_prerelease(left: &[String], right: &[String]) -> Ordering {
    match (left.is_empty(), right.is_empty()) {
        (true, true) => return Ordering::Equal,
        (true, false) => return Ordering::Greater,
        (false, true) => return Ordering::Less,
        (false, false) => {}
    }
    for (left, right) in left.iter().zip(right) {
        let ordering = match (left.parse::<u64>(), right.parse::<u64>()) {
            (Ok(left), Ok(right)) => left.cmp(&right),
            (Ok(_), Err(_)) => Ordering::Less,
            (Err(_), Ok(_)) => Ordering::Greater,
            (Err(_), Err(_)) => left.cmp(right),
        };
        if ordering != Ordering::Equal {
            return ordering;
        }
    }
    left.len().cmp(&right.len())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn compares_release_versions() {
        assert_eq!(compare_versions("0.1.0", "0.1.1"), Some(Ordering::Less));
        assert_eq!(compare_versions("v1.2", "1.2.0"), Some(Ordering::Equal));
        assert_eq!(
            compare_versions("2.0.0+build.4", "2.0.0+build.9"),
            Some(Ordering::Equal)
        );
    }

    #[test]
    fn prerelease_sorts_before_release() {
        assert_eq!(
            compare_versions("1.0.0-beta.2", "1.0.0"),
            Some(Ordering::Less)
        );
        assert_eq!(
            compare_versions("1.0.0-beta.2", "1.0.0-beta.11"),
            Some(Ordering::Less)
        );
    }

    #[test]
    fn malformed_versions_are_rejected() {
        assert_eq!(compare_versions("one.two", "1.0"), None);
        assert_eq!(compare_versions("1.0.0.0.1", "1.0"), None);
    }
}

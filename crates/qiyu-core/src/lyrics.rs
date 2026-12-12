use serde::{Deserialize, Serialize};

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct LyricsLine {
    pub time_ms: f64,
    pub text: String,
}

/// Parses the common LRC subset used by public lyric providers.
///
/// Multiple timestamps on one line and `[mm:ss.xx]` / `[hh:mm:ss.xxx]`
/// timestamps are supported. Metadata tags such as `[ar:Artist]` are ignored.
pub fn parse_lrc(source: &str) -> Vec<LyricsLine> {
    let mut lines = Vec::new();
    for raw in source.lines() {
        let mut rest = raw.trim();
        let mut timestamps = Vec::new();
        while rest.starts_with('[') {
            let Some(end) = rest.find(']') else {
                break;
            };
            let tag = &rest[1..end];
            if let Some(time_ms) = parse_timestamp(tag) {
                timestamps.push(time_ms);
            }
            rest = rest[end + 1..].trim_start();
        }
        let text = rest.trim();
        if timestamps.is_empty() || text.is_empty() {
            continue;
        }
        for time_ms in timestamps {
            lines.push(LyricsLine {
                time_ms,
                text: text.to_owned(),
            });
        }
    }
    lines.sort_by(|left, right| left.time_ms.total_cmp(&right.time_ms));
    lines.dedup_by(|right, left| {
        if (right.time_ms - left.time_ms).abs() < 0.001 {
            left.text = right.text.clone();
            true
        } else {
            false
        }
    });
    lines
}

/// Returns the lyric line active at the supplied playback position.
pub fn active_line_index(lines: &[LyricsLine], position_ms: f64) -> Option<usize> {
    if lines.is_empty() || position_ms < lines[0].time_ms {
        return None;
    }
    let index = lines.partition_point(|line| line.time_ms <= position_ms);
    index.checked_sub(1)
}

fn parse_timestamp(tag: &str) -> Option<f64> {
    let mut parts = tag.split(':');
    let first = parts.next()?.trim().parse::<f64>().ok()?;
    let second = parts.next()?.trim().parse::<f64>().ok()?;
    let (hours, minutes, seconds) = if let Some(third) = parts.next() {
        if parts.next().is_some() {
            return None;
        }
        (first, second, third.trim().parse::<f64>().ok()?)
    } else {
        (0.0, first, second)
    };
    if !(0.0..60.0).contains(&minutes) || !(0.0..60.0).contains(&seconds) {
        return None;
    }
    Some(((hours * 3600.0) + (minutes * 60.0) + seconds) * 1000.0)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parses_timestamps_metadata_and_multiple_marks() {
        let source = "[ar:Artist]\n[00:01.20]First\n[00:03.50][00:05.00]Second\n[01:02]Third";
        let lines = parse_lrc(source);
        assert_eq!(lines.len(), 4);
        assert_eq!(lines[0].time_ms, 1_200.0);
        assert_eq!(lines[1].text, "Second");
        assert_eq!(lines[2].time_ms, 5_000.0);
        assert_eq!(lines[3].time_ms, 62_000.0);
    }

    #[test]
    fn active_line_uses_last_timestamp_at_or_before_position() {
        let lines = parse_lrc("[00:01.00]One\n[00:03.00]Two\n[00:05.00]Three");
        assert_eq!(active_line_index(&lines, 500.0), None);
        assert_eq!(active_line_index(&lines, 3_000.0), Some(1));
        assert_eq!(active_line_index(&lines, 4_990.0), Some(1));
        assert_eq!(active_line_index(&lines, 90_000.0), Some(2));
    }

    #[test]
    fn invalid_and_empty_lyrics_are_safe() {
        assert!(parse_lrc("no timestamps here").is_empty());
        assert!(parse_lrc("[99:99.00]invalid").is_empty());
        assert_eq!(active_line_index(&[], 10.0), None);
    }
}

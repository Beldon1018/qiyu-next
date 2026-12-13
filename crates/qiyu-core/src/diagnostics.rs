use serde::Serialize;

const HARD_MAX_BYTES: usize = 1024 * 1024;
const MAX_LINE_BYTES: usize = 2048;

#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct SanitizedDiagnostics {
    pub text: String,
    pub truncated: bool,
    pub redacted: bool,
}

pub fn sanitize_diagnostics(
    text: &str,
    home_paths: &[String],
    max_bytes: usize,
) -> SanitizedDiagnostics {
    let limit = max_bytes.clamp(64, HARD_MAX_BYTES);
    let mut redacted = false;
    let mut output = String::with_capacity(text.len().min(limit));
    let total_lines = text.lines().count();
    for line in text.lines().take(4096) {
        let mut line = line.chars().take(MAX_LINE_BYTES).collect::<String>();
        for home in home_paths {
            if home.len() >= 3 && line.contains(home) {
                line = line.replace(home, "~");
                redacted = true;
            }
        }
        let (next, changed) = redact_home_segments(&line);
        line = next;
        redacted |= changed;
        let (next, changed) = redact_emails(&line);
        line = next;
        redacted |= changed;
        let (next, changed) = redact_assignments(&line);
        line = next;
        redacted |= changed;
        let (next, changed) = redact_long_tokens(&line);
        line = next;
        redacted |= changed;

        if !output.is_empty() {
            output.push('\n');
        }
        output.push_str(&line);
    }
    let (mut text, byte_truncated) = truncate_utf8(output, limit);
    let line_truncated = total_lines > 4096;
    if line_truncated && !byte_truncated {
        text.push_str("\n[truncated]");
    }
    SanitizedDiagnostics {
        text,
        truncated: byte_truncated || line_truncated,
        redacted,
    }
}

fn redact_home_segments(text: &str) -> (String, bool) {
    let mut value = text.to_string();
    let mut changed = false;
    for prefix in ["/Users/", "/home/"] {
        while let Some(start) = value.find(prefix) {
            let user_start = start + prefix.len();
            let remainder = &value[user_start..];
            let user_end = remainder
                .find(['/', '\\', ' ', '\t', '\r', '\n', '"', '\''])
                .unwrap_or(remainder.len());
            if user_end == 0 {
                break;
            }
            let end = user_start + user_end;
            value.replace_range(start..end, "~");
            changed = true;
        }
    }
    let mut search = 0;
    while let Some(relative) = value[search..].find("\\Users\\") {
        let start = search + relative;
        let user_start = start + "\\Users\\".len();
        let remainder = &value[user_start..];
        let user_end = remainder
            .find(['\\', '/', ' ', '\t', '\r', '\n', '"', '\''])
            .unwrap_or(remainder.len());
        if user_end == 0 {
            break;
        }
        let end = user_start + user_end;
        let drive_letter = start
            .checked_sub(2)
            .and_then(|index| value.as_bytes().get(index).copied())
            .filter(u8::is_ascii_alphabetic)
            .filter(|_| value.as_bytes().get(start - 1) == Some(&b':'));
        let (replace_start, replacement) = if let Some(drive) = drive_letter {
            (start - 2, format!("{}:\\Users\\[user]", drive as char))
        } else {
            (start, "\\Users\\[user]".into())
        };
        value.replace_range(replace_start..end, &replacement);
        changed = true;
        search = replace_start + replacement.len();
    }
    (value, changed)
}

fn redact_emails(text: &str) -> (String, bool) {
    let mut output = String::with_capacity(text.len());
    let mut rest = text;
    let mut changed = false;
    while let Some(at) = rest.find('@') {
        let left = rest[..at]
            .char_indices()
            .rev()
            .take_while(|(_, character)| is_email_character(*character))
            .last()
            .map(|(index, _)| index)
            .unwrap_or(at);
        let right = rest[at + 1..]
            .char_indices()
            .take_while(|(_, character)| is_email_character(*character))
            .last()
            .map(|(index, character)| at + 1 + index + character.len_utf8())
            .unwrap_or(at + 1);
        if left < at && right > at + 1 {
            output.push_str(&rest[..left]);
            output.push_str("[email]");
            rest = &rest[right..];
            changed = true;
        } else {
            output.push_str(&rest[..=at]);
            rest = &rest[at + 1..];
        }
    }
    output.push_str(rest);
    (output, changed)
}

fn is_email_character(character: char) -> bool {
    character.is_alphanumeric() || matches!(character, '.' | '_' | '%' | '+' | '-')
}

fn redact_assignments(text: &str) -> (String, bool) {
    const SENSITIVE: &[&str] = &[
        "artist",
        "authorization",
        "body",
        "code",
        "cookie",
        "credential",
        "email",
        "id",
        "lyric",
        "message",
        "password",
        "passwd",
        "secret",
        "title",
        "token",
        "user",
        "username",
        "value",
        "verificationcode",
        "verification_code",
    ];
    let mut output = String::with_capacity(text.len());
    let mut rest = text;
    let mut changed = false;
    while let Some(separator) = find_assignment_separator(rest) {
        let (before, _) = rest.split_at(separator.index);
        output.push_str(before);
        output.push(separator.character);
        let value_start = separator.index + separator.character.len_utf8();
        let value = &rest[value_start..];
        let leading = value.len() - value.trim_start().len();
        let trimmed = &value[leading..];
        let key = last_key(before);
        let sensitive = SENSITIVE.contains(&key.as_str());
        let word_end = trimmed
            .find([' ', '\t', '\r', '\n', ',', ';'])
            .unwrap_or(trimmed.len());
        let end = if sensitive {
            sensitive_value_end(trimmed)
        } else {
            word_end
        };
        output.push_str(&value[..leading]);
        if end > 0 && sensitive {
            output.push_str("[redacted]");
            changed = true;
        } else {
            output.push_str(&trimmed[..end]);
        }
        rest = &trimmed[end..];
    }
    output.push_str(rest);
    (output, changed)
}

struct AssignmentSeparator {
    index: usize,
    character: char,
}

fn find_assignment_separator(text: &str) -> Option<AssignmentSeparator> {
    for (index, character) in text.char_indices() {
        if character == '=' || character == ':' {
            let key = last_key(&text[..index]);
            if !key.is_empty() {
                return Some(AssignmentSeparator { index, character });
            }
        }
    }
    None
}

fn sensitive_value_end(text: &str) -> usize {
    let hard_end = text.find(['\r', '\n', ',', ';']).unwrap_or(text.len());
    for (index, character) in text.char_indices().skip(1) {
        if index >= hard_end {
            break;
        }
        if !character.is_whitespace() {
            continue;
        }
        let candidate = &text[index..];
        let trimmed = candidate.trim_start();
        if trimmed.is_empty() {
            return index;
        }
        let token_end = trimmed
            .find([' ', '\t', '\r', '\n', ',', ';'])
            .unwrap_or(trimmed.len());
        let token = &trimmed[..token_end];
        if let Some(separator) = find_assignment_separator(token) {
            if separator.index > 0 {
                return index;
            }
        }
    }
    hard_end
}

fn last_key(text: &str) -> String {
    text.split(|character: char| !character.is_ascii_alphanumeric() && character != '_')
        .next_back()
        .unwrap_or_default()
        .to_ascii_lowercase()
}

fn redact_long_tokens(text: &str) -> (String, bool) {
    let mut output = String::with_capacity(text.len());
    let mut changed = false;
    for token in text.split_inclusive(char::is_whitespace) {
        let value = token.trim_end_matches(char::is_whitespace);
        let whitespace = &token[value.len()..];
        let normalized = value.trim_matches(['"', '\'', '(', ')', '[', ']']);
        if normalized.len() >= 40
            && normalized
                .bytes()
                .all(|byte| byte.is_ascii_alphanumeric() || matches!(byte, b'-' | b'_' | b'.'))
        {
            output.push_str("[token]");
            changed = true;
        } else {
            output.push_str(value);
        }
        output.push_str(whitespace);
    }
    (output, changed)
}

fn truncate_utf8(mut text: String, limit: usize) -> (String, bool) {
    if text.len() <= limit {
        return (text, false);
    }
    let marker = "\n[truncated]";
    let target = limit.saturating_sub(marker.len());
    let mut boundary = target.min(text.len());
    while !text.is_char_boundary(boundary) {
        boundary = boundary.saturating_sub(1);
    }
    text.truncate(boundary);
    text.push_str(marker);
    let truncated = text.len() > limit;
    if truncated {
        let mut boundary = limit;
        while !text.is_char_boundary(boundary) {
            boundary = boundary.saturating_sub(1);
        }
        text.truncate(boundary);
    }
    (text, true)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn redacts_home_paths_emails_and_secret_assignments() {
        let value = concat!(
            "/Users/alice/Library/Application Support/Qiyu\n",
            "C:\\Users\\alice\\AppData\\Local\\QiyuNext\n",
            "contact 小黑@example.com password=hunter2 token: abcdef\n",
            "QIYU_MEDIA title=Secret Song artist=Alice body=Hello value=hidden id=123",
        );
        let result = sanitize_diagnostics(
            value,
            &["/Users/alice".into(), "C:\\Users\\alice".into()],
            4096,
        );
        assert!(result.redacted);
        assert!(!result.text.contains("alice"));
        assert!(!result.text.contains("小黑@"));
        assert!(!result.text.contains("hunter2"));
        assert!(!result.text.contains("Secret Song"));
        assert!(!result.text.contains("Hello"));
        assert!(result.text.contains("[email]"));
        assert!(result.text.contains("[redacted]"));
        let windows = sanitize_diagnostics("C:\\Users\\bob\\secret.txt", &[], 4096);
        assert!(!windows.text.contains("bob"));
        assert!(windows.text.contains("C:\\Users\\[user]"));
    }

    #[test]
    fn leaves_normal_diagnostic_fields_readable() {
        let input = "Qiyu Next Diagnostics
App Version: 0.1.0
Platform: macOS
Scale: 100%";
        let result = sanitize_diagnostics(input, &[], 4096);
        assert_eq!(result.text, input);
        assert!(!result.truncated);
        assert!(!result.redacted);
    }

    #[test]
    fn truncation_is_utf8_safe_and_bounded() {
        let input = "诊断".repeat(200);
        let result = sanitize_diagnostics(&input, &[], 100);
        assert!(result.truncated);
        assert!(result.text.len() <= 100);
        assert!(result.text.ends_with("[truncated]"));
        assert!(std::str::from_utf8(result.text.as_bytes()).is_ok());
    }
}

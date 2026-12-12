use serde::{Deserialize, Serialize};

use crate::localization::Locale;
use crate::placement::Dock;
use crate::scene::{Align, Element, Scene};
use crate::{tokens::*, ui};

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum MailState {
    #[default]
    Disabled,
    NeedsSetup,
    Loading,
    Ready,
    Error,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct MailMessage {
    pub id: String,
    #[serde(default)]
    pub from: String,
    #[serde(default)]
    pub subject: String,
    #[serde(default)]
    pub snippet: String,
    #[serde(default)]
    pub received_label: String,
    #[serde(default)]
    pub unread: bool,
    #[serde(default)]
    pub verification_code: Option<String>,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct MailSnapshot {
    #[serde(default)]
    pub state: MailState,
    #[serde(default)]
    pub account_label: String,
    #[serde(default)]
    pub messages: Vec<MailMessage>,
    #[serde(default)]
    pub verification_code: Option<String>,
    #[serde(default)]
    pub error: Option<String>,
}

impl Default for MailSnapshot {
    fn default() -> Self {
        Self {
            state: MailState::Disabled,
            account_label: String::new(),
            messages: Vec::new(),
            verification_code: None,
            error: None,
        }
    }
}

pub fn mail_scene_for_dock(dock: Dock, locale: Locale, snapshot: &MailSnapshot) -> Scene {
    let card = ui::main_card(dock);
    let (x, y, w) = (card.x + 22., card.y, card.width - 44.);
    let mut e = vec![
        ui::panel("main-card", card),
        ui::heading("mail-heading", card, localized(locale, "Mail")),
    ];
    let account = if snapshot.account_label.trim().is_empty() {
        localized(locale, "No account")
    } else {
        &snapshot.account_label
    };
    e.push(ui::label(
        "mail-account",
        "text.secondary",
        x,
        y + 43.,
        w - 85.,
        account,
        CAPTION_SIZE,
    ));
    e.push(Element::rect(
        "mail-refresh-hit",
        "rim",
        x + w - 80.,
        y + 19.,
        80.,
        32.,
        16.,
    ));
    e.push(
        Element::text(
            "mail-refresh",
            "text.primary",
            x + w - 80.,
            y + 27.,
            80.,
            18.,
            localized(locale, "Refresh"),
            CAPTION_SIZE,
            Align::Center,
        )
        .semibold(),
    );
    let code = snapshot
        .verification_code
        .as_deref()
        .filter(|code| snapshot.state == MailState::Ready && !code.trim().is_empty());
    if let Some(code) = code {
        e.push(
            Element::rect("mail-code-panel", "accent", x, y + 70., w, 65., 16.).with_opacity(0.12),
        );
        e.push(ui::label(
            "mail-code-label",
            "text.secondary",
            x + 16.,
            y + 78.,
            188.,
            localized(locale, "Verification code"),
            CAPTION_SIZE,
        ));
        e.push(ui::label("mail-code", "accent", x + 16., y + 95., 198., code, 24.).semibold());
        e.push(Element::rect(
            "mail-copy-code-hit",
            "accent",
            x + w - 86.,
            y + 86.,
            70.,
            34.,
            17.,
        ));
        e.push(
            Element::text(
                "mail-copy-code",
                "surface",
                x + w - 86.,
                y + 94.,
                70.,
                21.,
                localized(locale, "Copy"),
                13.,
                Align::Center,
            )
            .semibold(),
        );
    }
    let state =
        match snapshot.state {
            MailState::Disabled => Some(localized(
                locale,
                "Enable Mail in Modules to check your inbox.",
            )),
            MailState::NeedsSetup => Some(localized(
                locale,
                "Add an IMAP account in Settings to load mail.",
            )),
            MailState::Loading => Some(localized(locale, "Checking inbox…")),
            MailState::Error => Some(snapshot.error.as_deref().unwrap_or(
                if locale == Locale::ZhCn {
                    "无法加载邮件"
                } else {
                    "Unable to load mail."
                },
            )),
            MailState::Ready if snapshot.messages.is_empty() => {
                Some(localized(locale, "Inbox is clear."))
            }
            MailState::Ready => None,
        };
    if let Some(value) = state {
        if code.is_none() {
            e.push(ui::rule("mail-empty-rule", x, y + 70., w));
        }
        e.push(Element::text(
            "mail-state",
            if snapshot.state == MailState::Error {
                "danger"
            } else {
                "text.secondary"
            },
            x,
            y + if code.is_some() { 153. } else { 89. },
            w,
            24.,
            value,
            13.,
            Align::Center,
        ));
    } else {
        let (offset, limit) = if code.is_some() { (142., 2) } else { (70., 3) };
        for (i, msg) in snapshot.messages.iter().take(limit).enumerate() {
            let top = y + offset + i as f32 * 69.;
            if i > 0 {
                e.push(ui::rule(&format!("mail-line-{i}"), x, top, w));
            }
            e.push(Element::circle(
                &format!("mail-unread-{i}"),
                if msg.unread { "accent" } else { "rim" },
                x,
                top + 13.,
                7.,
            ));
            e.push(
                ui::label(
                    &format!("mail-from-{i}"),
                    "text.primary",
                    x + 16.,
                    top + 7.,
                    w - 88.,
                    &truncate(&msg.from, 40),
                    BODY_SIZE,
                )
                .semibold(),
            );
            e.push(Element::text(
                &format!("mail-time-{i}"),
                "text.secondary",
                x + w - 67.,
                top + 8.,
                67.,
                18.,
                &msg.received_label,
                CAPTION_SIZE,
                Align::Right,
            ));
            e.push(ui::label(
                &format!("mail-subject-{i}"),
                "text.primary",
                x + 16.,
                top + 27.,
                w - 16.,
                &truncate(&msg.subject, 58),
                13.,
            ));
            e.push(ui::label(
                &format!("mail-snippet-{i}"),
                "text.secondary",
                x + 16.,
                top + 46.,
                w - 16.,
                &truncate(&msg.snippet, 70),
                CAPTION_SIZE,
            ));
        }
    }
    ui::page(dock, e)
}

pub fn extract_verification_code(text: &str) -> Option<String> {
    let lower = text.to_lowercase();
    let keywords = [
        "verification code",
        "security code",
        "one-time code",
        "your code is",
        "code is",
        "otp",
        "验证码",
        "校验码",
        "动态码",
        "认证码",
    ];
    for keyword in keywords {
        for (position, _) in lower.match_indices(keyword) {
            let after_start = position + keyword.len();
            let after_end = char_boundary_at_or_before(&lower, lower.len().min(after_start + 56));
            if after_end > after_start {
                if let Some(code) = first_code(&lower[after_start..after_end]) {
                    return Some(code);
                }
            }
            let before_start = char_boundary_at_or_after(&lower, position.saturating_sub(32));
            if position > before_start {
                if let Some(code) = last_code(&lower[before_start..position]) {
                    return Some(code);
                }
            }
        }
    }
    None
}

fn char_boundary_at_or_before(text: &str, mut index: usize) -> usize {
    while index > 0 && !text.is_char_boundary(index) {
        index -= 1;
    }
    index
}

fn char_boundary_at_or_after(text: &str, mut index: usize) -> usize {
    while index < text.len() && !text.is_char_boundary(index) {
        index += 1;
    }
    index
}

fn first_code(text: &str) -> Option<String> {
    digit_runs(text)
        .into_iter()
        .find(|(_, length)| (4..=8).contains(length))
        .map(|(start, length)| text[start..start + length].to_string())
}

fn last_code(text: &str) -> Option<String> {
    digit_runs(text)
        .into_iter()
        .rfind(|(_, length)| (4..=8).contains(length))
        .map(|(start, length)| text[start..start + length].to_string())
}

fn digit_runs(text: &str) -> Vec<(usize, usize)> {
    let bytes = text.as_bytes();
    let mut runs = Vec::new();
    let mut index = 0;
    while index < bytes.len() {
        if bytes[index].is_ascii_digit() {
            let start = index;
            while index < bytes.len() && bytes[index].is_ascii_digit() {
                index += 1;
            }
            runs.push((start, index - start));
        } else {
            index += 1;
        }
    }
    runs
}

fn truncate(text: &str, limit: usize) -> String {
    let mut chars = text.chars();
    let value: String = chars.by_ref().take(limit).collect();
    if chars.next().is_some() {
        format!("{value}…")
    } else {
        value
    }
}

fn localized(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::ZhCn, "Mail") => "邮件",
        (_, "Mail") => "Mail",
        (Locale::ZhCn, "No account") => "未配置账户",
        (_, "No account") => "No account",
        (Locale::ZhCn, "Refresh") => "刷新",
        (_, "Refresh") => "Refresh",
        (Locale::ZhCn, "Verification code") => "验证码",
        (_, "Verification code") => "Verification code",
        (Locale::ZhCn, "Copy") => "复制",
        (_, "Copy") => "Copy",
        (Locale::ZhCn, "Enable Mail in Modules to check your inbox.") => {
            "在模块设置中启用邮件后即可检查收件箱。"
        }
        (_, "Enable Mail in Modules to check your inbox.") => {
            "Enable Mail in Modules to check your inbox."
        }
        (Locale::ZhCn, "Add an IMAP account in Settings to load mail.") => {
            "请在设置中添加 IMAP 账户。"
        }
        (_, "Add an IMAP account in Settings to load mail.") => {
            "Add an IMAP account in Settings to load mail."
        }
        (Locale::ZhCn, "Checking inbox…") => "正在检查收件箱…",
        (_, "Checking inbox…") => "Checking inbox…",
        (Locale::ZhCn, "Inbox is clear.") => "收件箱暂无新邮件。",
        (_, "Inbox is clear.") => "Inbox is clear.",
        (Locale::ZhCn, "Local IMAP · verification codes stay on this device") => {
            "本机 IMAP · 验证码仅保存在此设备"
        }
        (_, "Local IMAP · verification codes stay on this device") => {
            "Local IMAP · verification codes stay on this device"
        }
        _ => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn snapshot() -> MailSnapshot {
        MailSnapshot {
            state: MailState::Ready,
            account_label: "me@example.com".into(),
            messages: vec![MailMessage {
                id: "m1".into(),
                from: "GitHub".into(),
                subject: "Your verification code".into(),
                snippet: "Use 482193 to finish signing in.".into(),
                received_label: "12:40".into(),
                unread: true,
                verification_code: Some("482193".into()),
            }],
            verification_code: Some("482193".into()),
            error: None,
        }
    }

    #[test]
    fn extracts_english_and_chinese_verification_codes() {
        assert_eq!(
            extract_verification_code("Your verification code is 482193."),
            Some("482193".into())
        );
        assert_eq!(
            extract_verification_code("您的验证码：739201，请在 10 分钟内使用。"),
            Some("739201".into())
        );
        assert_eq!(
            extract_verification_code(
                "这是一段很长的中文说明用于验证字符边界不会导致崩溃。您的验证码为 638291，请尽快完成登录。"
            ),
            Some("638291".into())
        );
        assert_eq!(
            extract_verification_code("482193 is your verification code"),
            Some("482193".into())
        );
    }

    #[test]
    fn ignores_long_numbers_and_text_without_context() {
        assert_eq!(extract_verification_code("Order 12345678 shipped"), None);
        assert_eq!(extract_verification_code("Reference 2026"), None);
    }

    #[test]
    fn mail_scene_shows_code_and_message_rows() {
        let scene = mail_scene_for_dock(Dock::Top, Locale::ZhCn, &snapshot());
        assert!(scene.elements.iter().any(|item| item.id == "mail-code"));
        assert!(scene
            .elements
            .iter()
            .any(|item| item.id == "mail-copy-code-hit"));
        assert!(scene
            .elements
            .iter()
            .any(|item| item.id == "mail-subject-0"));
        assert!(scene
            .elements
            .iter()
            .any(|item| item.text.as_deref() == Some("邮件")));
    }

    #[test]
    fn mail_scene_handles_setup_error_and_empty_states() {
        let mut value = MailSnapshot {
            state: MailState::NeedsSetup,
            ..MailSnapshot::default()
        };
        let setup = mail_scene_for_dock(Dock::Left, Locale::En, &value);
        assert!(setup.elements.iter().any(|item| item.id == "mail-state"));

        value.state = MailState::Error;
        value.error = Some("Authentication failed".into());
        let error = mail_scene_for_dock(Dock::Top, Locale::En, &value);
        assert!(error
            .elements
            .iter()
            .any(|item| item.text.as_deref() == Some("Authentication failed")));

        value.state = MailState::Ready;
        value.error = None;
        let empty = mail_scene_for_dock(Dock::Top, Locale::En, &value);
        assert!(empty
            .elements
            .iter()
            .any(|item| item.text.as_deref() == Some("Inbox is clear.")));
    }
}

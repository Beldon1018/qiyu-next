use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::localization::Locale;
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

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
    let card = main_card(dock);
    let mut elements = vec![
        panel(card),
        Element::text(
            "mail-heading",
            "text.secondary",
            card.x + 20.0,
            card.y + 16.0,
            170.0,
            16.0,
            localized(locale, "Mail"),
            9.0,
            Align::Left,
        ),
        Element::text(
            "mail-account",
            "text.secondary",
            card.x + 20.0,
            card.y + 36.0,
            250.0,
            18.0,
            if snapshot.account_label.trim().is_empty() {
                localized(locale, "No account")
            } else {
                &snapshot.account_label
            },
            10.0,
            Align::Left,
        ),
        Element::rect(
            "mail-refresh-hit",
            "rim",
            card.x + card.width - 76.0,
            card.y + 14.0,
            56.0,
            26.0,
            8.0,
        )
        .with_opacity(0.2),
        Element::text(
            "mail-refresh",
            "text.secondary",
            card.x + card.width - 76.0,
            card.y + 19.0,
            56.0,
            16.0,
            localized(locale, "Refresh"),
            8.0,
            Align::Center,
        ),
        Element::line(
            "mail-divider",
            "rim",
            card.x + 20.0,
            card.y + 64.0,
            card.width - 40.0,
            1.0,
            1.0,
        ),
    ];

    let mut content_y = card.y + 78.0;
    if let Some(code) = snapshot.verification_code.as_deref() {
        elements.push(
            Element::rect(
                "mail-code-panel",
                "accent",
                card.x + 20.0,
                content_y,
                card.width - 40.0,
                54.0,
                12.0,
            )
            .with_opacity(0.12),
        );
        elements.push(Element::text(
            "mail-code-label",
            "text.secondary",
            card.x + 32.0,
            content_y + 8.0,
            150.0,
            14.0,
            localized(locale, "Verification code"),
            8.0,
            Align::Left,
        ));
        elements.push(Element::text(
            "mail-code",
            "accent",
            card.x + 32.0,
            content_y + 23.0,
            190.0,
            24.0,
            code,
            18.0,
            Align::Left,
        ));
        elements.push(
            Element::rect(
                "mail-copy-code-hit",
                "rim",
                card.x + card.width - 100.0,
                content_y + 13.0,
                68.0,
                28.0,
                8.0,
            )
            .with_opacity(0.2),
        );
        elements.push(Element::text(
            "mail-copy-code",
            "text.secondary",
            card.x + card.width - 100.0,
            content_y + 19.0,
            68.0,
            16.0,
            localized(locale, "Copy"),
            8.0,
            Align::Center,
        ));
        content_y += 66.0;
    }

    match snapshot.state {
        MailState::Disabled => elements.push(Element::text(
            "mail-state",
            "text.secondary",
            card.x + 20.0,
            content_y + 10.0,
            310.0,
            38.0,
            localized(locale, "Enable Mail in Modules to check your inbox."),
            10.0,
            Align::Left,
        )),
        MailState::NeedsSetup => elements.push(Element::text(
            "mail-state",
            "text.secondary",
            card.x + 20.0,
            content_y + 10.0,
            310.0,
            38.0,
            localized(locale, "Add an IMAP account in Settings to load mail."),
            10.0,
            Align::Left,
        )),
        MailState::Loading => elements.push(Element::text(
            "mail-state",
            "text.secondary",
            card.x + 20.0,
            content_y + 10.0,
            310.0,
            38.0,
            localized(locale, "Checking inbox…"),
            10.0,
            Align::Left,
        )),
        MailState::Error => elements.push(Element::text(
            "mail-state",
            "danger",
            card.x + 20.0,
            content_y + 6.0,
            310.0,
            52.0,
            snapshot.error.as_deref().unwrap_or("Unable to load mail."),
            9.0,
            Align::Left,
        )),
        MailState::Ready => {
            if snapshot.messages.is_empty() {
                elements.push(Element::text(
                    "mail-state",
                    "text.secondary",
                    card.x + 20.0,
                    content_y + 10.0,
                    310.0,
                    32.0,
                    localized(locale, "Inbox is clear."),
                    10.0,
                    Align::Left,
                ));
            } else {
                let message_limit = if snapshot.verification_code.is_some() {
                    2
                } else {
                    3
                };
                for (index, message) in snapshot.messages.iter().take(message_limit).enumerate() {
                    let y = content_y + index as f32 * 48.0;
                    elements.push(Element::circle(
                        &format!("mail-unread-{index}"),
                        if message.unread { "accent" } else { "rim" },
                        card.x + 22.0,
                        y + 8.0,
                        7.0,
                    ));
                    elements.push(Element::text(
                        &format!("mail-from-{index}"),
                        "text.primary",
                        card.x + 38.0,
                        y,
                        205.0,
                        17.0,
                        &truncate(&message.from, 32),
                        10.0,
                        Align::Left,
                    ));
                    elements.push(Element::text(
                        &format!("mail-time-{index}"),
                        "text.secondary",
                        card.x + card.width - 92.0,
                        y,
                        72.0,
                        15.0,
                        &message.received_label,
                        8.0,
                        Align::Right,
                    ));
                    elements.push(Element::text(
                        &format!("mail-subject-{index}"),
                        "text.primary",
                        card.x + 38.0,
                        y + 17.0,
                        card.width - 130.0,
                        16.0,
                        &truncate(&message.subject, 46),
                        9.0,
                        Align::Left,
                    ));
                    elements.push(Element::text(
                        &format!("mail-snippet-{index}"),
                        "text.secondary",
                        card.x + 38.0,
                        y + 31.0,
                        card.width - 70.0,
                        14.0,
                        &truncate(&message.snippet, 58),
                        8.0,
                        Align::Left,
                    ));
                }
            }
        }
    }

    elements.push(Element::text(
        "mail-hint",
        "text.secondary",
        card.x + 20.0,
        card.y + 276.0,
        310.0,
        14.0,
        localized(
            locale,
            "Local IMAP · verification codes stay on this device",
        ),
        8.0,
        Align::Left,
    ));
    scene(dock, elements)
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

fn main_card(dock: Dock) -> Rect {
    let island = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Expanded,
    )
    .island;
    Rect::new(island.x + 190.0, island.y + 104.0, 360.0, 304.0)
}

fn panel(card: Rect) -> Element {
    Element::rect(
        "mail-panel",
        "surface.raised",
        card.x,
        card.y,
        card.width,
        card.height,
        18.0,
    )
    .with_shadow()
}

fn scene(dock: Dock, elements: Vec<Element>) -> Scene {
    let _ = dock;
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        elements,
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

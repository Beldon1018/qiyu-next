use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::localization::Locale;
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

pub const NOTIFICATION_QUEUE_LIMIT: usize = 20;
const CARD_WIDTH: f32 = 376.0;
const CARD_HEIGHT: f32 = 84.0;
const CARD_GAP: f32 = 8.0;

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum NotificationPriority {
    Low,
    #[default]
    Normal,
    High,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum NotificationPreviewMode {
    #[default]
    Full,
    TitleOnly,
    Hidden,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct NotificationItem {
    pub id: String,
    pub source_id: String,
    pub app_name: String,
    pub title: String,
    #[serde(default)]
    pub body: String,
    #[serde(default)]
    pub received_at_ms: f64,
    #[serde(default)]
    pub priority: NotificationPriority,
    #[serde(default)]
    pub has_app_icon: bool,
}

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct NotificationSnapshot {
    #[serde(default)]
    pub items: Vec<NotificationItem>,
    #[serde(default)]
    pub preview_mode: NotificationPreviewMode,
    #[serde(default)]
    pub do_not_disturb: bool,
}

pub fn normalize_notifications(items: Vec<NotificationItem>) -> Vec<NotificationItem> {
    let mut normalized = Vec::with_capacity(items.len());
    for item in items {
        if let Some(existing) = normalized
            .iter_mut()
            .find(|existing: &&mut NotificationItem| existing.id == item.id)
        {
            *existing = item;
        } else {
            normalized.push(item);
        }
    }
    normalized.sort_by(|left, right| {
        priority_rank(right.priority)
            .cmp(&priority_rank(left.priority))
            .then_with(|| right.received_at_ms.total_cmp(&left.received_at_ms))
    });
    normalized.truncate(NOTIFICATION_QUEUE_LIMIT);
    normalized
}

pub fn notification_scene_for_dock(
    dock: Dock,
    locale: Locale,
    snapshot: &NotificationSnapshot,
) -> Scene {
    let mut scene = Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Collapsed,
        page_insets: None,
        activity: None,
        elements: Vec::new(),
    };
    let items = normalize_notifications(snapshot.items.clone());
    let visible: Vec<_> = items
        .iter()
        .filter(|item| !snapshot.do_not_disturb || item.priority == NotificationPriority::High)
        .collect();
    let Some(item) = visible.first() else {
        return scene;
    };
    let (title, body) = preview_text(item, snapshot.preview_mode, locale);
    let compact = body.is_empty();
    let card = card_rect(dock, if compact { 64. } else { CARD_HEIGHT });
    let badge_top = (card.height - 42.) / 2.;
    let unread = visible.len();

    let x = card.x;
    let y = card.y;
    let e = &mut scene.elements;
    e.push(
        Element::rect(
            "notification-surface",
            "surface",
            x,
            y,
            card.width,
            card.height,
            24.,
        )
        .with_shadow(),
    );
    let role = if item.priority == NotificationPriority::High {
        "warning"
    } else {
        "accent"
    };
    e.push(Element::rect(
        "notification-badge",
        role,
        x + 16.,
        y + badge_top,
        42.,
        42.,
        13.,
    ));
    e.push(
        Element::text(
            "notification-badge-text",
            "surface",
            x + 16.,
            y + badge_top + 9.,
            42.,
            24.,
            &app_initial(&item.app_name),
            18.,
            Align::Center,
        )
        .semibold(),
    );
    if item.has_app_icon {
        e.push(Element::image(
            "notification-icon",
            "notification-icon",
            x + 16.,
            y + badge_top,
            42.,
            42.,
            13.,
        ));
    }
    e.push(
        crate::ui::label(
            "notification-app",
            role,
            x + 72.,
            y + 10.,
            card.width - if compact && unread > 1 { 148. } else { 120. },
            &item.app_name,
            12.,
        )
        .semibold(),
    );
    e.push(
        crate::ui::label(
            "notification-title",
            "text.primary",
            x + 72.,
            y + 28.,
            card.width - if compact && unread > 1 { 148. } else { 120. },
            title,
            16.,
        )
        .semibold(),
    );
    if !compact {
        e.push(crate::ui::label(
            "notification-body",
            "text.secondary",
            x + 72.,
            y + 53.,
            card.width - 120.,
            body,
            13.,
        ));
    }
    if unread > 1 {
        let count_x = x + card.width - if compact { 69. } else { 38. };
        let count_y = y + if compact { 21. } else { 45. };
        e.push(Element::circle(
            "notification-count-bg",
            role,
            count_x,
            count_y,
            22.,
        ));
        e.push(
            Element::text(
                "notification-count",
                "surface",
                count_x,
                count_y + 3.,
                22.,
                18.,
                &unread.to_string(),
                12.,
                Align::Center,
            )
            .semibold(),
        );
    }
    crate::ui::cross(
        e,
        "notification-dismiss-hit",
        x + card.width - 42.,
        y + if compact { 17. } else { 9. },
    );
    scene
}

pub fn notification_scene_for_dock_json(
    dock: Dock,
    locale: Locale,
    snapshot_json: &str,
) -> Result<Scene, serde_json::Error> {
    let snapshot = serde_json::from_str(snapshot_json)?;
    Ok(notification_scene_for_dock(dock, locale, &snapshot))
}

pub fn notification_card_rect(dock: Dock) -> Rect {
    card_rect(dock, CARD_HEIGHT)
}

fn card_rect(dock: Dock, height: f32) -> Rect {
    let island = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Collapsed,
    )
    .island;
    let (x, y) = match dock {
        Dock::Top => (
            (CANVAS_WIDTH - CARD_WIDTH) / 2.0,
            island.y + island.height + CARD_GAP,
        ),
        Dock::Bottom => (
            (CANVAS_WIDTH - CARD_WIDTH) / 2.0,
            island.y - height - CARD_GAP,
        ),
        Dock::Left => (
            island.x + island.width + CARD_GAP,
            (CANVAS_HEIGHT - height) / 2.0,
        ),
        Dock::Right => (
            island.x - CARD_WIDTH - CARD_GAP,
            (CANVAS_HEIGHT - height) / 2.0,
        ),
    };
    Rect::new(x, y, CARD_WIDTH, height)
}

fn preview_text(
    item: &NotificationItem,
    mode: NotificationPreviewMode,
    locale: Locale,
) -> (&str, &str) {
    let title = item.title.trim();
    let body = item.body.trim();
    let fallback = localized(locale, "New message");
    match mode {
        NotificationPreviewMode::Hidden => (fallback, ""),
        NotificationPreviewMode::TitleOnly => (if title.is_empty() { fallback } else { title }, ""),
        NotificationPreviewMode::Full if title.is_empty() && !body.is_empty() => (body, ""),
        NotificationPreviewMode::Full => (if title.is_empty() { fallback } else { title }, body),
    }
}

fn priority_rank(priority: NotificationPriority) -> u8 {
    match priority {
        NotificationPriority::Low => 0,
        NotificationPriority::Normal => 1,
        NotificationPriority::High => 2,
    }
}

fn app_initial(app_name: &str) -> String {
    app_name.chars().next().unwrap_or('•').to_string()
}

fn localized(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::ZhCn, "New message") => "新消息",
        (_, "New message") => "New message",
        _ => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn item(id: &str, priority: NotificationPriority, received_at_ms: f64) -> NotificationItem {
        NotificationItem {
            id: id.into(),
            source_id: "com.tencent.xinwechat".into(),
            app_name: "微信".into(),
            title: "Alice".into(),
            body: "Hello".into(),
            received_at_ms,
            priority,
            has_app_icon: true,
        }
    }

    #[test]
    fn queue_deduplicates_orders_by_priority_and_limits_size() {
        let mut items = vec![
            item("normal", NotificationPriority::Normal, 20.0),
            item("high", NotificationPriority::High, 10.0),
            item("new-normal", NotificationPriority::Normal, 30.0),
            item("normal", NotificationPriority::Normal, 40.0),
        ];
        for index in 0..25 {
            items.push(item(
                &format!("extra-{index}"),
                NotificationPriority::Low,
                index as f64,
            ));
        }
        let normalized = normalize_notifications(items);
        assert_eq!(normalized.len(), NOTIFICATION_QUEUE_LIMIT);
        assert_eq!(normalized[0].id, "high");
        assert_eq!(normalized[1].id, "normal");
        assert_eq!(normalized[1].received_at_ms, 40.0);
    }

    #[test]
    fn privacy_modes_never_leak_hidden_content() {
        let mut snapshot = NotificationSnapshot {
            items: vec![item("one", NotificationPriority::Normal, 1.0)],
            preview_mode: NotificationPreviewMode::Hidden,
            do_not_disturb: false,
        };
        let scene = notification_scene_for_dock(Dock::Top, Locale::ZhCn, &snapshot);
        let title = scene
            .elements
            .iter()
            .find(|element| element.id == "notification-title")
            .unwrap();
        assert_eq!(title.text.as_deref(), Some("新消息"));
        assert!(!scene.elements.iter().any(|e| e.id == "notification-body"));
        assert!(!scene.elements.iter().any(|element| {
            element.text.as_deref() == Some("Alice") || element.text.as_deref() == Some("Hello")
        }));

        snapshot.preview_mode = NotificationPreviewMode::Full;
        let scene = notification_scene_for_dock(Dock::Top, Locale::ZhCn, &snapshot);
        assert!(scene
            .elements
            .iter()
            .any(|element| { element.text.as_deref() == Some("Alice") }));
    }

    #[test]
    fn do_not_disturb_only_keeps_high_priority() {
        let snapshot = NotificationSnapshot {
            items: vec![
                item("normal", NotificationPriority::Normal, 20.0),
                item("high", NotificationPriority::High, 10.0),
            ],
            preview_mode: NotificationPreviewMode::Full,
            do_not_disturb: true,
        };
        let scene = notification_scene_for_dock(Dock::Top, Locale::En, &snapshot);
        let title = scene
            .elements
            .iter()
            .find(|element| element.id == "notification-title")
            .unwrap();
        assert_eq!(title.text.as_deref(), Some("Alice"));
        assert!(!scene
            .elements
            .iter()
            .any(|element| { element.id == "notification-count" }));

        let scene = notification_scene_for_dock(
            Dock::Top,
            Locale::En,
            &NotificationSnapshot {
                items: vec![item("normal", NotificationPriority::Normal, 20.0)],
                preview_mode: NotificationPreviewMode::Full,
                do_not_disturb: true,
            },
        );
        assert!(scene.elements.is_empty());
    }

    #[test]
    fn card_stays_inside_canvas_for_every_dock() {
        for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
            let card = notification_card_rect(dock);
            assert!(card.x >= 0.0);
            assert!(card.y >= 0.0);
            assert!(card.x + card.width <= CANVAS_WIDTH);
            assert!(card.y + card.height <= CANVAS_HEIGHT);
        }
    }
}

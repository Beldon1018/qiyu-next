use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::localization::Locale;
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

pub const NOTIFICATION_QUEUE_LIMIT: usize = 20;
const CARD_WIDTH: f32 = 440.0;
const CARD_HEIGHT: f32 = 72.0;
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
    let card = notification_card_rect(dock);
    let (title, body) = preview_text(item, snapshot.preview_mode, locale);
    let unread = visible.len();

    scene.elements.push(
        Element::rect(
            "notification-surface",
            "surface.raised",
            card.x,
            card.y,
            card.width,
            card.height,
            20.0,
        )
        .with_shadow()
        .with_opacity(0.97),
    );
    let mut rim = Element::rect(
        "notification-rim",
        "rim",
        card.x,
        card.y,
        card.width,
        card.height,
        20.0,
    );
    rim.stroke_width = 1.0;
    scene.elements.push(rim);
    let priority_role = if item.priority == NotificationPriority::High {
        "warning"
    } else {
        "accent"
    };
    scene.elements.push(Element::line(
        "notification-priority",
        priority_role,
        card.x + 10.0,
        card.y + 18.0,
        3.0,
        36.0,
        3.0,
    ));

    scene.elements.push(Element::rect(
        "notification-badge",
        priority_role,
        card.x + 24.0,
        card.y + 18.0,
        36.0,
        36.0,
        10.0,
    ));
    scene.elements.push(Element::text(
        "notification-badge-text",
        "surface",
        card.x + 24.0,
        card.y + 27.0,
        36.0,
        18.0,
        &app_initial(&item.app_name),
        13.0,
        Align::Center,
    ));
    if item.has_app_icon {
        scene.elements.push(Element::image(
            "notification-icon",
            "notification-icon",
            card.x + 24.0,
            card.y + 18.0,
            36.0,
            36.0,
            10.0,
        ));
    }

    scene.elements.push(Element::text(
        "notification-app",
        priority_role,
        card.x + 72.0,
        card.y + 10.0,
        250.0,
        15.0,
        &item.app_name,
        9.0,
        Align::Left,
    ));
    scene.elements.push(Element::text(
        "notification-title",
        "text.primary",
        card.x + 72.0,
        card.y + 27.0,
        285.0,
        19.0,
        &title,
        12.0,
        Align::Left,
    ));
    scene.elements.push(Element::text(
        "notification-body",
        "text.secondary",
        card.x + 72.0,
        card.y + 47.0,
        285.0,
        17.0,
        &body,
        10.0,
        Align::Left,
    ));

    if unread > 1 {
        let badge_x = card.x + card.width - 73.0;
        scene.elements.push(Element::circle(
            "notification-count-bg",
            priority_role,
            badge_x,
            card.y + 25.0,
            22.0,
        ));
        scene.elements.push(Element::text(
            "notification-count",
            "surface",
            badge_x,
            card.y + 28.0,
            22.0,
            16.0,
            &format!("{unread}"),
            9.0,
            Align::Center,
        ));
    }
    scene.elements.push(
        Element::rect(
            "notification-dismiss-hit",
            "rim",
            card.x + card.width - 44.0,
            card.y + 12.0,
            28.0,
            28.0,
            8.0,
        )
        .with_opacity(0.0),
    );
    scene.elements.push(Element::text(
        "notification-dismiss",
        "text.secondary",
        card.x + card.width - 44.0,
        card.y + 14.0,
        28.0,
        22.0,
        "×",
        16.0,
        Align::Center,
    ));
    scene.elements.push(Element::path(
        "notification-chevron",
        "text.secondary",
        card.x + card.width - 73.0,
        card.y + 51.0,
        vec![[0.0, 0.0], [4.0, 4.0], [8.0, 0.0]],
        1.4,
        false,
    ));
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
            island.y - CARD_HEIGHT - CARD_GAP,
        ),
        Dock::Left => (
            island.x + island.width + CARD_GAP,
            (CANVAS_HEIGHT - CARD_HEIGHT) / 2.0,
        ),
        Dock::Right => (
            island.x - CARD_WIDTH - CARD_GAP,
            (CANVAS_HEIGHT - CARD_HEIGHT) / 2.0,
        ),
    };
    Rect::new(x, y, CARD_WIDTH, CARD_HEIGHT)
}

fn preview_text(
    item: &NotificationItem,
    mode: NotificationPreviewMode,
    locale: Locale,
) -> (String, String) {
    match mode {
        NotificationPreviewMode::Full => (item.title.clone(), item.body.clone()),
        NotificationPreviewMode::TitleOnly => (
            item.title.clone(),
            localized(locale, "Message hidden").to_owned(),
        ),
        NotificationPreviewMode::Hidden => (
            localized(locale, "New message").to_owned(),
            localized(locale, "Open app to view").to_owned(),
        ),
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
        (Locale::ZhCn, "Message hidden") => "消息内容已隐藏",
        (_, "Message hidden") => "Message hidden",
        (Locale::ZhCn, "New message") => "新消息",
        (_, "New message") => "New message",
        (Locale::ZhCn, "Open app to view") => "打开应用查看",
        (_, "Open app to view") => "Open app to view",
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
        let body = scene
            .elements
            .iter()
            .find(|element| element.id == "notification-body")
            .unwrap();
        assert_eq!(title.text.as_deref(), Some("新消息"));
        assert_eq!(body.text.as_deref(), Some("打开应用查看"));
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

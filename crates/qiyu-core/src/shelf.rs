use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::localization::Locale;
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ClipboardItem {
    pub id: String,
    #[serde(default)]
    pub text: String,
    #[serde(default)]
    pub pinned: bool,
}

#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ShelfSnapshot {
    #[serde(default)]
    pub items: Vec<ClipboardItem>,
}

pub fn shelf_scene_for_dock(dock: Dock, locale: Locale, snapshot: &ShelfSnapshot) -> Scene {
    let card = main_card(dock);
    let pinned = snapshot.items.iter().filter(|item| item.pinned).count();
    let mut elements = vec![
        panel(card),
        Element::text(
            "shelf-heading",
            "text.secondary",
            card.x + 20.0,
            card.y + 16.0,
            190.0,
            16.0,
            localized(locale, "Clipboard shelf"),
            9.0,
            Align::Left,
        ),
        Element::text(
            "shelf-count",
            "text.secondary",
            card.x + 20.0,
            card.y + 36.0,
            220.0,
            18.0,
            &format!(
                "{} {} · {} {}",
                snapshot.items.len(),
                localized(locale, "saved"),
                pinned,
                localized(locale, "pinned")
            ),
            10.0,
            Align::Left,
        ),
        Element::rect(
            "shelf-clear-hit",
            "rim",
            card.x + card.width - 74.0,
            card.y + 14.0,
            54.0,
            26.0,
            8.0,
        )
        .with_opacity(0.22),
        Element::text(
            "shelf-clear",
            "text.secondary",
            card.x + card.width - 74.0,
            card.y + 19.0,
            54.0,
            16.0,
            localized(locale, "Clear"),
            8.0,
            Align::Center,
        ),
        Element::line(
            "shelf-divider",
            "rim",
            card.x + 20.0,
            card.y + 64.0,
            card.width - 40.0,
            1.0,
            1.0,
        ),
    ];

    if snapshot.items.is_empty() {
        elements.push(Element::text(
            "shelf-empty",
            "text.secondary",
            card.x + 20.0,
            card.y + 102.0,
            310.0,
            52.0,
            localized(
                locale,
                "Copy text to start a private, local clipboard history.",
            ),
            11.0,
            Align::Left,
        ));
    } else {
        for (index, item) in snapshot.items.iter().take(5).enumerate() {
            let y = card.y + 78.0 + index as f32 * 40.0;
            elements.push(
                Element::rect(
                    &format!("shelf-copy-{index}"),
                    "surface",
                    card.x + 20.0,
                    y - 4.0,
                    card.width - 160.0,
                    34.0,
                    8.0,
                )
                .with_opacity(0.0),
            );
            elements.push(Element::text(
                &format!("shelf-pin-state-{index}"),
                if item.pinned {
                    "accent"
                } else {
                    "text.secondary"
                },
                card.x + 20.0,
                y + 2.0,
                18.0,
                16.0,
                if item.pinned { "★" } else { "·" },
                11.0,
                Align::Center,
            ));
            elements.push(Element::text(
                &format!("shelf-preview-{index}"),
                if item.pinned {
                    "text.primary"
                } else {
                    "text.secondary"
                },
                card.x + 44.0,
                y + 2.0,
                card.width - 190.0,
                18.0,
                &preview(&item.text),
                10.0,
                Align::Left,
            ));
            elements.push(
                Element::rect(
                    &format!("shelf-pin-{index}"),
                    "rim",
                    card.x + card.width - 130.0,
                    y - 4.0,
                    26.0,
                    28.0,
                    7.0,
                )
                .with_opacity(0.0),
            );
            elements.push(Element::text(
                &format!("shelf-pin-label-{index}"),
                if item.pinned {
                    "accent"
                } else {
                    "text.secondary"
                },
                card.x + card.width - 130.0,
                y + 2.0,
                26.0,
                18.0,
                "◎",
                11.0,
                Align::Center,
            ));
            elements.push(
                Element::rect(
                    &format!("shelf-delete-{index}"),
                    "rim",
                    card.x + card.width - 90.0,
                    y - 4.0,
                    26.0,
                    28.0,
                    7.0,
                )
                .with_opacity(0.0),
            );
            elements.push(Element::text(
                &format!("shelf-delete-label-{index}"),
                "text.secondary",
                card.x + card.width - 90.0,
                y + 2.0,
                26.0,
                18.0,
                "×",
                14.0,
                Align::Center,
            ));
        }
    }

    elements.push(Element::text(
        "shelf-hint",
        "text.secondary",
        card.x + 20.0,
        card.y + 276.0,
        310.0,
        14.0,
        localized(locale, "Pinned items stay · click to copy"),
        8.0,
        Align::Left,
    ));
    scene(dock, elements)
}

fn preview(text: &str) -> String {
    let collapsed = text.split_whitespace().collect::<Vec<_>>().join(" ");
    let mut chars = collapsed.chars();
    let value: String = chars.by_ref().take(42).collect();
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
        "shelf-panel",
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
        (Locale::ZhCn, "Clipboard shelf") => "剪贴板置物架",
        (_, "Clipboard shelf") => "Clipboard shelf",
        (Locale::ZhCn, "saved") => "条记录",
        (_, "saved") => "saved",
        (Locale::ZhCn, "pinned") => "条置顶",
        (_, "pinned") => "pinned",
        (Locale::ZhCn, "Clear") => "清空",
        (_, "Clear") => "Clear",
        (Locale::ZhCn, "Copy text to start a private, local clipboard history.") => {
            "复制文本后会在本机生成剪贴板历史。"
        }
        (_, "Copy text to start a private, local clipboard history.") => {
            "Copy text to start a private, local clipboard history."
        }
        (Locale::ZhCn, "Pinned items stay · click to copy") => "置顶内容会保留 · 点击即可复制",
        (_, "Pinned items stay · click to copy") => "Pinned items stay · click to copy",
        _ => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn snapshot() -> ShelfSnapshot {
        ShelfSnapshot {
            items: vec![
                ClipboardItem {
                    id: "one".into(),
                    text: "Pinned release command\ncargo publish".into(),
                    pinned: true,
                },
                ClipboardItem {
                    id: "two".into(),
                    text: "https://github.com/example/qiyu".into(),
                    pinned: false,
                },
            ],
        }
    }

    #[test]
    fn shelf_scene_shows_preview_and_actions() {
        let scene = shelf_scene_for_dock(Dock::Top, Locale::ZhCn, &snapshot());
        assert!(scene.elements.iter().any(|item| item.id == "shelf-copy-0"));
        assert!(scene.elements.iter().any(|item| item.id == "shelf-pin-1"));
        assert!(scene
            .elements
            .iter()
            .any(|item| item.id == "shelf-delete-1"));
        assert!(scene
            .elements
            .iter()
            .any(|item| item.text.as_deref() == Some("剪贴板置物架")));
        assert!(scene
            .elements
            .iter()
            .any(|item| item.text.as_deref() == Some("Pinned release command cargo publish")));
    }

    #[test]
    fn shelf_scene_caps_rows_and_handles_empty_history() {
        let mut many = snapshot();
        many.items = (0..8)
            .map(|index| ClipboardItem {
                id: index.to_string(),
                text: format!("Item {index}"),
                pinned: false,
            })
            .collect();
        let scene = shelf_scene_for_dock(Dock::Left, Locale::En, &many);
        assert!(scene.elements.iter().any(|item| item.id == "shelf-copy-4"));
        assert!(!scene.elements.iter().any(|item| item.id == "shelf-copy-5"));

        let empty = shelf_scene_for_dock(Dock::Top, Locale::En, &ShelfSnapshot::default());
        assert!(empty.elements.iter().any(|item| item.id == "shelf-empty"));
    }
}

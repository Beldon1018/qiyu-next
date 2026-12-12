use serde::{Deserialize, Serialize};

use crate::localization::Locale;
use crate::placement::Dock;
use crate::scene::{Align, Element, Scene};
use crate::{tokens::*, ui};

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
    let card = ui::main_card(dock);
    let (x, y, w) = (card.x + 22., card.y, card.width - 44.);
    let pinned = snapshot.items.iter().filter(|item| item.pinned).count();
    let mut e = vec![
        ui::panel("main-card", card),
        ui::heading("shelf-heading", card, localized(locale, "Clipboard shelf")),
    ];
    e.push(ui::label(
        "shelf-count",
        "text.secondary",
        x,
        y + 44.,
        w - 68.,
        &format!(
            "{} {}  ·  {} {}",
            snapshot.items.len(),
            localized(locale, "saved"),
            pinned,
            localized(locale, "pinned")
        ),
        CAPTION_SIZE,
    ));
    if pinned < snapshot.items.len() {
        e.push(Element::rect(
            "shelf-clear-hit",
            "rim",
            x + w - 64.,
            y + 19.,
            64.,
            32.,
            16.,
        ));
        e.push(
            Element::text(
                "shelf-clear",
                "text.primary",
                x + w - 64.,
                y + 27.,
                64.,
                20.,
                localized(locale, "Clear"),
                CAPTION_SIZE,
                Align::Center,
            )
            .semibold(),
        );
    }
    if snapshot.items.is_empty() {
        e.push(
            Element::rect(
                "shelf-back",
                "rim",
                card.center_x() - 23.,
                y + 108.,
                35.,
                39.,
                7.,
            )
            .with_stroke(2.),
        );
        e.push(Element::rect(
            "shelf-front",
            "surface.raised",
            card.center_x() - 14.,
            y + 118.,
            35.,
            39.,
            7.,
        ));
        e.push(
            Element::rect(
                "shelf-copy-icon",
                "accent",
                card.center_x() - 14.,
                y + 118.,
                35.,
                39.,
                7.,
            )
            .with_stroke(2.),
        );
        e.push(Element::text(
            "shelf-empty",
            "text.secondary",
            x,
            y + 182.,
            w,
            21.,
            if locale == Locale::ZhCn {
                "复制的文字会保存在这里"
            } else {
                "Copy text to start your local history."
            },
            BODY_SIZE,
            Align::Center,
        ));
    }
    for (i, item) in snapshot.items.iter().take(5).enumerate() {
        let top = y + 70. + i as f32 * 41.;
        e.push(ui::rule(&format!("shelf-line-{i}"), x, top, w));
        e.push(
            Element::rect(
                &format!("shelf-copy-{i}"),
                "rim",
                x,
                top + 2.,
                w - 74.,
                37.,
                6.,
            )
            .with_opacity(0.),
        );
        e.push(ui::label(
            &format!("shelf-preview-{i}"),
            "text.primary",
            x,
            top + 12.,
            w - 74.,
            &preview(&item.text),
            13.,
        ));
        let px = x + w - 68.;
        e.push(
            Element::rect(&format!("shelf-pin-{i}"), "rim", px, top + 5., 32., 32., 8.)
                .with_opacity(0.),
        );
        let role = if item.pinned {
            "accent"
        } else {
            "text.secondary"
        };
        e.push(Element::path(
            &format!("shelf-pin-icon-{i}"),
            role,
            px + 8.,
            top + 13.,
            vec![
                [4., 1.],
                [12., 1.],
                [11., 7.],
                [14., 10.],
                [2., 10.],
                [5., 7.],
            ],
            if item.pinned { 0. } else { 1.5 },
            true,
        ));
        e.push(ui::line(
            &format!("shelf-stem-{i}"),
            role,
            px + 8.,
            top + 13.,
            &[[8., 10.], [8., 15.]],
        ));
        ui::cross(&mut e, &format!("shelf-delete-{i}"), x + w - 28., top + 6.);
    }
    ui::layer(e)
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

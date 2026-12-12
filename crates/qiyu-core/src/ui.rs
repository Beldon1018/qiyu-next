//! Shared island metrics and vector primitives. All coordinates are logical points.
use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, IslandModule, PageInsets, Rect, Scene};
use crate::tokens::*;

pub(crate) fn island(dock: Dock, mode: IslandMode) -> Rect {
    panel_placement(Rect::new(0., 0., CANVAS_WIDTH, CANVAS_HEIGHT), dock, mode).island
}

pub(crate) fn main_card(dock: Dock) -> Rect {
    let r = island(dock, IslandMode::Expanded);
    Rect::new(
        r.x + INSET,
        r.y + CONTENT_TOP,
        PRIMARY_WIDTH,
        r.height - CONTENT_TOP - INSET,
    )
}

pub(crate) fn clock_card(dock: Dock) -> Rect {
    let card = main_card(dock);
    Rect::new(card.x, card.y, card.width, CLOCK_HEIGHT)
}

// Overview is an alternate page within the same island, not a separate window.
pub(crate) fn status_card(dock: Dock) -> Rect {
    let card = main_card(dock);
    let offset = CLOCK_HEIGHT + COLUMN_GAP;
    Rect::new(
        card.x,
        card.y + offset,
        (card.width - COLUMN_GAP) / 2.,
        card.height - offset,
    )
}

pub(crate) fn device_card(dock: Dock) -> Rect {
    let left = status_card(dock);
    Rect {
        x: left.x + left.width + COLUMN_GAP,
        ..left
    }
}

pub(crate) fn layer(elements: Vec<Element>) -> Scene {
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        page_insets: None,
        activity: None,
        elements,
    }
}

/// Measure only the visible rows and their actual hit targets. The first
/// `main-card` is a layer boundary, so its original height is excluded.
pub(crate) fn page(dock: Dock, elements: Vec<Element>) -> Scene {
    page_with_minimum(dock, elements, 0.)
}

pub(crate) fn page_with_minimum(dock: Dock, mut elements: Vec<Element>, min_content: f32) -> Scene {
    debug_assert_eq!(elements[0].id, "main-card");
    let card = main_card(dock);
    let bottom = elements[1..]
        .iter()
        .map(|item| {
            let path_max = item.points.iter().map(|p| p[1]).fold(0., f32::max);
            item.y + item.height.max(path_max) + item.stroke_width / 2.
        })
        .fold(card.y + min_content, f32::max);
    let measured = (CONTENT_TOP + bottom - card.y + 22.).ceil();
    // The rounder expanded corners must still cover both tips of a vertical
    // capsule. Otherwise hovering near a tip repeatedly opens and closes it.
    let minimum = match dock {
        Dock::Left | Dock::Right => {
            COLLAPSED_WIDTH + 2. * (EXPANDED_RADIUS - COLLAPSED_RADIUS).max(0.)
        }
        _ => 154.,
    };
    let height = measured.clamp(minimum, EXPANDED_HEIGHT);
    if height > measured {
        for element in &mut elements[1..] {
            element.y += (height - measured) / 2.;
        }
    }
    elements[0].height = height - CONTENT_TOP - INSET;
    let trim = EXPANDED_HEIGHT - height;
    let top = match dock {
        Dock::Top => 0.,
        Dock::Bottom => trim,
        Dock::Left | Dock::Right => trim / 2.,
    };
    let mut scene = layer(elements);
    scene.page_insets = Some(PageInsets {
        top,
        bottom: trim - top,
    });
    scene
}

pub(crate) fn compose(mut deck: Scene, page: Scene) -> Scene {
    deck.page_insets = page.page_insets;
    deck.elements.extend(page.elements);
    deck
}

pub(crate) fn panel(id: &str, r: Rect) -> Element {
    // A stable layer boundary in both renderers, with the island as its backdrop.
    if id == "main-card" {
        return Element::rect(id, "surface", r.x, r.y, r.width, r.height, 0.).with_opacity(0.);
    }
    Element::rect(
        id,
        "surface.raised",
        r.x,
        r.y,
        r.width,
        r.height,
        CARD_RADIUS,
    )
}

pub(crate) fn label(
    id: &str,
    role: &str,
    x: f32,
    y: f32,
    width: f32,
    text: &str,
    size: f32,
) -> Element {
    Element::text(
        id,
        role,
        x,
        y,
        width,
        (size * 1.4).ceil(),
        text,
        size,
        Align::Left,
    )
}

pub(crate) fn heading(id: &str, r: Rect, text: &str) -> Element {
    label(
        id,
        "text.primary",
        r.x + 22.,
        r.y + 17.,
        r.width - 124.,
        text,
        HEADING_SIZE,
    )
    .semibold()
}

pub(crate) fn rule(id: &str, x: f32, y: f32, w: f32) -> Element {
    Element::line(id, "rim", x, y, w, 1., 1.).with_opacity(0.7)
}

pub(crate) fn line(id: &str, role: &str, x: f32, y: f32, points: &[[f32; 2]]) -> Element {
    Element::path(id, role, x, y, points.to_vec(), 1.6, false)
}

pub(crate) fn ring(id: &str, role: &str, x: f32, y: f32, d: f32, stroke: f32) -> Element {
    Element::rect(id, role, x, y, d, d, d / 2.).with_stroke(stroke)
}

pub(crate) fn cross(e: &mut Vec<Element>, id: &str, x: f32, y: f32) {
    e.push(Element::rect(id, "rim", x, y, 30., 30., 15.).with_opacity(0.));
    e.push(line(
        &format!("{id}-a"),
        "text.secondary",
        x,
        y,
        &[[11., 11.], [19., 19.]],
    ));
    e.push(line(
        &format!("{id}-b"),
        "text.secondary",
        x,
        y,
        &[[19., 11.], [11., 19.]],
    ));
}

pub(crate) fn playback_icon(
    e: &mut Vec<Element>,
    id: &str,
    role: &str,
    cx: f32,
    cy: f32,
    running: bool,
) {
    if running {
        for (suffix, offset) in [("", -7.), ("-right", 2.)] {
            e.push(Element::rect(
                &format!("{id}{suffix}"),
                role,
                cx + offset,
                cy - 9.,
                5.,
                18.,
                2.,
            ));
        }
    } else {
        e.push(Element::path(
            id,
            role,
            cx,
            cy,
            vec![
                [-6., -8.],
                [-5.5, -9.],
                [-4., -9.],
                [9., -1.3],
                [9.7, 0.],
                [9., 1.3],
                [-4., 9.],
                [-5.5, 9.],
                [-6., 8.],
            ],
            0.,
            true,
        ));
    }
}

pub(crate) fn bars(e: &mut Vec<Element>, id: &str, role: &str, x: f32, cy: f32) {
    for (i, h) in [7., 15., 10., 18., 8.].into_iter().enumerate() {
        let mut bar = Element::rect(
            &format!("{id}-{i}"),
            role,
            x + i as f32 * 4.5,
            cy - h / 2.,
            2.7,
            h,
            1.35,
        );
        bar.music_bar = Some(i as u32);
        e.push(bar);
    }
}

/// Small 18-point outline icons. IDs are stable even when the user reorders tabs.
pub(crate) fn icon(e: &mut Vec<Element>, module: IslandModule, role: &str, x: f32, y: f32) {
    let key = crate::module_key(module);
    let id = |part: &str| format!("nav-{key}-{part}");
    match module {
        IslandModule::Music => {
            e.push(line(
                &id("stem"),
                role,
                x,
                y,
                &[[5.5, 13.], [5.5, 4.], [15., 2.], [15., 11.]],
            ));
            e.push(Element::circle(&id("a"), role, x + 0.5, y + 11., 5.7).with_size(5.7, 4.6));
            e.push(Element::circle(&id("b"), role, x + 10., y + 9., 5.7).with_size(5.7, 4.6));
        }
        IslandModule::Focus => {
            e.push(ring(&id("dial"), role, x + 2.5, y + 4., 13., 1.6));
            e.push(line(&id("top"), role, x, y, &[[7., 1.], [11., 1.]]));
            e.push(line(&id("hand"), role, x, y, &[[9., 10.5], [11.5, 7.5]]));
        }
        IslandModule::Tasks => {
            e.push(Element::rect(&id("box"), role, x + 2., y + 2., 14., 14., 4.).with_stroke(1.6));
            e.push(line(
                &id("tick"),
                role,
                x,
                y,
                &[[5.5, 9.], [8., 11.5], [12.5, 6.5]],
            ));
        }
        IslandModule::Today => {
            e.push(Element::rect(&id("box"), role, x + 2., y + 3., 14., 13., 3.).with_stroke(1.6));
            e.push(line(&id("rule"), role, x, y, &[[2., 7.], [16., 7.]]));
            for (part, offset) in [("a", 6.), ("b", 12.)] {
                e.push(line(&id(part), role, x, y, &[[offset, 1.], [offset, 4.5]]));
            }
            e.push(Element::circle(&id("day"), role, x + 5., y + 10., 2.5));
        }
        IslandModule::Shelf => {
            e.push(line(
                &id("lid"),
                role,
                x,
                y,
                &[[2., 9.], [5., 3.], [13., 3.], [16., 9.]],
            ));
            e.push(Element::path(
                &id("tray"),
                role,
                x,
                y,
                vec![
                    [2., 9.],
                    [6., 9.],
                    [7.5, 11.5],
                    [10.5, 11.5],
                    [12., 9.],
                    [16., 9.],
                    [16., 15.],
                    [2., 15.],
                ],
                1.6,
                true,
            ));
        }
        IslandModule::Mail => {
            e.push(Element::rect(&id("box"), role, x + 1., y + 3., 16., 12., 3.).with_stroke(1.6));
            e.push(line(
                &id("flap"),
                role,
                x,
                y,
                &[[2., 5.], [9., 10.], [16., 5.]],
            ));
        }
    }
}

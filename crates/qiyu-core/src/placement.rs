//! Shared placement geometry for the large transparent canvas.
//!
//! All coordinates are logical points in a top-left screen coordinate system.
//! Native shells convert to AppKit's bottom-left coordinates or Win32 client
//! coordinates at the boundary.

use serde::{Deserialize, Serialize};

use crate::layout::{
    island_rect, CANVAS_HEIGHT, CANVAS_WIDTH, COLLAPSED_HEIGHT, COLLAPSED_WIDTH, EXPANDED_HEIGHT,
    EXPANDED_WIDTH,
};
use crate::scene::{IslandMode, Rect};
use crate::tokens::{COLLAPSED_RADIUS, EXPANDED_RADIUS};

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum Dock {
    Top,
    Bottom,
    Left,
    Right,
}

#[derive(Clone, Copy, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct PanelPlacement {
    pub dock: Dock,
    pub window: Rect,
    /// The island body in the fixed canvas coordinate system.
    pub island: Rect,
}

/// The free-drop anchor is the compact island, not its mostly transparent canvas.
/// Returned coordinates use screen points. The cross-axis shift is applied only
/// to the expanded page and notification, never to the compact capsule.
#[derive(Clone, Copy, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct FloatingPlacement {
    pub dock: Dock,
    pub window: Rect,
    pub shift_x: f32,
    pub shift_y: f32,
}

/// Preserve orientation. Reverse the growth direction only if doing so avoids
/// more overflow. Fit the largest page; shorter pages share its anchored edge.
pub fn floating_placement(
    work: Rect,
    origin: [f32; 2],
    dock: Dock,
    scale: f32,
) -> FloatingPlacement {
    let scale = scale.clamp(0.8, 1.4);
    let horizontal = matches!(dock, Dock::Top | Dock::Bottom);
    let reversed = match dock {
        Dock::Top => Dock::Bottom,
        Dock::Bottom => Dock::Top,
        Dock::Left => Dock::Right,
        Dock::Right => Dock::Left,
    };
    let candidate = |edge| {
        let compact = panel_placement_scaled(work, edge, IslandMode::Collapsed, scale);
        let page = panel_placement_scaled(work, edge, IslandMode::Expanded, scale).island;
        let notice = crate::notification_card_rect(edge);
        let x = origin[0] - compact.island.x;
        let y = origin[1] - compact.island.y;
        let left = page.x.min(notice.x * scale);
        let top = page.y.min(notice.y * scale);
        let right = (page.x + page.width).max((notice.x + notice.width) * scale);
        let bottom = (page.y + page.height).max((notice.y + notice.height) * scale);
        let visible = Rect::new(x + left, y + top, right - left, bottom - top);
        let fitted = clamp_window(visible, work);
        let dx = fitted.x - visible.x;
        let dy = fitted.y - visible.y;
        // At the extreme corners reserve enough straight edge to keep the
        // entire capsule inside the expanding silhouette, even at the tips.
        let limit = |outer: f32, inner: f32| {
            ((outer - inner) / 2. - (EXPANDED_RADIUS - COLLAPSED_RADIUS) * scale).max(0.)
        };
        let (shift_x, shift_y) = if horizontal {
            let room = limit(page.width, compact.island.width);
            (dx.clamp(-room, room), 0.)
        } else {
            let room = limit(page.height, compact.island.height);
            (0., dy.clamp(-room, room))
        };
        let window = Rect::new(
            x + dx - shift_x,
            y + dy - shift_y,
            compact.window.width,
            compact.window.height,
        );
        let cost = if horizontal { dy.abs() } else { dx.abs() };
        (
            cost,
            FloatingPlacement {
                dock: edge,
                window,
                shift_x: shift_x / scale,
                shift_y: shift_y / scale,
            },
        )
    };
    let (cost, normal) = candidate(dock);
    if cost < 0.01 {
        return normal;
    }
    let (other_cost, other) = candidate(reversed);
    if other_cost + 0.01 < cost {
        other
    } else {
        normal
    }
}

/// The distance from a screen edge that requests a dock change.
pub const SNAP_THRESHOLD: f32 = 72.0;

/// Places the fixed transparent canvas inside a screen work area.
///
/// The canvas is centered along the axis of the dock. Side docks currently keep
/// the horizontal HUD orientation and align the island to the left/right edge;
/// the shared scene translation uses the returned island rectangle.
pub fn panel_placement(work: Rect, dock: Dock, mode: IslandMode) -> PanelPlacement {
    panel_placement_scaled(work, dock, mode, 1.0)
}

/// Places a scaled transparent canvas. The scene remains in logical coordinates;
/// native renderers apply the same scale transform to their drawing context.
pub fn panel_placement_scaled(
    work: Rect,
    dock: Dock,
    mode: IslandMode,
    scale: f32,
) -> PanelPlacement {
    let scale = scale.clamp(0.8, 1.4);
    let (width, height) = match (mode, dock) {
        (IslandMode::Collapsed, Dock::Left | Dock::Right) => (COLLAPSED_HEIGHT, COLLAPSED_WIDTH),
        (IslandMode::Collapsed, _) => (COLLAPSED_WIDTH, COLLAPSED_HEIGHT),
        (IslandMode::Expanded, _) => (EXPANDED_WIDTH, EXPANDED_HEIGHT),
    };
    let (window, island) = match dock {
        Dock::Top => (
            Rect::new(
                work.x + (work.width - CANVAS_WIDTH) / 2.0,
                work.y,
                CANVAS_WIDTH,
                CANVAS_HEIGHT,
            ),
            island_rect(mode),
        ),
        Dock::Bottom => (
            Rect::new(
                work.x + (work.width - CANVAS_WIDTH) / 2.0,
                work.y + work.height - CANVAS_HEIGHT,
                CANVAS_WIDTH,
                CANVAS_HEIGHT,
            ),
            Rect::new(
                (CANVAS_WIDTH - width) / 2.0,
                CANVAS_HEIGHT - island_rect(mode).height - 8.0,
                width,
                height,
            ),
        ),
        Dock::Left => (
            Rect::new(
                work.x,
                work.y + (work.height - CANVAS_HEIGHT) / 2.0,
                CANVAS_WIDTH,
                CANVAS_HEIGHT,
            ),
            Rect::new(8.0, (CANVAS_HEIGHT - height) / 2.0, width, height),
        ),
        Dock::Right => (
            Rect::new(
                work.x + work.width - CANVAS_WIDTH,
                work.y + (work.height - CANVAS_HEIGHT) / 2.0,
                CANVAS_WIDTH,
                CANVAS_HEIGHT,
            ),
            Rect::new(
                CANVAS_WIDTH - width - 8.0,
                (CANVAS_HEIGHT - height) / 2.0,
                width,
                height,
            ),
        ),
    };
    let scaled_window = match dock {
        Dock::Top => Rect::new(
            work.x + (work.width - CANVAS_WIDTH * scale) / 2.0,
            work.y,
            CANVAS_WIDTH * scale,
            CANVAS_HEIGHT * scale,
        ),
        Dock::Bottom => Rect::new(
            work.x + (work.width - CANVAS_WIDTH * scale) / 2.0,
            work.y + work.height - CANVAS_HEIGHT * scale,
            CANVAS_WIDTH * scale,
            CANVAS_HEIGHT * scale,
        ),
        Dock::Left => Rect::new(
            work.x,
            work.y + (work.height - CANVAS_HEIGHT * scale) / 2.0,
            CANVAS_WIDTH * scale,
            CANVAS_HEIGHT * scale,
        ),
        Dock::Right => Rect::new(
            work.x + work.width - CANVAS_WIDTH * scale,
            work.y + (work.height - CANVAS_HEIGHT * scale) / 2.0,
            CANVAS_WIDTH * scale,
            CANVAS_HEIGHT * scale,
        ),
    };
    let _ = window;
    PanelPlacement {
        dock,
        window: scaled_window,
        island: Rect::new(
            island.x * scale,
            island.y * scale,
            island.width * scale,
            island.height * scale,
        ),
    }
}

/// Returns the nearest edge when the pointer is inside the snap threshold.
/// Otherwise the current dock is preserved.
pub fn nearest_dock(work: Rect, pointer: [f32; 2], current: Dock) -> Dock {
    nearest_dock_optional(work, pointer).unwrap_or(current)
}

/// Returns `None` when the pointer is away from every snap edge. Native shells
/// use this to support free-floating placement while retaining edge snapping.
pub fn nearest_dock_optional(work: Rect, pointer: [f32; 2]) -> Option<Dock> {
    let top = (pointer[1] - work.y).abs();
    let bottom = (work.y + work.height - pointer[1]).abs();
    let left = (pointer[0] - work.x).abs();
    let right = (work.x + work.width - pointer[0]).abs();
    [
        (Dock::Top, top),
        (Dock::Bottom, bottom),
        (Dock::Left, left),
        (Dock::Right, right),
    ]
    .into_iter()
    .filter(|(_, distance)| *distance <= SNAP_THRESHOLD)
    .min_by(|a, b| a.1.total_cmp(&b.1))
    .map(|(dock, _)| dock)
}

/// Keeps a window inside the usable screen bounds while dragging.
pub fn clamp_window(window: Rect, work: Rect) -> Rect {
    let max_x = (work.x + work.width - window.width).max(work.x);
    let max_y = (work.y + work.height - window.height).max(work.y);
    Rect::new(
        window.x.clamp(work.x, max_x),
        window.y.clamp(work.y, max_y),
        window.width,
        window.height,
    )
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::layout::{COLLAPSED_HEIGHT, COLLAPSED_WIDTH};

    fn work() -> Rect {
        Rect::new(100.0, 40.0, 1600.0, 900.0)
    }

    #[test]
    fn top_dock_keeps_canvas_and_island_centered() {
        let p = panel_placement(work(), Dock::Top, IslandMode::Collapsed);
        assert_eq!(p.window.x, 520.0);
        assert_eq!(p.window.y, 40.0);
        assert_eq!(p.island.width, COLLAPSED_WIDTH);
        assert_eq!(p.island.height, COLLAPSED_HEIGHT);
        assert_eq!(p.window.center_x(), p.island.center_x() + p.window.x);
    }

    #[test]
    fn bottom_dock_uses_bottom_inset() {
        let p = panel_placement(work(), Dock::Bottom, IslandMode::Collapsed);
        assert_eq!(p.window.y, 40.0 + 900.0 - CANVAS_HEIGHT);
        assert_eq!(p.island.y + p.island.height + 8.0, CANVAS_HEIGHT);
    }

    #[test]
    fn side_docks_use_the_same_canvas_size() {
        for dock in [Dock::Left, Dock::Right] {
            let p = panel_placement(work(), dock, IslandMode::Expanded);
            assert_eq!(p.window.width, CANVAS_WIDTH);
            assert_eq!(p.window.height, CANVAS_HEIGHT);
            assert!(p.island.x >= 0.0);
            assert!(p.island.x + p.island.width <= CANVAS_WIDTH);
        }
    }

    #[test]
    fn nearest_dock_uses_the_closest_edge_and_respects_threshold() {
        let work = work();
        assert_eq!(nearest_dock(work, [120.0, 200.0], Dock::Top), Dock::Left);
        assert_eq!(nearest_dock(work, [900.0, 80.0], Dock::Left), Dock::Top);
        assert_eq!(nearest_dock(work, [900.0, 500.0], Dock::Top), Dock::Top);
    }

    #[test]
    fn free_placement_is_returned_when_no_edge_is_near() {
        assert_eq!(nearest_dock_optional(work(), [900.0, 500.0]), None);
        assert_eq!(
            nearest_dock_optional(work(), [900.0, 80.0]),
            Some(Dock::Top)
        );
    }

    #[test]
    fn side_collapsed_island_is_vertical() {
        for dock in [Dock::Left, Dock::Right] {
            let p = panel_placement(work(), dock, IslandMode::Collapsed);
            assert_eq!(p.island.width, COLLAPSED_HEIGHT);
            assert_eq!(p.island.height, COLLAPSED_WIDTH);
        }
    }

    #[test]
    fn scaled_placement_keeps_centers_and_scales_both_rects() {
        for scale in [0.8, 1.0, 1.2, 1.4] {
            for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
                let p = panel_placement_scaled(work(), dock, IslandMode::Expanded, scale);
                if matches!(dock, Dock::Top | Dock::Bottom) {
                    assert!((p.window.center_x() - (work().x + work().width / 2.0)).abs() < 0.01);
                }
                assert!((p.window.width - CANVAS_WIDTH * scale).abs() < 0.01);
                assert!((p.island.width - EXPANDED_WIDTH * scale).abs() < 0.01);
            }
        }
    }

    #[test]
    fn clamped_window_stays_inside_work_area() {
        let work = work();
        let clamped = clamp_window(Rect::new(-200.0, 1000.0, CANVAS_WIDTH, CANVAS_HEIGHT), work);
        assert_eq!(clamped.x, work.x);
        assert_eq!(clamped.y, work.y + work.height - CANVAS_HEIGHT);
    }

    #[test]
    fn placement_never_leaves_the_work_area_when_it_fits() {
        for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
            let p = panel_placement(work(), dock, IslandMode::Expanded);
            assert!(p.window.x >= work().x);
            assert!(p.window.y >= work().y);
            assert!(p.window.x + p.window.width <= work().x + work().width);
            assert!(p.window.y + p.window.height <= work().y + work().height);
        }
    }

    #[test]
    fn free_drop_uses_the_nearest_fitting_anchor_on_a_short_screen() {
        let work = work();
        let y = work.y + (work.height - COLLAPSED_HEIGHT * 1.4) / 2.;
        let fit = floating_placement(work, [700., y], Dock::Top, 1.4);
        let page = panel_placement_scaled(work, fit.dock, IslandMode::Expanded, 1.4).island;
        let compact = panel_placement_scaled(work, fit.dock, IslandMode::Collapsed, 1.4).island;
        assert!((fit.window.y + page.y + page.height - work.y - work.height).abs() < 0.01);
        assert!((fit.window.y + compact.y - y).abs() <= 12.01);
    }

    #[test]
    fn free_drop_fits_both_layers_and_protects_the_rounded_tips() {
        for work in [
            Rect::new(100., 40., 1600., 1000.),
            Rect::new(-1920., -130., 1920., 1080.),
        ] {
            for scale in [0.8, 1., 1.4] {
                for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
                    let capsule =
                        panel_placement_scaled(work, dock, IslandMode::Collapsed, scale).island;
                    for x in [work.x, work.center_x(), work.x + work.width - capsule.width] {
                        for y in [
                            work.y,
                            work.y + work.height / 2. - capsule.height / 2.,
                            work.y + work.height - capsule.height,
                        ] {
                            let fit = floating_placement(work, [x, y], dock, scale);
                            let compact = panel_placement_scaled(
                                work,
                                fit.dock,
                                IslandMode::Collapsed,
                                scale,
                            )
                            .island;
                            let margin = (EXPANDED_RADIUS - COLLAPSED_RADIUS) * scale;
                            let cross_delta = if matches!(dock, Dock::Top | Dock::Bottom) {
                                assert!((fit.window.y + compact.y - y).abs() < 0.01);
                                (fit.window.x + compact.x - x).abs()
                            } else {
                                assert!((fit.window.x + compact.x - x).abs() < 0.01);
                                (fit.window.y + compact.y - y).abs()
                            };
                            let at_edge = x == work.x
                                || y == work.y
                                || x + capsule.width >= work.x + work.width - 0.01
                                || y + capsule.height >= work.y + work.height - 0.01;
                            assert!(cross_delta <= if at_edge { margin + 0.01 } else { 0.01 });
                            let half_growth = if matches!(dock, Dock::Top | Dock::Bottom) {
                                (EXPANDED_WIDTH - COLLAPSED_WIDTH) / 2.
                            } else {
                                (EXPANDED_HEIGHT - COLLAPSED_WIDTH) / 2.
                            };
                            assert!(
                                fit.shift_x.abs() + fit.shift_y.abs()
                                    <= half_growth - margin / scale + 0.01
                            );
                            let page = panel_placement(work, fit.dock, IslandMode::Expanded).island;
                            for layer in [page, crate::notification_card_rect(fit.dock)] {
                                let left = fit.window.x + (layer.x + fit.shift_x) * scale;
                                let top = fit.window.y + (layer.y + fit.shift_y) * scale;
                                assert!(left >= work.x - 0.01 && top >= work.y - 0.01);
                                assert!(left + layer.width * scale <= work.x + work.width + 0.01);
                                assert!(top + layer.height * scale <= work.y + work.height + 0.01);
                            }
                        }
                    }
                }
            }
        }
    }
}

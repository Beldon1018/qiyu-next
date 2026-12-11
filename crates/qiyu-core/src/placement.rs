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
}

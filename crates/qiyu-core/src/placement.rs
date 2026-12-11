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

/// Places the fixed transparent canvas inside a screen work area.
///
/// The canvas is centered along the axis of the dock. The island body is
/// centered inside the canvas for top/bottom docks. Side-dock content will be
/// rotated by the UI layer in a later milestone; this function already reserves
/// the stable hit rectangle and window origin.
pub fn panel_placement(work: Rect, dock: Dock, mode: IslandMode) -> PanelPlacement {
    let (width, height) = match mode {
        IslandMode::Collapsed => (COLLAPSED_WIDTH, COLLAPSED_HEIGHT),
        IslandMode::Expanded => (EXPANDED_WIDTH, EXPANDED_HEIGHT),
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
    PanelPlacement {
        dock,
        window,
        island,
    }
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

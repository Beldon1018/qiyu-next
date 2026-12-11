use crate::scene::{Align, Element, IslandMode, Rect, Scene};

pub const CANVAS_WIDTH: f32 = 760.0;
pub const CANVAS_HEIGHT: f32 = 480.0;
pub const COLLAPSED_WIDTH: f32 = 360.0;
pub const COLLAPSED_HEIGHT: f32 = 42.0;
pub const EXPANDED_WIDTH: f32 = 720.0;
pub const EXPANDED_HEIGHT: f32 = 440.0;
pub const ISLAND_TOP: f32 = 8.0;

/// The canonical island rectangle. Both shells must use this result.
pub fn island_rect(mode: IslandMode) -> Rect {
    match mode {
        IslandMode::Collapsed => Rect {
            x: (CANVAS_WIDTH - COLLAPSED_WIDTH) / 2.0,
            y: ISLAND_TOP,
            width: COLLAPSED_WIDTH,
            height: COLLAPSED_HEIGHT,
        },
        IslandMode::Expanded => Rect {
            x: (CANVAS_WIDTH - EXPANDED_WIDTH) / 2.0,
            y: ISLAND_TOP,
            width: EXPANDED_WIDTH,
            height: EXPANDED_HEIGHT,
        },
    }
}

pub fn scene(mode: IslandMode) -> Scene {
    match mode {
        IslandMode::Collapsed => collapsed(),
        IslandMode::Expanded => expanded(),
    }
}

fn collapsed() -> Scene {
    let r = island_rect(IslandMode::Collapsed);
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Collapsed,
        elements: vec![
            Element::rect("surface", "surface", r.x, r.y, r.width, r.height, 21.0),
            Element::rect("rim", "rim", r.x, r.y, r.width, r.height, 21.0).with_stroke(1.0),
            Element::text(
                "brand",
                "text.primary",
                r.x + 22.0,
                r.y + 12.0,
                54.0,
                18.0,
                "Qiyu",
                13.0,
                Align::Left,
            ),
            Element::text(
                "status",
                "text.secondary",
                r.x + 82.0,
                r.y + 13.0,
                90.0,
                16.0,
                "READY",
                10.0,
                Align::Left,
            ),
            Element::text(
                "time",
                "text.primary",
                r.x + r.width - 82.0,
                r.y + 10.0,
                62.0,
                20.0,
                "09:41",
                15.0,
                Align::Right,
            ),
            Element::circle(
                "status-dot",
                "success",
                r.x + r.width - 94.0,
                r.y + 18.0,
                5.0,
            ),
        ],
    }
}

fn expanded() -> Scene {
    let r = island_rect(IslandMode::Expanded);
    let elements = vec![
        Element::rect("surface", "surface", r.x, r.y, r.width, r.height, 30.0),
        Element::rect("rim", "rim", r.x, r.y, r.width, r.height, 30.0).with_stroke(1.0),
        Element::text(
            "title",
            "text.primary",
            r.x + 28.0,
            r.y + 22.0,
            230.0,
            28.0,
            "Qiyu Deck",
            22.0,
            Align::Left,
        ),
        Element::text(
            "subtitle",
            "text.secondary",
            r.x + 28.0,
            r.y + 52.0,
            260.0,
            18.0,
            "Desktop instrument",
            11.0,
            Align::Left,
        ),
        Element::line(
            "header-rule",
            "rim",
            r.x + 24.0,
            r.y + 82.0,
            r.width - 48.0,
            1.0,
            1.0,
        ),
        Element::rect(
            "nav-rail",
            "surface.raised",
            r.x + 24.0,
            r.y + 104.0,
            150.0,
            304.0,
            18.0,
        ),
        Element::rect(
            "main-card",
            "surface.raised",
            r.x + 190.0,
            r.y + 104.0,
            360.0,
            304.0,
            18.0,
        ),
        Element::rect(
            "telemetry",
            "surface.raised",
            r.x + 566.0,
            r.y + 104.0,
            130.0,
            304.0,
            18.0,
        ),
        Element::text(
            "section",
            "text.secondary",
            r.x + 44.0,
            r.y + 124.0,
            110.0,
            18.0,
            "MODULES",
            10.0,
            Align::Left,
        ),
        Element::text(
            "music",
            "text.primary",
            r.x + 44.0,
            r.y + 156.0,
            110.0,
            22.0,
            "Music",
            15.0,
            Align::Left,
        ),
        Element::text(
            "focus",
            "text.secondary",
            r.x + 44.0,
            r.y + 190.0,
            110.0,
            20.0,
            "Focus",
            13.0,
            Align::Left,
        ),
        Element::text(
            "tasks",
            "text.secondary",
            r.x + 44.0,
            r.y + 220.0,
            110.0,
            20.0,
            "Tasks",
            13.0,
            Align::Left,
        ),
        Element::text(
            "main-title",
            "text.primary",
            r.x + 214.0,
            r.y + 124.0,
            260.0,
            20.0,
            "Nascent light",
            16.0,
            Align::Left,
        ),
        Element::text(
            "main-artist",
            "text.secondary",
            r.x + 214.0,
            r.y + 150.0,
            260.0,
            18.0,
            "Qiyu Signal",
            11.0,
            Align::Left,
        ),
        Element::text(
            "telemetry-title",
            "text.secondary",
            r.x + 582.0,
            r.y + 124.0,
            100.0,
            18.0,
            "LIVE",
            10.0,
            Align::Left,
        ),
        Element::text(
            "cpu",
            "text.primary",
            r.x + 582.0,
            r.y + 154.0,
            100.0,
            20.0,
            "CPU 12%",
            12.0,
            Align::Left,
        ),
        Element::text(
            "gpu",
            "text.primary",
            r.x + 582.0,
            r.y + 186.0,
            100.0,
            20.0,
            "GPU 24%",
            12.0,
            Align::Left,
        ),
        Element::text(
            "net",
            "text.secondary",
            r.x + 582.0,
            r.y + 218.0,
            100.0,
            20.0,
            "NET 1.2M",
            11.0,
            Align::Left,
        ),
        Element::line(
            "footer-rule",
            "rim",
            r.x + 24.0,
            r.y + 426.0,
            r.width - 48.0,
            1.0,
            1.0,
        ),
        Element::text(
            "footer",
            "text.secondary",
            r.x + 28.0,
            r.y + 432.0,
            500.0,
            16.0,
            "Hover  ·  Space play  ·  Tab module  ·  Esc collapse",
            9.0,
            Align::Left,
        ),
        Element::circle("accent", "accent", r.x + 684.0, r.y + 22.0, 7.0),
    ];
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        elements,
    }
}

impl Element {
    fn with_stroke(mut self, width: f32) -> Self {
        self.stroke_width = width;
        self
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn collapsed_island_is_centered_and_symmetric() {
        let r = island_rect(IslandMode::Collapsed);
        assert!((r.center_x() - CANVAS_WIDTH / 2.0).abs() < f32::EPSILON);
        assert_eq!(r.width, COLLAPSED_WIDTH);
        assert_eq!(r.height, COLLAPSED_HEIGHT);
    }

    #[test]
    fn expanded_island_is_centered_and_fits_canvas() {
        let r = island_rect(IslandMode::Expanded);
        assert!((r.center_x() - CANVAS_WIDTH / 2.0).abs() < f32::EPSILON);
        assert_eq!(r.width, EXPANDED_WIDTH);
        assert_eq!(r.height, EXPANDED_HEIGHT);
        assert!(r.x >= 0.0);
        assert!(r.x + r.width <= CANVAS_WIDTH);
        assert!(r.y + r.height <= CANVAS_HEIGHT);
    }

    #[test]
    fn surface_is_the_first_painter_element() {
        for mode in [IslandMode::Collapsed, IslandMode::Expanded] {
            assert_eq!(scene(mode).elements.first().unwrap().id, "surface");
        }
    }

    #[test]
    fn checked_in_scene_snapshots_match_the_contract() {
        for (mode, expected) in [
            (
                IslandMode::Collapsed,
                include_str!("../../../tests/visual/scenes/collapsed.json"),
            ),
            (
                IslandMode::Expanded,
                include_str!("../../../tests/visual/scenes/expanded.json"),
            ),
        ] {
            let actual = serde_json::to_string_pretty(&scene(mode)).unwrap() + "\n";
            assert_eq!(actual, expected, "scene snapshot drifted for {mode:?}");
        }
    }

    #[test]
    fn both_scenes_contain_the_island_surface() {
        for mode in [IslandMode::Collapsed, IslandMode::Expanded] {
            let scene = scene(mode);
            assert!(scene.elements.iter().any(|e| e.id == "surface"));
            assert!(scene.elements.iter().all(|e| e.opacity > 0.0));
        }
    }
}

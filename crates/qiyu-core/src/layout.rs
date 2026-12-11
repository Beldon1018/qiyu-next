use crate::placement::{panel_placement, Dock};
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

/// Translates the canonical scene so the island body sits on another dock.
/// Side docks keep the horizontal HUD orientation in this milestone; only the
/// placement changes. A future vertical side-rail layout can be introduced
/// without changing the placement contract.
pub fn scene_for_dock(mode: IslandMode, dock: Dock) -> Scene {
    if mode == IslandMode::Collapsed && matches!(dock, Dock::Left | Dock::Right) {
        return side_collapsed(dock);
    }
    let mut scene = scene(mode);
    let base = island_rect(mode);
    let target =
        panel_placement(Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT), dock, mode).island;
    let dx = target.x - base.x;
    let dy = target.y - base.y;
    for element in &mut scene.elements {
        element.x += dx;
        element.y += dy;
    }
    scene
}

fn side_collapsed(dock: Dock) -> Scene {
    let r = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Collapsed,
    )
    .island;
    let cx = r.x + r.width / 2.0;
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Collapsed,
        elements: vec![
            Element::rect("surface", "surface", r.x, r.y, r.width, r.height, 21.0)
                .with_shadow()
                .with_opacity(0.94),
            Element::rect("rim", "rim", r.x, r.y, r.width, r.height, 21.0).with_stroke(1.0),
            Element::text(
                "side-brand",
                "text.secondary",
                r.x + 5.0,
                r.y + 14.0,
                r.width - 10.0,
                16.0,
                "Q",
                11.0,
                Align::Center,
            ),
            Element::line(
                "side-divider",
                "rim",
                r.x + 10.0,
                r.y + 40.0,
                r.width - 20.0,
                1.0,
                1.0,
            ),
            Element::text(
                "side-hour",
                "text.primary",
                r.x + 5.0,
                r.y + 56.0,
                r.width - 10.0,
                18.0,
                "09",
                13.0,
                Align::Center,
            ),
            Element::text(
                "side-minute",
                "text.primary",
                r.x + 5.0,
                r.y + 76.0,
                r.width - 10.0,
                18.0,
                "41",
                13.0,
                Align::Center,
            ),
            Element::circle("side-status", "success", cx - 2.5, r.y + 112.0, 5.0),
            Element::text(
                "side-state",
                "text.secondary",
                r.x + 4.0,
                r.y + 126.0,
                r.width - 8.0,
                16.0,
                "READY",
                9.0,
                Align::Center,
            ),
            Element::circle(
                "side-status-dot",
                "accent",
                cx - 2.5,
                r.y + r.height - 24.0,
                5.0,
            ),
        ],
    }
}

fn collapsed() -> Scene {
    let r = island_rect(IslandMode::Collapsed);
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Collapsed,
        elements: vec![
            Element::rect("surface", "surface", r.x, r.y, r.width, r.height, 21.0)
                .with_shadow()
                .with_opacity(0.94),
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
        Element::rect("surface", "surface", r.x, r.y, r.width, r.height, 30.0)
            .with_shadow()
            .with_opacity(0.94),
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
        Element::path(
            "main-play",
            "accent",
            r.x + 532.0,
            r.y + 126.0,
            vec![[0.0, 0.0], [0.0, 10.0], [8.0, 5.0]],
            0.0,
            true,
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
    fn scene_for_each_dock_matches_the_shared_island_rect() {
        for mode in [IslandMode::Collapsed, IslandMode::Expanded] {
            for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
                let scene = scene_for_dock(mode, dock);
                let surface = scene.elements.iter().find(|e| e.id == "surface").unwrap();
                let expected = crate::placement::panel_placement(
                    Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
                    dock,
                    mode,
                )
                .island;
                assert_eq!(surface.x, expected.x, "{mode:?} {dock:?}");
                assert_eq!(surface.y, expected.y, "{mode:?} {dock:?}");
                assert_eq!(surface.width, expected.width, "{mode:?} {dock:?}");
                assert_eq!(surface.height, expected.height, "{mode:?} {dock:?}");
            }
        }
    }

    #[test]
    fn mascot_is_a_separate_shared_scene_layer() {
        let hud = scene(IslandMode::Expanded);
        assert!(!hud
            .elements
            .iter()
            .any(|element| element.id.starts_with("mascot-")));
        let mascot =
            crate::mascot::mascot_scene(Dock::Top, crate::mascot::MascotExpression::Idle, 0.0);
        assert!(mascot
            .elements
            .iter()
            .any(|element| element.id == "mascot-head"));
    }

    #[test]
    fn shared_path_icons_are_closed_and_nonempty() {
        let scene = scene(IslandMode::Expanded);
        let icon = scene.elements.iter().find(|e| e.id == "main-play").unwrap();
        assert_eq!(icon.kind, crate::scene::ElementKind::Path);
        assert!(icon.closed);
        assert!(icon.points.len() >= 3);
    }

    #[test]
    fn surface_has_no_outer_shoulder_flare() {
        for mode in [IslandMode::Collapsed, IslandMode::Expanded] {
            let scene = scene(mode);
            let surface = scene.elements.iter().find(|e| e.id == "surface").unwrap();
            let expected = island_rect(mode);
            assert_eq!(surface.x, expected.x);
            assert_eq!(surface.y, expected.y);
            assert_eq!(surface.width, expected.width);
            assert_eq!(surface.height, expected.height);
            assert!(surface.radius > 0.0);
            assert!(surface.radius <= surface.width.min(surface.height) / 2.0);
        }
    }

    #[test]
    fn surface_is_the_first_painter_element() {
        for mode in [IslandMode::Collapsed, IslandMode::Expanded] {
            assert_eq!(scene(mode).elements.first().unwrap().id, "surface");
        }
    }

    #[test]
    fn checked_in_scene_snapshots_match_the_contract() {
        for (mode, dock, file) in [
            (IslandMode::Collapsed, Dock::Top, "collapsed-top.json"),
            (IslandMode::Collapsed, Dock::Bottom, "collapsed-bottom.json"),
            (IslandMode::Collapsed, Dock::Left, "collapsed-left.json"),
            (IslandMode::Collapsed, Dock::Right, "collapsed-right.json"),
            (IslandMode::Expanded, Dock::Top, "expanded-top.json"),
            (IslandMode::Expanded, Dock::Bottom, "expanded-bottom.json"),
            (IslandMode::Expanded, Dock::Left, "expanded-left.json"),
            (IslandMode::Expanded, Dock::Right, "expanded-right.json"),
        ] {
            let path = std::path::Path::new(env!("CARGO_MANIFEST_DIR"))
                .join("../../tests/visual/scenes")
                .join(file);
            let expected = std::fs::read_to_string(&path)
                .unwrap_or_else(|_| panic!("missing visual snapshot {}", path.display()));
            let actual = serde_json::to_string_pretty(&scene_for_dock(mode, dock)).unwrap() + "\n";
            assert_eq!(
                actual, expected,
                "scene snapshot drifted for {mode:?} {dock:?}"
            );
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

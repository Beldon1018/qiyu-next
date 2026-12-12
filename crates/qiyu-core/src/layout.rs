use crate::localization::{text, Locale};
use crate::module_preferences::{module_key, ModulePreferences};
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, IslandModule, Rect, Scene};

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
    scene_for_module(mode, IslandModule::Music, false)
}

pub fn scene_for_module(mode: IslandMode, module: IslandModule, primary_active: bool) -> Scene {
    scene_for_module_localized(mode, module, primary_active, Locale::En)
}

pub fn scene_for_module_localized(
    mode: IslandMode,
    module: IslandModule,
    primary_active: bool,
    locale: Locale,
) -> Scene {
    scene_for_module_configured_localized(
        mode,
        module,
        primary_active,
        locale,
        &ModulePreferences::default(),
    )
}

pub fn scene_for_module_configured_localized(
    mode: IslandMode,
    module: IslandModule,
    primary_active: bool,
    locale: Locale,
    preferences: &ModulePreferences,
) -> Scene {
    match mode {
        IslandMode::Collapsed => collapsed(locale),
        IslandMode::Expanded => expanded(module, primary_active, locale, preferences),
    }
}

/// Translates the canonical scene so the island body sits on another dock.
/// Side docks keep the horizontal HUD orientation in this milestone; only the
/// placement changes. A future vertical side-rail layout can be introduced
/// without changing the placement contract.
pub fn scene_for_dock(mode: IslandMode, dock: Dock) -> Scene {
    scene_for_dock_module(mode, dock, IslandModule::Music, false)
}

pub fn scene_for_dock_module(
    mode: IslandMode,
    dock: Dock,
    module: IslandModule,
    primary_active: bool,
) -> Scene {
    scene_for_dock_module_localized(mode, dock, module, primary_active, Locale::En)
}

pub fn scene_for_dock_module_localized(
    mode: IslandMode,
    dock: Dock,
    module: IslandModule,
    primary_active: bool,
    locale: Locale,
) -> Scene {
    scene_for_dock_module_configured_localized(
        mode,
        dock,
        module,
        primary_active,
        locale,
        &ModulePreferences::default(),
    )
}

pub fn scene_for_dock_module_configured_localized(
    mode: IslandMode,
    dock: Dock,
    module: IslandModule,
    primary_active: bool,
    locale: Locale,
    preferences: &ModulePreferences,
) -> Scene {
    if mode == IslandMode::Collapsed && matches!(dock, Dock::Left | Dock::Right) {
        return side_collapsed(dock, locale);
    }
    let mut scene =
        scene_for_module_configured_localized(mode, module, primary_active, locale, preferences);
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

fn side_collapsed(dock: Dock, locale: Locale) -> Scene {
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
                text(locale, "ready"),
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

fn collapsed(locale: Locale) -> Scene {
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
                text(locale, "ready"),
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

fn expanded(
    module: IslandModule,
    primary_active: bool,
    locale: Locale,
    preferences: &ModulePreferences,
) -> Scene {
    let r = island_rect(IslandMode::Expanded);
    let preferences = preferences.normalized();
    let visible_modules = preferences.visible_modules();
    let selected_module = preferences.selected_module(module);
    let selected_index = visible_modules
        .iter()
        .position(|item| *item == selected_module)
        .unwrap_or(0);
    let nav_selection_y = r.y + 151.0 + selected_index as f32 * 34.0;
    let footer_key = match visible_modules.len() {
        0..=4 => "footer_4",
        5 => "footer_5",
        _ => "footer_6",
    };
    let mut elements = vec![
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
            text(locale, "subtitle"),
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
            "nav-selection",
            "rim",
            r.x + 34.0,
            nav_selection_y,
            126.0,
            30.0,
            10.0,
        )
        .with_opacity(0.3),
        Element::rect(
            "nav-selection-bar",
            "accent",
            r.x + 34.0,
            nav_selection_y + 8.0,
            3.0,
            14.0,
            1.5,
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
            text(locale, "modules"),
            10.0,
            Align::Left,
        ),
        Element::text(
            "telemetry-title",
            "text.secondary",
            r.x + 582.0,
            r.y + 124.0,
            100.0,
            18.0,
            text(locale, "live"),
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
            560.0,
            16.0,
            text(locale, footer_key),
            9.0,
            Align::Left,
        ),
        Element::circle("accent", "accent", r.x + 684.0, r.y + 22.0, 7.0),
    ];

    for (index, item) in visible_modules.iter().copied().enumerate() {
        let y = 157.0 + index as f32 * 34.0;
        elements.push(module_nav_item(
            r,
            selected_module,
            item,
            module_key(item),
            text(locale, module_key(item)),
            y,
        ));
    }

    let (title, subtitle) = module_copy(selected_module, primary_active, locale);
    elements.push(Element::text(
        "main-title",
        "text.primary",
        r.x + 214.0,
        r.y + 124.0,
        270.0,
        22.0,
        title,
        16.0,
        Align::Left,
    ));
    elements.push(Element::text(
        "main-artist",
        "text.secondary",
        r.x + 214.0,
        r.y + 150.0,
        280.0,
        18.0,
        subtitle,
        11.0,
        Align::Left,
    ));
    if !matches!(
        selected_module,
        IslandModule::Today | IslandModule::Shelf | IslandModule::Mail
    ) {
        append_primary_icon(&mut elements, r, primary_active);
    }

    match selected_module {
        IslandModule::Music => append_music_content(&mut elements, r, primary_active, locale),
        IslandModule::Focus => append_focus_content(&mut elements, r, primary_active, locale),
        IslandModule::Tasks => append_tasks_content(&mut elements, r, primary_active, locale),
        IslandModule::Today => append_today_content(&mut elements, r, locale),
        IslandModule::Shelf => append_shelf_content(&mut elements, r, locale),
        IslandModule::Mail => append_mail_content(&mut elements, r, locale),
    }

    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        elements,
    }
}

fn module_nav_item(
    r: Rect,
    selected: IslandModule,
    item: IslandModule,
    id: &str,
    label: &str,
    y: f32,
) -> Element {
    Element::text(
        id,
        if selected == item {
            "accent"
        } else {
            "text.secondary"
        },
        r.x + 44.0,
        r.y + y,
        110.0,
        20.0,
        label,
        if selected == item { 15.0 } else { 13.0 },
        Align::Left,
    )
}

fn module_copy(
    module: IslandModule,
    primary_active: bool,
    locale: Locale,
) -> (&'static str, &'static str) {
    match module {
        IslandModule::Music => (
            text(locale, "music_title"),
            if primary_active {
                text(locale, "qiyu_signal_playing")
            } else {
                text(locale, "qiyu_signal_paused")
            },
        ),
        IslandModule::Focus => (text(locale, "focus_title"), text(locale, "focus_subtitle")),
        IslandModule::Tasks => (
            text(locale, "tasks"),
            if primary_active {
                text(locale, "tasks_complete")
            } else {
                text(locale, "tasks_in_progress")
            },
        ),
        IslandModule::Today => (text(locale, "today_title"), text(locale, "today_subtitle")),
        IslandModule::Shelf => (text(locale, "shelf_title"), text(locale, "shelf_subtitle")),
        IslandModule::Mail => (text(locale, "mail_title"), text(locale, "mail_subtitle")),
    }
}

fn append_primary_icon(elements: &mut Vec<Element>, r: Rect, primary_active: bool) {
    if primary_active {
        elements.push(Element::path(
            "main-pause-left",
            "accent",
            r.x + 532.0,
            r.y + 126.0,
            vec![[0.0, 0.0], [3.5, 0.0], [3.5, 11.0], [0.0, 11.0]],
            0.0,
            true,
        ));
        elements.push(Element::path(
            "main-pause-right",
            "accent",
            r.x + 538.5,
            r.y + 126.0,
            vec![[0.0, 0.0], [3.5, 0.0], [3.5, 11.0], [0.0, 11.0]],
            0.0,
            true,
        ));
    } else {
        elements.push(Element::path(
            "main-play",
            "accent",
            r.x + 532.0,
            r.y + 126.0,
            vec![[0.0, 0.0], [0.0, 11.0], [9.0, 5.5]],
            0.0,
            true,
        ));
    }
}

fn append_music_content(
    elements: &mut Vec<Element>,
    r: Rect,
    primary_active: bool,
    locale: Locale,
) {
    elements.push(
        Element::text(
            "music-state",
            if primary_active {
                "accent"
            } else {
                "text.secondary"
            },
            r.x + 214.0,
            r.y + 184.0,
            150.0,
            18.0,
            if primary_active {
                text(locale, "playing")
            } else {
                text(locale, "paused")
            },
            10.0,
            Align::Left,
        )
        .with_opacity(0.9),
    );
    elements.push(Element::line(
        "music-progress-track",
        "rim",
        r.x + 214.0,
        r.y + 354.0,
        300.0,
        3.0,
        3.0,
    ));
    elements.push(Element::line(
        "music-progress",
        "accent",
        r.x + 214.0,
        r.y + 354.0,
        if primary_active { 148.0 } else { 62.0 },
        3.0,
        3.0,
    ));
    elements.push(Element::text(
        "music-time",
        "text.secondary",
        r.x + 214.0,
        r.y + 368.0,
        300.0,
        16.0,
        if primary_active {
            "1:42 / 3:18"
        } else {
            "0:42 / 3:18"
        },
        10.0,
        Align::Left,
    ));
}

fn append_focus_content(
    elements: &mut Vec<Element>,
    r: Rect,
    primary_active: bool,
    locale: Locale,
) {
    elements.push(Element::text(
        "focus-time",
        "text.primary",
        r.x + 214.0,
        r.y + 202.0,
        300.0,
        72.0,
        if primary_active { "24:59" } else { "25:00" },
        50.0,
        Align::Center,
    ));
    elements.push(Element::text(
        "focus-state",
        if primary_active {
            "accent"
        } else {
            "text.secondary"
        },
        r.x + 214.0,
        r.y + 282.0,
        300.0,
        18.0,
        if primary_active {
            text(locale, "focus_running")
        } else {
            text(locale, "focus_ready")
        },
        10.0,
        Align::Center,
    ));
    elements.push(Element::line(
        "focus-progress-track",
        "rim",
        r.x + 244.0,
        r.y + 330.0,
        240.0,
        3.0,
        3.0,
    ));
    elements.push(Element::line(
        "focus-progress",
        "accent",
        r.x + 244.0,
        r.y + 330.0,
        if primary_active { 8.0 } else { 0.0 },
        3.0,
        3.0,
    ));
}

fn append_tasks_content(
    elements: &mut Vec<Element>,
    r: Rect,
    primary_active: bool,
    locale: Locale,
) {
    let tasks = [
        ("task-1", text(locale, "task_release_notes"), primary_active),
        ("task-2", text(locale, "task_accessibility"), false),
        ("task-3", text(locale, "task_beta"), false),
    ];
    for (index, (id, label, complete)) in tasks.iter().enumerate() {
        let y = r.y + 194.0 + index as f32 * 38.0;
        elements.push(Element::circle(
            &format!("{id}-dot"),
            if *complete { "success" } else { "rim" },
            r.x + 216.0,
            y + 2.0,
            10.0,
        ));
        elements.push(Element::text(
            &format!("{id}-label"),
            if *complete {
                "text.secondary"
            } else {
                "text.primary"
            },
            r.x + 236.0,
            y,
            260.0,
            20.0,
            label,
            12.0,
            Align::Left,
        ));
    }
    elements.push(Element::text(
        "tasks-state",
        if primary_active {
            "accent"
        } else {
            "text.secondary"
        },
        r.x + 214.0,
        r.y + 318.0,
        300.0,
        18.0,
        if primary_active {
            text(locale, "task_keep_going")
        } else {
            text(locale, "task_active")
        },
        10.0,
        Align::Left,
    ));
}

fn append_today_content(elements: &mut Vec<Element>, r: Rect, locale: Locale) {
    elements.push(Element::text(
        "today-placeholder-weather",
        "text.secondary",
        r.x + 214.0,
        r.y + 190.0,
        280.0,
        20.0,
        text(locale, "today_weather_loading"),
        11.0,
        Align::Left,
    ));
    elements.push(Element::text(
        "today-placeholder-calendar",
        "text.secondary",
        r.x + 214.0,
        r.y + 222.0,
        280.0,
        20.0,
        text(locale, "today_calendar_loading"),
        10.0,
        Align::Left,
    ));
}

fn append_mail_content(elements: &mut Vec<Element>, r: Rect, locale: Locale) {
    elements.push(Element::text(
        "mail-placeholder",
        "text.secondary",
        r.x + 214.0,
        r.y + 190.0,
        300.0,
        36.0,
        text(locale, "mail_empty"),
        11.0,
        Align::Left,
    ));
}

fn append_shelf_content(elements: &mut Vec<Element>, r: Rect, locale: Locale) {
    elements.push(Element::text(
        "shelf-placeholder",
        "text.secondary",
        r.x + 214.0,
        r.y + 190.0,
        300.0,
        36.0,
        text(locale, "shelf_empty"),
        11.0,
        Align::Left,
    ));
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
    fn modules_have_distinct_content_and_primary_state() {
        let music = scene_for_module(IslandMode::Expanded, IslandModule::Music, false);
        let focus = scene_for_module(IslandMode::Expanded, IslandModule::Focus, false);
        let active_focus = scene_for_module(IslandMode::Expanded, IslandModule::Focus, true);
        let tasks = scene_for_module(IslandMode::Expanded, IslandModule::Tasks, false);
        let today = scene_for_module(IslandMode::Expanded, IslandModule::Today, false);
        let shelf = scene_for_module(IslandMode::Expanded, IslandModule::Shelf, false);
        let mail = scene_for_module(IslandMode::Expanded, IslandModule::Mail, false);
        assert!(music
            .elements
            .iter()
            .any(|element| element.id == "music-progress"));
        assert!(focus
            .elements
            .iter()
            .any(|element| element.id == "focus-time"));
        assert!(tasks
            .elements
            .iter()
            .any(|element| element.id == "task-1-label"));
        assert!(today
            .elements
            .iter()
            .any(|element| element.id == "today-placeholder-weather"));
        assert!(shelf
            .elements
            .iter()
            .any(|element| element.id == "shelf-placeholder"));
        assert!(mail
            .elements
            .iter()
            .any(|element| element.id == "mail-placeholder"));
        let idle = focus
            .elements
            .iter()
            .find(|element| element.id == "focus-time")
            .and_then(|element| element.text.as_deref());
        let active = active_focus
            .elements
            .iter()
            .find(|element| element.id == "focus-time")
            .and_then(|element| element.text.as_deref());
        assert_eq!(idle, Some("25:00"));
        assert_eq!(active, Some("24:59"));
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
    fn configured_navigation_filters_and_reorders_modules() {
        use crate::module_preferences::ModulePreference;
        let preferences = ModulePreferences {
            modules: vec![
                ModulePreference {
                    module: IslandModule::Tasks,
                    enabled: true,
                },
                ModulePreference {
                    module: IslandModule::Shelf,
                    enabled: true,
                },
                ModulePreference {
                    module: IslandModule::Music,
                    enabled: false,
                },
                ModulePreference {
                    module: IslandModule::Focus,
                    enabled: false,
                },
                ModulePreference {
                    module: IslandModule::Today,
                    enabled: false,
                },
            ],
        };
        let scene = scene_for_module_configured_localized(
            IslandMode::Expanded,
            IslandModule::Tasks,
            false,
            Locale::En,
            &preferences,
        );
        let tasks = scene
            .elements
            .iter()
            .find(|item| item.id == "tasks")
            .unwrap();
        let shelf = scene
            .elements
            .iter()
            .find(|item| item.id == "shelf")
            .unwrap();
        assert!(scene.elements.iter().all(|item| item.id != "music"));
        assert!(scene.elements.iter().all(|item| item.id != "focus"));
        assert!(tasks.y < shelf.y);
        let selection = scene
            .elements
            .iter()
            .find(|item| item.id == "nav-selection")
            .unwrap();
        assert!((selection.y - (tasks.y - 6.0)).abs() < 0.01);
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
            (
                IslandMode::Expanded,
                Dock::Top,
                "expanded-module-focus.json",
            ),
            (
                IslandMode::Expanded,
                Dock::Top,
                "expanded-module-tasks.json",
            ),
            (
                IslandMode::Expanded,
                Dock::Top,
                "expanded-module-today.json",
            ),
            (
                IslandMode::Expanded,
                Dock::Top,
                "expanded-module-shelf.json",
            ),
            (IslandMode::Expanded, Dock::Top, "expanded-module-mail.json"),
            (IslandMode::Expanded, Dock::Top, "expanded-zh-cn.json"),
        ] {
            let path = std::path::Path::new(env!("CARGO_MANIFEST_DIR"))
                .join("../../tests/visual/scenes")
                .join(file);
            let expected = std::fs::read_to_string(&path)
                .unwrap_or_else(|_| panic!("missing visual snapshot {}", path.display()));
            let module = if file.contains("module-focus") {
                IslandModule::Focus
            } else if file.contains("module-tasks") {
                IslandModule::Tasks
            } else if file.contains("module-today") {
                IslandModule::Today
            } else if file.contains("module-shelf") {
                IslandModule::Shelf
            } else if file.contains("module-mail") {
                IslandModule::Mail
            } else {
                IslandModule::Music
            };
            let locale = if file.contains("zh-cn") {
                Locale::ZhCn
            } else {
                Locale::En
            };
            let actual = serde_json::to_string_pretty(&scene_for_dock_module_localized(
                mode, dock, module, false, locale,
            ))
            .unwrap()
                + "\n";
            assert_eq!(
                actual, expected,
                "scene snapshot drifted for {file} ({mode:?} {dock:?})"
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

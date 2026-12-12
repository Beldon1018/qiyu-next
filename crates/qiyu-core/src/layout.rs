use crate::localization::{text, Locale};
use crate::module_preferences::{module_key, ModulePreferences};
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, IslandModule, Rect, Scene};

use crate::tokens::*;
pub use crate::tokens::{
    CANVAS_HEIGHT, CANVAS_WIDTH, COLLAPSED_HEIGHT, COLLAPSED_WIDTH, EXPANDED_HEIGHT,
    EXPANDED_WIDTH, ISLAND_TOP,
};
use crate::ui;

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
        IslandMode::Collapsed => glance_scene(Dock::Top, locale, &Glance::default()),
        IslandMode::Expanded => expanded(module, primary_active, locale, preferences),
    }
}

/// Translates the canonical scene so the island body sits on another dock.
/// Side docks use a vertical capsule and a horizontal expanded view.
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
    if mode == IslandMode::Collapsed {
        return glance_scene(dock, locale, &Glance::default());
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

/// The native clock and current activity are sampled outside the renderer.
#[derive(Default, serde::Deserialize)]
#[serde(default, rename_all = "camelCase")]
pub struct Glance {
    pub time: String,
    pub date: String,
    pub title: String,
    pub playing: bool,
    pub artwork: bool,
    pub focus: String,
    pub temperature: String,
}

pub fn glance_scene(dock: Dock, locale: Locale, data: &Glance) -> Scene {
    let r = ui::island(dock, IslandMode::Collapsed);
    let mut e = vec![Element::rect(
        "surface",
        "surface",
        r.x,
        r.y,
        r.width,
        r.height,
        COLLAPSED_RADIUS,
    )
    .with_shadow()];
    let track = !data.title.trim().is_empty();
    let focused = !data.focus.is_empty();
    let vertical = matches!(dock, Dock::Left | Dock::Right);
    let x = r.x + if vertical { 8. } else { 9. };
    let y = r.y + if vertical { 12. } else { 8. };
    if track {
        e.push(Element::circle("glance-disc", "rim", x, y, 28.));
        e.push(Element::circle(
            "glance-disc-label",
            "accent",
            x + 8.,
            y + 8.,
            12.,
        ));
        e.push(Element::circle(
            "glance-hole",
            "surface",
            x + 12.,
            y + 12.,
            4.,
        ));
        if data.artwork {
            e.push(Element::image(
                "glance-cover",
                "media-artwork",
                x,
                y,
                28.,
                28.,
                9.,
            ));
        }
    } else {
        // A crescent with a small satellite is the idle mark.
        e.push(Element::circle(
            "glance-moon",
            "accent",
            x + 3.,
            y + 3.,
            22.,
        ));
        e.push(Element::circle(
            "glance-cutout",
            "surface",
            x + 10.,
            y + 0.5,
            18.,
        ));
        e.push(Element::circle(
            "glance-star",
            "accent",
            x + 18.,
            y + 6.,
            4.,
        ));
    }
    let time = if data.time.is_empty() {
        "--:--"
    } else {
        &data.time
    };
    if vertical {
        let (hour, minute) = time.split_once(':').unwrap_or(("--", "--"));
        let clock_top = if data.playing || focused || !data.temperature.is_empty() {
            61.
        } else {
            102.
        };
        for (id, value, dy) in [
            ("side-hour", hour, clock_top),
            ("side-minute", minute, clock_top + 21.),
        ] {
            e.push(
                Element::text(
                    id,
                    "text.primary",
                    r.x,
                    r.y + dy,
                    r.width,
                    24.,
                    value,
                    18.,
                    Align::Center,
                )
                .semibold(),
            );
        }
        if data.playing {
            ui::bars(&mut e, "glance-wave", "accent", r.x + 12., r.y + 134.);
        }
        if focused {
            e.push(Element::text(
                "side-focus",
                "accent",
                r.x,
                r.y + 163.,
                r.width,
                19.,
                &data.focus,
                11.,
                Align::Center,
            ));
        }
        if !data.temperature.is_empty() {
            e.push(Element::text(
                "side-temp",
                "text.primary",
                r.x,
                r.y + 199.,
                r.width,
                20.,
                &data.temperature,
                14.,
                Align::Center,
            ));
        }
        e.push(Element::rect(
            "side-grip",
            "rim",
            r.x + 13.,
            r.y + r.height - 18.,
            18.,
            3.,
            1.5,
        ));
    } else {
        let title = if track {
            &data.title
        } else if focused {
            text(locale, "focus")
        } else if !data.date.is_empty() {
            &data.date
        } else {
            "Qiyu"
        };
        let time_x = r.x + r.width - 68.;
        let has_value = focused || (!track && !data.temperature.is_empty());
        let title_end = time_x
            - if focused {
                55.
            } else if has_value {
                42.
            } else if track {
                34.
            } else {
                9.
            };
        e.push(
            ui::label(
                "status",
                "text.primary",
                r.x + 46.,
                r.y + 12.,
                title_end - r.x - 46.,
                title,
                14.,
            )
            .semibold(),
        );
        if has_value {
            e.push(
                Element::text(
                    "glance-value",
                    "accent",
                    time_x - if focused { 53. } else { 41. },
                    r.y + 12.,
                    if focused { 45. } else { 37. },
                    20.,
                    if focused {
                        &data.focus
                    } else {
                        &data.temperature
                    },
                    13.,
                    Align::Right,
                )
                .semibold(),
            );
        } else if data.playing {
            ui::bars(&mut e, "glance-wave", "accent", time_x - 30., r.y + 22.);
        } else if track {
            for i in 0..2 {
                e.push(Element::rect(
                    &format!("glance-paused-{i}"),
                    "text.secondary",
                    time_x - 23. + i as f32 * 6.,
                    r.y + 16.,
                    3.,
                    12.,
                    1.5,
                ));
            }
        }
        e.push(
            Element::text(
                "time",
                "text.primary",
                time_x,
                r.y + 11.,
                52.,
                22.,
                time,
                16.,
                Align::Right,
            )
            .semibold(),
        );
    }
    Scene {
        mode: IslandMode::Collapsed,
        ..ui::layer(e)
    }
}

fn expanded(
    module: IslandModule,
    primary_active: bool,
    locale: Locale,
    preferences: &ModulePreferences,
) -> Scene {
    let selected = preferences.selected_module(module);
    let mut scene = deck(Dock::Top, selected, locale, preferences);
    let content = match selected {
        IslandModule::Music => {
            crate::media::player(Dock::Top, locale, &crate::MediaSession::default())
        }
        IslandModule::Focus => {
            let state = crate::ProductivitySnapshot {
                focus: crate::FocusState {
                    phase: if primary_active {
                        crate::FocusPhase::Focus
                    } else {
                        crate::FocusPhase::Idle
                    },
                    remaining_seconds: 1500,
                    total_seconds: 1500,
                },
                ..Default::default()
            };
            crate::focus_scene_for_dock(Dock::Top, locale, &state)
        }
        IslandModule::Tasks => crate::tasks_scene_for_dock(Dock::Top, locale, &Default::default()),
        IslandModule::Today => crate::today_scene_for_dock(Dock::Top, locale, &Default::default()),
        IslandModule::Shelf => crate::shelf_scene_for_dock(Dock::Top, locale, &Default::default()),
        IslandModule::Mail => crate::mail_scene_for_dock(
            Dock::Top,
            locale,
            &crate::MailSnapshot {
                state: crate::MailState::NeedsSetup,
                ..Default::default()
            },
        ),
    };
    scene.elements.extend(content.elements);
    scene
}

/// Base layer for every module. The first `main-card` begins the replaceable content.
pub(crate) fn deck(
    dock: Dock,
    module: IslandModule,
    locale: Locale,
    preferences: &ModulePreferences,
) -> Scene {
    let r = ui::island(dock, IslandMode::Expanded);
    let visible = preferences.visible_modules();
    let sx = r.x + r.width - 14. - SETTINGS_SIZE;
    let clock_x = sx - 78.;
    let left = r.x + 14.;
    let available = clock_x - left - 5.;
    let with_labels = visible.len() <= 4;
    let width = ((available + TAB_GAP) / visible.len() as f32 - TAB_GAP)
        .min(if with_labels { TAB_MAX_WIDTH } else { 44. })
        .floor();
    let mut e = vec![Element::rect(
        "surface",
        "surface",
        r.x,
        r.y,
        r.width,
        r.height,
        EXPANDED_RADIUS,
    )
    .with_shadow()];
    let y = r.y + TAB_TOP;
    for (i, item) in visible.into_iter().enumerate() {
        let x = left + i as f32 * (width + TAB_GAP);
        let active = item == module;
        let key = module_key(item);
        let role = if active { "accent" } else { "text.secondary" };
        e.push(
            Element::rect(
                &format!("nav-hit-{key}"),
                "accent",
                x,
                y,
                width,
                TAB_HEIGHT,
                TAB_HEIGHT / 2.,
            )
            .with_opacity(0.),
        );
        if active {
            e.push(
                Element::rect(
                    "nav-selection",
                    "accent",
                    x,
                    y,
                    width,
                    TAB_HEIGHT,
                    TAB_HEIGHT / 2.,
                )
                .with_opacity(0.14),
            );
        }
        if with_labels {
            let text_width = match (locale, item) {
                (Locale::ZhCn, IslandModule::Shelf) => 40.,
                (Locale::ZhCn, _) => 27.,
                (_, IslandModule::Mail) => 26.,
                (_, IslandModule::Shelf) => 31.,
                _ => 36.,
            };
            let start = x + ((width - text_width - 21.) / 2.).floor();
            ui::icon(&mut e, item, role, start, y + 9.);
            let label = ui::label(
                key,
                role,
                start + 21.,
                y + 9.,
                width - (start - x) - 21.,
                text(locale, key),
                12.5,
            );
            e.push(if active { label.semibold() } else { label });
        } else {
            ui::icon(&mut e, item, role, x + (width - 18.) / 2., y + 9.);
        }
    }
    e.push(Element::rect(
        "overview-hit",
        "surface.raised",
        clock_x,
        y,
        74.,
        TAB_HEIGHT,
        TAB_HEIGHT / 2.,
    ));
    e.push(
        Element::text(
            "clock",
            "text.primary",
            clock_x + 6.,
            y + 8.,
            46.,
            20.,
            "--:--",
            14.,
            Align::Center,
        )
        .semibold(),
    );
    e.push(ui::line(
        "clock-chevron",
        "text.secondary",
        clock_x + 54.,
        y + 16.,
        &[[0., 0.], [4., 4.], [8., 0.]],
    ));
    e.push(
        Element::rect(
            "settings-hit",
            "surface",
            sx,
            y,
            SETTINGS_SIZE,
            SETTINGS_SIZE,
            SETTINGS_SIZE / 2.,
        )
        .with_opacity(0.),
    );
    for (i, offset) in [14., 22.].into_iter().enumerate() {
        let cy = y + 14. + i as f32 * 8.;
        e.push(Element::rect(
            &format!("settings-rule-{i}"),
            "text.primary",
            sx + 10.,
            cy - 0.8,
            16.,
            1.6,
            0.8,
        ));
        e.push(Element::circle(
            &format!("settings-knob-{i}"),
            "text.primary",
            sx + offset - 3.,
            cy - 3.,
            6.,
        ));
        e.push(Element::circle(
            &format!("settings-hole-{i}"),
            "surface",
            sx + offset - 1.4,
            cy - 1.4,
            2.8,
        ));
    }
    ui::layer(e)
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
    fn navigation_icon_has_a_stroked_path() {
        let scene = scene(IslandMode::Expanded);
        let icon = scene
            .elements
            .iter()
            .find(|e| e.id == "nav-mail-flap")
            .unwrap();
        assert_eq!(icon.kind, crate::scene::ElementKind::Path);
        assert!(icon.stroke_width > 0.);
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
            .any(|element| element.id == "music-empty"));
        assert!(focus
            .elements
            .iter()
            .any(|element| element.id == "focus-time-large"));
        assert!(tasks
            .elements
            .iter()
            .any(|element| element.id == "tasks-empty"));
        assert!(today
            .elements
            .iter()
            .any(|element| element.id == "today-weather-empty"));
        assert!(shelf
            .elements
            .iter()
            .any(|element| element.id == "shelf-empty"));
        assert!(mail
            .elements
            .iter()
            .any(|element| element.id == "mail-state"));
        let idle = focus
            .elements
            .iter()
            .find(|element| element.id == "focus-time-large")
            .and_then(|element| element.text.as_deref());
        let active = active_focus
            .elements
            .iter()
            .find(|element| element.id == "focus-time-large")
            .and_then(|element| element.text.as_deref());
        assert_eq!(idle, Some("25:00"));
        assert_eq!(active, Some("25:00"));
        assert!(active_focus
            .elements
            .iter()
            .any(|el| el.id == "focus-toggle-right"));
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
        assert!(tasks.x < shelf.x);
        let selection = scene
            .elements
            .iter()
            .find(|item| item.id == "nav-selection")
            .unwrap();
        assert!(selection.x < tasks.x && selection.x + selection.width < shelf.x);
    }

    #[test]
    fn every_dock_and_module_respects_the_shared_content_slots() {
        for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
            let bounds = ui::island(dock, IslandMode::Expanded);
            let main = ui::main_card(dock);
            let clock = ui::clock_card(dock);
            let status = ui::status_card(dock);
            let device = ui::device_card(dock);
            assert_eq!(main.width, clock.width);
            assert!(clock.y + clock.height < status.y);
            assert!(status.x + status.width < device.x);
            assert_eq!(device.x + device.width, main.x + main.width);
            assert_eq!(main.y + main.height, status.y + status.height);
            for module in IslandModule::ALL {
                let scene = scene_for_dock_module(IslandMode::Expanded, dock, module, false);
                let mut ids = std::collections::HashSet::new();
                let mut slot = bounds;
                let mut right = bounds.x;
                for item in &scene.elements {
                    assert!(ids.insert(&item.id), "duplicate {}", item.id);
                    if item.id == "main-card" {
                        slot = main;
                    }
                    if item.id.starts_with("nav-hit-")
                        || matches!(item.id.as_str(), "overview-hit" | "settings-hit")
                    {
                        assert!(item.x >= right && item.y + item.height <= main.y);
                        right = item.x + item.width;
                    }
                    assert!(
                        item.x >= slot.x
                            && item.x + item.width <= slot.x + slot.width
                            && item.y >= slot.y
                            && item.y + item.height <= slot.y + slot.height,
                        "{:?} {} outside its slot",
                        module,
                        item.id
                    );
                }
                assert!(ids.contains(&String::from("main-card")));
            }
        }
    }

    #[test]
    fn glance_prioritizes_focus_and_never_invents_a_song() {
        let sample = Glance {
            time: "08:30".into(),
            date: "Fri".into(),
            temperature: "16°".into(),
            focus: "10:02".into(),
            ..Glance::default()
        };
        for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
            let scene = glance_scene(dock, Locale::En, &sample);
            assert!(scene
                .elements
                .iter()
                .any(|e| e.text.as_deref() == Some("10:02")));
            assert!(scene.elements.iter().all(|e| e.music_bar.is_none()));
        }
        let empty = scene(IslandMode::Expanded);
        assert!(empty.elements.iter().all(|e| !matches!(
            e.id.as_str(),
            "media-toggle" | "footer" | "title" | "cpu" | "gpu"
        )));
    }

    #[test]
    fn navigation_fits_every_module_count_and_locale() {
        for count in 1..=IslandModule::ALL.len() {
            let mut preferences = ModulePreferences::default();
            for item in &mut preferences.modules[count..] {
                item.enabled = false;
            }
            for locale in [Locale::En, Locale::ZhCn] {
                let scene = deck(Dock::Top, IslandModule::Music, locale, &preferences);
                let controls: Vec<_> = scene
                    .elements
                    .iter()
                    .filter(|e| {
                        e.id.starts_with("nav-hit-")
                            || matches!(e.id.as_str(), "overview-hit" | "settings-hit")
                    })
                    .collect();
                assert_eq!(controls.len(), count + 2);
                assert!(controls.iter().all(|e| e.width >= 36. && e.height >= 36.));
                assert!(controls
                    .windows(2)
                    .all(|pair| pair[0].x + pair[0].width <= pair[1].x));
                assert_eq!(scene.elements.iter().any(|e| e.id == "music"), count <= 4);
            }
        }
    }

    #[test]
    fn overview_leaves_both_live_panels_inside_the_content_area() {
        for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
            let main = ui::main_card(dock);
            let metrics = crate::telemetry_scene_for_dock(dock, Locale::ZhCn, &Default::default());
            let devices = crate::wireless_scene_for_dock(dock, Locale::ZhCn, &Default::default());
            let date = crate::temporal_scene_for_dock(dock, Locale::ZhCn, &Default::default());
            for (scene, slot) in [
                (metrics, ui::status_card(dock)),
                (devices, ui::device_card(dock)),
                (date, ui::clock_card(dock)),
            ] {
                assert!(slot.x >= main.x && slot.y >= main.y);
                for e in scene.elements {
                    assert!(
                        e.x >= slot.x
                            && e.y >= slot.y
                            && e.x + e.width <= slot.x + slot.width
                            && e.y + e.height <= slot.y + slot.height,
                        "{}",
                        e.id
                    );
                }
            }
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
            assert!(scene
                .elements
                .iter()
                .all(|e| (0.0..=1.0).contains(&e.opacity)));
        }
    }
}

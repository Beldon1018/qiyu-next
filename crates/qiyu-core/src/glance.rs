//! Compact presentation is independent of which expanded tab is selected.
use crate::tokens::COLLAPSED_RADIUS;
use crate::{ui, Align, Dock, Element, IslandMode, Locale, Scene};
use serde::{Deserialize, Serialize};

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum Activity {
    Idle,
    Playing,
    Paused,
    Focus,
    Break,
    FocusPaused,
    Headset,
    Message,
}

#[derive(Default, Deserialize)]
#[serde(default, rename_all = "camelCase")]
pub struct Glance {
    pub time: String,
    pub date: String,
    pub title: String,
    pub playing: bool,
    pub artwork: bool,
    pub focus: String,
    pub focus_phase: String,
    pub focus_progress: f32,
    pub temperature: String,
    pub headset_name: String,
    pub battery: Vec<crate::BatteryPart>,
    // Only the already-filtered banner can provide unread state. No message
    // body or sender is needed to render the capsule.
    pub notification_app: String,
    pub unread: u32,
}

impl Glance {
    fn activity(&self) -> Activity {
        if self.unread > 0 && !self.notification_app.trim().is_empty() {
            return Activity::Message;
        }
        if !self.headset_name.trim().is_empty() {
            return Activity::Headset;
        }
        if !self.focus.is_empty() {
            return match self.focus_phase.as_str() {
                "break" => Activity::Break,
                "paused" => Activity::FocusPaused,
                _ => Activity::Focus,
            };
        }
        if self.title.trim().is_empty() {
            Activity::Idle
        } else if self.playing {
            Activity::Playing
        } else {
            Activity::Paused
        }
    }
}

fn focus_icon(e: &mut Vec<Element>, x: f32, y: f32, data: &Glance, role: &str) {
    e.push(ui::ring("focus-track", "rim", x + 2., y + 2., 24., 2.5));
    let progress = data.focus_progress.clamp(0., 1.);
    if progress > 0. {
        let points = (0..=48)
            .map(|i| {
                let t = i as f32 / 48. * progress * std::f32::consts::TAU;
                [12. * t.sin(), -12. * t.cos()]
            })
            .collect();
        e.push(Element::path(
            "focus-arc",
            role,
            x + 14.,
            y + 14.,
            points,
            2.5,
            false,
        ));
    }
    if data.focus_phase == "paused" {
        pause(e, x + 14., y + 14., role);
    } else {
        e.push(ui::line(
            "focus-hands",
            role,
            x,
            y,
            &[[14., 8.], [14., 14.], [18., 16.]],
        ));
    }
}

fn pause(e: &mut Vec<Element>, cx: f32, cy: f32, role: &str) {
    for i in 0..2 {
        e.push(Element::rect(
            &format!("glance-paused-{i}"),
            role,
            cx - 4.5 + i as f32 * 6.,
            cy - 6.,
            3.,
            12.,
            1.5,
        ));
    }
}

fn headset_icon(e: &mut Vec<Element>, x: f32, y: f32) {
    let points = (0..=24)
        .map(|i| {
            let t = i as f32 / 24. * std::f32::consts::PI;
            [14. - 10.5 * t.cos(), 15. - 10.5 * t.sin()]
        })
        .collect();
    e.push(Element::path(
        "headset-band",
        "accent",
        x,
        y,
        points,
        2.4,
        false,
    ));
    for (id, left) in [("left", 2.), ("right", 19.)] {
        e.push(Element::rect(
            &format!("headset-{id}"),
            "accent",
            x + left,
            y + 14.,
            7.,
            11.,
            3.,
        ));
    }
}

fn message_icon(e: &mut Vec<Element>, x: f32, y: f32) {
    e.push(Element::rect(
        "message-bubble",
        "success",
        x + 1.,
        y + 3.,
        26.,
        20.,
        9.,
    ));
    e.push(Element::path(
        "message-tail",
        "success",
        x,
        y,
        vec![[6., 19.], [5., 26.], [14., 20.]],
        0.,
        true,
    ));
    for i in 0..3 {
        e.push(Element::circle(
            &format!("message-dot-{i}"),
            "surface",
            x + 7. + i as f32 * 5.5,
            y + 11.5,
            3.,
        ));
    }
}

fn battery_rows(data: &Glance, locale: Locale) -> Vec<String> {
    let zh = locale == Locale::ZhCn;
    let mut rows = vec![];
    for part in &data.battery {
        let Some(level) = part.level.filter(|v| *v <= 100) else {
            continue;
        };
        let key = match (part.id.to_ascii_lowercase().as_str(), zh) {
            ("left" | "l", true) => "左",
            ("left" | "l", false) => "L",
            ("right" | "r", true) => "右",
            ("right" | "r", false) => "R",
            ("case" | "charging-case", true) => "盒",
            ("case" | "charging-case", false) => "C",
            ("overall" | "battery", _) => "",
            _ => continue,
        };
        rows.push(format!("{key}{level}%"));
        if rows.len() == 3 {
            break;
        }
    }
    if rows.is_empty() {
        rows.push(if zh { "已连接" } else { "Connected" }.to_owned());
    }
    rows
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
    let activity = data.activity();
    let role = match activity {
        Activity::Message | Activity::Break => "success",
        Activity::FocusPaused => "warning",
        _ => "accent",
    };
    let vertical = matches!(dock, Dock::Left | Dock::Right);
    let x = r.x + if vertical { 8. } else { 9. };
    let y = r.y + if vertical { 12. } else { 8. };
    match activity {
        Activity::Playing | Activity::Paused => {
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
        }
        Activity::Idle => {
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
        Activity::Headset => headset_icon(&mut e, x, y),
        Activity::Message => message_icon(&mut e, x, y),
        _ => focus_icon(&mut e, x, y, data, role),
    }
    let time = if data.time.is_empty() {
        "--:--"
    } else {
        &data.time
    };
    let zh = locale == Locale::ZhCn;
    let title = match activity {
        Activity::Message => &data.notification_app,
        Activity::Headset => &data.headset_name,
        Activity::Playing | Activity::Paused => &data.title,
        Activity::Focus => {
            if zh {
                "专注中"
            } else {
                "Focus"
            }
        }
        Activity::Break => {
            if zh {
                "休息中"
            } else {
                "Break"
            }
        }
        Activity::FocusPaused => {
            if zh {
                "已暂停"
            } else {
                "Paused"
            }
        }
        Activity::Idle if !data.date.is_empty() => &data.date,
        Activity::Idle => "Qiyu",
    };
    let focus = matches!(
        activity,
        Activity::Focus | Activity::Break | Activity::FocusPaused
    );
    let headset = activity == Activity::Headset;
    let unread = data.unread.min(99).to_string();
    let count = if vertical {
        (r.x + 9., r.y + 138.)
    } else {
        (r.x + 144., r.y + 11.)
    };
    if activity == Activity::Message {
        e.push(Element::rect(
            "unread-badge",
            role,
            count.0,
            count.1,
            26.,
            22.,
            11.,
        ));
        e.push(
            Element::text(
                "unread-count",
                "surface",
                count.0,
                count.1 + 2.,
                26.,
                18.,
                &unread,
                13.,
                Align::Center,
            )
            .semibold(),
        );
    }
    if vertical {
        let (hour, minute) = time.split_once(':').unwrap_or(("--", "--"));
        let clock_top = if activity == Activity::Idle && data.temperature.is_empty() {
            102.
        } else {
            61.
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
        if headset {
            for (i, row) in battery_rows(data, locale).iter().enumerate() {
                e.push(
                    Element::text(
                        &format!("headset-level-{i}"),
                        role,
                        r.x,
                        r.y + 121. + i as f32 * 29.,
                        r.width,
                        18.,
                        if row == "Connected" { "On" } else { row },
                        11.,
                        Align::Center,
                    )
                    .semibold(),
                );
            }
        }
        if focus {
            e.push(
                Element::text(
                    "side-focus",
                    role,
                    r.x,
                    r.y + 151.,
                    r.width,
                    19.,
                    &data.focus,
                    12.,
                    Align::Center,
                )
                .semibold(),
            );
        }
        if activity == Activity::Playing {
            ui::bars(&mut e, "glance-wave", role, r.x + 12., r.y + 134.);
        }
        if activity == Activity::Paused {
            pause(&mut e, r.x + 22., r.y + 134., "text.secondary");
        }
        if !data.temperature.is_empty() && !headset {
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
        let time_x = r.x + r.width - 68.;
        let temp = activity == Activity::Idle && !data.temperature.is_empty();
        let reserve = match activity {
            _ if focus => 58.,
            _ if temp => 42.,
            Activity::Playing | Activity::Paused => 34.,
            Activity::Message => 43.,
            _ => 9.,
        };
        e.push(
            ui::label(
                "status",
                "text.primary",
                r.x + 46.,
                r.y + if headset { 4. } else { 12. },
                time_x - r.x - 46. - reserve,
                title,
                if headset { 13. } else { 14. },
            )
            .semibold(),
        );
        if headset {
            e.push(ui::label(
                "headset-level",
                role,
                r.x + 46.,
                r.y + 23.,
                130.,
                &battery_rows(data, locale).join("  "),
                11.,
            ));
        } else if focus || temp {
            let w = if focus { 50. } else { 37. };
            e.push(
                Element::text(
                    "glance-value",
                    role,
                    time_x - w - 5.,
                    r.y + 11.5,
                    w,
                    21.,
                    if focus {
                        &data.focus
                    } else {
                        &data.temperature
                    },
                    if focus { 15. } else { 13. },
                    Align::Right,
                )
                .semibold(),
            );
        } else if activity == Activity::Playing {
            ui::bars(&mut e, "glance-wave", role, time_x - 30., r.y + 22.);
        } else if activity == Activity::Paused {
            pause(&mut e, time_x - 18.5, r.y + 22., "text.secondary");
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
        activity: Some(activity),
        ..ui::layer(e)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;

    #[test]
    fn higher_priority_activity_yields_back_to_playback() {
        let mut data = Glance {
            title: "Track".into(),
            playing: true,
            focus: "10:00".into(),
            headset_name: "Headphones".into(),
            notification_app: "Chat".into(),
            unread: 2,
            ..Default::default()
        };
        assert_eq!(data.activity(), Activity::Message);
        data.unread = 0;
        assert_eq!(data.activity(), Activity::Headset);
        data.headset_name.clear();
        for (phase, expected) in [
            ("focus", Activity::Focus),
            ("break", Activity::Break),
            ("paused", Activity::FocusPaused),
        ] {
            data.focus_phase = phase.into();
            assert_eq!(data.activity(), expected);
        }
        data.focus.clear();
        assert_eq!(data.activity(), Activity::Playing);
        data.playing = false;
        assert_eq!(data.activity(), Activity::Paused);
        data.title.clear();
        assert_eq!(data.activity(), Activity::Idle);
    }

    #[test]
    fn battery_parts_are_optional_and_unknown_levels_stay_hidden() {
        let mut data: Glance = serde_json::from_value(json!({"headsetName":"Buds","battery":[
            {"id":"left","label":"L","level":80}, {"id":"right","label":"R","level":0},
            {"id":"case","label":"C","level":null}]}))
        .unwrap();
        assert_eq!(battery_rows(&data, Locale::ZhCn), ["左80%", "右0%"]);
        data.battery.clear();
        assert_eq!(battery_rows(&data, Locale::En), ["Connected"]);
    }

    #[test]
    fn activity_geometry_is_stable_and_horizontal_and_side_views_have_the_same_state() {
        for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
            let idle = glance_scene(dock, Locale::En, &Glance::default());
            let bounds = &idle.elements[0];
            for input in [
                json!({"focus":"15:23","focusProgress":0.38}),
                json!({"focus":"05:00","focusPhase":"break"}),
                json!({"focus":"05:00","focusPhase":"paused"}),
                json!({"title":"Song","playing":true}),
                json!({"title":"Paused"}),
                json!({"headsetName":"Buds"}),
                json!({"unread":9,"notificationApp":"WeChat"}),
            ] {
                let data = serde_json::from_value(input).unwrap();
                let page = glance_scene(dock, Locale::En, &data);
                assert_eq!(&page.elements[0], bounds);
                assert_eq!(
                    page.elements.iter().any(|e| e.music_bar.is_some()),
                    page.activity == Some(Activity::Playing)
                );
                for item in &page.elements {
                    assert!(
                        item.x >= bounds.x
                            && item.x + item.width <= bounds.x + bounds.width
                            && item.y >= bounds.y
                            && item.y + item.height <= bounds.y + bounds.height,
                        "{} outside {:?}",
                        item.id,
                        dock
                    );
                    for [x, y] in &item.points {
                        assert!(
                            (bounds.x..=bounds.x + bounds.width).contains(&(item.x + x))
                                && (bounds.y..=bounds.y + bounds.height).contains(&(item.y + y))
                        );
                    }
                }
            }
        }
    }
}

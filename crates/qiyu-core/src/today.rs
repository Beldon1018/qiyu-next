use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::localization::Locale;
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct WeatherHour {
    pub time: String,
    pub temperature_c: f64,
    pub weather_code: u32,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct WeatherSnapshot {
    pub location: String,
    pub temperature_c: f64,
    pub apparent_c: f64,
    pub humidity: f64,
    pub wind_kph: f64,
    pub high_c: f64,
    pub low_c: f64,
    pub weather_code: u32,
    #[serde(default)]
    pub hourly: Vec<WeatherHour>,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct CalendarEntry {
    pub id: String,
    pub title: String,
    pub time_label: String,
    #[serde(default)]
    pub all_day: bool,
}

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct CalendarSnapshot {
    #[serde(default)]
    pub authorized: bool,
    #[serde(default)]
    pub entries: Vec<CalendarEntry>,
}

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct DailySnapshot {
    #[serde(default)]
    pub weather: Option<WeatherSnapshot>,
    #[serde(default)]
    pub calendar: CalendarSnapshot,
}

pub fn today_scene_for_dock(dock: Dock, locale: Locale, snapshot: &DailySnapshot) -> Scene {
    let island = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Expanded,
    )
    .island;
    let card = Rect::new(island.x + 190.0, island.y + 104.0, 360.0, 304.0);
    let mut elements = vec![
        Element::rect(
            "today-panel",
            "surface.raised",
            card.x,
            card.y,
            card.width,
            card.height,
            18.0,
        )
        .with_shadow(),
        Element::text(
            "today-heading",
            "text.secondary",
            card.x + 20.0,
            card.y + 18.0,
            150.0,
            16.0,
            localized(locale, "Today"),
            9.0,
            Align::Left,
        ),
    ];

    if let Some(weather) = &snapshot.weather {
        elements.push(Element::text(
            "today-location",
            "text.primary",
            card.x + 20.0,
            card.y + 38.0,
            170.0,
            20.0,
            &weather.location,
            12.0,
            Align::Left,
        ));
        elements.push(Element::text(
            "today-temperature",
            "text.primary",
            card.x + 20.0,
            card.y + 60.0,
            112.0,
            48.0,
            &format!("{:.0}°", weather.temperature_c),
            38.0,
            Align::Left,
        ));
        elements.push(Element::text(
            "today-condition",
            "accent",
            card.x + 132.0,
            card.y + 70.0,
            180.0,
            22.0,
            weather_label(locale, weather.weather_code),
            15.0,
            Align::Left,
        ));
        elements.push(Element::text(
            "today-weather-detail",
            "text.secondary",
            card.x + 132.0,
            card.y + 96.0,
            180.0,
            18.0,
            &format!(
                "{} / {}  ·  {}%  ·  {:.0}km/h",
                format_temperature(weather.high_c),
                format_temperature(weather.low_c),
                weather.humidity.round() as i32,
                weather.wind_kph
            ),
            9.0,
            Align::Left,
        ));

        let hours = weather.hourly.iter().take(5).collect::<Vec<_>>();
        if !hours.is_empty() {
            let column_width = 60.0;
            let start_x = card.x + 20.0;
            for (index, hour) in hours.iter().enumerate() {
                let x = start_x + index as f32 * column_width;
                elements.push(
                    Element::rect(
                        &format!("today-hour-card-{index}"),
                        "rim",
                        x,
                        card.y + 118.0,
                        52.0,
                        58.0,
                        10.0,
                    )
                    .with_opacity(0.18),
                );
                elements.push(Element::text(
                    &format!("today-hour-time-{index}"),
                    "text.secondary",
                    x,
                    card.y + 123.0,
                    52.0,
                    14.0,
                    &hour.time,
                    8.0,
                    Align::Center,
                ));
                elements.push(Element::text(
                    &format!("today-hour-icon-{index}"),
                    "accent",
                    x,
                    card.y + 137.0,
                    52.0,
                    16.0,
                    weather_icon(hour.weather_code),
                    11.0,
                    Align::Center,
                ));
                elements.push(Element::text(
                    &format!("today-hour-temp-{index}"),
                    "text.primary",
                    x,
                    card.y + 153.0,
                    52.0,
                    15.0,
                    &format!("{:.0}°", hour.temperature_c),
                    9.0,
                    Align::Center,
                ));
            }
        }
    } else {
        elements.push(Element::text(
            "today-weather-empty",
            "text.secondary",
            card.x + 20.0,
            card.y + 54.0,
            300.0,
            55.0,
            localized(locale, "Weather unavailable"),
            11.0,
            Align::Left,
        ));
    }

    elements.push(Element::line(
        "today-divider",
        "rim",
        card.x + 20.0,
        card.y + 192.0,
        card.width - 40.0,
        1.0,
        1.0,
    ));
    elements.push(Element::text(
        "today-calendar-heading",
        "text.secondary",
        card.x + 20.0,
        card.y + 204.0,
        200.0,
        16.0,
        localized(locale, "Upcoming"),
        9.0,
        Align::Left,
    ));

    if !snapshot.calendar.authorized {
        elements.push(Element::text(
            "today-calendar-empty",
            "text.secondary",
            card.x + 20.0,
            card.y + 228.0,
            310.0,
            42.0,
            localized(locale, "Calendar access needed"),
            10.0,
            Align::Left,
        ));
    } else if snapshot.calendar.entries.is_empty() {
        elements.push(Element::text(
            "today-calendar-empty",
            "text.secondary",
            card.x + 20.0,
            card.y + 228.0,
            310.0,
            42.0,
            localized(locale, "No upcoming events"),
            10.0,
            Align::Left,
        ));
    } else {
        for (index, entry) in snapshot.calendar.entries.iter().take(3).enumerate() {
            let y = card.y + 227.0 + index as f32 * 23.0;
            elements.push(Element::circle(
                &format!("today-event-dot-{index}"),
                if entry.all_day { "warning" } else { "accent" },
                card.x + 20.0,
                y + 4.0,
                7.0,
            ));
            elements.push(Element::text(
                &format!("today-event-time-{index}"),
                "text.secondary",
                card.x + 34.0,
                y,
                62.0,
                16.0,
                &entry.time_label,
                8.0,
                Align::Left,
            ));
            elements.push(Element::text(
                &format!("today-event-title-{index}"),
                "text.primary",
                card.x + 98.0,
                y,
                232.0,
                16.0,
                &entry.title,
                9.0,
                Align::Left,
            ));
        }
    }

    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        elements,
    }
}

pub fn today_scene_for_dock_json(
    dock: Dock,
    locale: Locale,
    snapshot_json: &str,
) -> Result<Scene, serde_json::Error> {
    let snapshot = serde_json::from_str(snapshot_json)?;
    Ok(today_scene_for_dock(dock, locale, &snapshot))
}

fn format_temperature(value: f64) -> String {
    format!("{:.0}°", value)
}

fn weather_label(locale: Locale, code: u32) -> &'static str {
    let key = match code {
        0 => "Clear",
        1..=3 => "Cloudy",
        45 | 48 => "Fog",
        51..=67 | 80..=82 => "Rain",
        71..=77 | 85 | 86 => "Snow",
        95..=99 => "Thunderstorm",
        _ => "Weather",
    };
    localized(locale, key)
}

fn weather_icon(code: u32) -> &'static str {
    match code {
        0 => "☀",
        1..=3 => "☁",
        45 | 48 => "≋",
        51..=67 | 80..=82 => "☂",
        71..=77 | 85 | 86 => "❄",
        95..=99 => "ϟ",
        _ => "·",
    }
}

fn localized(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::ZhCn, "Today") => "今日",
        (_, "Today") => "Today",
        (Locale::ZhCn, "Weather unavailable") => "天气暂不可用",
        (_, "Weather unavailable") => "Weather unavailable",
        (Locale::ZhCn, "Upcoming") => "即将开始",
        (_, "Upcoming") => "Upcoming",
        (Locale::ZhCn, "Calendar access needed") => "需要在设置中开启日历访问",
        (_, "Calendar access needed") => "Enable calendar access in Settings",
        (Locale::ZhCn, "No upcoming events") => "今天没有即将开始的日程",
        (_, "No upcoming events") => "No upcoming events",
        (Locale::ZhCn, "Clear") => "晴",
        (_, "Clear") => "Clear",
        (Locale::ZhCn, "Cloudy") => "多云",
        (_, "Cloudy") => "Cloudy",
        (Locale::ZhCn, "Fog") => "雾",
        (_, "Fog") => "Fog",
        (Locale::ZhCn, "Rain") => "雨",
        (_, "Rain") => "Rain",
        (Locale::ZhCn, "Snow") => "雪",
        (_, "Snow") => "Snow",
        (Locale::ZhCn, "Thunderstorm") => "雷暴",
        (_, "Thunderstorm") => "Thunderstorm",
        (Locale::ZhCn, "Weather") => "天气",
        (_, "Weather") => "Weather",
        _ => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn snapshot() -> DailySnapshot {
        DailySnapshot {
            weather: Some(WeatherSnapshot {
                location: "上海".into(),
                temperature_c: 18.0,
                apparent_c: 17.0,
                humidity: 62.0,
                wind_kph: 12.0,
                high_c: 21.0,
                low_c: 13.0,
                weather_code: 1,
                hourly: vec![
                    WeatherHour {
                        time: "10:00".into(),
                        temperature_c: 18.0,
                        weather_code: 1,
                    },
                    WeatherHour {
                        time: "11:00".into(),
                        temperature_c: 19.0,
                        weather_code: 2,
                    },
                ],
            }),
            calendar: CalendarSnapshot {
                authorized: true,
                entries: vec![CalendarEntry {
                    id: "event-1".into(),
                    title: "Design review".into(),
                    time_label: "14:00".into(),
                    all_day: false,
                }],
            },
        }
    }

    #[test]
    fn today_scene_renders_weather_hours_and_events() {
        let scene = today_scene_for_dock(Dock::Top, Locale::ZhCn, &snapshot());
        assert!(scene.elements.iter().any(|e| e.id == "today-temperature"));
        assert!(scene.elements.iter().any(|e| e.id == "today-hour-card-1"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("Design review")));
    }

    #[test]
    fn today_without_weather_or_calendar_has_truthful_empty_states() {
        let scene = today_scene_for_dock(Dock::Bottom, Locale::En, &DailySnapshot::default());
        assert!(scene.elements.iter().any(|e| e.id == "today-weather-empty"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.id == "today-calendar-empty"));
    }
}

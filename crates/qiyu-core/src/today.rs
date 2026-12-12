use serde::{Deserialize, Serialize};

use crate::localization::Locale;
use crate::placement::Dock;
use crate::scene::{Align, Element, Scene};
use crate::{tokens::*, ui};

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
    let card = ui::main_card(dock);
    let (x, y, w) = (card.x + 21., card.y, card.width - 42.);
    let mut e = vec![ui::panel("main-card", card)];
    if let Some(weather) = &snapshot.weather {
        e.push(
            ui::label(
                "today-temperature",
                "text.primary",
                x,
                y + 14.,
                107.,
                &format_temperature(weather.temperature_c),
                40.,
            )
            .semibold(),
        );
        e.push(
            ui::label(
                "today-location",
                "text.primary",
                x + 105.,
                y + 15.,
                w - 106.,
                &weather.location,
                15.,
            )
            .semibold(),
        );
        let feels = if locale == Locale::ZhCn {
            "体感"
        } else {
            "Feels like"
        };
        e.push(ui::label(
            "today-condition",
            "accent",
            x + 105.,
            y + 39.,
            w - 106.,
            &format!(
                "{}  ·  {feels} {}",
                weather_label(locale, weather.weather_code),
                format_temperature(weather.apparent_c)
            ),
            13.,
        ));
        e.push(ui::label(
            "today-weather-detail",
            "text.secondary",
            x,
            y + 66.,
            w,
            &format!(
                "↑ {}   ↓ {}    ·    {:.0}%    ·    {:.0} km/h",
                format_temperature(weather.high_c),
                format_temperature(weather.low_c),
                weather.humidity,
                weather.wind_kph
            ),
            CAPTION_SIZE,
        ));
        let step = (w + 6.) / weather.hourly.len().clamp(1, 5) as f32;
        for (i, hour) in weather.hourly.iter().take(5).enumerate() {
            let left = x + step * i as f32;
            let width = step - 6.;
            e.push(
                Element::rect(
                    &format!("today-hour-card-{i}"),
                    if i == 0 { "accent" } else { "rim" },
                    left,
                    y + 93.,
                    width,
                    67.,
                    14.,
                )
                .with_opacity(if i == 0 { 0.13 } else { 0.45 }),
            );
            for (part, role, offset, value, size) in [
                ("time", "text.secondary", 5., hour.time.clone(), 11.5),
                (
                    "icon",
                    "accent",
                    21.,
                    weather_icon(hour.weather_code).to_string(),
                    17.,
                ),
                (
                    "temp",
                    "text.primary",
                    44.,
                    format_temperature(hour.temperature_c),
                    13.,
                ),
            ] {
                e.push(Element::text(
                    &format!("today-hour-{part}-{i}"),
                    role,
                    left,
                    y + 93. + offset,
                    width,
                    23.,
                    &value,
                    size,
                    Align::Center,
                ));
            }
        }
    } else {
        e.push(ui::heading(
            "today-heading",
            card,
            localized(locale, "Today"),
        ));
        e.push(ui::label(
            "today-weather-empty",
            "text.secondary",
            x,
            y + 48.,
            w,
            localized(locale, "Weather unavailable"),
            BODY_SIZE,
        ));
    }
    let calendar_y = y + match &snapshot.weather {
        Some(weather) if !weather.hourly.is_empty() => 174.,
        Some(_) => 104.,
        None => 90.,
    };
    e.push(
        ui::label(
            "today-calendar-heading",
            "text.primary",
            x,
            calendar_y,
            w,
            localized(locale, "Upcoming"),
            BODY_SIZE,
        )
        .semibold(),
    );
    if !snapshot.calendar.authorized || snapshot.calendar.entries.is_empty() {
        let msg = if snapshot.calendar.authorized {
            "No upcoming events"
        } else {
            "Calendar access needed"
        };
        e.push(ui::label(
            "today-calendar-empty",
            "text.secondary",
            x,
            calendar_y + 28.,
            w,
            localized(locale, msg),
            13.,
        ));
    } else {
        for (i, entry) in snapshot.calendar.entries.iter().take(3).enumerate() {
            let top = calendar_y + 27. + i as f32 * 25.;
            e.push(Element::rect(
                &format!("today-event-dot-{i}"),
                if entry.all_day { "warning" } else { "accent" },
                x,
                top + 1.,
                3.,
                15.,
                1.5,
            ));
            e.push(ui::label(
                &format!("today-event-time-{i}"),
                "text.secondary",
                x + 12.,
                top,
                66.,
                &entry.time_label,
                CAPTION_SIZE,
            ));
            e.push(ui::label(
                &format!("today-event-title-{i}"),
                "text.primary",
                x + 84.,
                top,
                w - 84.,
                &entry.title,
                13.,
            ));
        }
    }
    ui::page(dock, e)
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

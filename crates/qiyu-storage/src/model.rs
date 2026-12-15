use serde::{Deserialize, Serialize};
use serde_json::Value;
use std::collections::BTreeMap;

use crate::Error;

#[derive(Deserialize, Clone, Copy)]
#[serde(rename_all = "camelCase")]
pub(crate) enum Document {
    Settings,
    Theme,
    Productivity,
    Clipboard,
}

impl Document {
    pub fn name(self) -> &'static str {
        match self {
            Self::Settings => "settings",
            Self::Theme => "theme",
            Self::Productivity => "productivity",
            Self::Clipboard => "clipboard",
        }
    }

    pub fn validate(self, mut value: Value) -> Result<Value, Error> {
        match self {
            Self::Settings => {
                normalize_keys(&mut value)?;
                let mut settings: Settings = serde_json::from_value(value)?;
                settings.scale = settings.scale.clamp(0.8, 1.4);
                if let Some(placement) = &mut settings.placement {
                    placement.x = placement.x.clamp(0., 1.);
                    placement.y = placement.y.clamp(0., 1.);
                    if placement.display.len() > 64 {
                        return Err(Error::Invalid);
                    }
                }
                if settings.frame_rate_limit != 0 {
                    settings.frame_rate_limit = settings.frame_rate_limit.clamp(15, 240);
                }
                if settings.mail_port == 0 {
                    settings.mail_port = 993;
                }
                if settings.mail_mailbox.trim().is_empty() {
                    settings.mail_mailbox = "INBOX".into();
                }
                if settings.weather_city.trim().is_empty() {
                    settings.weather_city = "上海".into();
                }
                if settings.language.eq_ignore_ascii_case("simplifiedChinese") {
                    settings.language = "simplifiedChinese".into();
                }
                if settings
                    .notification_preview
                    .eq_ignore_ascii_case("titleOnly")
                {
                    settings.notification_preview = "titleOnly".into();
                }
                Ok(serde_json::to_value(settings)?)
            }
            Self::Theme => {
                normalize_keys(&mut value)?;
                if let Some(custom) = value.get_mut("custom").filter(|v| !v.is_null()) {
                    normalize_keys(custom)?;
                }
                let theme: Theme = serde_json::from_value(value)?;
                Ok(serde_json::to_value(theme)?)
            }
            Self::Productivity => {
                let state: Productivity = serde_json::from_value(value)?;
                // Swift converts timer values to UInt64 and dates to Foundation dates.
                if !seconds(state.focus_remaining_seconds)
                    || !seconds(state.focus_total_seconds)
                    || !state.focus_ends_at.is_none_or(seconds)
                    || !state
                        .tasks
                        .iter()
                        .all(|task| task.due_at.is_none_or(valid_date))
                {
                    return Err(Error::Invalid);
                }
                Ok(serde_json::to_value(state)?)
            }
            Self::Clipboard => {
                let shelf: Shelf = serde_json::from_value(value)?;
                if shelf.items.len() > 100 {
                    return Err(Error::Invalid);
                }
                Ok(serde_json::to_value(shelf)?)
            }
        }
    }
}

fn valid_date(value: f64) -> bool {
    (-62_135_596_800.0..253_402_300_800.0).contains(&value)
}
fn seconds(value: f64) -> bool {
    value >= 0.0 && valid_date(value)
}

// Only object field names differ in older Windows settings, themes and lyrics.
// Never change user-defined map keys or the contents of strings.
fn normalize_keys(value: &mut Value) -> Result<(), Error> {
    let object = value.as_object_mut().ok_or(Error::Invalid)?;
    for (mut key, value) in std::mem::take(object) {
        if let Some(initial) = key.get_mut(..1) {
            initial.make_ascii_lowercase();
        }
        if object.insert(key, value).is_some() {
            return Err(Error::Invalid);
        }
    }
    Ok(())
}

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
struct Placement {
    display: String,
    floating: bool,
    x: f64,
    y: f64,
}

#[derive(Serialize, Deserialize)]
#[serde(default, rename_all = "camelCase", deny_unknown_fields)]
struct Settings {
    dock: String,
    scale: f64,
    frame_rate_limit: i32,
    notch: bool,
    minimal_notch: bool,
    placement: Option<Placement>,
    reduce_motion: String,
    mascot: String,
    language: String,
    onboarding_completed: bool,
    notification_enabled: bool,
    notification_preview: String,
    notification_dnd: bool,
    weather_city: String,
    calendar_enabled: bool,
    water_reminders_enabled: bool,
    stand_reminders_enabled: bool,
    module_order: Option<Vec<String>>,
    module_enabled: Option<Vec<String>>,
    mail_host: String,
    mail_port: u16,
    mail_username: String,
    mail_mailbox: String,
}

impl Default for Settings {
    fn default() -> Self {
        Self {
            dock: "top".into(),
            scale: 1.0,
            frame_rate_limit: 60,
            notch: false,
            minimal_notch: false,
            placement: None,
            reduce_motion: "automatic".into(),
            mascot: "adaptive".into(),
            language: "system".into(),
            onboarding_completed: false,
            notification_enabled: false,
            notification_preview: "full".into(),
            notification_dnd: false,
            weather_city: "上海".into(),
            calendar_enabled: false,
            water_reminders_enabled: false,
            stand_reminders_enabled: false,
            module_order: None,
            module_enabled: None,
            mail_host: String::new(),
            mail_port: 993,
            mail_username: String::new(),
            mail_mailbox: "INBOX".into(),
        }
    }
}

#[derive(Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
struct Theme {
    selected: String,
    custom: Option<CustomTheme>,
}

#[derive(Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
struct CustomTheme {
    name: String,
    colors: BTreeMap<String, String>,
}

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
struct Productivity {
    tasks: Vec<Task>,
    focus_phase: String,
    focus_paused_from: Option<String>,
    focus_remaining_seconds: f64,
    focus_total_seconds: f64,
    focus_ends_at: Option<f64>,
    water_enabled: bool,
    stand_enabled: bool,
    last_water_at: f64,
    last_stand_at: f64,
}

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
struct Task {
    id: String,
    title: String,
    due_at: Option<f64>,
    completed: bool,
    reminded: bool,
}

#[derive(Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
struct Shelf {
    items: Vec<Item>,
}

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
struct Item {
    id: String,
    text: String,
    pinned: bool,
    created_at: f64,
}

#[derive(Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub(crate) struct Lyrics {
    pub fetched_at: f64,
    source: String,
    synced_lyrics: Option<String>,
    plain_lyrics: Option<String>,
}

impl Lyrics {
    pub fn parse(mut value: Value) -> Result<Self, Error> {
        normalize_keys(&mut value)?;
        let entry: Self = serde_json::from_value(value)?;
        if !seconds(entry.fetched_at) {
            return Err(Error::Invalid);
        }
        Ok(entry)
    }
}

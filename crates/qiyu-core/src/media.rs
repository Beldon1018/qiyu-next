use serde::{Deserialize, Serialize};

use crate::localization::Locale;
use crate::module_preferences::ModulePreferences;
use crate::placement::Dock;
use crate::scene::{Align, Element, ElementKind, IslandMode, IslandModule, Rect, Scene};
use crate::{tokens::*, ui};

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum PlaybackState {
    #[default]
    Stopped,
    Playing,
    Paused,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct MediaSession {
    pub id: String,
    pub source: String,
    pub title: String,
    pub artist: String,
    #[serde(default)]
    pub album: String,
    #[serde(default)]
    pub duration_ms: f64,
    #[serde(default)]
    pub position_ms: f64,
    #[serde(default)]
    pub state: PlaybackState,
    #[serde(default)]
    pub can_previous: bool,
    #[serde(default)]
    pub can_next: bool,
    #[serde(default)]
    pub artwork_ref: Option<String>,
    #[serde(default)]
    pub lyric_line: Option<String>,
    #[serde(default)]
    pub system_volume: Option<f64>,
    #[serde(default, deserialize_with = "deserialize_false_on_null")]
    pub system_muted: bool,
}

impl Default for MediaSession {
    fn default() -> Self {
        Self {
            id: "none".into(),
            source: String::new(),
            title: String::new(),
            artist: String::new(),
            album: String::new(),
            duration_ms: 0.0,
            position_ms: 0.0,
            state: PlaybackState::Stopped,
            can_previous: false,
            can_next: false,
            artwork_ref: None,
            lyric_line: None,
            system_volume: None,
            system_muted: false,
        }
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum MediaCommand {
    Play,
    Pause,
    TogglePlayPause,
    Previous,
    Next,
    Seek,
}

pub fn media_scene_for_dock(dock: Dock, locale: Locale, session: &MediaSession) -> Scene {
    media_scene_for_dock_configured(dock, locale, session, &ModulePreferences::default())
}

pub fn media_scene_for_dock_configured(
    dock: Dock,
    locale: Locale,
    session: &MediaSession,
    preferences: &ModulePreferences,
) -> Scene {
    if !preferences.is_enabled(IslandModule::Music) {
        return crate::scene_for_dock_module_configured_localized(
            IslandMode::Expanded,
            dock,
            IslandModule::Music,
            false,
            locale,
            preferences,
        );
    }
    let mut scene = crate::layout::deck(dock, IslandModule::Music, locale, preferences);
    scene
        .elements
        .extend(player(dock, locale, session).elements);
    scene
}

/// A grooved record keeps the empty state and missing artwork independent of player data.
fn record(e: &mut Vec<Element>, cx: f32, cy: f32, d: f32) {
    e.push(Element::circle(
        "record",
        "surface.raised",
        cx - d / 2.,
        cy - d / 2.,
        d,
    ));
    for index in 0..7 {
        let r = d / 2. - 4. - index as f32 * 4.;
        e.push(
            ui::ring(
                &format!("groove-{index}"),
                "text.secondary",
                cx - r,
                cy - r,
                2. * r,
                1.,
            )
            .with_opacity(0.16),
        );
    }
    e.push(Element::circle(
        "record-center",
        "accent",
        cx - 19.,
        cy - 19.,
        38.,
    ));
    e.push(Element::circle(
        "record-spindle",
        "surface",
        cx - 4.,
        cy - 4.,
        8.,
    ));
}

pub(crate) fn player(dock: Dock, locale: Locale, session: &MediaSession) -> Scene {
    let card = ui::main_card(dock);
    let (x, y) = (card.x, card.y);
    let cx = card.center_x();
    let w = card.width - 44.;
    let mut e = vec![ui::panel("main-card", card)];
    if session.title.trim().is_empty() {
        // Short, tapered sound waves frame the idle record without implying playback.
        let heights = [3., 7., 5., 13., 19., 10., 6., 17., 31., 22., 11., 19., 8.];
        for (i, h) in heights.into_iter().enumerate() {
            let offset = 144. - i as f32 * 6.;
            for (side, sign) in [("l", -1.), ("r", 1.)] {
                e.push(
                    Element::rect(
                        &format!("wave-{side}-{i}"),
                        "accent",
                        cx + sign * offset - 1.5,
                        y + 98. - h / 2.,
                        3.,
                        h,
                        1.5,
                    )
                    .with_opacity(0.18 + 0.045 * i as f32),
                );
            }
        }
        record(&mut e, cx, y + 98., 112.);
        e.push(
            Element::text(
                "main-title",
                "text.primary",
                x + 16.,
                y + 177.,
                card.width - 32.,
                30.,
                localized(locale, "No media playing"),
                21.,
                Align::Center,
            )
            .semibold(),
        );
        e.push(Element::text(
            "music-empty",
            "text.secondary",
            x + 12.,
            y + 217.,
            card.width - 24.,
            30.,
            if locale == Locale::ZhCn {
                "在音乐应用里播放一首歌，就能在这里控制"
            } else {
                "Start a song in your music app to control it here."
            },
            13.,
            Align::Center,
        ));
        return ui::layer(e);
    }
    let playing = session.state == PlaybackState::Playing;
    record(&mut e, x + 81., y + 76., 112.);
    if let Some(reference) = session.artwork_ref.as_deref() {
        e.push(Element::image(
            "media-artwork",
            reference,
            x + 22.,
            y + 17.,
            118.,
            118.,
            19.,
        ));
    }
    let info = x + 161.;
    let text_width = card.width - 183.;
    if playing {
        ui::bars(&mut e, "music-level", "accent", info, y + 34.);
    } else {
        for i in 0..2 {
            e.push(Element::rect(
                &format!("paused-{i}"),
                "accent",
                info + i as f32 * 6.,
                y + 28.,
                3.,
                12.,
                1.5,
            ));
        }
    }
    let offset = if playing { 29. } else { 17. };
    let source = if session.source.trim().is_empty() {
        crate::localized_text(locale, if playing { "playing" } else { "paused" })
    } else {
        &session.source
    };
    e.push(
        ui::label(
            "media-source",
            "accent",
            info + offset,
            y + 26.,
            text_width - offset,
            source,
            CAPTION_SIZE,
        )
        .semibold(),
    );
    e.push(
        ui::label(
            "main-title",
            "text.primary",
            info,
            y + 49.,
            text_width,
            &session.title,
            23.,
        )
        .semibold(),
    );
    e.push(ui::label(
        "main-artist",
        "text.primary",
        info,
        y + 83.,
        text_width,
        &session.artist,
        15.,
    ));
    if session.album != session.source {
        e.push(ui::label(
            "media-album",
            "text.secondary",
            info,
            y + 107.,
            text_width,
            &session.album,
            13.,
        ));
    }
    if let Some(line) = session
        .lyric_line
        .as_deref()
        .filter(|s| !s.trim().is_empty())
    {
        e.push(Element::text(
            "media-lyric",
            "text.primary",
            x + 20.,
            y + 153.,
            card.width - 40.,
            22.,
            line,
            14.,
            Align::Center,
        ));
    }
    let duration = session.duration_ms.max(0.);
    let position = if duration > 0. {
        session.position_ms.clamp(0., duration)
    } else {
        session.position_ms.max(0.)
    };
    let fill = if duration > 0. {
        (position / duration) as f32 * w
    } else {
        0.
    };
    e.push(Element::rect(
        "media-progress-track",
        "rim",
        x + 22.,
        y + 187.,
        w,
        5.,
        2.5,
    ));
    e.push(Element::rect(
        "media-progress",
        "accent",
        x + 22.,
        y + 187.,
        fill,
        5.,
        2.5,
    ));
    if duration > 0. {
        e.push(Element::circle(
            "media-thumb",
            "accent",
            x + 17. + fill,
            y + 184.5,
            10.,
        ));
    }
    e.push(ui::label(
        "media-time",
        "text.secondary",
        x + 22.,
        y + 200.,
        158.,
        &format!("{} / {}", format_time(position), format_time(duration)),
        CAPTION_SIZE,
    ));
    if let Some(volume) = session.system_volume {
        let sx = x + card.width - 83.;
        e.push(
            Element::rect("media-volume", "rim", sx - 6., y + 198., 71., 28., 14.).with_opacity(0.),
        );
        e.push(Element::path(
            "speaker",
            "text.secondary",
            sx,
            y + 201.,
            vec![
                [1., 5.],
                [5., 5.],
                [10., 1.],
                [10., 15.],
                [5., 11.],
                [1., 11.],
            ],
            0.,
            true,
        ));
        let label = if session.system_muted {
            e.push(ui::line(
                "mute-mark",
                "text.secondary",
                sx,
                y + 201.,
                &[[1., 1.], [16., 16.]],
            ));
            localized(locale, "Muted").to_string()
        } else {
            e.push(ui::line(
                "sound-mark",
                "text.secondary",
                sx,
                y + 201.,
                &[[13., 4.], [15., 7.], [15., 9.], [13., 12.]],
            ));
            format!("{:.0}%", volume.clamp(0., 1.) * 100.)
        };
        e.push(Element::text(
            "media-volume-label",
            "text.secondary",
            sx + 19.,
            y + 200.,
            42.,
            20.,
            &label,
            CAPTION_SIZE,
            Align::Right,
        ));
    }
    let cy = y + 247.;
    e.push(Element::circle(
        "media-toggle",
        "text.primary",
        cx - 26.,
        cy - 26.,
        52.,
    ));
    ui::playback_icon(&mut e, "media-toggle-icon", "surface", cx, cy, playing);
    for (id, sign, enabled) in [
        ("media-previous", -1., session.can_previous),
        ("media-next", 1., session.can_next),
    ] {
        let mx = cx + sign * 80.;
        if enabled {
            e.push(Element::rect(id, "rim", mx - 21., cy - 21., 42., 42., 21.).with_opacity(0.));
        }
        let opacity = if enabled { 1. } else { 0.24 };
        e.push(
            Element::path(
                &format!("{id}-icon"),
                "text.primary",
                mx,
                cy,
                vec![
                    [-8. * sign, -8.],
                    [-6. * sign, -8.],
                    [5. * sign, 0.],
                    [-6. * sign, 8.],
                    [-8. * sign, 8.],
                ],
                0.,
                true,
            )
            .with_opacity(opacity),
        );
        e.push(
            Element::rect(
                &format!("{id}-bar"),
                "text.primary",
                mx + sign * 7. - 1.5,
                cy - 8.,
                3.,
                16.,
                1.5,
            )
            .with_opacity(opacity),
        );
    }
    ui::layer(e)
}

pub fn media_scene_for_dock_json(
    dock: Dock,
    locale: Locale,
    session_json: &str,
) -> Result<Scene, serde_json::Error> {
    let session = serde_json::from_str(session_json)?;
    Ok(media_scene_for_dock(dock, locale, &session))
}

pub fn media_scene_for_dock_configured_json(
    dock: Dock,
    locale: Locale,
    session_json: &str,
    preferences_json: &str,
) -> Result<Scene, serde_json::Error> {
    let session = serde_json::from_str(session_json)?;
    let preferences = serde_json::from_str(preferences_json)?;
    Ok(media_scene_for_dock_configured(
        dock,
        locale,
        &session,
        &preferences,
    ))
}

pub fn scene_control_frame(scene: &Scene, id: &str) -> Option<Rect> {
    scene
        .elements
        .iter()
        .find(|element| element.id == id && element.kind != ElementKind::Text)
        .map(|element| {
            Rect::new(
                element.x,
                element.y,
                element.width.max(24.0),
                element.height.max(24.0),
            )
        })
}

fn format_time(milliseconds: f64) -> String {
    let total_seconds = (milliseconds.max(0.0) / 1000.0).round() as u64;
    format!("{}:{:02}", total_seconds / 60, total_seconds % 60)
}

fn deserialize_false_on_null<'de, D>(deserializer: D) -> Result<bool, D::Error>
where
    D: serde::Deserializer<'de>,
{
    Ok(Option::<bool>::deserialize(deserializer)?.unwrap_or(false))
}

fn localized(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::ZhCn, "No media playing") => "暂无播放",
        (_, "No media playing") => "No media playing",
        (Locale::ZhCn, "System Now Playing") => "系统正在播放",
        (_, "System Now Playing") => "System Now Playing",
        (Locale::ZhCn, "Muted") => "静音",
        (_, "Muted") => "Muted",
        _ => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn session() -> MediaSession {
        MediaSession {
            id: "system".into(),
            source: "汽水音乐".into(),
            title: "Test Track".into(),
            artist: "Artist".into(),
            album: "Album".into(),
            duration_ms: 180_000.0,
            position_ms: 45_000.0,
            state: PlaybackState::Playing,
            can_previous: true,
            can_next: true,
            artwork_ref: Some("media-artwork-v1".into()),
            lyric_line: Some("A shared signal in the night".into()),
            system_volume: Some(0.62),
            system_muted: false,
        }
    }

    #[test]
    fn dynamic_media_scene_uses_real_metadata() {
        let scene = media_scene_for_dock(Dock::Top, Locale::En, &session());
        let title = scene
            .elements
            .iter()
            .find(|e| e.id == "main-title")
            .unwrap();
        let time = scene
            .elements
            .iter()
            .find(|e| e.id == "media-time")
            .unwrap();
        assert_eq!(title.text.as_deref(), Some("Test Track"));
        assert_eq!(time.text.as_deref(), Some("0:45 / 3:00"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.id == "media-toggle-icon-right"));
        assert!(scene.elements.iter().any(|e| e.id == "media-artwork"));
        let lyric = scene
            .elements
            .iter()
            .find(|e| e.id == "media-lyric")
            .unwrap();
        assert_eq!(lyric.text.as_deref(), Some("A shared signal in the night"));
        assert!(scene.elements.iter().any(|e| e.id == "media-volume"));
    }

    #[test]
    fn empty_session_has_localized_empty_state() {
        let scene = media_scene_for_dock(Dock::Top, Locale::ZhCn, &MediaSession::default());
        let title = scene
            .elements
            .iter()
            .find(|e| e.id == "main-title")
            .unwrap();
        assert_eq!(title.text.as_deref(), Some("暂无播放"));
    }

    #[test]
    fn control_frames_are_hit_testable() {
        let scene = media_scene_for_dock(Dock::Top, Locale::En, &session());
        assert!(scene_control_frame(&scene, "media-toggle").is_some());
        assert!(scene_control_frame(&scene, "media-previous").is_some());
        assert!(scene_control_frame(&scene, "media-next").is_some());
        assert!(scene_control_frame(&scene, "media-volume").is_some());
        let seek = scene_control_frame(&scene, "media-progress-track").unwrap();
        assert!(seek.width > 300.0);
        assert!(seek.height >= 24.0);
    }

    #[test]
    fn paused_session_draws_play_control_and_clamps_progress() {
        let mut paused = session();
        paused.state = PlaybackState::Paused;
        paused.position_ms = paused.duration_ms + 10_000.0;
        let scene = media_scene_for_dock(Dock::Top, Locale::En, &paused);
        assert!(scene.elements.iter().any(|e| e.id == "media-toggle"));
        assert!(!scene
            .elements
            .iter()
            .any(|e| e.id == "media-toggle-icon-right"));
        let progress = scene
            .elements
            .iter()
            .find(|e| e.id == "media-progress")
            .unwrap();
        let track = scene
            .elements
            .iter()
            .find(|e| e.id == "media-progress-track")
            .unwrap();
        assert!((progress.width - track.width).abs() < 0.01);
        let time = scene
            .elements
            .iter()
            .find(|e| e.id == "media-time")
            .unwrap();
        assert_eq!(time.text.as_deref(), Some("3:00 / 3:00"));
    }

    #[test]
    fn null_system_muted_is_treated_as_false() {
        let decoded: MediaSession = serde_json::from_str(
            r#"{"id":"x","source":"S","title":"T","artist":"A","systemMuted":null}"#,
        )
        .unwrap();
        assert!(!decoded.system_muted);
    }
}

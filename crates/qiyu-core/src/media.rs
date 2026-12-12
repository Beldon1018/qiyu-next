use serde::{Deserialize, Serialize};

use crate::layout::scene_for_dock_module_localized;
use crate::localization::Locale;
use crate::placement::Dock;
use crate::scene::{Align, Element, ElementKind, IslandMode, IslandModule, Rect, Scene};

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
    let primary_active = session.state == PlaybackState::Playing;
    let mut scene = scene_for_dock_module_localized(
        IslandMode::Expanded,
        dock,
        IslandModule::Music,
        primary_active,
        locale,
    );
    scene.elements.retain(|element| {
        !matches!(
            element.id.as_str(),
            "main-title"
                | "main-artist"
                | "main-play"
                | "main-pause-left"
                | "main-pause-right"
                | "music-state"
                | "music-progress-track"
                | "music-progress"
                | "music-time"
        )
    });

    let Some(card) = scene
        .elements
        .iter()
        .find(|element| element.id == "main-card")
        .map(|element| Rect::new(element.x, element.y, element.width, element.height))
    else {
        return scene;
    };
    let has_session = !session.title.trim().is_empty();
    let title = if has_session {
        session.title.as_str()
    } else {
        localized(locale, "No media playing")
    };
    let artist = if has_session {
        session.artist.as_str()
    } else {
        localized(locale, "System Now Playing")
    };
    let album = session.album.as_str();

    scene.elements.push(Element::rect(
        "media-artwork-frame",
        "surface",
        card.x + 24.0,
        card.y + 78.0,
        112.0,
        112.0,
        16.0,
    ));
    scene.elements.push(Element::text(
        "media-artwork-placeholder",
        "text.secondary",
        card.x + 24.0,
        card.y + 116.0,
        112.0,
        34.0,
        "♪",
        20.0,
        Align::Center,
    ));
    if let Some(artwork_ref) = &session.artwork_ref {
        scene.elements.push(Element::image(
            "media-artwork",
            artwork_ref,
            card.x + 24.0,
            card.y + 78.0,
            112.0,
            112.0,
            16.0,
        ));
    }
    scene.elements.push(Element::text(
        "main-title",
        "text.primary",
        card.x + 154.0,
        card.y + 76.0,
        card.width - 178.0,
        26.0,
        title,
        18.0,
        Align::Left,
    ));
    scene.elements.push(Element::text(
        "main-artist",
        "text.secondary",
        card.x + 154.0,
        card.y + 108.0,
        card.width - 178.0,
        20.0,
        artist,
        12.0,
        Align::Left,
    ));
    if !album.trim().is_empty() && album != session.source {
        scene.elements.push(Element::text(
            "media-album",
            "text.secondary",
            card.x + 154.0,
            card.y + 132.0,
            card.width - 178.0,
            18.0,
            album,
            10.0,
            Align::Left,
        ));
    }
    scene.elements.push(Element::text(
        "media-source",
        "accent",
        card.x + 154.0,
        card.y + 158.0,
        card.width - 178.0,
        18.0,
        session.source.as_str(),
        10.0,
        Align::Left,
    ));

    let position_ms = if session.duration_ms > 0.0 {
        session.position_ms.clamp(0.0, session.duration_ms)
    } else {
        session.position_ms.max(0.0)
    };
    let ratio = if session.duration_ms > 0.0 {
        (position_ms / session.duration_ms).clamp(0.0, 1.0)
    } else {
        0.0
    };
    scene.elements.push(Element::line(
        "media-progress-track",
        "rim",
        card.x + 24.0,
        card.y + 215.0,
        card.width - 48.0,
        3.0,
        3.0,
    ));
    scene.elements.push(Element::line(
        "media-progress",
        "accent",
        card.x + 24.0,
        card.y + 215.0,
        (card.width - 48.0) * ratio as f32,
        3.0,
        3.0,
    ));
    scene.elements.push(Element::text(
        "media-time",
        "text.secondary",
        card.x + 24.0,
        card.y + 225.0,
        card.width - 48.0,
        18.0,
        &format!(
            "{} / {}",
            format_time(position_ms),
            format_time(session.duration_ms)
        ),
        10.0,
        Align::Left,
    ));

    let center_x = card.x + card.width / 2.0;
    if session.can_previous {
        scene.elements.push(Element::path(
            "media-previous",
            "text.secondary",
            center_x - 54.0,
            card.y + 255.0,
            vec![[7.0, 0.0], [7.0, 12.0], [0.0, 6.0], [7.0, 6.0]],
            0.0,
            true,
        ));
    }
    if session.state == PlaybackState::Playing {
        scene.elements.push(Element::path(
            "media-toggle",
            "accent",
            center_x - 5.0,
            card.y + 249.0,
            vec![[0.0, 0.0], [4.0, 0.0], [4.0, 18.0], [0.0, 18.0]],
            0.0,
            true,
        ));
        scene.elements.push(Element::path(
            "media-toggle-right",
            "accent",
            center_x + 5.0,
            card.y + 249.0,
            vec![[0.0, 0.0], [4.0, 0.0], [4.0, 18.0], [0.0, 18.0]],
            0.0,
            true,
        ));
    } else {
        scene.elements.push(Element::path(
            "media-toggle",
            "accent",
            center_x - 5.0,
            card.y + 248.0,
            vec![[0.0, 0.0], [0.0, 20.0], [15.0, 10.0]],
            0.0,
            true,
        ));
    }
    if session.can_next {
        scene.elements.push(Element::path(
            "media-next",
            "text.secondary",
            center_x + 42.0,
            card.y + 255.0,
            vec![[0.0, 0.0], [0.0, 12.0], [7.0, 6.0], [0.0, 6.0]],
            0.0,
            true,
        ));
    }
    scene
}

pub fn media_scene_for_dock_json(
    dock: Dock,
    locale: Locale,
    session_json: &str,
) -> Result<Scene, serde_json::Error> {
    let session = serde_json::from_str(session_json)?;
    Ok(media_scene_for_dock(dock, locale, &session))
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

fn localized(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::ZhCn, "No media playing") => "暂无播放",
        (_, "No media playing") => "No media playing",
        (Locale::ZhCn, "System Now Playing") => "系统正在播放",
        (_, "System Now Playing") => "System Now Playing",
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
        assert!(scene.elements.iter().any(|e| e.id == "media-toggle-right"));
        assert!(scene.elements.iter().any(|e| e.id == "media-artwork"));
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
        assert!(!scene.elements.iter().any(|e| e.id == "media-toggle-right"));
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
}

use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::localization::Locale;
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct TelemetrySnapshot {
    #[serde(default)]
    pub cpu_percent: Option<f64>,
    #[serde(default)]
    pub gpu_percent: Option<f64>,
    #[serde(default)]
    pub memory_used_bytes: u64,
    #[serde(default)]
    pub memory_total_bytes: u64,
    #[serde(default)]
    pub network_rx_bps: f64,
    #[serde(default)]
    pub network_tx_bps: f64,
    #[serde(default)]
    pub temperature_c: Option<f64>,
    #[serde(default)]
    pub date_label: String,
    #[serde(default)]
    pub lunar_label: String,
    #[serde(default)]
    pub solar_term: String,
}

pub fn telemetry_scene_for_dock(dock: Dock, locale: Locale, snapshot: &TelemetrySnapshot) -> Scene {
    let island = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Expanded,
    )
    .island;
    let panel = Rect::new(island.x + 566.0, island.y + 104.0, 130.0, 304.0);
    let mut elements = vec![
        Element::rect(
            "telemetry-panel",
            "surface.raised",
            panel.x,
            panel.y,
            panel.width,
            panel.height,
            18.0,
        )
        .with_shadow(),
        Element::text(
            "telemetry-title",
            "text.secondary",
            panel.x + 16.0,
            panel.y + 20.0,
            98.0,
            18.0,
            localized(locale, "Live"),
            10.0,
            Align::Left,
        ),
    ];
    let rows = [
        (
            "CPU",
            percent(snapshot.cpu_percent),
            snapshot.cpu_percent.map(|value| value / 100.0),
        ),
        (
            "GPU",
            percent(snapshot.gpu_percent),
            snapshot.gpu_percent.map(|value| value / 100.0),
        ),
        (
            "MEM",
            memory(snapshot.memory_used_bytes, snapshot.memory_total_bytes),
            if snapshot.memory_total_bytes > 0 {
                Some(snapshot.memory_used_bytes as f64 / snapshot.memory_total_bytes as f64)
            } else {
                None
            },
        ),
        (
            "NET",
            network(snapshot.network_rx_bps, snapshot.network_tx_bps),
            None,
        ),
        ("TEMP", temperature(snapshot.temperature_c), None),
    ];
    for (index, (label, value, progress)) in rows.iter().enumerate() {
        let row_y = panel.y + 48.0 + index as f32 * 47.0;
        elements.push(Element::text(
            &format!("telemetry-label-{index}"),
            "text.secondary",
            panel.x + 16.0,
            row_y,
            42.0,
            15.0,
            label,
            9.0,
            Align::Left,
        ));
        elements.push(Element::text(
            &format!("telemetry-value-{index}"),
            "text.primary",
            panel.x + 50.0,
            row_y,
            64.0,
            15.0,
            value,
            9.0,
            Align::Right,
        ));
        if let Some(progress) = progress {
            let fill = progress.clamp(0.0, 1.0) as f32;
            elements.push(Element::line(
                &format!("telemetry-track-{index}"),
                "rim",
                panel.x + 16.0,
                row_y + 19.0,
                98.0,
                3.0,
                3.0,
            ));
            elements.push(Element::line(
                &format!("telemetry-fill-{index}"),
                progress_role(*progress),
                panel.x + 16.0,
                row_y + 19.0,
                98.0 * fill,
                3.0,
                3.0,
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

pub fn temporal_scene_for_dock(dock: Dock, _locale: Locale, snapshot: &TelemetrySnapshot) -> Scene {
    if snapshot.date_label.trim().is_empty()
        && snapshot.lunar_label.trim().is_empty()
        && snapshot.solar_term.trim().is_empty()
    {
        return Scene {
            width: CANVAS_WIDTH,
            height: CANVAS_HEIGHT,
            mode: IslandMode::Expanded,
            elements: Vec::new(),
        };
    }
    let island = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Expanded,
    )
    .island;
    let mut parts = Vec::new();
    if !snapshot.date_label.trim().is_empty() {
        parts.push(snapshot.date_label.clone());
    }
    if !snapshot.lunar_label.trim().is_empty() {
        parts.push(snapshot.lunar_label.clone());
    }
    if !snapshot.solar_term.trim().is_empty() {
        parts.push(snapshot.solar_term.clone());
    }
    let text = parts.join(" · ");
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        elements: vec![Element::text(
            "temporal-line",
            "text.secondary",
            island.x + 300.0,
            island.y + 52.0,
            390.0,
            18.0,
            &text,
            10.0,
            Align::Right,
        )],
    }
}

pub fn telemetry_scene_for_dock_json(
    dock: Dock,
    locale: Locale,
    snapshot_json: &str,
) -> Result<Scene, serde_json::Error> {
    let snapshot = serde_json::from_str(snapshot_json)?;
    Ok(telemetry_scene_for_dock(dock, locale, &snapshot))
}

pub fn temporal_scene_for_dock_json(
    dock: Dock,
    locale: Locale,
    snapshot_json: &str,
) -> Result<Scene, serde_json::Error> {
    let snapshot = serde_json::from_str(snapshot_json)?;
    Ok(temporal_scene_for_dock(dock, locale, &snapshot))
}

fn percent(value: Option<f64>) -> String {
    value
        .map(|value| format!("{:.0}%", value.clamp(0.0, 100.0)))
        .unwrap_or_else(|| "--".into())
}

fn memory(used: u64, total: u64) -> String {
    if total == 0 {
        return "--".into();
    }
    format!(
        "{:.1}G/{:.0}G",
        used as f64 / 1_073_741_824.0,
        total as f64 / 1_073_741_824.0
    )
}

fn network(rx: f64, tx: f64) -> String {
    format!("↓{} ↑{}", format_rate(rx), format_rate(tx))
}

fn temperature(value: Option<f64>) -> String {
    value
        .map(|value| format!("{:.0}°C", value))
        .unwrap_or_else(|| "--".into())
}

fn format_rate(bytes_per_second: f64) -> String {
    let value = bytes_per_second.max(0.0);
    if value >= 1_048_576.0 {
        format!("{:.1}M", value / 1_048_576.0)
    } else if value >= 1024.0 {
        format!("{:.0}K", value / 1024.0)
    } else {
        format!("{:.0}B", value)
    }
}

fn progress_role(progress: f64) -> &'static str {
    match progress {
        value if value >= 0.85 => "danger",
        value if value >= 0.65 => "warning",
        _ => "accent",
    }
}

fn localized(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::ZhCn, "Live") => "实时",
        (_, "Live") => "Live",
        _ => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn snapshot() -> TelemetrySnapshot {
        TelemetrySnapshot {
            cpu_percent: Some(18.0),
            gpu_percent: Some(42.0),
            memory_used_bytes: 8 * 1_073_741_824,
            memory_total_bytes: 16 * 1_073_741_824,
            network_rx_bps: 2_097_152.0,
            network_tx_bps: 1024.0,
            temperature_c: Some(52.0),
            date_label: "12月12日 周六".into(),
            lunar_label: "冬月初三".into(),
            solar_term: "冬至".into(),
        }
    }

    #[test]
    fn telemetry_renders_all_live_rows() {
        let scene = telemetry_scene_for_dock(Dock::Top, Locale::ZhCn, &snapshot());
        assert!(scene.elements.iter().any(|e| e.id == "telemetry-panel"));
        assert!(scene.elements.iter().any(|e| e.id == "telemetry-value-0"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("18%")));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("↓2.0M ↑1K")));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("52°C")));
    }

    #[test]
    fn temporal_line_combines_date_lunar_and_solar_term() {
        let scene = temporal_scene_for_dock(Dock::Bottom, Locale::ZhCn, &snapshot());
        let line = scene
            .elements
            .iter()
            .find(|element| element.id == "temporal-line")
            .unwrap();
        assert_eq!(
            line.text.as_deref(),
            Some("12月12日 周六 · 冬月初三 · 冬至")
        );
    }

    #[test]
    fn missing_values_are_rendered_as_placeholders() {
        let scene = telemetry_scene_for_dock(Dock::Left, Locale::En, &TelemetrySnapshot::default());
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("--")));
    }
}

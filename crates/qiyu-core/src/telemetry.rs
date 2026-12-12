use serde::{Deserialize, Serialize};

use crate::localization::Locale;
use crate::placement::Dock;
use crate::scene::{Align, Element, Scene};
use crate::{tokens::*, ui};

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
    let r = ui::status_card(dock);
    let (x, y, w) = (r.x + 18., r.y + 15., r.width - 36.);
    let mut e = vec![ui::panel("telemetry-panel", r)];
    for (i, (key, value, ratio)) in [
        (
            "CPU",
            percent(snapshot.cpu_percent),
            snapshot.cpu_percent.map(|v| v / 100.),
        ),
        (
            "GPU",
            percent(snapshot.gpu_percent),
            snapshot.gpu_percent.map(|v| v / 100.),
        ),
        (
            if locale == Locale::ZhCn {
                "内存"
            } else {
                "RAM"
            },
            memory(snapshot.memory_used_bytes, snapshot.memory_total_bytes),
            (snapshot.memory_total_bytes > 0)
                .then(|| snapshot.memory_used_bytes as f64 / snapshot.memory_total_bytes as f64),
        ),
    ]
    .into_iter()
    .enumerate()
    {
        let top = y + i as f32 * 37.;
        e.push(
            ui::label(
                &format!("telemetry-label-{i}"),
                "text.secondary",
                x,
                top,
                54.,
                key,
                CAPTION_SIZE,
            )
            .semibold(),
        );
        e.push(
            Element::text(
                &format!("telemetry-value-{i}"),
                "text.primary",
                x + 43.,
                top,
                w - 43.,
                18.,
                &value,
                CAPTION_SIZE,
                Align::Right,
            )
            .semibold(),
        );
        e.push(Element::rect(
            &format!("telemetry-track-{i}"),
            "rim",
            x,
            top + 21.,
            w,
            4.,
            2.,
        ));
        if let Some(progress) = ratio {
            e.push(Element::rect(
                &format!("telemetry-fill-{i}"),
                progress_role(progress),
                x,
                top + 21.,
                w * progress.clamp(0., 1.) as f32,
                4.,
                2.,
            ));
        }
    }
    for (i, (key, value)) in [
        (
            if locale == Locale::ZhCn {
                "网络"
            } else {
                "Net"
            },
            network(snapshot.network_rx_bps, snapshot.network_tx_bps),
        ),
        (
            if locale == Locale::ZhCn {
                "温度"
            } else {
                "Temp"
            },
            temperature(snapshot.temperature_c),
        ),
    ]
    .into_iter()
    .enumerate()
    {
        let top = y + 111. + i as f32 * 23.;
        e.push(ui::label(
            &format!("telemetry-label-{}", i + 3),
            "text.secondary",
            x,
            top,
            38.,
            key,
            CAPTION_SIZE,
        ));
        e.push(Element::text(
            &format!("telemetry-value-{}", i + 3),
            "text.primary",
            x + 39.,
            top,
            w - 39.,
            18.,
            &value,
            CAPTION_SIZE,
            Align::Right,
        ));
    }
    ui::layer(e)
}

pub fn temporal_scene_for_dock(dock: Dock, locale: Locale, snapshot: &TelemetrySnapshot) -> Scene {
    let r = ui::clock_card(dock);
    let mut e = vec![];
    let lunar = [&snapshot.lunar_label, &snapshot.solar_term]
        .into_iter()
        .map(|s| s.trim())
        .filter(|s| !s.is_empty())
        .collect::<Vec<_>>()
        .join(" · ");
    let fallback = if locale == Locale::ZhCn {
        "系统与设备"
    } else {
        "System & devices"
    };
    let title = if snapshot.date_label.is_empty() {
        fallback
    } else {
        &snapshot.date_label
    };
    e.push(
        ui::label(
            "temporal-line",
            "text.primary",
            r.x + 18.,
            r.y + if lunar.is_empty() { 26. } else { 14. },
            r.width - 95.,
            title,
            23.,
        )
        .semibold(),
    );
    if !lunar.is_empty() {
        e.push(ui::label(
            "temporal-lunar",
            "text.secondary",
            r.x + 18.,
            r.y + 49.,
            r.width - 95.,
            &lunar,
            14.,
        ));
    }
    ui::layer(e)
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
        assert_eq!(line.text.as_deref(), Some("12月12日 周六"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("冬月初三 · 冬至")));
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

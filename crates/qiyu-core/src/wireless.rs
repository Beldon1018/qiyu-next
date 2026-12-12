use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::localization::Locale;
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum WirelessKind {
    Headphones,
    Earbuds,
    Mouse,
    Keyboard,
    Speaker,
    #[default]
    Other,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct BatteryPart {
    pub id: String,
    pub label: String,
    #[serde(default)]
    pub level: Option<u8>,
    #[serde(default)]
    pub charging: bool,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct WirelessDevice {
    pub id: String,
    pub name: String,
    #[serde(default)]
    pub kind: WirelessKind,
    #[serde(default)]
    pub connected: bool,
    #[serde(default)]
    pub address: Option<String>,
    #[serde(default)]
    pub battery_parts: Vec<BatteryPart>,
}

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct WirelessSnapshot {
    #[serde(default)]
    pub devices: Vec<WirelessDevice>,
    #[serde(default)]
    pub bluetooth_available: bool,
}

pub fn wireless_scene_for_dock(dock: Dock, locale: Locale, snapshot: &WirelessSnapshot) -> Scene {
    let island = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Expanded,
    )
    .island;
    let panel = Rect::new(island.x + 566.0, island.y + 104.0, 130.0, 304.0);
    let mut elements = vec![
        Element::rect(
            "wireless-panel",
            "surface.raised",
            panel.x,
            panel.y,
            panel.width,
            panel.height,
            18.0,
        )
        .with_shadow(),
        Element::text(
            "wireless-title",
            "text.secondary",
            panel.x + 16.0,
            panel.y + 20.0,
            panel.width - 32.0,
            18.0,
            localized(locale, "Wireless"),
            10.0,
            Align::Left,
        ),
    ];

    let device = snapshot
        .devices
        .iter()
        .filter(|device| device.connected)
        .max_by(|left, right| battery_part_count(right).cmp(&battery_part_count(left)));

    let Some(device) = device else {
        elements.push(Element::text(
            "wireless-empty",
            "text.secondary",
            panel.x + 16.0,
            panel.y + 70.0,
            panel.width - 32.0,
            64.0,
            if snapshot.bluetooth_available {
                localized(locale, "No connected Bluetooth device")
            } else {
                localized(locale, "Bluetooth unavailable")
            },
            10.0,
            Align::Left,
        ));
        return Scene {
            width: CANVAS_WIDTH,
            height: CANVAS_HEIGHT,
            mode: IslandMode::Expanded,
            elements,
        };
    };

    elements.push(Element::text(
        "wireless-device-name",
        "text.primary",
        panel.x + 16.0,
        panel.y + 48.0,
        panel.width - 32.0,
        20.0,
        &device.name,
        11.0,
        Align::Left,
    ));
    elements.push(Element::text(
        "wireless-device-state",
        "success",
        panel.x + 16.0,
        panel.y + 68.0,
        panel.width - 32.0,
        16.0,
        localized(locale, "Connected"),
        9.0,
        Align::Left,
    ));

    let connected_count = snapshot
        .devices
        .iter()
        .filter(|candidate| candidate.connected)
        .count();
    if connected_count > 1 {
        elements.push(Element::text(
            "wireless-device-count",
            "text.secondary",
            panel.x + 70.0,
            panel.y + 68.0,
            40.0,
            16.0,
            &format!("+{}", connected_count - 1),
            9.0,
            Align::Right,
        ));
    }

    if device.battery_parts.is_empty() {
        elements.push(Element::text(
            "wireless-no-battery",
            "text.secondary",
            panel.x + 16.0,
            panel.y + 108.0,
            panel.width - 32.0,
            50.0,
            localized(locale, "Battery unavailable"),
            10.0,
            Align::Left,
        ));
        return Scene {
            width: CANVAS_WIDTH,
            height: CANVAS_HEIGHT,
            mode: IslandMode::Expanded,
            elements,
        };
    }

    for (index, part) in device.battery_parts.iter().take(3).enumerate() {
        let row_y = panel.y + 100.0 + index as f32 * 58.0;
        let label = battery_label(locale, part);
        elements.push(Element::text(
            &format!("wireless-battery-label-{index}"),
            "text.secondary",
            panel.x + 16.0,
            row_y,
            panel.width - 52.0,
            15.0,
            &label,
            9.0,
            Align::Left,
        ));
        let percent = part
            .level
            .map(|level| format!("{}%", level.min(100)))
            .unwrap_or_else(|| "--".into());
        elements.push(Element::text(
            &format!("wireless-battery-value-{index}"),
            battery_role(part.level),
            panel.x + 78.0,
            row_y,
            36.0,
            15.0,
            &percent,
            9.0,
            Align::Right,
        ));
        let fill = part.level.unwrap_or(0).min(100) as f32 / 100.0;
        elements.push(Element::line(
            &format!("wireless-battery-track-{index}"),
            "rim",
            panel.x + 16.0,
            row_y + 20.0,
            panel.width - 32.0,
            4.0,
            4.0,
        ));
        elements.push(Element::line(
            &format!("wireless-battery-fill-{index}"),
            battery_role(part.level),
            panel.x + 16.0,
            row_y + 20.0,
            (panel.width - 32.0) * fill,
            4.0,
            4.0,
        ));
    }

    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        elements,
    }
}

pub fn wireless_scene_for_dock_json(
    dock: Dock,
    locale: Locale,
    snapshot_json: &str,
) -> Result<Scene, serde_json::Error> {
    let snapshot = serde_json::from_str(snapshot_json)?;
    Ok(wireless_scene_for_dock(dock, locale, &snapshot))
}

fn battery_part_count(device: &WirelessDevice) -> usize {
    device.battery_parts.len()
}

fn battery_label(locale: Locale, part: &BatteryPart) -> String {
    let base = match part.id.to_ascii_lowercase().as_str() {
        "left" | "l" => localized(locale, "Left"),
        "right" | "r" => localized(locale, "Right"),
        "case" | "charging-case" => localized(locale, "Case"),
        "overall" => localized(locale, "Battery"),
        _ => part.label.as_str(),
    };
    if part.charging {
        format!("{base} +")
    } else {
        base.to_owned()
    }
}

fn battery_role(level: Option<u8>) -> &'static str {
    match level.unwrap_or(100) {
        0..=20 => "danger",
        21..=40 => "warning",
        _ => "success",
    }
}

fn localized(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::ZhCn, "Wireless") => "无线设备",
        (_, "Wireless") => "Wireless",
        (Locale::ZhCn, "Connected") => "已连接",
        (_, "Connected") => "Connected",
        (Locale::ZhCn, "No connected Bluetooth device") => "暂无已连接蓝牙设备",
        (_, "No connected Bluetooth device") => "No connected Bluetooth device",
        (Locale::ZhCn, "Bluetooth unavailable") => "蓝牙不可用",
        (_, "Bluetooth unavailable") => "Bluetooth unavailable",
        (Locale::ZhCn, "Battery unavailable") => "暂无电量信息",
        (_, "Battery unavailable") => "Battery unavailable",
        (Locale::ZhCn, "Left") => "左耳",
        (_, "Left") => "Left",
        (Locale::ZhCn, "Right") => "右耳",
        (_, "Right") => "Right",
        (Locale::ZhCn, "Case") => "充电盒",
        (_, "Case") => "Case",
        (Locale::ZhCn, "Battery") => "电量",
        (_, "Battery") => "Battery",
        _ => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn device(parts: Vec<BatteryPart>) -> WirelessSnapshot {
        WirelessSnapshot {
            devices: vec![WirelessDevice {
                id: "airpods".into(),
                name: "AirPods Pro".into(),
                kind: WirelessKind::Earbuds,
                connected: true,
                address: None,
                battery_parts: parts,
            }],
            bluetooth_available: true,
        }
    }

    #[test]
    fn airpods_render_three_dynamic_battery_parts() {
        let snapshot = device(vec![
            BatteryPart {
                id: "left".into(),
                label: "L".into(),
                level: Some(82),
                charging: false,
            },
            BatteryPart {
                id: "right".into(),
                label: "R".into(),
                level: Some(77),
                charging: false,
            },
            BatteryPart {
                id: "case".into(),
                label: "Case".into(),
                level: Some(61),
                charging: false,
            },
        ]);
        let scene = wireless_scene_for_dock(Dock::Top, Locale::ZhCn, &snapshot);
        assert!(scene
            .elements
            .iter()
            .any(|e| e.id == "wireless-battery-label-0"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.id == "wireless-battery-label-1"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.id == "wireless-battery-label-2"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("左耳")));
    }

    #[test]
    fn connected_device_without_case_does_not_invent_case() {
        let snapshot = device(vec![
            BatteryPart {
                id: "left".into(),
                label: "L".into(),
                level: Some(50),
                charging: false,
            },
            BatteryPart {
                id: "right".into(),
                label: "R".into(),
                level: Some(49),
                charging: false,
            },
        ]);
        let scene = wireless_scene_for_dock(Dock::Left, Locale::En, &snapshot);
        assert!(scene
            .elements
            .iter()
            .any(|e| e.id == "wireless-battery-label-1"));
        assert!(!scene
            .elements
            .iter()
            .any(|e| e.id == "wireless-battery-label-2"));
    }

    #[test]
    fn no_device_has_a_truthful_empty_state() {
        let scene = wireless_scene_for_dock(
            Dock::Top,
            Locale::En,
            &WirelessSnapshot {
                devices: Vec::new(),
                bluetooth_available: true,
            },
        );
        assert!(scene.elements.iter().any(|e| e.id == "wireless-empty"));
        assert!(!scene
            .elements
            .iter()
            .any(|e| e.id == "wireless-device-name"));
    }
}

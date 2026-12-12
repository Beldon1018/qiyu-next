use serde::{Deserialize, Serialize};

use crate::localization::Locale;
use crate::placement::Dock;
use crate::scene::{Align, Element, Scene};
use crate::{tokens::*, ui};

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
    let r = ui::device_card(dock);
    let (x, y, w) = (r.x + 17., r.y + 15., r.width - 34.);
    let mut e = vec![ui::panel("wireless-panel", r)];
    let connected = snapshot.devices.iter().filter(|d| d.connected);
    let count = connected.clone().count();
    let Some(device) = connected.max_by_key(|d| battery_part_count(d)) else {
        let cx = r.center_x();
        e.push(
            Element::circle("wireless-disc", "accent", cx - 24., y + 32., 48.).with_opacity(0.10),
        );
        e.push(ui::line(
            "wireless-symbol",
            "accent",
            cx - 6.,
            y + 45.,
            &[
                [0., 5.],
                [12., 16.],
                [6., 21.],
                [6., 0.],
                [12., 5.],
                [0., 16.],
            ],
        ));
        e.push(
            Element::text(
                "wireless-heading",
                "text.primary",
                x,
                y + 92.,
                w,
                22.,
                localized(locale, "Wireless"),
                15.,
                Align::Center,
            )
            .semibold(),
        );
        e.push(Element::text(
            "wireless-empty",
            "text.secondary",
            x,
            y + 118.,
            w,
            18.,
            localized(
                locale,
                if snapshot.bluetooth_available {
                    "No connected Bluetooth device"
                } else {
                    "Bluetooth unavailable"
                },
            ),
            CAPTION_SIZE,
            Align::Center,
        ));
        return ui::layer(e);
    };
    e.push(
        ui::label(
            "wireless-device-name",
            "text.primary",
            x,
            y,
            w,
            &device.name,
            15.,
        )
        .semibold(),
    );
    e.push(Element::circle("wireless-light", "success", x, y + 29., 6.));
    e.push(ui::label(
        "wireless-device-state",
        "success",
        x + 12.,
        y + 24.,
        w - 48.,
        localized(locale, "Connected"),
        CAPTION_SIZE,
    ));
    if count > 1 {
        e.push(Element::text(
            "wireless-device-count",
            "text.secondary",
            x + w - 42.,
            y + 24.,
            42.,
            16.,
            &format!("+{}", count - 1),
            CAPTION_SIZE,
            Align::Right,
        ));
    }
    if device.battery_parts.is_empty() {
        e.push(ui::label(
            "wireless-no-battery",
            "text.secondary",
            x,
            y + 82.,
            w,
            localized(locale, "Battery unavailable"),
            CAPTION_SIZE,
        ));
    }
    for (i, part) in device.battery_parts.iter().take(3).enumerate() {
        let top = y + 53. + i as f32 * 37.;
        let value = part
            .level
            .map(|v| format!("{}%", v.min(100)))
            .unwrap_or_else(|| "--".into());
        e.push(ui::label(
            &format!("wireless-battery-label-{i}"),
            "text.secondary",
            x,
            top,
            w - 46.,
            &battery_label(locale, part),
            CAPTION_SIZE,
        ));
        e.push(
            Element::text(
                &format!("wireless-battery-value-{i}"),
                "text.primary",
                x + w - 45.,
                top,
                45.,
                18.,
                &value,
                CAPTION_SIZE,
                Align::Right,
            )
            .semibold(),
        );
        e.push(Element::rect(
            &format!("wireless-battery-track-{i}"),
            "rim",
            x,
            top + 21.,
            w,
            4.,
            2.,
        ));
        if let Some(level) = part.level {
            e.push(Element::rect(
                &format!("wireless-battery-fill-{i}"),
                battery_role(part.level),
                x,
                top + 21.,
                w * level.min(100) as f32 / 100.,
                4.,
                2.,
            ));
        }
    }
    ui::layer(e)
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
        (_, "No connected Bluetooth device") => "No devices connected",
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

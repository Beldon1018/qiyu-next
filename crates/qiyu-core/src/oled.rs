use serde::{Deserialize, Serialize};

/// Logical-point displacement used to avoid a permanently fixed OLED position.
/// The pattern is deliberately small: the visual footprint stays stable to the
/// user while the rendered content walks across a 1-point perimeter.
#[derive(Clone, Copy, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct OledOffset {
    pub x: f32,
    pub y: f32,
}

pub const STEP_SECONDS: f64 = 180.0;

pub fn offset(seconds: f64) -> OledOffset {
    let step = (seconds.max(0.0) / STEP_SECONDS).floor() as i64 % 5;
    let (x, y) = match step {
        1 => (1.0, 1.0),
        2 => (-1.0, 1.0),
        3 => (-1.0, -1.0),
        4 => (1.0, -1.0),
        _ => (0.0, 0.0),
    };
    OledOffset { x, y }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn offset_is_deterministic_and_stays_within_one_point() {
        for seconds in [0.0, 179.9, 180.0, 360.0, 540.0, 720.0, 900.0, 10_000.0] {
            let value = offset(seconds);
            assert!(value.x.abs() <= 1.0);
            assert!(value.y.abs() <= 1.0);
            assert_eq!(value, offset(seconds + f64::EPSILON));
        }
    }

    #[test]
    fn every_step_has_a_distinct_position() {
        let values: Vec<_> = (0..5)
            .map(|step| offset(step as f64 * STEP_SECONDS))
            .collect();
        for (index, value) in values.iter().enumerate() {
            assert!(values[..index].iter().all(|other| other != value));
        }
    }
}

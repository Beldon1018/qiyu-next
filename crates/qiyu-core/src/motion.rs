use serde::{Deserialize, Serialize};

/// Shared easing identifiers used by both native shells and the C ABI.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum Easing {
    Linear,
    #[default]
    Standard,
    Emphasized,
    Spring,
}

impl Easing {
    pub const fn from_code(code: u32) -> Self {
        match code {
            0 => Self::Linear,
            2 => Self::Emphasized,
            3 => Self::Spring,
            _ => Self::Standard,
        }
    }

    pub const fn code(self) -> u32 {
        match self {
            Self::Linear => 0,
            Self::Standard => 1,
            Self::Emphasized => 2,
            Self::Spring => 3,
        }
    }
}

/// Samples one normalized transition value. Reduced motion always resolves to
/// the target without an intermediate frame.
pub fn value(
    start: f32,
    target: f32,
    elapsed_ms: f64,
    duration_ms: f64,
    easing: Easing,
    spring_stiffness: f32,
    reduce_motion: bool,
) -> f32 {
    if reduce_motion || duration_ms <= f64::EPSILON {
        return target;
    }
    let progress = (elapsed_ms / duration_ms).clamp(0.0, 1.0) as f32;
    let eased = sample(easing, progress, spring_stiffness);
    start + (target - start) * eased
}

/// Reversing or retargeting an in-flight transition keeps the current value and
/// scales the remaining duration so short corrections do not feel sluggish.
pub fn retarget_duration(
    base_duration_ms: f64,
    minimum_duration_ms: f64,
    current: f32,
    target: f32,
) -> f64 {
    let distance = (target - current).abs().clamp(0.0, 1.0) as f64;
    (base_duration_ms * distance).max(minimum_duration_ms)
}

pub fn sample(easing: Easing, progress: f32, spring_stiffness: f32) -> f32 {
    let t = progress.clamp(0.0, 1.0);
    let result = match easing {
        Easing::Linear => t,
        Easing::Standard => cubic_bezier(t, 0.4, 0.0, 0.2, 1.0),
        Easing::Emphasized => cubic_bezier(t, 0.2, 0.0, 0.0, 1.0),
        Easing::Spring => critically_damped_spring(t, spring_stiffness),
    };
    result.clamp(0.0, 1.0)
}

fn critically_damped_spring(t: f32, stiffness: f32) -> f32 {
    let k = stiffness.max(0.1);
    if t <= 0.0 {
        return 0.0;
    }
    let raw = 1.0 - (1.0 + k * t) * (-k * t).exp();
    let end = 1.0 - (1.0 + k) * (-k).exp();
    if end <= f32::EPSILON {
        t
    } else {
        (raw / end).clamp(0.0, 1.0)
    }
}

fn cubic_bezier(t: f32, x1: f32, y1: f32, x2: f32, y2: f32) -> f32 {
    let mut lower = 0.0;
    let mut upper = 1.0;
    let mut parameter = t;
    for _ in 0..12 {
        let x = bezier(parameter, x1, x2);
        if (x - t).abs() < 0.000_01 {
            return bezier(parameter, y1, y2);
        }
        if x < t {
            lower = parameter;
        } else {
            upper = parameter;
        }
        parameter = (lower + upper) / 2.0;
    }
    bezier(parameter, y1, y2)
}

fn bezier(t: f32, control_1: f32, control_2: f32) -> f32 {
    let inverse = 1.0 - t;
    3.0 * inverse * inverse * t * control_1 + 3.0 * inverse * t * t * control_2 + t * t * t
}

/// Cosmetic now-playing indicator, sampled against elapsed time, never frame count.
/// A phase offset per bar avoids the whole icon pulsing in lockstep.
pub fn music_bar_height(index: u32, seconds: f64) -> f32 {
    let i = (index % 5) as f64;
    let time = if seconds.is_finite() {
        seconds.rem_euclid(8.)
    } else {
        0.
    };
    let angle = time * std::f64::consts::TAU / 8.;
    let wave = (angle * 11. + i * 1.67).sin() * 0.65 + (angle * 7. - i * 1.21).sin() * 0.35;
    (10.5 + 7.5 * wave) as f32
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn now_playing_bars_are_continuous_and_bounded() {
        for index in 0..5 {
            let mut previous = music_bar_height(index, 0.);
            for frame in 1..=600 {
                let next = music_bar_height(index, frame as f64 / 60.);
                assert!((3.0..=18.0).contains(&next));
                assert!((previous - next).abs() < 1.1);
                previous = next;
            }
            assert_eq!(music_bar_height(index, 0.), music_bar_height(index, 8.));
        }
        assert_ne!(music_bar_height(0, 1.), music_bar_height(1, 1.));
    }

    #[test]
    fn every_easing_has_exact_endpoints_and_is_monotonic() {
        for easing in [
            Easing::Linear,
            Easing::Standard,
            Easing::Emphasized,
            Easing::Spring,
        ] {
            assert!((sample(easing, 0.0, 7.0) - 0.0).abs() < 0.000_01);
            assert!((sample(easing, 1.0, 7.0) - 1.0).abs() < 0.000_01);
            let mut previous = 0.0;
            for step in 1..=1000 {
                let current = sample(easing, step as f32 / 1000.0, 7.0);
                assert!(
                    current + 0.000_01 >= previous,
                    "{easing:?} regressed at {step}: {previous} -> {current}"
                );
                previous = current;
            }
        }
    }

    #[test]
    fn reduced_motion_resolves_immediately() {
        assert_eq!(value(0.2, 1.0, 0.0, 260.0, Easing::Spring, 7.0, true), 1.0);
    }

    #[test]
    fn interrupted_duration_scales_with_remaining_distance() {
        let full = retarget_duration(260.0, 72.0, 0.0, 1.0);
        let partial = retarget_duration(260.0, 72.0, 0.8, 0.0);
        let minimum = retarget_duration(260.0, 72.0, 0.99, 1.0);
        assert!((full - 260.0).abs() < 0.001);
        assert!((partial - 208.0).abs() < 0.001);
        assert!((minimum - 72.0).abs() < 0.001);
    }

    #[test]
    fn retarget_keeps_the_starting_value_continuous() {
        let interrupted_at = value(0.0, 1.0, 100.0, 260.0, Easing::Spring, 7.0, false);
        let continued = value(
            interrupted_at,
            0.0,
            0.0,
            retarget_duration(190.0, 72.0, interrupted_at, 0.0),
            Easing::Emphasized,
            7.0,
            false,
        );
        assert!((continued - interrupted_at).abs() < 0.000_01);
    }

    #[test]
    fn easing_codes_round_trip() {
        for easing in [
            Easing::Linear,
            Easing::Standard,
            Easing::Emphasized,
            Easing::Spring,
        ] {
            assert_eq!(Easing::from_code(easing.code()), easing);
        }
    }
}

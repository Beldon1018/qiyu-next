use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

const MASCOT_CENTER_X: f32 = crate::tokens::EXPANDED_WIDTH - crate::tokens::INSET - 37.;
const MASCOT_CENTER_Y: f32 = crate::tokens::CONTENT_TOP + 35.;

/// Product-facing mascot mood. Native shells choose the mood from interaction
/// state; the core owns every expression's geometry.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum MascotExpression {
    #[default]
    Idle,
    Happy,
    Curious,
    Sleepy,
    Alert,
    Focus,
}

impl MascotExpression {
    pub const ALL: [Self; 6] = [
        Self::Idle,
        Self::Happy,
        Self::Curious,
        Self::Sleepy,
        Self::Alert,
        Self::Focus,
    ];

    pub const fn from_code(code: u32) -> Self {
        match code {
            1 => Self::Happy,
            2 => Self::Curious,
            3 => Self::Sleepy,
            4 => Self::Alert,
            5 => Self::Focus,
            _ => Self::Idle,
        }
    }

    pub const fn code(self) -> u32 {
        match self {
            Self::Idle => 0,
            Self::Happy => 1,
            Self::Curious => 2,
            Self::Sleepy => 3,
            Self::Alert => 4,
            Self::Focus => 5,
        }
    }
}

/// Deterministic animated values shared by both native renderers.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct MascotPose {
    pub blink: f32,
    pub gaze_x: f32,
    pub gaze_y: f32,
    pub tilt_degrees: f32,
    pub bob: f32,
}

/// Returns a tiny mascot-only layer for the selected dock. Keeping this layer
/// separate means the shell can animate it without rebuilding the full HUD
/// scene every frame.
pub fn mascot_scene(dock: Dock, expression: MascotExpression, seconds: f64) -> Scene {
    let island = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Expanded,
    )
    .island;
    let center = [island.x + MASCOT_CENTER_X, island.y + MASCOT_CENTER_Y];
    let mut elements = mascot_elements(center, expression, seconds);
    for item in &mut elements {
        let scale = 0.76;
        item.x = center[0] + (item.x - center[0]) * scale;
        item.y = center[1] + (item.y - center[1]) * scale;
        item.width *= scale;
        item.height *= scale;
        item.radius *= scale;
        for point in &mut item.points {
            point[0] *= scale;
            point[1] *= scale;
        }
        if item.role == "text.primary" {
            item.role = "surface".into();
        }
    }
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        page_insets: None,
        activity: None,
        elements,
    }
}

pub fn mascot_pose_at(expression: MascotExpression, seconds: f64) -> MascotPose {
    let t = seconds.max(0.0) as f32;
    let blink = blink_at(t);
    let slow_sway = (t * 0.43).sin();
    let breath = (t * 1.35).sin();
    let gaze_x = 1.25 * (t * 0.62).sin();
    let gaze_y = 0.45 * (t * 0.33).sin();

    match expression {
        MascotExpression::Idle => MascotPose {
            blink,
            gaze_x,
            gaze_y,
            tilt_degrees: 1.8 * slow_sway,
            bob: 0.55 * breath,
        },
        MascotExpression::Happy => MascotPose {
            blink: blink * 0.15,
            gaze_x: 0.4 * gaze_x,
            gaze_y: -0.2,
            tilt_degrees: -3.2 + 1.2 * (t * 2.1).sin(),
            bob: -0.8 + 0.65 * (t * 4.0).abs().sin(),
        },
        MascotExpression::Curious => MascotPose {
            blink,
            gaze_x: 1.5 + 0.45 * (t * 0.7).sin(),
            gaze_y: -1.0,
            tilt_degrees: 7.0 + 0.9 * (t * 0.9).sin(),
            bob: 0.35 * breath,
        },
        MascotExpression::Sleepy => MascotPose {
            blink: 1.0,
            gaze_x: -0.7,
            gaze_y: 0.8,
            tilt_degrees: 5.2 + 1.0 * (t * 0.24).sin(),
            bob: 0.85 * (t * 0.55).sin(),
        },
        MascotExpression::Alert => MascotPose {
            blink: blink * 0.12,
            gaze_x: 0.25 * gaze_x,
            gaze_y: -0.6,
            tilt_degrees: 0.0,
            bob: 0.2 * (t * 3.4).sin(),
        },
        MascotExpression::Focus => MascotPose {
            blink: blink * 0.08,
            gaze_x: 0.18 * gaze_x,
            gaze_y: 0.35,
            tilt_degrees: 0.0,
            bob: 0.25 * breath,
        },
    }
}

fn mascot_elements(center: [f32; 2], expression: MascotExpression, seconds: f64) -> Vec<Element> {
    let pose = mascot_pose_at(expression, seconds);
    let group = Group {
        center,
        tilt: pose.tilt_degrees,
        bob: pose.bob,
    };

    let mut elements = vec![
        circle_at(
            "mascot-shadow",
            "warning",
            [center[0], center[1] + 22.0 + pose.bob * 0.25],
            [32.0, 5.0],
        )
        .with_opacity(0.12),
        path_at(
            "mascot-antenna-stem",
            "warning",
            &group,
            &[[0.0, -18.0], [0.0, -30.0]],
            1.2,
            false,
        ),
        circle_at(
            "mascot-antenna-tip",
            if expression == MascotExpression::Alert {
                "danger"
            } else {
                "accent"
            },
            group.point([0.0, -33.0]),
            [5.0, 5.0],
        ),
        path_at(
            "mascot-ear-left",
            "warning",
            &group,
            &[[-17.0, -19.0], [-13.0, -30.0], [-5.0, -19.0]],
            0.0,
            true,
        ),
        path_at(
            "mascot-ear-right",
            "warning",
            &group,
            &[[5.0, -19.0], [13.0, -30.0], [17.0, -19.0]],
            0.0,
            true,
        ),
        path_at(
            "mascot-ear-left-inner",
            "accent",
            &group,
            &[[-13.5, -20.5], [-11.8, -25.0], [-8.5, -20.5]],
            0.0,
            true,
        )
        .with_opacity(0.42),
        path_at(
            "mascot-ear-right-inner",
            "accent",
            &group,
            &[[8.5, -20.5], [11.8, -25.0], [13.5, -20.5]],
            0.0,
            true,
        )
        .with_opacity(0.42),
        circle_at(
            "mascot-head",
            "warning",
            group.point([0.0, 0.0]),
            [38.0, 38.0],
        ),
    ];

    elements.extend(eye_elements(&group, expression, &pose));
    elements.extend(cheek_elements(&group, expression));
    elements.push(mouth_element(&group, expression));

    if expression == MascotExpression::Sleepy {
        elements.push(
            Element::text(
                "mascot-sleep-z-small",
                "text.secondary",
                group.point([17.0, -31.0])[0],
                group.point([17.0, -31.0])[1],
                12.0,
                14.0,
                "z",
                8.0,
                Align::Center,
            )
            .with_opacity(0.72),
        );
        elements.push(
            Element::text(
                "mascot-sleep-z-large",
                "text.secondary",
                group.point([23.0, -40.0])[0],
                group.point([23.0, -40.0])[1],
                14.0,
                16.0,
                "Z",
                11.0,
                Align::Center,
            )
            .with_opacity(0.52),
        );
    }

    elements
}

fn eye_elements(group: &Group, expression: MascotExpression, pose: &MascotPose) -> Vec<Element> {
    let left = group.point([-7.0 + pose.gaze_x, -1.0 + pose.gaze_y]);
    let right = group.point([7.0 + pose.gaze_x, -1.0 + pose.gaze_y]);

    match expression {
        MascotExpression::Happy => vec![
            path_centered("mascot-eye-left", "text.primary", left, 1.55),
            path_centered("mascot-eye-right", "text.primary", right, 1.55),
        ],
        MascotExpression::Sleepy => vec![
            line_centered("mascot-eye-left", "text.primary", left, [5.4, 1.25]),
            line_centered("mascot-eye-right", "text.primary", right, [5.4, 1.25]),
        ],
        MascotExpression::Alert => vec![
            circle_at("mascot-eye-left", "text.primary", left, [5.6, 5.6]),
            circle_at("mascot-eye-right", "text.primary", right, [5.6, 5.6]),
            path_at(
                "mascot-brow-left",
                "text.primary",
                group,
                &[[-10.5, -7.5], [-4.0, -9.0]],
                1.2,
                false,
            )
            .with_opacity(0.75),
            path_at(
                "mascot-brow-right",
                "text.primary",
                group,
                &[[4.0, -9.0], [10.5, -7.5]],
                1.2,
                false,
            )
            .with_opacity(0.75),
        ],
        MascotExpression::Focus => vec![
            circle_at("mascot-eye-left", "text.primary", left, [5.8, 2.2]),
            circle_at("mascot-eye-right", "text.primary", right, [5.8, 2.2]),
            path_at(
                "mascot-brow-left",
                "text.primary",
                group,
                &[[-11.0, -7.0], [-4.0, -5.5]],
                1.2,
                false,
            )
            .with_opacity(0.72),
            path_at(
                "mascot-brow-right",
                "text.primary",
                group,
                &[[4.0, -5.5], [11.0, -7.0]],
                1.2,
                false,
            )
            .with_opacity(0.72),
        ],
        MascotExpression::Idle | MascotExpression::Curious => {
            let left_size = if expression == MascotExpression::Curious {
                4.9
            } else {
                4.4
            };
            let right_size = if expression == MascotExpression::Curious {
                3.8
            } else {
                4.4
            };
            let open = 1.0 - pose.blink * 0.84;
            vec![
                circle_at(
                    "mascot-eye-left",
                    "text.primary",
                    left,
                    [left_size, left_size * open],
                ),
                circle_at(
                    "mascot-eye-right",
                    "text.primary",
                    right,
                    [right_size, right_size * open],
                ),
            ]
        }
    }
}

fn cheek_elements(group: &Group, expression: MascotExpression) -> Vec<Element> {
    let opacity = match expression {
        MascotExpression::Happy => 0.52,
        MascotExpression::Curious => 0.34,
        MascotExpression::Alert | MascotExpression::Focus => 0.0,
        _ => 0.24,
    };
    if opacity <= 0.0 {
        return Vec::new();
    }
    vec![
        circle_at(
            "mascot-cheek-left",
            "danger",
            group.point([-13.0, 7.0]),
            [5.2, 2.8],
        )
        .with_opacity(opacity),
        circle_at(
            "mascot-cheek-right",
            "danger",
            group.point([13.0, 7.0]),
            [5.2, 2.8],
        )
        .with_opacity(opacity),
    ]
}

fn mouth_element(group: &Group, expression: MascotExpression) -> Element {
    match expression {
        MascotExpression::Happy => path_at(
            "mascot-mouth",
            "text.primary",
            group,
            &[[-4.8, -1.5], [0.0, 4.2], [4.8, -1.5]],
            1.8,
            false,
        ),
        MascotExpression::Curious | MascotExpression::Alert => circle_at(
            "mascot-mouth",
            "text.primary",
            group.point([0.0, 8.5]),
            [3.2, 3.2],
        ),
        MascotExpression::Sleepy => path_at(
            "mascot-mouth",
            "text.primary",
            group,
            &[[-2.0, 8.5], [2.0, 8.5]],
            1.25,
            false,
        ),
        MascotExpression::Focus => path_at(
            "mascot-mouth",
            "text.primary",
            group,
            &[[-3.4, 8.2], [3.4, 8.2]],
            1.25,
            false,
        ),
        MascotExpression::Idle => path_at(
            "mascot-mouth",
            "text.primary",
            group,
            &[[-3.5, 7.0], [0.0, 9.2], [3.5, 7.0]],
            1.4,
            false,
        ),
    }
}

fn blink_at(seconds: f32) -> f32 {
    let cycle = (seconds / 4.8).floor() as u32;
    let phase = seconds.rem_euclid(4.8);
    let primary = blink_window(phase, 0.0, 0.18);
    let double = if cycle.is_multiple_of(3) {
        blink_window(phase, 0.28, 0.12)
    } else {
        0.0
    };
    primary.max(double)
}

fn blink_window(value: f32, start: f32, duration: f32) -> f32 {
    if value < start || value > start + duration {
        return 0.0;
    }
    (std::f32::consts::PI * (value - start) / duration).sin()
}

#[derive(Clone, Copy)]
struct Group {
    center: [f32; 2],
    tilt: f32,
    bob: f32,
}

impl Group {
    fn point(self, local: [f32; 2]) -> [f32; 2] {
        let radians = self.tilt.to_radians();
        let sin = radians.sin();
        let cos = radians.cos();
        [
            self.center[0] + local[0] * cos - local[1] * sin,
            self.center[1] + self.bob + local[0] * sin + local[1] * cos,
        ]
    }
}

fn circle_at(id: &str, role: &str, center: [f32; 2], size: [f32; 2]) -> Element {
    Element::circle(
        id,
        role,
        center[0] - size[0] / 2.0,
        center[1] - size[1] / 2.0,
        size[0],
    )
    .with_size(size[0], size[1])
}

fn line_centered(id: &str, role: &str, center: [f32; 2], size: [f32; 2]) -> Element {
    Element::line(
        id,
        role,
        center[0] - size[0] / 2.0,
        center[1] - size[1] / 2.0,
        size[0],
        size[1],
        size[1],
    )
}

fn path_centered(id: &str, role: &str, center: [f32; 2], stroke_width: f32) -> Element {
    Element::path(
        id,
        role,
        center[0],
        center[1],
        vec![[-2.7, 1.2], [0.0, -1.7], [2.7, 1.2]],
        stroke_width,
        false,
    )
}

fn path_at(
    id: &str,
    role: &str,
    group: &Group,
    local_points: &[[f32; 2]],
    stroke_width: f32,
    closed: bool,
) -> Element {
    let anchor = group.point(local_points[0]);
    let points = local_points
        .iter()
        .map(|point| {
            let transformed = group.point(*point);
            [transformed[0] - anchor[0], transformed[1] - anchor[1]]
        })
        .collect();
    Element::path(id, role, anchor[0], anchor[1], points, stroke_width, closed)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_expression_has_the_core_mascot_parts() {
        for expression in MascotExpression::ALL {
            let scene = mascot_scene(Dock::Top, expression, 1.25);
            for id in [
                "mascot-head",
                "mascot-eye-left",
                "mascot-eye-right",
                "mascot-mouth",
            ] {
                assert!(
                    scene.elements.iter().any(|element| element.id == id),
                    "{expression:?} is missing {id}"
                );
            }
        }
    }

    #[test]
    fn blink_is_smooth_and_changes_eye_height() {
        let open = mascot_scene(Dock::Top, MascotExpression::Idle, 0.0);
        let closed = mascot_scene(Dock::Top, MascotExpression::Idle, 0.09);
        let open_eye = open
            .elements
            .iter()
            .find(|element| element.id == "mascot-eye-left")
            .unwrap();
        let closed_eye = closed
            .elements
            .iter()
            .find(|element| element.id == "mascot-eye-left")
            .unwrap();
        assert!(closed_eye.height < open_eye.height * 0.2);
        assert!(mascot_pose_at(MascotExpression::Idle, 0.09).blink > 0.99);
    }

    #[test]
    fn expressions_produce_distinct_faces() {
        let happy = mascot_scene(Dock::Top, MascotExpression::Happy, 0.0);
        let alert = mascot_scene(Dock::Top, MascotExpression::Alert, 0.0);
        assert!(happy
            .elements
            .iter()
            .any(|element| element.id == "mascot-eye-left" && element.stroke_width > 0.0));
        assert!(alert
            .elements
            .iter()
            .any(|element| element.id == "mascot-brow-left"));
    }

    #[test]
    fn mascot_tracks_every_dock() {
        for dock in [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right] {
            let scene = mascot_scene(dock, MascotExpression::Idle, 0.0);
            let head = scene
                .elements
                .iter()
                .find(|element| element.id == "mascot-head")
                .unwrap();
            let island = panel_placement(
                Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
                dock,
                IslandMode::Expanded,
            )
            .island;
            assert!((head.x + head.width / 2.0 - (island.x + MASCOT_CENTER_X)).abs() < 0.01);
            assert!((head.y + head.height / 2.0 - (island.y + MASCOT_CENTER_Y)).abs() < 0.01);
        }
    }

    #[test]
    fn expression_codes_round_trip() {
        for expression in MascotExpression::ALL {
            assert_eq!(MascotExpression::from_code(expression.code()), expression);
        }
    }
}

use serde::{Deserialize, Serialize};

use crate::localization::Locale;
use crate::placement::Dock;
use crate::scene::{Align, Element, Scene};
use crate::{tokens::*, ui};

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct TaskItem {
    pub id: String,
    pub title: String,
    #[serde(default)]
    pub due_label: String,
    #[serde(default)]
    pub completed: bool,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum FocusPhase {
    #[default]
    Idle,
    Focus,
    Break,
    Paused,
    Complete,
}

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct FocusState {
    #[serde(default)]
    pub phase: FocusPhase,
    #[serde(default)]
    pub remaining_seconds: u64,
    #[serde(default)]
    pub total_seconds: u64,
}

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ProductivitySnapshot {
    #[serde(default)]
    pub tasks: Vec<TaskItem>,
    #[serde(default)]
    pub focus: FocusState,
}

pub fn tasks_scene_for_dock(dock: Dock, locale: Locale, snapshot: &ProductivitySnapshot) -> Scene {
    let card = ui::main_card(dock);
    let (x, y, w) = (card.x + 21., card.y, card.width - 42.);
    let open = snapshot.tasks.iter().filter(|t| !t.completed).count();
    let mut e = vec![
        ui::panel("main-card", card),
        ui::heading("tasks-heading", card, localized(locale, "Tasks")),
    ];
    e.push(Element::text(
        "tasks-count",
        "text.secondary",
        x + 118.,
        y + 22.,
        w - 166.,
        18.,
        &format!("{} {}", open, localized(locale, "open")),
        CAPTION_SIZE,
        Align::Right,
    ));
    let right = x + w - CONTROL_SIZE;
    e.push(Element::rect(
        "task-add-hit",
        "accent",
        right,
        y + 13.,
        CONTROL_SIZE,
        CONTROL_SIZE,
        17.,
    ));
    e.push(ui::line(
        "task-add-horizontal",
        "surface",
        right,
        y + 13.,
        &[[10., 17.], [24., 17.]],
    ));
    e.push(ui::line(
        "task-add-vertical",
        "surface",
        right,
        y + 13.,
        &[[17., 10.], [17., 24.]],
    ));
    if snapshot.tasks.is_empty() {
        e.push(ui::rule("task-empty-rule", x, y + 57., w));
        e.push(ui::ring(
            "tasks-empty-ring",
            "accent",
            x + 2.,
            y + 70.,
            22.,
            1.5,
        ));
        e.push(ui::line(
            "tasks-empty-check",
            "accent",
            x + 13.,
            y + 81.,
            &[[-5., 0.], [-1., 4.], [6., -4.]],
        ));
        e.push(ui::label(
            "tasks-empty",
            "text.secondary",
            x + 38.,
            y + 71.,
            w - 38.,
            localized(locale, "No tasks yet. Tap + to add one."),
            BODY_SIZE,
        ));
    }
    for (i, task) in snapshot.tasks.iter().take(5).enumerate() {
        let top = y + 57. + i as f32 * 44.;
        e.push(ui::rule(&format!("task-line-{i}"), x, top, w));
        e.push(
            Element::rect(
                &format!("task-toggle-{i}"),
                "rim",
                x,
                top + 1.,
                w - 34.,
                42.,
                10.,
            )
            .with_opacity(0.),
        );
        let id = format!("task-check-{i}");
        if task.completed {
            e.push(Element::circle(&id, "accent", x + 1., top + 13., 18.));
            e.push(ui::line(
                &format!("task-tick-{i}"),
                "surface",
                x + 1.,
                top + 13.,
                &[[4., 9.], [7.5, 12.], [14., 5.5]],
            ));
        } else {
            e.push(ui::ring(&id, "text.secondary", x + 2., top + 14., 16., 1.5));
        }
        let has_due = !task.due_label.trim().is_empty();
        e.push(ui::label(
            &format!("task-title-{i}"),
            if task.completed {
                "text.secondary"
            } else {
                "text.primary"
            },
            x + 31.,
            top + if has_due { 4. } else { 13. },
            w - 66.,
            &task.title,
            BODY_SIZE,
        ));
        if has_due {
            e.push(ui::label(
                &format!("task-due-{i}"),
                "text.secondary",
                x + 31.,
                top + 23.,
                w - 66.,
                &task.due_label,
                11.5,
            ));
        }
        ui::cross(&mut e, &format!("task-delete-{i}"), x + w - 28., top + 7.);
    }
    // The empty hint occupies the same space as the first row.
    ui::page_with_minimum(dock, e, 100.)
}

pub fn focus_scene_for_dock(dock: Dock, locale: Locale, snapshot: &ProductivitySnapshot) -> Scene {
    let card = ui::main_card(dock);
    let (x, y, cx) = (card.x, card.y, card.center_x());
    let focus = &snapshot.focus;
    let running = matches!(focus.phase, FocusPhase::Focus | FocusPhase::Break);
    let phase = match focus.phase {
        FocusPhase::Idle => "Ready",
        FocusPhase::Focus => "Focus",
        FocusPhase::Break => "Break",
        FocusPhase::Paused => "Paused",
        FocusPhase::Complete => "Complete",
    };
    let ratio = if focus.total_seconds > 0 {
        1. - (focus.remaining_seconds as f32 / focus.total_seconds as f32).clamp(0., 1.)
    } else if focus.phase == FocusPhase::Complete {
        1.
    } else {
        0.
    };
    let mut e = vec![ui::panel("main-card", card)];
    let cy = y + 94.;
    let radius = 78.;
    let role = if focus.phase == FocusPhase::Break {
        "success"
    } else {
        "accent"
    };
    e.push(ui::ring(
        "focus-progress-track",
        "rim",
        cx - radius,
        cy - radius,
        radius * 2.,
        6.,
    ));
    let point = |t: f32| {
        let angle = t * std::f32::consts::TAU;
        [radius * angle.sin(), -radius * angle.cos()]
    };
    if ratio > 0. {
        let steps = (ratio * 144.).ceil() as u32;
        let points = (0..=steps)
            .map(|i| point(ratio * i as f32 / steps as f32))
            .collect();
        e.push(Element::path(
            "focus-progress-fill",
            role,
            cx,
            cy,
            points,
            6.,
            false,
        ));
    }
    let [dx, dy] = point(ratio);
    e.push(Element::circle(
        "focus-end",
        role,
        cx + dx - 5.,
        cy + dy - 5.,
        10.,
    ));
    e.push(
        Element::text(
            "focus-time-large",
            "text.primary",
            x + 10.,
            cy - 39.,
            card.width - 20.,
            59.,
            &format_duration(focus.remaining_seconds),
            40.,
            Align::Center,
        )
        .semibold(),
    );
    e.push(
        Element::text(
            "focus-phase",
            role,
            x + 10.,
            cy + 22.,
            card.width - 20.,
            22.,
            localized(locale, phase),
            14.,
            Align::Center,
        )
        .semibold(),
    );
    let top = y + 193.;
    e.push(Element::rect(
        "focus-toggle-hit",
        "accent",
        cx - 104.,
        top,
        122.,
        46.,
        23.,
    ));
    ui::playback_icon(
        &mut e,
        "focus-toggle",
        "surface",
        cx - 72.,
        top + 23.,
        running,
    );
    let action = match (locale, focus.phase) {
        (Locale::ZhCn, FocusPhase::Paused) => "继续",
        (_, FocusPhase::Paused) => "Resume",
        (Locale::ZhCn, _) if running => "暂停",
        (_, _) if running => "Pause",
        (Locale::ZhCn, _) => "开始",
        _ => "Start",
    };
    e.push(
        Element::text(
            "focus-action",
            "surface",
            cx - 59.,
            top + 13.,
            68.,
            21.,
            action,
            BODY_SIZE,
            Align::Center,
        )
        .semibold(),
    );
    e.push(Element::rect(
        "focus-reset-hit",
        "surface.raised",
        cx + 30.,
        top,
        74.,
        46.,
        23.,
    ));
    e.push(Element::text(
        "focus-reset",
        "text.primary",
        cx + 30.,
        top + 13.,
        74.,
        21.,
        localized(locale, "Reset"),
        BODY_SIZE,
        Align::Center,
    ));
    ui::page(dock, e)
}

fn format_duration(seconds: u64) -> String {
    format!("{:02}:{:02}", seconds / 60, seconds % 60)
}

fn localized(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::ZhCn, "Tasks") => "任务",
        (_, "Tasks") => "Tasks",
        (Locale::ZhCn, "open") => "项待办",
        (_, "open") => "open",
        (Locale::ZhCn, "No tasks yet. Tap + to add one.") => "还没有待办，点 + 添加一项",
        (_, "No tasks yet. Tap + to add one.") => "No tasks yet. Tap + to add one.",
        (Locale::ZhCn, "Click a task to complete · + to add") => "点击任务完成 · + 添加",
        (_, "Click a task to complete · + to add") => "Click a task to complete · + to add",
        (Locale::ZhCn, "Ready") => "准备开始",
        (_, "Ready") => "Ready",
        (Locale::ZhCn, "Focus") => "专注",
        (_, "Focus") => "Focus",
        (Locale::ZhCn, "Break") => "休息",
        (_, "Break") => "Break",
        (Locale::ZhCn, "Paused") => "已暂停",
        (_, "Paused") => "Paused",
        (Locale::ZhCn, "Complete") => "已完成",
        (_, "Complete") => "Complete",
        (Locale::ZhCn, "Reset") => "重置",
        (_, "Reset") => "Reset",
        _ => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn tasks() -> ProductivitySnapshot {
        ProductivitySnapshot {
            tasks: vec![
                TaskItem {
                    id: "one".into(),
                    title: "Write release notes".into(),
                    due_label: "Today 16:00".into(),
                    completed: false,
                },
                TaskItem {
                    id: "two".into(),
                    title: "Review accessibility".into(),
                    due_label: String::new(),
                    completed: true,
                },
            ],
            focus: FocusState {
                phase: FocusPhase::Focus,
                remaining_seconds: 900,
                total_seconds: 1500,
            },
        }
    }

    #[test]
    fn tasks_scene_has_dynamic_rows_and_actions() {
        let scene = tasks_scene_for_dock(Dock::Top, Locale::ZhCn, &tasks());
        assert!(scene.elements.iter().any(|e| e.id == "task-toggle-0"));
        assert!(scene.elements.iter().any(|e| e.id == "task-delete-1"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("任务")));
    }

    #[test]
    fn tasks_scene_caps_rows_and_keeps_delete_actions_inside_the_island() {
        let mut snapshot = tasks();
        snapshot.tasks = (0..8)
            .map(|index| TaskItem {
                id: format!("task-{index}"),
                title: format!("Task {index}"),
                due_label: String::new(),
                completed: false,
            })
            .collect();
        let scene = tasks_scene_for_dock(Dock::Top, Locale::En, &snapshot);
        assert!(scene.elements.iter().any(|e| e.id == "task-delete-4"));
        assert!(!scene.elements.iter().any(|e| e.id == "task-delete-5"));
        let delete = scene
            .elements
            .iter()
            .find(|e| e.id == "task-delete-4")
            .unwrap();
        let main = ui::main_card(Dock::Top);
        assert!(delete.x + delete.width <= main.x + main.width);
    }

    #[test]
    fn focus_progress_is_clamped_to_the_track() {
        let full = ProductivitySnapshot {
            tasks: Vec::new(),
            focus: FocusState {
                phase: FocusPhase::Break,
                remaining_seconds: 0,
                total_seconds: 300,
            },
        };
        let empty = ProductivitySnapshot {
            tasks: Vec::new(),
            focus: FocusState {
                phase: FocusPhase::Focus,
                remaining_seconds: 900,
                total_seconds: 300,
            },
        };
        let full_scene = focus_scene_for_dock(Dock::Top, Locale::En, &full);
        let empty_scene = focus_scene_for_dock(Dock::Top, Locale::En, &empty);
        let arc = full_scene
            .elements
            .iter()
            .find(|e| e.id == "focus-progress-fill")
            .unwrap();
        let start = arc.points.first().unwrap();
        let end = arc.points.last().unwrap();
        assert!((start[0] - end[0]).abs() < 0.01 && (start[1] - end[1]).abs() < 0.01);
        assert!(arc
            .points
            .iter()
            .all(|[x, y]| (x.hypot(*y) - 78.).abs() < 0.01));
        assert!(empty_scene
            .elements
            .iter()
            .all(|e| e.id != "focus-progress-fill"));
    }

    #[test]
    fn focus_scene_has_progress_and_controls() {
        let scene = focus_scene_for_dock(Dock::Left, Locale::En, &tasks());
        assert!(scene.elements.iter().any(|e| e.id == "focus-time-large"));
        assert!(scene.elements.iter().any(|e| e.id == "focus-toggle-hit"));
        assert!(scene
            .elements
            .iter()
            .any(|e| e.text.as_deref() == Some("15:00")));
    }
}

use serde::{Deserialize, Serialize};

use crate::layout::{CANVAS_HEIGHT, CANVAS_WIDTH};
use crate::localization::Locale;
use crate::placement::{panel_placement, Dock};
use crate::scene::{Align, Element, IslandMode, Rect, Scene};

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
    let card = main_card(dock);
    let open = snapshot.tasks.iter().filter(|task| !task.completed).count();
    let mut elements = vec![
        panel(card),
        Element::text(
            "tasks-heading",
            "text.secondary",
            card.x + 20.0,
            card.y + 18.0,
            170.0,
            16.0,
            localized(locale, "Tasks"),
            9.0,
            Align::Left,
        ),
        Element::text(
            "tasks-count",
            "text.secondary",
            card.x + 20.0,
            card.y + 38.0,
            200.0,
            18.0,
            &format!("{} {}", open, localized(locale, "open")),
            10.0,
            Align::Left,
        ),
    ];
    elements.push(
        Element::rect(
            "task-add-hit",
            "accent",
            card.x + card.width - 48.0,
            card.y + 16.0,
            28.0,
            28.0,
            8.0,
        )
        .with_opacity(0.16),
    );
    elements.push(Element::text(
        "task-add",
        "accent",
        card.x + card.width - 48.0,
        card.y + 18.0,
        28.0,
        22.0,
        "+",
        17.0,
        Align::Center,
    ));
    elements.push(Element::line(
        "tasks-divider",
        "rim",
        card.x + 20.0,
        card.y + 66.0,
        card.width - 40.0,
        1.0,
        1.0,
    ));

    let visible: Vec<_> = snapshot.tasks.iter().take(5).collect();
    if visible.is_empty() {
        elements.push(Element::text(
            "tasks-empty",
            "text.secondary",
            card.x + 20.0,
            card.y + 104.0,
            300.0,
            42.0,
            localized(locale, "No tasks yet. Tap + to add one."),
            11.0,
            Align::Left,
        ));
    } else {
        for (index, task) in visible.iter().enumerate() {
            let y = card.y + 82.0 + index as f32 * 40.0;
            elements.push(
                Element::rect(
                    &format!("task-toggle-{index}"),
                    "surface",
                    card.x + 20.0,
                    y - 4.0,
                    card.width - 150.0,
                    34.0,
                    8.0,
                )
                .with_opacity(0.0),
            );
            elements.push(Element::circle(
                &format!("task-check-{index}"),
                if task.completed { "success" } else { "rim" },
                card.x + 24.0,
                y + 3.0,
                12.0,
            ));
            elements.push(Element::text(
                &format!("task-title-{index}"),
                if task.completed {
                    "text.secondary"
                } else {
                    "text.primary"
                },
                card.x + 46.0,
                y,
                card.width - 170.0,
                18.0,
                &task.title,
                11.0,
                Align::Left,
            ));
            if !task.due_label.trim().is_empty() {
                elements.push(Element::text(
                    &format!("task-due-{index}"),
                    "text.secondary",
                    card.x + 46.0,
                    y + 17.0,
                    210.0,
                    13.0,
                    &task.due_label,
                    8.0,
                    Align::Left,
                ));
            }
            elements.push(
                Element::rect(
                    &format!("task-delete-{index}"),
                    "rim",
                    card.x + card.width - 110.0,
                    y - 4.0,
                    26.0,
                    28.0,
                    7.0,
                )
                .with_opacity(0.0),
            );
            elements.push(Element::text(
                &format!("task-delete-label-{index}"),
                "text.secondary",
                card.x + card.width - 110.0,
                y + 2.0,
                26.0,
                18.0,
                "×",
                14.0,
                Align::Center,
            ));
        }
    }
    elements.push(Element::text(
        "tasks-hint",
        "text.secondary",
        card.x + 20.0,
        card.y + 276.0,
        310.0,
        14.0,
        localized(locale, "Click a task to complete · + to add"),
        8.0,
        Align::Left,
    ));
    scene(dock, elements)
}

pub fn focus_scene_for_dock(dock: Dock, locale: Locale, snapshot: &ProductivitySnapshot) -> Scene {
    let card = main_card(dock);
    let focus = &snapshot.focus;
    let phase = match focus.phase {
        FocusPhase::Idle => localized(locale, "Ready"),
        FocusPhase::Focus => localized(locale, "Focus"),
        FocusPhase::Break => localized(locale, "Break"),
        FocusPhase::Paused => localized(locale, "Paused"),
        FocusPhase::Complete => localized(locale, "Complete"),
    };
    let ratio = if focus.total_seconds > 0 {
        1.0 - (focus.remaining_seconds as f32 / focus.total_seconds as f32).clamp(0.0, 1.0)
    } else {
        0.0
    };
    let mut elements = vec![
        panel(card),
        Element::text(
            "focus-heading",
            "text.secondary",
            card.x + 20.0,
            card.y + 18.0,
            180.0,
            16.0,
            localized(locale, "Focus session"),
            9.0,
            Align::Left,
        ),
        Element::text(
            "focus-phase",
            "accent",
            card.x + 20.0,
            card.y + 42.0,
            300.0,
            18.0,
            phase,
            10.0,
            Align::Left,
        ),
        Element::text(
            "focus-time-large",
            "text.primary",
            card.x + 20.0,
            card.y + 74.0,
            300.0,
            72.0,
            &format_duration(focus.remaining_seconds),
            50.0,
            Align::Center,
        ),
        Element::text(
            "focus-subtitle",
            "text.secondary",
            card.x + 20.0,
            card.y + 150.0,
            300.0,
            18.0,
            match focus.phase {
                FocusPhase::Focus => localized(locale, "Deep work block"),
                FocusPhase::Break => localized(locale, "Take a short break"),
                FocusPhase::Paused => localized(locale, "Paused · space to resume"),
                FocusPhase::Complete => localized(locale, "Session complete"),
                FocusPhase::Idle => localized(locale, "25 minute deep work block"),
            },
            10.0,
            Align::Center,
        ),
        Element::line(
            "focus-progress-track",
            "rim",
            card.x + 30.0,
            card.y + 204.0,
            card.width - 60.0,
            4.0,
            4.0,
        ),
        Element::line(
            "focus-progress-fill",
            "accent",
            card.x + 30.0,
            card.y + 204.0,
            (card.width - 60.0) * ratio,
            4.0,
            4.0,
        ),
        Element::rect(
            "focus-toggle-hit",
            "accent",
            card.x + card.width / 2.0 - 28.0,
            card.y + 232.0,
            56.0,
            34.0,
            10.0,
        )
        .with_opacity(0.15),
    ];
    let (toggle_path, toggle_x) = if matches!(focus.phase, FocusPhase::Focus | FocusPhase::Break) {
        (
            vec![[0.0, 0.0], [5.0, 0.0], [5.0, 18.0], [0.0, 18.0]],
            card.x + card.width / 2.0 - 13.0,
        )
    } else {
        (
            vec![[0.0, 0.0], [0.0, 20.0], [15.0, 10.0]],
            card.x + card.width / 2.0 - 5.0,
        )
    };
    elements.push(Element::path(
        "focus-toggle",
        "accent",
        toggle_x,
        card.y + 240.0,
        toggle_path,
        0.0,
        true,
    ));
    if matches!(focus.phase, FocusPhase::Focus | FocusPhase::Break) {
        elements.push(Element::path(
            "focus-toggle-right",
            "accent",
            card.x + card.width / 2.0 + 1.0,
            card.y + 240.0,
            vec![[0.0, 0.0], [5.0, 0.0], [5.0, 18.0], [0.0, 18.0]],
            0.0,
            true,
        ));
    }
    elements.push(
        Element::rect(
            "focus-reset-hit",
            "rim",
            card.x + 40.0,
            card.y + 232.0,
            54.0,
            34.0,
            9.0,
        )
        .with_opacity(0.0),
    );
    elements.push(Element::text(
        "focus-reset",
        "text.secondary",
        card.x + 40.0,
        card.y + 239.0,
        54.0,
        18.0,
        localized(locale, "Reset"),
        9.0,
        Align::Center,
    ));
    elements.push(Element::text(
        "focus-hint",
        "text.secondary",
        card.x + 20.0,
        card.y + 278.0,
        190.0,
        14.0,
        localized(locale, "Space to start / pause"),
        8.0,
        Align::Left,
    ));
    scene(dock, elements)
}

fn main_card(dock: Dock) -> Rect {
    let island = panel_placement(
        Rect::new(0.0, 0.0, CANVAS_WIDTH, CANVAS_HEIGHT),
        dock,
        IslandMode::Expanded,
    )
    .island;
    Rect::new(island.x + 190.0, island.y + 104.0, 360.0, 304.0)
}

fn panel(card: Rect) -> Element {
    Element::rect(
        "productivity-panel",
        "surface.raised",
        card.x,
        card.y,
        card.width,
        card.height,
        18.0,
    )
    .with_shadow()
}

fn scene(dock: Dock, elements: Vec<Element>) -> Scene {
    let _ = dock;
    Scene {
        width: CANVAS_WIDTH,
        height: CANVAS_HEIGHT,
        mode: IslandMode::Expanded,
        elements,
    }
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
        (Locale::ZhCn, "Focus session") => "专注时段",
        (_, "Focus session") => "Focus session",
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
        (Locale::ZhCn, "Deep work block") => "深度工作时段",
        (_, "Deep work block") => "Deep work block",
        (Locale::ZhCn, "Take a short break") => "休息一下",
        (_, "Take a short break") => "Take a short break",
        (Locale::ZhCn, "Paused · space to resume") => "已暂停 · 空格继续",
        (_, "Paused · space to resume") => "Paused · space to resume",
        (Locale::ZhCn, "Session complete") => "本次专注已完成",
        (_, "Session complete") => "Session complete",
        (Locale::ZhCn, "25 minute deep work block") => "25 分钟深度工作",
        (_, "25 minute deep work block") => "25 minute deep work block",
        (Locale::ZhCn, "Reset") => "重置",
        (_, "Reset") => "Reset",
        (Locale::ZhCn, "Space to start / pause") => "空格开始 / 暂停",
        (_, "Space to start / pause") => "Space to start / pause",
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
    fn tasks_scene_caps_rows_and_keeps_delete_actions_clear_of_mascot() {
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
        assert!(delete.x + delete.width < 500.0);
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
        let full_width = full_scene
            .elements
            .iter()
            .find(|e| e.id == "focus-progress-fill")
            .unwrap()
            .width;
        let empty_width = empty_scene
            .elements
            .iter()
            .find(|e| e.id == "focus-progress-fill")
            .unwrap()
            .width;
        assert!((full_width - 300.0).abs() < 0.01);
        assert!(empty_width.abs() < 0.01);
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

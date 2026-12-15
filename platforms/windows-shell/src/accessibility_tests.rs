use super::{egui, ENV_LOCK, H};
use egui::accesskit::{Action, ActionRequest, NodeId, Role, Toggled, TreeUpdate};

fn click(target: NodeId) -> egui::Event {
    egui::Event::AccessKitActionRequest(ActionRequest {
        action: Action::Click,
        target,
        data: None,
    })
}

fn button(tree: &TreeUpdate, name: &str) -> NodeId {
    let mut matched = tree
        .nodes
        .iter()
        .filter(|(_, node)| node.role() == Role::Button && node.label() == Some(name));
    let (id, node) = matched
        .next()
        .unwrap_or_else(|| panic!("missing button: {name}"));
    assert!(matched.next().is_none(), "duplicate control: {name}");
    assert!(node.supports_action(Action::Click));
    assert!(node.bounds().is_some());
    *id
}

#[test]
fn island_accessible_actions_open_the_correct_settings_and_control_playback() {
    let _guard = ENV_LOCK.lock().unwrap_or_else(|e| e.into_inner());
    let mut h = H::new();
    h.media = crate::smtc::NowPlaying {
        source: "cloudmusic.exe".into(),
        title: "test".into(),
        artist: "artist".into(),
        playback_type: crate::smtc::MediaKind::Music,
        playing: true,
        ..Default::default()
    };
    h.app.show_page(0);
    h.hover(H::local(300.0, 60.0), 1.0);
    assert!(h.accessibility.is_none());
    h.ctx.enable_accesskit();
    h.frame(vec![]);
    let tree = h.accessibility.as_ref().unwrap();
    let title = crate::tr!("打开{}设置窗口", "Open {} settings"; h.app.navigation_page_name(0));
    let gear = button(tree, &title);
    let play = button(tree, crate::tr!("暂停", "Pause"));
    button(tree, crate::tr!("下一首", "Next track"));
    button(tree, h.app.navigation_page_name(1));
    h.cmds.clear();
    h.frame(vec![click(play)]);
    assert!(h
        .cmds
        .iter()
        .any(|cmd| matches!(cmd, crate::app::Cmd::Media(crate::smtc::Transport::Toggle))));
    h.frame(vec![click(gear)]);
    assert!(h.app.settings_open);
    assert_eq!(h.app.settings_tab, crate::app::PAGE_SETTINGS_TABS[0]);
}

#[test]
fn settings_switch_announces_name_state_and_changes_without_a_pointer() {
    let ctx = egui::Context::default();
    ctx.enable_accesskit();
    let mut on = false;
    let mut render = |events| {
        let output = ctx.run(
            egui::RawInput {
                events,
                ..Default::default()
            },
            |ctx| {
                egui::CentralPanel::default().show(ctx, |ui| {
                    crate::extras::setting_row(ui, "极简刘海", "", &mut on);
                });
            },
        );
        let tree = output.platform_output.accesskit_update.unwrap();
        let (id, node) = tree
            .nodes
            .into_iter()
            .find(|(_, node)| node.role() == Role::CheckBox && node.label() == Some("极简刘海"))
            .expect("named check box");
        assert!(node.supports_action(Action::Click));
        (id, node.toggled().unwrap())
    };
    let (id, state) = render(vec![]);
    assert_eq!(state, Toggled::False);
    assert_eq!(render(vec![click(id)]), (id, Toggled::True));
    assert!(on);
}

#[test]
fn separate_settings_viewport_has_named_selection_and_switches() {
    use std::sync::{Arc, Mutex};
    let _guard = ENV_LOCK.lock().unwrap_or_else(|e| e.into_inner());
    let mut h = H::new();
    h.app.open_settings();
    h.app.settings_tab = crate::extras::SETTINGS_TAB_PAGES;
    h.ctx.enable_accesskit();
    h.ctx.set_embed_viewports(false);
    let tree = Arc::new(Mutex::new(None));
    let capture = tree.clone();
    egui::Context::set_immediate_viewport_renderer(move |ctx, mut viewport| {
        let id = viewport.ids.this;
        let mut raw = egui::RawInput {
            viewport_id: id,
            screen_rect: Some(egui::Rect::from_min_size(
                egui::Pos2::ZERO,
                egui::vec2(690.0, 560.0),
            )),
            ..Default::default()
        };
        raw.viewports.insert(id, egui::ViewportInfo::default());
        let output = ctx.run(raw, |ctx| (viewport.viewport_ui_cb)(ctx));
        if id == egui::ViewportId::from_hash_of("qiyu-settings") {
            *capture.lock().unwrap() = output.platform_output.accesskit_update;
        }
    });
    let _ = h
        .ctx
        .run(Default::default(), |ctx| h.app.settings_ui(ctx, false));
    let tree = tree.lock().unwrap().take().expect("settings viewport tree");
    assert!(tree.nodes.iter().any(|(_, n)| n.role() == Role::Button
        && n.toggled() == Some(Toggled::True)
        && n.label().is_some()));
    assert!(tree.nodes.iter().any(
        |(_, n)| n.role() == Role::CheckBox && n.label() == Some(h.app.navigation_page_name(0))
    ));
}

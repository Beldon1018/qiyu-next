use qiyu_core::*;
use serde_json::json;

const DOCKS: [Dock; 4] = [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right];

fn check_page(scene: &Scene, dock: Dock) -> f32 {
    let canvas = Rect::new(0., 0., scene.width, scene.height);
    let maximum = panel_placement(canvas, dock, IslandMode::Expanded).island;
    let fit = scene.page_insets.expect("page must carry insets");
    let height = maximum.height - fit.top - fit.bottom;
    assert!(height > 0. && fit.top >= 0. && fit.bottom >= 0.);
    match dock {
        Dock::Top => assert_eq!(fit.top, 0.),
        Dock::Bottom => assert_eq!(fit.bottom, 0.),
        Dock::Left | Dock::Right => assert_eq!(fit.top, fit.bottom),
    }
    for element in scene.elements.iter().filter(|e| e.id != "surface") {
        let y = element.y - maximum.y;
        assert!(
            y >= 0. && y + element.height <= height,
            "{} outside {dock:?}",
            element.id
        );
        for point in &element.points {
            assert!(
                (0.0..=height).contains(&(y + point[1])),
                "{} path outside {dock:?}",
                element.id
            );
        }
    }
    height
}

#[test]
fn every_module_keeps_its_anchor_and_all_controls() {
    for module in IslandModule::ALL {
        let heights = DOCKS.map(|dock| {
            let page = scene_for_dock_module(IslandMode::Expanded, dock, module, false);
            check_page(&page, dock)
        });
        assert_eq!(heights[0], heights[1]);
        assert_eq!(heights[2], heights[3]);
        assert!(heights[2] > layout::COLLAPSED_WIDTH && heights[2] >= heights[0]);
    }
    assert_eq!(scene(IslandMode::Collapsed).page_insets, None);
}

#[test]
fn empty_and_first_rows_match_then_grow_only_until_visible_limit() {
    for dock in DOCKS {
        let floor = check_page(&scene_for_dock(IslandMode::Expanded, dock), dock);
        let mut snapshot = ProductivitySnapshot::default();
        let mut shelf = ShelfSnapshot::default();
        let mut previous = None;
        for count in 0..=7 {
            let tasks = tasks_scene_for_dock(dock, Locale::ZhCn, &snapshot);
            let clipboard = shelf_scene_for_dock(dock, Locale::En, &shelf);
            let current = (check_page(&tasks, dock), check_page(&clipboard, dock));
            if let Some((t, c)) = previous {
                if (2..=5).contains(&count) {
                    assert_eq!(
                        current,
                        (
                            (130. + count as f32 * 44.).max(floor),
                            (142. + count as f32 * 41.).max(floor)
                        )
                    );
                } else {
                    assert_eq!(current, (t, c));
                }
            }
            previous = Some(current);
            snapshot.tasks.push(TaskItem {
                id: count.to_string(),
                title: "测试".into(),
                due_label: "12:00".into(),
                completed: false,
            });
            shelf.items.push(ClipboardItem {
                id: count.to_string(),
                text: "hello".into(),
                pinned: false,
            });
        }
    }
}

#[test]
fn timed_lyrics_retain_height_during_gaps_and_seeking() {
    for dock in DOCKS {
        let render = |m: &MediaSession| media_scene_for_dock(dock, Locale::ZhCn, m);
        let mut song = MediaSession::default();
        let empty = check_page(&render(&song), dock);
        song.title = "song".into();
        song.duration_ms = 60000.;
        let plain = check_page(&render(&song), dock);
        song.has_timed_lyrics = true;
        let intro = render(&song);
        let timed = check_page(&intro, dock);
        assert!(empty < plain && plain < timed);
        song.lyric_line = Some("line".into());
        song.position_ms = 30000.;
        let sung = render(&song);
        assert_eq!(check_page(&sung, dock), timed);
        let button = scene_control_frame(&sung, "media-toggle").unwrap();
        assert_eq!(scene_control_frame(&intro, "media-toggle"), Some(button));
        let base = panel_placement(
            Rect::new(0., 0., CANVAS_WIDTH, CANVAS_HEIGHT),
            dock,
            IslandMode::Expanded,
        )
        .island;
        let top = base.y + sung.page_insets.unwrap().top;
        assert!(button.y >= top && button.y + button.height <= top + timed);
    }
}

#[test]
fn calendar_and_mail_fit_the_data_that_is_actually_visible() {
    let mut today = DailySnapshot::default();
    let mut mail = MailSnapshot {
        state: MailState::Ready,
        ..Default::default()
    };
    let layout = |today: &DailySnapshot, mail: &MailSnapshot| {
        (
            check_page(
                &today_scene_for_dock(Dock::Bottom, Locale::En, today),
                Dock::Bottom,
            ),
            check_page(&mail_scene_for_dock(Dock::Top, Locale::En, mail), Dock::Top),
        )
    };
    let empty = layout(&today, &mail);
    for n in 0..3 {
        today.calendar.entries.push(CalendarEntry {
            id: n.to_string(),
            title: "event".into(),
            time_label: "12:00".into(),
            all_day: false,
        });
        mail.messages
            .push(serde_json::from_value(json!({"id":n.to_string()})).unwrap());
    }
    assert_eq!(layout(&today, &mail).0, empty.0);
    today.calendar.authorized = true;
    let full = layout(&today, &mail);
    assert!(full.0 > empty.0 && full.1 > empty.1);
    mail.verification_code = Some("123456".into());
    let code = layout(&today, &mail);
    mail.messages.pop();
    assert_eq!(layout(&today, &mail), code);
}

#[test]
fn short_notification_uses_its_own_frame_and_omits_private_text() {
    let mut data: NotificationSnapshot = serde_json::from_value(json!({"items":[
        {"id":"a","sourceId":"example","appName":"Chat","title":"sender","body":"private"},
        {"id":"b","sourceId":"example","appName":"Chat","title":"other"}
    ]}))
    .unwrap();
    for dock in DOCKS {
        let full = notification_card_rect(dock);
        for privacy in [
            NotificationPreviewMode::Hidden,
            NotificationPreviewMode::TitleOnly,
        ] {
            data.preview_mode = privacy;
            let scene = notification_scene_for_dock(dock, Locale::En, &data);
            let rect = &scene.elements[0];
            assert!(rect.height < full.height);
            match dock {
                Dock::Top => assert_eq!(rect.y, full.y),
                Dock::Bottom => assert_eq!(rect.y + rect.height, full.y + full.height),
                _ => assert_eq!(rect.y + rect.height / 2., CANVAS_HEIGHT / 2.),
            }
            for e in &scene.elements {
                assert!(e.y >= rect.y && e.y + e.height <= rect.y + rect.height);
                assert_ne!(e.text.as_deref(), Some("private"));
                if privacy == NotificationPreviewMode::Hidden {
                    assert_ne!(e.text.as_deref(), Some("sender"));
                }
            }
        }
    }
}

#[test]
fn the_full_capsule_remains_hoverable_throughout_expansion() {
    for dock in DOCKS {
        let compact = scene_for_dock(IslandMode::Collapsed, dock);
        let capsule = &compact.elements[0];
        let expanded = scene_for_dock(IslandMode::Expanded, dock);
        let surface = &expanded.elements[0];
        let insets = expanded.page_insets.unwrap();
        let height = check_page(&expanded, dock);
        for step in 1..=20 {
            let p = step as f32 / 20.;
            let lerp = |a: f32, b: f32| a + (b - a) * p;
            let x = lerp(capsule.x, surface.x);
            let y = lerp(capsule.y, surface.y + insets.top);
            let w = lerp(capsule.width, surface.width);
            let h = lerp(capsule.height, height);
            let r = lerp(capsule.radius, surface.radius);
            for dx in [capsule.radius, capsule.width - capsule.radius] {
                for dy in [capsule.radius, capsule.height - capsule.radius] {
                    for sample in 0..72 {
                        let angle = sample as f32 * std::f32::consts::TAU / 72.;
                        let px = capsule.x + dx + capsule.radius * angle.cos();
                        let py = capsule.y + dy + capsule.radius * angle.sin();
                        let outside_x = ((px - x - w / 2.).abs() - (w / 2. - r)).max(0.);
                        let outside_y = ((py - y - h / 2.).abs() - (h / 2. - r)).max(0.);
                        assert!(outside_x.hypot(outside_y) <= r + 0.001, "{dock:?} at {p}");
                    }
                }
            }
        }
    }
}

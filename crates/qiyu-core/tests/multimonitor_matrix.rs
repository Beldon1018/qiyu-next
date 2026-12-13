use qiyu_core::{nearest_dock_optional, panel_placement_scaled, Dock, IslandMode, Rect};

#[test]
fn mixed_scale_and_negative_origin_work_areas_keep_island_visible() {
    let work_areas = [
        Rect::new(0.0, 0.0, 1920.0, 1040.0),
        Rect::new(-2560.0, 0.0, 2560.0, 1400.0),
        Rect::new(1920.0, 240.0, 2560.0, 1400.0),
    ];
    let docks = [Dock::Top, Dock::Bottom, Dock::Left, Dock::Right];
    let scales = [0.8, 1.0, 1.2, 1.4];
    for work in work_areas {
        for dock in docks {
            for scale in scales {
                for mode in [IslandMode::Collapsed, IslandMode::Expanded] {
                    let placement = panel_placement_scaled(work, dock, mode, scale);
                    let island = placement.island;
                    let left = placement.window.x + island.x;
                    let top = placement.window.y + island.y;
                    let right = left + island.width;
                    let bottom = top + island.height;
                    assert!(left >= work.x - 0.01, "{dock:?} {scale} left");
                    assert!(top >= work.y - 0.01, "{dock:?} {scale} top");
                    assert!(
                        right <= work.x + work.width + 0.01,
                        "{dock:?} {scale} right"
                    );
                    assert!(
                        bottom <= work.y + work.height + 0.01,
                        "{dock:?} {scale} bottom"
                    );
                }
            }
        }
    }
}

#[test]
fn edge_detection_handles_each_virtual_desktop_edge() {
    let work = Rect::new(-1920.0, -200.0, 3840.0, 1600.0);
    assert_eq!(
        nearest_dock_optional(work, [-1920.0, 400.0]),
        Some(Dock::Left)
    );
    assert_eq!(
        nearest_dock_optional(work, [1920.0, 400.0]),
        Some(Dock::Right)
    );
    assert_eq!(nearest_dock_optional(work, [0.0, -200.0]), Some(Dock::Top));
    assert_eq!(
        nearest_dock_optional(work, [0.0, 1400.0]),
        Some(Dock::Bottom)
    );
    assert_eq!(nearest_dock_optional(work, [0.0, 600.0]), None);
}

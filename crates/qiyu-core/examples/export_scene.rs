use qiyu_core::{scene_for_dock_module, Dock, IslandMode, IslandModule};

fn main() {
    let mut args = std::env::args().skip(1);
    let mode = match args.next().as_deref() {
        Some("expanded") => IslandMode::Expanded,
        _ => IslandMode::Collapsed,
    };
    let dock = match args.next().as_deref() {
        Some("bottom") => Dock::Bottom,
        Some("left") => Dock::Left,
        Some("right") => Dock::Right,
        _ => Dock::Top,
    };
    let module = match args.next().as_deref() {
        Some("focus") => IslandModule::Focus,
        Some("tasks") => IslandModule::Tasks,
        _ => IslandModule::Music,
    };
    let primary_active = matches!(args.next().as_deref(), Some("active" | "1" | "true"));
    println!(
        "{}",
        serde_json::to_string_pretty(&scene_for_dock_module(mode, dock, module, primary_active,))
            .expect("scene serialization cannot fail")
    );
}

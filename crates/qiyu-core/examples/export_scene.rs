use qiyu_core::{scene_for_dock, Dock, IslandMode};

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
    println!(
        "{}",
        serde_json::to_string_pretty(&scene_for_dock(mode, dock))
            .expect("scene serialization cannot fail")
    );
}

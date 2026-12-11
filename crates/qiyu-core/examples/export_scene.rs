use qiyu_core::{scene, IslandMode};

fn main() {
    let mode = match std::env::args().nth(1).as_deref() {
        Some("expanded") => IslandMode::Expanded,
        _ => IslandMode::Collapsed,
    };
    println!(
        "{}",
        serde_json::to_string_pretty(&scene(mode)).expect("scene serialization cannot fail")
    );
}

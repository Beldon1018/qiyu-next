//! Platform-independent domain and scene contracts for Qiyu.
//!
//! This crate deliberately knows nothing about Swift, WPF, Win32, AppKit,
//! databases, network transports, or UI frameworks.

pub mod layout;
pub mod placement;
pub mod scene;

pub use layout::{island_rect, scene, CANVAS_HEIGHT, CANVAS_WIDTH};
pub use placement::{panel_placement, Dock, PanelPlacement};
pub use scene::{Align, Element, ElementKind, IslandMode, Rect, Scene};

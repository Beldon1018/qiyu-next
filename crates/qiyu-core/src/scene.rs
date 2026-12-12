use serde::{Deserialize, Serialize};

/// A logical rectangle shared by the layout engine and native scene renderers.
#[derive(Clone, Copy, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct Rect {
    pub x: f32,
    pub y: f32,
    pub width: f32,
    pub height: f32,
}

impl Rect {
    pub const fn new(x: f32, y: f32, width: f32, height: f32) -> Self {
        Self {
            x,
            y,
            width,
            height,
        }
    }

    pub fn center_x(self) -> f32 {
        self.x + self.width / 2.0
    }
}

/// The two states rendered by both native shells.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum IslandMode {
    #[default]
    Collapsed,
    Expanded,
}

/// Product modules available from the shared navigation strip.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum IslandModule {
    #[default]
    Music,
    Focus,
    Tasks,
    Today,
    Shelf,
    Mail,
}

impl IslandModule {
    pub const ALL: [Self; 6] = [
        Self::Music,
        Self::Focus,
        Self::Tasks,
        Self::Today,
        Self::Shelf,
        Self::Mail,
    ];

    pub const fn from_code(code: u32) -> Self {
        match code {
            1 => Self::Focus,
            2 => Self::Tasks,
            3 => Self::Today,
            4 => Self::Shelf,
            5 => Self::Mail,
            _ => Self::Music,
        }
    }

    pub const fn code(self) -> u32 {
        match self {
            Self::Music => 0,
            Self::Focus => 1,
            Self::Tasks => 2,
            Self::Today => 3,
            Self::Shelf => 4,
            Self::Mail => 5,
        }
    }
}

/// Logical space removed from the maximum expanded placement. Renderers
/// shift the whole page down by `top` and trim the outline by both values.
#[derive(Clone, Copy, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct PageInsets {
    pub top: f32,
    pub bottom: f32,
}

/// A primitive scene consumed by the macOS and Windows renderers.
///
/// The native shells decide how to draw these primitives, but they never decide
/// their geometry or ordering. That keeps the island visually identical across
/// platforms.
#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct Scene {
    pub width: f32,
    pub height: f32,
    pub mode: IslandMode,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub page_insets: Option<PageInsets>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub activity: Option<crate::glance::Activity>,
    pub elements: Vec<Element>,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum ElementKind {
    Rect,
    Text,
    Circle,
    Line,
    Path,
    Image,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum Align {
    #[default]
    Left,
    Center,
    Right,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct Element {
    pub id: String,
    pub kind: ElementKind,
    /// Semantic color/material role. Values map to shared design tokens.
    pub role: String,
    pub x: f32,
    pub y: f32,
    pub width: f32,
    pub height: f32,
    #[serde(default)]
    pub radius: f32,
    #[serde(default = "one")]
    pub opacity: f32,
    #[serde(default)]
    pub stroke_width: f32,
    #[serde(default)]
    pub text: Option<String>,
    #[serde(default)]
    pub font_size: f32,
    #[serde(default, skip_serializing_if = "is_false")]
    pub semibold: bool,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub music_bar: Option<u32>,
    #[serde(default)]
    pub align: Align,
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub points: Vec<[f32; 2]>,
    #[serde(default, skip_serializing_if = "is_false")]
    pub closed: bool,
    #[serde(default, skip_serializing_if = "is_false")]
    pub shadow: bool,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub image_ref: Option<String>,
}

fn one() -> f32 {
    1.0
}

impl Element {
    pub fn rect(
        id: &str,
        role: &str,
        x: f32,
        y: f32,
        width: f32,
        height: f32,
        radius: f32,
    ) -> Self {
        Self {
            id: id.into(),
            kind: ElementKind::Rect,
            role: role.into(),
            x,
            y,
            width,
            height,
            radius,
            opacity: 1.0,
            stroke_width: 0.0,
            text: None,
            font_size: 0.0,
            semibold: false,
            music_bar: None,
            align: Align::Left,
            points: Vec::new(),
            closed: false,
            shadow: false,
            image_ref: None,
        }
    }

    #[allow(clippy::too_many_arguments)]
    pub fn text(
        id: &str,
        role: &str,
        x: f32,
        y: f32,
        width: f32,
        height: f32,
        value: &str,
        size: f32,
        align: Align,
    ) -> Self {
        Self {
            id: id.into(),
            kind: ElementKind::Text,
            role: role.into(),
            x,
            y,
            width,
            height,
            radius: 0.0,
            opacity: 1.0,
            stroke_width: 0.0,
            text: Some(value.into()),
            font_size: size,
            semibold: false,
            music_bar: None,
            align,
            points: Vec::new(),
            closed: false,
            shadow: false,
            image_ref: None,
        }
    }

    pub fn line(
        id: &str,
        role: &str,
        x: f32,
        y: f32,
        width: f32,
        height: f32,
        stroke_width: f32,
    ) -> Self {
        Self {
            id: id.into(),
            kind: ElementKind::Line,
            role: role.into(),
            x,
            y,
            width,
            height,
            radius: 0.0,
            opacity: 1.0,
            stroke_width,
            text: None,
            font_size: 0.0,
            semibold: false,
            music_bar: None,
            align: Align::Left,
            points: Vec::new(),
            closed: false,
            shadow: false,
            image_ref: None,
        }
    }

    pub fn circle(id: &str, role: &str, x: f32, y: f32, diameter: f32) -> Self {
        Self {
            id: id.into(),
            kind: ElementKind::Circle,
            role: role.into(),
            x,
            y,
            width: diameter,
            height: diameter,
            radius: diameter / 2.0,
            opacity: 1.0,
            stroke_width: 0.0,
            text: None,
            font_size: 0.0,
            semibold: false,
            music_bar: None,
            align: Align::Left,
            points: Vec::new(),
            closed: false,
            shadow: false,
            image_ref: None,
        }
    }

    pub fn path(
        id: &str,
        role: &str,
        x: f32,
        y: f32,
        points: Vec<[f32; 2]>,
        stroke_width: f32,
        closed: bool,
    ) -> Self {
        Self {
            id: id.into(),
            kind: ElementKind::Path,
            role: role.into(),
            x,
            y,
            width: 0.0,
            height: 0.0,
            radius: 0.0,
            opacity: 1.0,
            stroke_width,
            text: None,
            font_size: 0.0,
            semibold: false,
            music_bar: None,
            align: Align::Left,
            points,
            closed,
            shadow: false,
            image_ref: None,
        }
    }

    pub fn image(
        id: &str,
        image_ref: &str,
        x: f32,
        y: f32,
        width: f32,
        height: f32,
        radius: f32,
    ) -> Self {
        let mut element = Self::rect(id, "rim", x, y, width, height, radius);
        element.kind = ElementKind::Image;
        element.image_ref = Some(image_ref.into());
        element
    }

    pub fn semibold(mut self) -> Self {
        self.semibold = true;
        self
    }

    pub fn with_stroke(mut self, width: f32) -> Self {
        self.stroke_width = width;
        self
    }

    pub fn with_shadow(mut self) -> Self {
        self.shadow = true;
        self
    }

    pub fn with_opacity(mut self, opacity: f32) -> Self {
        self.opacity = opacity.clamp(0.0, 1.0);
        self
    }

    /// Elliptical variants reuse the circle primitive while retaining a
    /// platform-independent width and height.
    pub fn with_size(mut self, width: f32, height: f32) -> Self {
        self.width = width;
        self.height = height;
        self.radius = width.min(height) / 2.0;
        self
    }
}

fn is_false(value: &bool) -> bool {
    !*value
}

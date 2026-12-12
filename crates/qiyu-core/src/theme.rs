use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};

pub const THEME_ROLES: [&str; 9] = [
    "surface",
    "surface.raised",
    "rim",
    "text.primary",
    "text.secondary",
    "accent",
    "success",
    "warning",
    "danger",
];

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ThemeDefinition {
    pub name: String,
    pub colors: BTreeMap<String, String>,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ThemeValidation {
    pub valid: bool,
    pub errors: Vec<String>,
    pub warnings: Vec<String>,
}

pub fn validate_theme(theme: &ThemeDefinition) -> ThemeValidation {
    let mut errors = Vec::new();
    let mut warnings = Vec::new();
    let name = theme.name.trim();
    if name.is_empty() {
        errors.push("theme name must not be empty".into());
    } else if name.chars().count() > 40 {
        errors.push("theme name must be 40 characters or fewer".into());
    }

    for role in THEME_ROLES {
        match theme.colors.get(role) {
            None => errors.push(format!("missing color role: {role}")),
            Some(value) if parse_hex(value).is_none() => {
                errors.push(format!("{role} must use #RRGGBB"))
            }
            Some(_) => {}
        }
    }
    for role in theme.colors.keys() {
        if !THEME_ROLES.contains(&role.as_str()) {
            errors.push(format!("unknown color role: {role}"));
        }
    }

    if errors.is_empty() {
        if let Some(surface) = theme
            .colors
            .get("surface")
            .and_then(|value| parse_hex(value))
        {
            for (role, minimum) in [("text.primary", 4.5), ("text.secondary", 3.0)] {
                if let Some(foreground) = theme.colors.get(role).and_then(|value| parse_hex(value))
                {
                    let ratio = contrast_ratio(surface, foreground);
                    if ratio < minimum {
                        warnings.push(format!(
                            "{role} contrast is {ratio:.2}:1; recommended minimum is {minimum:.1}:1"
                        ));
                    }
                }
            }
        }
    }

    ThemeValidation {
        valid: errors.is_empty(),
        errors,
        warnings,
    }
}

pub fn validate_theme_json(json: &str) -> ThemeValidation {
    match serde_json::from_str::<ThemeDefinition>(json) {
        Ok(theme) => validate_theme(&theme),
        Err(error) => ThemeValidation {
            valid: false,
            errors: vec![format!("invalid theme JSON: {error}")],
            warnings: Vec::new(),
        },
    }
}

fn parse_hex(value: &str) -> Option<[u8; 3]> {
    let bytes = value.as_bytes();
    if bytes.len() != 7 || bytes[0] != b'#' {
        return None;
    }
    let red = u8::from_str_radix(&value[1..3], 16).ok()?;
    let green = u8::from_str_radix(&value[3..5], 16).ok()?;
    let blue = u8::from_str_radix(&value[5..7], 16).ok()?;
    Some([red, green, blue])
}

fn contrast_ratio(first: [u8; 3], second: [u8; 3]) -> f32 {
    let first = relative_luminance(first);
    let second = relative_luminance(second);
    let (lighter, darker) = if first >= second {
        (first, second)
    } else {
        (second, first)
    };
    (lighter + 0.05) / (darker + 0.05)
}

fn relative_luminance(color: [u8; 3]) -> f32 {
    let channel = |value: u8| {
        let normalized = value as f32 / 255.0;
        if normalized <= 0.040_45 {
            normalized / 12.92
        } else {
            ((normalized + 0.055) / 1.055).powf(2.4)
        }
    };
    0.2126 * channel(color[0]) + 0.7152 * channel(color[1]) + 0.0722 * channel(color[2])
}

#[cfg(test)]
mod tests {
    use super::*;

    fn valid_theme() -> ThemeDefinition {
        ThemeDefinition {
            name: "Mine".into(),
            colors: THEME_ROLES
                .iter()
                .map(|role| ((*role).into(), "#112233".into()))
                .collect(),
        }
    }

    #[test]
    fn complete_theme_is_valid() {
        let validation = validate_theme(&valid_theme());
        assert!(validation.valid, "{:?}", validation.errors);
    }

    #[test]
    fn missing_and_unknown_roles_are_rejected() {
        let mut theme = valid_theme();
        theme.colors.remove("accent");
        theme.colors.insert("mystery".into(), "#FFFFFF".into());
        let validation = validate_theme(&theme);
        assert!(!validation.valid);
        assert!(validation
            .errors
            .iter()
            .any(|error| error.contains("missing color role: accent")));
        assert!(validation
            .errors
            .iter()
            .any(|error| error.contains("unknown color role: mystery")));
    }

    #[test]
    fn malformed_hex_is_rejected() {
        let mut theme = valid_theme();
        theme.colors.insert("surface".into(), "red".into());
        let validation = validate_theme(&theme);
        assert!(!validation.valid);
        assert!(validation
            .errors
            .iter()
            .any(|error| error.contains("#RRGGBB")));
    }

    #[test]
    fn low_contrast_theme_is_valid_with_warnings() {
        let mut theme = valid_theme();
        theme.colors.insert("surface".into(), "#777777".into());
        theme.colors.insert("text.primary".into(), "#888888".into());
        let validation = validate_theme(&theme);
        assert!(validation.valid);
        assert!(validation
            .warnings
            .iter()
            .any(|warning| warning.contains("text.primary")));
    }

    #[test]
    fn invalid_json_returns_structured_error() {
        let validation = validate_theme_json("not json");
        assert!(!validation.valid);
        assert!(validation.errors[0].contains("invalid theme JSON"));
    }
}

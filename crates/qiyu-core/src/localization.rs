use serde::{Deserialize, Serialize};

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum Locale {
    #[default]
    En,
    ZhCn,
}

impl Locale {
    pub const fn from_code(code: u32) -> Self {
        if code == 1 {
            Self::ZhCn
        } else {
            Self::En
        }
    }

    pub const fn code(self) -> u32 {
        match self {
            Self::En => 0,
            Self::ZhCn => 1,
        }
    }
}

pub fn text(locale: Locale, key: &'static str) -> &'static str {
    match (locale, key) {
        (Locale::En, "ready") => "READY",
        (Locale::ZhCn, "ready") => "就绪",
        (Locale::En, "music") => "Music",
        (Locale::ZhCn, "music") => "音乐",
        (Locale::En, "focus") => "Focus",
        (Locale::ZhCn, "focus") => "专注",
        (Locale::En, "tasks") => "Tasks",
        (Locale::ZhCn, "tasks") => "任务",
        (Locale::En, "playing") => "PLAYING",
        (Locale::ZhCn, "playing") => "播放中",
        (Locale::En, "paused") => "PAUSED",
        (Locale::ZhCn, "paused") => "已暂停",
        (Locale::En, "today") => "Today",
        (Locale::ZhCn, "today") => "今日",
        (Locale::En, "shelf") => "Shelf",
        (Locale::ZhCn, "shelf") => "置物架",
        (Locale::En, "mail") => "Mail",
        (Locale::ZhCn, "mail") => "邮件",
        (_, _) => key,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn locale_codes_round_trip() {
        for locale in [Locale::En, Locale::ZhCn] {
            assert_eq!(Locale::from_code(locale.code()), locale);
        }
    }

    #[test]
    fn core_scene_strings_are_localized() {
        assert_eq!(text(Locale::En, "music"), "Music");
        assert_eq!(text(Locale::ZhCn, "music"), "音乐");
        assert_eq!(text(Locale::ZhCn, "ready"), "就绪");
    }
}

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
        (Locale::En, "subtitle") => "Desktop instrument",
        (Locale::ZhCn, "subtitle") => "桌面仪表",
        (Locale::En, "ready") => "READY",
        (Locale::ZhCn, "ready") => "就绪",
        (Locale::En, "modules") => "MODULES",
        (Locale::ZhCn, "modules") => "模块",
        (Locale::En, "music") => "Music",
        (Locale::ZhCn, "music") => "音乐",
        (Locale::En, "focus") => "Focus",
        (Locale::ZhCn, "focus") => "专注",
        (Locale::En, "tasks") => "Tasks",
        (Locale::ZhCn, "tasks") => "任务",
        (Locale::En, "music_title") => "Nascent light",
        (Locale::ZhCn, "music_title") => "初生之光",
        (Locale::En, "qiyu_signal_paused") => "Qiyu Signal · Paused",
        (Locale::ZhCn, "qiyu_signal_paused") => "Qiyu Signal · 已暂停",
        (Locale::En, "qiyu_signal_playing") => "Qiyu Signal · Playing",
        (Locale::ZhCn, "qiyu_signal_playing") => "Qiyu Signal · 播放中",
        (Locale::En, "playing") => "PLAYING",
        (Locale::ZhCn, "playing") => "播放中",
        (Locale::En, "paused") => "PAUSED",
        (Locale::ZhCn, "paused") => "已暂停",
        (Locale::En, "focus_title") => "Focus session",
        (Locale::ZhCn, "focus_title") => "专注时段",
        (Locale::En, "focus_subtitle") => "25 minute deep work block",
        (Locale::ZhCn, "focus_subtitle") => "25 分钟深度工作",
        (Locale::En, "focus_running") => "DEEP WORK · RUNNING",
        (Locale::ZhCn, "focus_running") => "深度专注中",
        (Locale::En, "focus_ready") => "READY TO BEGIN",
        (Locale::ZhCn, "focus_ready") => "准备开始",
        (Locale::En, "today") => "Today",
        (Locale::ZhCn, "today") => "今日",
        (Locale::En, "shelf") => "Shelf",
        (Locale::ZhCn, "shelf") => "置物架",
        (Locale::En, "shelf_title") => "Clipboard shelf",
        (Locale::ZhCn, "shelf_title") => "剪贴板置物架",
        (Locale::En, "shelf_subtitle") => "Local clipboard history",
        (Locale::ZhCn, "shelf_subtitle") => "本机剪贴板历史",
        (Locale::En, "shelf_empty") => "Copy text to start a private, local history.",
        (Locale::ZhCn, "shelf_empty") => "复制文本后会在本机生成剪贴板历史。",
        (Locale::En, "mail") => "Mail",
        (Locale::ZhCn, "mail") => "邮件",
        (Locale::En, "mail_title") => "Mail",
        (Locale::ZhCn, "mail_title") => "邮件",
        (Locale::En, "mail_subtitle") => "IMAP inbox and verification codes",
        (Locale::ZhCn, "mail_subtitle") => "IMAP 收件箱与验证码",
        (Locale::En, "mail_empty") => "Add an IMAP account in Settings.",
        (Locale::ZhCn, "mail_empty") => "请在设置中添加 IMAP 账户。",
        (Locale::En, "today_title") => "Today at a glance",
        (Locale::ZhCn, "today_title") => "今日一览",
        (Locale::En, "today_subtitle") => "Weather and calendar",
        (Locale::ZhCn, "today_subtitle") => "天气与日程",
        (Locale::En, "today_weather_loading") => "Loading weather…",
        (Locale::ZhCn, "today_weather_loading") => "正在加载天气…",
        (Locale::En, "today_calendar_loading") => "Loading calendar…",
        (Locale::ZhCn, "today_calendar_loading") => "正在加载日程…",
        (Locale::En, "tasks_in_progress") => "3 tasks · 1 in progress",
        (Locale::ZhCn, "tasks_in_progress") => "3 项任务 · 1 项进行中",
        (Locale::En, "tasks_complete") => "3 tasks · 1 complete",
        (Locale::ZhCn, "tasks_complete") => "3 项任务 · 1 项已完成",
        (Locale::En, "task_release_notes") => "Prepare release notes",
        (Locale::ZhCn, "task_release_notes") => "准备发布说明",
        (Locale::En, "task_accessibility") => "Review accessibility pass",
        (Locale::ZhCn, "task_accessibility") => "检查无障碍适配",
        (Locale::En, "task_beta") => "Publish desktop beta",
        (Locale::ZhCn, "task_beta") => "发布桌面测试版",
        (Locale::En, "task_active") => "1 IN PROGRESS",
        (Locale::ZhCn, "task_active") => "1 项进行中",
        (Locale::En, "task_keep_going") => "1 COMPLETE · KEEP GOING",
        (Locale::ZhCn, "task_keep_going") => "1 项已完成 · 继续",
        (Locale::En, "live") => "LIVE",
        (Locale::ZhCn, "live") => "实时",
        (Locale::En, "footer_4") => {
            "Tab / 1–4 module  ·  Space action  ·  Esc release  ·  Right-click theme"
        }
        (Locale::ZhCn, "footer_4") => "Tab / 1–4 模块  ·  空格 操作  ·  Esc 释放  ·  右键主题",
        (Locale::En, "footer_5") => {
            "Tab / 1–5 module  ·  Space action  ·  Esc release  ·  Right-click theme"
        }
        (Locale::ZhCn, "footer_5") => "Tab / 1–5 模块  ·  空格 操作  ·  Esc 释放  ·  右键主题",
        (Locale::En, "footer_6") => {
            "Tab / 1–6 module  ·  Space action  ·  Esc release  ·  Right-click theme"
        }
        (Locale::ZhCn, "footer_6") => "Tab / 1–6 模块  ·  空格 操作  ·  Esc 释放  ·  右键主题",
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

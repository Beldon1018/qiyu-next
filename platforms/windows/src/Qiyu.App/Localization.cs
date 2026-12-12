using System.Globalization;

namespace Qiyu.Next;

internal enum QiyuLanguageMode
{
    System,
    English,
    SimplifiedChinese
}

internal enum QiyuLocale : uint
{
    English = 0,
    SimplifiedChinese = 1
}

internal static class QiyuLocalization
{
    public static QiyuLocale Current
    {
        get
        {
            var raw = Environment.GetEnvironmentVariable("QIYU_LOCALE")?.Trim().ToLowerInvariant();
            if (raw is not null)
            {
                return raw.StartsWith("zh") ? QiyuLocale.SimplifiedChinese : QiyuLocale.English;
            }
            return QiyuSettingsStore.Language switch
            {
                QiyuLanguageMode.English => QiyuLocale.English,
                QiyuLanguageMode.SimplifiedChinese => QiyuLocale.SimplifiedChinese,
                _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh"
                    ? QiyuLocale.SimplifiedChinese
                    : QiyuLocale.English
            };
        }
    }
}

internal static class L10n
{
    public static string T(string key)
    {
        if (QiyuLocalization.Current != QiyuLocale.SimplifiedChinese) return key;
        return Chinese.TryGetValue(key, out var value) ? value : key;
    }

    private static readonly Dictionary<string, string> Chinese = new()
    {
        ["Show Island"] = "显示灵动岛",
        ["Hide Island"] = "隐藏灵动岛",
        ["Settings…"] = "设置…",
        ["Theme Editor…"] = "主题编辑器…",
        ["Quit Qiyu Next"] = "退出 Qiyu Next",
        ["Follow System"] = "跟随系统",
        ["Always Reduce"] = "始终减少动态效果",
        ["Always Animate"] = "始终播放动画",
        ["Top"] = "顶部",
        ["Bottom"] = "底部",
        ["Left"] = "左侧",
        ["Right"] = "右侧",
        ["Music"] = "音乐",
        ["Focus"] = "专注",
        ["Tasks"] = "任务",
        ["Today"] = "今日",
        ["Shelf"] = "置物架",
        ["Mail"] = "邮件",
        ["Mail account…"] = "邮件账户…",
        ["IMAP Mail"] = "IMAP 邮件",
        ["Provider"] = "服务商",
        ["IMAP host"] = "IMAP 主机",
        ["Port"] = "端口",
        ["Username"] = "用户名",
        ["Password"] = "密码",
        ["Mailbox"] = "邮箱文件夹",
        ["Leave blank to keep the saved password"] = "留空则保留已保存密码",
        ["App password"] = "应用专用密码",
        ["Use an app password from your mail provider. Credentials are stored in Windows Credential Manager and are never written to diagnostics."] = "请使用邮件服务商提供的应用专用密码。凭据保存在 Windows 凭据管理器中，不会写入诊断信息。",
        ["Test Connection"] = "测试连接",
        ["Testing connection…"] = "正在测试连接…",
        ["Connection successful."] = "连接成功。",
        ["Enter an app password before testing."] = "请先输入应用专用密码。",
        ["Host, port, username, and mailbox are required."] = "主机、端口、用户名和邮箱文件夹不能为空。",
        ["Remove Account"] = "移除账户",
        ["Verification code"] = "验证码",
        ["Mail verification code"] = "邮件验证码",
        ["Add IMAP Account…"] = "添加 IMAP 账户…",
        ["Modules"] = "模块",
        ["Manage Modules…"] = "管理模块…",
        ["Move Up"] = "上移",
        ["Move Down"] = "下移",
        ["Reset Defaults"] = "恢复默认",
        ["Choose which modules appear in the island and use the arrows to set their order. At least one module stays enabled."] = "选择灵动岛中显示的模块，并用箭头调整顺序。至少会保留一个模块。",
        ["Idle"] = "待机",
        ["Happy"] = "开心",
        ["Curious"] = "好奇",
        ["Sleepy"] = "困倦",
        ["Alert"] = "警觉",
        ["Adaptive"] = "自适应",
        ["System & devices"] = "系统与设备",
        ["Qiyu Settings"] = "Qiyu 设置",
        ["Some changes may not be saved"] = "部分更改可能无法保存",
        ["Export Backup…"] = "导出备份…",
        ["Import Backup…"] = "导入备份…",
        ["Backup"] = "备份与恢复",
        ["Backup status"] = "备份状态",
        ["Qiyu Backup"] = "Qiyu 备份",
        ["Backups include settings, themes, tasks, focus state, Shelf text, and mail account metadata. Passwords, verification codes, message bodies, and system credentials are never included."] = "备份包含设置、主题、待办、专注状态、置物架文字和邮件账户元数据；不会包含密码、验证码、消息正文或系统凭据。",
        ["Backup exported."] = "备份已导出。",
        ["Backup imported. Restart Qiyu to apply."] = "备份已导入，重启 Qiyu 后生效。",
        ["Unable to export backup."] = "无法导出备份。",
        ["Unable to import backup."] = "无法导入备份。",
        ["This backup is invalid or damaged."] = "备份文件无效或已损坏。",
        ["This backup was created by a newer version of Qiyu."] = "此备份由更新版本的 Qiyu 创建，当前版本无法导入。",
        ["Qiyu storage is unavailable. Close other copies of Qiyu and try again."] = "Qiyu 存储当前不可用。请关闭其他 Qiyu 实例后重试。",
        ["The selected backup is too large."] = "所选备份文件过大。",
        ["Export"] = "导出",
        ["Import"] = "导入",
        ["Appearance"] = "外观与布局",
        ["Modules & Services"] = "模块与服务",
        ["Alerts"] = "通知与提醒",
        ["Scale and language apply after restart."] = "缩放和语言将在重启后生效。",
        ["Enable Shelf to save copied text locally. Mail requires an account and an enabled module."] = "启用置物架后，复制的文字会保存在本机。使用邮件需要配置账户并启用邮件模块。",
        ["Today uses your city for weather. Calendar access is optional."] = "今日模块按所选城市显示天气。开启日历后，还能查看接下来的日程。",
        ["These options control chat messages shown on the island."] = "这些选项仅影响灵动岛上的聊天消息。",
        ["Water every 60 minutes and standing every 45 minutes while Qiyu is running."] = "应用运行期间，每 60 分钟提醒喝水，每 45 分钟提醒起身活动。",
        ["Theme"] = "主题",
        ["Edit…"] = "编辑…",
        ["Dock"] = "停靠",
        ["Scale"] = "缩放",
        ["Applies after restart"] = "重启后生效",
        ["Motion"] = "动态效果",
        ["Mascot"] = "吉祥物",
        ["Visibility"] = "可见性",
        ["Language"] = "语言",
        ["Notifications"] = "通知",
        ["Enable notifications"] = "启用通知",
        ["Do not disturb"] = "勿扰模式",
        ["Notification preview"] = "通知预览",
        ["Full preview"] = "完整预览",
        ["Title only"] = "仅标题",
        ["App name only"] = "仅应用名",
        ["Weather city"] = "天气城市",
        ["Enable calendar"] = "启用日历",
        ["Calendar"] = "日历",
        ["Water reminders"] = "喝水提醒",
        ["Stand reminders"] = "久坐提醒",
        ["Water"] = "喝水",
        ["Stand"] = "站立",
        ["New task"] = "新建待办",
        ["Add a task and choose when Qiyu should remind you."] = "添加一项待办，并选择提醒时间。",
        ["What needs to be done?"] = "要做什么？",
        ["No reminder"] = "不提醒",
        ["In one hour"] = "1 小时后",
        ["Today at 18:00"] = "今天 18:00",
        ["Tomorrow at 09:00"] = "明天 09:00",
        ["Add"] = "添加",
        ["Focus complete"] = "专注完成",
        ["Take a five minute break."] = "休息 5 分钟。",
        ["Break complete"] = "休息结束",
        ["Ready for the next focus session."] = "可以开始下一轮专注了。",
        ["Task reminder"] = "待办提醒",
        ["Water break"] = "喝水提醒",
        ["Take a sip and reset your attention."] = "喝口水，放松一下注意力。",
        ["Stand up"] = "久坐提醒",
        ["Walk for a minute and relax your shoulders."] = "起来走一分钟，放松肩颈。",
        ["Shanghai"] = "上海",
        ["Theme, dock, motion, mascot, notification, and language changes are saved. Scale and language apply after restart."] = "主题、停靠、动态效果、吉祥物和通知会立即保存。缩放和语言在重启后生效。",
        ["Close"] = "关闭",
        ["Theme Tokens"] = "主题令牌",
        ["Choose a built-in palette or tune every semantic color."] = "选择内置色板，或调整每个语义颜色。",
        ["Preset"] = "预设",
        ["Name"] = "名称",
        ["Surface"] = "主表面",
        ["Raised Surface"] = "抬升表面",
        ["Rim"] = "边框",
        ["Primary Text"] = "主文本",
        ["Secondary Text"] = "次文本",
        ["Accent"] = "强调色",
        ["Success"] = "成功",
        ["Warning"] = "警告",
        ["Danger"] = "危险",
        ["Reset Preset"] = "重置预设",
        ["Cancel"] = "取消",
        ["Save"] = "保存",
        ["Custom"] = "自定义",
        ["Welcome to Qiyu Next"] = "欢迎使用 Qiyu Next",
        ["A native desktop island for music, focus, tasks, and quick system controls."] = "一个用于音乐、专注、任务和快捷系统控制的原生桌面灵动岛。",
        ["Native on macOS and Windows"] = "macOS 与 Windows 原生体验",
        ["Shared visuals without a web view"] = "不使用 WebView 的共享视觉",
        ["Keyboard and accessibility friendly"] = "友好的键盘与无障碍体验",
        ["Permissions are requested only when a feature actually needs them."] = "只有功能真正需要时才会请求系统权限。",
        ["This build does not request Accessibility, Notifications, or Microphone access during onboarding."] = "当前版本不会在首次启动时请求辅助功能、通知或麦克风权限。",
        ["Continue"] = "继续",
        ["Open Settings"] = "打开设置",
        ["Qiyu Next Island"] = "Qiyu Next 灵动岛",
        ["Module navigation"] = "模块导航",
        ["Primary action"] = "主要操作",
        ["Selected"] = "已选中",
        ["About Qiyu Next"] = "关于 Qiyu Next",
        ["Version"] = "版本",
        ["License"] = "许可证",
        ["Repository"] = "代码仓库",
        ["Check for Updates"] = "检查更新",
        ["Checking…"] = "正在检查…",
        ["Up to date"] = "已是最新版本",
        ["Update available"] = "发现新版本",
        ["Update channel not configured"] = "尚未配置更新通道",
        ["Unable to check updates"] = "无法检查更新",
        ["Open Release"] = "打开新版本",
        ["Diagnostics"] = "诊断",
        ["Copy Diagnostics"] = "复制诊断信息",
        ["Save Diagnostics…"] = "保存诊断信息…",
        ["Diagnostics copied"] = "诊断信息已复制",
        ["Diagnostics saved"] = "诊断信息已保存",
        ["Unable to save Diagnostics"] = "无法保存诊断信息",
        ["Restart"] = "重新启动",
        ["About, Updates & Diagnostics…"] = "关于、更新与诊断…",
        ["Build"] = "构建",
        ["Platform"] = "平台",
        ["Locale"] = "语言",
        ["Visible"] = "可见",
    };
}

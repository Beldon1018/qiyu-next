namespace Qiyu.Next;

internal sealed record QiyuSettingsData(
    string Dock,
    double Scale,
    string ReduceMotion,
    string Mascot,
    string Language,
    bool OnboardingCompleted,
    bool NotificationEnabled = false,
    string NotificationPreview = "full",
    bool NotificationDnd = false,
    string WeatherCity = "上海",
    bool CalendarEnabled = false,
    bool WaterRemindersEnabled = false,
    bool StandRemindersEnabled = false,
    List<string>? ModuleOrder = null,
    List<string>? ModuleEnabled = null,
    string MailHost = "",
    ushort MailPort = 993,
    string MailUsername = "",
    string MailMailbox = "INBOX");

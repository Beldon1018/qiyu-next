namespace Qiyu.Next;

internal enum IslandShape { Capsule, Notch, Minimal }

internal sealed record IslandPosition(string Display = "", bool Floating = false, double X = .5, double Y = .5);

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
    string MailMailbox = "INBOX",
    int FrameRateLimit = 60,
    bool Notch = false,
    bool MinimalNotch = false,
    IslandPosition? Placement = null);

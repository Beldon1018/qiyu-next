namespace Qiyu.Next;

internal sealed record QiyuMailAccountSettings(
    string Host,
    ushort Port,
    string Username,
    string Mailbox)
{
    public bool IsConfigured => false;
    public string CredentialAccount => "";
}

internal static class QiyuSettingsStore
{
    public static QiyuMailAccountSettings MailAccount => new("", 993, "", "INBOX");
}

internal static class WindowsMailCredentialStore
{
    public static string? LoadPassword(string account) => null;
}

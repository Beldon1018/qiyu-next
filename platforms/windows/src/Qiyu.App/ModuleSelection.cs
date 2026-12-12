namespace Qiyu.Next;

internal enum QiyuModule : uint
{
    Music = 0,
    Focus = 1,
    Tasks = 2,
    Today = 3
}

internal static class ModuleSelection
{
    public static QiyuModule Value
    {
        get
        {
            var raw = Environment.GetEnvironmentVariable("QIYU_MODULE")?.Trim().ToLowerInvariant();
            return raw switch
            {
                "focus" => QiyuModule.Focus,
                "tasks" => QiyuModule.Tasks,
                "today" => QiyuModule.Today,
                _ => QiyuModule.Music
            };
        }
    }

    public static QiyuModule Next(this QiyuModule module, bool forward = true)
    {
        var all = Enum.GetValues<QiyuModule>();
        var index = Array.IndexOf(all, module);
        var offset = forward ? 1 : all.Length - 1;
        return all[(index + offset) % all.Length];
    }

    public static string Title(this QiyuModule module) => L10n.T(module.ToString());
}

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Qiyu.Next;

internal enum QiyuModule : uint
{
    Music = 0,
    Focus = 1,
    Tasks = 2,
    Today = 3,
    Shelf = 4,
    Mail = 5
}

internal sealed record QiyuModulePreference(QiyuModule Module, bool Enabled);

internal sealed class QiyuModulePreferences
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public List<QiyuModulePreference> Modules { get; set; } = new();

    public static QiyuModulePreferences Standard => new()
    {
        Modules = Enum.GetValues<QiyuModule>()
            .Select(module => new QiyuModulePreference(
                module,
                module != QiyuModule.Shelf && module != QiyuModule.Mail))
            .ToList()
    };

    public IReadOnlyList<QiyuModule> VisibleModules
    {
        get
        {
            var visible = Normalized().Modules
                .Where(item => item.Enabled)
                .Select(item => item.Module)
                .ToList();
            return visible.Count == 0 ? new List<QiyuModule> { QiyuModule.Music } : visible;
        }
    }

    public string ToJson() => JsonSerializer.Serialize(Normalized(), JsonOptions);

    public bool IsEnabled(QiyuModule module) =>
        Normalized().Modules.FirstOrDefault(item => item.Module == module)?.Enabled == true;

    public QiyuModule SelectedModule(QiyuModule requested) =>
        VisibleModules.Contains(requested) ? requested : VisibleModules[0];

    public void SetEnabled(QiyuModule module, bool enabled)
    {
        var value = Normalized();
        var index = value.Modules.FindIndex(item => item.Module == module);
        if (index >= 0) value.Modules[index] = value.Modules[index] with { Enabled = enabled };
        CopyFrom(value.Normalized());
    }

    public void Move(QiyuModule module, int offset)
    {
        var value = Normalized();
        var index = value.Modules.FindIndex(item => item.Module == module);
        if (index < 0) return;
        var target = Math.Clamp(index + offset, 0, value.Modules.Count - 1);
        if (target == index) return;
        var item = value.Modules[index];
        value.Modules.RemoveAt(index);
        value.Modules.Insert(target, item);
        CopyFrom(value);
    }

    public QiyuModulePreferences Normalized()
    {
        var values = new List<QiyuModulePreference>();
        foreach (var preference in Modules)
        {
            if (values.All(item => item.Module != preference.Module)) values.Add(preference);
        }
        foreach (var module in Enum.GetValues<QiyuModule>())
        {
            if (values.All(item => item.Module != module))
            {
                values.Add(new QiyuModulePreference(
                    module,
                    module != QiyuModule.Shelf && module != QiyuModule.Mail));
            }
        }
        if (values.All(item => !item.Enabled))
        {
            values[0] = values[0] with { Enabled = true };
        }
        return new QiyuModulePreferences { Modules = values };
    }

    public static QiyuModulePreferences EnvironmentConfiguration(QiyuModulePreferences baseValue)
    {
        var value = baseValue.Normalized();
        var rawOrder = Environment.GetEnvironmentVariable("QIYU_MODULE_ORDER");
        if (!string.IsNullOrWhiteSpace(rawOrder))
        {
            var ordered = ParseModules(rawOrder);
            var remaining = value.Modules
                .Select(item => item.Module)
                .Where(module => !ordered.Contains(module));
            value.Modules = ordered
                .Concat(remaining)
                .Select(module => new QiyuModulePreference(
                    module,
                    value.Modules.FirstOrDefault(item => item.Module == module)?.Enabled ?? true))
                .ToList();
        }
        var rawEnabled = Environment.GetEnvironmentVariable("QIYU_MODULES");
        if (!string.IsNullOrWhiteSpace(rawEnabled))
        {
            var enabled = ParseModules(rawEnabled).ToHashSet();
            value.Modules = value.Modules
                .Select(item => item with { Enabled = enabled.Contains(item.Module) })
                .ToList();
            value = value.Normalized();
        }
        return value;
    }

    public static QiyuModule? ParseModule(string raw)
    {
        return raw.Trim().ToLowerInvariant() switch
        {
            "music" => QiyuModule.Music,
            "focus" => QiyuModule.Focus,
            "tasks" => QiyuModule.Tasks,
            "today" => QiyuModule.Today,
            "shelf" => QiyuModule.Shelf,
            "mail" => QiyuModule.Mail,
            _ => null
        };
    }

    private static List<QiyuModule> ParseModules(string raw) =>
        raw.Split(',')
            .Select(ParseModule)
            .Where(module => module is not null)
            .Select(module => module!.Value)
            .Distinct()
            .ToList();

    private void CopyFrom(QiyuModulePreferences value)
    {
        Modules = value.Modules;
    }
}

internal static class ModuleSelection
{
    public static QiyuModule Value
    {
        get
        {
            var raw = Environment.GetEnvironmentVariable("QIYU_MODULE");
            return raw is null ? QiyuModule.Music : QiyuModulePreferences.ParseModule(raw) ?? QiyuModule.Music;
        }
    }

    public static QiyuModule Next(
        this QiyuModule module,
        IReadOnlyList<QiyuModule> visibleModules,
        bool forward = true)
    {
        var visible = visibleModules.Count == 0
            ? new List<QiyuModule> { QiyuModule.Music }
            : visibleModules;
        var index = visible.IndexOf(module);
        if (index < 0) return visible[0];
        var offset = forward ? 1 : visible.Count - 1;
        return visible[(index + offset) % visible.Count];
    }

    public static string Key(this QiyuModule module) => module switch
    {
        QiyuModule.Music => "music",
        QiyuModule.Focus => "focus",
        QiyuModule.Tasks => "tasks",
        QiyuModule.Today => "today",
        QiyuModule.Shelf => "shelf",
        QiyuModule.Mail => "mail",
        _ => "music"
    };

    public static string Title(this QiyuModule module) => L10n.T(module.ToString());
}

internal static class QiyuModuleListExtensions
{
    public static int IndexOf(this IReadOnlyList<QiyuModule> modules, QiyuModule target)
    {
        for (var index = 0; index < modules.Count; index++)
        {
            if (modules[index] == target) return index;
        }
        return -1;
    }
}

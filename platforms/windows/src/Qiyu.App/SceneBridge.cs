using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal static class SceneBridge
{
    private const uint Collapsed = 0;
    private const uint Expanded = 1;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_glance_json(
        uint dock, uint locale, [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_scene_for_dock_module_localized_json(
        uint mode,
        uint dock,
        uint module,
        uint primaryActive,
        uint locale);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_scene_for_dock_module_configured_json(
        uint mode,
        uint dock,
        uint module,
        uint primaryActive,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string preferencesJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_media_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string sessionJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_media_scene_for_dock_configured_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string sessionJson,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string preferencesJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_lyrics_timeline_json(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string lrc);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_notification_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_wireless_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_telemetry_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_temporal_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_today_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_tasks_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_focus_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_shelf_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_mail_scene_for_dock_json(
        uint dock,
        uint locale,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string snapshotJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_mail_fetch_json(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string configJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_mascot_scene_json(uint dock, uint expression, double seconds);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr ptr);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint qiyu_abi_version();

    public static uint AbiVersion => qiyu_abi_version();

    public static QiyuScene Load(
        bool expanded,
        uint dock = 0,
        QiyuModule module = QiyuModule.Music,
        bool primaryActive = false,
        QiyuModulePreferences? preferences = null)
    {
        var pointer = preferences is null
            ? qiyu_scene_for_dock_module_localized_json(
                expanded ? Expanded : Collapsed,
                dock,
                (uint)module,
                primaryActive ? 1u : 0u,
                (uint)QiyuLocalization.Current)
            : qiyu_scene_for_dock_module_configured_json(
                expanded ? Expanded : Collapsed,
                dock,
                (uint)module,
                primaryActive ? 1u : 0u,
                (uint)QiyuLocalization.Current,
                preferences.ToJson());
        return Decode(pointer, "scene");
    }

    private static readonly JsonSerializerOptions GlanceOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static QiyuScene LoadGlance(uint dock, QiyuGlance snapshot) =>
        Decode(qiyu_glance_json(dock, (uint)QiyuLocalization.Current,
            JsonSerializer.Serialize(snapshot, GlanceOptions)), "glance");

    public static QiyuScene LoadMascot(
        uint dock,
        QiyuMascotExpression expression,
        double seconds)
    {
        var pointer = qiyu_mascot_scene_json(dock, (uint)expression, seconds);
        return Decode(pointer, "mascot scene");
    }

    public static QiyuScene? LoadMedia(
        uint dock,
        QiyuMediaSession session,
        QiyuModulePreferences? preferences = null)
    {
        var pointer = preferences is null
            ? qiyu_media_scene_for_dock_json(
                dock,
                (uint)QiyuLocalization.Current,
                session.ToJson())
            : qiyu_media_scene_for_dock_configured_json(
                dock,
                (uint)QiyuLocalization.Current,
                session.ToJson(),
                preferences.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static List<QiyuLyricsLine> LoadLyrics(string lrc)
    {
        var pointer = qiyu_lyrics_timeline_json(lrc);
        if (pointer == IntPtr.Zero) return new List<QiyuLyricsLine>();
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? new List<QiyuLyricsLine>()
                : JsonSerializer.Deserialize<List<QiyuLyricsLine>>(json, JsonOptions) ??
                  new List<QiyuLyricsLine>();
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadNotification(uint dock, QiyuNotificationSnapshot snapshot)
    {
        var pointer = qiyu_notification_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadWireless(uint dock, QiyuWirelessSnapshot snapshot)
    {
        var pointer = qiyu_wireless_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadTelemetry(uint dock, QiyuTelemetrySnapshot snapshot)
    {
        var pointer = qiyu_telemetry_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadTemporal(uint dock, QiyuTelemetrySnapshot snapshot)
    {
        var pointer = qiyu_temporal_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadToday(uint dock, QiyuDailySnapshot snapshot)
    {
        var pointer = qiyu_today_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadTasks(uint dock, QiyuProductivitySnapshot snapshot)
    {
        var pointer = qiyu_tasks_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadFocus(uint dock, QiyuProductivitySnapshot snapshot)
    {
        var pointer = qiyu_focus_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadShelf(uint dock, QiyuShelfSnapshot snapshot)
    {
        var pointer = qiyu_shelf_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuScene? LoadMail(uint dock, QiyuMailSnapshot snapshot)
    {
        var pointer = qiyu_mail_scene_for_dock_json(
            dock,
            (uint)QiyuLocalization.Current,
            snapshot.ToJson());
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuMailFetchResponse? MailFetch(string configJson)
    {
        var pointer = qiyu_mail_fetch_json(configJson);
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? null
                : JsonSerializer.Deserialize<QiyuMailFetchResponse>(json, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    private static QiyuScene Decode(IntPtr pointer, string label)
    {
        if (pointer == IntPtr.Zero)
        {
            throw new InvalidOperationException($"{label} JSON returned null");
        }

        try
        {
            var json = Marshal.PtrToStringUTF8(pointer)
                ?? throw new InvalidOperationException("scene JSON was not UTF-8");
            return JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions)
                ?? throw new InvalidOperationException("scene JSON did not decode");
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }
}

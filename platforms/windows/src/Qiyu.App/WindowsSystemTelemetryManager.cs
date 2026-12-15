using System.Globalization;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal sealed record QiyuTelemetrySnapshot(
    double? CpuPercent,
    double? GpuPercent,
    ulong MemoryUsedBytes,
    ulong MemoryTotalBytes,
    double NetworkRxBps,
    double NetworkTxBps,
    double? TemperatureC,
    string DateLabel,
    string LunarLabel,
    string SolarTerm)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

internal sealed class WindowsSystemTelemetryManager : IDisposable
{
    private System.Threading.Timer? _timer;
    private int _refreshing;
    private volatile bool _overviewVisible;
    private ulong _lastIdle;
    private ulong _lastKernel;
    private ulong _lastUser;
    private ulong _lastReceived;
    private ulong _lastSent;
    private DateTime _lastNetworkAt;
    private double? _cachedGpu;
    private double? _cachedTemperature;
    private DateTime _lastGpuRead = DateTime.MinValue;
    private QiyuTelemetrySnapshot? _lastPublished;

    public event Action<QiyuTelemetrySnapshot>? Changed;

    public void Start()
    {
        _timer = new System.Threading.Timer(
            _ => _ = RefreshAsync(),
            null,
            TimeSpan.Zero,
            TimeSpan.FromMinutes(1));
    }

    public void SetOverviewVisible(bool visible)
    {
        _overviewVisible = visible;
        _timer?.Change(visible ? TimeSpan.Zero : TimeSpan.FromMinutes(1),
            visible ? TimeSpan.FromSeconds(2) : TimeSpan.FromMinutes(1));
    }

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            var now = DateTime.Now;
            var labels = TemporalLabels(now);
            if (!_overviewVisible)
            {
                if (_lastPublished?.DateLabel != labels.date)
                    Publish(new QiyuTelemetrySnapshot(null, null, 0, 0, 0, 0, null,
                        labels.date, labels.lunar, labels.solarTerm));
                return;
            }
            var cpu = CpuPercent();
            var memory = Memory();
            var network = NetworkRates(now);
            if (now - _lastGpuRead >= TimeSpan.FromSeconds(5))
            {
                _lastGpuRead = now;
                (_cachedGpu, _cachedTemperature) = await Task.Run(GpuAndTemperature);
            }
            var snapshot = new QiyuTelemetrySnapshot(
                cpu,
                _cachedGpu,
                memory.used,
                memory.total,
                network.rx,
                network.tx,
                _cachedTemperature,
                labels.date,
                labels.lunar,
                labels.solarTerm);
            Publish(snapshot);
        }
        catch
        {
            // Telemetry is optional and must never affect the shell.
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    private void Publish(QiyuTelemetrySnapshot snapshot)
    {
        if (snapshot == _lastPublished) return;
        _lastPublished = snapshot;
        Changed?.Invoke(snapshot);
    }

    private double? CpuPercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;
        var idleValue = ToUInt64(idle);
        var kernelValue = ToUInt64(kernel);
        var userValue = ToUInt64(user);
        if (_lastKernel == 0 && _lastUser == 0)
        {
            _lastIdle = idleValue;
            _lastKernel = kernelValue;
            _lastUser = userValue;
            return null;
        }
        var idleDelta = idleValue - _lastIdle;
        var kernelDelta = kernelValue - _lastKernel;
        var userDelta = userValue - _lastUser;
        _lastIdle = idleValue;
        _lastKernel = kernelValue;
        _lastUser = userValue;
        var total = kernelDelta + userDelta;
        if (total == 0) return null;
        var busy = kernelDelta >= idleDelta ? kernelDelta - idleDelta + userDelta : userDelta;
        return Math.Clamp(busy * 100.0 / total, 0, 100);
    }

    private static (ulong used, ulong total) Memory()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref status)) return (0, 0);
        return (status.ullTotalPhys - status.ullAvailPhys, status.ullTotalPhys);
    }

    private (double rx, double tx) NetworkRates(DateTime now)
    {
        ulong received = 0;
        ulong sent = 0;
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }
            try
            {
                var stats = network.GetIPStatistics();
                received += (ulong)Math.Max(0, stats.BytesReceived);
                sent += (ulong)Math.Max(0, stats.BytesSent);
            }
            catch
            {
                // Some virtual adapters disappear during enumeration.
            }
        }
        if (_lastNetworkAt == default)
        {
            _lastNetworkAt = now;
            _lastReceived = received;
            _lastSent = sent;
            return (0, 0);
        }
        var elapsed = Math.Max(0.001, (now - _lastNetworkAt).TotalSeconds);
        var rx = received >= _lastReceived ? (received - _lastReceived) / elapsed : 0;
        var tx = sent >= _lastSent ? (sent - _lastSent) / elapsed : 0;
        _lastNetworkAt = now;
        _lastReceived = received;
        _lastSent = sent;
        return (rx, tx);
    }

    private static (double? usage, double? temperature) GpuAndTemperature()
    {
        double? usage = null;
        double? temperature = null;
        try
        {
            using var gpu = new ManagementObjectSearcher(
                "root\\CIMV2",
                "SELECT UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine");
            foreach (var item in gpu.Get())
            {
                var value = Convert.ToDouble(item["UtilizationPercentage"] ?? 0, CultureInfo.InvariantCulture);
                usage = Math.Max(usage ?? 0, value);
            }
        }
        catch
        {
            // Drivers frequently omit GPU performance counters.
        }
        try
        {
            using var thermal = new ManagementObjectSearcher(
                "root\\WMI",
                "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            foreach (var item in thermal.Get())
            {
                var tenthsKelvin = Convert.ToDouble(
                    item["CurrentTemperature"] ?? 0,
                    CultureInfo.InvariantCulture);
                if (tenthsKelvin > 0)
                {
                    temperature = tenthsKelvin / 10.0 - 273.15;
                    break;
                }
            }
        }
        catch
        {
            // Thermal WMI is not available on most consumer systems.
        }
        return (usage, temperature);
    }

    private static (string date, string lunar, string solarTerm) TemporalLabels(DateTime now)
    {
        var chinese = QiyuLocalization.Current == QiyuLocale.SimplifiedChinese;
        var culture = chinese ? CultureInfo.GetCultureInfo("zh-CN") : CultureInfo.GetCultureInfo("en-US");
        var date = now.ToString(chinese ? "M月d日 ddd" : "MMM d ddd", culture);
        string lunar;
        try
        {
            var calendar = new ChineseLunisolarCalendar();
            var year = calendar.GetYear(now);
            var month = calendar.GetMonth(now);
            var day = calendar.GetDayOfMonth(now);
            var leapMonth = calendar.GetLeapMonth(year);
            var isLeap = leapMonth > 0 && month >= leapMonth;
            var displayMonth = isLeap ? month - 1 : month;
            lunar = chinese
                ? $"{(isLeap ? "闰" : "")}{LunarMonth(displayMonth)}{LunarDay(day)}"
                : $"Lunar {displayMonth}/{day}";
        }
        catch
        {
            lunar = chinese ? "农历未知" : "Lunar unavailable";
        }
        return (date, lunar, SolarTerm(now, chinese));
    }

    private static string LunarMonth(int month)
    {
        var names = new[]
        {
            "正月", "二月", "三月", "四月", "五月", "六月",
            "七月", "八月", "九月", "十月", "冬月", "腊月"
        };
        return month >= 1 && month <= names.Length ? names[month - 1] : $"{month}月";
    }

    private static string LunarDay(int day)
    {
        var names = new[]
        {
            "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
            "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
            "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
        };
        return day >= 1 && day <= names.Length ? names[day - 1] : $"{day}日";
    }

    private static string SolarTerm(DateTime now, bool chinese)
    {
        var minutes = new[]
        {
            0.0, 21208, 42467, 63836, 85337, 107014, 128867, 150921, 173149, 195551,
            218072, 240693, 263343, 285989, 308563, 331033, 353350, 375494, 397447,
            419210, 440795, 462224, 483532, 504758
        };
        var names = chinese
            ? new[] { "小寒", "大寒", "立春", "雨水", "惊蛰", "春分", "清明", "谷雨", "立夏", "小满", "芒种", "夏至", "小暑", "大暑", "立秋", "处暑", "白露", "秋分", "寒露", "霜降", "立冬", "小雪", "大雪", "冬至" }
            : new[] { "Minor Cold", "Major Cold", "Start of Spring", "Rain Water", "Awakening", "Spring Equinox", "Clear and Bright", "Grain Rain", "Start of Summer", "Grain Full", "Grain in Ear", "Summer Solstice", "Minor Heat", "Major Heat", "Start of Autumn", "End of Heat", "White Dew", "Autumn Equinox", "Cold Dew", "Frost Descent", "Start of Winter", "Minor Snow", "Major Snow", "Winter Solstice" };
        var baseDate = new DateTime(1900, 1, 6, 2, 5, 0, DateTimeKind.Utc);
        var current = DateTime.MinValue;
        var currentName = chinese ? "节气未知" : "Solar term unavailable";
        foreach (var year in new[] { now.Year - 1, now.Year, now.Year + 1 })
        {
            for (var index = 0; index < minutes.Length; index++)
            {
                var term = baseDate.AddMilliseconds(
                    31_556_925_974.7 * (year - 1900) + minutes[index] * 60_000);
                if (term.ToLocalTime() <= now && term > current)
                {
                    current = term;
                    currentName = names[index];
                }
            }
        }
        return currentName;
    }

    private static ulong ToUInt64(FILETIME value) =>
        ((ulong)value.dwHighDateTime << 32) | value.dwLowDateTime;

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(
        out FILETIME idleTime,
        out FILETIME kernelTime,
        out FILETIME userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
    }
}

using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Windows.ApplicationModel.Appointments;

namespace Qiyu.Next;

internal sealed record QiyuWeatherHour(
    string Time,
    double TemperatureC,
    uint WeatherCode);

internal sealed record QiyuWeatherSnapshot(
    string Location,
    double TemperatureC,
    double ApparentC,
    double Humidity,
    double WindKph,
    double HighC,
    double LowC,
    uint WeatherCode,
    List<QiyuWeatherHour> Hourly);

internal sealed record QiyuCalendarEntry(
    string Id,
    string Title,
    string TimeLabel,
    bool AllDay);

internal sealed record QiyuCalendarSnapshot(
    bool Authorized,
    List<QiyuCalendarEntry> Entries);

internal sealed record QiyuDailySnapshot(
    QiyuWeatherSnapshot? Weather,
    QiyuCalendarSnapshot Calendar)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

internal sealed class WindowsDailyBriefingManager : IDisposable
{
    private readonly HttpClient _http = QiyuNetworkPolicy.CreateHttpClient();
    private System.Threading.Timer? _timer;
    private int _refreshing;
    private QiyuWeatherSnapshot? _weather;
    private QiyuCalendarSnapshot _calendar = new(false, new List<QiyuCalendarEntry>());
    private QiyuDailySnapshot? _lastPublished;
    private string _lastCity = "";
    private DateTime _lastCalendarRead = DateTime.MinValue;

    public event Action<QiyuDailySnapshot>? Changed;

    public void Start()
    {
        _timer = new System.Threading.Timer(
            _ => _ = RefreshAsync(),
            null,
            TimeSpan.Zero,
            TimeSpan.FromMinutes(5));
    }

    public void SettingsChanged()
    {
        _ = SettingsChangedAsync();
    }

    private async Task SettingsChangedAsync()
    {
        if (QiyuSettingsStore.WeatherCity != _lastCity)
        {
            _ = FetchWeatherAsync();
        }
        if (!QiyuSettingsStore.CalendarEnabled)
        {
            _calendar = new QiyuCalendarSnapshot(false, new List<QiyuCalendarEntry>());
            Publish();
            return;
        }
        var permission = await QiyuPermissionCenter.Shared.StatusAsync(
            QiyuPermissionKind.Calendar);
        if (permission == QiyuPermissionStatus.Authorized)
        {
            await ReadCalendarAsync();
        }
        else
        {
            _calendar = new QiyuCalendarSnapshot(false, new List<QiyuCalendarEntry>());
            Publish();
        }
    }

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            await FetchWeatherAsync();
            if (QiyuSettingsStore.CalendarEnabled)
            {
                // Periodic refresh only observes an already granted capability.
                var permission = await QiyuPermissionCenter.Shared.StatusAsync(
                    QiyuPermissionKind.Calendar);
                if (permission == QiyuPermissionStatus.Authorized)
                {
                    await ReadCalendarAsync();
                }
                else
                {
                    _calendar = new QiyuCalendarSnapshot(false, new List<QiyuCalendarEntry>());
                }
            }
            else
            {
                _calendar = new QiyuCalendarSnapshot(false, new List<QiyuCalendarEntry>());
            }
            Publish();
        }
        catch
        {
            // Daily data is optional and must not affect the shell.
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    private async Task FetchWeatherAsync()
    {
        _lastCity = QiyuSettingsStore.WeatherCity;
        var city = Uri.EscapeDataString(_lastCity);
        var geocodeUri = new Uri(
            $"https://geocoding-api.open-meteo.com/v1/search?name={city}&count=1&language=zh&format=json");
        if (!QiyuNetworkPolicy.IsAllowed(geocodeUri, QiyuNetworkPurpose.Weather)) return;
        using var geocodeResponse = await _http.GetAsync(geocodeUri);
        if (!geocodeResponse.IsSuccessStatusCode ||
            !QiyuNetworkPolicy.IsAllowed(
                geocodeResponse.RequestMessage?.RequestUri,
                QiyuNetworkPurpose.Weather))
        {
            return;
        }
        using var geocodeDocument = JsonDocument.Parse(await geocodeResponse.Content.ReadAsStringAsync());
        var results = geocodeDocument.RootElement.GetProperty("results");
        if (results.GetArrayLength() == 0) return;
        var result = results[0];
        var latitude = result.GetProperty("latitude").GetDouble();
        var longitude = result.GetProperty("longitude").GetDouble();
        var name = result.GetProperty("name").GetString() ?? _lastCity;
        var country = result.TryGetProperty("country", out var countryElement)
            ? countryElement.GetString()
            : null;
        var location = string.IsNullOrWhiteSpace(country) ? name : $"{name}, {country}";
        var forecastUrl =
            "https://api.open-meteo.com/v1/forecast" +
            $"?latitude={latitude.ToString(CultureInfo.InvariantCulture)}" +
            $"&longitude={longitude.ToString(CultureInfo.InvariantCulture)}" +
            "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m" +
            "&hourly=temperature_2m,weather_code" +
            "&daily=temperature_2m_max,temperature_2m_min" +
            "&timezone=auto&forecast_days=2";
        var forecastUri = new Uri(forecastUrl);
        if (!QiyuNetworkPolicy.IsAllowed(forecastUri, QiyuNetworkPurpose.Weather)) return;
        using var forecastResponse = await _http.GetAsync(forecastUri);
        if (!forecastResponse.IsSuccessStatusCode ||
            !QiyuNetworkPolicy.IsAllowed(
                forecastResponse.RequestMessage?.RequestUri,
                QiyuNetworkPurpose.Weather))
        {
            return;
        }
        using var forecast = JsonDocument.Parse(await forecastResponse.Content.ReadAsStringAsync());
        var current = forecast.RootElement.GetProperty("current");
        var currentTime = current.GetProperty("time").GetString() ?? "";
        var currentHour = currentTime.Length >= 13 ? currentTime[..13] : currentTime;
        var hourly = forecast.RootElement.GetProperty("hourly");
        var times = hourly.GetProperty("time");
        var temperatures = hourly.GetProperty("temperature_2m");
        var codes = hourly.GetProperty("weather_code");
        var hours = new List<QiyuWeatherHour>();
        for (var index = 0; index < times.GetArrayLength() && hours.Count < 5; index++)
        {
            var time = times[index].GetString() ?? "";
            if (time.Length < 13 || string.CompareOrdinal(time[..13], currentHour) < 0) continue;
            hours.Add(new QiyuWeatherHour(
                time.Substring(11, 5),
                temperatures[index].GetDouble(),
                codes[index].GetUInt32()));
        }
        var daily = forecast.RootElement.GetProperty("daily");
        var highs = daily.GetProperty("temperature_2m_max");
        var lows = daily.GetProperty("temperature_2m_min");
        if (highs.GetArrayLength() == 0 || lows.GetArrayLength() == 0) return;
        _weather = new QiyuWeatherSnapshot(
            location,
            current.GetProperty("temperature_2m").GetDouble(),
            current.GetProperty("apparent_temperature").GetDouble(),
            current.GetProperty("relative_humidity_2m").GetDouble(),
            current.GetProperty("wind_speed_10m").GetDouble(),
            highs[0].GetDouble(),
            lows[0].GetDouble(),
            current.GetProperty("weather_code").GetUInt32(),
            hours);
    }

    private async Task ReadCalendarAsync()
    {
        _lastCalendarRead = DateTime.UtcNow;
        try
        {
            var store = await AppointmentManager.RequestStoreAsync(
                AppointmentStoreAccessType.AllCalendarsReadOnly);
            if (store is null)
            {
                _calendar = new QiyuCalendarSnapshot(false, new List<QiyuCalendarEntry>());
                return;
            }
            var appointments = await store.FindAppointmentsAsync(
                DateTimeOffset.Now,
                TimeSpan.FromDays(7));
            var entries = appointments
                .OrderBy(appointment => appointment.StartTime)
                .Take(6)
                .Select(appointment =>
                {
                    var allDay = appointment.Duration >= TimeSpan.FromHours(23);
                    return new QiyuCalendarEntry(
                        appointment.LocalId,
                        string.IsNullOrWhiteSpace(appointment.Subject)
                            ? (QiyuLocalization.Current == QiyuLocale.SimplifiedChinese ? "未命名日程" : "Untitled event")
                            : appointment.Subject,
                        allDay
                            ? (QiyuLocalization.Current == QiyuLocale.SimplifiedChinese ? "全天" : "All day")
                            : appointment.StartTime.ToLocalTime().ToString("HH:mm"),
                        allDay);
                })
                .ToList();
            _calendar = new QiyuCalendarSnapshot(true, entries);
            QiyuPermissionCenter.Shared.RememberStatus(
                QiyuPermissionKind.Calendar, QiyuPermissionStatus.Authorized);
        }
        catch
        {
            _calendar = new QiyuCalendarSnapshot(false, new List<QiyuCalendarEntry>());
            QiyuPermissionCenter.Shared.RememberStatus(
                QiyuPermissionKind.Calendar, QiyuPermissionStatus.Denied);
        }
    }

    private void Publish()
    {
        var snapshot = new QiyuDailySnapshot(_weather, _calendar);
        if (Equals(snapshot, _lastPublished)) return;
        _lastPublished = snapshot;
        Changed?.Invoke(snapshot);
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        _http.Dispose();
    }
}

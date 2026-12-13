using System.Text.Json;
using System.Text.Json.Serialization;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace Qiyu.Next;

internal enum QiyuWirelessKind
{
    Headphones,
    Earbuds,
    Mouse,
    Keyboard,
    Speaker,
    Other
}

internal sealed record QiyuBatteryPart(
    string Id,
    string Label,
    int? Level,
    bool Charging);

internal sealed record QiyuWirelessDevice(
    string Id,
    string Name,
    QiyuWirelessKind Kind,
    bool Connected,
    string? Address,
    List<QiyuBatteryPart> BatteryParts);

internal sealed record QiyuWirelessSnapshot(
    List<QiyuWirelessDevice> Devices,
    bool BluetoothAvailable)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

internal sealed class WindowsBluetoothManager : IDisposable
{
    private System.Threading.Timer? _timer;
    private int _refreshing;
    private QiyuWirelessSnapshot? _lastPublished;

    public event Action<QiyuWirelessSnapshot>? Changed;

    public void Start()
    {
        _timer = new System.Threading.Timer(
            _ => _ = RefreshAsync(),
            null,
            TimeSpan.Zero,
            TimeSpan.FromSeconds(5));
    }

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            var adapter = await BluetoothAdapter.GetDefaultAsync();
            var available = adapter is not null;
            var devices = new List<QiyuWirelessDevice>();
            if (available)
            {
                var properties = new[]
                {
                    "System.Devices.Aep.DeviceAddress",
                    "System.Devices.BatteryLife",
                    "System.Devices.BatteryPlusCharging",
                    "System.Devices.Category",
                    "System.Devices.ModelName",
                    "System.Devices.Manufacturer"
                };
                var selector = BluetoothDevice.GetDeviceSelectorFromConnectionStatus(
                    BluetoothConnectionStatus.Connected);
                var infos = await DeviceInformation.FindAllAsync(selector, properties);
                foreach (var info in infos)
                {
                    var parts = BatteryParts(info);
                    if (parts.Count == 0)
                    {
                        var gattLevel = await ReadGattBatteryAsync(info.Id);
                        if (gattLevel is int level)
                        {
                            parts.Add(new QiyuBatteryPart("overall", "Battery", level, false));
                        }
                    }
                    var kind = DeviceKind(info.Name);
                    if (parts.Count == 0 && kind is not (QiyuWirelessKind.Headphones or QiyuWirelessKind.Earbuds)) continue;
                    devices.Add(new QiyuWirelessDevice(
                        info.Id,
                        string.IsNullOrWhiteSpace(info.Name) ? "Bluetooth Device" : info.Name,
                        kind,
                        true,
                        info.Properties.TryGetValue("System.Devices.Aep.DeviceAddress", out var address)
                            ? address?.ToString()
                            : null,
                        parts));
                }
                var audioDevices = await DeviceInformation.FindAllAsync(DeviceClass.AudioRender);
                foreach (var info in audioDevices)
                {
                    var name = info.Name ?? "";
                    var kind = DeviceKind(name);
                    if (kind is not (QiyuWirelessKind.Headphones or QiyuWirelessKind.Earbuds or QiyuWirelessKind.Speaker))
                    {
                        continue;
                    }
                    if (devices.Any(device => string.Equals(
                            device.Name,
                            name,
                            StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }
                    devices.Add(new QiyuWirelessDevice(
                        info.Id,
                        string.IsNullOrWhiteSpace(name) ? "Audio Device" : name,
                        kind,
                        true,
                        null,
                        new List<QiyuBatteryPart>()));
                }
            }
            devices = devices
                .OrderByDescending(device => device.BatteryParts.Count)
                .ToList();
            var snapshot = new QiyuWirelessSnapshot(devices, available);
            if (!Equals(snapshot, _lastPublished))
            {
                _lastPublished = snapshot;
                Changed?.Invoke(snapshot);
            }
        }
        catch
        {
            // Bluetooth is optional; an unavailable adapter must not affect the shell.
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    private static List<QiyuBatteryPart> BatteryParts(DeviceInformation info)
    {
        var result = new List<QiyuBatteryPart>();
        foreach (var pair in info.Properties)
        {
            if (!pair.Key.Contains("Battery", StringComparison.OrdinalIgnoreCase)) continue;
            var level = ParseLevel(pair.Value);
            if (level is null) continue;
            var key = pair.Key.ToLowerInvariant();
            var id = key.Contains("left") ? "left" :
                key.Contains("right") ? "right" :
                key.Contains("case") ? "case" : "overall";
            if (result.Any(part => part.Id == id)) continue;
            result.Add(new QiyuBatteryPart(
                id,
                id switch
                {
                    "left" => "L",
                    "right" => "R",
                    "case" => "Case",
                    _ => "Battery"
                },
                level,
                key.Contains("charging")));
        }
        return result
            .OrderBy(part => part.Id switch
            {
                "left" => 0,
                "right" => 1,
                "case" => 2,
                _ => 3
            })
            .ToList();
    }

    private static async Task<int?> ReadGattBatteryAsync(string deviceId)
    {
        BluetoothLEDevice? device = null;
        try
        {
            device = await BluetoothLEDevice.FromIdAsync(deviceId);
            if (device is null) return null;
            var serviceUuid = new Guid("0000180f-0000-1000-8000-00805f9b34fb");
            var characteristicUuid = new Guid("00002a19-0000-1000-8000-00805f9b34fb");
            var services = await device.GetGattServicesForUuidAsync(
                serviceUuid,
                BluetoothCacheMode.Uncached);
            var service = services.Services.FirstOrDefault();
            if (service is null) return null;
            var characteristics = await service.GetCharacteristicsForUuidAsync(
                characteristicUuid,
                BluetoothCacheMode.Uncached);
            var characteristic = characteristics.Characteristics.FirstOrDefault();
            if (characteristic is null) return null;
            var read = await characteristic.ReadValueAsync(BluetoothCacheMode.Uncached);
            if (read.Status != GattCommunicationStatus.Success) return null;
            var reader = Windows.Storage.Streams.DataReader.FromBuffer(read.Value);
            return reader.ReadByte();
        }
        catch
        {
            return null;
        }
        finally
        {
            device?.Dispose();
        }
    }

    private static int? ParseLevel(object? value)
    {
        if (value is null) return null;
        if (value is string text)
        {
            var digits = new string(text.Where(char.IsDigit).ToArray());
            return int.TryParse(digits, out var parsed) ? Math.Clamp(parsed, 0, 100) : null;
        }
        try
        {
            return Math.Clamp(Convert.ToInt32(value), 0, 100);
        }
        catch
        {
            return null;
        }
    }

    private static QiyuWirelessKind DeviceKind(string name)
    {
        var value = name.ToLowerInvariant();
        if (value.Contains("airpods") || value.Contains("buds") || value.Contains("耳机")) return QiyuWirelessKind.Earbuds;
        if (value.Contains("headphone") || value.Contains("headset") || value.Contains("助听器")) return QiyuWirelessKind.Headphones;
        if (value.Contains("mouse") || value.Contains("鼠标")) return QiyuWirelessKind.Mouse;
        if (value.Contains("keyboard") || value.Contains("键盘")) return QiyuWirelessKind.Keyboard;
        if (value.Contains("speaker") || value.Contains("音箱")) return QiyuWirelessKind.Speaker;
        return QiyuWirelessKind.Other;
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
    }
}

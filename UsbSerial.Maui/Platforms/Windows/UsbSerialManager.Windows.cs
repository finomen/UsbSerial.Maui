using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Windows.Devices.Enumeration;
using Windows.Devices.SerialCommunication;
using UsbSerial.Maui.SerialPort;

namespace UsbSerial.Maui;

internal sealed partial class UsbSerialManager
{
    private const string PortNameKey = "System.DeviceInterface.Serial.PortName";
    private const string VendorIdKey = "System.DeviceInterface.Serial.UsbVendorId";
    private const string ProductIdKey = "System.DeviceInterface.Serial.UsbProductId";
    private const string InstanceIdKey = "System.Devices.DeviceInstanceId";
    private const string InterfaceEnabledKey = "System.Devices.InterfaceEnabled";

    private static readonly TimeSpan InitialEnumerationTimeout = TimeSpan.FromSeconds(10);
    private static readonly string[] WatchedProperties = [PortNameKey, VendorIdKey, ProductIdKey, InstanceIdKey];

    private readonly ManualResetEventSlim _initialEnumerationDone = new();
    private DeviceWatcher? _watcher;

    private partial void StartMonitoring()
    {
        var watcher = DeviceInformation.CreateWatcher(SerialDevice.GetDeviceSelector(), WatchedProperties);
        watcher.Added += OnWatcherAdded;
        watcher.Removed += OnWatcherRemoved;
        watcher.Updated += OnWatcherUpdated;
        watcher.EnumerationCompleted += OnWatcherEnumerationDone;
        watcher.Stopped += OnWatcherEnumerationDone;
        _watcher = watcher;
        watcher.Start();
        _initialEnumerationDone.Wait(InitialEnumerationTimeout);
    }

    private partial void StopMonitoring()
    {
        if (_watcher is not { } watcher)
        {
            return;
        }

        watcher.Added -= OnWatcherAdded;
        watcher.Removed -= OnWatcherRemoved;
        watcher.Updated -= OnWatcherUpdated;
        watcher.EnumerationCompleted -= OnWatcherEnumerationDone;
        watcher.Stopped -= OnWatcherEnumerationDone;
        if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
        {
            watcher.Stop();
        }

        _watcher = null;
        _initialEnumerationDone.Dispose();
    }

    private void OnWatcherAdded(DeviceWatcher sender, DeviceInformation info)
    {
        if (CreateInfo(info) is { } device)
        {
            AddDevice(device);
        }
    }

    private void OnWatcherRemoved(DeviceWatcher sender, DeviceInformationUpdate update) =>
        RemoveDevices(d => d.Id == update.Id);

    private void OnWatcherUpdated(DeviceWatcher sender, DeviceInformationUpdate update)
    {
        if (update.Properties.TryGetValue(InterfaceEnabledKey, out var enabled) && enabled is false)
        {
            RemoveDevices(d => d.Id == update.Id);
        }
    }

    private void OnWatcherEnumerationDone(DeviceWatcher sender, object args) => _initialEnumerationDone.Set();

    private static UsbSerialDeviceInfo? CreateInfo(DeviceInformation info)
    {
        var instanceId = GetString(info.Properties, InstanceIdKey);
        var portName = GetString(info.Properties, PortNameKey) ??
                       ReadDeviceRegistryValue(instanceId, "Device Parameters", "PortName");
        if (string.IsNullOrEmpty(portName))
        {
            return null;
        }

        var (vendorId, productId) = ParseUsbIds(instanceId);
        var (serialNumber, portNumber) = ParseInstanceId(instanceId);

        return new UsbSerialDeviceInfo(info.Id, portName, GetInt(info.Properties, VendorIdKey) ?? vendorId,
            GetInt(info.Properties, ProductIdKey) ?? productId, serialNumber, ReadInfValue(instanceId, "Mfg"),
            ReadInfValue(instanceId, "DeviceDesc") ?? (string.IsNullOrWhiteSpace(info.Name) ? null : info.Name),
            portNumber);
    }

    private partial Task<UsbSerialConnection> OpenCoreAsync(UsbSerialDeviceInfo device, SerialPortSettings settings,
        CancellationToken cancellationToken)
    {
        if (device.PortName is not { Length: > 0 } portName)
        {
            throw new ArgumentException("The device has no COM port name.", nameof(device));
        }

        return Task.Run<UsbSerialConnection>(() => SerialPortConnection.Open(device, portName, settings),
            cancellationToken);
    }

    private static string? ReadInfValue(string? instanceId, string name)
    {
        if (ReadDeviceRegistryValue(instanceId, null, name) is not { } value)
        {
            return null;
        }

        var text = value[(value.LastIndexOf(';') + 1)..].Trim();
        return text.Length == 0 || text.StartsWith('@') ? null : text;
    }

    private static string? ReadDeviceRegistryValue(string? instanceId, string? subKey, string name)
    {
        if (string.IsNullOrEmpty(instanceId))
        {
            return null;
        }

        try
        {
            var path = subKey is null
                ? $@"SYSTEM\CurrentControlSet\Enum\{instanceId}"
                : $@"SYSTEM\CurrentControlSet\Enum\{instanceId}\{subKey}";
            using var key = Registry.LocalMachine.OpenSubKey(path);
            return key?.GetValue(name) as string;
        }
        catch (Exception ex) when
            (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    private static (int? VendorId, int? ProductId) ParseUsbIds(string? instanceId)
    {
        var match = instanceId is null ? null : UsbIdPattern().Match(instanceId);
        return match is { Success: true }
            ? (int.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                int.Parse(match.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            : (null, null);
    }

    private static (string? SerialNumber, int PortNumber) ParseInstanceId(string? instanceId)
    {
        var segments = instanceId?.Split('\\');
        if (segments is not { Length: >= 3 })
        {
            return (null, 0);
        }

        if (segments[0].Equals("FTDIBUS", StringComparison.OrdinalIgnoreCase))
        {
            var parts = segments[1].Split('+');
            if (parts.Length >= 3 && parts[2].Length > 1)
            {
                var channel = char.ToUpperInvariant(parts[2][^1]);
                return channel is >= 'A' and <= 'H' ? (parts[2][..^1], channel - 'A') : (parts[2], 0);
            }

            return (null, 0);
        }

        if (!segments[0].Equals("USB", StringComparison.OrdinalIgnoreCase))
        {
            return (null, 0);
        }

        var serial = segments[2];
        return serial.Contains('&') || serial.Length == 0 ? (null, 0) : (serial, 0);
    }

    private static string? GetString(IReadOnlyDictionary<string, object> properties, string key) =>
        properties.TryGetValue(key, out var value) && value is string { Length: > 0 } text ? text : null;

    private static int? GetInt(IReadOnlyDictionary<string, object> properties, string key) =>
        properties.TryGetValue(key, out var value) && value is IConvertible convertible
            ? convertible.ToInt32(CultureInfo.InvariantCulture)
            : null;

    [GeneratedRegex(@"VID_([0-9A-F]{4})[&+]PID_([0-9A-F]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsbIdPattern();
}
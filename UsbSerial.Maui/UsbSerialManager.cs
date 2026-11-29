using System.Collections.ObjectModel;
using System.Runtime.InteropServices;

namespace UsbSerial.Maui;

internal sealed partial class UsbSerialManager : IUsbSerialManager, IDisposable
{
    private readonly ObservableCollection<UsbSerialDeviceInfo> _devices = [];
    private readonly Lock _stateLock = new();
    private IDispatcher? _dispatcher;
    private bool _disposed;
    private bool _initialized;

    public UsbSerialManager()
    {
        Devices = new ReadOnlyObservableCollection<UsbSerialDeviceInfo>(_devices);
    }

    public void Dispose()
    {
        lock (_stateLock)
        {
            if (_disposed) return;

            _disposed = true;
            if (_initialized) StopMonitoring();
        }
    }

    public ReadOnlyObservableCollection<UsbSerialDeviceInfo> Devices { get; }

    public async Task<UsbSerialConnection> OpenAsync(UsbSerialDeviceInfo device, SerialPortSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        settings ??= new SerialPortSettings();
        cancellationToken.ThrowIfCancellationRequested();

        return await OpenCoreAsync(device, settings, cancellationToken).ConfigureAwait(false);
    }

    public void Initialize()
    {
        lock (_stateLock)
        {
            if (_initialized || _disposed) return;

            StartMonitoring();
            _dispatcher = TryGetDispatcher(Dispatcher.GetForCurrentThread);
            _initialized = true;
        }
    }

    private void AddDevice(UsbSerialDeviceInfo device)
    {
        Update(() =>
        {
            var index = IndexOf(device.Id);
            if (index < 0)
                _devices.Add(device);
            else if (_devices[index] != device) _devices[index] = device;
        });
    }

    private void RemoveDevices(Func<UsbSerialDeviceInfo, bool> match)
    {
        Update(() =>
        {
            for (var i = _devices.Count - 1; i >= 0; i--)
                if (match(_devices[i]))
                    _devices.RemoveAt(i);
        });
    }

    private void Update(Action change)
    {
        var dispatcher = _initialized
            ? _dispatcher ?? TryGetDispatcher(static () => Application.Current?.Dispatcher)
            : null;

        if (dispatcher is { IsDispatchRequired: true })
        {
            dispatcher.Dispatch(change);
            return;
        }

        lock (_devices)
        {
            change();
        }
    }

    private int IndexOf(string id)
    {
        for (var i = 0; i < _devices.Count; i++)
            if (string.Equals(_devices[i].Id, id, StringComparison.Ordinal))
                return i;

        return -1;
    }

    private static IDispatcher? TryGetDispatcher(Func<IDispatcher?> getter)
    {
        try
        {
            return getter();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or TypeInitializationException)
        {
            return null;
        }
    }

    private partial Task<UsbSerialConnection> OpenCoreAsync(UsbSerialDeviceInfo device, SerialPortSettings settings,
        CancellationToken cancellationToken);

    private partial void StartMonitoring();

    private partial void StopMonitoring();
}
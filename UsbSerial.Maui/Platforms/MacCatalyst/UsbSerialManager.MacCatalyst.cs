using System.Runtime.InteropServices;
using CoreFoundation;
using UsbSerial.Maui.SerialPort;

namespace UsbSerial.Maui;

internal sealed partial class UsbSerialManager
{
    private readonly Dictionary<ulong, string> _deviceIdsByEntry = [];
    private uint _matchedIterator;
    private GCHandle _notificationHandle;
    private IntPtr _notificationPort;
    private DispatchQueue? _notificationQueue;
    private uint _terminatedIterator;

    private partial void StartMonitoring()
    {
        var queue = new DispatchQueue("UsbSerial.Maui.DeviceMonitor");
        _notificationQueue = queue;
        queue.DispatchSync(RegisterNotifications);
    }

    private partial void StopMonitoring()
    {
        if (_notificationQueue is not { } queue)
        {
            return;
        }

        queue.DispatchSync(ReleaseNotifications);
        queue.Dispose();
        _notificationQueue = null;
    }

    private partial Task<UsbSerialConnection> OpenCoreAsync(UsbSerialDeviceInfo device, SerialPortSettings settings,
        CancellationToken cancellationToken) =>
        Task.Run<UsbSerialConnection>(() => SerialPortConnection.Open(device, device.Id, settings), cancellationToken);

    private unsafe void RegisterNotifications()
    {
        _notificationPort = IOKit.IONotificationPortCreate(0);
        if (_notificationPort == IntPtr.Zero || _notificationQueue is not { } queue)
        {
            return;
        }

        IOKit.IONotificationPortSetDispatchQueue(_notificationPort, queue.Handle);
        _notificationHandle = GCHandle.Alloc(this, GCHandleType.Weak);
        var refCon = GCHandle.ToIntPtr(_notificationHandle);

        if (AddNotification(IOKit.FirstMatchNotification, &OnServicesMatchedNotification, refCon) is var matched
            and not 0)
        {
            _matchedIterator = matched;
            OnServicesMatched(matched);
        }

        if (AddNotification(IOKit.TerminatedNotification, &OnServicesTerminatedNotification, refCon) is var terminated
            and not 0)
        {
            _terminatedIterator = terminated;
            OnServicesTerminated(terminated);
        }
    }

    private void ReleaseNotifications()
    {
        if (_matchedIterator != 0)
        {
            IOKit.IOObjectRelease(_matchedIterator);
            _matchedIterator = 0;
        }

        if (_terminatedIterator != 0)
        {
            IOKit.IOObjectRelease(_terminatedIterator);
            _terminatedIterator = 0;
        }

        if (_notificationPort != IntPtr.Zero)
        {
            IOKit.IONotificationPortDestroy(_notificationPort);
            _notificationPort = IntPtr.Zero;
        }

        if (_notificationHandle.IsAllocated)
        {
            _notificationHandle.Free();
        }
    }

    private unsafe uint AddNotification(string type, delegate* unmanaged<IntPtr, uint, void> callback, IntPtr refCon)
    {
        var matching = IOKit.IOServiceMatching(IOKit.SerialBsdServiceClass);
        return matching != IntPtr.Zero &&
               IOKit.IOServiceAddMatchingNotification(_notificationPort, type, matching, callback, refCon,
                   out var iterator) == 0
            ? iterator
            : 0;
    }

    private void OnServicesMatched(uint iterator) =>
        IOKit.ForEach(iterator, service =>
        {
            if (CreateInfo(service) is { } device &&
                IOKit.IORegistryEntryGetRegistryEntryID(service, out var entryId) == 0)
            {
                _deviceIdsByEntry[entryId] = device.Id;
                AddDevice(device);
            }
        });

    private void OnServicesTerminated(uint iterator) =>
        IOKit.ForEach(iterator, service =>
        {
            if (IOKit.IORegistryEntryGetRegistryEntryID(service, out var entryId) == 0 &&
                _deviceIdsByEntry.Remove(entryId, out var id))
            {
                RemoveDevices(d => d.Id == id);
            }
        });

    [UnmanagedCallersOnly]
    private static void OnServicesMatchedNotification(IntPtr refCon, uint iterator)
    {
        if (GCHandle.FromIntPtr(refCon).Target is UsbSerialManager manager)
        {
            manager.OnServicesMatched(iterator);
        }
        else
        {
            IOKit.ForEach(iterator, static _ => { });
        }
    }

    [UnmanagedCallersOnly]
    private static void OnServicesTerminatedNotification(IntPtr refCon, uint iterator)
    {
        if (GCHandle.FromIntPtr(refCon).Target is UsbSerialManager manager)
        {
            manager.OnServicesTerminated(iterator);
        }
        else
        {
            IOKit.ForEach(iterator, static _ => { });
        }
    }

    private static UsbSerialDeviceInfo? CreateInfo(uint service) =>
        IOKit.GetString(service, "IOCalloutDevice", searchParents: false) is { Length: > 0 } path
            ? new UsbSerialDeviceInfo(path, path, IOKit.GetInt(service, "idVendor", searchParents: true),
                IOKit.GetInt(service, "idProduct", searchParents: true),
                IOKit.GetString(service, "USB Serial Number", searchParents: true),
                IOKit.GetString(service, "USB Vendor Name", searchParents: true),
                IOKit.GetString(service, "USB Product Name", searchParents: true), 0)
            : null;
}
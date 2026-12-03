using Android.App;
using Android.Content;
using Android.Hardware.Usb;
using Java.Lang;
using UsbSerialForAndroid.Net;
using UsbSerialForAndroid.Net.Drivers;
using UsbSerialForAndroid.Net.Enums;
using AndroidApplication = Android.App.Application;

namespace UsbSerial.Maui;

internal sealed partial class UsbSerialManager
{
    private UsbBroadcastReceiver? _attachmentReceiver;

    private partial void StartMonitoring()
    {
        var filter = new IntentFilter();
        filter.AddAction(UsbManager.ActionUsbDeviceAttached);
        filter.AddAction(UsbManager.ActionUsbDeviceDetached);
        _attachmentReceiver = new UsbBroadcastReceiver(OnUsbBroadcast);
        AndroidApplication.Context.RegisterReceiver(_attachmentReceiver, filter, ReceiverFlags.NotExported);

        if (AndroidApplication.Context.GetSystemService(Context.UsbService) is UsbManager manager &&
            manager.DeviceList is { } devices)
            foreach (var usbDevice in devices.Values)
                AddPorts(usbDevice);
    }

    private partial void StopMonitoring()
    {
        if (_attachmentReceiver is null) return;

        AndroidApplication.Context.UnregisterReceiver(_attachmentReceiver);
        _attachmentReceiver.Dispose();
        _attachmentReceiver = null;
    }

    private void OnUsbBroadcast(Intent intent, UsbDevice usbDevice)
    {
        if (intent.Action == UsbManager.ActionUsbDeviceDetached)
        {
            var prefix = usbDevice.DeviceName + "#";
            RemoveDevices(d => d.Id.StartsWith(prefix, StringComparison.Ordinal));
        }
        else
        {
            AddPorts(usbDevice);
        }
    }

    private void AddPorts(UsbDevice usbDevice)
    {
        if (!IsSupported(usbDevice)) return;

        for (var port = 0; port < GetPortCount(usbDevice); port++) AddDevice(CreateInfo(usbDevice, port));
    }

    private async partial Task<UsbSerialConnection> OpenCoreAsync(UsbSerialDeviceInfo device,
        SerialPortSettings settings, CancellationToken cancellationToken)
    {
        var manager = AndroidApplication.Context.GetSystemService(Context.UsbService) as UsbManager ??
                      throw new PlatformNotSupportedException("USB host mode is not available on this device.");

        var usbDevice = FindDevice(manager, device);
        if (!manager.HasPermission(usbDevice))
        {
            if (!await RequestPermissionAsync(manager, usbDevice, cancellationToken).ConfigureAwait(false))
                throw new UnauthorizedAccessException($"USB permission for {device.DisplayName} was denied.");

            device = CreateInfo(usbDevice, device.PortNumber);
            AddDevice(device);
        }

        return await AndroidUsbSerialConnection.OpenAsync(CreateDriver(usbDevice), device, settings)
            .ConfigureAwait(false);
    }

    private static async Task<bool> RequestPermissionAsync(UsbManager manager, UsbDevice usbDevice,
        CancellationToken cancellationToken)
    {
        var context = AndroidApplication.Context;
        var action = context.PackageName + ".USB_PERMISSION";
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var receiver = new UsbBroadcastReceiver((intent, device) =>
        {
            if (device.DeviceId == usbDevice.DeviceId)
                result.TrySetResult(intent.GetBooleanExtra(UsbManager.ExtraPermissionGranted, false));
        });

        context.RegisterReceiver(receiver, new IntentFilter(action), ReceiverFlags.NotExported);
        try
        {
            var intent = new Intent(action).SetPackage(context.PackageName);
            using var pendingIntent = PendingIntent.GetBroadcast(context, usbDevice.DeviceId, intent,
                PendingIntentFlags.Mutable | PendingIntentFlags.UpdateCurrent);
            manager.RequestPermission(usbDevice, pendingIntent);
            return await result.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            context.UnregisterReceiver(receiver);
        }
    }

    private static UsbDevice FindDevice(UsbManager manager, UsbSerialDeviceInfo device)
    {
        return manager.DeviceList?.Values.FirstOrDefault(d => device.Id == CreateId(d, device.PortNumber)) ??
               throw new IOException($"Device {device.DisplayName} is no longer connected.");
    }

    private static bool IsSupported(UsbDevice usbDevice)
    {
        return UsbDriverFactory.HasSupportedDriver(usbDevice.VendorId, usbDevice.ProductId) ||
               HasCdcInterface(usbDevice);
    }

    private static UsbDriverBase CreateDriver(UsbDevice usbDevice)
    {
        return UsbDriverFactory.HasSupportedDriver(usbDevice.VendorId, usbDevice.ProductId)
            ? UsbDriverFactory.UsbDriverDict.CreateUsbDriver(usbDevice)
            : new CdcAcmSerialDriver(usbDevice);
    }

    private static bool HasCdcInterface(UsbDevice usbDevice)
    {
        for (var i = 0; i < usbDevice.InterfaceCount; i++)
            if (usbDevice.GetInterface(i).InterfaceClass == UsbClass.Comm)
                return true;

        return false;
    }

    private static int GetPortCount(UsbDevice usbDevice)
    {
        return usbDevice.VendorId is (int)VendorIds.FTDI or (int)VendorIds.SiliconLabs ? usbDevice.InterfaceCount : 1;
    }

    private static string CreateId(UsbDevice usbDevice, int port)
    {
        return $"{usbDevice.DeviceName}#{port}";
    }

    private static UsbSerialDeviceInfo CreateInfo(UsbDevice usbDevice, int port)
    {
        return new UsbSerialDeviceInfo(CreateId(usbDevice, port), null, usbDevice.VendorId, usbDevice.ProductId,
            TryGet(() => usbDevice.SerialNumber), TryGet(() => usbDevice.ManufacturerName),
            TryGet(() => usbDevice.ProductName), port);
    }

    private static string? TryGet(Func<string?> getter)
    {
        try
        {
            return getter() is { Length: > 0 } value ? value : null;
        }
        catch (SecurityException)
        {
            return null;
        }
    }

    private sealed class UsbBroadcastReceiver(Action<Intent, UsbDevice> onReceive) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent?.GetParcelableExtra(UsbManager.ExtraDevice, Class.FromType(typeof(UsbDevice))) is UsbDevice
                usbDevice) onReceive(intent, usbDevice);
        }
    }
}
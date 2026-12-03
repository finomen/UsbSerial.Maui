using System.Collections.ObjectModel;

namespace UsbSerial.Maui;

/// <summary>
///     Lists and opens USB serial devices. Registered by <see cref="MauiAppBuilderExtensions.UseUsbSerial" />.
/// </summary>
public interface IUsbSerialManager
{
    /// <summary>
    ///     Gets the connected serial devices, updated on the UI thread as devices are connected and disconnected.
    /// </summary>
    ReadOnlyObservableCollection<UsbSerialDeviceInfo> Devices { get; }

    /// <summary>
    ///     Opens a serial device. On Android, asks the user for USB permission if needed.
    /// </summary>
    /// <param name="device">Device from <see cref="Devices" />.</param>
    /// <param name="settings">Line parameters; <see langword="null" /> uses the defaults.</param>
    /// <param name="cancellationToken">Cancels opening, including a pending permission request.</param>
    /// <returns>An open connection. Dispose it to close the device.</returns>
    /// <exception cref="NotSupportedException">
    ///     A value in <paramref name="settings" /> is not supported on the current
    ///     platform.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">Access to the device was denied or the device is in use.</exception>
    /// <exception cref="IOException">The device is no longer connected or could not be configured.</exception>
    Task<UsbSerialConnection> OpenAsync(UsbSerialDeviceInfo device, SerialPortSettings? settings = null,
        CancellationToken cancellationToken = default);
}
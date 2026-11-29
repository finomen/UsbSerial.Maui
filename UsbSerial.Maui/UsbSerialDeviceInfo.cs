namespace UsbSerial.Maui;

/// <summary>
///     Describes a connected serial device listed in <see cref="IUsbSerialManager.Devices" />.
/// </summary>
/// <param name="Id">
///     Platform-specific identifier used to open the device: the device interface path on Windows,
///     the USB device name with port index on Android, and the call-out device path on Mac Catalyst.
/// </param>
/// <param name="PortName">
///     Operating system port name, such as <c>COM3</c> on Windows or <c>/dev/cu.usbserial-A50285BI</c> on Mac Catalyst;
///     <see langword="null" /> on Android, where devices are accessed directly over USB.
/// </param>
/// <param name="VendorId">USB vendor ID, or <see langword="null" /> when the port is not backed by a USB device.</param>
/// <param name="ProductId">USB product ID, or <see langword="null" /> when the port is not backed by a USB device.</param>
/// <param name="SerialNumber">
///     USB serial number, or <see langword="null" /> when unavailable. On Android 10 and later it is only available once
///     USB permission has been granted.
/// </param>
/// <param name="Manufacturer">
///     Manufacturer name reported by the device or driver, or <see langword="null" /> when
///     unavailable.
/// </param>
/// <param name="ProductName">Product name reported by the device or driver, or <see langword="null" /> when unavailable.</param>
/// <param name="PortNumber">
///     Zero-based index of the serial interface on multi-port devices such as FT2232 or FT4232 where the platform reports
///     it; otherwise 0.
/// </param>
public sealed record UsbSerialDeviceInfo(
    string Id,
    string? PortName,
    int? VendorId,
    int? ProductId,
    string? SerialNumber,
    string? Manufacturer,
    string? ProductName,
    int PortNumber)
{
    /// <summary>
    ///     Gets a human-readable name combining the product name and port name when available.
    /// </summary>
    public string DisplayName
    {
        get
        {
            var name = ProductName ?? Manufacturer ??
                (VendorId is { } vid && ProductId is { } pid ? $"USB {vid:X4}:{pid:X4}" : null);
            return (name, PortName) switch
            {
                (null, null) => Id,
                (null, _) => PortName,
                (_, null) => PortNumber > 0 ? $"{name} #{PortNumber}" : name,
                _ when name.Contains(PortName, StringComparison.OrdinalIgnoreCase) => name,
                _ => $"{name} ({PortName})"
            };
        }
    }

    /// <summary>
    ///     Returns <see cref="DisplayName" />.
    /// </summary>
    /// <returns>The display name of the device.</returns>
    public override string ToString()
    {
        return DisplayName;
    }
}
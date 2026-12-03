using System.IO.Ports;
using UsbSerialForAndroid.Net.Drivers;
using DriverParity = UsbSerialForAndroid.Net.Enums.Parity;
using DriverStopBits = UsbSerialForAndroid.Net.Enums.StopBits;

namespace UsbSerial.Maui;

internal sealed class AndroidUsbSerialConnection(
    UsbSerialDeviceInfo device,
    SerialPortSettings settings,
    UsbDriverBase driver) : UsbSerialConnection(device, settings)
{
    public override bool IsOpen => driver.Connected;

    public static async Task<AndroidUsbSerialConnection> OpenAsync(UsbDriverBase driver, UsbSerialDeviceInfo device,
        SerialPortSettings settings)
    {
        try
        {
            driver.UsbInterfaceIndex = device.PortNumber;
            await driver.OpenAsync(settings.BaudRate, (byte)settings.DataBits, settings.StopBits switch
            {
                StopBits.Two => DriverStopBits.Two,
                _ => DriverStopBits.One
            }, settings.Parity switch
            {
                Parity.Odd => DriverParity.Odd,
                Parity.Even => DriverParity.Even,
                _ => DriverParity.None
            });
            driver.SetDtrEnabled(false);
            driver.SetRtsEnabled(false);
            return new AndroidUsbSerialConnection(device, settings, driver);
        }
        catch (Exception ex)
        {
            throw ex as IOException ?? new IOException($"Failed to open {device.DisplayName}.", ex);
        }
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var array = new byte[buffer.Length];
        var count = await driver.ReadAsync(array, 0, array.Length, cancellationToken);
        array.AsSpan(0, count).CopyTo(buffer.Span);
        return count;
    }

    public override async ValueTask
        WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        var array = data.ToArray();
        await driver.WriteAsync(array, 0, array.Length, cancellationToken).ConfigureAwait(false);
    }

    public override async ValueTask CloseAsync()
    {
        await driver.CloseAsync();
    }

    public new async ValueTask DisposeAsync()
    {
        await driver.DisposeAsync();
        await base.DisposeAsync();
    }
}
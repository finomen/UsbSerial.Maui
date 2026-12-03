using System.IO.Ports;

namespace UsbSerial.Maui.SerialPort;

internal sealed class SerialPortConnection(
    UsbSerialDeviceInfo device,
    SerialPortSettings settings,
    System.IO.Ports.SerialPort port) : UsbSerialConnection(device, settings)
{
    public override bool IsOpen => port.IsOpen;

    public static SerialPortConnection Open(UsbSerialDeviceInfo device, string portName, SerialPortSettings settings)
    {
        var port = new System.IO.Ports.SerialPort(portName, settings.BaudRate, settings.Parity, settings.DataBits, settings.StopBits);

        try
        {
            port.Open();
            port.DiscardInBuffer();
            return new SerialPortConnection(device, settings, port);
        }
        catch
        {
            port.Dispose();
            throw;
        }
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return await port.BaseStream.ReadAsync(buffer, cancellationToken);
    }

    public override async ValueTask
        WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        await port.BaseStream.WriteAsync(data, cancellationToken).AsTask();
    }

    public override ValueTask CloseAsync()
    {
        port.Close();
        return ValueTask.CompletedTask;
    }

    public new async ValueTask DisposeAsync()
    {
        port.Dispose();
        await base.DisposeAsync();
    }
}
using System.IO.Ports;

namespace UsbSerial.Maui;

/// <summary>
///     Line parameters applied when a serial device is opened.
/// </summary>
public sealed record SerialPortSettings
{
    /// <summary>
    ///     Gets the baud rate in bits per second. Defaults to 9600.
    /// </summary>
    public int BaudRate
    {
        get;
        init =>
            field = value > 0
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, "Baud rate must be greater than zero.");
    } = 9600;

    /// <summary>
    ///     Gets the number of data bits per character, from 5 to 8. Defaults to 8.
    /// </summary>
    public int DataBits
    {
        get;
        init =>
            field = value is >= 5 and <= 8
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, "Data bits must be between 5 and 8.");
    } = 8;

    /// <summary>
    ///     Gets the parity scheme. Defaults to <see cref="System.IO.Ports.Parity.None" />.
    /// </summary>
    public Parity Parity { get; init; } = Parity.None;

    /// <summary>
    ///     Gets the number of stop bits. Defaults to <see cref="System.IO.Ports.StopBits.One" />.
    /// </summary>
    public StopBits StopBits { get; init; } = StopBits.One;
}
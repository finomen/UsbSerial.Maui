namespace UsbSerial.Maui;

/// <summary>
///     An open serial device. Received data is buffered in the background until read.
///     One read and one write can run at the same time.
/// </summary>
public abstract class UsbSerialConnection(UsbSerialDeviceInfo device, SerialPortSettings settings)
    : IAsyncDisposable, IDisposable
{
    private Stream? _stream;

    /// <summary>is open</summary>
    public abstract bool IsOpen { get; }

    /// <summary>Gets the device this connection was opened for.</summary>
    public UsbSerialDeviceInfo Device { get; } = device;

    /// <summary>Gets the line parameters the device was opened with.</summary>
    public SerialPortSettings Settings { get; } = settings;

    /// <summary>Closes the device. Equivalent to <see cref="CloseAsync" />.</summary>
    /// <returns>A task that completes when the device has been released.</returns>
    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return CloseAsync();
    }

    /// <summary>Closes the device, blocking until it has been released.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
        CloseAsync().AsTask().GetAwaiter().GetResult();
    }

    /// <summary>Reads received bytes, waiting until at least one byte is available.</summary>
    /// <param name="buffer">Destination buffer.</param>
    /// <param name="cancellationToken">Cancels waiting; no data is lost.</param>
    /// <returns>Number of bytes read; 0 if the connection was closed while waiting.</returns>
    /// <exception cref="ObjectDisposedException">The connection has been closed.</exception>
    /// <exception cref="IOException">The device was disconnected or reported an error.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
    public abstract ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default);

    /// <summary>Writes all bytes to the device.</summary>
    /// <param name="data">Bytes to send.</param>
    /// <param name="cancellationToken">Cancels the write; part of the data may already have been sent.</param>
    /// <returns>A task that completes when the data has been passed to the driver.</returns>
    /// <exception cref="ObjectDisposedException">The connection has been closed.</exception>
    /// <exception cref="IOException">The device was disconnected or reported an error.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
    public abstract ValueTask WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default);

    /// <summary>Returns a stream over this connection. Disposing the stream does not close the connection.</summary>
    /// <returns>A non-seekable stream.</returns>
    public Stream GetStream()
    {
        return _stream ??= new UsbSerialStream(this);
    }

    /// <summary>Closes the device. Pending reads return 0.</summary>
    /// <returns>A task that completes when the device has been released.</returns>
    public abstract ValueTask CloseAsync();
}
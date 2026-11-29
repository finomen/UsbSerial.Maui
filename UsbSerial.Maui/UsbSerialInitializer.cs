namespace UsbSerial.Maui;

internal sealed class UsbSerialInitializer : IMauiInitializeService
{
    public void Initialize(IServiceProvider services)
    {
        if (services.GetRequiredService<IUsbSerialManager>() is UsbSerialManager manager) manager.Initialize();
    }
}
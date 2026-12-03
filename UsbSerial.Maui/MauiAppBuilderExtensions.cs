using Microsoft.Extensions.DependencyInjection.Extensions;

namespace UsbSerial.Maui;

/// <summary>
///     Registers USB serial services with a MAUI application.
/// </summary>
public static class MauiAppBuilderExtensions
{
    /// <summary>
    ///     Registers <see cref="IUsbSerialManager" /> as a singleton and enumerates devices during app startup.
    /// </summary>
    /// <param name="builder">The application builder.</param>
    /// <returns>The same <paramref name="builder" />.</returns>
    public static MauiAppBuilder UseUsbSerial(this MauiAppBuilder builder)
    {
        builder.Services.TryAddSingleton<IUsbSerialManager, UsbSerialManager>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Transient<IMauiInitializeService, UsbSerialInitializer>());
        return builder;
    }
}
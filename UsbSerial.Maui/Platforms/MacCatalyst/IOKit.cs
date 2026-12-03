using System.Runtime.InteropServices;
using CoreFoundation;

namespace UsbSerial.Maui;

internal static partial class IOKit
{
    public const string SerialBsdServiceClass = "IOSerialBSDClient";
    public const string ServicePlane = "IOService";
    public const uint IterateRecursivelyThroughParents = 0x1 | 0x2;

    private const string IOKitLibrary = "/System/Library/Frameworks/IOKit.framework/IOKit";
    private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const nint CFNumberSInt64Type = 4;

    public const string FirstMatchNotification = "IOServiceFirstMatch";
    public const string TerminatedNotification = "IOServiceTerminate";

    [LibraryImport(IOKitLibrary, StringMarshalling = StringMarshalling.Utf8)]
    public static partial IntPtr IOServiceMatching(string name);

    [LibraryImport(IOKitLibrary)]
    public static partial IntPtr IONotificationPortCreate(uint mainPort);

    [LibraryImport(IOKitLibrary)]
    public static partial void IONotificationPortDestroy(IntPtr port);

    [LibraryImport(IOKitLibrary)]
    public static partial void IONotificationPortSetDispatchQueue(IntPtr port, IntPtr queue);

    [LibraryImport(IOKitLibrary, StringMarshalling = StringMarshalling.Utf8)]
    public static unsafe partial int IOServiceAddMatchingNotification(IntPtr notifyPort, string notificationType,
        IntPtr matching, delegate* unmanaged<IntPtr, uint, void> callback, IntPtr refCon, out uint iterator);

    [LibraryImport(IOKitLibrary)]
    public static partial uint IOIteratorNext(uint iterator);

    [LibraryImport(IOKitLibrary)]
    public static partial int IORegistryEntryGetRegistryEntryID(uint entry, out ulong entryId);

    public static void ForEach(uint iterator, Action<uint> action)
    {
        uint service;
        while ((service = IOIteratorNext(iterator)) != 0)
        {
            try
            {
                action(service);
            }
            finally
            {
                IOObjectRelease(service);
            }
        }
    }

    [LibraryImport(IOKitLibrary)]
    public static partial int IOObjectRelease(uint obj);

    [LibraryImport(IOKitLibrary)]
    private static partial IntPtr IORegistryEntryCreateCFProperty(uint entry, IntPtr key, IntPtr allocator,
        uint options);

    [LibraryImport(IOKitLibrary, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr IORegistryEntrySearchCFProperty(uint entry, string plane, IntPtr key,
        IntPtr allocator, uint options);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial void CFRelease(IntPtr value);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial nuint CFGetTypeID(IntPtr value);

    [LibraryImport(CoreFoundationLibrary)]
    private static partial nuint CFStringGetTypeID();

    [LibraryImport(CoreFoundationLibrary)]
    private static partial nuint CFNumberGetTypeID();

    [LibraryImport(CoreFoundationLibrary)]
    private static partial byte CFNumberGetValue(IntPtr number, nint type, out long value);

    public static string? GetString(uint entry, string key, bool searchParents)
    {
        var value = GetProperty(entry, key, searchParents);
        if (value == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return CFGetTypeID(value) == CFStringGetTypeID() ? CFString.FromHandle(value) : null;
        }
        finally
        {
            CFRelease(value);
        }
    }

    public static int? GetInt(uint entry, string key, bool searchParents)
    {
        var value = GetProperty(entry, key, searchParents);
        if (value == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return CFGetTypeID(value) == CFNumberGetTypeID() &&
                   CFNumberGetValue(value, CFNumberSInt64Type, out var number) != 0
                ? (int)number
                : null;
        }
        finally
        {
            CFRelease(value);
        }
    }

    private static IntPtr GetProperty(uint entry, string key, bool searchParents)
    {
        var cfKey = CFString.CreateNative(key);
        try
        {
            return searchParents
                ? IORegistryEntrySearchCFProperty(entry, ServicePlane, cfKey, IntPtr.Zero,
                    IterateRecursivelyThroughParents)
                : IORegistryEntryCreateCFProperty(entry, cfKey, IntPtr.Zero, 0);
        }
        finally
        {
            CFString.ReleaseNative(cfKey);
        }
    }
}
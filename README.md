# UsbSerial.Maui

Cross-platform access to USB serial adapters (FTDI, Silicon Labs CP210x, WCH CH34x, Prolific PL2303, CDC-ACM devices
such as Arduino or STM32) for .NET MAUI apps.

| Platform             | Target framework              | Backend                                                                                                                                                                 |
|----------------------|-------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Android 13+ (API 33) | `net11.0-android`             | USB host API through [UsbSerialForAndroid](https://github.com/anotherlab/UsbSerialForAndroid) user-space drivers; no root or kernel drivers needed                      |
| Windows 10 1809+     | `net11.0-windows10.0.19041.0` | Device enumeration through `Windows.Devices.Enumeration`, I/O through [System.IO.Ports](https://www.nuget.org/packages/System.IO.Ports) on the vendor's COM-port driver |
| Mac Catalyst 15+     | `net11.0-maccatalyst`         | IOKit enumeration of `IOSerialBSDClient` services, I/O through [System.IO.Ports](https://www.nuget.org/packages/System.IO.Ports) on `/dev/cu.*`                         |


## Platform setup

### Android

The device must support USB host (OTG). Declare it in `Platforms/Android/AndroidManifest.xml`:

```xml
<uses-feature android:name="android.hardware.usb.host" android:required="true" />
```

To have Android offer your app when a device is plugged in, add a `USB_DEVICE_ATTACHED` intent filter and device filter
to your activity as described in
the [Android USB host guide](https://developer.android.com/develop/connectivity/usb/host#using-intents).

### Mac Catalyst

Sandboxed apps need the serial device entitlement in `Platforms/MacCatalyst/Entitlements.plist`:

```xml
<key>com.apple.security.app-sandbox</key>
<true/>
<key>com.apple.security.device.serial</key>
<true/>
```
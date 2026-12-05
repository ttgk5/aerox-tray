# Aerox Tray

[日本語](README.ja.md)

Aerox Tray is an unofficial Windows utility for the SteelSeries Aerox 3 Wireless. It is not affiliated with, endorsed by, or sponsored by SteelSeries. It uses Windows HID APIs and does not require SteelSeries GG to run.

## Compatibility and requirements

- Aerox 3 Wireless 2.4 GHz USB receiver: VID `1038`, PID `1838`. Battery reporting and DPI-setting command acknowledgements have been observed on one receiver; settings cannot be independently read back to verify their final value.
- Aerox 3 Wireless CS2 Dragon Lore 2.4 GHz receiver: VID `1038`, PID `1878`. Identified as compatible by the protocol references, but **not tested with this application**.
- Bluetooth and wired USB are not supported. Only one supported receiver may be connected when using the app; if multiple receivers are detected, writes are disabled.
- Windows and .NET Framework 4.5 or later. The app uses Windows Forms and built-in Windows HID APIs; it has no additional package dependencies. Testing so far has been on one Windows PC with .NET Framework 4.8.

## Features and limitations

- Notification-area battery icon and tooltip, in approximately 5% increments. A sleeping, out-of-range, or disconnected mouse may not report a value. Charging-state decoding has not been independently verified on hardware.
- Set one DPI value from 100 to 18,000 in increments of 100. **Applying it replaces all existing DPI presets with a single preset.**
- Assign mouse actions and individual keyboard keys to buttons and scrolling. **Applying a mapping replaces all eight assignments**, including entries left at the displayed defaults. At least one left-click assignment is required.
- Switch lighting off or to a rainbow effect. This replaces existing startup effect, brightness, smart-lighting and dim-timer settings. Some lighting settings may reset on sleep. Lighting changes have not been verified on hardware.
- Optionally start with Windows. Closing the window leaves the app in the notification area; use its menu to exit.

The app cannot read back the current DPI, button assignments, or lighting settings. Values displayed as defaults are an editable draft, not the device's existing configuration. The app sends a save command after changes, but an acknowledgement alone does not independently verify the final settings or their persistence across power cycles. Button remapping, lighting writes, persistence after restart, and the Dragon Lore receiver remain unverified on hardware. A timeout or error can mean that a setting was partially applied or saved. The receiver being present does not guarantee that the mouse is awake or in range. SteelSeries GG may also send conflicting settings while running.

## Download and run

When a release is available, download `AeroxTray-windows.zip` and its `SHA256SUMS.txt` from [GitHub Releases](../../releases). No release has been created as part of the repository preparation. Extract the archive and run `AeroxTray.exe`. Check `SHA256SUMS.txt` against the archive before running it. The application and releases are not signed.

## Build and test

From PowerShell in the repository root:

```powershell
.\build.ps1
.\test.ps1
```

The build produces `build/AeroxTray.exe`. `build.ps1 -OutputPath <path>` selects another output path. The scripts use the C# compiler included with .NET Framework; no package restore is required. Tests exercise protocol encoding and mocked transport behavior and do not communicate with a real mouse.

## License and references

The project is offered under [Apache License 2.0](LICENSE), subject to the third-party material identified in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). The TrueMove Air DPI mapping was copied from rivalcfg under WTFPL 2.0; alloyctl's GPL-2.0-only protocol documentation was consulted as a specification reference. The notices distinguish copied data from protocol references.

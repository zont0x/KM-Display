# KM Display

> [English](README.md) | [简体中文](README.zh-CN.md)

> A Windows virtual display manager built on top of the Parsec Virtual Display Driver, implemented with WPF + WinForms.

![version](https://img.shields.io/badge/version-1.0.0-blue)
![license](https://img.shields.io/badge/license-MIT-green)
![platform](https://img.shields.io/badge/platform-Windows%20x64-lightgrey)
![runtime](https://img.shields.io/badge/.NET-10.0-blueviolet)

## Upstream & License Notice

- This project is a derivative of [parsec-vdd](https://github.com/nomi-san/parsec-vdd) (MIT License). The original copyright belongs to the original author.
- The original control layer (device IOCTL, GDI display enumeration, screen capture, power and restore logic) is kept unchanged; this rewrite replaces the GUI, system tray, settings, and installer packaging.
- The installer bundles **Parsec Virtual Display Adapter 0.45** (Parsec Cloud, Inc.). Device node creation / binding / removal uses the bundled `nefconw.exe` (MIT License; see `src/tools/LICENSE-nefcon.txt`).
- The original copyright notice and MIT terms are retained in `LICENSE` at the repository root.

## Screenshots

### Displays

![Displays](docs/screenshots/displays.png)

### Custom

![Custom](docs/screenshots/custom.png)

### Settings

![Settings](docs/screenshots/settings.png)

### Preview

![Preview](docs/screenshots/preview.png)

## Features

### Displays

- Lists both physical and virtual displays on the local machine; supports adding a virtual display, removing the last one, and removing all (UI limit: 8).
- Per-display dropdowns for resolution, refresh rate, and orientation (landscape / portrait / flipped landscape / flipped portrait); physical displays also allow mode changes via dropdown, constrained by the modes the monitor supports.
- Free-form W × H @ Hz input and apply (width 1–7680, height 1–4320, refresh 1–480; invalid input is rejected); free-form resolution input is available for virtual displays only.
- **Screenshot**: saved to a temp directory and opened automatically.
- **Preview**: live mirror of the display in a separate window; click, right-click, scroll, and map keyboard input inside the preview.
- **Set as primary**; cards tag physical (green) / virtual (blue) type and show status badges such as primary, offline, and current mode.

### Preview & Input Mapping

- Hovering over the preview only shows the mirror; input is not forwarded. Clicking inside the window enters capture mode, after which mouse movement, wheel, and keyboard are mapped to the target display.
- Press **Ctrl + Alt** during capture to release; the cursor returns to its original position before capture. The release hint appears in the title bar only after capture starts.
- The preview title is localized: `KM Preview - <device>` in English, `KM 预览 - <设备>` in Chinese.

### Custom

- Registry preset resolution slots (max 5, driver limit), each W × H @ Hz; common presets are filled by default, with one-click reset to defaults.
- **Primary GPU** binding: Auto / NVIDIA / AMD / Intel.
- **Mirror frame rate**: 1–240 FPS.
- HKLM driver parameters are written through an elevated task when not running as administrator.

### Settings

- Run on startup, restore previously closed displays, fallback virtual display when no screen is connected, keep screen on, skip driver status check.
- **Language**: follows the system language by default (Chinese systems show Simplified Chinese, others English); can be switched manually and the UI text refreshes immediately.
- **Theme**: follow system / light / dark.
- **Driver**: view status and version, refresh; install / uninstall the bundled driver manually (uninstall removes the device node and driver package, requires admin); buttons show a busy state during install / uninstall to prevent repeated clicks.

### Tray & Others

- Tray menu: app status, add display, remove last display, options (startup / restore / fallback / keep on), language switch, exit.
- Right-click the tray icon again while the menu is open to close it; clicking outside closes it automatically.
- Single-instance; a second launch only activates the running window.
- Sleep / wake snapshot restore; fallback virtual display for headless hosts; state saved on session end or display change.
- A command-line interface is provided (see below).

## Repository Structure

```
KM-Display/
├─ src/
│  ├─ KmVdd.csproj          Project file (net10.0-windows, WPF + WinForms)
│  ├─ Program.cs            Entry point, single instance, CLI / custom mode routing
│  ├─ App.xaml(.cs)         WPF app, language / theme loading
│  ├─ Tray.cs               Tray icon, context menu, power / restore logic
│  ├─ MainWindow.xaml(.cs)  Main window and three-page layout
│  ├─ MirrorWindow.cs       Preview window and input mapping
│  ├─ Config.cs             Registry configuration read/write
│  ├─ Cli.cs               Command-line interface
│  ├─ Log.cs                Diagnostic logging
│  ├─ Helper.cs              Elevation and utility helpers
│  ├─ PowerEvents.cs        Power broadcast listener
│  ├─ driver/               Bundled driver (mm.inf / mm.dll / mm.cat)
│  ├─ tools/                Bundled nefconw.exe and its MIT license
│  ├─ Languages/             Simplified Chinese / English resources
│  ├─ Themes/               Light / dark / shared styles
│  ├─ Ui/                   Display card, custom page, settings page, dialogs
│  ├─ Vdd/                  Control layer: Core / Device / Display / Controller / DriverSetup / Errors / Utils
│  ├─ Properties/           App manifest (asInvoker)
│  └─ Resources/            App icon
├─ installer/               Inno Setup script and Simplified Chinese language pack
├─ docs/screenshots/        Screenshots
├─ publish.ps1               Publish script
├─ README.md
├─ README.zh-CN.md
└─ LICENSE
```

## Requirements

- Windows 10 21H2 or later (IddCx 1.5, driver 0.45; Windows Server 2019+ also supported), x64.
- The driver is bundled in the installer (hardware ID `Root\Parsec\VDA`); install it from the settings page or CLI with elevation on first use.
- The default publish is **self-contained**: the .NET desktop runtime is bundled, so the target machine needs no separate runtime install and can run offline.

## Build

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
# Self-contained (default, no runtime install, runs offline, larger size)
dotnet publish src\KmVdd.csproj -c Release -r win-x64 --self-contained true -o dist\self-contained

# Framework-dependent (smaller, target machine needs the desktop runtime; optional)
dotnet publish src\KmVdd.csproj -c Release -r win-x64 --no-self-contained -o dist\framework-dependent
```

You can also run `publish.ps1` at the repository root (default SelfContained):

```powershell
.\publish.ps1                          # Self-contained
.\publish.ps1 -Mode FrameworkDependent # Framework-dependent (optional)
```

## Command-Line Interface

```
KM Display.exe -cli add                   Add a virtual display
KM Display.exe -cli remove [index|all]    Remove the last display, by index, or all
KM Display.exe -cli list                  List virtual displays and modes
KM Display.exe -cli set <index> <WxH[@Hz]>  Apply a display mode
KM Display.exe -cli version               Print driver status and version
KM Display.exe -cli driver-status        Print bundled driver install status and version
KM Display.exe -cli driver-install        Install the bundled driver (admin)
KM Display.exe -cli driver-uninstall      Remove the device node and driver package (admin)
```

Examples:

```
KM Display.exe -cli list
KM Display.exe -cli set 0 1920x1080@144
KM Display.exe -cli remove all
```

## Configuration

- User settings: registry `HKCU\SOFTWARE\KM Display` (language, theme, restore toggle, fallback, keep on, preview frame rate, etc.).
- Driver custom modes: registry `HKLM\SOFTWARE\Parsec\vdd` (5 preset slots).
- Autostart entry: `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run`.

## Known Limitations

- Virtual displays do not support HDR (fixed driver EDID).
- Custom preset resolutions are limited to the 5 driver slots; more requires modifying the driver DLL.
- The app is an interactive GUI process; headless hosts without login need auto-login or a scheduled task.
- In some sessions / software-rendered environments, screenshots or preview areas may be black; this is a driver / session limitation.

## License

MIT License. This work is a derivative of parsec-vdd; the original copyright belongs to the original author. See `LICENSE`.

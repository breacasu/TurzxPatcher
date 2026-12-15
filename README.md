# TurzxPatcher

**Enables the Lian Li 8.8" Universal Screen (A088) in the TURZX theme editor — and loads plugins for any TURZX display**

## Why This Tool?

The Lian Li 8.8" Universal Screen has a key advantage over the original TURZX display: it needs only a single USB cable — no separate USB-C cable for power. And if you already own Lian Li fans, you'd naturally want to control everything through L-Connect.

But L-Connect doesn't provide a usable theme editor — the built-in themes are barely configurable, and the few available widgets offer no real customization. The obvious idea: since Lian Li uses TURZX displays internally, the TURZX theme editor should work with the Lian Li display too.

Unfortunately, TURZX doesn't recognize the Lian Li display. The cause: TURZX doesn't know the device — the resolution isn't registered, the orientation is wrong, and the device type is missing from its device detection.

That's where TurzxPatcher comes in: it patches the device detection at runtime — without modifying TURZX.exe — and unlocks the Lian Li display in the TURZX editor.

## Features

- **Display recognition**: Lian Li 8.8" Universal Screen (A088) is detected by the TURZX editor
- **Correct orientation**: Portrait mode at 480×1920 pixels
- **Plugin system**: Extensible for additional tools (e.g. TurzxSensorBridge for custom sensors)
- **Sensor-only mode** (`--no-a088`): For users with a natively supported TURZX display who only need plugin support (e.g. custom sensors) — skips the A088 patch and L-Connect termination
- **Auto-start**: Can launch automatically on Windows login
- **Watchdog**: Performs one conditional recovery after Windows resume only when the A088 monitor is stopped (A088 mode only)
- **L-Connect conflict resolution**: Automatically terminates L-Connect before starting (A088 mode only)

## Requirements

- **Windows** (x64)
- **.NET Framework 4.8** (included with Windows 10/11)
- **TURZX** V4.2.1.3 or newer
- For A088 mode: Lian Li 8.8" Universal Screen connected via USB
- For `--no-a088` mode: any natively supported TURZX display

## Installation

### Option A: Standalone Installer (recommended)

Download `TurzxPatcherSetup-*.exe` from the [TurzxPatcher releases page](https://github.com/breacasu/TurzxPatcher/releases). The installer installs TurzxPatcher only; custom sensors and their configuration UI are installed separately via the [TurzxSensorBridge installer](https://github.com/breacasu/TurzxSensorBridge/releases):

- Auto-detects your TURZX installation directory (or lets you browse for it)
- Validates that `TURZX.exe` exists in the selected directory
- Lets you choose between the Lian Li 8.8" A088 display and a natively supported TURZX display (`--no-a088`)
- Copies TurzxPatcher into the TURZX directory
- Optionally creates a desktop shortcut and a Windows autostart entry
- Stores the installation directory under `Software\TurzxPatcher\InstallDir` so the TurzxSensorBridge installer can detect it automatically

After installing TurzxPatcher, run the `TurzxSensorBridgeSetup-*.exe` installer to add custom sensor support and SensorConfig.

### Option B: Manual (from source)

1. Copy `TurzxPatcher.exe` (and optionally `TurzxPatcher.exe.config`) into the folder where `TURZX.exe` lives.
2. Run `TurzxPatcher.exe` as Administrator (right-click → "Run as administrator").

That's it — the patcher detects the display, applies the patches, and launches the TURZX editor.

## Important Notes

- **Run as Administrator** — required for USB firmware access and sensor data
- **Close L-Connect** — the patcher terminates it automatically (A088 mode only), but manual closure is safer
- **Keep TURZX running** — closing it causes the display to lose firmware state and go black
- **Don't disconnect USB** — while TURZX is running

## Sensor-Only Mode (--no-a088)

If you have a **natively supported TURZX display** (not the Lian Li A088) and only want to use plugins like TurzxSensorBridge for custom sensors, run TurzxPatcher with the `--no-a088` flag:

```
TurzxPatcher.exe --no-a088
```

Or combined with an explicit directory:
```
TurzxPatcher.exe --no-a088 --dir "C:\Path\To\TURZX"
```

This skips the A088 display patch and L-Connect termination — but still loads all plugins from the `patches\` directory and launches TURZX with the correct base path and assembly resolution.

## Autostart with Windows

TurzxPatcher can register itself to launch on Windows login so the display is ready immediately.

**Via installer**: Check "Start TurzxPatcher automatically with Windows".

**Via command line**:
```
TurzxPatcher.exe --autostart on --dir "C:\Path\To\TURZX"
TurzxPatcher.exe --autostart on --no-a088 --dir "C:\Path\To\TURZX"
TurzxPatcher.exe --autostart off
TurzxPatcher.exe --autostart status
```

## Plugin System

TurzxPatcher supports plugins that inject additional functionality into TURZX at runtime — without modifying the patcher itself. Just drop a `.dll` file into the `patches\` folder next to `TURZX.exe`.

### Known Plugins

- **[TurzxSensorBridge](https://github.com/breacasu/TurzxSensorBridge)** — Custom hardware sensors (Aquacomputer, water temperature, flow rate, etc.) in the TURZX editor. Configurable min/max per sensor for bar widgets, and auto-terminates SensorService when TURZX exits.

Want to develop your own plugin? See [TECHNICAL.md](TECHNICAL.md) for the plugin interface details.

## Troubleshooting

| Problem | Solution |
|---------|---------|
| Display shows only bottom quarter | Patcher auto-swaps width/height (1920×480 → 480×1920) |
| Display content rotated 180° | Patcher sets portrait mode automatically |
| Themes load as black screen | Patcher sets resolution to `4801920` |
| Display goes black after closing TURZX | Keep TURZX running — firmware state is lost on exit |
| Display shows no image after standby | The watchdog waits for TURZX to settle and invokes `Run` once only if the A088 monitor is stopped |
| L-Connect conflicts | Patcher terminates L-Connect automatically |

## Related Projects

- **[TurzxSensorBridge](https://github.com/breacasu/TurzxSensorBridge)** — Custom hardware sensors for TURZX
- **[TurzxThemeToolkit](https://github.com/breacasu/TurzxThemeToolkit)** — Extract images and element properties from .turtheme files
- **[TURZX](https://www.turzx.com/)** — Universal Screen Themes for Windows

## Version History

### v2.4.2 (current)
- A088 display recognition now adds a missing `VID_1CBE&PID_A088` device template (cloned from the 8.8" 480x1920 template) when newer TURZX builds no longer ship one
- Added a Start Menu shortcut for TurzxPatcher
- Fixed application icon transparency (no more white corners on desktop/taskbar shortcuts)

### v2.4.1
- Autostart and normal launches now request administrator rights automatically
- Added a conditional, single-attempt resume recovery that leaves active `Run`/`Stop` monitors untouched
- Standalone TurzxPatcher installer (`TurzxPatcherSetup-*.exe`); TurzxSensorBridge now has its own separate installer
- Installer stores the TURZX directory under `Software\TurzxPatcher\InstallDir` for other tools
- Updated application icon

### v2.4.0
- Added `--no-a088` flag for users with natively supported TURZX displays who only need plugin support (e.g. custom sensors via TurzxSensorBridge)
- Skips A088 display patch and L-Connect termination in `--no-a088` mode
- `--no-a088` supported in autostart registration

### v2.3.0
- Restructured documentation: user-friendly README + separate TECHNICAL.md for developers
- Updated known plugins section to reflect TurzxSensorBridge v2.3.0 features

### v2.2.0
- Added Windows autostart support (`--autostart on|off|status`)
- Added autostart checkbox to the installer
- Plugin discovery now uses `ITurzxPatch` interface (instead of duck-typing)

### v2.1.0
- Added plugin system (`ITurzxPatch` interface + `patches\` folder discovery)
- Added `Global\TurzxHostActive` mutex for multi-loader collision protection

### v2.0.0
- Fixed width/height values (1920×480 → 480×1920)
- Set portrait flag (False → True)
- Fixed background rotation
- Auto-terminate L-Connect processes
- Watchdog with display blackout recovery
- Comprehensive debug output

### v1.0.0
- Initial release with A088 recognition
- Fixed empty resolution string
- Two-process architecture for correct path resolution
- Assembly version redirect for .turtheme files

## License

MIT — see [LICENSE](LICENSE).

For technical details, architecture, build instructions, and plugin development see [TECHNICAL.md](TECHNICAL.md).

---

**Made with ❤️ by breacasu and AI**

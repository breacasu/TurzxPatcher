# TurzxPatcher — Technical Documentation

For a user-friendly overview, see [README.md](README.md).

## Problem

TURZX V4.2.1.3 does not recognize the A088 display (VID_1CBE&PID_A088) because:

1. The A088 device template has an **empty resolution string** (`res=""`). The Monitor's theme assignment logic (`Monitor.?()` case 3) requires a non-empty `res` that matches a `DevThemeType` entry. Only `320960` and `4801920` themes exist.
2. The device template has **incorrect width/height values** for portrait orientation — `width: 1920, height: 480` instead of `width: 480, height: 1920`.
3. The **IsPotrit flag is False**, which tells TURZX the display is landscape, causing 180° rotation and display issues.
4. TURZX reads its **base directory from `Environment.CommandLine`**, which breaks when the application is launched from a different location (e.g., a helper EXE in a temp folder).
5. Theme files (`.turtheme`) reference **specific assembly versions** of `UsbMonitorL` — if the version doesn't match, deserialization throws `FileNotFoundException`.
6. WPF's `Application.ResourceAssembly` defaults to `Assembly.GetEntryAssembly()`, which returns `null` or the wrong assembly when TURZX isn't the entry assembly, causing `ResourceDictionary.Source` errors.
7. Newer TURZX builds (V4.2.1.3, 2026-06-29) no longer ship an A088 device template in `UsbMonitorL.Version.ScreenDevs`. Device enumeration therefore returns 0 devices even when `USB\VID_1CBE&PID_A088` is present and healthy with the WinUSB driver.

## Solution

`TurzxPatcher.exe` is a **.NET Framework 4.8 x64** console application that:

1. **Finds the A088 template and patches its `res`** to `4801920` at runtime via reflection. If the template is missing, it clones the existing 8.8-inch template (`VID_1CBE&PID_0088`, `name="88inch"`) and adds it to `Version.ScreenDevs` as `VID_1CBE&PID_A088`.
2. **Fixes width/height values** — swaps from 1920x480 (landscape) to 480x1920 (portrait).
3. **Sets IsPotrit to True** — tells TURZX the display is mounted in portrait orientation.
4. **Fixes the base directory** by restarting itself from the TURZX directory as a new process, so `Environment.CommandLine` points to the correct location.
5. **Redirects assembly resolution** — any request for any version of `UsbMonitorL` returns the loaded assembly, fixing `.turtheme` deserialization.
6. **Fixes `GetEntryAssembly()`** by setting `AppDomainManager.m_entryAssembly` to the TURZX assembly, so WPF resource resolution works.
7. **Terminates L-Connect processes** before starting TURZX to prevent conflicts with USB communication.
8. **Requests administrator rights** automatically for normal and `--worker` starts, including HKCU autostart launches.

## Two-Process Architecture

The patcher uses two processes to ensure TURZX runs with the correct base directory:

**Launcher Process** (runs from wherever you placed TurzxPatcher.exe):
1. Terminates L-Connect processes to prevent USB conflicts
2. Copies itself (`TurzxPatcher.exe`) to the TURZX directory
3. Starts a Worker process from the TURZX directory
4. Exits

**Worker Process** (runs from TURZX directory):
1. Has correct `Environment.CommandLine` = path to copied patcher in TURZX dir
2. `Path.GetDirectoryName(CommandLine)` = TURZX base path
3. Loads TURZX.exe via reflection
4. Applies all runtime patches
5. Invokes TURZX entry point

### Why Two Processes?

TURZX's Monitor class derives all path fields (`AppDirPath`, `ThemePath`, `AppFontPath`) from `Environment.CommandLine`. If TurzxPatcher.exe runs from a different directory (e.g., Desktop), TURZX would look for its files in the wrong location. By copying itself to the TURZX directory and starting from there, the Worker process ensures all paths are correct.

## Device Template Properties

The A088 device template contains these key properties:

| Property | Original Value | Patched Value | Purpose |
|----------|----------------|---------------|---------|
| `res` | `""` (empty) | `"4801920"` | Theme assignment in Monitor |
| `width` | `1920` | `480` | Display width for portrait |
| `height` | `480` | `1920` | Display height for portrait |
| `IsPotrit` | `False` | `True` | Portrait orientation flag |
| `dev_code` | `VID_1CBE&PID_A088` | Unchanged | Device identification |
| `name` | `8.8" Lian Li WinUSB` | Unchanged | Display name |

When the A088 entry is missing from `Version.ScreenDevs`, the patcher clones the `VID_1CBE&PID_0088` 8.8-inch 207LCD template (`res=4801920`, `480x1920`, `IsPotrit=True`, `Is207Lcd=True`, `DesktopMode=True`, `name="88inch"`), assigns `dev_code="VID_1CBE&PID_A088"`, clears `SN`/`pnpId`/`PortName`, and adds it to the list before TURZX enumerates devices.

## Runtime Patches Applied

| Patch | Technique | Purpose |
|-------|-----------|---------|
| A088 `res` → `4801920` | Reflection on `ScreenDevs` list | Theme matching in Monitor |
| Width/Height swap | Reflection on device template | Fix portrait orientation |
| IsPotrit → True | Reflection on device template | Tell TURZX display is portrait |
| Background rotation | Reflection on background properties | Fix 90° offset between layers |
| L-Connect termination | Process killing before startup | Prevent USB communication conflicts |
| `AssemblyResolve` | Event handler returning loaded assembly | Fix `.turtheme` deserialization |
| `GetEntryAssembly()` | `AppDomainManager.m_entryAssembly` | Fix WPF `ResourceDictionary.Source` |
| Base directory | Two-process with correct CWD | Fix all Monitor path fields |

## Runtime Flow

```
1. Launcher detects L-Connect processes
2. Launcher terminates L-Connect processes
3. Launcher copies itself to TURZX directory
4. Launcher starts Worker process from TURZX directory
5. Worker loads TURZX.exe via Assembly.LoadFrom
6. Worker sets up AssemblyResolve handler
7. Worker fixes GetEntryAssembly() via AppDomainManager
8. Worker patches A088 device template (or adds it from the 8.8-inch template if missing):
   - Sets res = "4801920"
   - Swaps width/height to 480x1920
   - Sets IsPotrit = True
   - Adjusts background rotation if needed
9. Worker invokes TURZX entry point
10. The watchdog observes `PowerModes.Resume` and invokes TURZX's monitor start path only when the A088 monitor is stopped
```

## Reflection Techniques

The patcher uses .NET reflection to:

1. **Load the TURZX assembly** without executing its entry point
2. **Access private fields** like `AppDomainManager.m_entryAssembly`
3. **Modify runtime properties** on device template objects
4. **Hook into assembly resolution** events
5. **Inspect TURZX's monitor state** and call its native start method only for a stopped A088 monitor

## ConfuserEx Protection

TURZX.exe is protected by ConfuserEx with:

- **Instruction mutation**: Makes static analysis difficult
- **String encryption**: Encrypts string literals at runtime
- **Method obfuscation**: Makes method signatures harder to find

The patcher works around these protections by:

- Using reflection to find methods by metadata token
- Calling `걥()` which is NOT encrypted (only `군()` is encrypted)
- Loading the assembly and using runtime reflection for all operations

## Watchdog Feature

The A088 watchdog registers `SystemEvents.PowerModeChanged` before invoking
TURZX. On `PowerModes.Resume`, it waits 10 seconds and inspects the A088 entry
in `Monitor.MonitorList` on the TURZX dispatcher:

1. If `isActive` is true or the state is `start`/`running`, it does nothing.
2. If the state is `stop` or `readyStop`, it sets `state=start` and invokes TURZX's native monitor start task exactly once.
3. Other states are left untouched.

The state check has a 30-second timeout and the native start task has a
45-second timeout. There is no startup recovery, `ScanMonitor` call, wrapper
replacement, or retry loop, so an active WPF monitor and its `Stop` button are
not disturbed.

## Plugin System

Since version 2.1.0, TurzxPatcher supports a simple plugin system through which external tools can apply additional runtime patches to TURZX without having to modify this patcher itself.

### How It Works

1. Place a `.dll` file implementing the `TurzxShared.Plugins.ITurzxPatch` interface into a `patches\` subfolder next to `TURZX.exe`.
2. Run `TurzxPatcher.exe` as usual.
3. After the A088 display patch, but before TURZX starts, all discovered plugins are automatically loaded and applied.

### ITurzxPatch Interface

The `ITurzxPatch` interface (version 1) is documented in `src\Plugins\ITurzxPatch.cs`. A plugin is a .NET Framework 4.8 Class Library that contains at least one public, non-abstract class implementing this interface.

```csharp
public interface ITurzxPatch
{
    string Name { get; }
    int InterfaceVersion { get; }
    void Apply(Assembly turzxAssembly, string turzxDir);
}
```

**IMPORTANT — COLLISION AVOIDANCE BETWEEN REPOS:**
The `ITurzxPatch.cs` file MUST be byte-identical in BOTH repositories (TurzxPatcher and the plugin repo). .NET type identity is based on Assembly + Namespace + TypeName. If the file is modified in one repo WITHOUT updating the other copy, patch modules can no longer be recognized as `ITurzxPatch` (InvalidCastException or silently "0 patches found").

### Collision Protection

TurzxPatcher acquires a system-wide mutex (`Global\TurzxHostActive`) on startup, to prevent multiple host processes (e.g., TurzxPatcher AND another TURZX loader) from loading TURZX.exe simultaneously. A second launch attempt is rejected with a clear error message.

## Debugging

The patcher includes comprehensive debug output. When you start TURZX with the patcher, you'll see:

```
Found A088 device template   (or: No A088 device template found; added A088 template cloned from 8.8-inch template)
Device template properties:
  DesktopMode: False
  RamStorage: False
  res:
  name: 8.8" Lian Li WinUSB
  width: 1920
  height: 480
  IsPotrit: False
  ...

Patched A088 -> res=4801920
Fixed dimensions: width=480, height=1920 (portrait)
Set IsPotrit to True (portrait mode)
```

## Building from Source

### Prerequisites

- Visual Studio 2022 (or newer) with .NET desktop workload
- Or .NET SDK 4.8 targeting pack

### Steps

```powershell
git clone https://github.com/breacasu/TurzxPatcher.git
cd TurzxPatcher
dotnet build src\TurzxPatcher.csproj -c Release
```

Output: `src\bin\Release\net48\TurzxPatcher.exe`

To build the standalone installer (requires [Inno Setup 6](https://jrsoftware.org/isinfo.php)):

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

Output: `installer\output\TurzxPatcherSetup-<version>.exe`.

The installer installs TurzxPatcher only and writes `InstallDir` under `HKCU\Software\TurzxPatcher` and `HKLM\Software\TurzxPatcher` so the separate TurzxSensorBridge installer can locate the TURZX directory.

### Project Structure

```
TurzxPatcher/
├── assets/
│   └── icons/
│       └── icon.svg          # Source vector icon
├── src/
│   ├── Program.cs             # Main patcher logic + autostart CLI
│   ├── TurzxPatcher.csproj   # Project file (net48, x64, WPF)
│   ├── icon.ico               # Compiled application icon
│   └── Plugins/
│       └── ITurzxPatch.cs     # Plugin interface (shared with plugins)
├── installer/
│   ├── TurzxPatcher.iss      # Inno Setup script (standalone TurzxPatcher installer)
│   └── build.ps1             # Build + stage + compile pipeline
├── docs/
│   └── IMPLEMENTATION_PLAN.md
├── .github/
│   ├── workflows/release.yml  # GitHub Actions release workflow
│   └── FUNDING.yml           # Buy Me a Coffee
├── README.md                  # User-facing documentation
├── TECHNICAL.md               # This file
└── .gitignore
```

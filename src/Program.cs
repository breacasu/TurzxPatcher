using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;
using System.Threading.Tasks;
using Microsoft.Win32;
using TurzxShared.Plugins;

namespace TurzxPatcher
{
    class Program
    {
        static int resumeRecoveryRunning;
        const int A088StartMonitorMethodToken = 0x06000A34;

        [STAThread]
        static void Main(string[] args)
        {
            if ((args.Length == 0 || args[0] == "--worker") && !IsAdministrator())
            {
                RelaunchElevated(args);
                return;
            }

            if (args.Length > 0 && args[0] == "--worker")
            {
                string dir = args.Length > 1 ? args[1] : Directory.GetCurrentDirectory();
                bool skipA088 = args.Any(a => a == "--no-a088");
                RunWorker(dir, skipA088);
                return;
            }

            if (args.Length > 0 && args[0] == "--autostart")
            {
                HandleAutostart(args);
                return;
            }

            bool noA088 = args.Contains("--no-a088");

            if (args.Contains("--help"))
            {
                PrintHelp();
                return;
            }

            if (!noA088)
                TerminateLianLiProcesses();

            string turzxDir = null;

            // Parse --dir and --no-a088 flags
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--dir" && i + 1 < args.Length)
                {
                    turzxDir = Path.GetFullPath(args[i + 1]);
                    i++;
                }
            }

            if (turzxDir == null)
            {
                string selfDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (File.Exists(Path.Combine(selfDir, "TURZX.exe")))
                {
                    turzxDir = selfDir;
                }
                else
                {
                    Console.Error.WriteLine("Usage: TurzxPatcher.exe --dir \"C:\\Path\\To\\TURZX\"");
                    Console.Error.WriteLine("   Or: Place TurzxPatcher.exe next to TURZX.exe");
                    Console.Error.WriteLine("   Or: TurzxPatcher.exe --help");
                    Console.Error.WriteLine();
                    Console.Error.WriteLine("Error: TURZX.exe not found in current directory.");
                    Console.Error.WriteLine("       Specify the directory with --dir.");
                    Console.ReadLine();
                    return;
                }
            }

            string selfPath = Assembly.GetExecutingAssembly().Location;
            string selfName = Path.GetFileName(selfPath);
            string targetPath = Path.Combine(turzxDir, selfName);

            if (!File.Exists(targetPath))
                File.Copy(selfPath, targetPath, true);

            foreach (var dep in Directory.GetFiles(Path.GetDirectoryName(selfPath), "*.dll"))
            {
                string targetFile = Path.Combine(turzxDir, Path.GetFileName(dep));
                if (!File.Exists(targetFile))
                    File.Copy(dep, targetFile, true);
            }

            var psi = new ProcessStartInfo
            {
                FileName = targetPath,
                Arguments = "--worker \"" + turzxDir + "\"" + (noA088 ? " --no-a088" : ""),
                WorkingDirectory = turzxDir,
                UseShellExecute = false
            };
            Process.Start(psi);
        }

        static bool IsAdministrator()
        {
            using (var identity = WindowsIdentity.GetCurrent())
            {
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        static void RelaunchElevated(string[] args)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Assembly.GetExecutingAssembly().Location,
                    Arguments = AdminLaunch.BuildArguments(args),
                    WorkingDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
                    UseShellExecute = true,
                    Verb = "runas"
                });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Administrator elevation failed: " + ex.Message);
            }
        }

        static void PrintHelp()
        {
            Console.WriteLine("TurzxPatcher - A088 Display Recognition Patch for TURZX");
            Console.WriteLine();
            Console.WriteLine("Usage:");
            Console.WriteLine("  TurzxPatcher.exe --dir \"C:\\Path\\To\\TURZX\"");
            Console.WriteLine("    Run from anywhere, specify TURZX directory.");
            Console.WriteLine();
            Console.WriteLine("  (place TurzxPatcher.exe next to TURZX.exe, then just double-click)");
            Console.WriteLine("    Auto-detects TURZX.exe in its own directory.");
            Console.WriteLine();
            Console.WriteLine("  TurzxPatcher.exe --no-a088");
            Console.WriteLine("    Skip A088 display patch — for users with a natively supported TURZX");
            Console.WriteLine("    display who only need plugin support (e.g. custom sensors).");
            Console.WriteLine("    Can be combined with --dir: --no-a088 --dir \"C:\\Path\\To\\TURZX\"");
            Console.WriteLine();
            Console.WriteLine("  TurzxPatcher.exe --autostart on --dir \"C:\\Path\\To\\TURZX\"");
            Console.WriteLine("    Register TurzxPatcher for Windows autostart (HKCU Run).");
            Console.WriteLine("    Add --no-a088 to register in sensor-only mode.");
            Console.WriteLine();
            Console.WriteLine("  TurzxPatcher.exe --autostart off");
            Console.WriteLine("    Remove the autostart entry.");
            Console.WriteLine();
            Console.WriteLine("  TurzxPatcher.exe --autostart status");
            Console.WriteLine("    Show current autostart configuration.");
            Console.WriteLine();
            Console.WriteLine("What it does:");
            Console.WriteLine("  - Patches the A088 display template's resolution to 4801920");
            Console.WriteLine("    so the Monitor correctly assigns a theme to it.");
            Console.WriteLine("  - Fixes assembly version mismatches in .turtheme files.");
            Console.WriteLine("  - Runs TURZX with correct base path (fixes theme directory lookup).");
            Console.WriteLine("  - Loads plugins from patches\\ directory (e.g. TurzxSensorBridge).");
            Console.WriteLine();
            Console.WriteLine("Note: Run TURZX.exe as Administrator for sensor data access.");
        }

        const string AutoStartRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AutoStartValueName = "TurzxPatcher";
        const string AppRegKey = @"Software\TurzxPatcher";
        const string AppRegValue = "InstallDir";

        static void HandleAutostart(string[] args)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("Usage: TurzxPatcher.exe --autostart <on|off|status> [--dir <path>]");
                Console.Error.WriteLine();
                Console.Error.WriteLine("Subcommands:");
                Console.Error.WriteLine("  on         Register TurzxPatcher for Windows autostart");
                Console.Error.WriteLine("  off        Remove the autostart entry");
                Console.Error.WriteLine("  status     Show current autostart configuration");
                return;
            }

            switch (args[1].ToLowerInvariant())
            {
                case "on":
                    HandleAutostartOn(args);
                    break;
                case "off":
                    HandleAutostartOff();
                    break;
                case "status":
                    HandleAutostartStatus();
                    break;
                default:
                    Console.Error.WriteLine("Unknown autostart command: " + args[1]);
                    Console.Error.WriteLine("Valid commands: on, off, status");
                    break;
            }
        }

        static void HandleAutostartOn(string[] args)
        {
            string dir = null;
            bool noA088 = false;

            // Extract --dir and --no-a088 from remaining args
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--dir" && i + 1 < args.Length)
                {
                    dir = Path.GetFullPath(args[i + 1]);
                    i++;
                }
                else if (args[i] == "--no-a088")
                {
                    noA088 = true;
                }
            }

            // Fallback: saved registry path
            if (dir == null)
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(AppRegKey))
                    {
                        if (key != null)
                            dir = key.GetValue(AppRegValue) as string;
                    }
                }
                catch { }
            }

            // Fallback: auto-detect from own location
            if (dir == null)
            {
                string selfDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (File.Exists(Path.Combine(selfDir, "TURZX.exe")))
                    dir = selfDir;
            }

            if (dir == null)
            {
                Console.Error.WriteLine("Error: Could not determine TURZX directory.");
                Console.Error.WriteLine("Specify it with: TurzxPatcher.exe --autostart on --dir \"C:\\Path\\To\\TURZX\"");
                return;
            }

            SetAutostart(dir, noA088);
        }

        static void SetAutostart(string turzxDir, bool noA088 = false)
        {
            string exePath = Path.Combine(turzxDir, "TurzxPatcher.exe");

            // If the exe isn't in the TURZX dir yet, copy it
            if (!File.Exists(exePath))
            {
                Console.WriteLine("TurzxPatcher.exe not found in target directory. Copying...");
                try
                {
                    File.Copy(Assembly.GetExecutingAssembly().Location, exePath, true);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("Failed to copy TurzxPatcher.exe: " + ex.Message);
                    return;
                }
            }

            string runValue = '"' + exePath + "\" --worker \"" + turzxDir + "\"" + (noA088 ? " --no-a088" : "");

            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(AutoStartRunKey))
                {
                    key.SetValue(AutoStartValueName, runValue);
                }

                // Save the install dir for future reference
                using (var key = Registry.CurrentUser.CreateSubKey(AppRegKey))
                {
                    key.SetValue(AppRegValue, turzxDir);
                }

                Console.WriteLine("Autostart enabled: " + runValue);
                Console.WriteLine("TurzxPatcher will start with Windows for user: " + Environment.UserName);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Failed to set autostart: " + ex.Message);
            }
        }

        static void HandleAutostartOff()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRunKey, writable: true))
                {
                    if (key != null && key.GetValue(AutoStartValueName) != null)
                    {
                        key.DeleteValue(AutoStartValueName);
                        Console.WriteLine("Autostart entry removed.");
                    }
                    else
                    {
                        Console.WriteLine("No autostart entry found.");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Failed to remove autostart: " + ex.Message);
            }
        }

        static void HandleAutostartStatus()
        {
            string runValue = null;
            string savedDir = null;

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRunKey))
                {
                    if (key != null)
                        runValue = key.GetValue(AutoStartValueName) as string;
                }

                using (var key = Registry.CurrentUser.OpenSubKey(AppRegKey))
                {
                    if (key != null)
                        savedDir = key.GetValue(AppRegValue) as string;
                }
            }
            catch { }

            if (runValue != null)
            {
                Console.WriteLine("Autostart: ENABLED");
                Console.WriteLine("  Command: " + runValue);

                // Check if exe still exists
                string exePath = runValue.Split('"').Skip(1).FirstOrDefault();
                if (exePath != null && !File.Exists(exePath))
                {
                    Console.WriteLine("  WARNING: TurzxPatcher.exe not found at the configured path.");
                }
            }
            else
            {
                Console.WriteLine("Autostart: DISABLED");
            }

            if (savedDir != null)
            {
                Console.WriteLine("  TURZX dir: " + savedDir);
            }
        }

        static void TerminateLianLiProcesses()
        {
            // Terminate L-Connect processes
            string[] processNames = { "L-Connect 3", "LConnect3" };
            
            foreach (var procName in processNames)
            {
                try
                {
                    var processes = Process.GetProcessesByName(procName);
                    foreach (var process in processes)
                    {
                        Console.WriteLine($"Terminating L-Connect process: {procName} (ID: {process.Id})");
                        process.Kill();
                        process.WaitForExit(5000);
                        if (!process.HasExited)
                        {
                            Console.WriteLine($"Failed to terminate {procName}, forcing...");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error terminating {procName}: {ex.Message}");
                }
            }
            
            // Terminate L-Connect services
            string[] serviceNames = { "LConnectService", "LConnectServiceWatcher" };
            
            foreach (var serviceName in serviceNames)
            {
                try
                {
                    var services = System.ServiceProcess.ServiceController.GetServices()
                        .Where(s => s.ServiceName.Equals(serviceName, StringComparison.OrdinalIgnoreCase));
                    
                    foreach (var service in services)
                    {
                        Console.WriteLine($"Stopping L-Connect service: {serviceName}");
                        try
                        {
                            service.Stop();
                            service.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                            Console.WriteLine($"Successfully stopped service: {serviceName}");
                        }
                        catch (Exception stopEx)
                        {
                            Console.WriteLine($"Failed to stop service {serviceName}: {stopEx.Message}");
                            
                            // Try sc.exe as fallback
                            try
                            {
                                var psi = new ProcessStartInfo
                                {
                                    FileName = "sc.exe",
                                    Arguments = $"stop {serviceName}",
                                    RedirectStandardOutput = true,
                                    UseShellExecute = false,
                                    CreateNoWindow = true
                                };
                                
                                using (var proc = Process.Start(psi))
                                {
                                    proc.WaitForExit(10000);
                                    var output = proc.StandardOutput.ReadToEnd();
                                    if (proc.ExitCode == 0)
                                    {
                                        Console.WriteLine($"Service {serviceName} stopped via sc.exe");
                                    }
                                    else
                                    {
                                        Console.WriteLine($"sc.exe failed to stop {serviceName}: {output}");
                                    }
                                }
                            }
                            catch (Exception scEx)
                            {
                                Console.WriteLine($"Failed to stop service via sc.exe: {scEx.Message}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error accessing service {serviceName}: {ex.Message}");
                }
            }
            
            Console.WriteLine("L-Connect termination complete");
        }

        static void LoadAndApplyPlugins(Assembly turzxAssembly, string turzxDir)
        {
            string patchesDir = Path.Combine(turzxDir, "patches");
            if (!Directory.Exists(patchesDir))
            {
                Console.WriteLine("No 'patches' directory found (" + patchesDir + ") - no external plugins loaded.");
                return;
            }

            var dllFiles = Directory.GetFiles(patchesDir, "*.dll");
            if (dllFiles.Length == 0)
            {
                Console.WriteLine("'patches' directory is empty - no external plugins loaded.");
                return;
            }

            Console.WriteLine("Searching for plugins in: " + patchesDir + " (" + dllFiles.Length + " DLL(s) found)");

            const int HostInterfaceVersion = 1;
            var applySignature = new[] { typeof(Assembly), typeof(string) };

            foreach (var dllPath in dllFiles)
            {
                try
                {
                    Console.WriteLine("Loading plugin assembly: " + Path.GetFileName(dllPath));
                    var pluginAsm = Assembly.LoadFrom(dllPath);

                    // Discover plugins by structural signature (duck-typing), NOT by
                    // typeof(ITurzxPatch).IsAssignableFrom — the interface is compiled
                    // into BOTH TurzxPatcher.exe and PatchModule.dll as separate
                    // assemblies, so .NET type identity differs and IsAssignableFrom
                    // would always return false. The shared namespace/name is enough.
                    var pluginTypes = pluginAsm.GetTypes()
                        .Where(t => !t.IsInterface && !t.IsAbstract)
                        .Where(t => t.GetMethod("Apply", applySignature) != null)
                        .Where(t => t.GetProperty("Name", typeof(string)) != null)
                        .Where(t => t.GetProperty("InterfaceVersion", typeof(int)) != null)
                        .ToList();

                    if (pluginTypes.Count == 0)
                    {
                        Console.WriteLine("  -> No plugin type found in " + Path.GetFileName(dllPath) + ". Skipping.");
                        continue;
                    }

                    foreach (var pluginType in pluginTypes)
                    {
                        try
                        {
                            var instance = Activator.CreateInstance(pluginType);
                            var nameProp = pluginType.GetProperty("Name");
                            var versionProp = pluginType.GetProperty("InterfaceVersion");
                            var applyMethod = pluginType.GetMethod("Apply");

                            string pluginName = nameProp.GetValue(instance) as string ?? pluginType.Name;
                            int pluginVersion = (int)(versionProp.GetValue(instance) ?? 0);

                            Console.WriteLine("  -> Applying plugin: " + pluginName + " (InterfaceVersion=" + pluginVersion + ")");

                            if (pluginVersion > HostInterfaceVersion)
                            {
                                Console.WriteLine("  -> WARNING: Plugin interface version (" + pluginVersion +
                                                   ") is newer than host version (" + HostInterfaceVersion + "). " +
                                                   "Continuing anyway, but incompatibilities may occur.");
                            }

                            applyMethod.Invoke(instance, new object[] { turzxAssembly, turzxDir });
                            Console.WriteLine("  -> Plugin '" + pluginName + "' applied successfully.");
                        }
                        catch (Exception applyEx)
                        {
                            Console.WriteLine("  -> ERROR applying plugin type " + pluginType.FullName + ": " + applyEx.Message);
                            if (applyEx.InnerException != null)
                                Console.WriteLine("     Inner: " + applyEx.InnerException.Message);
                        }
                    }
                }
                catch (Exception loadEx)
                {
                    Console.WriteLine("ERROR loading " + Path.GetFileName(dllPath) + ": " + loadEx.Message);
                }
            }
        }

        static void RegisterPowerModeRecovery(Assembly asm)
        {
            try
            {
                SystemEvents.PowerModeChanged += (sender, e) =>
                {
                    PowerModeRecovery.Handle(e, () => QueueResumeRecovery(asm));
                };

                Console.WriteLine("A088 watchdog: conditional resume recovery enabled");
            }
            catch (Exception ex)
            {
                Console.WriteLine("A088 watchdog: resume recovery unavailable: " + ex.Message);
            }
        }

        static void QueueResumeRecovery(Assembly asm)
        {
            if (System.Threading.Interlocked.Exchange(ref resumeRecoveryRunning, 1) != 0)
                return;

            try
            {
                if (System.Threading.ThreadPool.QueueUserWorkItem(_ => RecoverAfterResume(asm)))
                    return;

                System.Threading.Interlocked.Exchange(ref resumeRecoveryRunning, 0);
                Console.WriteLine("A088 watchdog: could not queue resume recovery");
            }
            catch (Exception ex)
            {
                System.Threading.Interlocked.Exchange(ref resumeRecoveryRunning, 0);
                Console.WriteLine("A088 watchdog: could not start resume recovery: " + ex.Message);
            }
        }

        static void RecoverAfterResume(Assembly asm)
        {
            bool releaseRecovery = true;
            try
            {
                Console.WriteLine("A088 watchdog: Resume observed; waiting for TURZX to settle...");
                System.Threading.Thread.Sleep(10000);

                bool operationPending;
                var startTask = InvokeConditionalRecovery(asm, out operationPending);
                if (operationPending)
                {
                    releaseRecovery = false;
                    return;
                }

                if (startTask == null || !startTask.Wait(TimeSpan.FromSeconds(45)))
                {
                    if (startTask != null && !startTask.IsCompleted)
                    {
                        startTask.ContinueWith(_ =>
                            System.Threading.Interlocked.Exchange(ref resumeRecoveryRunning, 0),
                            TaskScheduler.Default);
                        releaseRecovery = false;
                    }

                    Console.WriteLine("A088 watchdog: conditional recovery timed out");
                    return;
                }

                Console.WriteLine("A088 watchdog: conditional recovery result=" + startTask.Result);
            }
            catch (Exception ex)
            {
                Console.WriteLine("A088 watchdog: conditional recovery failed: " + ex.Message);
            }
            finally
            {
                if (releaseRecovery)
                    System.Threading.Interlocked.Exchange(ref resumeRecoveryRunning, 0);
            }
        }

        static Task<bool> InvokeConditionalRecovery(Assembly asm, out bool operationPending)
        {
            operationPending = false;
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
                return Task.FromResult(false);

            Task<bool> startTask = null;
            var operation = dispatcher.BeginInvoke(new Action(() =>
            {
                startTask = StartOnlyIfA088MonitorStopped(asm);
            }));
            var status = operation.Wait(TimeSpan.FromSeconds(30));
            if (status != System.Windows.Threading.DispatcherOperationStatus.Completed)
            {
                if (operation.Abort())
                    throw new TimeoutException("TURZX resume state check exceeded 30 seconds");

                operationPending = true;
                operation.Completed += (sender, e) =>
                    System.Threading.Interlocked.Exchange(ref resumeRecoveryRunning, 0);
                throw new TimeoutException("TURZX resume state check is still running");
            }

            return startTask ?? Task.FromResult(false);
        }

        static Task<bool> StartOnlyIfA088MonitorStopped(Assembly asm)
        {
            var monitorType = asm.GetType("UsbMonitorL.Monitor");
            var monitorListProp = monitorType?.GetProperty("MonitorList",
                BindingFlags.Static | BindingFlags.Public);
            var monitors = monitorListProp?.GetValue(null) as System.Collections.IEnumerable;
            if (monitors == null)
                return Task.FromResult(false);

            foreach (var monitor in monitors)
            {
                var monitorTypeInstance = monitor.GetType();
                var screenDev = monitorTypeInstance.GetProperty("screenDev",
                    BindingFlags.Instance | BindingFlags.Public)?.GetValue(monitor);
                var devCode = screenDev?.GetType().GetProperty("dev_code")?.GetValue(screenDev) as string;
                if (devCode != "VID_1CBE&PID_A088")
                    continue;

                var activeProp = monitorTypeInstance.GetProperty("isActive",
                    BindingFlags.Instance | BindingFlags.Public);
                var stateProp = monitorTypeInstance.GetProperty("state",
                    BindingFlags.Instance | BindingFlags.Public);
                var isActive = activeProp != null && (bool)activeProp.GetValue(monitor);
                var state = stateProp?.GetValue(monitor)?.ToString();
                Console.WriteLine($"A088 watchdog: state={state}, isActive={isActive}");

                if (isActive || state == "start" || state == "running")
                {
                    Console.WriteLine("A088 watchdog: monitor is active; no recovery required");
                    return Task.FromResult(true);
                }

                if (state != "stop" && state != "readyStop")
                {
                    Console.WriteLine("A088 watchdog: monitor state is not safely recoverable");
                    return Task.FromResult(false);
                }

                if (stateProp == null || !stateProp.PropertyType.IsEnum)
                    return Task.FromResult(false);

                var startMethod = monitorTypeInstance.GetMethods(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(method => method.MetadataToken == A088StartMonitorMethodToken);
                if (startMethod == null)
                    return Task.FromResult(false);

                stateProp.SetValue(monitor, Enum.Parse(stateProp.PropertyType, "start"));
                Console.WriteLine("A088 watchdog: starting TURZX Run path once");
                return startMethod.Invoke(monitor, new object[] { 8 }) as Task<bool> ?? Task.FromResult(false);
            }

            Console.WriteLine("A088 watchdog: no A088 monitor found");
            return Task.FromResult(false);
        }

        static bool PatchA088Device(Assembly asm)
        {
            bool succeeded = true;
            const string A088Code = "VID_1CBE&PID_A088";
            const string TemplateCode = "VID_1CBE&PID_0088";

            try
            {
                var verType = asm.GetType("UsbMonitorL.Version");
                if (verType == null)
                {
                    Console.WriteLine("Patch failed: UsbMonitorL.Version not found");
                    return false;
                }

                var sdProp = verType.GetProperty("ScreenDevs",
                    BindingFlags.Static | BindingFlags.Public);
                if (sdProp == null)
                {
                    Console.WriteLine("Patch failed: Version.ScreenDevs not found");
                    return false;
                }

                var sdList = sdProp.GetValue(null) as System.Collections.IList;
                if (sdList == null)
                {
                    Console.WriteLine("Patch failed: Version.ScreenDevs is null");
                    return false;
                }

                object sd = null;
                object template = null;
                foreach (var candidate in sdList)
                {
                    string dc;
                    try
                    {
                        dc = candidate.GetType().GetProperty("dev_code")?.GetValue(candidate) as string;
                    }
                    catch (Exception deviceEx)
                    {
                        Console.WriteLine("Failed to inspect device template: " + deviceEx.Message);
                        continue;
                    }

                    if (string.Equals(dc, A088Code, StringComparison.OrdinalIgnoreCase))
                    {
                        sd = candidate;
                        break;
                    }

                    if (string.Equals(dc, TemplateCode, StringComparison.OrdinalIgnoreCase))
                        template = candidate;
                }

                if (sd == null)
                {
                    // Newer TURZX builds no longer ship a template for the A088 PID.
                    // Clone the 8.8-inch 480x1920 template and register the A088 hardware ID
                    // so device enumeration (WMI/LibUsb) can match the attached display again.
                    if (template != null)
                    {
                        var cloneable = template as ICloneable;
                        sd = cloneable != null
                            ? cloneable.Clone()
                            : template.GetType()
                                .GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)
                                ?.Invoke(template, null);
                    }

                    if (sd == null)
                    {
                        var newSdType = asm.GetType("UsbMonitorL.ScreenDev");
                        if (newSdType == null)
                        {
                            Console.WriteLine("Patch failed: UsbMonitorL.ScreenDev not found");
                            return false;
                        }
                        sd = Activator.CreateInstance(newSdType);
                    }

                    if (sd == null)
                    {
                        Console.WriteLine("Patch failed: could not create A088 device template");
                        return false;
                    }

                    var newDeviceType = sd.GetType();
                    SetPropertyIfExists(newDeviceType, sd, "dev_code", A088Code);
                    SetPropertyIfExists(newDeviceType, sd, "name", "88inch");
                    SetPropertyIfExists(newDeviceType, sd, "res", "4801920");
                    SetPropertyIfExists(newDeviceType, sd, "width", 480);
                    SetPropertyIfExists(newDeviceType, sd, "height", 1920);
                    SetPropertyIfExists(newDeviceType, sd, "IsPotrit", true);
                    SetPropertyIfExists(newDeviceType, sd, "Is207Lcd", true);
                    SetPropertyIfExists(newDeviceType, sd, "DesktopMode", true);
                    SetPropertyIfExists(newDeviceType, sd, "SN", null);
                    SetPropertyIfExists(newDeviceType, sd, "pnpId", null);
                    SetPropertyIfExists(newDeviceType, sd, "PortName", null);
                    sdList.Add(sd);

                    Console.WriteLine(template != null
                        ? "No A088 device template found; added A088 template cloned from 8.8-inch template"
                        : "No A088 device template found; added new A088 template");
                }
                else
                {
                    Console.WriteLine("Found A088 device template");
                }

                var sdType = sd.GetType();
                Console.WriteLine("Device template properties:");
                try
                {
                    var props = sdType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
                    foreach (var prop in props)
                    {
                        try
                        {
                            Console.WriteLine($"  {prop.Name}: {prop.GetValue(sd)}");
                        }
                        catch { }
                    }
                }
                catch (Exception propsEx)
                {
                    Console.WriteLine("Failed to inspect device properties: " + propsEx.Message);
                }

                var resProp = sdType.GetProperty("res");
                try
                {
                    if (resProp == null)
                        throw new InvalidOperationException("res property not found");

                    resProp.SetValue(sd, "4801920");
                    Console.WriteLine("Patched A088 -> res=4801920");
                }
                catch (Exception resEx)
                {
                    succeeded = false;
                    Console.WriteLine($"Failed to set resolution: {resEx.Message}");
                }

                var widthProp = sdType.GetProperty("width");
                var heightProp = sdType.GetProperty("height");
                if (widthProp != null && heightProp != null)
                {
                    try
                    {
                        var currentWidth = widthProp.GetValue(sd);
                        var currentHeight = heightProp.GetValue(sd);
                        Console.WriteLine($"Current dimensions: width={currentWidth}, height={currentHeight}");

                        if (currentWidth.ToString() != "480" || currentHeight.ToString() != "1920")
                        {
                            widthProp.SetValue(sd, 480);
                            heightProp.SetValue(sd, 1920);
                            Console.WriteLine("Fixed dimensions: width=480, height=1920 (portrait)");
                        }
                    }
                    catch (Exception dimEx)
                    {
                        succeeded = false;
                        Console.WriteLine($"Failed to read or set dimensions: {dimEx.Message}");
                    }
                }
                else
                {
                    succeeded = false;
                    Console.WriteLine("Width/Height properties not found");
                }

                var isPotritProp = sdType.GetProperty("IsPotrit");
                if (isPotritProp != null)
                {
                    try
                    {
                        if (isPotritProp.GetValue(sd).ToString() != "True")
                        {
                            isPotritProp.SetValue(sd, true);
                            Console.WriteLine("Set IsPotrit to True (portrait mode)");
                        }
                    }
                    catch (Exception potritEx)
                    {
                        succeeded = false;
                        Console.WriteLine($"Failed to set IsPotrit: {potritEx.Message}");
                    }
                }
                else
                {
                    succeeded = false;
                    Console.WriteLine("IsPotrit property not found");
                }

                var bgProps = new List<PropertyInfo>();
                try
                {
                    bgProps = sdType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                        .Where(p => p.Name.ToLower().Contains("background") || p.Name.ToLower().Contains("bg"))
                        .ToList();
                }
                catch (Exception bgEx)
                {
                    Console.WriteLine("Failed to inspect background properties: " + bgEx.Message);
                }

                if (bgProps.Any())
                    Console.WriteLine("Found background-related properties:");
                else
                    Console.WriteLine("No background-related properties found in device template");

                foreach (var prop in bgProps)
                {
                    try
                    {
                        Console.WriteLine($"  {prop.Name}: {prop.GetValue(sd)}");
                        if (prop.Name.ToLower().Contains("rotation") || prop.Name.ToLower().Contains("rotate"))
                        {
                            try
                            {
                                prop.SetValue(sd, -90);
                                Console.WriteLine($"Set {prop.Name} to -90 (90 degrees counter-clockwise)");
                            }
                            catch (Exception rotateEx)
                            {
                                succeeded = false;
                                Console.WriteLine($"Failed to set rotation: {rotateEx.Message}");
                            }
                        }
                    }
                    catch { }
                }

                return succeeded;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Patch failed: " + ex.Message);
                return false;
            }
        }

        static void SetPropertyIfExists(Type type, object target, string name, object value)
        {
            try
            {
                var prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.CanWrite)
                    prop.SetValue(target, value);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to set {name}: {ex.Message}");
            }
        }

        static void RunWorker(string dir, bool skipA088 = false)
        {
            // Mutex: Prevent multiple TURZX host processes simultaneously
            const string MutexName = @"Global\TurzxHostActive";
            bool mutexCreated;
            var hostMutex = new System.Threading.Mutex(true, MutexName, out mutexCreated);
            if (!mutexCreated)
            {
                Console.Error.WriteLine("Another TURZX host process is already running (Mutex '" + MutexName + "' is held).");
                Console.Error.WriteLine("Please close the other TurzxPatcher or TurzxSensorLauncher process first,");
                Console.Error.WriteLine("before starting TURZX again. Hosting TURZX.exe simultaneously by");
                Console.Error.WriteLine("multiple loader processes is not supported and leads to USB conflicts.");
                Console.ReadLine();
                return;
            }
            // hostMutex deliberately NOT disposed/released until process end -
            // AppDomain.Unload/process end releases the mutex automatically.
            string exePath = Path.Combine(dir, "TURZX.exe");
            if (!File.Exists(exePath))
            {
                Console.Error.WriteLine("Error: TURZX.exe not found in " + dir);
                Console.ReadLine();
                return;
            }

            Environment.CurrentDirectory = dir;
            Directory.SetCurrentDirectory(dir);

            var asm = Assembly.LoadFrom(exePath);

            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                try
                {
                    var an = new AssemblyName(e.Name);
                    if (an.Name == "UsbMonitorL")
                        return asm;
                    var path = Path.Combine(dir, an.Name + ".dll");
                    if (File.Exists(path)) return Assembly.LoadFrom(path);
                    path = Path.Combine(dir, an.Name);
                    if (File.Exists(path)) return Assembly.LoadFrom(path);
                }
                catch { }
                return null;
            };

            try
            {
                var customManager = new AppDomainManager();
                var eaField = typeof(AppDomainManager).GetField("m_entryAssembly",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                eaField.SetValue(customManager, asm);

                var dmField = typeof(AppDomain).GetField("_domainManager",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                dmField.SetValue(AppDomain.CurrentDomain, customManager);

                Console.WriteLine("Entry: " + Assembly.GetEntryAssembly().GetName().Name);
            }
            catch { }

            if (skipA088)
            {
                Console.WriteLine("Skipping A088 display patch (--no-a088 mode)");
            }
            else
            {
                PatchA088Device(asm);
            }

            // Plugin discovery: search patches\*.dll for ITurzxPatch implementations
            LoadAndApplyPlugins(asm, dir);

            if (!skipA088)
                RegisterPowerModeRecovery(asm);

            try
            {
                var ep = asm.EntryPoint;
                ep.Invoke(null, null);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error: " + ex.Message);
                if (ex.InnerException != null)
                    Console.WriteLine("Inner: " + ex.InnerException.Message);
            }

        }
    }
}

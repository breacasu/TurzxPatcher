using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Linq;
using Microsoft.Win32;
using TurzxShared.Plugins;

namespace TurzxPatcher
{
    class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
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
            try
            {
                var verType = asm.GetType("UsbMonitorL.Version");
                var sdProp = verType.GetProperty("ScreenDevs",
                    BindingFlags.Static | BindingFlags.Public);
                var sdList = sdProp.GetValue(null) as System.Collections.IList;
                foreach (var sd in sdList)
                {
                    var dc = sd.GetType().GetProperty("dev_code").GetValue(sd) as string;
                    if (dc == "VID_1CBE&PID_A088")
                    {
                        Console.WriteLine("Found A088 device template");
                        
                        // Get all properties to understand the structure
                        var sdType = sd.GetType();
                        var props = sdType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
                        
                        Console.WriteLine("Device template properties:");
                        foreach (var prop in props)
                        {
                            try
                            {
                                var val = prop.GetValue(sd);
                                Console.WriteLine($"  {prop.Name}: {val}");
                            }
                            catch { }
                        }
                        
                      // Set the resolution
                        sd.GetType().GetProperty("res").SetValue(sd, "4801920");
                        Console.WriteLine("Patched A088 -> res=4801920");
                        
                        // Fix width/height for portrait orientation (swap them)
                        var widthProp = sdType.GetProperty("width");
                        var heightProp = sdType.GetProperty("height");
                        
                        if (widthProp != null && heightProp != null)
                        {
                            var currentWidth = widthProp.GetValue(sd);
                            var currentHeight = heightProp.GetValue(sd);
                            
                            Console.WriteLine($"Current dimensions: width={currentWidth}, height={currentHeight}");
                            
                            // Swap width and height for portrait orientation
                            if (currentWidth.ToString() == "1920" && currentHeight.ToString() == "480")
                            {
                                try
                                {
                                    widthProp.SetValue(sd, 480);
                                    heightProp.SetValue(sd, 1920);
                                    Console.WriteLine("Fixed dimensions: width=480, height=1920 (portrait)");
                                }
                                catch (Exception dimEx)
                                {
                                    Console.WriteLine($"Failed to set dimensions: {dimEx.Message}");
                                }
                            }
                        }
                        else
                        {
                            Console.WriteLine("Width/Height properties not found");
                        }
                        
                        // Set IsPotrit to True for portrait orientation
                        var isPotritProp = sdType.GetProperty("IsPotrit");
                        if (isPotritProp != null)
                        {
                            var currentVal = isPotritProp.GetValue(sd);
                            Console.WriteLine($"Current IsPotrit value: {currentVal}");
                            
                            if (currentVal.ToString() != "True")
                            {
                                try
                                {
                                    isPotritProp.SetValue(sd, true);
                                    Console.WriteLine("Set IsPotrit to True (portrait mode)");
                                }
                                catch (Exception potritEx)
                                {
                                    Console.WriteLine($"Failed to set IsPotrit: {potritEx.Message}");
                                }
                            }
                        }
                        else
                        {
                            Console.WriteLine("IsPotrit property not found");
                        }
                        
                        // Look for background rotation properties to fix 90-degree offset
                        var bgProps = sdType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                            .Where(p => p.Name.ToLower().Contains("background") || p.Name.ToLower().Contains("bg"))
                            .ToList();
                        
                        if (bgProps.Any())
                        {
                            Console.WriteLine("Found background-related properties:");
                            foreach (var prop in bgProps)
                            {
                                try
                                {
                                    var val = prop.GetValue(sd);
                                    Console.WriteLine($"  {prop.Name}: {val}");
                                    
                                    // Look for rotation-related background properties
                                    if (prop.Name.ToLower().Contains("rotation") || prop.Name.ToLower().Contains("rotate"))
                                    {
                                        var currentVal = prop.GetValue(sd);
                                        Console.WriteLine($"  Found rotation property: {prop.Name} = {currentVal}");
                                        
                                        // Try setting to -90 (90 degrees counter-clockwise) to fix background offset
                                        try
                                        {
                                            prop.SetValue(sd, -90);
                                            Console.WriteLine($"Set {prop.Name} to -90 (90 degrees counter-clockwise)");
                                        }
                                        catch (Exception rotateEx)
                                        {
                                            Console.WriteLine($"Failed to set rotation: {rotateEx.Message}");
                                        }
                                    }
                                }
                                catch { }
                            }
                        }
                        else
                        {
                            Console.WriteLine("No background-related properties found in device template");
                        }
                        
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Patch failed: " + ex.Message);
            }
            }

            // Plugin discovery: search patches\*.dll for ITurzxPatch implementations
            LoadAndApplyPlugins(asm, dir);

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

            // A088 watchdog — only needed when A088 patch is active
            if (!skipA088)
            {
            // Add watchdog for display reset handling
          try
            {
                var watchThread = new System.Threading.Thread(() =>
                {
                    bool displayActive = false;
                    DateTime lastDisplayUpdate = DateTime.MinValue;

                    while (true)
                    {
                        try
                        {
                            var verType = asm.GetType("UsbMonitorL.Version");
                            var sdProp = verType.GetProperty("ScreenDevs",
                                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
                            var sdList = sdProp.GetValue(null) as System.Collections.IList;

                            foreach (var sd in sdList)
                            {
                                var devCode = sd.GetType().GetProperty("dev_code").GetValue(sd) as string;
                                if (devCode == "VID_1CBE&PID_A088")
                                {
                                    var res = sd.GetType().GetProperty("res").GetValue(sd) as string;
                                    var isPotrit = sd.GetType().GetProperty("IsPotrit").GetValue(sd) as bool?;
                                    
                                    Console.WriteLine($"Watchdog: A088 state - res={res}, IsPotrit={isPotrit}");

                                    // Check if display is showing something (not completely black)
                                    if (res != null && res != "0000000")
                                    {
                                        displayActive = true;
                                        lastDisplayUpdate = DateTime.Now;
                                    }
                                    
                                    // If display has been inactive for too long, force re-initialization
                                    if (!displayActive && (DateTime.Now - lastDisplayUpdate).TotalSeconds > 30)
                                    {
                                        Console.WriteLine("Watchdog: Display appears inactive, attempting re-initialization...");
                                        try
                                        {
                                            // Try to trigger a device re-enumeration
                                            var monitorType = asm.GetType("UsbMonitorL.Monitor");
                                            if (monitorType != null)
                                            {
                                                var scanMethod = monitorType.GetMethod("ScanMonitor",
                                                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
                                                if (scanMethod != null)
                                                {
                                                    Console.WriteLine("Watchdog: Calling ScanMonitor for re-init...");
                                                    scanMethod.Invoke(null, null);
                                                    
                                                    // Wait for re-initialization to complete
                                                    System.Threading.Thread.Sleep(5000);
                                                    
                                                    // Check if display is now active
                                                    var newRes = sd.GetType().GetProperty("res").GetValue(sd) as string;
                                                    if (newRes != null && newRes != "0000000")
                                                    {
                                                        Console.WriteLine("Watchdog: Re-initialization successful");
                                                        displayActive = true;
                                                    }
                                                }
                                            }
                                        }
                                        catch (Exception reInitEx)
                                        {
                                            Console.WriteLine("Watchdog: Re-initialization failed: " + reInitEx.Message);
                                        }
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("Watchdog error: " + ex.Message);
                        }

                        System.Threading.Thread.Sleep(3000);
                    }
                });
                watchThread.IsBackground = true;
                watchThread.Start();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Watchdog setup failed: " + ex.Message);
            }
            }
        }
    }
}

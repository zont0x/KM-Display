using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using KmVdd.Vdd;

namespace KmVdd
{
    internal static class Cli
    {
        static IntPtr VddHandle = IntPtr.Zero;

        public static int Execute(string[] args)
        {
            AttachConsole(-1);
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }

            if (args.Length == 0)
            {
                PrintUsage();
                return 0;
            }

            try
            {
                switch (args[0].ToLowerInvariant())
                {
                    case "add":
                    case "-a":
                        return AddDisplay();
                    case "remove":
                    case "-r":
                        return RemoveDisplay(args.Skip(1).ToArray());
                    case "list":
                    case "-l":
                        return ListDisplays();
                    case "set":
                    case "-s":
                        return SetDisplay(args.Skip(1).ToArray());
                    case "version":
                    case "-v":
                        return PrintVersion();
                    case "driver-install":
                        return InstallDriver();
                    case "driver-uninstall":
                        return UninstallDriver();
                    case "driver-status":
                        return PrintDriverStatus();
                    default:
                        PrintUsage();
                        return 0;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                return 1;
            }
            finally
            {
                Core.CloseHandle(VddHandle);
                VddHandle = IntPtr.Zero;
            }
        }

        static Device.Status PrepareVdd()
        {
            var status = Core.QueryStatus(out _);
            if (status == Device.Status.NOT_INSTALLED)
                throw new Exception("The driver is not found, please install it first.");
            if (status != Device.Status.OK)
                throw new Exception($"The driver is not OK, got status {status}.");

            if (!Core.OpenHandle(out VddHandle))
                throw new Exception("Failed to obtain the driver device handle.");

            return status;
        }

        static int AddDisplay()
        {
            var displays = Core.GetDisplays();
            if (displays.Count >= Core.MAX_DISPLAYS)
                throw new Exception($"Exceeded limit ({Core.MAX_DISPLAYS}), could not add more displays.");

            PrepareVdd();

            if (Core.AddDisplay(VddHandle, out int index))
            {
                Console.WriteLine($"Added a virtual display with index {index}.");
                return 0;
            }

            throw new Exception("Failed to add a virtual display.");
        }

        static int RemoveDisplay(string[] args)
        {
            bool removeAll = args.Length >= 1 && (args[0] == "all" || args[0] == "*");
            int index = -1;
            bool hasIndex = !removeAll && args.Length >= 1 && int.TryParse(args[0], out index);

            var displays = Core.GetDisplays();
            if (displays.Count == 0)
            {
                Console.WriteLine("No virtual display available.");
                return 0;
            }

            if (removeAll)
            {
                PrepareVdd();
                int failed = 0;
                for (int i = displays.Count - 1; i >= 0; i--)
                {
                    if (!Core.RemoveDisplay(VddHandle, displays[i].DisplayIndex))
                    {
                        failed++;
                        Console.WriteLine($"Warning: failed to remove display at index {displays[i].DisplayIndex}.");
                    }
                }

                if (failed > 0)
                {
                    Console.WriteLine($"Removed {displays.Count - failed}/{displays.Count} displays.");
                    return 1;
                }

                Console.WriteLine("Removed all added displays.");
                return 0;
            }

            var display = hasIndex
                ? displays.FirstOrDefault(d => d.DisplayIndex == index)
                : displays.LastOrDefault();

            if (display == null)
                throw new Exception($"Display index {index} is not found.");

            PrepareVdd();
            if (!Core.RemoveDisplay(VddHandle, display.DisplayIndex))
                throw new Exception($"Failed to remove the display at index {display.DisplayIndex}.");

            Console.WriteLine($"Removed display at index {display.DisplayIndex}.");
            return 0;
        }

        static int ListDisplays()
        {
            var displays = Core.GetDisplays();
            if (displays.Count == 0)
            {
                Console.WriteLine("No virtual displays present.");
                return 0;
            }

            foreach (var display in displays)
            {
                Console.WriteLine($"Index: {display.DisplayIndex}");
                Console.WriteLine($"  - Device: {display.DeviceName}");
                Console.WriteLine($"  - Number: {display.Identifier}");
                Console.WriteLine($"  - Name: {display.DisplayName}");
                if (display.Active)
                {
                    Console.WriteLine($"  - Mode: {display.CurrentMode}");
                    Console.WriteLine($"  - Orientation: {display.CurrentOrientation} ({(int)display.CurrentOrientation * 90}°)");
                }
                else
                {
                    Console.WriteLine("  - Offline (phantom device)");
                }
            }

            return 0;
        }

        static int SetDisplay(string[] args)
        {
            if (args.Length < 2)
                throw new Exception("Missing display index and mode.");

            if (!int.TryParse(args[0], out int index))
                throw new Exception($"Invalid display index '{args[0]}'.");

            var displays = Core.GetDisplays();
            if (displays.Count == 0)
            {
                Console.WriteLine("No virtual display available.");
                return 0;
            }

            var display = displays.FirstOrDefault(d => d.DisplayIndex == index);
            if (display == null)
                throw new Exception($"Display index {index} is not found.");

            string mode = string.Join(" ", args.Skip(1));
            var parts = mode.Split('x', 'X', '@', 'r');
            int? width = null, height = null, hz = null;
            if (parts.Length >= 1 && int.TryParse(parts[0], out int w)) width = w;
            if (parts.Length >= 2 && int.TryParse(parts[1], out int h)) height = h;
            if (parts.Length >= 3 && int.TryParse(parts[2], out int r)) hz = r;

            if (width == null && height == null && hz == null)
                throw new Exception("Nothing to do, recheck your syntax.");

            if (!display.ChangeMode(width, height, hz, null))
                throw new Exception($"Failed to set, display mode '{mode}' is not supported.");

            Console.WriteLine($"Display index {index} is set to '{mode}'.");
            return 0;
        }

        static int PrintVersion()
        {
            var status = Core.QueryStatus(out var version);
            Console.WriteLine(Core.ADAPTER);
            Console.WriteLine($"- Status: {status}");
            Console.WriteLine($"- Version: {version.Major}.{version.Minor}");
            return (int)status;
        }

        static string ResultFile => Path.Combine(Path.GetTempPath(), "kmdisplay-driver-result.txt");

        static void WriteResult(string result)
        {
            try { File.WriteAllText(ResultFile, result); } catch { }
        }

        static int InstallDriver()
        {
            if (!Helper.IsAdmin())
            {
                WriteResult("ADMIN_REQUIRED");
                Console.WriteLine("Administrator privileges are required.");
                return 1;
            }

            try
            {
                var result = DriverSetup.Install();
                WriteResult(result);
                Console.WriteLine(result);
                return result == "OK" ? 0 : 1;
            }
            catch (Exception ex)
            {
                WriteResult("Exception: " + ex.Message);
                Console.WriteLine(ex);
                return 1;
            }
        }

        static int UninstallDriver()
        {
            if (!Helper.IsAdmin())
            {
                WriteResult("ADMIN_REQUIRED");
                Console.WriteLine("Administrator privileges are required.");
                return 1;
            }

            try
            {
                var result = DriverSetup.Uninstall();
                WriteResult(result);
                Console.WriteLine(result);
                return result == "OK" ? 0 : 1;
            }
            catch (Exception ex)
            {
                WriteResult("Exception: " + ex.Message);
                Console.WriteLine(ex);
                return 1;
            }
        }

        static int PrintDriverStatus()
        {
            var status = Core.QueryStatus(out var version);
            Console.WriteLine($"Status: {status}");
            Console.WriteLine(version == null ? "Version: -" : $"Version: {version.Major}.{version.Minor}");
            return (int)status;
        }

        static void PrintUsage()
        {
            Console.WriteLine($"{Program.AppName} {Program.AppVersion}");
            Console.WriteLine();
            Console.WriteLine("Usage:");
            Console.WriteLine("  add                         Add a virtual display");
            Console.WriteLine("  remove [index|all]          Remove last, by index, or remove all");
            Console.WriteLine("  list                        List virtual displays and specs");
            Console.WriteLine("  set <index> <WxH[@Hz]>      Apply a display mode");
            Console.WriteLine("  version                     Print driver status and version");
            Console.WriteLine("  driver-install             Install the bundled virtual display driver (admin)");
            Console.WriteLine("  driver-uninstall           Remove the device node and driver package (admin)");
            Console.WriteLine("  driver-status              Print driver install status");
        }

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool AttachConsole(int dwProcessId);
    }
}

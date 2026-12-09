using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace KmVdd.Vdd
{
    internal static class DriverSetup
    {
        public static string DriverDirectory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "driver");
        public static string InfPath => Path.Combine(DriverDirectory, "mm.inf");
        public static string NefconPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "nefconw.exe");

        public static bool BundlePresent() => File.Exists(InfPath);

        public static string Install()
        {
            try
            {
                if (!BundlePresent()) return "Driver bundle not found: " + InfPath;
                if (!File.Exists(NefconPath)) return "nefconw.exe not found: " + NefconPath;

                var node = RunNefcon("--create-device-node",
                    "--hardware-id", Core.HARDWARE_ID,
                    "--class-name", GetClassName(),
                    "--class-guid", Core.CLASS_GUID,
                    "--no-duplicates");
                if (!node.Success) return node.Message;

                var bind = RunNefcon("--install-driver", "--inf-path", InfPath);
                if (!bind.Success) return bind.Message;

                return "OK";
            }
            catch (Exception ex)
            {
                return "Exception: " + ex.Message;
            }
        }

        public static string Uninstall()
        {
            try
            {
                var remove = RunNefcon("--remove-device-node",
                    "--hardware-id", Core.HARDWARE_ID,
                    "--class-guid", Core.CLASS_GUID);
                if (!remove.Success) return remove.Message;

                var unbind = RunNefcon("--uninstall-driver", "--inf-path", InfPath);
                if (!unbind.Success && unbind.Code != 1168) return unbind.Message;

                return "OK";
            }
            catch (Exception ex)
            {
                return "Exception: " + ex.Message;
            }
        }

        static string GetClassName()
        {
            try
            {
                var classGuid = Guid.Parse(Core.CLASS_GUID);
                var sb = new StringBuilder(256);
                if (Native.SetupDiGetINFClassW(InfPath, ref classGuid, sb, sb.Capacity, out _))
                    return sb.ToString();
            }
            catch
            {
            }
            return "Display";
        }

        static (bool Success, int Code, string Message) RunNefcon(params string[] args)
        {
            var psi = new ProcessStartInfo
            {
                FileName = NefconPath,
                Arguments = string.Join(" ", args.Select(Quote)),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = DriverDirectory,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using var proc = Process.Start(psi);
            if (proc == null) return (false, -1, "Failed to start nefconw.exe");

            var outTask = proc.StandardOutput.ReadToEndAsync();
            var errTask = proc.StandardError.ReadToEndAsync();
            if (!proc.WaitForExit(60000))
            {
                try { proc.Kill(); } catch { }
                return (false, -1, "nefconw.exe timed out");
            }

            var output = (SafeResult(outTask) + SafeResult(errTask)).Trim();
            if (proc.ExitCode == 0 || proc.ExitCode == 3010) return (true, proc.ExitCode, output);
            return (false, proc.ExitCode, $"nefconw.exe exited 0x{proc.ExitCode:X8}: {output}");
        }

        static string SafeResult(Task<string> task)
        {
            try { return task.IsCompleted ? task.Result : string.Empty; }
            catch { return string.Empty; }
        }

        static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

        static class Native
        {
            [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetupDiGetINFClassW(string InfName, ref Guid ClassGuid,
                StringBuilder ClassName, int ClassNameSize, out int RequiredSize);
        }
    }
}

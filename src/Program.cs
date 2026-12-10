using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using KmVdd.Vdd;

namespace KmVdd
{
    public static class Program
    {
        public const string AppId = "KMDisplay-SingleInstance";
        public const string AppName = "KM Display";
        public const string AppTitle = "KM Display";
        public const string AppVersion = "1.0.0";

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 0 || (args[0] != "-cli" && args[0] != "-custom"))
                Log.Info("Main start: args=[{0}]", string.Join(" ", args));

            if (args.Length >= 2 && args[0] == "-custom")
            {
                var modes = Display.ParseModes(args[1]);

                if (args.Length >= 3)
                {
                    if (Enum.TryParse<Vdd.Utils.ParentGPU>(args[2], true, out var kind))
                    {
                        Vdd.Utils.SetParentGPU(kind);
                    }
                }

                Vdd.Utils.SetCustomDisplayModes(modes);
                return 0;
            }

            if (args.Length > 0 && args[0] == "-cli")
            {
                args = args.Skip(1).ToArray();
                return Cli.Execute(args);
            }

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                Log.Error("Unhandled exception: {0}", e.ExceptionObject);

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) =>
                Log.Error("WinForms thread exception: {0}", e.Exception);

            if (SingleInstance())
            {
                Config.EnsureStartup();
                App.LoadTranslations();
                Helper.StayAwake(false);

                Application.Run(new Tray());
                Log.Info("Main exit");
            }
            else
            {
                Log.Info("Another instance already running, signaling and exiting");
            }

            return 0;
        }

        static bool SingleInstance()
        {
            bool isOwned = false;
            var signal = new EventWaitHandle(false,
                EventResetMode.AutoReset, AppId, out isOwned);

            if (isOwned)
            {
                Task.Run(() =>
                {
                    while (signal.WaitOne())
                    {
                        Tray.Instance?.Invoke(Tray.Instance.ShowApp);
                    }
                });
            }
            else
            {
                signal.Set();
                signal.Dispose();
            }

            return isOwned;
        }
    }
}

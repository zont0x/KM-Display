using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using KmVdd.Vdd;
using WinForms = System.Windows.Forms;
using Wpf = System.Windows.Controls;

namespace KmVdd
{
    internal class Tray : WinForms.ApplicationContext
    {
        public static Tray Instance { get; private set; }

        WinForms.NotifyIcon TrayIcon;
        Thread GuiThread;

        Wpf.ContextMenu _menu;
        readonly List<Wpf.MenuItem> _langItems = new List<Wpf.MenuItem>();

        Wpf.MenuItem MI_Language;
        Wpf.MenuItem MI_RunOnStartup;
        Wpf.MenuItem MI_RestoreDisplays;
        Wpf.MenuItem MI_FallbackDisplay;
        Wpf.MenuItem MI_KeepScreenOn;

        List<Display.State> SuspendSnapshot;
        int ResumeHandled;
        int InAddDisplay;
        int FallbackDriverIndex = -1;

        System.Threading.Timer FallbackTimer;
        const int FallbackEvaluateDelayMs = 1000;

        static System.Windows.Style MiStyle => (System.Windows.Style)Application.Current.Resources["TrayMenuItem"];
        static System.Windows.Style SepStyle => (System.Windows.Style)Application.Current.Resources["TraySeparator"];
        static System.Windows.Style CtxStyle => (System.Windows.Style)Application.Current.Resources["TrayContextMenu"];

        public Tray()
        {
            Log.Info("Tray initializing");
            Instance = this;
            Controller.Start();

            GuiThread = new Thread(App.Main);
            GuiThread.IsBackground = true;
            GuiThread.SetApartmentState(ApartmentState.STA);
            GuiThread.Start();
            Log.Info("Tray: GUI thread started");

            var appIcon = System.Drawing.Icon.ExtractAssociatedIcon(WinForms.Application.ExecutablePath);

            TrayIcon = new WinForms.NotifyIcon()
            {
                Text = Program.AppName,
                Icon = appIcon,
                Visible = true,
            };

            TrayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Right)
                    OpenWpfMenu();
            };

            ApplyMenuTheme();
            UpdateContent();
            Log.Info("Tray: menu content updated");

            TrayIcon.DoubleClick += delegate { ShowApp(); };
            TrayIcon.Visible = true;

            FallbackTimer = new System.Threading.Timer(EvaluateFallback,
                null, Timeout.Infinite, Timeout.Infinite);

            SystemEvents.SessionEnding += SaveDisplayState;
            SystemEvents.SessionSwitch += SaveDisplayState;
            SystemEvents.DisplaySettingsChanged += SaveDisplayState;
            SystemEvents.DisplaySettingsChanged += ScheduleFallbackEvaluation;
            PowerEvents.PowerModeChanged += OnPowerModeChanged;

            Task.Run(() =>
            {
                try
                {
                    if (!Controller.WaitForReady(10000))
                        return;

                    RestoreDisplays();
                    FallbackTimer?.Change(0, Timeout.Infinite);
                }
                catch (Exception ex)
                {
                    Log.Warn("Startup restore: {0}", ex.Message);
                }
            });
        }

        public void HandleVddError(Exception ex)
        {
            string message = null;

            if (ex is ErrorDriverStatus errStatus)
            {
                switch (errStatus.Status)
                {
                    case Device.Status.RESTART_REQUIRED:
                        message = App.GetTranslation("t_msg_must_restart_pc");
                        break;
                    case Device.Status.DISABLED:
                        message = App.GetTranslation("t_msg_driver_is_disabled", Core.ADAPTER);
                        break;
                    case Device.Status.NOT_INSTALLED:
                        message = App.GetTranslation("t_msg_please_install_driver");
                        break;
                    default:
                        message = App.GetTranslation("t_msg_driver_status_not_ok", errStatus.Status);
                        break;
                }
            }
            else if (ex is ErrorDeviceHandle)
            {
                message = App.GetTranslation("t_msg_failed_to_obtain_handle");
            }
            else if (ex is ErrorExceededLimit errLimit)
            {
                message = App.GetTranslation("t_msg_exceeded_display_limit", errLimit.Limit);
            }
            else if (ex is ErrorOperationFailed errOperation)
            {
                switch (errOperation.Type)
                {
                    case ErrorOperationFailed.Operation.AddDisplay:
                        message = App.GetTranslation("t_msg_failed_to_add_display");
                        break;
                    case ErrorOperationFailed.Operation.RemoveDisplay:
                        message = App.GetTranslation("t_msg_failed_to_remove_display");
                        break;
                }
            }
            else
            {
                message = ex.ToString();
            }

            if (message != null)
            {
                Ui.ThemeDialog.Show(message, false);
            }
        }

        void RestoreDisplays()
        {
            if (!Config.RestoreDisplays)
                return;

            var states = Display.UnpackStates(Config.SavedDisplays);
            if (states.Count == 0)
                return;

            RestoreFromStates(states);
        }

        void RestoreFromStates(List<Display.State> states)
        {
            int wanted = Math.Min(states.Count, Core.MAX_DISPLAYS);

            int existing = Core.GetDisplays().Count;
            int toAdd = Math.Max(0, wanted - existing);
            Log.Info("Restore: wanted={0} existing={1} toAdd={2}", wanted, existing, toAdd);

            for (int i = 0; i < toAdd; i++)
            {
                try
                {
                    Controller.AddDisplay();

                    if (i + 1 < toAdd)
                        Thread.Sleep(500);
                }
                catch (Exception ex)
                {
                    Log.Warn("Restore: add {0}/{1} failed: {2}", i + 1, toAdd, ex.Message);
                    break;
                }
            }

            List<Display> displays = null;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                displays = Core.GetDisplays();
                if (displays.Count >= wanted)
                    break;
                Thread.Sleep(100);
            }
            if (displays == null || displays.Count == 0)
            {
                Log.Warn("Restore: no displays visible after add");
                return;
            }

            int n = Math.Min(displays.Count, states.Count);
            bool anyDeferred = false;
            for (int i = 0; i < n; i++)
            {
                if (!displays[i].Active)
                    continue;

                var s = states[i];
                if (s.Width <= 0 || s.Height <= 0 || s.Hz <= 0)
                    continue;

                if (displays[i].ChangeMode(s.Width, s.Height, s.Hz, s.Orientation, defer: true))
                    anyDeferred = true;
                else
                    Log.Warn("Restore: ChangeMode[{0}] {1}x{2}@{3}/{4} failed",
                        i, s.Width, s.Height, s.Hz, (int)s.Orientation);
            }

            if (anyDeferred)
            {
                Display.CommitChanges();
                Log.Info("Restore: committed {0} mode change(s)", n);
            }
        }

        void ScheduleFallbackEvaluation(object sender, EventArgs e)
        {
            FallbackTimer?.Change(FallbackEvaluateDelayMs, Timeout.Infinite);
        }

        void EvaluateFallback(object state)
        {
            try
            {
                EvaluateFallbackCore();
            }
            catch (Exception ex)
            {
                Log.Warn("Fallback evaluate: {0}", ex.Message);
            }
        }

        void EvaluateFallbackCore()
        {
            if (!Config.FallbackDisplay) return;
            if (Controller.IsSuspended) return;

            var parsecs = Core.GetDisplays();
            int physical = Core.CountPhysicalDisplays();

            if (FallbackDriverIndex >= 0)
            {
                bool stillThere = false;
                foreach (var d in parsecs)
                    if (d.DisplayIndex == FallbackDriverIndex) { stillThere = true; break; }
                if (!stillThere)
                    FallbackDriverIndex = -1;
            }

            if (physical == 0 && parsecs.Count == 0)
            {
                try
                {
                    Controller.AddDisplay(out int idx);
                    FallbackDriverIndex = idx;
                    Log.Info("Fallback: added (no display present), index={0}", idx);
                }
                catch (Exception ex)
                {
                    Log.Warn("Fallback: add failed: {0}", ex.Message);
                }
            }
            else if (physical > 0 && FallbackDriverIndex >= 0)
            {
                Log.Info("Fallback: physical display present, removing fallback index={0}", FallbackDriverIndex);
                try { Controller.RemoveDisplay(FallbackDriverIndex); }
                catch (Exception ex) { Log.Warn("Fallback: remove failed: {0}", ex.Message); }
                FallbackDriverIndex = -1;
            }
        }

        void OnPowerModeChanged(object sender, PowerEvents.PowerBroadcastType type)
        {
            Log.Info("Power event: {0}", type);
            switch (type)
            {
                case PowerEvents.PowerBroadcastType.PBT_APMSUSPEND:
                case PowerEvents.PowerBroadcastType.PBT_APMSTANDBY:
                    Interlocked.Exchange(ref ResumeHandled, 0);
                    FallbackDriverIndex = -1;
                    try { SuspendSnapshot = Controller.Suspend(); }
                    catch (Exception ex) { Log.Warn("Suspend threw: {0}", ex.Message); }
                    break;

                case PowerEvents.PowerBroadcastType.PBT_APMRESUMEAUTOMATIC:
                case PowerEvents.PowerBroadcastType.PBT_APMRESUMESUSPEND:
                case PowerEvents.PowerBroadcastType.PBT_APMRESUMESTANDBY:
                case PowerEvents.PowerBroadcastType.PBT_APMRESUMECRITICAL:
                    if (Interlocked.Exchange(ref ResumeHandled, 1) == 0)
                        Task.Run(OnResume);
                    else
                        Log.Debug("Resume event coalesced (already handled)");
                    break;
            }
        }

        void OnResume()
        {
            try
            {
                Log.Info("Resume: begin");
                Controller.Resume();
                if (!Controller.WaitForReady(10000))
                {
                    Log.Warn("Resume: timed out waiting for driver handle");
                    return;
                }

                var snap = Interlocked.Exchange(ref SuspendSnapshot, null);
                if (snap == null || snap.Count == 0)
                {
                    Log.Info("Resume: no snapshot to restore");
                    return;
                }

                RestoreFromStates(snap);
                Log.Info("Resume: done");
            }
            catch (Exception ex) { Log.Error("Resume threw: {0}", ex); }
        }

        public void AddDisplay(object sender, EventArgs e)
        {
            if (Interlocked.Exchange(ref InAddDisplay, 1) != 0)
                return;

            try
            {
                Controller.AddDisplay();
            }
            catch (Exception ex)
            {
                HandleVddError(ex);
            }
            finally
            {
                Interlocked.Exchange(ref InAddDisplay, 0);
            }
        }

        public void RemoveDisplay(int index)
        {
            try
            {
                Controller.RemoveDisplay(index);
            }
            catch (ErrorOperationFailed)
            {
                Ui.ThemeDialog.Show(App.GetTranslation("t_msg_failed_to_remove_display"), false);
            }
        }

        public void RemoveLastDisplay(object sender, EventArgs e)
        {
            try
            {
                Controller.RemoveLastDisplay();
            }
            catch (ErrorOperationFailed)
            {
                Ui.ThemeDialog.Show(App.GetTranslation("t_msg_failed_to_remove_display"), false);
            }
        }

        public void QueryDriver(object sender, EventArgs e)
        {
            ShowApp();

            var status = Core.QueryStatus(out var version);

            Ui.ThemeDialog.Show(
                $"{Core.ADAPTER}\n\n" +
                $"- Version: {version}\n" +
                $"- {App.GetTranslation("t_msg_driver_status")}: {status}", false);
        }

        void OptionsCheck(Wpf.MenuItem mi)
        {
            if (mi == MI_RunOnStartup)
                Config.RunOnStartup = mi.IsChecked == true;
            else if (mi == MI_RestoreDisplays)
            {
                Config.RestoreDisplays = mi.IsChecked == true;
                if (mi.IsChecked == true)
                {
                    SaveDisplayState(null, EventArgs.Empty);
                }
                else
                {
                    Config.SavedDisplays = string.Empty;
                }
            }
            else if (mi == MI_FallbackDisplay)
            {
                Config.FallbackDisplay = mi.IsChecked == true;
                if (mi.IsChecked == true)
                {
                    FallbackTimer?.Change(0, Timeout.Infinite);
                }
                else if (FallbackDriverIndex >= 0)
                {
                    try { Controller.RemoveDisplay(FallbackDriverIndex); }
                    catch { }
                    FallbackDriverIndex = -1;
                }
            }
            else if (mi == MI_KeepScreenOn)
                Config.KeepScreenOn = mi.IsChecked == true;
        }

        void SaveDisplayState(object sender, EventArgs e)
        {
            try
            {
                if (Controller.IsSuspended)
                    return;

                if (!Config.RestoreDisplays)
                    return;

                var displays = Core.GetDisplays();
                var states = new List<Display.State>(displays.Count);
                foreach (var d in displays)
                {
                    if (d.Active && d.CurrentMode != null)
                        states.Add(d.Snapshot());
                }
                Config.SavedDisplays = Display.PackStates(states);
            }
            catch (Exception ex)
            {
                Log.Warn("SaveDisplayState: {0}", ex.Message);
            }
        }

        public void ShowApp()
        {
            MainWindow.Instance?.Dispatcher
                .Invoke(MainWindow.Instance.ShowMe);
        }

        void OpenWpfMenu()
        {
            var disp = App.Current?.Dispatcher;
            if (disp == null) return;
            if (disp.CheckAccess())
                ToggleMenu();
            else
                disp.Invoke(ToggleMenu);
        }

        void ToggleMenu()
        {
            if (_menu != null && _menu.IsOpen)
            {
                CloseMenu();
                return;
            }
            ShowMenu();
        }

        void ShowMenu()
        {
            if (_menu == null)
                BuildMenu();
            SyncChecks();
            UpdateContent();

            _menu.PlacementTarget = MainWindow.Instance;
            _menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            _menu.IsOpen = true;
        }

        void CloseMenu()
        {
            if (_menu != null)
                _menu.IsOpen = false;
        }

        void BuildMenu()
        {
            _menu = new Wpf.ContextMenu { Style = CtxStyle };

            var top = MakeItem(Program.AppName, null, (s, e) => { QueryDriver(s, e); CloseMenu(); });
            _menu.Items.Add(top);
            _menu.Items.Add(new Wpf.Separator { Style = SepStyle });

            var add = MakeItem(null, "t_add_display", (s, e) => { AddDisplay(s, e); CloseMenu(); });
            _menu.Items.Add(add);

            var remove = MakeItem(null, "t_remove_last_display", (s, e) => { RemoveLastDisplay(s, e); CloseMenu(); });
            _menu.Items.Add(remove);

            _menu.Items.Add(new Wpf.Separator { Style = SepStyle });

            var opt = new Wpf.MenuItem { Tag = "t_options", Style = MiStyle };
            MI_RunOnStartup = CheckItem("t_run_on_startup", Config.RunOnStartup, opt);
            MI_RestoreDisplays = CheckItem("t_restore_displays", Config.RestoreDisplays, opt);
            opt.Items.Add(new Wpf.Separator { Style = SepStyle });
            MI_FallbackDisplay = CheckItem("t_fallback_display", Config.FallbackDisplay, opt);
            MI_KeepScreenOn = CheckItem("t_keep_screen_on", Config.KeepScreenOn, opt);
            _menu.Items.Add(opt);

            MI_Language = new Wpf.MenuItem { Tag = "t_language", Style = MiStyle };
            foreach (var lang in App.Languages)
            {
                var li = new Wpf.MenuItem
                {
                    Header = lang,
                    Tag = lang,
                    Style = MiStyle,
                    IsCheckable = true,
                    IsChecked = Config.Language == lang,
                };
                li.Click += SetLanguage;
                _langItems.Add(li);
                MI_Language.Items.Add(li);
            }
            _menu.Items.Add(MI_Language);

            _menu.Items.Add(new Wpf.Separator { Style = SepStyle });

            var exit = MakeItem(null, "t_exit", (s, e) => { Exit(s, e); CloseMenu(); });
            _menu.Items.Add(exit);
        }

        static Wpf.MenuItem MakeItem(object header, object tag, System.Windows.RoutedEventHandler onClick)
        {
            var mi = new Wpf.MenuItem { Header = header, Tag = tag, Style = MiStyle };
            if (onClick != null)
                mi.Click += onClick;
            return mi;
        }

        Wpf.MenuItem CheckItem(string key, bool check, Wpf.MenuItem parent)
        {
            var mi = new Wpf.MenuItem
            {
                Tag = key,
                IsCheckable = true,
                IsChecked = check,
                Style = MiStyle,
            };
            mi.Click += (s, e) => OptionsCheck(mi);
            parent.Items.Add(mi);
            return mi;
        }

        void SyncChecks()
        {
            if (_menu == null) return;
            MI_RunOnStartup.IsChecked = Config.RunOnStartup;
            MI_RestoreDisplays.IsChecked = Config.RestoreDisplays;
            MI_FallbackDisplay.IsChecked = Config.FallbackDisplay;
            MI_KeepScreenOn.IsChecked = Config.KeepScreenOn;
            foreach (var li in _langItems)
                li.IsChecked = (string)li.Tag == Config.Language;
        }

        public void UpdateContent()
        {
            if (_menu == null) return;
            UpdateItem(_menu.Items);

            void UpdateItem(System.Collections.IEnumerable items)
            {
                foreach (var it in items)
                {
                    if (it is Wpf.MenuItem mi)
                    {
                        if (mi.Tag is string tag && tag.StartsWith("t_"))
                            mi.Header = App.GetTranslation(tag);
                        if (mi.HasItems)
                            UpdateItem(mi.Items);
                    }
                }
            }
        }

        void RefreshMenuBrushes()
        {
        }

        public void RefreshMenuTheme()
        {
            var disp = App.Current?.Dispatcher;
            if (disp == null) return;
            if (disp.CheckAccess())
                RefreshMenuBrushes();
            else
                disp.BeginInvoke(RefreshMenuBrushes);
        }

        void ApplyMenuTheme()
        {
        }

        void SaveDisplayState()
        {
            SaveDisplayState(null, EventArgs.Empty);
        }

        void Exit(object sender, EventArgs e)
        {
            var displays = Core.GetDisplays();
            Log.Info("Exit requested ({0} displays, restore={1})", displays.Count, Config.RestoreDisplays);

            if (displays.Count > 0 && !Config.RestoreDisplays)
            {
                if (!Ui.ThemeDialog.Show(App.GetTranslation("t_msg_prompt_leave_all"), true))
                {
                    Log.Info("Exit cancelled by user");
                    return;
                }
            }

            SystemEvents.SessionEnding -= SaveDisplayState;
            SystemEvents.SessionSwitch -= SaveDisplayState;
            SystemEvents.DisplaySettingsChanged -= SaveDisplayState;
            SystemEvents.DisplaySettingsChanged -= ScheduleFallbackEvaluation;
            PowerEvents.PowerModeChanged -= OnPowerModeChanged;
            FallbackTimer?.Dispose();

            SaveDisplayState(null, EventArgs.Empty);

            for (int i = displays.Count - 1; i >= 0; i--)
            {
                try { Controller.RemoveDisplay(displays[i].DisplayIndex); }
                catch (Exception ex)
                {
                    Log.Warn("Exit: remove index {0} failed: {1}", displays[i].DisplayIndex, ex.Message);
                }
            }

            try { Controller.Stop(); }
            catch (Exception ex) { Log.Warn("Exit: controller stop failed: {0}", ex.Message); }

            TrayIcon.Visible = false;

            App.Current?.Dispatcher.BeginInvoke(new Action(() => App.Current.Shutdown()));
            WinForms.Application.Exit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                TrayIcon.Dispose();
            }

            base.Dispose(disposing);
        }

        public void Invoke(Action action)
        {
            var disp = App.Current?.Dispatcher;
            if (disp != null)
                disp.Invoke(action);
            else
                action();
        }

        private void SetLanguage(object sender, System.Windows.RoutedEventArgs e)
        {
            if (sender is Wpf.MenuItem mi && mi.Tag is string lang)
            {
                foreach (var item in _langItems)
                    item.IsChecked = item == mi;

                App.SetLanguage(lang);
                UpdateContent();
            }
        }
    }
}

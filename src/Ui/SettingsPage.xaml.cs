using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using KmVdd;
using KmVdd.Vdd;

namespace KmVdd.Ui
{
    public partial class SettingsPage : UserControl
    {
        bool loading;

        public SettingsPage()
        {
            InitializeComponent();
            loading = true;

            xStartup.IsChecked = Config.RunOnStartup;
            xRestore.IsChecked = Config.RestoreDisplays;
            xFallback.IsChecked = Config.FallbackDisplay;
            xKeepOn.IsChecked = Config.KeepScreenOn;
            xSkipCheck.IsChecked = Config.SkipDriverCheck;

            xLangLabel.Text = T("t_language");
            xThemeLabel.Text = T("t_theme");
            xRefresh.Content = T("t_refresh");
            xInstallDriver.Content = T("t_driver_install");
            xUninstallDriver.Content = T("t_driver_uninstall");

            xLang.Items.Clear();
            foreach (var lang in App.Languages)
                xLang.Items.Add(new ComboBoxItem { Content = lang, Tag = lang });
            SelectByTag(xLang, Config.Language);

            xTheme.Items.Clear();
            xTheme.Items.Add(new ComboBoxItem { Content = T("t_theme_auto"), Tag = "auto" });
            xTheme.Items.Add(new ComboBoxItem { Content = T("t_theme_light"), Tag = "light" });
            xTheme.Items.Add(new ComboBoxItem { Content = T("t_theme_dark"), Tag = "dark" });
            SelectByTag(xTheme, Config.ThemeMode);

            xStartup.Content = T("t_run_on_startup");
            xRestore.Content = T("t_restore_displays");
            xFallback.Content = T("t_fallback_display");
            xKeepOn.Content = T("t_keep_screen_on");
            xSkipCheck.Content = T("t_skip_driver_check");

            loading = false;

            xStartup.Checked += OnStartup;
            xStartup.Unchecked += OnStartup;
            xRestore.Checked += OnRestore;
            xRestore.Unchecked += OnRestore;
            xFallback.Checked += OnFallback;
            xFallback.Unchecked += OnFallback;
            xKeepOn.Checked += OnKeepOn;
            xKeepOn.Unchecked += OnKeepOn;
            xSkipCheck.Checked += OnSkipCheck;
            xSkipCheck.Unchecked += OnSkipCheck;
            xLang.SelectionChanged += OnLanguageChanged;
            xTheme.SelectionChanged += OnThemeChanged;
            xRefresh.Click += (s, e) => RefreshDriver();
            xInstallDriver.Click += OnInstallDriver;
            xUninstallDriver.Click += OnUninstallDriver;

            RefreshDriver();
        }

        static string T(string key) => App.GetTranslation(key);

        static void SelectByTag(ComboBox combo, object tag)
        {
            foreach (ComboBoxItem item in combo.Items)
            {
                if (item.Tag?.ToString() == tag?.ToString())
                {
                    item.IsSelected = true;
                    return;
                }
            }
        }

        void OnStartup(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            Config.RunOnStartup = xStartup.IsChecked == true;
        }

        void OnRestore(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            Config.RestoreDisplays = xRestore.IsChecked == true;
            MainWindow.Instance?.SaveDisplayState();
        }

        void OnFallback(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            Config.FallbackDisplay = xFallback.IsChecked == true;
        }

        void OnKeepOn(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            Config.KeepScreenOn = xKeepOn.IsChecked == true;
        }

        void OnSkipCheck(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            Config.SkipDriverCheck = xSkipCheck.IsChecked == true;
        }

        void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading) return;
            if (xLang.SelectedItem is ComboBoxItem item && item.Tag is string lang)
            {
                App.SetLanguage(lang, true);
                ReloadLabels();
                MainWindow.Instance?.RefreshCards();
                MainWindow.Instance?.ReloadTexts();
                Tray.Instance?.UpdateContent();
            }
        }

        void OnThemeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading) return;
            if (xTheme.SelectedItem is ComboBoxItem item && item.Tag is string mode)
            {
                Config.ThemeMode = mode;
                App.ApplyTheme();
                Tray.Instance?.RefreshMenuTheme();
            }
        }

        public void RefreshDriver()
        {
            var status = Controller.QueryStatus(out var version);
            xStatusLabel.Text = T("t_driver_status");
            xVersionLabel.Text = T("t_driver_version");
            xStatus.Text = T($"t_status_{status}");
            xVersion.Text = version == null ? "-" : $"{version.Major}.{version.Minor}";

            bool present = status == Device.Status.OK
                || status == Device.Status.DISABLED
                || status == Device.Status.UNKNOWN
                || status == Device.Status.UNKNOWN_PROBLEM
                || status == Device.Status.DRIVER_ERROR
                || status == Device.Status.RESTART_REQUIRED
                || status == Device.Status.DISABLED_SERVICE;
            xInstallDriver.IsEnabled = !present;
            xUninstallDriver.IsEnabled = present;
            xDriverHint.Text = present ? string.Empty : T("t_driver_missing_hint");
        }

        static string ResultFile => Path.Combine(Path.GetTempPath(), "kmdisplay-driver-result.txt");

        static void ClearResult()
        {
            try { if (File.Exists(ResultFile)) File.Delete(ResultFile); } catch { }
        }

        static string ReadResult()
        {
            try { return File.Exists(ResultFile) ? File.ReadAllText(ResultFile).Trim() : null; } catch { return null; }
        }

        async Task<string> WaitResult(int timeoutMs)
        {
            var deadline = Environment.TickCount + timeoutMs;
            while (Environment.TickCount < deadline)
            {
                var result = ReadResult();
                if (result != null) return result;
                await Task.Delay(300);
            }
            return null;
        }

        async void OnInstallDriver(object sender, RoutedEventArgs e)
        {
            xInstallDriver.IsEnabled = false;
            xInstallDriver.Content = T("t_installing");
            try
            {
                string result;
                if (Helper.IsAdmin())
                {
                    result = await Task.Run(() => DriverSetup.Install());
                }
                else
                {
                    MainWindow.ShowInfoBar(T("t_msg_admin_request"), true);
                    ClearResult();
                    if (!Helper.RunAdminTask("-cli driver-install", out var launchError))
                    {
                        MainWindow.ShowError(string.Format(T("t_msg_admin_failed"), launchError ?? ""));
                        return;
                    }
                    result = await WaitResult(15000);
                    RefreshDriver();
                    if (result == "OK") MainWindow.ShowInfoBar(T("t_msg_driver_install_ok"), true);
                    else if (result != null && result != "ADMIN_REQUIRED")
                        MainWindow.ShowError(string.Format(T("t_msg_driver_install_failed"), result));
                    else
                        RefreshDriver();
                    return;
                }

                if (result == "OK") MainWindow.ShowInfoBar(T("t_msg_driver_install_ok"), true);
                else MainWindow.ShowError(string.Format(T("t_msg_driver_install_failed"), result));
                RefreshDriver();
            }
            catch (Exception ex)
            {
                MainWindow.ShowError(string.Format(T("t_msg_driver_install_failed"), ex.Message));
                RefreshDriver();
            }
            finally
            {
                xInstallDriver.Content = T("t_driver_install");
                RefreshDriver();
            }
        }

        async void OnUninstallDriver(object sender, RoutedEventArgs e)
        {
            if (!ThemeDialog.Show(T("t_msg_confirm_uninstall_driver"), true)) return;

            xUninstallDriver.IsEnabled = false;
            xUninstallDriver.Content = T("t_uninstalling");

            try
            {
                string result;
                if (Helper.IsAdmin())
                {
                    result = await Task.Run(() => DriverSetup.Uninstall());
                }
                else
                {
                    MainWindow.ShowInfoBar(T("t_msg_admin_request"), true);
                    ClearResult();
                    if (!Helper.RunAdminTask("-cli driver-uninstall", out var launchError))
                    {
                        MainWindow.ShowError(string.Format(T("t_msg_admin_failed"), launchError ?? ""));
                        return;
                    }
                    result = await WaitResult(15000);
                    if (result == "OK") MainWindow.ShowInfoBar(T("t_msg_driver_uninstall_ok"), true);
                    else if (result != null && result != "ADMIN_REQUIRED")
                        MainWindow.ShowError(string.Format(T("t_msg_driver_uninstall_failed"), result));
                    return;
                }

                if (result == "OK") MainWindow.ShowInfoBar(T("t_msg_driver_uninstall_ok"), true);
                else MainWindow.ShowError(string.Format(T("t_msg_driver_uninstall_failed"), result));
            }
            catch (Exception ex)
            {
                MainWindow.ShowError(string.Format(T("t_msg_driver_uninstall_failed"), ex.Message));
            }
            finally
            {
                xUninstallDriver.Content = T("t_driver_uninstall");
                RefreshDriver();
            }
        }

        void ReloadLabels()
        {
            xStartup.Content = T("t_run_on_startup");
            xRestore.Content = T("t_restore_displays");
            xFallback.Content = T("t_fallback_display");
            xKeepOn.Content = T("t_keep_screen_on");
            xSkipCheck.Content = T("t_skip_driver_check");
            xLangLabel.Text = T("t_language");
            xThemeLabel.Text = T("t_theme");
            xRefresh.Content = T("t_refresh");
            xInstallDriver.Content = T("t_driver_install");
            xUninstallDriver.Content = T("t_driver_uninstall");

            foreach (ComboBoxItem item in xTheme.Items)
            {
                var tag = item.Tag.ToString();
                item.Content = T(tag == "auto" ? "t_theme_auto" : tag == "light" ? "t_theme_light" : "t_theme_dark");
            }
        }
    }
}

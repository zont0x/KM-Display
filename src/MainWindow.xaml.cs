using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using KmVdd.Vdd;
using KmVdd.Ui;

namespace KmVdd
{
    public partial class MainWindow : Window
    {
        public static IntPtr Handle { get; private set; }
        public static MainWindow Instance { get; private set; }

        DispatcherTimer infoTimer;

        public MainWindow()
        {
            Log.Info("MainWindow ctor enter");
            Instance = this;
            InitializeComponent();
            Log.Info("MainWindow ctor: InitializeComponent done");

            xTitle.Text = Program.AppTitle;
            Icon = new BitmapImage(new Uri("Resources/icon.ico", UriKind.Relative));
            xIcon.Source = Icon;

            xTabDisplays.Content = App.GetTranslation("t_tab_displays");
            xTabCustom.Content = App.GetTranslation("t_tab_custom");
            xTabSettings.Content = App.GetTranslation("t_tab_settings");
            xEmpty.Text = App.GetTranslation("t_no_display");
            xAdd.Content = App.GetTranslation("t_add_display");
            xRemoveLast.Content = App.GetTranslation("t_remove_last_display");
            xRemoveAll.Content = App.GetTranslation("t_remove_all");
            xRefresh.Content = App.GetTranslation("t_refresh");
            xOpenDisplaySettings.Content = App.GetTranslation("t_open_display_settings");

            xAdd.Click += (s, e) => Tray.Instance?.AddDisplay(null, null);
            xRemoveLast.Click += (s, e) => Tray.Instance?.RemoveLastDisplay(null, null);
            xRemoveAll.Click += (s, e) => RemoveAll();
            xRefresh.Click += (s, e) => RefreshAll();
            xOpenDisplaySettings.Click += (s, e) => Helper.ShellExec("ms-settings:display");

            infoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            infoTimer.Tick += (s, e) => { xInfoBar.Visibility = Visibility.Collapsed; infoTimer.Stop(); };

            Loaded += Window_Loaded;
            Unloaded += Window_Unloaded;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Handle = new WindowInteropHelper(this).EnsureHandle();
            Helper.EnableDropShadow(Handle);

            var source = HwndSource.FromHwnd(Handle);
            source.AddHook(new HwndSourceHook(WndProc));
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            OnDisplayChanged(null, EventArgs.Empty);
            UpdateStatusLabel();
        }

        private void Window_Unloaded(object sender, RoutedEventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        }

        bool tabSync;
        bool onDisplaysTab = true;
        int lastCount;

        private void SwitchTab(object sender, RoutedEventArgs e)
        {
            if (tabSync || xTabCustom == null) return;

            bool displays = ReferenceEquals(sender, xTabDisplays);
            bool custom = ReferenceEquals(sender, xTabCustom);
            bool settings = ReferenceEquals(sender, xTabSettings);

            tabSync = true;
            xTabDisplays.IsChecked = displays;
            xTabCustom.IsChecked = custom;
            xTabSettings.IsChecked = settings;
            tabSync = false;

            onDisplaysTab = displays;
            xDisplaysView.Visibility = displays ? Visibility.Visible : Visibility.Collapsed;
            xCustom.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            xSettings.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;

            ApplyEmptyVisibility();
            if (settings) xSettings.RefreshDriver();
        }

        private void ApplyEmptyVisibility()
        {
            xEmpty.Visibility = (onDisplaysTab && lastCount == 0)
                ? Visibility.Visible : Visibility.Collapsed;
        }

        public void RefreshCards()
        {
            OnDisplayChanged(null, EventArgs.Empty);
        }

        public void RefreshAll()
        {
            RefreshCards();
            UpdateStatusLabel();
            xSettings.RefreshDriver();
        }

        public void ReloadTexts()
        {
            xTabDisplays.Content = App.GetTranslation("t_tab_displays");
            xTabCustom.Content = App.GetTranslation("t_tab_custom");
            xTabSettings.Content = App.GetTranslation("t_tab_settings");
            xEmpty.Text = App.GetTranslation("t_no_display");
            xAdd.Content = App.GetTranslation("t_add_display");
            xRemoveLast.Content = App.GetTranslation("t_remove_last_display");
            xRemoveAll.Content = App.GetTranslation("t_remove_all");
            xRefresh.Content = App.GetTranslation("t_refresh");
            xOpenDisplaySettings.Content = App.GetTranslation("t_open_display_settings");
            UpdateStatusLabel();
            xSettings.RefreshDriver();
        }

        private void OnDisplayChanged(object sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                var displays = Core.GetAllDisplays();
                lastCount = displays.Count;
                xDisplays.Children.Clear();

                foreach (var display in displays)
                {
                    xDisplays.Children.Add(new DisplayCard(display));
                }

                ApplyEmptyVisibility();
            });
        }

        private void UpdateStatusLabel()
        {
            var status = Controller.QueryStatus(out var version);
            string statusText = App.GetTranslation($"t_status_{status}");
            xStatus.Text = $"{Core.ADAPTER} · {statusText} · v{version.Major}.{version.Minor}";
        }

        private void RemoveAll()
        {
            var displays = Core.GetDisplays();
            for (int i = displays.Count - 1; i >= 0; i--)
            {
                Tray.Instance?.RemoveDisplay(displays[i].DisplayIndex);
            }
        }

        public void SaveDisplayState()
        {
            if (!Config.RestoreDisplays) return;

            var displays = Core.GetDisplays();
            var states = new List<Display.State>();
            foreach (var d in displays)
            {
                if (d.Active && d.CurrentMode != null) states.Add(d.Snapshot());
            }
            Config.SavedDisplays = Display.PackStates(states);
        }

        public static void ShowInfoBar(string message, bool success)
        {
            Instance?.ShowInfoBarInstance(message);
        }

        private void ShowInfoBarInstance(string message)
        {
            xInfoText.Text = message;
            xInfoBar.Visibility = Visibility.Visible;
            infoTimer.Stop();
            infoTimer.Start();
        }

        public static void ShowError(string message)
        {
            Ui.ThemeDialog.Show(message, false);
        }

        private void TitleBarDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.IsRepeat) return;
            if (!Keyboard.IsKeyDown(Key.LeftShift) && !Keyboard.IsKeyDown(Key.RightShift)) return;

            var screen = System.Windows.Forms.Screen.FromHandle(Handle);
            if (screen == null) return;

            var screens = System.Windows.Forms.Screen.AllScreens;
            int index = -1;
            for (int i = 0; i < screens.Length; i++)
                if (screens[i].Bounds.Contains(screen.Bounds)) index = i;
            if (index == -1) return;

            int nextIndex;
            if (e.Key == Key.Left) nextIndex = index - 1;
            else if (e.Key == Key.Right) nextIndex = index + 1;
            else return;

            if (nextIndex >= screens.Length) nextIndex = 0;
            else if (nextIndex < 0) nextIndex = screens.Length - 1;

            if (index != nextIndex)
            {
                var wa = screens[nextIndex].WorkingArea;
                Left = wa.Location.X + (wa.Width - RenderSize.Width) / 2;
                Top = wa.Location.Y + (wa.Height - RenderSize.Height) / 2;
            }
        }

        private void MinimizeClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void CloseClick(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            e.Cancel = true;
            Hide();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0219 && unchecked((int)wParam) == 0x7)
            {
                OnDisplayChanged(this, EventArgs.Empty);
            }
            return IntPtr.Zero;
        }
    }
}

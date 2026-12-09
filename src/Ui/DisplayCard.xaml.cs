using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KmVdd;
using KmVdd.Vdd;

namespace KmVdd.Ui
{
    public partial class DisplayCard : UserControl
    {
        readonly Display display;
        bool loading;

        internal DisplayCard(Display display)
        {
            InitializeComponent();
            this.display = display;
            Populate();
            WireEvents();
        }

        static string T(string key) => App.GetTranslation(key);

        void Populate()
        {
            loading = true;

            xNum.Text = $"[{display.Identifier}]";
            xDevice.Text = string.IsNullOrEmpty(display.DeviceName) ? display.DisplayName : display.DeviceName;

            xPri.Visibility = display.Primary ? Visibility.Visible : Visibility.Collapsed;
            xPriText.Text = T("t_primary");

            xDeg.Visibility = display.CurrentOrientation == Display.Orientation.Landscape
                ? Visibility.Collapsed : Visibility.Visible;
            xDegText.Text = $"{(int)display.CurrentOrientation * 90}°";

            xOffline.Visibility = display.Active ? Visibility.Collapsed : Visibility.Visible;
            xOfflineText.Text = T("t_offline");

            xApplyCustom.Content = T("t_apply");
            xShot.Content = T("t_take_screenshot");
            xPreview.Content = T("t_preview");
            xPrimary.Content = T("t_set_primary");
            xRemove.Content = T("t_remove");

            xMode.Text = display.Active && display.CurrentMode != null
                ? display.CurrentMode.ToString()
                : T("t_offline");

            FillResolutions();
            FillOrientations();

            if (display.Active && display.CurrentMode != null)
            {
                xW.Text = display.CurrentMode.Width.ToString();
                xH.Text = display.CurrentMode.Height.ToString();
                xHzCustom.Text = display.CurrentMode.Hz.ToString();
            }

            bool virtualDisplay = display.IsVirtual;
            xKind.Background = (Brush)Application.Current.Resources[virtualDisplay ? "Accent" : "KindPhysical"];
            xKindText.Text = T(virtualDisplay ? "t_virtual" : "t_physical");
            bool modeEditable = display.Active;
            bool customEditable = display.Active && virtualDisplay;
            bool viewable = display.Active;

            xRes.IsEnabled = modeEditable;
            xHz.IsEnabled = modeEditable;
            xOrient.IsEnabled = modeEditable;
            xApplyCustom.IsEnabled = customEditable;
            xW.IsEnabled = customEditable;
            xH.IsEnabled = customEditable;
            xHzCustom.IsEnabled = customEditable;
            xShot.IsEnabled = viewable;
            xPreview.IsEnabled = viewable;
            xPrimary.IsEnabled = viewable && !display.Primary;
            xRemove.Visibility = virtualDisplay ? Visibility.Visible : Visibility.Collapsed;

            loading = false;
        }

        void FillResolutions()
        {
            xRes.Items.Clear();
            Display.ModeSet selected = null;

            foreach (var res in display.SupportedResolutions)
            {
                bool isCurrent = display.CurrentMode != null
                    && display.CurrentMode.Width == res.Width
                    && display.CurrentMode.Height == res.Height;

                xRes.Items.Add(new ComboBoxItem
                {
                    Content = $"{res.Width} × {res.Height}",
                    Tag = res,
                    IsSelected = isCurrent
                });

                if (isCurrent) selected = res;
            }

            if (selected == null && display.Active && display.CurrentMode != null)
            {
                selected = new Display.ModeSet
                {
                    Width = display.CurrentMode.Width,
                    Height = display.CurrentMode.Height,
                    RefreshRates = new System.Collections.Generic.List<int>()
                };
                xRes.Items.Add(new ComboBoxItem
                {
                    Content = $"{selected.Width} × {selected.Height} [{T("t_offline")}]",
                    Tag = selected,
                    IsSelected = true
                });
            }

            FillRefreshRates(selected);
        }

        void FillRefreshRates(Display.ModeSet res)
        {
            xHz.Items.Clear();
            if (res == null) return;

            int currentHz = display.CurrentMode?.Hz ?? 0;
            foreach (int hz in res.RefreshRates)
            {
                xHz.Items.Add(new ComboBoxItem
                {
                    Content = $"{hz} Hz",
                    Tag = hz,
                    IsSelected = hz == currentHz
                });
            }
        }

        void FillOrientations()
        {
            xOrient.Items.Clear();
            string[] keys = { "t_landscape", "t_portrait", "t_landscape_flipped", "t_portrait_flipped" };
            for (int i = 0; i < 4; i++)
            {
                xOrient.Items.Add(new ComboBoxItem
                {
                    Content = T(keys[i]),
                    Tag = i,
                    IsSelected = (int)display.CurrentOrientation == i
                });
            }
        }

        void WireEvents()
        {
            xRes.SelectionChanged += OnResolutionChanged;
            xHz.SelectionChanged += OnRefreshChanged;
            xOrient.SelectionChanged += OnOrientationChanged;
            xApplyCustom.Click += OnApplyCustom;
            xShot.Click += OnScreenshot;
            xPreview.Click += OnPreview;
            xPrimary.Click += OnSetPrimary;
            xRemove.Click += OnRemove;
        }

        void OnResolutionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading) return;
            if (xRes.SelectedItem is not ComboBoxItem item || item.Tag is not Display.ModeSet res) return;

            int hz = display.CurrentMode?.Hz ?? 60;
            var rates = res.RefreshRates;
            if (!rates.Contains(hz)) hz = rates.Contains(60) ? 60 : (rates.Count > 0 ? rates[0] : hz);

            if (!display.ChangeMode(res.Width, res.Height, hz, null))
                MainWindow.ShowError(T("t_msg_mode_unsupported"));
            else
                RefreshAfterChange();
        }

        void OnRefreshChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading) return;
            if (xHz.SelectedItem is not ComboBoxItem item || item.Tag is not int hz) return;

            if (!display.ChangeMode(null, null, hz, null))
                MainWindow.ShowError(T("t_msg_mode_unsupported"));
            else
                RefreshAfterChange();
        }

        void OnOrientationChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading) return;
            if (xOrient.SelectedItem is not ComboBoxItem item || item.Tag is not int index) return;

            if (!display.ChangeMode(null, null, null, (Display.Orientation)index))
                MainWindow.ShowError(T("t_msg_mode_unsupported"));
            else
                RefreshAfterChange();
        }

        void OnApplyCustom(object sender, RoutedEventArgs e)
        {
            if (!display.IsVirtual || !display.Active) return;

            if (!int.TryParse(xW.Text.Trim(), out int w) || w < 1 || w > 7680 ||
                !int.TryParse(xH.Text.Trim(), out int h) || h < 1 || h > 4320 ||
                !int.TryParse(xHzCustom.Text.Trim(), out int hz) || hz < 1 || hz > 480)
            {
                MainWindow.ShowError(T("t_msg_mode_invalid"));
                return;
            }

            if (!display.ChangeMode(w, h, hz, null))
            {
                MainWindow.ShowError(T("t_msg_mode_unsupported"));
                return;
            }

            RefreshAfterChange();
        }

        void OnScreenshot(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(display.DeviceName)) return;
            Task.Run(() =>
            {
                var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
                display.TakeScreenshot(path);
                Helper.ShellExec(path);
            });
        }

        void OnPreview(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(display.DeviceName)) return;
            var window = new MirrorWindow();
            window.MirrorScreen(display.DeviceName);
            window.Show();
        }

        void OnSetPrimary(object sender, RoutedEventArgs e)
        {
            if (display.Active && !display.Primary) display.SetPrimary();
        }

        void OnRemove(object sender, RoutedEventArgs e)
        {
            Tray.Instance?.RemoveDisplay(display.DisplayIndex);
        }

        void RefreshAfterChange()
        {
            loading = true;
            xMode.Text = display.CurrentMode?.ToString() ?? xMode.Text;
            FillResolutions();
            FillOrientations();
            if (display.CurrentMode != null)
            {
                xW.Text = display.CurrentMode.Width.ToString();
                xH.Text = display.CurrentMode.Height.ToString();
                xHzCustom.Text = display.CurrentMode.Hz.ToString();
            }
            loading = false;
        }
    }
}

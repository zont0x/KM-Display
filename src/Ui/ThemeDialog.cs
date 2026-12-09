using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace KmVdd.Ui
{
    internal static class ThemeDialog
    {
        public static bool Show(string message, bool yesNo)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null) return false;

            bool result = false;
            dispatcher.Invoke(() =>
            {
                var dlg = new Window
                {
                    Width = 380,
                    SizeToContent = SizeToContent.Height,
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Background = (Brush)Application.Current.Resources["WindowBg"],
                    FontFamily = new FontFamily("Microsoft YaHei"),
                    FontSize = 13
                };

                if (MainWindow.Handle != IntPtr.Zero)
                    new WindowInteropHelper(dlg).Owner = MainWindow.Handle;

                var cardBg = (Brush)Application.Current.Resources["CardBg"];
                var cardBorder = (Brush)Application.Current.Resources["CardBorder"];
                var textPrimary = (Brush)Application.Current.Resources["TextPrimary"];
                var textSecondary = (Brush)Application.Current.Resources["TextSecondary"];

                var title = new TextBlock
                {
                    Text = Program.AppName,
                    Foreground = textSecondary,
                    FontSize = 12,
                    Margin = new Thickness(0, 0, 0, 10)
                };

                var body = new TextBlock
                {
                    Text = message,
                    Foreground = textPrimary,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 20
                };

                var primary = new Button
                {
                    Style = (Style)Application.Current.Resources["PrimaryButton"],
                    MinWidth = 84,
                    Margin = new Thickness(8, 0, 0, 0)
                };
                var secondary = new Button
                {
                    Style = (Style)Application.Current.Resources["SecondaryButton"],
                    MinWidth = 84
                };

                if (yesNo)
                {
                    primary.Content = App.GetTranslation("t_dialog_yes");
                    secondary.Content = App.GetTranslation("t_dialog_no");
                    secondary.IsCancel = true;
                    secondary.Click += (s, e) => dlg.DialogResult = false;
                }
                else
                {
                    primary.Content = App.GetTranslation("t_dialog_ok");
                    secondary.Visibility = Visibility.Collapsed;
                }

                primary.IsDefault = true;
                primary.Click += (s, e) => dlg.DialogResult = true;

                var panel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 20, 0, 0)
                };
                panel.Children.Add(secondary);
                panel.Children.Add(primary);

                var stack = new StackPanel();
                stack.Children.Add(title);
                stack.Children.Add(body);
                stack.Children.Add(panel);

                var border = new Border
                {
                    Background = cardBg,
                    BorderBrush = cardBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(20),
                    Child = stack
                };

                dlg.Content = border;
                result = dlg.ShowDialog() == true;
            });
            return result;
        }
    }
}

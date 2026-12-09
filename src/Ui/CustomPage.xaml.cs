using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using KmVdd;
using KmVdd.Vdd;

namespace KmVdd.Ui
{
    public partial class CustomPage : UserControl
    {
        readonly TextBox[,] boxes = new TextBox[5, 3];

        static readonly Display.Mode[] DefaultModes =
        {
            new Display.Mode(1920, 1080, 60),
            new Display.Mode(1920, 1080, 144),
            new Display.Mode(2560, 1440, 60),
            new Display.Mode(2560, 1440, 144),
            new Display.Mode(3840, 2160, 60),
        };

        public CustomPage()
        {
            InitializeComponent();
            BuildSlots();
            LoadValues();
            xApply.Click += OnApply;
            xRestore.Click += OnRestoreDefaults;
        }

        static string T(string key) => App.GetTranslation(key);

        void BuildSlots()
        {
            for (int i = 0; i < 5; i++)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };

                var label = new TextBlock
                {
                    Text = $"{T("t_slot")} #{i + 1}",
                    Width = 70,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (System.Windows.Media.Brush)FindResource("TextSecondary")
                };
                row.Children.Add(label);

                boxes[i, 0] = MakeBox(row, 90);
                row.Children.Add(MakeSep("×"));
                boxes[i, 1] = MakeBox(row, 90);
                row.Children.Add(MakeSep("@"));
                boxes[i, 2] = MakeBox(row, 70);
                row.Children.Add(MakeSep("Hz"));

                xSlots.Children.Add(row);
            }
        }

        TextBox MakeBox(StackPanel row, double width)
        {
            var box = new TextBox { Width = width, TextAlignment = TextAlignment.Center };
            row.Children.Add(box);
            return box;
        }

        TextBlock MakeSep(string text)
        {
            return new TextBlock
            {
                Text = text,
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondary")
            };
        }

        void LoadValues()
        {
            xSlotsTitle.Text = T("t_preset_slots");
            xGpuLabel.Text = T("t_parent_gpu");
            xFpsLabel.Text = T("t_mirror_fps");

            xGpu.Items.Clear();
            AddGpuItem(Utils.ParentGPU.Auto, T("t_auto"));
            AddGpuItem(Utils.ParentGPU.NVIDIA, T("t_nvidia"));
            AddGpuItem(Utils.ParentGPU.AMD, T("t_amd"));
            AddGpuItem(Utils.ParentGPU.Intel, T("t_intel"));

            var currentGpu = Utils.GetParentGPU();
            foreach (ComboBoxItem item in xGpu.Items)
            {
                if ((Utils.ParentGPU)item.Tag == currentGpu) item.IsSelected = true;
            }

            var modes = Utils.GetCustomDisplayModes();
            if (modes.Count == 0)
            {
                FillDefaults();
            }
            else
            {
                for (int i = 0, j = 0; i < 5 && j < modes.Count; i++, j++)
                {
                    boxes[i, 0].Text = modes[j].Width.ToString();
                    boxes[i, 1].Text = modes[j].Height.ToString();
                    boxes[i, 2].Text = modes[j].Hz.ToString();
                }
            }

            xFps.Text = Config.MirroringFPS.ToString();
            xApply.Content = T("t_apply");
            xRestore.Content = T("t_restore_defaults");
        }

        void FillDefaults()
        {
            for (int i = 0; i < 5; i++)
            {
                boxes[i, 0].Text = DefaultModes[i].Width.ToString();
                boxes[i, 1].Text = DefaultModes[i].Height.ToString();
                boxes[i, 2].Text = DefaultModes[i].Hz.ToString();
            }
        }

        void OnRestoreDefaults(object sender, RoutedEventArgs e)
        {
            FillDefaults();
            xFps.Text = "30";
            foreach (ComboBoxItem item in xGpu.Items)
            {
                if ((Utils.ParentGPU)item.Tag == Utils.ParentGPU.Auto) item.IsSelected = true;
            }
        }

        void AddGpuItem(Utils.ParentGPU gpu, string label)
        {
            xGpu.Items.Add(new ComboBoxItem { Content = label, Tag = gpu });
        }

        void OnApply(object sender, RoutedEventArgs e)
        {
            var modes = new List<Display.Mode>();

            for (int i = 0; i < 5; i++)
            {
                string ws = boxes[i, 0].Text.Trim();
                string hs = boxes[i, 1].Text.Trim();
                string rs = boxes[i, 2].Text.Trim();

                bool empty = string.IsNullOrEmpty(ws) && string.IsNullOrEmpty(hs) && string.IsNullOrEmpty(rs);
                if (empty) continue;

                if (!int.TryParse(ws, out int w) || !int.TryParse(hs, out int h) || !int.TryParse(rs, out int hz)
                    || w < 0 || w > 7680 || h < 0 || h > 4320 || hz < 0)
                {
                    MainWindow.ShowError(string.Format(T("t_msg_custom_invalid_slot"), i + 1));
                    return;
                }

                modes.Add(new Display.Mode(w, h, hz));
            }

            if (xGpu.SelectedItem is not ComboBoxItem gpuItem || gpuItem.Tag is not Utils.ParentGPU gpu)
            {
                gpu = Utils.ParentGPU.Auto;
            }

            if (!int.TryParse(xFps.Text.Trim(), out int fps) || fps < 1 || fps > 240)
            {
                MainWindow.ShowError(T("t_msg_mode_invalid"));
                return;
            }

            if (Helper.IsAdmin())
            {
                Utils.SetCustomDisplayModes(modes);
                Utils.SetParentGPU(gpu);
            }
            else
            {
                var hex = Display.DumpModes(modes);
                if (!Helper.RunAdminTask($"-custom \"{hex}\" \"{gpu}\"", out _))
                {
                    MainWindow.ShowError(T("t_msg_custom_access_denied"));
                    return;
                }
            }

            Config.MirroringFPS = fps;
            MainWindow.ShowInfoBar(App.GetTranslation("t_apply"), true);
        }
    }
}

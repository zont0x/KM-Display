using System;
using System.Reflection;
using Microsoft.Win32;

namespace KmVdd
{
    internal static class Config
    {
        static string REG_PATH => $"HKEY_CURRENT_USER\\SOFTWARE\\{Program.AppName}";
        static string REG_STARTUP_PATH => @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

        public static string Language
        {
            get
            {
                var stored = GetString(nameof(Language), null);
                return string.IsNullOrEmpty(stored) ? DetectSystemLanguage() : stored;
            }
            set => SetString(nameof(Language), value);
        }

        static string DetectSystemLanguage()
        {
            var ui = System.Globalization.CultureInfo.CurrentUICulture.Name;
            return ui.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "简体中文" : "English";
        }

        public static string ThemeMode
        {
            get => GetString(nameof(ThemeMode), "auto");
            set => SetString(nameof(ThemeMode), value);
        }

        public static bool RestoreDisplays
        {
            get => GetInt(nameof(RestoreDisplays), 1) != 0;
            set => SetInt(nameof(RestoreDisplays), value ? 1 : 0);
        }

        public static string SavedDisplays
        {
            get => GetString(nameof(SavedDisplays), string.Empty);
            set => SetString(nameof(SavedDisplays), value ?? string.Empty);
        }

        public static bool FallbackDisplay
        {
            get => GetInt(nameof(FallbackDisplay)) != 0;
            set => SetInt(nameof(FallbackDisplay), value ? 1 : 0);
        }

        public static bool KeepScreenOn
        {
            get
            {
                bool enable = GetInt(nameof(KeepScreenOn)) != 0;
                Helper.StayAwake(enable);
                return enable;
            }
            set
            {
                SetInt(nameof(KeepScreenOn), value ? 1 : 0);
                Helper.StayAwake(value);
            }
        }

        public static bool SkipDriverCheck
        {
            get => GetInt(nameof(SkipDriverCheck)) != 0;
            set => SetInt(nameof(SkipDriverCheck), value ? 1 : 0);
        }

        public static int MirroringFPS
        {
            get => GetInt(nameof(MirroringFPS), 30);
            set => SetInt(nameof(MirroringFPS), value);
        }

        #region Registry data store

        static string GetString(string key, string @default)
        {
            var value = Registry.GetValue(REG_PATH, key, null);
            return value == null ? @default : Convert.ToString(value);
        }

        static void SetString(string key, string value)
        {
            Registry.SetValue(REG_PATH, key, value, RegistryValueKind.String);
        }

        static int GetInt(string key, int @default = 0)
        {
            var value = Registry.GetValue(REG_PATH, key, null);
            return value == null ? @default : Convert.ToInt32(value);
        }

        static void SetInt(string key, int value)
        {
            Registry.SetValue(REG_PATH, key, value, RegistryValueKind.DWord);
        }

        #endregion

        public static bool RunOnStartup
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(REG_STARTUP_PATH, false))
                {
                    return key.GetValue(Program.AppName) != null;
                }
            }
            set => SetStartup(value);
        }

        public static void EnsureStartup()
        {
            if (RunOnStartup) SetStartup(true);
        }

        static void SetStartup(bool value)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(REG_STARTUP_PATH, true))
            {
                if (key == null) return;
                if (value)
                {
                    var exePath = Environment.ProcessPath;
                    if (string.IsNullOrEmpty(exePath)) exePath = Assembly.GetExecutingAssembly().Location;
                    key.SetValue(Program.AppName, $"\"{exePath}\" -silent", RegistryValueKind.String);
                }
                else
                {
                    key.DeleteValue(Program.AppName, false);
                }
            }
        }
    }
}

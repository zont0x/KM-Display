using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace KmVdd
{
    public partial class App : Application
    {
        public static string[] Languages => LanguageDicts.Keys.ToArray();
        static Dictionary<string, ResourceDictionary> LanguageDicts;
        static ResourceDictionary CurrentLanguage;
        static ResourceDictionary CurrentTheme;

        protected override void OnStartup(StartupEventArgs e)
        {
            Log.Info("App.OnStartup enter");
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += (s, ex) =>
            {
                Log.Error("Dispatcher unhandled: {0}", ex.Exception);
                ex.Handled = true;
            };

            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            base.OnStartup(e);

            SetLanguage(Config.Language, false);
            ApplyTheme();

            var silent = e.Args.Contains("-silent");
            var window = new MainWindow();

            if (!silent)
            {
                window.Show();
            }
        }

        public static void LoadTranslations()
        {
            LanguageDicts = new Dictionary<string, ResourceDictionary>();

            var assembly = ResourceAssembly;
            var rm = new ResourceManager(assembly.GetName().Name + ".g", assembly);

            try
            {
                var list = rm.GetResourceSet(CultureInfo.CurrentCulture, true, true);
                foreach (DictionaryEntry item in list)
                {
                    if (item.Key is string key && key.StartsWith("languages/"))
                    {
                        try
                        {
                            var source = key
                                .Replace("languages/", "/Languages/")
                                .Replace(".baml", ".xaml");

                            var sri = GetResourceStream(new Uri(source, UriKind.Relative));
                            var resources = LoadBaml<ResourceDictionary>(sri.Stream);

                            var name = resources["lang_name"].ToString();
                            LanguageDicts[name] = resources;
                            Log.Info("Lang loaded: {0} ({1})", name, key);
                        }
                        catch (Exception ex)
                        {
                            Log.Error("Lang load fail {0}: {1}", key, ex.Message);
                        }
                    }
                }
            }
            finally
            {
                rm.ReleaseAllResources();
            }

            SetLanguage(Config.Language, saveConfig: false);
        }

        public static void SetLanguage(string name, bool saveConfig = true)
        {
            if (LanguageDicts == null) LoadTranslations();

            if (LanguageDicts.TryGetValue(name, out var dict))
            {
                var old = CurrentLanguage;
                CurrentLanguage = dict;

                if (Current != null)
                {
                    Current.Dispatcher.Invoke(() =>
                    {
                        var merged = Current.Resources.MergedDictionaries;
                        if (old != null && !ReferenceEquals(old, dict) && merged.Contains(old))
                            merged.Remove(old);
                        merged.Add(dict);
                    });
                }

                if (saveConfig)
                {
                    Config.Language = name;
                }
            }
        }

        public static string GetTranslation(string key, params object[] args)
        {
            if (CurrentLanguage != null && CurrentLanguage.Contains(key))
            {
                var t = CurrentLanguage[key].ToString().Replace("\\n", "\n");
                return args == null || args.Length == 0 ? t : string.Format(t, args);
            }

            return string.Format("{{{{{0}}}}}", key);
        }

        public static bool IsDarkTheme()
        {
            var mode = Config.ThemeMode;
            return mode == "dark" || (mode == "auto" && IsSystemDark());
        }

        public static void ApplyTheme()
        {
            var mode = Config.ThemeMode;
            bool dark = IsDarkTheme();

            var app = Current;
            if (app == null) return;

            var merged = app.Resources.MergedDictionaries;
            for (int i = merged.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(merged[i], CurrentTheme) || merged[i].Contains("WindowBg"))
                    merged.RemoveAt(i);
            }

            var source = dark ? "/Themes/Dark.xaml" : "/Themes/Light.xaml";
            var sri = GetResourceStream(new Uri(source, UriKind.Relative));
            CurrentTheme = LoadBaml<ResourceDictionary>(sri.Stream);
            merged.Add(CurrentTheme);
        }

        static T LoadBaml<T>(Stream stream)
        {
            var pc = new ParserContext();
            var mi = typeof(XamlReader).GetMethod("LoadBaml",
                BindingFlags.NonPublic | BindingFlags.Static);
            return (T)mi.Invoke(null, new object[] { stream, pc, null, false });
        }

        static bool IsSystemDark()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = key?.GetValue("AppsUseLightTheme");
                    return v != null && Convert.ToInt32(v) == 0;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}

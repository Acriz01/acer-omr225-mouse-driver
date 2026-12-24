using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml;

namespace Omr225.App
{
    internal static class UiLanguage
    {
        private static readonly string Preference = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OMR225-Control", "language.txt");
        internal static readonly string[] Codes = { "system", "zh-TW", "zh-CN", "en", "ko", "uk", "es", "ru", "ja", "fr" };
        private static readonly string[] Names = { "跟隨系統", "繁體中文", "简体中文", "English", "한국어", "Українська", "Español", "Русский", "日本語", "Français" };
        private static Dictionary<string, string> strings = new Dictionary<string, string>(StringComparer.Ordinal);
        private static string selected = "system";
        private static string cultureName = "en";

        internal static string Resolve(string name)
        {
            string[] parts = name.ToLowerInvariant().Split('-');
            if (parts[0] == "zh")
            {
                foreach (string part in parts)
                    if (part == "hant" || part == "tw" || part == "hk" || part == "mo") return "zh-TW";
                return "zh-CN";
            }
            return Array.IndexOf(Codes, parts[0], 3) >= 0 ? parts[0] : "en";
        }

        internal static void Initialize(string overrideLanguage)
        {
            string preference = overrideLanguage;
            if (preference == null)
            {
                try { preference = File.ReadAllText(Preference).Trim(); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            selected = Array.IndexOf(Codes, preference) >= 0 ? preference : "system";
            cultureName = selected == "system" ? Resolve(CultureInfo.CurrentUICulture.Name) : selected;
            var catalog = new Dictionary<string, string>(StringComparer.Ordinal);
            if (cultureName != "zh-TW")
            {
                // English is the fallback for any missing entry in an added locale.
                Load(catalog, "en");
                if (cultureName != "en") Load(catalog, cultureName);
            }
            strings = catalog;
        }

        private static void Load(Dictionary<string, string> target, string code)
        {
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Omr225.Locale." + code))
            {
                if (source == null) return;
                using (StreamReader reader = new StreamReader(source))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        int separator = line.IndexOf('\t');
                        if (separator > 0) target[line.Substring(0, separator)] = line.Substring(separator + 1);
                    }
                }
            }
        }

        internal static string T(string source)
        {
            string translated;
            return strings.TryGetValue(source, out translated) ? translated : source;
        }

        internal static Window LoadShell(Stream stream)
        {
            var document = new XmlDocument { XmlResolver = null };
            document.Load(stream);
            foreach (XmlAttribute attribute in document.SelectNodes("//@Text | //@Content | //@ToolTip"))
                attribute.Value = T(attribute.Value);
            using (var reader = new XmlNodeReader(document))
            {
                var window = (Window)XamlReader.Load(reader);
                window.Language = XmlLanguage.GetLanguage(cultureName);
                return window;
            }
        }

        internal static void BindPicker(ComboBox picker, Action<string> status)
        {
            for (int i = 0; i < Names.Length; i++) picker.Items.Add(i == 0 ? T(Names[i]) : Names[i]);
            picker.SelectedIndex = Array.IndexOf(Codes, selected);
            picker.SelectionChanged += delegate
            {
                if (picker.SelectedIndex < 0) return;
                string next = Codes[picker.SelectedIndex];
                if (next == selected) return;
                string temporary = Preference + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Preference));
                    File.WriteAllText(temporary, next);
                    if (File.Exists(Preference)) File.Replace(temporary, Preference, null);
                    else File.Move(temporary, Preference);
                    selected = next;
                    status(T("已儲存語言設定。重新開啟程式後套用。"));
                }
                catch (IOException error) { status(T("無法儲存語言設定。") + " " + error.Message); }
                catch (UnauthorizedAccessException error) { status(T("無法儲存語言設定。") + " " + error.Message); }
                finally
                {
                    try { File.Delete(temporary); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                if (next != selected) picker.SelectedIndex = Array.IndexOf(Codes, selected);
            };
        }
    }
}

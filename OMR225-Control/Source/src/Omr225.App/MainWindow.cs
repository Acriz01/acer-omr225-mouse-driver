using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Omr225.Core;
using Omr225.Windows;

namespace Omr225.App
{
    /// <summary>
    /// Presentation only: file edits belong to ProfileDocument; every hardware
    /// operation goes through DeviceController. UI selections never grant trust.
    /// </summary>
    internal sealed class MainWindow
    {
        public Window Window { get; private set; }
        private ProfileDocument profile;
        private string page = "Buttons";
        private int selectedButton = 3;
        private bool showOverview;
        private Button overviewToggle;
        private Control selectedControl;
        private readonly TextBlock[] assignmentLabels = new TextBlock[9];
        private readonly StackPanel lightingContent = new StackPanel();
        private static readonly string[] Pages = { "Buttons", "Dpi", "Lighting", "Macros", "Profiles", "Device" };
        private List<HidEndpoint> endpoints = new List<HidEndpoint>();
        private bool scanning;
        private bool writingMacro;
        private static readonly string LastAppliedPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OMR225-Control", "last-applied.psf");
        private readonly ShortcutLauncher launcher;
        private readonly string[] buttonNames = { UiLanguage.T("左鍵"), UiLanguage.T("右鍵"), UiLanguage.T("中鍵"), UiLanguage.T("前進鍵"), UiLanguage.T("後退鍵"), "DPI+", "DPI−", UiLanguage.T("向左捲動"), UiLanguage.T("向右捲動") };
        private readonly string[] actionNames = { "左鍵", "右鍵", "中鍵", "前進", "後退", "DPI 循環",
            "DPI+", "DPI−", "向左捲動", "向右捲動", "三連點", "切換燈效", "停用",
            "提高音量", "降低音量", "靜音", "播放／暫停", "下一首", "上一首", "停止播放",
            "Home", "End", "剪下（Ctrl+X）", "複製（Ctrl+C）", "貼上（Ctrl+V）", "剪取工具（Win+Shift+S）" };
        private readonly string[] actionCodes = { "100100", "100200", "100400", "101000", "100800", "400100",
            "400200", "400300", "600600", "600700", "303203", "600400", "000000",
            "80E900", "80EA00", "80E200", "80CD00", "80B500", "80B600", "80B700",
            "70004A", "70004D", "70011B", "700106", "700119", "700A16" };

        public MainWindow(string profilePath)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Omr225.Shell.xaml"))
                Window = UiLanguage.LoadShell(stream);
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Omr225.ico"))
            {
                var frames = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames;
                Window.Icon = frames.First(f => f.PixelWidth == 32);
                Find<Image>("BrandMark").Source = frames.Last();
            }
            Find<System.Windows.Shapes.Path>("DeviceGlyph").Data = Icons.Usb;
            Find<Button>("ImportButton").Tag = Icons.Folder;
            Find<Button>("ExportButton").Tag = Icons.Save;
            Find<Button>("RefreshButton").Tag = Icons.Refresh;
            launcher = new ShortcutLauncher(Window, Status);
            UiLanguage.BindPicker(Find<ComboBox>("LanguagePicker"), Status);
            Geometry[] icons = { Icons.Mouse, Icons.Pointer, Icons.Light, Icons.Macro, Icons.Folder, Icons.Info };
            for (int i = 0; i < Pages.Length; i++)
            {
                string captured = Pages[i];
                var nav = Find<Button>("Nav" + captured);
                nav.Tag = icons[i];
                nav.Click += delegate { if (page != captured) ShowPage(captured); };
            }
            Find<Button>("ImportButton").Click += delegate { ImportProfile(); };
            Find<Button>("ExportButton").Click += delegate { ExportProfile(); };
            Find<Button>("RefreshButton").Click += delegate { Scan(); };
            Window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs args)
            {
                // Disabling the window does not block its title bar or Alt+F4.
                if (writingMacro)
                {
                    args.Cancel = true;
                    Status(UiLanguage.T("巨集寫入中，完成後才能關閉視窗。"));
                }
                else if (!CanDiscard()) args.Cancel = true;
            };
            if (!string.IsNullOrEmpty(profilePath))
            {
                try { profile = ProfileDocument.Load(profilePath); Status(UiLanguage.T("來源設定已載入；尚未修改滑鼠。") + FilledButtonsNote()); }
                catch (Exception exception) { Status(UiLanguage.T("載入失敗：") + UiLanguage.T(exception.Message)); }
            }
            if (profile == null && string.IsNullOrEmpty(profilePath))
            {
                profile = ProfileDocument.CreateButtonDraft(UiLanguage.T("新設定檔"));
                Status(UiLanguage.T("新設定草稿。可直接選擇按鍵並另存設定檔。"));
            }
            ShowPage("Buttons");
        }

        /// <summary>
        /// The mouse cannot report its button map. Start from the last map sent,
        /// so applying one change does not reset the other eight controls.
        /// </summary>
        internal void RestoreLastApplied()
        {
            try
            {
                if (!File.Exists(LastAppliedPath)) return;
                ProfileDocument saved = ProfileDocument.Load(LastAppliedPath);
                if (!ButtonProtocol.CanApply(saved.Buttons())) return;
                profile = ProfileDocument.CreateAppliedDraft(UiLanguage.T("新設定檔"), saved.Buttons(), MacroDraft.Load(saved));
                Status(UiLanguage.T("已載入上次套用到滑鼠的按鍵配置。"));
            }
            catch (Exception)
            {
                // An unreadable convenience copy must not prevent startup.
            }
        }

        private string RememberApplied(IList<ButtonMapping> mappings, MacroDraft macro)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LastAppliedPath));
                ProfileDocument.CreateAppliedDraft("Last applied", mappings, macro).SaveAs(LastAppliedPath);
                return "";
            }
            catch (Exception) { return " " + UiLanguage.T("無法記住這次套用的按鍵配置。"); }
        }

        private static MacroDraft MacroOrNull(ProfileDocument source)
        {
            try { return MacroDraft.Load(source); }
            catch (InvalidDataException) { return null; }
        }

        private string FilledButtonsNote()
        {
            var present = profile.Buttons().Select(b => b.Index).ToList();
            var filled = Enumerable.Range(0, buttonNames.Length).Where(i => !present.Contains(i)).Select(i => buttonNames[i]).ToList();
            return filled.Count == 0 ? "" : " " + UiLanguage.T("檔案未包含的按鍵已補上原廠預設：") + string.Join("、", filled);
        }

        private T Find<T>(string name) where T : FrameworkElement { return (T)Window.FindName(name); }
        private static Brush Brush(string color) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); }
        private static TextBlock Text(string text, int size, string color) { return new TextBlock { Text = text, FontSize = size, Foreground = Brush(color), Margin = new Thickness(0, 0, 0, 9) }; }
        private static Border Card(UIElement child) { return new Border { Background = Brush("#1A2326"), BorderBrush = Brush("#2C383C"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(20), Margin = new Thickness(0, 0, 0, 12), Child = child }; }
        private Button ApplyButton(string label)
        {
            return new Button { Content = UiLanguage.T(label), Tag = Icons.Mouse, Style = (Style)Window.FindResource("Primary"),
                HorizontalAlignment = HorizontalAlignment.Left };
        }
        private StackPanel Content { get { return Find<StackPanel>("PageContent"); } }
        private void Status(string message) { Find<TextBlock>("OperationStatus").Text = message; }
        private void Changed(string message)
        {
            UpdateProfileLabel();
            Find<Button>("ExportButton").IsEnabled = profile != null;
            Status(message);
        }

        public async void Scan()
        {
            if (scanning) return;
            scanning = true;
            Find<Button>("RefreshButton").IsEnabled = false;
            var glyph = Find<System.Windows.Shapes.Path>("DeviceGlyph");
            glyph.Stroke = Brush("#B9D1CE");
            Find<TextBlock>("ConnectionTitle").Text = UiLanguage.T("正在辨識 OMR225…");
            Find<TextBlock>("ConnectionDetail").Text = UiLanguage.T("僅辨識指定型號");
            try
            {
                endpoints = await Task.Run(() => HidDiscovery.Scan());
                Find<TextBlock>("ConnectionTitle").Text = endpoints.Count == 0 ? UiLanguage.T("未找到有線 OMR225") : UiLanguage.T("OMR225 · 有線裝置已找到");
                int verified = endpoints.Count(e => e.IdentityVerified && string.IsNullOrEmpty(e.Error));
                glyph.Stroke = Brush(verified > 0 ? "#C4F49B" : "#EFC087");
                Find<TextBlock>("ConnectionDetail").Text = endpoints.Count == 0 ? UiLanguage.T("接上 USB 資料線後重新偵測。") : verified > 0 ? UiLanguage.T("裝置身分已核對 · 04F3:026E") : UiLanguage.T("04F3:026E · 系統尚未允許讀取 HID 資訊");
                if (page == "Device") ShowPage(page);
            }
            catch (Exception exception)
            {
                endpoints = new List<HidEndpoint>();
                glyph.Stroke = Brush("#EFC087");
                Find<TextBlock>("ConnectionTitle").Text = UiLanguage.T("裝置偵測未完成");
                Find<TextBlock>("ConnectionDetail").Text = exception.Message;
                if (page == "Device") ShowPage(page);
            }
            finally { scanning = false; Find<Button>("RefreshButton").IsEnabled = true; }
        }

        internal void ShowPage(string key)
        {
            // Preserve the viewport when selecting a different row in a long overview.
            if (page != key) Find<ScrollViewer>("PageScroll").ScrollToTop();
            page = key;
            Array.Clear(assignmentLabels, 0, assignmentLabels.Length);
            overviewToggle = null;
            selectedControl = null;
            foreach (string nav in Pages)
            {
                Button button = Find<Button>("Nav" + nav);
                button.Background = Brush(nav == key ? "#304431" : "Transparent");
                button.Foreground = Brush(nav == key ? "#D0FAA4" : "#C2CFCC");
                button.FontWeight = nav == key ? FontWeights.SemiBold : FontWeights.Normal;
            }
            Content.Children.Clear();
            if (key == "Buttons") ButtonsPage();
            else if (key == "Dpi") DpiPage();
            else if (key == "Lighting") LightingPage();
            else if (key == "Macros") MacrosPage();
            else if (key == "Profiles") ProfilesPage();
            else DevicePage();
            UpdateProfileLabel();
            Find<Button>("ExportButton").IsEnabled = profile != null;
        }

        private void UpdateProfileLabel()
        {
            string name = profile == null ? UiLanguage.T("尚未載入設定檔")
                : profile.Get("ProfileName", UiLanguage.T("未命名設定檔"));
            Find<TextBlock>("ProfileLabel").Text = profile == null ? name
                : name + (profile.IsDirty ? UiLanguage.T("  ·  有未匯出的變更") : profile.SourcePath == null ? "" : UiLanguage.T("  ·  檔案設定"));
            Find<TextBlock>("ProfileLabel").ToolTip = Find<TextBlock>("ProfileLabel").Text;
        }

        private void Heading(string title, string subtitle)
        {
            Find<TextBlock>("PageTitle").Text = title;
            Find<TextBlock>("PageSubtitle").Text = subtitle;
        }

        private bool RequireProfile()
        {
            if (profile != null) return true;
            StackPanel panel = new StackPanel();
            panel.Children.Add(Text(UiLanguage.T("從你現有的設定開始"), 20, "#F0F4EC"));
            panel.Children.Add(Text(UiLanguage.T("匯入原軟體的 .psf 設定檔。編輯內容會另存為新檔，保留原始設定。"), 14, "#99ADA1"));
            Button import = new Button { Content = UiLanguage.T("選擇設定檔"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0), Background = Brush("#C8EF87"), Foreground = Brush("#1A291D") };
            import.Click += delegate { ImportProfile(); };
            panel.Children.Add(import); Content.Children.Add(Card(panel));
            return false;
        }

        private void ButtonsPage()
        {
            Heading(UiLanguage.T("按鍵配置"), UiLanguage.T("選擇滑鼠上的按鍵，調整你的操作方式。"));
            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 332 });
            var selector = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            var toggle = new Button { Content = UiLanguage.T(showOverview ? "滑鼠示意圖" : "九鍵總覽"),
                Tag = showOverview ? Icons.Mouse : Icons.List, HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(12, 6, 12, 6), MinHeight = 34 };
            toggle.Click += delegate
            {
                showOverview = !showOverview;
                ShowPage("Buttons");
                overviewToggle.Focus();
            };
            overviewToggle = toggle;
            selector.Children.Add(toggle);
            if (showOverview) AddButtonOverview(selector);
            else selector.Children.Add(MouseIllustration.Create(SelectButton, selectedButton));
            layout.Children.Add(selector);
            var editor = new StackPanel();
            Border surface = Card(editor);
            surface.Margin = new Thickness(0);
            surface.Padding = new Thickness(20);
            Grid.SetColumn(surface, 1);
            layout.Children.Add(surface);
            var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 15) };
            heading.Children.Add(new Border {
                Background = Brush("#334932"), Padding = new Thickness(10, 5, 10, 5), CornerRadius = new CornerRadius(7),
                Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = (selectedButton + 1).ToString("00"), Foreground = Brush("#CCF5A5"),
                    FontWeight = FontWeights.SemiBold, FontSize = 15 }
            });
            heading.Children.Add(new TextBlock { Text = buttonNames[selectedButton], FontSize = 22, FontWeight = FontWeights.SemiBold });
            editor.Children.Add(heading);
            int buttonIndex = selectedButton;
            ButtonMapping mapping = profile == null ? null : profile.CompleteButtons().FirstOrDefault(b => b.Index == buttonIndex);
            string boundProgram = launcher.ProgramFor(buttonIndex);
            editor.Children.Add(Text(UiLanguage.T("指派動作"), 12, "#A6B6AC"));
            ComboBox actions = new ComboBox { Margin = new Thickness(0, 0, 0, 12), IsEnabled = buttonIndex != 0 };
            if (!showOverview) selectedControl = buttonIndex == 0 ? (Control)toggle : actions;
            System.Windows.Automation.AutomationProperties.SetName(actions, buttonNames[buttonIndex] + " · " + UiLanguage.T("指派動作"));
            foreach (string name in actionNames) actions.Items.Add(UiLanguage.T(name));
            if (mapping != null)
            {
                int active = Array.FindIndex(actionCodes, c => c.Equals(mapping.Value, StringComparison.OrdinalIgnoreCase));
                if (active < 0) { actions.Items.Add(UiLanguage.T("保留現有指派（") + UiLanguage.T(mapping.Name) + "）"); actions.SelectedIndex = actionNames.Length; }
                else actions.SelectedIndex = active;
            }
            actions.SelectionChanged += delegate
            {
                int index = actions.SelectedIndex;
                if (index < 0 || index > actionCodes.Length) return;
                bool restoreImported = index == actionCodes.Length;
                if (restoreImported && mapping == null) return;
                string launchError = null;
                bool relaunch = restoreImported && boundProgram != null;
                if (relaunch)
                {
                    // Selecting another action released the hotkey. Reserve it again.
                    try { launcher.Bind(buttonIndex, boundProgram); }
                    catch (Exception exception) { relaunch = false; launchError = exception.Message; }
                }
                SetButtonDraft(buttonIndex, restoreImported ? mapping.Name : actionNames[index],
                    restoreImported ? mapping.Value : actionCodes[index], relaunch);
                if (launchError != null) Status(UiLanguage.T("未套用：") + UiLanguage.T(launchError));
            };
            editor.Children.Add(actions);
            Button capture = ShortcutCapture.Create((modifiers, key, name) =>
            {
                SetButtonDraft(buttonIndex, name, KeyboardProtocol.Encode(modifiers, key));
                ShowPage("Buttons");
            }, Status);
            capture.IsEnabled = buttonIndex != 0;
            editor.Children.Add(capture);
            capture.HorizontalAlignment = HorizontalAlignment.Stretch;
            capture.HorizontalContentAlignment = HorizontalAlignment.Left;
            Button launch = new Button { Content = UiLanguage.T("選擇要開啟的軟體"), Tag = Icons.Launch,
                HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 7, 0, 6), IsEnabled = buttonIndex != 0 };
            launch.Click += delegate { ChooseApplication(buttonIndex); };
            editor.Children.Add(launch);
            editor.Children.Add(new TextBlock { Text = UiLanguage.T("開啟軟體需保持本程式執行。重開後請重新選擇軟體。"),
                TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Brush("#ABBCB9"), Margin = new Thickness(2, 0, 0, 9) });
            Button macro = new Button { Content = UiLanguage.T("多步驟按鍵指派請使用巨集"), Tag = Icons.Macro,
                HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) };
            macro.Click += delegate { ShowPage("Macros"); };
            editor.Children.Add(macro);
            editor.Children.Add(new Border { Background = Brush("#354245"), Height = 1, Margin = new Thickness(0, 0, 0, 12) });
            string overwriteWarning = UiLanguage.T("套用會取代滑鼠的九項按鍵指派，包括原有的巨集綁定。左鍵須保留原功能。");
            editor.Children.Add(new TextBlock { Text = overwriteWarning,
                TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Brush("#E2C796"), Margin = new Thickness(0, 0, 0, 12) });
            Button apply = ApplyButton("套用按鍵配置至滑鼠");
            apply.HorizontalAlignment = HorizontalAlignment.Stretch;
            apply.Click += async delegate
            {
                var mappings = profile == null ? null : profile.CompleteButtons();
                if (!ButtonProtocol.CanApply(mappings))
                {
                    Status(UiLanguage.T("請為九項按鍵選擇支援的動作，並將實體左鍵設為左鍵。"));
                    return;
                }
                if (MessageBox.Show(Window, overwriteWarning, (string)apply.Content,
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                var snapshot = endpoints.ToList();
                MacroDraft macroDraft = MacroOrNull(profile);
                apply.IsEnabled = false;
                try
                {
                    string result = await Task.Run(() => DeviceController.SetButtons(snapshot, mappings));
                    Status(result + RememberApplied(mappings, macroDraft));
                }
                catch (Exception exception) { Status(UiLanguage.T("未套用：") + UiLanguage.T(exception.Message)); }
                finally { apply.IsEnabled = true; }
            };
            editor.Children.Add(apply);
            Content.Children.Add(layout);
        }

        private void SelectButton(int index)
        {
            selectedButton = index;
            ShowPage("Buttons");
            // The selection rebuilds the editor. Return keyboard focus to the chosen control.
            selectedControl.Focus();
        }

        private void AddButtonOverview(Panel selector)
        {
            var mappings = profile == null ? new List<ButtonMapping>() : profile.CompleteButtons();
            for (int i = 0; i < buttonNames.Length; i++)
            {
                int index = i;
                bool selected = index == selectedButton;
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var name = new TextBlock { Text = (i + 1).ToString("00") + "   " + buttonNames[i],
                    Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
                var action = new TextBlock { TextAlignment = TextAlignment.Right, Foreground = Brush(selected ? "#D1FBAF" : "#B2C5BF"),
                    VerticalAlignment = VerticalAlignment.Center, MaxHeight = 42, TextTrimming = TextTrimming.CharacterEllipsis };
                row.Children.Add(name);
                Grid.SetColumn(action, 1);
                row.Children.Add(action);
                var button = new Button { Content = row, ContentTemplate = null, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    MinHeight = 40, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(12, 7, 12, 7),
                    Background = Brush(selected ? "#304431" : "#1B2528"), BorderBrush = Brush(selected ? "#89B575" : "#2D393C") };
                button.Click += delegate { SelectButton(index); };
                if (selected) selectedControl = button;
                selector.Children.Add(button);
                assignmentLabels[index] = action;
                ButtonMapping mapping = mappings.FirstOrDefault(b => b.Index == index);
                UpdateAssignmentLabel(index, mapping);
            }
        }

        private void UpdateAssignmentLabel(int index, ButtonMapping mapping)
        {
            TextBlock label = assignmentLabels[index];
            if (label == null) return;
            int preset = mapping == null ? -1 : Array.FindIndex(actionCodes, c => c.Equals(mapping.Value, StringComparison.OrdinalIgnoreCase));
            label.Text = mapping == null ? "—" : UiLanguage.T(preset >= 0 ? actionNames[preset] : mapping.Name);
            var button = (Button)((Grid)label.Parent).Parent;
            button.ToolTip = buttonNames[index] + " · " + label.Text;
            System.Windows.Automation.AutomationProperties.SetName(button, (string)button.ToolTip);
        }

        private void SetButtonDraft(int index, string name, string code, bool keepLauncher = false)
        {
            if (profile == null) profile = ProfileDocument.CreateButtonDraft(UiLanguage.T("新設定檔"));
            if (!keepLauncher) launcher.Unbind(index);
            profile.Set("Key" + index + "Name", name);
            profile.Set("Key" + index + "Value", code);
            UpdateAssignmentLabel(index, new ButtonMapping(index, name, code));
            Changed(UiLanguage.T("已更新草稿中的按鍵指派。"));
        }

        private void ChooseApplication(int index)
        {
            var dialog = new OpenFileDialog { Filter = UiLanguage.T("應用程式|*.exe"),
                Title = UiLanguage.T("選擇要開啟的軟體"), CheckFileExists = true };
            if (dialog.ShowDialog(Window) != true) return;
            try
            {
                launcher.Bind(index, dialog.FileName);
                SetButtonDraft(index, Path.GetFileName(dialog.FileName), KeyboardProtocol.Encode(7, (byte)(0x3a + index)), true);
                Status(UiLanguage.T("已設定軟體捷徑。套用按鍵配置後可從滑鼠啟動。"));
                ShowPage("Buttons");
            }
            catch (Exception exception) { Status(UiLanguage.T("未套用：") + UiLanguage.T(exception.Message)); }
        }

        private void DpiPage()
        {
            Heading(UiLanguage.T("指標與 DPI"), UiLanguage.T("管理原有 DPI 檔位與有線回報率。"));
            StackPanel rate = new StackPanel();
            rate.Children.Add(Text(UiLanguage.T("回報率"), 21, "#F0F4EC"));
            rate.Children.Add(Text(UiLanguage.T("選擇更新頻率。套用到滑鼠與另存設定檔是兩個獨立操作。"), 13, "#9DAFA2"));
            ComboBox choices = new ComboBox { Width = 220, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 14) };
            int[] rates = { 125, 250, 500, 1000 };
            string[] codes = { "08", "04", "02", "01" };
            foreach (int hz in rates) choices.Items.Add(hz + " Hz");
            string stored = profile == null ? "" : profile.Get("PollingRateValue", "");
            choices.SelectedIndex = stored.Length >= 2 ? Array.IndexOf(codes, stored.Substring(0, 2).ToUpperInvariant()) : -1;
            choices.ToolTip = choices.SelectedItem ?? UiLanguage.T("請先選擇回報率。");
            choices.SelectionChanged += delegate
            {
                if (profile != null && choices.SelectedIndex >= 0)
                {
                    profile.Set("PollingRateName", rates[choices.SelectedIndex] + "HZ");
                    profile.Set("PollingRateValue", codes[choices.SelectedIndex] + "0000");
                    Changed(UiLanguage.T("回報率已更新到設定檔；尚未寫入滑鼠。"));
                }
            };
            var rateField = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
            rateField.Children.Add(choices);
            var prompt = Text(UiLanguage.T("請先選擇回報率。"), 13, "#B6C8C4");
            prompt.IsHitTestVisible = false;
            prompt.VerticalAlignment = VerticalAlignment.Center;
            prompt.Margin = new Thickness(12, 8, 35, 14);
            prompt.TextWrapping = TextWrapping.NoWrap;
            prompt.TextTrimming = TextTrimming.CharacterEllipsis;
            prompt.Visibility = choices.SelectedIndex < 0 ? Visibility.Visible : Visibility.Collapsed;
            rateField.Children.Add(prompt);
            rate.Children.Add(rateField);
            Button apply = ApplyButton("套用回報率至滑鼠");
            apply.IsEnabled = choices.SelectedIndex >= 0;
            choices.SelectionChanged += delegate
            {
                prompt.Visibility = choices.SelectedIndex < 0 ? Visibility.Visible : Visibility.Collapsed;
                apply.IsEnabled = choices.SelectedIndex >= 0;
                choices.ToolTip = choices.SelectedItem;
            };
            System.Windows.Automation.AutomationProperties.SetName(choices, UiLanguage.T("回報率"));
            apply.Click += async delegate
            {
                if (choices.SelectedIndex < 0) { Status(UiLanguage.T("請先選擇回報率。")); return; }
                int requestedHertz = rates[choices.SelectedIndex];
                List<HidEndpoint> snapshot = endpoints.ToList();
                apply.IsEnabled = false;
                try { Status(await Task.Run(() => DeviceController.SetPollingRate(snapshot, requestedHertz))); }
                catch (Exception exception) { Status(UiLanguage.T("未套用：") + UiLanguage.T(exception.Message)); }
                finally { apply.IsEnabled = true; }
            };
            rate.Children.Add(apply); Content.Children.Add(Card(rate));
            if (!RequireProfile()) return;
            StackPanel dpi = new StackPanel();
            dpi.Children.Add(Text(UiLanguage.T("DPI 檔位"), 21, "#F0F4EC"));
            dpi.Children.Add(Text(UiLanguage.T("目前保留來源檔的 DPI 數值。感測器的數值轉換仍在驗證，這版不提供猜測的 DPI 數字。"), 13, "#9DAFA2"));
            int mask = profile.Hex("DPIOffOnFlagValue", -1);
            if (mask >= 0)
            {
                WrapPanel slots = new WrapPanel { Margin = new Thickness(0, 13, 0, 10) };
                for (int i = 0; i < 8; i++)
                {
                    if (!profile.Contains("XYSetting" + (i + 1) + "Value")) continue;
                    Border slot = new Border { Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 9, 9), Background = Brush((mask & (1 << i)) != 0 ? "#33452D" : "#242E31"), CornerRadius = new CornerRadius(8) };
                    slot.Child = Text(UiLanguage.T("檔位 ") + (i + 1) + ((mask & (1 << i)) != 0 ? UiLanguage.T(" · 啟用") : UiLanguage.T(" · 停用")), 13, "#CBDBC3");
                    slots.Children.Add(slot);
                }
                dpi.Children.Add(slots);
            }
            Content.Children.Add(Card(dpi));
        }

        private void LightingPage()
        {
            Heading(UiLanguage.T("燈光效果"), UiLanguage.T("直接調整有線 OMR225 的燈效。"));
            // Keep the unsent controls alive across page changes for this profile only.
            Content.Children.Add(lightingContent);
            if (lightingContent.Children.Count > 0) return;
            StackPanel live = new StackPanel();
            live.Children.Add(Text(UiLanguage.T("選好效果、亮度和速度後，按套用。"), 14, "#AAC0A9"));
            var preview = new Border { VerticalAlignment = VerticalAlignment.Center };
            var lightingLayout = new Grid();
            lightingLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.82, GridUnitType.Star) });
            lightingLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 365 });
            var illustration = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            illustration.Children.Add(preview);
            var caption = Text(UiLanguage.T("燈色預覽"), 13, "#A8BBB7");
            caption.TextAlignment = TextAlignment.Center;
            illustration.Children.Add(caption);
            lightingLayout.Children.Add(illustration);
            Border lightingEditor = Card(live);
            Grid.SetColumn(lightingEditor, 1);
            lightingLayout.Children.Add(lightingEditor);
            ComboBox effect = LightingChoices(UiLanguage.T("混彩流光"), UiLanguage.T("呼吸"), UiLanguage.T("單色常亮"), UiLanguage.T("霓虹"), UiLanguage.T("跑馬"), UiLanguage.T("混彩常亮"), UiLanguage.T("七彩波浪"), UiLanguage.T("關閉"));
            effect.SelectedIndex = 2;
            byte[] modes = { LightingProtocol.ColorfulStreaming, LightingProtocol.Breathing, LightingProtocol.Steady,
                LightingProtocol.Neon, LightingProtocol.Snake, LightingProtocol.ColorfulSteady,
                LightingProtocol.Wave, LightingProtocol.Off };
            Slider brightness = LightingLevel();
            Slider speed = LightingLevel();
            TextBlock colorNote = Text(UiLanguage.T("燈色沿用目前 DPI 檔位的指示色。選取下方色格後，套用時會統一全部 DPI 檔位的顏色。"), 13, "#AAC0A9");
            StackPanel fixedColor = new StackPanel();
            CheckBox useColor = new CheckBox { Content = UiLanguage.T("將所有 DPI 檔位的指示色改為同一顏色"), Foreground = Brushes.White };
            TextBox colorValue = new TextBox { Text = "#FF0000", MaxLength = 7, Width = 120, IsEnabled = false,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(colorValue, UiLanguage.T("顏色 HEX"));
            var swatches = new System.Windows.Controls.Primitives.UniformGrid { Columns = 9,
                Margin = new Thickness(0, 3, 9, 5) };
            string[] colors = { "#FF0000", "#FF5020", "#FF9000", "#FFD000", "#FFFF00", "#80FF00",
                "#00FF00", "#00E890", "#00FFFF", "#009FFF", "#0055FF", "#0000FF",
                "#6020FF", "#A020FF", "#FF00FF", "#FF4488", "#FFFFFF", "#D8E5F4" };
            foreach (string hex in colors)
            {
                Button swatch = new Button
                {
                    Background = Brush(hex), MinWidth = 26, Height = 36, MinHeight = 0, Padding = new Thickness(0),
                    Margin = new Thickness(0, 0, 5, 6), ToolTip = hex, FontWeight = FontWeights.Bold,
                    BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent
                };
                System.Windows.Automation.AutomationProperties.SetName(swatch, UiLanguage.T("選取 ") + hex);
                swatch.Click += delegate { colorValue.Text = hex; useColor.IsChecked = true; };
                swatches.Children.Add(swatch);
            }
            fixedColor.Children.Add(swatches);
            fixedColor.Children.Add(useColor);
            StackPanel custom = new StackPanel { Orientation = Orientation.Horizontal };
            Border sample = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(5),
                Background = Brushes.Red, Margin = new Thickness(0, 8, 8, 0) };
            var invalidColor = Text(UiLanguage.T("請輸入六位數顏色碼，例如 #FF0000。"), 12, "#FFBEA3");
            invalidColor.Margin = new Thickness(0, 6, 0, 0);
            Button apply = ApplyButton("套用燈效至滑鼠");
            apply.HorizontalAlignment = HorizontalAlignment.Stretch;
            apply.Margin = new Thickness(0, 12, 14, 0);
            bool sending = false;
            uint? rgb = null;
            Action updatePreview = delegate
            {
                string hex = colorValue.Text.Trim().TrimStart('#');
                uint parsed = 0;
                bool valid = hex.Length == 6 && uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out parsed);
                bool customColor = useColor.IsChecked == true;
                colorValue.IsEnabled = customColor;
                invalidColor.Visibility = customColor && !valid ? Visibility.Visible : Visibility.Collapsed;
                sample.Background = valid && customColor ? Brush("#" + hex) : Brushes.Transparent;
                colorValue.BorderBrush = Brush(customColor && !valid ? "#EF9871" : "#455358");
                foreach (Button swatch in swatches.Children)
                {
                    bool selected = customColor && valid && string.Equals((string)swatch.ToolTip, "#" + hex, StringComparison.OrdinalIgnoreCase);
                    swatch.Content = selected ? "✓" : "";
                    if (!selected) continue;
                    double lightness = ((parsed >> 16) * 299 + ((parsed >> 8) & 255) * 587 + (parsed & 255) * 114) / 1000.0;
                    swatch.Foreground = lightness > 145 ? Brushes.Black : Brushes.White;
                }
                byte mode = modes[effect.SelectedIndex];
                bool supportsColor = mode == LightingProtocol.Steady || mode == LightingProtocol.Breathing;
                rgb = supportsColor && customColor && valid ? (uint?)parsed : null;
                apply.IsEnabled = !sending && (!supportsColor || !customColor || valid);
                Brush rim = null;
                if (mode == LightingProtocol.Off || (supportsColor && (!customColor || !valid))) rim = Brushes.Transparent;
                else if (supportsColor) rim = sample.Background;
                preview.Child = MouseIllustration.Create(null, -1, rim);
                caption.Text = UiLanguage.T(supportsColor && !customColor ? "沿用 DPI 指示色" : "燈色預覽");
            };
            colorValue.TextChanged += delegate { updatePreview(); };
            useColor.Checked += delegate { updatePreview(); };
            useColor.Unchecked += delegate { updatePreview(); };
            updatePreview();
            custom.Children.Add(sample);
            custom.Children.Add(colorValue);
            fixedColor.Children.Add(custom);
            fixedColor.Children.Add(invalidColor);
            TextBlock compatibility = Text(UiLanguage.T("原版選單提供此效果。內嵌韌體沒有對應動畫，部分韌體版本套用後可能不亮。"), 13, "#AAC0A9");
            compatibility.Visibility = Visibility.Collapsed;
            speed.IsEnabled = false;
            effect.SelectionChanged += delegate
            {
                byte mode = modes[effect.SelectedIndex];
                brightness.IsEnabled = mode != LightingProtocol.Off && mode != LightingProtocol.Breathing;
                speed.IsEnabled = mode != LightingProtocol.Off && mode != LightingProtocol.Steady;
                colorNote.Visibility = mode == LightingProtocol.Steady || mode == LightingProtocol.Breathing
                    ? Visibility.Visible : Visibility.Collapsed;
                fixedColor.Visibility = colorNote.Visibility;
                compatibility.Visibility = mode >= LightingProtocol.Neon ? Visibility.Visible : Visibility.Collapsed;
                updatePreview();
            };
            AddLightingField(live, UiLanguage.T("效果"), effect);
            var levels = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            AddLightingLevel(levels, UiLanguage.T("亮度"), brightness);
            AddLightingLevel(levels, UiLanguage.T("速度"), speed);
            live.Children.Add(levels);
            live.Children.Add(compatibility);
            live.Children.Add(colorNote);
            live.Children.Add(fixedColor);
            apply.Click += async delegate
            {
                byte mode = modes[effect.SelectedIndex];
                // Snapshot the same validated color that is shown on the illustration.
                uint? selectedColor = rgb;
                var snapshot = endpoints.ToList();
                int level = (int)brightness.Value;
                int rate = (int)speed.Value;
                sending = true;
                apply.IsEnabled = false;
                try { Status(await Task.Run(() => DeviceController.SetLighting(snapshot, mode, level, rate, selectedColor))); }
                catch (Exception exception) { Status(UiLanguage.T("套用燈效失敗。 ") + UiLanguage.T(exception.Message)); }
                finally { sending = false; updatePreview(); }
            };
            live.Children.Add(apply);
            lightingContent.Children.Add(lightingLayout);

            if (profile == null) return;
            for (int channel = 1; channel <= 2; channel++)
            {
                string prefix = "Lighting" + channel;
                if (!profile.Contains(prefix + "OffOn")) continue;
                StackPanel panel = new StackPanel();
                panel.Children.Add(Text(UiLanguage.T("設定檔燈光區域 ") + channel, 21, "#F0F4EC"));
                panel.Children.Add(Text(UiLanguage.T("目前效果：") + profile.Get(prefix + "Name", UiLanguage.T("來源設定")), 14, "#AAC0A9"));
                CheckBox enabled = new CheckBox { Content = UiLanguage.T("啟用此區域燈光"), IsChecked = profile.Get(prefix + "OffOn", "00") == "01" };
                enabled.Click += delegate { profile.Set(prefix + "OffOn", enabled.IsChecked == true ? "01" : "00"); Changed(UiLanguage.T("燈光開關已修改到設定檔；其餘效果參數維持來源設定。")); };
                panel.Children.Add(enabled); lightingContent.Children.Add(Card(panel));
            }
        }

        private static ComboBox LightingChoices(params string[] labels)
        {
            return new ComboBox { ItemsSource = labels, SelectedIndex = 0, Margin = new Thickness(0, 0, 0, 14) };
        }

        private static Slider LightingLevel()
        {
            return new Slider { Minimum = 1, Maximum = 4, Value = 2, TickFrequency = 1,
                IsSnapToTickEnabled = true, TickPlacement = System.Windows.Controls.Primitives.TickPlacement.BottomRight,
                SmallChange = 1, LargeChange = 1, IsMoveToPointEnabled = true };
        }

        private static void AddLightingLevel(Panel panel, string label, Slider slider)
        {
            var field = new StackPanel { Margin = new Thickness(0, 0, 14, 12) };
            var level = Text(label + "  ·  " + (int)slider.Value + " / 4", 13, "#E7F0E1");
            slider.ValueChanged += delegate { level.Text = label + "  ·  " + (int)slider.Value + " / 4"; };
            field.Opacity = slider.IsEnabled ? 1 : 0.48;
            slider.IsEnabledChanged += delegate { field.Opacity = slider.IsEnabled ? 1 : 0.48; };
            System.Windows.Automation.AutomationProperties.SetName(slider, label);
            field.Children.Add(level);
            field.Children.Add(slider);
            panel.Children.Add(field);
        }

        private static void AddLightingField(Panel panel, string label, ComboBox choices)
        {
            StackPanel field = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            field.Children.Add(Text(label, 13, "#E7F0E1"));
            System.Windows.Automation.AutomationProperties.SetName(choices, label);
            field.Children.Add(choices);
            panel.Children.Add(field);
        }

        private void MacrosPage()
        {
            Heading(UiLanguage.T("巨集"), UiLanguage.T("錄入按鍵、調整順序與間隔，再另存設定檔或寫入滑鼠。"));
            if (profile == null) profile = ProfileDocument.CreateButtonDraft(UiLanguage.T("新設定檔"));
            try { AddMacroEditor(MacroDraft.Load(profile)); }
            catch (InvalidDataException)
            {
                Content.Children.Add(Card(Text(UiLanguage.T("巨集草稿格式有誤。原始資料已保留。"), 14, "#DCBE94")));
            }
            foreach (MacroSummary macro in profile.Macros().Where(item => item.HasData || item.ActionCount > 0 || !string.IsNullOrEmpty(item.Name)))
            {
                StackPanel panel = new StackPanel();
                panel.Children.Add(Text(UiLanguage.T("按鍵 ") + (macro.Button + 1) + " · " + macro.ButtonName, 17, "#E7F0E1"));
                panel.Children.Add(Text(string.IsNullOrEmpty(macro.Name) ? UiLanguage.T("未命名巨集") : macro.Name, 14, "#ABC0A6"));
                panel.Children.Add(Text(macro.ActionCount + UiLanguage.T(" 個宣告動作") + (macro.HasData && macro.ActionCount == 0 ? UiLanguage.T(" · 含來源保留資料") : ""), 12, "#8EA48E"));
                Content.Children.Add(Card(panel));
            }
        }

        private void AddMacroEditor(MacroDraft draft)
        {
            var editor = new StackPanel();
            editor.Children.Add(Text(UiLanguage.T("巨集步驟"), 20, "#F0F4EC"));
            editor.Children.Add(Text(UiLanguage.T("每次錄入加入一個按鍵或組合鍵。選取步驟可調整順序、延遲或刪除。"), 13, "#A7BAA0"));
            var steps = new ListBox { Height = 118, Margin = new Thickness(0, 0, 0, 10),
                Background = Brush("#11181A"), Foreground = Brush("#E7F0E1"), BorderBrush = Brush("#354445") };
            System.Windows.Automation.AutomationProperties.SetName(steps, UiLanguage.T("巨集步驟"));
            var listArea = new Grid();
            listArea.Children.Add(steps);
            var emptyHint = Text(UiLanguage.T("按「錄入鍵盤按鍵」加入第一步。"), 14, "#B5C5BF");
            emptyHint.HorizontalAlignment = HorizontalAlignment.Center;
            emptyHint.VerticalAlignment = VerticalAlignment.Center;
            emptyHint.IsHitTestVisible = false;
            listArea.Children.Add(emptyHint);
            editor.Children.Add(listArea);
            var usage = Text("", 12, "#A8BBB7");
            editor.Children.Add(usage);
            var delay = new TextBox { Width = 72, Text = "100", MaxLength = 4, Margin = new Thickness(0, 0, 10, 0) };
            Action<int> refresh = index =>
            {
                steps.Items.Clear();
                for (int i = 0; i < draft.Steps.Count; i++)
                {
                    MacroStep step = draft.Steps[i];
                    steps.Items.Add(string.Format("{0:00}   {1}   ·   {2} ms",
                        i + 1, ShortcutCapture.Describe(step.ModifierMask, step.KeyUsage), step.DelayAfterMilliseconds));
                }
                steps.SelectedIndex = index;
            };
            Action<int> save = index =>
            {
                draft.Save(profile);
                refresh(index);
                Changed(UiLanguage.T("已更新巨集草稿。可另存設定檔或寫入滑鼠。"));
            };
            var timing = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            string delayLabel = UiLanguage.T("步驟後延遲（0–4095 ms）");
            TextBlock timingLabel = Text(delayLabel, 13, "#E7F0E1");
            timingLabel.Margin = new Thickness(0, 0, 10, 0);
            timingLabel.VerticalAlignment = VerticalAlignment.Center;
            timing.Children.Add(timingLabel);
            System.Windows.Automation.AutomationProperties.SetName(delay, delayLabel);
            timing.Children.Add(delay);
            Button capture = ShortcutCapture.Create((modifiers, key, name) =>
            {
                if (draft.Steps.Count >= MacroDraft.MaxSteps)
                {
                    Status(UiLanguage.T("每個巨集最多 24 個步驟。"));
                    return;
                }
                int milliseconds;
                if (!TryMacroDelay(delay.Text, out milliseconds)) return;
                var added = new MacroStep(modifiers, key, milliseconds);
                if (OnboardMacroProtocol.CountEvents(draft.Steps.Concat(new[] { added })) > OnboardMacroProtocol.MaxEvents)
                {
                    Status(UiLanguage.T("按下與放開的次數會超過 125，請減少步驟或組合鍵。"));
                    return;
                }
                draft.Steps.Add(added);
                save(draft.Steps.Count - 1);
            }, Status);
            timing.Children.Add(capture);
            editor.Children.Add(timing);

            var edits = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            Button updateDelay = AddMacroButton(edits, "更新所選步驟的延遲", Icons.Clock, () =>
            {
                int index = steps.SelectedIndex, milliseconds;
                if (index < 0 || !TryMacroDelay(delay.Text, out milliseconds)) return;
                MacroStep step = draft.Steps[index];
                draft.Steps[index] = new MacroStep(step.ModifierMask, step.KeyUsage, milliseconds);
                save(index);
            });
            Action<int> move = direction =>
            {
                int index = steps.SelectedIndex, next = index + direction;
                if (index < 0 || next < 0 || next >= draft.Steps.Count) return;
                MacroStep step = draft.Steps[index];
                draft.Steps.RemoveAt(index);
                draft.Steps.Insert(next, step);
                save(next);
            };
            Button moveUp = AddMacroButton(edits, "上移", Icons.Up, () => move(-1));
            Button moveDown = AddMacroButton(edits, "下移", Icons.Down, () => move(1));
            Button remove = AddMacroButton(edits, "刪除所選步驟", Icons.Delete, () =>
            {
                int index = steps.SelectedIndex;
                if (index < 0) return;
                draft.Steps.RemoveAt(index);
                save(Math.Min(index, draft.Steps.Count - 1));
            });
            editor.Children.Add(edits);
            Content.Children.Add(Card(editor));

            var hardware = new StackPanel();
            hardware.Children.Add(Text(UiLanguage.T("寫入板載巨集"), 20, "#F0F4EC"));
            hardware.Children.Add(new TextBlock
            {
                Text = UiLanguage.T("需以 USB 連接。寫入會清除滑鼠原有巨集，並套用目前草稿的九項按鍵指派。"),
                TextWrapping = TextWrapping.Wrap, Foreground = Brush("#DCBE94"), Margin = new Thickness(0, 0, 0, 10)
            });
            var actions = new WrapPanel();
            var target = new ComboBox { Width = 180, Margin = new Thickness(0, 0, 10, 0) };
            for (int i = 1; i < buttonNames.Length; i++) target.Items.Add(buttonNames[i]);
            int assigned = profile.Buttons().Where(b => b.Index > 0 && b.Value == ButtonProtocol.MacroSlotZero)
                .Select(b => b.Index).FirstOrDefault();
            target.SelectedIndex = Math.Max(1, assigned == 0 ? selectedButton : assigned) - 1;
            System.Windows.Automation.AutomationProperties.SetName(target, UiLanguage.T("指派動作"));
            actions.Children.Add(target);
            var upload = ApplyButton("寫入並指派巨集");
            upload.Click += async delegate { await UploadMacro(draft, target.SelectedIndex + 1); };
            Action updateControls = delegate
            {
                int index = steps.SelectedIndex;
                int count = draft.Steps.Count;
                int events = OnboardMacroProtocol.CountEvents(draft.Steps);
                usage.Text = string.Format(UiLanguage.T("步驟 {0} / 24 · 按放次數 {1} / 125"), count, events);
                emptyHint.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
                updateDelay.IsEnabled = remove.IsEnabled = index >= 0;
                moveUp.IsEnabled = index > 0;
                moveDown.IsEnabled = index >= 0 && index < count - 1;
                upload.IsEnabled = count > 0 && events <= OnboardMacroProtocol.MaxEvents;
                capture.IsEnabled = count < MacroDraft.MaxSteps;
                if (index < 0) return;
                delay.Text = draft.Steps[index].DelayAfterMilliseconds.ToString(CultureInfo.InvariantCulture);
                steps.ScrollIntoView(steps.SelectedItem);
            };
            steps.SelectionChanged += delegate { updateControls(); };
            refresh(draft.Steps.Count == 0 ? -1 : 0);
            updateControls();
            actions.Children.Add(upload);
            hardware.Children.Add(actions);
            Content.Children.Add(Card(hardware));
        }

        private static Button AddMacroButton(Panel panel, string label, Geometry icon, Action action)
        {
            var button = new Button { Content = UiLanguage.T(label), Tag = icon, Margin = new Thickness(0, 0, 8, 6) };
            button.Click += delegate { action(); };
            panel.Children.Add(button);
            return button;
        }

        private bool TryMacroDelay(string text, out int milliseconds)
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out milliseconds)
                && milliseconds <= MacroStep.MaxDelayMilliseconds) return true;
            Status(UiLanguage.T("請輸入 0 到 4095 毫秒的整數。"));
            return false;
        }

        private async Task UploadMacro(MacroDraft draft, int target)
        {
            if (target < 1 || target >= buttonNames.Length) return;
            if (draft.Steps.Count == 0)
            {
                Status(UiLanguage.T("請先加入巨集步驟。"));
                return;
            }
            const string macroName = "板載巨集";
            var mappings = profile.CompleteButtons().ToList();
            int slot = mappings.FindIndex(b => b.Index == target);
            var binding = new ButtonMapping(target, macroName, ButtonProtocol.MacroSlotZero);
            if (slot < 0) mappings.Add(binding);
            else mappings[slot] = binding;
            if (!ButtonProtocol.CanApply(mappings))
            {
                Status(UiLanguage.T("請為九項按鍵選擇支援的動作，並將實體左鍵設為左鍵。"));
                return;
            }
            if (MessageBox.Show(Window,
                UiLanguage.T("這會取代滑鼠內的巨集資料。已指向板載巨集的按鍵也會執行新巨集。確定繼續？"),
                UiLanguage.T("寫入板載巨集"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;

            var snapshot = endpoints.ToList();
            var steps = draft.Steps.ToList();
            writingMacro = true;
            Window.IsEnabled = false;
            Status(UiLanguage.T("正在寫入巨集，請保持 USB 連線。"));
            try
            {
                if (await Task.Run(() => DeviceController.SetMacro(snapshot, steps, mappings)))
                {
                    SetButtonDraft(target, macroName, ButtonProtocol.MacroSlotZero);
                    Status(UiLanguage.T("滑鼠已回覆巨集與按鍵指令。請確認實際執行與斷電保存。") + RememberApplied(mappings, draft));
                }
                else Status(UiLanguage.T("巨集寫入未獲完整確認。原有板載巨集可能已清除。"));
            }
            catch (Exception exception) { Status(UiLanguage.T("未套用：") + UiLanguage.T(exception.Message)); }
            finally { writingMacro = false; Window.IsEnabled = true; }
        }

        private void ProfilesPage()
        {
            Heading(UiLanguage.T("設定檔"), UiLanguage.T("編輯副本，保留你的原始設定。"));
            if (!RequireProfile()) return;
            StackPanel panel = new StackPanel();
            panel.Children.Add(Text(UiLanguage.T("設定檔名稱"), 18, "#ECF3E7"));
            TextBox name = new TextBox { Text = profile.Get("ProfileName", UiLanguage.T("未命名設定檔")), MaxLength = 80, Margin = new Thickness(0, 5, 0, 20) };
            System.Windows.Automation.AutomationProperties.SetName(name, UiLanguage.T("設定檔名稱"));
            name.TextChanged += delegate { if (name.Text.Trim().Length > 0) { profile.Set("ProfileName", name.Text); Changed(UiLanguage.T("設定檔名稱已修改。")); } };
            panel.Children.Add(name);
            panel.Children.Add(Text(UiLanguage.T("來源"), 12, "#92AA96"));
            panel.Children.Add(Text(profile.SourcePath ?? UiLanguage.T("未儲存的新設定"), 12, "#C8D6C3"));
            panel.Children.Add(Text(UiLanguage.T("匯出會保留未知欄位、原始編碼及巨集資料；不會覆寫來源檔案。"), 13, "#9DB39E"));
            Content.Children.Add(Card(panel));
            Button reload = new Button { Content = UiLanguage.T("重新載入來源（捨棄編輯）"), Tag = Icons.Refresh,
                IsEnabled = profile.SourcePath != null, HorizontalAlignment = HorizontalAlignment.Left };
            reload.Click += delegate
            {
                if (profile.SourcePath == null || !CanDiscard()) return;
                try { LoadProfile(profile.SourcePath); ShowPage("Profiles"); Changed(UiLanguage.T("已重新載入來源設定。")); }
                catch (Exception exception) { Status(UiLanguage.T(exception.Message)); }
            };
            Content.Children.Add(reload);
        }

        private void DevicePage()
        {
            Heading(UiLanguage.T("裝置資訊"), UiLanguage.T("只辨識 OMR225；其他滑鼠不參與設定通訊。"));
            StackPanel summary = new StackPanel();
            summary.Children.Add(Text(UiLanguage.T("OMR225 · USB 有線"), 21, "#EFF6E7"));
            summary.Children.Add(Text(UiLanguage.T("指定裝置 04F3:026E。羅技 G502 的識別碼不在允許清單內。"), 13, "#A5BBA4"));
            var queries = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            Button online = new Button { Content = UiLanguage.T("讀取滑鼠連線狀態"), Tag = Icons.Usb,
                IsEnabled = endpoints.Count > 0, Margin = new Thickness(0, 0, 10, 6) };
            online.Click += async delegate
            {
                online.IsEnabled = false;
                try { Status(await Task.Run(() => DeviceController.ReadOnlineStatus(endpoints))); }
                catch (Exception exception) { Status(UiLanguage.T("無法讀取：") + UiLanguage.T(exception.Message)); }
                finally { online.IsEnabled = true; }
            };
            Button runtime = new Button { Content = UiLanguage.T("讀取即時狀態"), Tag = Icons.Refresh,
                IsEnabled = endpoints.Count > 0, Margin = new Thickness(0, 0, 0, 6) };
            runtime.Click += async delegate
            {
                runtime.IsEnabled = false;
                try { Status(await Task.Run(() => DeviceController.ReadRuntimeStatus(endpoints))); }
                catch (Exception exception) { Status(UiLanguage.T("尚未取得即時狀態：") + UiLanguage.T(exception.Message)); }
                finally { runtime.IsEnabled = true; }
            };
            queries.Children.Add(online);
            queries.Children.Add(runtime);
            summary.Children.Add(queries);
            if (endpoints.Count == 0) summary.Children.Add(Text(UiLanguage.T("尚未取得有線裝置。請確認已接上資料線，再按重新偵測。"), 14, "#E2C796"));
            Content.Children.Add(Card(summary));
            foreach (HidEndpoint endpoint in endpoints)
            {
                StackPanel panel = new StackPanel();
                panel.Children.Add(Text(UiLanguage.T("HID 介面 ") + endpoint.InterfaceNumber + (endpoint.CollectionNumber >= 0 ? UiLanguage.T(" · 集合 ") + endpoint.CollectionNumber : ""), 17, "#E7F1DD"));
                panel.Children.Add(Text(endpoint.IdentityVerified ? UiLanguage.T("已核對裝置身分") : UiLanguage.T("路徑符合；尚未讀取裝置身分"), 12, "#C2D7AC"));
                if (!string.IsNullOrEmpty(endpoint.ProductName)) panel.Children.Add(Text(endpoint.ProductName, 13, "#A4B69C"));
                if (endpoint.UsagePage >= 0) panel.Children.Add(Text("Usage " + endpoint.UsagePage.ToString("X4") + ":" + endpoint.Usage.ToString("X4") + UiLanguage.T("  ·  最大 Feature ") + endpoint.FeatureReportLength + " bytes", 12, "#96AB94"));
                if (endpoint.FeatureReports.Count > 0) panel.Children.Add(Text(UiLanguage.T("Feature 報告：") + string.Join("、", endpoint.FeatureReports.Select(p => p.Key.ToString("X2") + " / " + p.Value + " B")), 12, "#96AB94"));
                if (endpoint.InputReports.Count > 0) panel.Children.Add(Text(UiLanguage.T("Input 報告：") + string.Join("、", endpoint.InputReports.Select(p => p.Key.ToString("X2") + " / " + p.Value + " B")), 12, "#96AB94"));
                if (!string.IsNullOrEmpty(endpoint.Error)) panel.Children.Add(Text(endpoint.Error, 12, "#DCBE94"));
                Content.Children.Add(Card(panel));
            }
            Button report = new Button { Content = UiLanguage.T("匯出診斷資料"), Tag = Icons.Save, HorizontalAlignment = HorizontalAlignment.Left };
            report.Click += delegate
            {
                SaveFileDialog dialog = new SaveFileDialog { Filter = UiLanguage.T("文字檔|*.txt"), FileName = "OMR225-diagnostics.txt" };
                if (dialog.ShowDialog(Window) != true) return;
                try { File.WriteAllText(dialog.FileName, DiagnosticText(endpoints), new UTF8Encoding(true)); Status(UiLanguage.T("已匯出裝置診斷資料（不含序號與完整裝置路徑）。")); }
                catch (Exception exception) { Status(UiLanguage.T(exception.Message)); }
            };
            Content.Children.Add(report);
        }

        internal static string DiagnosticText(IEnumerable<HidEndpoint> devices)
        {
            StringBuilder text = new StringBuilder("OMR225 Control 0.1 / Windows\r\nTarget: 04f3:026e wired only\r\n");
            foreach (HidEndpoint device in devices)
            {
                text.AppendFormat(CultureInfo.InvariantCulture, "MI={0} Col={1} Verified={2} Usage={3:X4}:{4:X4} In={5} Out={6} Feature={7}\r\nError={8}\r\n", device.InterfaceNumber, device.CollectionNumber, device.IdentityVerified, device.UsagePage, device.Usage, device.InputReportLength, device.OutputReportLength, device.FeatureReportLength, device.Error);
                text.AppendLine("FeatureReports=" + string.Join(",", device.FeatureReports.Select(p => p.Key.ToString("X2") + ":" + p.Value)));
                text.AppendLine("InputReports=" + string.Join(",", device.InputReports.Select(p => p.Key.ToString("X2") + ":" + p.Value)));
            }
            return text.ToString();
        }

        private bool CanDiscard()
        {
            return profile == null || !profile.IsDirty || MessageBox.Show(Window, UiLanguage.T("有尚未匯出的設定變更，確定捨棄嗎？"), UiLanguage.T("保留變更"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }
        private void ImportProfile()
        {
            if (!CanDiscard()) return;
            OpenFileDialog dialog = new OpenFileDialog { Filter = UiLanguage.T("OMR225 設定檔|*.psf"), Title = UiLanguage.T("選擇原軟體匯出的設定檔") };
            if (dialog.ShowDialog(Window) != true) return;
            try { LoadProfile(dialog.FileName); ShowPage(page); Changed(UiLanguage.T("設定檔已載入，尚未修改滑鼠。") + FilledButtonsNote()); }
            catch (Exception exception) { Status(UiLanguage.T("載入失敗：") + UiLanguage.T(exception.Message)); }
        }

        private void LoadProfile(string path)
        {
            profile = ProfileDocument.Load(path);
            lightingContent.Children.Clear();
            for (int i = 0; i < buttonNames.Length; i++) launcher.Unbind(i);
        }
        private void ExportProfile()
        {
            if (profile == null) return;
            IList<ButtonMapping> mappings = profile.Buttons();
            if (mappings.Count > 0 && !mappings.Any(b => b.Value.Equals("100100", StringComparison.OrdinalIgnoreCase))) { Status(UiLanguage.T("請至少保留一個左鍵指派，再匯出設定。")); return; }
            SaveFileDialog dialog = new SaveFileDialog { Filter = UiLanguage.T("OMR225 設定檔|*.psf"), FileName = "OMR225-custom.psf", Title = UiLanguage.T("另存設定副本") };
            if (dialog.ShowDialog(Window) != true) return;
            try { profile.SaveAs(dialog.FileName); Changed(UiLanguage.T("已匯出設定副本；未將整份設定寫入滑鼠。")); }
            catch (Exception exception) { Status(UiLanguage.T("未儲存：") + UiLanguage.T(exception.Message)); }
        }
    }
}

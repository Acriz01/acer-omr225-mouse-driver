using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Omr225.Windows;

namespace Omr225.App
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                // The diagnostic command only enumerates target metadata.
                // There are no command-line switches for raw writes or IAP.
                if (args.Length == 2 && args[0] == "--diagnose")
                {
                    File.WriteAllText(args[1], MainWindow.DiagnosticText(HidDiscovery.Scan()), new UTF8Encoding(true));
                    return 0;
                }
                string profile = null, preview = null, page = "Buttons", language = null;
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--profile" && i + 1 < args.Length) profile = args[++i];
                    else if (args[i] == "--render-preview" && i + 1 < args.Length) preview = args[++i];
                    else if (args[i] == "--page" && i + 1 < args.Length) page = args[++i];
                    else if (args[i] == "--language" && i + 1 < args.Length) language = args[++i];
                    else throw new ArgumentException(UiLanguage.T("用法：OMR225-Control.exe [--profile file.psf] [--render-preview file.png]，或 --diagnose file.txt"));
                }
                UiLanguage.Initialize(language);
                Application app = new Application();
                MainWindow main = new MainWindow(profile);
                if (Array.IndexOf(new[] { "Buttons", "Dpi", "Lighting", "Macros", "Profiles", "Device" }, page) < 0)
                    throw new ArgumentException("Unknown page. Use Buttons, Dpi, Lighting, Macros, Profiles or Device.");
                if (profile == null && preview == null) main.RestoreLastApplied();
                main.ShowPage(page);
                if (preview != null)
                {
                    ((System.Windows.Controls.TextBlock)main.Window.FindName("ConnectionTitle")).Text = UiLanguage.T("介面預覽 · 未執行裝置偵測");
                    ((System.Windows.Controls.TextBlock)main.Window.FindName("ConnectionDetail")).Text = UiLanguage.T("畫面數值來自指定設定檔，不代表滑鼠目前狀態。");
                    // Render our own WPF visual tree without launching a visible
                    // window or enumerating hardware. Useful for reproducible QA.
                    FrameworkElement root = (FrameworkElement)main.Window.Content;
                    root.Measure(new Size(1240, 780)); root.Arrange(new Rect(0, 0, 1240, 780)); root.UpdateLayout();
                    RenderTargetBitmap bitmap = new RenderTargetBitmap(1240, 780, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(root);
                    PngBitmapEncoder png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
                    using (FileStream output = File.Create(preview)) png.Save(output);
                    return 0;
                }
                main.Window.Loaded += delegate { main.Scan(); };
                return app.Run(main.Window);
            }
            catch (Exception exception)
            {
                // CLI failures must not block unattended QA behind a dialog.
                string details = exception.ToString();
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "last-error.txt"), details, Encoding.UTF8); } catch { }
                if (args.Length == 0) MessageBox.Show(exception.Message, "OMR225 Control", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}

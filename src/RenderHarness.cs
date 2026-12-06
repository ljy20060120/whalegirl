using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WhaleGirl
{
    /// <summary>
    /// Offscreen QA harness: renders the pet window to PNG files so the layout can be
    /// inspected without an interactive desktop session.
    /// </summary>
    internal static class RenderHarness
    {
        private const double FrameWidth = 268.0;
        private const double FrameHeight = 584.0;

        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                Run(args);
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAILED " + ex.GetType().FullName);
                Console.WriteLine(ex.Message);
                if (ex.InnerException != null)
                {
                    Console.WriteLine("inner: " + ex.InnerException.GetType().FullName);
                    Console.WriteLine(ex.InnerException.Message);
                }
                Console.WriteLine(ex.StackTrace);
                Environment.Exit(2);
            }
        }

        private static void Run(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : ".";
            Directory.CreateDirectory(outDir);

            string root = args.Length > 1
                ? args[1]
                : Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            PetWindow.RootDirectory = root;

            PetWindow window = new PetWindow();
            typeof(PetWindow)
                .GetMethod("Refresh", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(window, null);

            // stand in for the live balance so the layout shows a real number
            BalanceInfo sample = new BalanceInfo();
            sample.Ok = true;
            sample.Currency = "CNY";
            sample.Total = 4.64;
            sample.Granted = 0.0;
            sample.ToppedUp = 4.64;
            sample.LowThreshold = 5.0;
            typeof(PetWindow)
                .GetField("_balance", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(window, sample);
            typeof(PetWindow)
                .GetMethod("RenderBalance", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(window, null);

            FrameworkElement content = (FrameworkElement)window.Content;
            content.Measure(new Size(FrameWidth, FrameHeight));
            content.Arrange(new Rect(0, 0, FrameWidth, FrameHeight));
            content.UpdateLayout();

            Report("panel", FindField(window, "_panel"));
            Report("pet", FindField(window, "_pet"));

            Save(content, Path.Combine(outDir, "pet-light.png"), Colors.WhiteSmoke);
            Save(content, Path.Combine(outDir, "pet-dark.png"), Color.FromRgb(0x1B, 0x22, 0x30));
            Save(content, Path.Combine(outDir, "pet-photo.png"), Color.FromRgb(0x45, 0x5F, 0x7C));
            RenderStateStrip(window, Path.Combine(outDir, "states.png"));
            Console.WriteLine("rendered to " + Path.GetFullPath(outDir));
        }

        private static void RenderStateStrip(PetWindow window, string path)
        {
            Dictionary<string, BitmapSource[]> sprites =
                (Dictionary<string, BitmapSource[]>)FindField(window, "_sprites");
            BitmapSource[] looks = (BitmapSource[])FindField(window, "_lookFrames");

            List<BitmapSource> frames = new List<BitmapSource>();
            frames.Add(sprites["idle"][0]);
            frames.Add(sprites["waving"][1]);
            frames.Add(sprites["running"][2]);
            frames.Add(sprites["jumping"][2]);
            frames.Add(sprites["failed"][3]);
            frames.Add(sprites["waiting"][2]);
            frames.Add(looks[0]);
            frames.Add(looks[4]);
            frames.Add(looks[8]);
            frames.Add(looks[12]);

            double cellWidth = frames[0].PixelWidth;
            double cellHeight = frames[0].PixelHeight;
            double scale = 1.6;
            double stripWidth = cellWidth * scale * frames.Count;
            double stripHeight = cellHeight * scale;

            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext context = visual.RenderOpen())
            {
                context.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x24, 0x2C, 0x3A)), null,
                    new Rect(0, 0, stripWidth, stripHeight));
                for (int i = 0; i < frames.Count; i++)
                {
                    Rect target = new Rect(i * cellWidth * scale, 0, cellWidth * scale, cellHeight * scale);
                    context.DrawImage(frames[i], target);
                }
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(
                (int)stripWidth, (int)stripHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(path))
            {
                encoder.Save(stream);
            }
            Console.WriteLine("wrote " + path);
        }

        private static void Report(string label, object field)
        {
            FrameworkElement element = field as FrameworkElement;
            if (element == null)
            {
                Console.WriteLine(label + ": <missing>");
                return;
            }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "{0}: top={1:F1} height={2:F1} width={3:F1}",
                label, Canvas.GetTop(element), element.ActualHeight, element.ActualWidth));
        }

        private static object FindField(PetWindow window, string field)
        {
            FieldInfo info = typeof(PetWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            return info == null ? null : info.GetValue(window);
        }

        private static void Save(FrameworkElement content, string path, Color backdrop)
        {
            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext context = visual.RenderOpen())
            {
                context.DrawRectangle(new SolidColorBrush(backdrop), null,
                    new Rect(0, 0, FrameWidth, FrameHeight));
                context.DrawRectangle(new VisualBrush(content), null,
                    new Rect(0, 0, FrameWidth, FrameHeight));
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(
                (int)FrameWidth * 2, (int)FrameHeight * 2, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(visual);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(path))
            {
                encoder.Save(stream);
            }
            Console.WriteLine("wrote " + path);
        }
    }
}

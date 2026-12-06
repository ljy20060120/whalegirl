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

            // Refresh() is asynchronous, so the old harness photographed an empty skeleton
            // and could never catch a layout regression in the numbers. Feed one snapshot
            // in synchronously instead: the real ledger when it is readable, sample data
            // otherwise. The balance probe is flagged busy so QA never touches the network.
            // deterministic sample numbers: QA compares layouts, DbCheck compares the ledger
            UsageSnapshot snapshot = SampleSnapshot();
            typeof(PetWindow)
                .GetField("_snap", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(window, snapshot);
            typeof(PetWindow)
                .GetField("_balanceBusy", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(window, true);
            typeof(PetWindow)
                .GetMethod("ApplySnapshot", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(window, new object[] { snapshot });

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

            RenderDetails(snapshot, outDir);

            Save(content, Path.Combine(outDir, "pet-light.png"), Colors.WhiteSmoke);
            Save(content, Path.Combine(outDir, "pet-dark.png"), Color.FromRgb(0x1B, 0x22, 0x30));
            Save(content, Path.Combine(outDir, "pet-photo.png"), Color.FromRgb(0x45, 0x5F, 0x7C));
            RenderStateStrip(window, Path.Combine(outDir, "states.png"));
            Console.WriteLine("rendered to " + Path.GetFullPath(outDir));
        }

        private static UsageSnapshot SampleSnapshot()
        {
            UsageSnapshot snap = new UsageSnapshot();
            snap.Ok = true;
            snap.DbPath = UsageSource.DefaultDbPath();
            snap.ProviderName = "DeepSeek";
            snap.Model = "deepseek-flash";
            snap.SourceLabel = "Codex 会话";
            snap.TodayRequests = 155;
            snap.TodayFailures = 0;
            snap.TodayInput = 369776;
            snap.TodayOutput = 136;
            snap.TodayCacheRead = 366592;
            snap.CacheHitPercent = 99.1;
            snap.TodaySessions = 9;
            snap.AvgLatencyMs = 4000;
            snap.FirstTokenMs = 2348;
            snap.AvgLatencyText = "4.0s";
            snap.FirstTokenText = "2.3s";
            snap.TodayCost = 0.2892;
            snap.PeakCostToday = 0.14485;
            snap.OffPeakCostToday = 0.14432;
            snap.PeakRequestsToday = 82;
            snap.OffPeakRequestsToday = 73;
            snap.MonthRequests = 1014;
            snap.MonthCost = 2.41482;
            snap.TotalRequests = 1393;
            snap.TotalCost = 3.17877;
            snap.LastUnix = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - 900;
            snap.LastModel = "deepseek-flash";
            snap.LastCost = 0.00332;
            snap.LastStatus = 200;
            double[] week = { 0.27, 0.49, 0.22, 1.19, 0.15, 0.29, 0.0 };
            for (int i = 0; i < 7; i++)
            {
                snap.WeekCost[i] = week[i];
                snap.WeekDay[i] = DateTime.Today.AddDays(i - 6);
            }
            for (int i = 0; i < 3; i++)
            {
                SessionRow session = new SessionRow();
                session.Id = new string[] { "01a1c552", "01a1c858", "01a1ca90" }[i] + "…";
                session.Requests = 353 - i * 90;
                session.Cost = 1.17 - i * 0.4;
                session.AvgLatencyMs = 4100 - i * 300;
                snap.TopSessions.Add(session);
            }
            double[] fortnight = { 0.21, 0.98, 0.34, 0.05, 0, 1.19, 0.22, 0.27, 0.49, 0.22, 1.19, 0.15, 0.29, 0.0 };
            for (int i = 0; i < 14; i++)
            {
                DayRow day = new DayRow();
                day.Day = DateTime.Today.AddDays(i - 13);
                day.Cost = fortnight[i];
                day.Requests = (long)(day.Cost * 500);
                day.Failures = 0;
                snap.RecentDays.Add(day);
            }
            return snap;
        }

        private static void RenderDetails(UsageSnapshot snapshot, string outDir)
        {
            DetailsWindow details = new DetailsWindow(snapshot, UsageSource.DefaultDbPath(),
                delegate { return snapshot; },
                delegate(double usd)
                {
                    return "¥" + (usd * 7.2).ToString("F2", CultureInfo.InvariantCulture);
                },
                new Rect(0, 0, 300, 500));

            // pin the size first: an unconstrained window content measures wider than the
            // canvas and the right-hand value column ends up cropped out of the PNG
            FrameworkElement content = (FrameworkElement)details.Content;
            content.Width = 396;
            content.Height = 620;
            content.Measure(new Size(396, 620));
            content.Arrange(new Rect(0, 0, 396, 620));
            content.UpdateLayout();
            SaveSized(content, Path.Combine(outDir, "details.png"), Color.FromRgb(0x1B, 0x22, 0x30), 396, 620);
            details.Close();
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
            SaveSized(content, path, backdrop, FrameWidth, FrameHeight);
        }

        private static void SaveSized(FrameworkElement content, string path, Color backdrop,
            double width, double height)
        {
            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext context = visual.RenderOpen())
            {
                context.DrawRectangle(new SolidColorBrush(backdrop), null,
                    new Rect(0, 0, width, height));
                context.DrawRectangle(new VisualBrush(content), null,
                    new Rect(0, 0, width, height));
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(
                (int)Math.Ceiling(width * 2), (int)Math.Ceiling(height * 2), 192, 192,
                PixelFormats.Pbgra32);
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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using Shapes = System.Windows.Shapes;

namespace WhaleGirl
{
    internal static class Program
    {
        private const string WakeName = "DeepSeekWhaleGirlPet_Wake_v2";

        private const long LogLimitBytes = 512 * 1024;
        private static DateTime _logLastAt = DateTime.MinValue;
        private static string _logLastKey = string.Empty;
        private static int _logRepeats;

        internal static void Log(string where, Exception ex)
        {
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(typeof(Program).Assembly.Location),
                    "crash.log");
                DateTime now = DateTime.Now;
                string key = where + "|" + (ex == null ? "(null)" : ex.GetType().Name + ":" + ex.Message);

                // a broken render loop or a failing poll can repeat the same exception
                // thousands of times; keep one entry plus a counter instead of a 700 KB wall
                if (key == _logLastKey && (now - _logLastAt) < TimeSpan.FromMinutes(10))
                {
                    _logRepeats++;
                    _logLastAt = now;
                    return;
                }
                if (_logRepeats > 0)
                {
                    File.AppendAllText(path, "  ↑ 上一条重复 " + _logRepeats + " 次" +
                        Environment.NewLine + Environment.NewLine);
                    _logRepeats = 0;
                }
                _logLastKey = key;
                _logLastAt = now;

                if (File.Exists(path) && new FileInfo(path).Length > LogLimitBytes)
                {
                    string rolled = path + ".1";
                    if (File.Exists(rolled))
                    {
                        File.Delete(rolled);
                    }
                    File.Move(path, rolled);
                }

                File.AppendAllText(path, now.ToString("s") + "  " + where + Environment.NewLine +
                    (ex == null ? "(null)" : ex.ToString()) + Environment.NewLine + Environment.NewLine);
            }
            catch (Exception)
            {
                // logging must never throw
            }
        }

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            // v2 keeps its own mutex so it can run next to the original while you compare them
            using (Mutex single = new Mutex(true, "DeepSeekWhaleGirlPet_SingleInstance_v2", out createdNew))
            {
                if (!createdNew)
                {
                    // Another pet is already on the desktop: nudge it forward instead of
                    // starting a second copy (which would look like a flash-crash).
                    try
                    {
                        using (EventWaitHandle wake = EventWaitHandle.OpenExisting(WakeName))
                        {
                            wake.Set();
                        }
                    }
                    catch (Exception)
                    {
                        // no listener yet; nothing to do
                    }
                    return;
                }

                try
                {
                    Application app = new Application();
                    app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    app.DispatcherUnhandledException +=
                        delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
                        {
                            Log("dispatcher", e.Exception);
                            e.Handled = true;
                        };
                    AppDomain.CurrentDomain.UnhandledException +=
                        delegate(object sender, UnhandledExceptionEventArgs e)
                        {
                            Log("domain", e.ExceptionObject as Exception);
                        };

                    EventWaitHandle listen = new EventWaitHandle(false, EventResetMode.AutoReset, WakeName);
                    PetWindow window = new PetWindow();
                    Thread watcher = new Thread(delegate()
                    {
                        while (true)
                        {
                            listen.WaitOne();
                            window.RaiseFromTray();
                        }
                    });
                    watcher.IsBackground = true;
                    watcher.Start();

                    app.Run(window);
                }
                catch (Exception ex)
                {
                    Log("startup", ex);
                    MessageBox.Show(ex.Message, "DeepSeek 鲸鱼娘");
                }
            }
        }
    }

    internal sealed class PetWindow : Window
    {
        /// <summary>Overrides where assets/config.ini are looked up; used by the QA render harness.</summary>
        internal static string RootDirectory
        {
            // null when unset: AppDir() uses "RootDirectory ?? assembly dir", so an empty
            // string here used to produce a relative asset path and break startup
            get { return AppPaths.Root.Length > 0 ? AppPaths.Root : null; }
            set { AppPaths.Root = value ?? string.Empty; }
        }

        private const double WindowWidth = 268.0;
        private const double WindowHeight = 584.0;
        private const double PetWidth = 150.0;
        private const double PetHeight = 209.0;
        private const double PetLeft = (WindowWidth - PetWidth) / 2.0;
        private const double PetTop = WindowHeight - PetHeight - 6.0;
        private const double PanelLeft = 10.0;
        private const double PanelWidth = 248.0;
        private const double PanelTop = 10.0;
        private const double LookRadius = 620.0;

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "DeepSeekWhaleGirlPetV2";

        private static readonly Brush PanelBg = Palette.PanelBg;
        private static readonly Brush PanelBorder = Palette.PanelBorder;
        private static readonly Brush TextPrimary = Palette.TextPrimary;
        private static readonly Brush TextMuted = Palette.TextMuted;
        private static readonly Brush AccentBlueSoft = Palette.AccentBlueSoft;
        private static readonly Brush AccentBlue = Palette.AccentBlue;
        private static readonly Brush AccentAmber = Palette.AccentAmber;
        private static readonly Brush StateOk = Palette.StateOk;
        private static readonly Brush StateBad = Palette.StateBad;
        private static readonly Brush Separator = Palette.Separator;
        private static readonly Brush ShadowBrush = Palette.ShadowBrush;

        private static readonly FontFamily UiFont = Palette.UiFont;
        private static readonly FontFamily MonoFont = Palette.MonoFont;

        private readonly Dictionary<string, BitmapSource[]> _sprites =
            new Dictionary<string, BitmapSource[]>();
        private readonly Dictionary<string, int> _frameCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, string> _config = new Dictionary<string, string>();
        private readonly List<UIElement> _statElements = new List<UIElement>();

        private BitmapSource[] _lookFrames;

        private Canvas _stage;
        private Grid _petGroup;
        private ScaleTransform _mirror;
        private double _mirrorTarget = 1.0;
        private Button _chatButton;
        private Image _pet;
        private ScaleTransform _petScale;
        private Border _panel;
        private TextBlock _errorText;
        private Shapes.Ellipse _liveDot;
        private TextBlock _providerText;
        private TextBlock _todayCaption;
        private TextBlock _todayCost;
        private TextBlock _todayInput;
        private TextBlock _todayCache;
        private TextBlock _monthText;
        private TextBlock _totalText;
        private TextBlock _balanceText;
        private TextBlock _petCountText;
        private Border _peakBadge;
        private TextBlock _peakText;
        private TextBlock _footerText;
        private TextBlock _failureText;
        private Shapes.Rectangle[] _chartBars;

        private DispatcherTimer _animTimer;
        private DispatcherTimer _pollTimer;

        private string _state = "idle";
        private string _oneShot;
        private int _frameIndex;
        private int _tickCount;
        private int _floatSlot;

        private Metric _metric = Metric.TodayCost;
        private int _pickedDay = -1;
        private int _pets;

        private readonly string _configPath;
        private readonly string _dbPath;
        private bool _panelVisible = true;
        private bool _hovering;
        private bool _moving;
        private bool _roaming;
        private double _roamFromLeft;
        private double _roamToLeft;
        private DateTime _roamStartedUtc;
        private double _roamDurationMs;
        private string _lastIdleAction = string.Empty;
        private bool _faceRight = true;
        private bool _downOnPet;
        private Point _downPoint;
        private Drawing.Point _grabCursor;
        private double _grabLeft;
        private double _grabTop;
        private int _lastCursorX;
        private DpiScale _dpi = new DpiScale(1.0, 1.0);

        private enum Metric
        {
            TodayCost,
            TodayTokens,
            MonthCost,
            TotalCost,
            PickedDay
        }

        private DateTime _idleSince = DateTime.Now;
        private long _prevTotalRequests = -1;
        private double _prevTotalCost;
        private UsageSnapshot _snap;
        private BalanceInfo _balance;
        private DateTime _balanceAt = DateTime.MinValue;
        private string _balanceShown = string.Empty;
        private double _balanceLow = 5.0;
        private bool _balanceBusy;
        private int _peakState = -1;
        private string _trayShown = string.Empty;
        private static readonly Brush BadgeInk = Palette.Solid(0xFF, 0x10, 0x17, 0x22);
        private Forms.NotifyIcon _tray;
        private ChatWindow _chat;
        private SettingsWindow _settingsWindow;
        private DetailsWindow _details;
        private InteractionOptions _options;
        private DispatcherTimer _idleTimer;
        private readonly Random _random = new Random();
        private Border _speech;
        private TextBlock _speechText;
        private DispatcherTimer _speechTimer;
        private int _speechStep;
        private double _lastBalanceTotal = -1;
        private bool _balanceAlerted;
        private string _budgetAlertDate = string.Empty;
        private bool _suppressConfigSave;
        private DateTime _lastAnnounce = DateTime.MinValue;
        private string _dbSignature = string.Empty;
        private int _pollSeconds = 3;
        private DateTime _snapDay = DateTime.MinValue;
        private DispatcherTimer _clickTimer;

        public PetWindow()
        {
            _configPath = Path.Combine(AppDir(), "config.ini");
            LoadConfig();
            _options = InteractionOptions.From(Get);

            string budgetDate;
            if (_config.TryGetValue("budget_alert_date", out budgetDate))
            {
                _budgetAlertDate = budgetDate;
            }

            string petsText;
            int petCount;
            if (_config.TryGetValue("pets", out petsText) &&
                int.TryParse(petsText, NumberStyles.Any, CultureInfo.InvariantCulture, out petCount))
            {
                _pets = petCount;
            }

            string overridePath;
            _dbPath = _config.TryGetValue("db_path", out overridePath) && overridePath.Length > 0
                ? overridePath
                : UsageSource.DefaultDbPath();

            string lowText;
            double lowValue;
            if (_config.TryGetValue("balance_low", out lowText) &&
                double.TryParse(lowText, NumberStyles.Any, CultureInfo.InvariantCulture, out lowValue))
            {
                _balanceLow = lowValue;
            }

            string fxText;
            double fxValue;
            if (_config.TryGetValue("usd_to_cny", out fxText) &&
                double.TryParse(fxText, NumberStyles.Any, CultureInfo.InvariantCulture, out fxValue) &&
                fxValue > 0)
            {
                _usdToCny = fxValue;
            }

            Title = "DeepSeek 鲸鱼娘";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = null;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Width = WindowWidth;
            Height = WindowHeight;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            LoadSprites();
            BuildStage();
            BuildPanel();
            BuildMenu();

            string visible;
            _panelVisible = !_config.TryGetValue("panel_visible", out visible) || visible != "0";
            _panel.Visibility = _panelVisible ? Visibility.Visible : Visibility.Collapsed;

            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private static string AppDir()
        {
            return RootDirectory ?? Path.GetDirectoryName(typeof(PetWindow).Assembly.Location);
        }

        // ------------------------------------------------------------------ assets

        private void LoadSprites()
        {
            _frameCounts["idle"] = 6;
            _frameCounts["runright"] = 8;
            _frameCounts["runleft"] = 8;
            _frameCounts["waving"] = 4;
            _frameCounts["jumping"] = 5;
            _frameCounts["failed"] = 8;
            _frameCounts["waiting"] = 6;
            _frameCounts["running"] = 6;
            _frameCounts["review"] = 6;

            string dir = Path.Combine(Path.Combine(AppDir(), "assets"), "frames");
            if (!Directory.Exists(dir))
            {
                throw new DirectoryNotFoundException("missing sprite folder: " + dir);
            }

            foreach (KeyValuePair<string, int> entry in _frameCounts)
            {
                BitmapSource[] frames = new BitmapSource[entry.Value];
                for (int i = 0; i < entry.Value; i++)
                {
                    frames[i] = LoadImage(Path.Combine(dir, entry.Key + "_" + i + ".png"));
                }
                _sprites[entry.Key] = frames;
            }

            _lookFrames = new BitmapSource[16];
            for (int i = 0; i < 16; i++)
            {
                _lookFrames[i] = LoadImage(Path.Combine(dir, "look_" + i.ToString("00") + ".png"));
            }
        }

        private static BitmapSource LoadImage(string path)
        {
            BitmapImage image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            // GetFullPath first: a relative root (harness with ".") used to throw
            // UriFormatException before the window could even show
            image.UriSource = new Uri(Path.GetFullPath(path), UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }

        // ------------------------------------------------------------- visual tree

        private void BuildStage()
        {
            _stage = new Canvas();

            Shapes.Ellipse shadow = new Shapes.Ellipse();
            shadow.Width = 104;
            shadow.Height = 15;
            shadow.Fill = ShadowBrush;
            Canvas.SetLeft(shadow, PetLeft + 23);
            Canvas.SetTop(shadow, PetTop + PetHeight - 12);
            _stage.Children.Add(shadow);

            _pet = new Image();
            _pet.Width = PetWidth;
            _pet.Height = PetHeight;
            _pet.Source = _sprites["idle"][0];
            _pet.RenderTransform = _petScale = new ScaleTransform(1.0, 1.0);
            _pet.RenderTransformOrigin = new Point(0.5, 1.0);
            RenderOptions.SetBitmapScalingMode(_pet, BitmapScalingMode.HighQuality);

            _petGroup = new Grid();
            _petGroup.Width = PetWidth;
            _petGroup.Height = PetHeight;
            _petGroup.RenderTransform = _mirror = new ScaleTransform(1.0, 1.0);
            _petGroup.RenderTransformOrigin = new Point(0.5, 0.5);
            _petGroup.Children.Add(_pet);

            _chatButton = new Button();
            _chatButton.Content = "\uD83D\uDCAC";
            _chatButton.FontSize = 13;
            _chatButton.Width = 28;
            _chatButton.Height = 28;
            _chatButton.HorizontalAlignment = HorizontalAlignment.Right;
            _chatButton.VerticalAlignment = VerticalAlignment.Top;
            _chatButton.Margin = new Thickness(0, 8, -2, 0);
            _chatButton.Padding = new Thickness(0);
            _chatButton.Foreground = TextPrimary;
            _chatButton.Background = PanelBg;
            _chatButton.BorderBrush = PanelBorder;
            _chatButton.BorderThickness = new Thickness(1);
            _chatButton.Cursor = Cursors.Hand;
            _chatButton.ToolTip = "聊天";
            _chatButton.Opacity = 0.0;
            _chatButton.IsHitTestVisible = false;
            _chatButton.Click += delegate { OpenChat(); };
            _petGroup.Children.Add(_chatButton);

            _petGroup.Cursor = Cursors.Hand;
            _petGroup.MouseEnter += delegate { SetHover(true); };
            _petGroup.MouseLeave += delegate { SetHover(false); };
            _petGroup.MouseLeftButtonDown += OnPetMouseDown;
            _petGroup.MouseMove += OnPetMouseMove;
            _petGroup.MouseLeftButtonUp += OnPetMouseUp;
            Canvas.SetLeft(_petGroup, PetLeft);
            Canvas.SetTop(_petGroup, PetTop);
            _stage.Children.Add(_petGroup);
            BuildSpeech();

            MouseWheel += OnWheel;
            _petGroup.LostMouseCapture += delegate
            {
                if (_moving)
                {
                    EndMove();
                }
            };

            Content = _stage;
        }

        private void AnimatePetScale(double x, double y, int milliseconds, IEasingFunction ease)
        {
            if (_petScale == null)
            {
                return;
            }
            DoubleAnimation scaleX = new DoubleAnimation(x, TimeSpan.FromMilliseconds(milliseconds));
            DoubleAnimation scaleY = new DoubleAnimation(y, TimeSpan.FromMilliseconds(milliseconds));
            if (ease != null)
            {
                scaleX.EasingFunction = ease;
                scaleY.EasingFunction = ease;
            }
            _petScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
            _petScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
        }

        private void SetHover(bool hover)
        {
            if (hover && _roaming)
            {
                CancelRoam();
            }
            _hovering = hover;
            DoubleAnimation fade = new DoubleAnimation(hover ? 1.0 : 0.0, TimeSpan.FromMilliseconds(140));
            _chatButton.BeginAnimation(OpacityProperty, fade);
            _chatButton.IsHitTestVisible = hover;

            if (_downOnPet || _moving)
            {
                return;
            }
            if (_options.HoverScale)
            {
                AnimatePetScale(hover ? 1.05 : 1.0, hover ? 1.05 : 1.0, 160,
                    new CubicEase { EasingMode = EasingMode.EaseOut });
            }
        }

        /// <summary>Squash on press, elastic recovery on release.</summary>
        private void AnimatePress(bool pressed)
        {
            if (!_options.PressBounce)
            {
                return;
            }
            if (pressed)
            {
                AnimatePetScale(1.06, 0.93, 90, new CubicEase { EasingMode = EasingMode.EaseOut });
            }
            else
            {
                double target = _hovering ? 1.05 : 1.0;
                AnimatePetScale(target, target, 520, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 });
            }
        }

        /// <summary>Snapping to a side edge mirrors her so she faces back into the screen.</summary>
        private void SetMirror(double target)
        {
            if (_mirror == null || Math.Abs(_mirrorTarget - target) < 0.01)
            {
                return;
            }
            _mirrorTarget = target;
            DoubleAnimation flip = new DoubleAnimation(target, TimeSpan.FromMilliseconds(220));
            flip.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut };
            _mirror.BeginAnimation(ScaleTransform.ScaleXProperty, flip);
        }

        /// <summary>Small bump plus a colour flash, used when a number changes under the user.</summary>
        private static void PulseNumber(TextBlock target, Color baseColor, Color flashColor)
        {
            ScaleTransform scale = target.RenderTransform as ScaleTransform;
            if (scale == null)
            {
                scale = new ScaleTransform(1.0, 1.0);
                target.RenderTransformOrigin = new Point(1.0, 0.5);
                target.RenderTransform = scale;
            }

            DoubleAnimation bump = new DoubleAnimation(1.0, 1.13, TimeSpan.FromMilliseconds(150));
            bump.AutoReverse = true;
            bump.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, bump);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, bump);

            SolidColorBrush brush = new SolidColorBrush(baseColor);
            target.Foreground = brush;
            ColorAnimation flash = new ColorAnimation(flashColor, baseColor, TimeSpan.FromMilliseconds(950));
            brush.BeginAnimation(SolidColorBrush.ColorProperty, flash);
        }

        private void BuildPanel()
        {
            StackPanel body = new StackPanel();

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _providerText = MakeText(string.Empty, 14, TextPrimary, FontWeights.SemiBold);
            _providerText.VerticalAlignment = VerticalAlignment.Center;
            _providerText.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(_providerText, 0);
            header.Children.Add(_providerText);

            _peakBadge = new Border();
            _peakBadge.CornerRadius = new CornerRadius(4);
            _peakBadge.Padding = new Thickness(5, 1, 5, 1);
            _peakBadge.Margin = new Thickness(6, 0, 0, 0);
            _peakBadge.VerticalAlignment = VerticalAlignment.Center;
            _peakBadge.Visibility = Visibility.Collapsed;
            _peakText = MakeText(string.Empty, 10.5, TextPrimary, FontWeights.Normal);
            _peakBadge.Child = _peakText;
            Grid.SetColumn(_peakBadge, 1);
            header.Children.Add(_peakBadge);

            _liveDot = new Shapes.Ellipse();
            _liveDot.Width = 8;
            _liveDot.Height = 8;
            _liveDot.Fill = StateOk;
            _liveDot.VerticalAlignment = VerticalAlignment.Center;
            _liveDot.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(_liveDot, 2);
            header.Children.Add(_liveDot);
            body.Children.Add(header);

            _todayCaption = MakeText("今日", 12, TextMuted, FontWeights.Normal);
            _todayCaption.Margin = new Thickness(0, 4, 0, 0);
            body.Children.Add(_todayCaption);
            _statElements.Add(_todayCaption);

            _todayCost = MakeText("¥0.00", 30, AccentAmber, FontWeights.Bold);
            _todayCost.FontFamily = MonoFont;
            _todayCost.Margin = new Thickness(0, 1, 0, 0);
            body.Children.Add(_todayCost);
            _statElements.Add(_todayCost);

            _todayInput = MakeText(string.Empty, 12, TextMuted, FontWeights.Normal);
            _todayInput.Margin = new Thickness(0, 2, 0, 0);
            body.Children.Add(_todayInput);
            _statElements.Add(_todayInput);

            _todayCache = MakeText(string.Empty, 12, TextMuted, FontWeights.Normal);
            _todayCache.Margin = new Thickness(0, 1, 0, 0);
            body.Children.Add(_todayCache);
            _statElements.Add(_todayCache);

            UIElement separator1 = MakeSeparator();
            body.Children.Add(separator1);
            _statElements.Add(separator1);

            _monthText = AddSummaryRow(body, "本月");
            _totalText = AddSummaryRow(body, "累计");
            _balanceText = AddSummaryRow(body, "余额");
            _petCountText = AddSummaryRow(body, "亲密度");

            UIElement separator2 = MakeSeparator();
            body.Children.Add(separator2);
            _statElements.Add(separator2);

            Grid chartRow = new Grid();
            chartRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            chartRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock chartLabel = MakeText("近 7 天", 12, TextMuted, FontWeights.Normal);
            chartLabel.VerticalAlignment = VerticalAlignment.Bottom;
            chartLabel.Margin = new Thickness(0, 0, 12, 2);
            Grid.SetColumn(chartLabel, 0);
            chartRow.Children.Add(chartLabel);
            chartRow.Children.Add(BuildChart());
            body.Children.Add(chartRow);
            _statElements.Add(chartRow);

            UIElement separator3 = MakeSeparator();
            body.Children.Add(separator3);
            _statElements.Add(separator3);

            _footerText = MakeText(string.Empty, 12, TextMuted, FontWeights.Normal);
            _footerText.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(_footerText);
            _statElements.Add(_footerText);

            _failureText = MakeText(string.Empty, 12, StateBad, FontWeights.Normal);
            _failureText.Margin = new Thickness(0, 2, 0, 0);
            _failureText.Visibility = Visibility.Collapsed;
            body.Children.Add(_failureText);

            _errorText = MakeText(string.Empty, 12, TextMuted, FontWeights.Normal);
            _errorText.TextWrapping = TextWrapping.Wrap;
            _errorText.Visibility = Visibility.Collapsed;
            body.Children.Add(_errorText);

            _panel = new Border();
            _panel.Width = PanelWidth;
            _panel.Background = PanelBg;
            _panel.BorderBrush = PanelBorder;
            _panel.BorderThickness = new Thickness(1);
            _panel.CornerRadius = new CornerRadius(8);
            _panel.Padding = new Thickness(13, 11, 13, 11);
            _panel.Child = body;
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.Color = Colors.Black;
            shadow.BlurRadius = 18;
            shadow.ShadowDepth = 3;
            shadow.Direction = 270;
            shadow.Opacity = 0.45;
            _panel.Effect = shadow;
            // render the panel once into a bitmap cache: it only changes when the
            // numbers do, so the 9 fps pet animation stops re-rasterising its shadow
            BitmapCache cache = new BitmapCache();
            cache.RenderAtScale = 1.0;
            _panel.CacheMode = cache;
            Canvas.SetLeft(_panel, PanelLeft);
            Canvas.SetTop(_panel, PanelTop);
            _stage.Children.Add(_panel);
        }

        private Grid BuildChart()
        {
            Grid chart = new Grid();
            chart.Height = 34;
            chart.VerticalAlignment = VerticalAlignment.Bottom;
            _chartBars = new Shapes.Rectangle[7];
            for (int i = 0; i < 7; i++)
            {
                chart.ColumnDefinitions.Add(new ColumnDefinition());
                Shapes.Rectangle bar = new Shapes.Rectangle();
                bar.Height = 3;
                bar.RadiusX = 2;
                bar.RadiusY = 2;
                bar.Fill = AccentBlueSoft;
                bar.VerticalAlignment = VerticalAlignment.Bottom;
                bar.Margin = new Thickness(4, 0, 4, 0);
                bar.Cursor = Cursors.Hand;
                int index = i;
                bar.MouseLeftButtonDown += delegate { OnBarClick(index); };
                Grid.SetColumn(bar, i);
                chart.Children.Add(bar);
                _chartBars[i] = bar;
            }
            Grid.SetColumn(chart, 1);
            return chart;
        }

        private TextBlock AddSummaryRow(Panel host, string label)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 1, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock caption = MakeText(label, 12, TextMuted, FontWeights.Normal);
            caption.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(caption, 0);
            row.Children.Add(caption);
            TextBlock value = MakeText(string.Empty, 13, TextPrimary, FontWeights.SemiBold);
            value.FontFamily = MonoFont;
            value.TextAlignment = TextAlignment.Right;
            value.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            host.Children.Add(row);
            _statElements.Add(row);
            return value;
        }

        private static TextBlock MakeText(string value, double size, Brush brush, FontWeight weight)
        {
            TextBlock text = new TextBlock();
            text.Text = value;
            text.FontSize = size;
            text.Foreground = brush;
            text.FontWeight = weight;
            text.FontFamily = UiFont;
            return text;
        }

        private static Border MakeSeparator()
        {
            Border line = new Border();
            line.Height = 1;
            line.Background = Separator;
            line.Margin = new Thickness(0, 9, 0, 9);
            return line;
        }

        // ---------------------------------------------------------------- lifetime

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _dpi = VisualTreeHelper.GetDpi(this);
            PlaceWindow();

            _animTimer = new DispatcherTimer();
            _animTimer.Interval = TimeSpan.FromMilliseconds(110);
            _animTimer.Tick += OnAnimTick;
            _animTimer.Start();

            _pollTimer = new DispatcherTimer();
            _pollTimer.Interval = TimeSpan.FromSeconds(3);
            _pollTimer.Tick += delegate { PollTick(); };
            _pollTimer.Start();

            // 280 ms is just over the double-click window: without this a double click
            // toggles the panel and speaks before the pet reaction ever lands
            _clickTimer = new DispatcherTimer();
            _clickTimer.Interval = TimeSpan.FromMilliseconds(280);
            _clickTimer.Tick += delegate
            {
                _clickTimer.Stop();
                TogglePanel();
                SpeakOnClick();
            };

            // the balance only moves when a request is billed; polling it every minute
            // meant ~1,440 HTTP calls a day against roughly 35 real requests
            DispatcherTimer balanceTimer = new DispatcherTimer();
            balanceTimer.Interval = TimeSpan.FromMinutes(5);
            balanceTimer.Tick += delegate { RefreshBalance(false); };
            balanceTimer.Start();

            _idleTimer = new DispatcherTimer();
            _idleTimer.Interval = TimeSpan.FromSeconds(30);
            _idleTimer.Tick += OnIdleTick;
            _idleTimer.Start();

            // drop the startup burst once the first minute has settled, then keep it low
            DispatcherTimer warmup = new DispatcherTimer();
            warmup.Interval = TimeSpan.FromSeconds(8);
            warmup.Tick += delegate
            {
                warmup.Stop();
                Memory.Trim();
            };
            warmup.Start();

            DispatcherTimer housekeeping = new DispatcherTimer();
            housekeeping.Interval = TimeSpan.FromMinutes(5);
            housekeeping.Tick += delegate
            {
                if (!_moving && _oneShot == null && !_hovering && !_balanceBusy)
                {
                    Memory.Trim();
                }
            };
            housekeeping.Start();

            _liveDot.BeginAnimation(OpacityProperty, Pulse());

            BuildTrayIcon();
            RenderPeakBadge();
            RefreshBalance(true);
            Refresh();
        }

        private static DoubleAnimation Pulse()
        {
            DoubleAnimation pulse = new DoubleAnimation(1.0, 0.2, TimeSpan.FromSeconds(1.2));
            pulse.AutoReverse = true;
            pulse.RepeatBehavior = RepeatBehavior.Forever;
            return pulse;
        }

        private void OnClosed(object sender, EventArgs e)
        {
            CancelRoam();
            SavePosition();
            SaveConfig();
            if (_details != null)
            {
                _details.Close();
                _details = null;
            }
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
        }

        private void PlaceWindow()
        {
            double left = 0;
            double top = 0;
            string text;
            bool placed = _config.TryGetValue("window_x", out text) &&
                          double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out left) &&
                          _config.TryGetValue("window_y", out text) &&
                          double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out top);

            Rect work = SystemParameters.WorkArea;
            if (placed)
            {
                bool onScreen = left + Width > SystemParameters.VirtualScreenLeft &&
                                left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth &&
                                top + Height > SystemParameters.VirtualScreenTop &&
                                top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;
                if (!onScreen)
                {
                    placed = false;
                }
            }

            if (!placed)
            {
                left = work.Right - Width - 24;
                top = work.Bottom - Height - 8;
            }

            Left = left;
            Top = Math.Max(work.Top, Math.Min(top, work.Bottom - 140));
        }

        private void SavePosition()
        {
            _config["window_x"] = Left.ToString("F0", CultureInfo.InvariantCulture);
            _config["window_y"] = Top.ToString("F0", CultureInfo.InvariantCulture);
        }

        // --------------------------------------------------------------- animation

        private void OnAnimTick(object sender, EventArgs e)
        {
            _tickCount++;

            if (_moving && _options.DragRun)
            {
                Advance(_faceRight ? "runright" : "runleft");
                return;
            }

            if (_roaming)
            {
                UpdateRoam();
                if (_roaming)
                {
                    Advance(_faceRight ? "runright" : "runleft");
                }
                return;
            }

            if (_oneShot != null)
            {
                Advance(_oneShot);
                return;
            }

            string baseState = BaseState();
            if (baseState != _state)
            {
                _state = baseState;
                _frameIndex = 0;
            }

            BitmapSource look = LookFrame();
            if (look != null)
            {
                _pet.Source = look;
                return;
            }

            Advance(_state);
        }

        private string BaseState()
        {
            if (DateTime.Now - _idleSince > TimeSpan.FromMinutes(10))
            {
                return "waiting";
            }
            return "idle";
        }

        private void Advance(string state)
        {
            BitmapSource[] frames = _sprites[state];
            bool slow = state == "waving" || state == "failed";
            if (slow && _tickCount % 2 != 0)
            {
                return;
            }

            if (_frameIndex >= frames.Length)
            {
                if (_oneShot == state)
                {
                    _oneShot = null;
                    _state = BaseState();
                    _frameIndex = 0;
                    _pet.Source = _sprites[_state][0];
                }
                else
                {
                    _frameIndex = 0;
                    _pet.Source = frames[0];
                }
                return;
            }

            _pet.Source = frames[_frameIndex];
            _frameIndex++;
        }

        private void PlayOneShot(string state)
        {
            if (_pet == null)
            {
                return;
            }
            _oneShot = state;
            _frameIndex = 1;
            _pet.Source = _sprites[state][0];
        }

        /// <summary>Picks a varied idle gesture, avoiding the same action twice in a row.</summary>
        private void PlayIdleAction()
        {
            int roll = _random.Next(100);
            string state;
            if (DateTime.Now - _idleSince > TimeSpan.FromMinutes(10) && roll < 55)
            {
                state = _random.Next(2) == 0 ? "waiting" : "review";
            }
            else if (roll < 34)
            {
                state = "waving";
            }
            else if (roll < 57)
            {
                state = "jumping";
            }
            else if (roll < 74)
            {
                state = "review";
            }
            else if (roll < 90)
            {
                state = "running";
            }
            else
            {
                state = "waiting";
            }

            if (state == _lastIdleAction)
            {
                string[] alternatives = { "waving", "jumping", "review", "running", "waiting" };
                state = alternatives[Array.IndexOf(alternatives, state) + 1 < alternatives.Length
                    ? Array.IndexOf(alternatives, state) + 1
                    : 0];
            }
            _lastIdleAction = state;
            PlayOneShot(state);
        }

        /// <summary>
        /// A short, edge-safe walk. Panel-off is intentional: the whole window moves, so
        /// leaving the usage card on screen while she wanders would drag it around.
        /// </summary>
        private bool StartRoam()
        {
            if (!_options.AutoRoam || _panelVisible || _moving || _oneShot != null ||
                _hovering || !IsVisible)
            {
                return false;
            }

            Rect work = SystemParameters.WorkArea;
            double minLeft = work.Left + 20.0 - PetLeft;
            double maxLeft = work.Right - PetWidth - 20.0 - PetLeft;
            if (maxLeft - minLeft < 100.0)
            {
                return false;
            }

            double current = Math.Max(minLeft, Math.Min(Left, maxLeft));
            double distance = 140.0 + _random.Next(150);
            int direction = _random.Next(2) == 0 ? -1 : 1;
            double target = current + direction * distance;
            if (target < minLeft + 45.0 || target > maxLeft - 45.0)
            {
                direction = -direction;
                target = current + direction * distance;
            }
            target = Math.Max(minLeft, Math.Min(target, maxLeft));
            if (Math.Abs(target - current) < 80.0)
            {
                return false;
            }

            _faceRight = target > current;
            SetMirror(1.0);
            _roamFromLeft = current;
            _roamToLeft = target;
            _roamStartedUtc = DateTime.UtcNow;
            _roamDurationMs = Math.Max(1500.0, Math.Min(4200.0, Math.Abs(target - current) * 11.0 + 900.0));
            _roaming = true;
            _oneShot = null;
            _frameIndex = 0;
            _pet.Source = _sprites[_faceRight ? "runright" : "runleft"][0];
            return true;
        }

        private void UpdateRoam()
        {
            double elapsed = (DateTime.UtcNow - _roamStartedUtc).TotalMilliseconds;
            double progress = elapsed / Math.Max(1.0, _roamDurationMs);
            if (progress >= 1.0)
            {
                Left = _roamToLeft;
                _roaming = false;
                _frameIndex = 0;
                _idleSince = DateTime.Now;
                SavePosition();
                PlayOneShot(_random.Next(100) < 55 ? "review" : "jumping");
                return;
            }

            double eased = progress * progress * (3.0 - 2.0 * progress);
            Left = _roamFromLeft + (_roamToLeft - _roamFromLeft) * eased;
        }

        private void CancelRoam()
        {
            if (!_roaming)
            {
                return;
            }
            _roaming = false;
            _frameIndex = 0;
            _idleSince = DateTime.Now;
            SavePosition();
        }

        /// <summary>Atlas rows 9 and 10 hold 16 clockwise gaze directions; 000 degrees points up.</summary>
        private BitmapSource LookFrame()
        {
            if (_hovering || _moving || _roaming || _oneShot != null || !IsVisible || !_options.GazeFollow)
            {
                return null;
            }
            return LookFrameFor(PointToScreen(new Point(0, 0)), _dpi, Forms.Cursor.Position);
        }

        /// <summary>
        /// Pure direction mapping: converts a screen cursor position into one of the 16 atlas
        /// gaze frames, where index 0 is straight up and the index grows clockwise.
        /// </summary>
        internal BitmapSource LookFrameFor(Point origin, DpiScale dpi, Drawing.Point cursor)
        {
            double centerX = origin.X + (PetLeft + PetWidth / 2.0) * dpi.DpiScaleX;
            double centerY = origin.Y + (PetTop + PetHeight * 0.35) * dpi.DpiScaleY;

            double dx = cursor.X - centerX;
            double dy = cursor.Y - centerY;
            if (Math.Sqrt(dx * dx + dy * dy) > LookRadius * dpi.DpiScaleX)
            {
                return null;
            }

            double degrees = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
            if (degrees < 0)
            {
                degrees += 360.0;
            }
            int index = (int)Math.Round(degrees / 22.5) % 16;
            return _lookFrames[index];
        }

        // ------------------------------------------------------------------- usage

        private bool _refreshing;

        /// <summary>
        /// Most polls have nothing to read: cc-switch writes in batches, so compare the
        /// database's size/mtime (plus the WAL) and back off while it is quiet.
        /// </summary>
        private void PollTick()
        {
            if (DateTime.Today != _snapDay)
            {
                _snapDay = DateTime.Today;
                Refresh();
                return;
            }

            string signature = DbSignature();
            if (signature.Length == 0)
            {
                // database missing (cc-switch not installed yet): probe once a minute
                SchedulePoll(60);
                if (_snap == null || _snap.Ok)
                {
                    Refresh();
                }
                return;
            }

            if (signature == _dbSignature)
            {
                SchedulePoll(Math.Min(30, _pollSeconds * 2));
                if (_snap != null && _snap.Ok)
                {
                    UpdateFooter();
                    RenderPeakBadge();
                }
                return;
            }

            _dbSignature = signature;
            SchedulePoll(3);
            Refresh();
        }

        private void SchedulePoll(int seconds)
        {
            int target = Math.Max(3, seconds);
            if (target == _pollSeconds)
            {
                return;
            }
            _pollSeconds = target;
            if (_pollTimer != null)
            {
                _pollTimer.Interval = TimeSpan.FromSeconds(_pollSeconds);
            }
        }

        private string DbSignature()
        {
            try
            {
                FileInfo main = new FileInfo(_dbPath);
                if (!main.Exists)
                {
                    return string.Empty;
                }
                long wal = 0;
                FileInfo journal = new FileInfo(_dbPath + "-wal");
                if (journal.Exists)
                {
                    wal = journal.Length;
                }
                return main.Length + ":" + main.LastWriteTimeUtc.Ticks + ":" + wal;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private void Refresh()
        {
            if (_refreshing) return;
            _refreshing = true;
            string dbPath = _dbPath;
            ThreadPool.QueueUserWorkItem(delegate
            {
                UsageSnapshot snap;
                try { snap = UsageSource.Load(dbPath); }
                catch (Exception ex) { snap = new UsageSnapshot { Ok = false, Error = ex.Message, DbPath = dbPath }; }
                Post(delegate
                {
                    _refreshing = false;
                    _snap = snap;
                    ApplySnapshot(snap);
                });
            });
        }

        private void ApplySnapshot(UsageSnapshot snap)
        {
            if (!snap.Ok)
            {
                _liveDot.Fill = StateBad;
                _liveDot.BeginAnimation(OpacityProperty, null);
                _liveDot.Opacity = 1.0;
                _providerText.Text = "cc-switch 用量库不可用";
                SetStatsVisible(false);
                _errorText.Text = snap.Error + "\n" + _dbPath;
                _errorText.Visibility = Visibility.Visible;
                if (_oneShot == null)
                {
                    PlayOneShot("failed");
                }
                UpdateTrayText();
                return;
            }

            SetStatsVisible(true);
            if (!ReferenceEquals(_liveDot.Fill, StateOk))
            {
                _liveDot.Fill = StateOk;
                _liveDot.BeginAnimation(OpacityProperty, Pulse());
            }

            _providerText.Text = snap.ProviderName.Length > 0 ? snap.ProviderName : "cc-switch";
            _todayInput.Text = "输入 " + Tokens(snap.TodayInput) + "  输出 " + Tokens(snap.TodayOutput);
            _todayCache.Text = "缓存命中 " + snap.CacheHitPercent.ToString("0.0", CultureInfo.InvariantCulture) +
                               "% · 未命中 " + Tokens(Math.Max(0, snap.TodayInput - snap.TodayCacheRead));
            _monthText.Text = Money(snap.MonthCost) + " · " + snap.MonthRequests.ToString("N0") + " 次";
            _totalText.Text = Money(snap.TotalCost) + " · " + snap.TotalRequests.ToString("N0") + " 次";

            RenderPrimary(snap);
            UpdateChart(snap);
            UpdateFooter();

            _failureText.Text = snap.TodayFailures > 0
                ? "今日 " + snap.TodayFailures.ToString("N0") + " 次失败 · 平均响应 " + snap.AvgLatencyText
                : "平均响应 " + snap.AvgLatencyText + " · 首字 " + snap.FirstTokenText;
            _failureText.Foreground = snap.TodayFailures > 0 ? StateBad : TextMuted;
            _failureText.Visibility = Visibility.Visible;

            DetectActivity(snap);
            CheckBudget(snap);
            RenderPeakBadge();
            RefreshBalance(false);
            if (_details != null)
            {
                _details.UpdateSnapshot(snap);
            }
            UpdateTrayText();
        }

        /// <summary>Headline figure: wheel scrolls through the four totals, a bar click pins one day.</summary>
        private void RenderPrimary(UsageSnapshot snap)
        {
            switch (_metric)
            {
                case Metric.TodayTokens:
                    _todayCaption.Text = "今日 token · " + snap.TodayRequests.ToString("N0") + " 次请求";
                    _todayCost.Text = Tokens(snap.TodayInput + snap.TodayOutput);
                    _todayCost.Foreground = AccentBlue;
                    break;
                case Metric.MonthCost:
                    _todayCaption.Text = "本月 · " + snap.MonthRequests.ToString("N0") + " 次请求";
                    _todayCost.Text = Money(snap.MonthCost);
                    _todayCost.Foreground = AccentAmber;
                    break;
                case Metric.TotalCost:
                    _todayCaption.Text = "累计 · " + snap.TotalRequests.ToString("N0") + " 次请求";
                    _todayCost.Text = Money(snap.TotalCost);
                    _todayCost.Foreground = AccentAmber;
                    break;
                case Metric.PickedDay:
                    int index = Math.Max(0, Math.Min(6, _pickedDay));
                    _todayCaption.Text = snap.WeekDay[index].ToString("M 月 d 日") + " 花费";
                    _todayCost.Text = Money(snap.WeekCost[index]);
                    _todayCost.Foreground = AccentAmber;
                    break;
                default:
                    _todayCaption.Text = "今日 · " + snap.TodayRequests.ToString("N0") + " 次请求" +
                        (_options.DailyBudget > 0
                            ? " · 预算 " + ((int)Math.Round(Math.Min(9.99, snap.TodayCost / _options.DailyBudget) * 100)) + "%"
                            : string.Empty);
                    _todayCost.Text = Money(snap.TodayCost);
                    _todayCost.Foreground = AccentAmber;
                    break;
            }
        }

        // ------------------------------------------------------------- speech

        private static readonly string[] SpeechLines =
        {
            "今天的缓存命中挺高，省了不少。",
            "又跑了一轮，我记下了。",
            "这速度，比我游得还快。",
            "记得偶尔起来动一动呀。",
            "钱花在刀刃上就好。",
            "这片海域我熟，放心。",
            "要不要看看这个月的账？",
            "我一直在这儿盯着用量呢。",
            "感觉今天能早点收工。",
            "缓存吃得饱饱的，真省心。",
        };

        private void BuildSpeech()
        {
            _speechText = MakeText(string.Empty, 12.5, TextPrimary, FontWeights.Normal);
            _speechText.TextWrapping = TextWrapping.Wrap;
            _speechText.MaxWidth = 188;

            _speech = new Border();
            _speech.Background = PanelBg;
            _speech.BorderBrush = PanelBorder;
            _speech.BorderThickness = new Thickness(1);
            _speech.CornerRadius = new CornerRadius(8);
            _speech.Padding = new Thickness(10, 7, 10, 7);
            _speech.MaxWidth = 212;
            _speech.Child = _speechText;
            _speech.Visibility = Visibility.Collapsed;
            _speech.IsHitTestVisible = false;
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.Color = Colors.Black;
            shadow.BlurRadius = 14;
            shadow.ShadowDepth = 2;
            shadow.Direction = 270;
            shadow.Opacity = 0.45;
            _speech.Effect = shadow;
            Canvas.SetLeft(_speech, PetLeft + 28);
            Canvas.SetTop(_speech, PetTop - 44);
            _stage.Children.Add(_speech);
        }

        private void Say(string text, double seconds)
        {
            if (_speech == null || text == null || text.Length == 0)
            {
                return;
            }
            _speechText.Text = text;
            _speech.Visibility = Visibility.Visible;
            _speech.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));

            if (_speechTimer == null)
            {
                _speechTimer = new DispatcherTimer();
                _speechTimer.Tick += delegate
                {
                    _speechTimer.Stop();
                    DoubleAnimation fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
                    fade.Completed += delegate { _speech.Visibility = Visibility.Collapsed; };
                    _speech.BeginAnimation(OpacityProperty, fade);
                };
            }
            _speechTimer.Stop();
            _speechTimer.Interval = TimeSpan.FromSeconds(seconds);
            _speechTimer.Start();
        }

        /// <summary>Single click: she reacts with a line, picking context first when it matters.</summary>
        private void SpeakOnClick()
        {
            if (_options.ClickSpeech)
            {
                if (_balance != null && _balance.Ok && _balance.Low && _random.Next(100) < 45)
                {
                    Say("余额只剩 " + _balance.Display + " 了，记得充一点。", 4.0);
                    return;
                }
                if (_snap != null && _snap.Ok && _snap.TodayCost > _options.DailyBudget)
                {
                    Say("今天已经花了 " + Money(_snap.TodayCost) + "，超预算啦。", 4.0);
                    return;
                }
                int index = _random.Next(SpeechLines.Length);
                if (index == _speechStep)
                {
                    index = (index + 1) % SpeechLines.Length;
                }
                _speechStep = index;
                Say(SpeechLines[index], 3.5);
            }
        }

        private void OnIdleTick(object sender, EventArgs e)
        {
            if ((!_options.IdleActions && !_options.AutoRoam) || _moving || _roaming ||
                _oneShot != null || _hovering)
            {
                return;
            }

            // Roaming stays opt-in and only happens while the usage card is hidden.
            if (_options.AutoRoam && !_panelVisible && _random.Next(100) < 32 && StartRoam())
            {
                return;
            }

            if (!_options.IdleActions || _random.Next(100) >= 55)
            {
                return;
            }
            PlayIdleAction();
        }

        private void CheckBudget(UsageSnapshot snap)
        {
            if (!_options.BudgetAlert || _options.DailyBudget <= 0)
            {
                return;
            }
            string today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (snap.TodayCost <= _options.DailyBudget || _budgetAlertDate == today)
            {
                return;
            }
            _budgetAlertDate = today;
            _config["budget_alert_date"] = today;
            SaveConfig();
            if (_options.Sound)
            {
                Tone.Alert();
            }
            PlayOneShot("failed");
            Say("今天已经花了 " + Money(snap.TodayCost) + "，超过预算了。", 4.5);
        }

        private void OnOptionsChanged()
        {
            if (!_options.AutoRoam)
            {
                CancelRoam();
            }
            foreach (KeyValuePair<string, string> option in _options.ToConfig())
            {
                _config[option.Key] = option.Value;
            }
            SaveConfig();
        }

        /// <summary>Brings the pet to the front; used when a second launch pokes the running copy.</summary>
        internal void RaiseFromTray()
        {
            Post(delegate
            {
                Show();
                Activate();
                Topmost = false;
                Topmost = true;
            });
        }

        private void OpenSettings()
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();
                return;
            }
            _settingsWindow = new SettingsWindow(_options, OnOptionsChanged, new Rect(Left, Top, Width, Height));
            if (IsVisible)
            {
                _settingsWindow.Owner = this;
            }
            _settingsWindow.Closed += delegate
            {
                _settingsWindow = null;
                Memory.Trim();
            };
            _settingsWindow.Show();
        }

        /// <summary>Balance changes slowly, so it is polled on its own slower clock.</summary>
        private void RefreshBalance(bool force)
        {
            if (_balanceBusy)
            {
                return;
            }
            if (!force && DateTime.Now - _balanceAt < TimeSpan.FromSeconds(300))
            {
                return;
            }
            _balanceAt = DateTime.Now;
            _balanceBusy = true;

            ChatSettings settings = ChatClient.ResolveBalance(_dbPath, Get);
            ThreadPool.QueueUserWorkItem(delegate
            {
                BalanceInfo info;
                try
                {
                    info = BalanceClient.Fetch(settings.BaseUrl, settings.ApiKey);
                }
                catch (Exception ex)
                {
                    Program.Log("balance", ex);
                    return;
                }
                Post(delegate
                {
                    _balanceBusy = false;
                    if (info.Ok)
                    {
                        _balance = info;
                    }
                    else if (_balance == null || !_balance.Ok)
                    {
                        _balance = info;
                    }
                    else
                    {
                        // keep the last good number, just note why it is stale
                        _balance.Error = info.Error;
                        _balance.Ok = true;
                    }
                    _balance.LowThreshold = _balanceLow;
                    RenderBalance();
                    UpdateTrayText();
                });
            });
        }

        /// <summary>Marshals work back to the UI thread without ever throwing on the caller.</summary>
        private void Post(Action work)
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        work();
                    }
                    catch (Exception ex)
                    {
                        Program.Log("ui", ex);
                    }
                }));
            }
            catch (Exception)
            {
                // the dispatcher is already gone; nothing left to update
            }
        }

        private void UpdatePetCount()
        {
            if (_petCountText == null)
            {
                return;
            }
            _petCountText.Text = "♥ " + _pets.ToString("N0") + "  ·  Lv." + (_pets / 10 + 1);
            UIElement row = _petCountText.Parent as UIElement;
            if (row != null)
            {
                row.Visibility = _options.Petting ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void RenderBalance()
        {
            if (_balance == null || !_balance.Ok)
            {
                _balanceText.Text = "—";
                _balanceText.Foreground = TextMuted;
                _balanceText.ToolTip = _balance == null ? null : _balance.Error;
                return;
            }

            string display = _balance.Display;
            _balanceText.ToolTip = "充值 " + _balance.ToppedUp.ToString("F2") +
                                   " · 赠金 " + _balance.Granted.ToString("F2");
            if (display == _balanceShown)
            {
                _balanceText.Foreground = _balance.Low ? StateBad : TextPrimary;
                return;
            }

            bool first = _balanceShown.Length == 0;
            _balanceShown = display;
            _balanceText.Text = display;
            Color baseColor = _balance.Low
                ? ((SolidColorBrush)StateBad).Color
                : ((SolidColorBrush)TextPrimary).Color;
            _balanceText.Foreground = _balance.Low ? StateBad : TextPrimary;
            if (!first)
            {
                PulseNumber(_balanceText, baseColor, ((SolidColorBrush)AccentAmber).Color);
            }
            CheckBalanceAlerts(first);
        }

        /// <summary>Top-ups get a green hello; a low balance gets one warning per crossing.</summary>
        private void CheckBalanceAlerts(bool first)
        {
            double total = _balance.Total;
            if (!first && _lastBalanceTotal >= 0 && total > _lastBalanceTotal + 0.005)
            {
                if (_options.Sound)
                {
                    Tone.Arrival();
                }
                Say("到账 " + CurrentBalanceDisplay() + "，谢谢！", 3.5);
            }

            if (_options.BalanceAlert)
            {
                if (total < _balanceLow && !_balanceAlerted)
                {
                    _balanceAlerted = true;
                    if (_options.Sound)
                    {
                        Tone.Alert();
                    }
                    PlayOneShot("failed");
                    Say("余额只剩 " + _balance.Display + " 了，记得充一点。", 4.5);
                }
                else if (total >= _balanceLow)
                {
                    _balanceAlerted = false;
                }
            }
            _lastBalanceTotal = total;
        }

        private string CurrentBalanceDisplay()
        {
            return _balance == null ? string.Empty : _balance.Display;
        }

        /// <summary>DeepSeek bills peak rates on weekday 09:00-12:00 and 14:00-18:00 (Beijing).</summary>
        private void RenderPeakBadge()
        {
            DateTime now = DateTime.Now;
            bool peak = PeakClock.IsPeak(now);

            // the badge only changes twice a day; redrawing it every poll just made garbage
            int state = peak ? 1 : 0;
            if (state == _peakState)
            {
                return;
            }
            int previous = _peakState;
            _peakState = state;
            _peakText.Text = peak ? "高峰" : "空闲";
            _peakBadge.Background = peak ? StateBad : StateOk;
            _peakBadge.Visibility = Visibility.Visible;
            _peakText.Foreground = BadgeInk;
            _peakBadge.ToolTip = PeakClock.Describe(now);

            // peak -> off-peak is the one moment worth speaking up: tasks run at half price
            if (previous == 1 && state == 0 && _options.PeakNotice &&
                _snap != null && _snap.Ok)
            {
                Announce("空闲时段开始了，半价，可以放开跑。", true);
                if (_options.Sound)
                {
                    Tone.Arrival();
                }
            }
        }

        private void UpdateFooter()
        {
            if (_snap == null || !_snap.Ok)
            {
                return;
            }
            string model = _snap.Model.Length > 0 ? _snap.Model : _snap.LastModel;
            string stamp = _snap.LastUnix > 0
                ? DateTimeOffset.FromUnixTimeSeconds(_snap.LastUnix).ToLocalTime().ToString("M-d HH:mm")
                : string.Empty;

            // "today is 0" and "no data at all" used to look identical; say which one it is
            if (_snap.TodayRequests == 0 && stamp.Length > 0)
            {
                _footerText.Text = "今日无新记录 · 数据截至 " + stamp;
            }
            else
            {
                _footerText.Text = model.Length > 0 ? model + " · " + Ago(_snap.LastUnix) : Ago(_snap.LastUnix);
            }
            _footerText.ToolTip = (_snap.SourceLabel.Length > 0 ? _snap.SourceLabel : "cc-switch") +
                " · 最后一条记录 " + (stamp.Length > 0 ? stamp : "无") +
                " · 今日 " + _snap.TodaySessions + " 个会话";
            UpdatePetCount();
        }

        private void DetectActivity(UsageSnapshot snap)
        {
            if (_prevTotalRequests >= 0 && snap.TotalRequests > _prevTotalRequests)
            {
                double delta = snap.TotalCost - _prevTotalCost;
                _idleSince = DateTime.Now;
                PlayOneShot(snap.LastStatus >= 400 ? "failed" : (delta > 0.005 ? "jumping" : "running"));
                if (_options.Sound && snap.LastStatus < 400)
                {
                    Tone.Billing();
                }
                if (_options.EventSpeech)
                {
                    Announce(snap.LastStatus >= 400
                        ? "刚才那笔请求失败了，盯一眼日志？"
                        : BillingLines[_random.Next(BillingLines.Length)], snap.LastStatus >= 400);
                }
                if (delta > 0)
                {
                    ShowFloat("+$" + delta.ToString("F5", CultureInfo.InvariantCulture),
                        AccentAmber, 15, 78);
                }
            }

            _prevTotalRequests = snap.TotalRequests;
            _prevTotalCost = snap.TotalCost;
        }

        private void UpdateChart(UsageSnapshot snap)
        {
            double max = 0.0;
            for (int i = 0; i < 7; i++)
            {
                if (snap.WeekCost[i] > max)
                {
                    max = snap.WeekCost[i];
                }
            }
            for (int i = 0; i < 7; i++)
            {
                double value = snap.WeekCost[i];
                _chartBars[i].Height = value > 0 && max > 0 ? 3.0 + 31.0 * (value / max) : 3.0;
                bool highlight = _metric == Metric.PickedDay ? i == _pickedDay : i == 6;
                _chartBars[i].Fill = highlight ? AccentAmber : AccentBlueSoft;
                _chartBars[i].ToolTip = snap.WeekDay[i].ToString("MM-dd") + "  " + Money(value);
            }
        }

        private void ShowFloat(string text, Brush brush, double size, double xOffset)
        {
            TextBlock label = MakeText(text, size, brush, FontWeights.Bold);
            label.FontFamily = MonoFont;
            label.RenderTransform = new TranslateTransform();
            label.IsHitTestVisible = false;
            double offset = (_floatSlot++ % 3) * 14.0;
            Canvas.SetLeft(label, PetLeft + xOffset + offset);
            Canvas.SetTop(label, PetTop + 26);
            _stage.Children.Add(label);

            TranslateTransform transform = (TranslateTransform)label.RenderTransform;
            DoubleAnimation rise = new DoubleAnimation(0, -46, TimeSpan.FromSeconds(1.6));
            rise.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            transform.BeginAnimation(TranslateTransform.YProperty, rise);

            DoubleAnimation fade = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(1.1));
            fade.BeginTime = TimeSpan.FromSeconds(0.45);
            fade.Completed += delegate { _stage.Children.Remove(label); };
            label.BeginAnimation(OpacityProperty, fade);
        }

        private void SetStatsVisible(bool visible)
        {
            Visibility state = visible ? Visibility.Visible : Visibility.Collapsed;
            foreach (UIElement element in _statElements)
            {
                element.Visibility = state;
            }
            if (visible)
            {
                _errorText.Visibility = Visibility.Collapsed;
            }
            else
            {
                _failureText.Visibility = Visibility.Collapsed;
            }
        }

        // -------------------------------------------------------------- formatting

        private static double _usdToCny = 7.2;

        private static string Money(double value)
        {
            double cny = value * _usdToCny;
            if (cny <= 0)
            {
                return "¥0.00";
            }
            if (cny < 1)
            {
                return "¥" + cny.ToString("F3", CultureInfo.InvariantCulture);
            }
            if (cny < 1000)
            {
                return "¥" + cny.ToString("F2", CultureInfo.InvariantCulture);
            }
            return "¥" + cny.ToString("N2", CultureInfo.InvariantCulture);
        }

        private static string Tokens(long value)
        {
            if (value >= 1000000000L)
            {
                return (value / 1000000000.0).ToString("0.##", CultureInfo.InvariantCulture) + "B";
            }
            if (value >= 1000000L)
            {
                return (value / 1000000.0).ToString("0.##", CultureInfo.InvariantCulture) + "M";
            }
            if (value >= 1000L)
            {
                return (value / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K";
            }
            return value.ToString("N0");
        }

        private static string Ago(long unixSeconds)
        {
            if (unixSeconds <= 0)
            {
                return "暂无记录";
            }
            DateTime when = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToLocalTime().DateTime;
            TimeSpan span = DateTime.Now - when;
            if (span.TotalSeconds < 60)
            {
                return "刚刚";
            }
            if (span.TotalMinutes < 60)
            {
                return ((int)span.TotalMinutes) + " 分钟前";
            }
            if (span.TotalHours < 24)
            {
                return ((int)span.TotalHours) + " 小时前";
            }
            if (span.TotalDays < 7)
            {
                return ((int)span.TotalDays) + " 天前";
            }
            return when.ToString("M 月 d 日");
        }

        // ------------------------------------------------------------- interaction

        private void OnPetMouseDown(object sender, MouseButtonEventArgs e)
        {
            CancelRoam();
            _downPoint = e.GetPosition(this);
            _downOnPet = true;
            AnimatePress(true);
            if (_options.Sound)
            {
                Tone.Press();
            }
        }

        private void OnPetMouseMove(object sender, MouseEventArgs e)
        {
            if (!_moving)
            {
                if (!_downOnPet || e.LeftButton != MouseButtonState.Pressed)
                {
                    return;
                }
                Point current = e.GetPosition(this);
                if (Math.Abs(current.X - _downPoint.X) + Math.Abs(current.Y - _downPoint.Y) < 5)
                {
                    return;
                }
                _downOnPet = false;
                BeginMove();
            }

            if (!_moving || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            Drawing.Point cursor = Forms.Cursor.Position;
            double stepX = cursor.X - _lastCursorX;
            _lastCursorX = cursor.X;
            if (stepX > 0.8)
            {
                _faceRight = true;
            }
            else if (stepX < -0.8)
            {
                _faceRight = false;
            }

            Left = _grabLeft + (cursor.X - _grabCursor.X) / _dpi.DpiScaleX;
            Top = _grabTop + (cursor.Y - _grabCursor.Y) / _dpi.DpiScaleY;
        }

        private void OnPetMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_moving)
            {
                EndMove();
                return;
            }
            if (!_downOnPet)
            {
                return;
            }

            _downOnPet = false;
            if (e.ClickCount == 1)
            {
                // deferred: a second click within 280 ms cancels this and pets her instead
                if (_clickTimer != null)
                {
                    _clickTimer.Stop();
                    _clickTimer.Start();
                }
            }
            else
            {
                if (_clickTimer != null)
                {
                    _clickTimer.Stop();
                }
                if (_options.Petting)
                {
                    Pet();
                }
            }
            AnimatePress(false);
        }

        private void BeginMove()
        {
            SetHover(false);
            _moving = true;
            _grabCursor = Forms.Cursor.Position;
            _lastCursorX = _grabCursor.X;
            _grabLeft = Left;
            _grabTop = Top;
            _frameIndex = 0;
            _petGroup.CaptureMouse();
        }

        private void EndMove()
        {
            _moving = false;
            _petGroup.ReleaseMouseCapture();
            _faceRight = true;
            _frameIndex = 0;

            Rect work = SystemParameters.WorkArea;
            const double Snap = 26.0;
            bool snappy = _options.EdgeSnap;

            // side edges snap flush and flip her to face back into the screen
            if (snappy && Math.Abs(Left - work.Left) < Snap)
            {
                Left = work.Left;
                SetMirror(1.0);
            }
            else if (snappy && Math.Abs(Left + Width - work.Right) < Snap)
            {
                Left = work.Right - Width;
                SetMirror(-1.0);
            }
            else
            {
                Left = Math.Max(work.Left - Width + 70, Math.Min(Left, work.Right - 70));
            }

            if (snappy && Math.Abs(Top - work.Top) < Snap)
            {
                Top = work.Top;
            }
            else
            {
                Top = Math.Max(work.Top - Height + 150, Math.Min(Top, work.Bottom - 90));
            }

            _idleSince = DateTime.Now;
            SavePosition();
            AnimatePress(false);
        }

        /// <summary>Double-click reaction: she gets petted.</summary>
        private void Pet()
        {
            _pets++;
            _config["pets"] = _pets.ToString(CultureInfo.InvariantCulture);
            SaveConfig();

            if (_options.Sound)
            {
                Tone.Pet();
            }
            PlayOneShot("jumping");
            ShowFloat("♥", Palette.Solid(0xFF, 0xFF, 0x8F, 0xB4), 17, 96);
            if (_pets % 5 == 0)
            {
                ShowFloat("♥♥", Palette.Solid(0xFF, 0xFF, 0x8F, 0xB4), 15, 60);
            }
            UpdateFooter();
        }

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            CycleMetric(e.Delta > 0 ? 1 : -1);
            e.Handled = true;
        }

        /// <summary>Wheel scrolls through the four headline totals.</summary>
        private void CycleMetric(int step)
        {
            if (!_options.WheelMetric)
            {
                return;
            }
            const int Count = 4;
            _metric = (Metric)(((int)_metric + step + Count) % Count);
            _pickedDay = -1;
            if (_snap != null && _snap.Ok)
            {
                RenderPrimary(_snap);
                UpdateChart(_snap);
            }
        }

        private void OnBarClick(int index)
        {
            if (_metric == Metric.PickedDay && _pickedDay == index)
            {
                _metric = Metric.TodayCost;
                _pickedDay = -1;
            }
            else
            {
                _metric = Metric.PickedDay;
                _pickedDay = index;
            }
            if (_snap != null && _snap.Ok)
            {
                RenderPrimary(_snap);
                UpdateChart(_snap);
            }
        }

        private void OpenChat()
        {
            if (_chat != null)
            {
                if (!_chat.IsVisible)
                {
                    _chat.Show();
                }
                _chat.Activate();
                return;
            }

            ChatSettings settings = ChatClient.Resolve(_dbPath, Get);
            Rect anchor = new Rect(Left, Top, Width, Height);
            _chat = new ChatWindow(settings, delegate { return _snap; }, anchor);
            if (IsVisible)
            {
                _chat.Owner = this;
            }
            _chat.Closed += delegate
            {
                _chat = null;
                Memory.Trim();
            };
            _chat.Show();
        }

        private static readonly string[] BillingLines =
        {
            "又跑了一笔，我记下了。",
            "这一轮不贵，放心。",
            "缓存又帮我挡了一刀。",
            "账本往前翻了一格。",
        };

        /// <summary>One line at a time, and never on a loop: events are rate-limited.</summary>
        private void Announce(string text, bool important)
        {
            TimeSpan gap = TimeSpan.FromSeconds(important ? 20 : 90);
            if (DateTime.Now - _lastAnnounce < gap)
            {
                return;
            }
            _lastAnnounce = DateTime.Now;
            Say(text, 6);
        }

        private void OpenDetails()
        {
            if (_details != null)
            {
                if (!_details.IsVisible)
                {
                    _details.Show();
                }
                _details.Activate();
                if (_snap != null)
                {
                    _details.UpdateSnapshot(_snap);
                }
                return;
            }

            _details = new DetailsWindow(_snap, _dbPath,
                delegate { return UsageSource.Load(_dbPath); },
                delegate(double usd) { return Money(usd); },
                new Rect(Left, Top, Width, Height));
            if (IsVisible)
            {
                _details.Owner = this;
            }
            _details.Closed += delegate
            {
                _details = null;
                Memory.Trim();
            };
            _details.Show();
        }

        private void TogglePanel()
        {
            _panelVisible = !_panelVisible;
            _config["panel_visible"] = _panelVisible ? "1" : "0";
            SaveConfig();

            _panel.BeginAnimation(OpacityProperty, null);
            if (_panelVisible)
            {
                _panel.Visibility = Visibility.Visible;
                TranslateTransform transform = new TranslateTransform();
                _panel.RenderTransform = transform;
                DoubleAnimation slide = new DoubleAnimation(-10, 0, TimeSpan.FromMilliseconds(190));
                slide.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                transform.BeginAnimation(TranslateTransform.YProperty, slide);
                _panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)));
            }
            else
            {
                DoubleAnimation fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(120));
                fade.Completed += delegate
                {
                    if (!_panelVisible)
                    {
                        _panel.Visibility = Visibility.Collapsed;
                    }
                };
                _panel.BeginAnimation(OpacityProperty, fade);
            }
        }

        // ----------------------------------------------------------- context menu

        private void BuildMenu()
        {
            ContextMenu menu = new ContextMenu();
            menu.Background = PanelBg;
            menu.BorderBrush = PanelBorder;
            menu.Foreground = TextPrimary;
            menu.FontFamily = UiFont;
            menu.FontSize = 12.5;

            MenuItem toggle = new MenuItem();
            toggle.Click += delegate { TogglePanel(); };
            menu.Items.Add(toggle);

            MenuItem refresh = new MenuItem();
            refresh.Header = "立即刷新";
            refresh.Click += delegate { Refresh(); RefreshBalance(true); };
            menu.Items.Add(refresh);

            MenuItem openApp = new MenuItem();
            openApp.Header = "打开 cc-switch 用量页";
            openApp.Click += delegate { OpenCcSwitchApp(); };
            menu.Items.Add(openApp);

            MenuItem details = new MenuItem();
            details.Header = "用量详情 · 峰谷 / 会话 / 导出";
            details.Click += delegate { OpenDetails(); };
            menu.Items.Add(details);

            menu.Items.Add(new Separator());

            MenuItem chat = new MenuItem();
            chat.Header = "和她聊天";
            chat.Click += delegate { OpenChat(); };
            menu.Items.Add(chat);

            MenuItem options = new MenuItem();
            options.Header = "互动选项";
            options.Click += delegate { OpenSettings(); };
            menu.Items.Add(options);

            menu.Items.Add(new Separator());

            MenuItem startup = new MenuItem();
            startup.Header = "开机自动启动";
            startup.IsCheckable = true;
            startup.Click += delegate { SetAutoStart(!AutoStartEnabled()); };
            menu.Items.Add(startup);

            menu.Items.Add(new Separator());

            MenuItem quit = new MenuItem();
            quit.Header = "退出";
            quit.Click += delegate { Close(); };
            menu.Items.Add(quit);

            menu.Opened += delegate
            {
                toggle.Header = _panelVisible ? "隐藏用量面板" : "显示用量面板";
                startup.IsChecked = AutoStartEnabled();
            };

            ContextMenu = menu;
        }

        private void OpenCcSwitchApp()
        {
            try
            {
                string exe = FindCcSwitchExe();
                if (exe.Length == 0)
                {
                    return;
                }
                // 直接启动：已在运行时 CC Switch 自己会把已有窗口拉到前台
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exe,
                    UseShellExecute = true
                });
            }
            catch (Exception)
            {
                // 打不开就算了，不弹窗
            }
        }

        private string FindCcSwitchExe()
        {
            string configured = Get("cc_switch_exe");
            if (configured.Length > 0 && File.Exists(configured))
            {
                return configured;
            }
            string[] candidates = new string[]
            {
                @"D:\CC Switch\cc-switch.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "cc-switch", "cc-switch.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    "cc-switch", "cc-switch.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    "cc-switch", "cc-switch.exe")
            };
            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            return string.Empty;
        }

        private static bool AutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    return key != null && key.GetValue(RunValue) != null;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void SetAutoStart(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null)
                    {
                        return;
                    }
                    if (enabled)
                    {
                        key.SetValue(RunValue, "\"" + typeof(PetWindow).Assembly.Location + "\"");
                    }
                    else
                    {
                        key.DeleteValue(RunValue, false);
                    }
                }
            }
            catch (Exception)
            {
                // the toggle simply will not stick
            }
        }

        private void BuildTrayIcon()
        {
            try
            {
                Forms.ContextMenuStrip strip = new Forms.ContextMenuStrip();
                strip.Items.Add("显示 / 隐藏面板", null, delegate { TogglePanel(); });
                strip.Items.Add("立即刷新", null, delegate { Refresh(); RefreshBalance(true); });
                strip.Items.Add("打开 cc-switch 用量页", null, delegate { OpenCcSwitchApp(); });
                strip.Items.Add("用量详情", null, delegate { OpenDetails(); });
                strip.Items.Add("和她聊天", null, delegate { OpenChat(); });
                strip.Items.Add("互动选项", null, delegate { OpenSettings(); });
                strip.Items.Add(new Forms.ToolStripSeparator());
                Forms.ToolStripMenuItem startup = new Forms.ToolStripMenuItem("开机自动启动");
                startup.CheckOnClick = true;
                startup.Checked = AutoStartEnabled();
                startup.CheckedChanged += delegate { SetAutoStart(startup.Checked); };
                strip.Items.Add(startup);
                strip.Items.Add(new Forms.ToolStripSeparator());
                strip.Items.Add("退出", null, delegate { Close(); });

                _tray = new Forms.NotifyIcon();
                _tray.Icon = new Drawing.Icon(Path.Combine(Path.Combine(AppDir(), "assets"), "app.ico"));
                _tray.Text = "DeepSeek 鲸鱼娘";
                _tray.Visible = true;
                _tray.ContextMenuStrip = strip;
                _tray.DoubleClick += delegate { TogglePanel(); };
            }
            catch (Exception)
            {
                _tray = null;
            }
        }

        private void UpdateTrayText()
        {
            if (_tray == null)
            {
                return;
            }
            string text = "DeepSeek Whale Girl";
            if (_snap != null && _snap.Ok)
            {
                text = "今日 " + Money(_snap.TodayCost) + " · " + _snap.TodayRequests.ToString("N0") + " 次";
                if (_balance != null && _balance.Ok)
                {
                    text = "余额 " + _balance.Display + " · " + text;
                }
            }
            else if (_snap != null)
            {
                text = "cc-switch 数据不可用";
            }
            if (text.Length > 62)
            {
                text = text.Substring(0, 62);
            }
            if (text == _trayShown)
            {
                return;
            }
            _trayShown = text;
            _tray.Text = text;
        }

        // ------------------------------------------------------------------ config

        private void LoadConfig()
        {
            try
            {
                if (!File.Exists(_configPath))
                {
                    return;
                }
                foreach (string raw in File.ReadAllLines(_configPath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                    {
                        continue;
                    }
                    int split = line.IndexOf('=');
                    if (split <= 0)
                    {
                        continue;
                    }
                    _config[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
                }
            }
            catch (Exception)
            {
                // a broken config falls back to defaults
            }
        }

        private void SaveConfig()
        {
            if (_suppressConfigSave)
            {
                return;
            }
            try
            {
                // Rewrite only the keys this window owns, in place. The old version rebuilt
                // the file from a fixed list, which silently deleted chat_api_key,
                // balance_api_key and every hand-written comment on exit.
                Dictionary<string, string> values = new Dictionary<string, string>();
                values["panel_visible"] = _panelVisible ? "1" : "0";
                values["window_x"] = Get("window_x");
                values["window_y"] = Get("window_y");
                values["pets"] = _pets.ToString(CultureInfo.InvariantCulture);
                values["balance_low"] = _balanceLow.ToString("0.##", CultureInfo.InvariantCulture);
                values["budget_alert_date"] = _budgetAlertDate;
                foreach (KeyValuePair<string, string> option in _options.ToConfig())
                {
                    values[option.Key] = option.Value;
                }

                List<string> lines = File.Exists(_configPath)
                    ? new List<string>(File.ReadAllLines(_configPath))
                    : new List<string>();
                if (lines.Count == 0)
                {
                    lines.Add("# DeepSeek 鲸鱼娘 · 用量桌宠 (v2)");
                    lines.Add("# db_path 留空则使用 %USERPROFILE%\\.cc-switch\\cc-switch.db");
                }

                HashSet<string> written = new HashSet<string>();
                for (int i = 0; i < lines.Count; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                    {
                        continue;
                    }
                    int split = line.IndexOf('=');
                    if (split <= 0)
                    {
                        continue;
                    }
                    string key = line.Substring(0, split).Trim();
                    string value;
                    if (!values.TryGetValue(key, out value))
                    {
                        continue; // chat_* and anything else we do not own stays as it is
                    }
                    lines[i] = key + "=" + value;
                    written.Add(key);
                }
                foreach (KeyValuePair<string, string> pair in values)
                {
                    if (!written.Contains(pair.Key))
                    {
                        lines.Add(pair.Key + "=" + pair.Value);
                    }
                }

                string temp = _configPath + ".tmp";
                File.WriteAllLines(temp, lines.ToArray());
                if (File.Exists(_configPath))
                {
                    File.Replace(temp, _configPath, null);
                }
                else
                {
                    File.Move(temp, _configPath);
                }
            }
            catch (Exception)
            {
                _suppressConfigSave = true;
            }
        }

        private string Get(string key)
        {
            string value;
            return _config.TryGetValue(key, out value) ? value ?? string.Empty : string.Empty;
        }
    }
}

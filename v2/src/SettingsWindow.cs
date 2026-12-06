using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace WhaleGirl
{
    /// <summary>Interaction options panel: one toggle per behaviour, applied immediately.</summary>
    internal sealed class SettingsWindow : Window
    {
        private readonly InteractionOptions _options;
        private readonly Action _changed;

        public SettingsWindow(InteractionOptions options, Action changed, Rect anchor)
        {
            _options = options;
            _changed = changed;

            Title = "DeepSeek Whale Girl Options";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = null;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Width = 340;
            Height = Math.Min(632, Math.Max(320, SystemParameters.WorkArea.Height - 60));
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            Build();
            PlaceNear(anchor);

            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                }
            };
        }

        private void Build()
        {
            StackPanel stack = new StackPanel();

            Grid header = new Grid();
            header.MouseLeftButtonDown += delegate { DragMove(); };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel titles = new StackPanel();
            titles.Children.Add(Text("互动选项", 14, Palette.TextPrimary, FontWeights.SemiBold));
            TextBlock subtitle = Text("改完立刻生效，自动保存", 11, Palette.TextMuted, FontWeights.Normal);
            subtitle.Margin = new Thickness(0, 2, 0, 0);
            titles.Children.Add(subtitle);
            Grid.SetColumn(titles, 0);
            header.Children.Add(titles);

            Button close = new Button();
            close.Content = "✕";
            close.Width = 22;
            close.Height = 22;
            close.FontSize = 11;
            close.Foreground = Palette.TextMuted;
            close.Background = Brushes.Transparent;
            close.BorderThickness = new Thickness(0);
            close.Cursor = Cursors.Hand;
            close.Click += delegate { Close(); };
            Grid.SetColumn(close, 1);
            header.Children.Add(close);
            stack.Children.Add(header);

            Border line = new Border();
            line.Height = 1;
            line.Background = Palette.Separator;
            line.Margin = new Thickness(0, 9, 0, 6);
            stack.Children.Add(line);

            AddToggle(stack, "点击说话", "点一下她说一句", delegate { return _options.ClickSpeech; },
                delegate(bool v) { _options.ClickSpeech = v; });
            AddToggle(stack, "待机小动作", "偶尔挥手、蹦跳、张望或原地跑两步", delegate { return _options.IdleActions; },
                delegate(bool v) { _options.IdleActions = v; });
            AddToggle(stack, "桌面漫游", "收起面板后，偶尔自己走到屏幕另一边", delegate { return _options.AutoRoam; },
                delegate(bool v) { _options.AutoRoam = v; });
            AddToggle(stack, "音效", "水滴、扣费、提醒和到账提示音", delegate { return _options.Sound; },
                delegate(bool v) { _options.Sound = v; });
            AddToggle(stack, "悬停放大", "鼠标移上去时变大一点", delegate { return _options.HoverScale; },
                delegate(bool v) { _options.HoverScale = v; });
            AddToggle(stack, "视线跟随", "16 个方向跟着光标转", delegate { return _options.GazeFollow; },
                delegate(bool v) { _options.GazeFollow = v; });
            AddToggle(stack, "拖动奔跑", "拖动时按方向播放跑步动作", delegate { return _options.DragRun; },
                delegate(bool v) { _options.DragRun = v; });
            AddToggle(stack, "贴边吸附", "拖到屏幕边缘自动吸住并转身", delegate { return _options.EdgeSnap; },
                delegate(bool v) { _options.EdgeSnap = v; });
            AddToggle(stack, "按压回弹", "按住压扁、松手弹回", delegate { return _options.PressBounce; },
                delegate(bool v) { _options.PressBounce = v; });
            AddToggle(stack, "双击摸头", "累计亲密度，显示在面板底行", delegate { return _options.Petting; },
                delegate(bool v) { _options.Petting = v; });
            AddToggle(stack, "滚轮切指标", "滚轮切换面板上的主数字", delegate { return _options.WheelMetric; },
                delegate(bool v) { _options.WheelMetric = v; });
            AddToggle(stack, "余额预警", "余额低于下面数值时提醒", delegate { return _options.BalanceAlert; },
                delegate(bool v) { _options.BalanceAlert = v; });
            AddToggle(stack, "预算提醒", "今日花费超过预算时提醒", delegate { return _options.BudgetAlert; },
                delegate(bool v) { _options.BudgetAlert = v; });
            AddToggle(stack, "峰谷切换提醒", "高峰转空闲时说一句，方便把任务挪到半价时段",
                delegate { return _options.PeakNotice; },
                delegate(bool v) { _options.PeakNotice = v; });
            AddToggle(stack, "账单台词", "新账单或失败时说一句（默认关，避免吵）",
                delegate { return _options.EventSpeech; },
                delegate(bool v) { _options.EventSpeech = v; });

            Border line2 = new Border();
            line2.Height = 1;
            line2.Background = Palette.Separator;
            line2.Margin = new Thickness(0, 8, 0, 8);
            stack.Children.Add(line2);

            Grid budget = new Grid();
            budget.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            budget.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock budgetLabel = Text("今日预算（美元）", 12.5, Palette.TextPrimary, FontWeights.Normal);
            budgetLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(budgetLabel, 0);
            budget.Children.Add(budgetLabel);

            TextBox box = new TextBox();
            box.Width = 88;
            box.FontSize = 12.5;
            box.FontFamily = Palette.MonoFont;
            box.Foreground = Palette.TextPrimary;
            box.Background = Palette.FieldBg;
            box.BorderBrush = Palette.PanelBorder;
            box.BorderThickness = new Thickness(1);
            box.Padding = new Thickness(6, 4, 6, 4);
            box.TextAlignment = TextAlignment.Right;
            box.Text = _options.DailyBudget.ToString("0.##", CultureInfo.InvariantCulture);
            box.TextChanged += delegate
            {
                double value;
                if (double.TryParse(box.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out value) && value > 0)
                {
                    _options.DailyBudget = value;
                    _changed();
                }
            };
            Grid.SetColumn(box, 1);
            budget.Children.Add(box);
            stack.Children.Add(budget);

            Border frame = new Border();
            frame.Background = Palette.PanelBg;
            frame.BorderBrush = Palette.PanelBorder;
            frame.BorderThickness = new Thickness(1);
            frame.CornerRadius = new CornerRadius(8);
            frame.Padding = new Thickness(14, 11, 14, 14);
            // 13 toggles plus the budget field used to be clipped on 125% displays and on
            // short screens; scroll instead of relying on the panel fitting
            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = stack;
            frame.Child = scroll;
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.Color = Colors.Black;
            shadow.BlurRadius = 22;
            shadow.ShadowDepth = 4;
            shadow.Direction = 270;
            shadow.Opacity = 0.5;
            frame.Effect = shadow;
            Content = frame;
        }

        private void AddToggle(Panel host, string label, string hint, Func<bool> get, Action<bool> set)
        {
            CheckBox box = new CheckBox();
            box.IsChecked = get();
            box.Foreground = Palette.TextPrimary;
            box.FontFamily = Palette.UiFont;
            box.FontSize = 12.5;
            box.VerticalContentAlignment = VerticalAlignment.Center;
            box.Margin = new Thickness(0, 3, 0, 3);

            StackPanel content = new StackPanel();
            content.Children.Add(Text(label, 12.5, Palette.TextPrimary, FontWeights.Normal));
            TextBlock note = Text(hint, 10.5, Palette.TextMuted, FontWeights.Normal);
            note.Margin = new Thickness(0, 1, 0, 0);
            content.Children.Add(note);
            box.Content = content;

            box.Checked += delegate { set(true); _changed(); };
            box.Unchecked += delegate { set(false); _changed(); };
            host.Children.Add(box);
        }

        private static TextBlock Text(string value, double size, Brush brush, FontWeight weight)
        {
            TextBlock block = new TextBlock();
            block.Text = value;
            block.FontSize = size;
            block.Foreground = brush;
            block.FontWeight = weight;
            block.FontFamily = Palette.UiFont;
            return block;
        }

        private void PlaceNear(Rect anchor)
        {
            Rect work = SystemParameters.WorkArea;
            double left = anchor.Left - Width - 14;
            if (left < work.Left + 8)
            {
                left = anchor.Right + 14;
            }
            left = Math.Max(work.Left + 8, Math.Min(left, work.Right - Width - 8));
            double top = Math.Max(work.Top + 8, Math.Min(anchor.Top, work.Bottom - Height - 8));
            Left = left;
            Top = top;
        }
    }
}

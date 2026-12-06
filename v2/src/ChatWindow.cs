using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace WhaleGirl
{
    /// <summary>Chat panel. Talks to the configured OpenAI-compatible endpoint and keeps
    /// the whale girl's answers grounded in the cc-switch usage numbers.</summary>
    internal sealed class ChatWindow : Window
    {
        private const int MaxHistory = 16;

        private readonly ChatSettings _settings;
        private readonly Func<UsageSnapshot> _snapshot;
        private readonly List<ChatMessage> _history = new List<ChatMessage>();

        private StackPanel _messages;
        private ScrollViewer _scroll;
        private TextBox _input;
        private Button _sendButton;
        private Border _statusDot;
        private bool _busy;

        public ChatWindow(ChatSettings settings, Func<UsageSnapshot> snapshot, Rect anchor)
        {
            _settings = settings;
            _snapshot = snapshot;

            Title = "DeepSeek Whale Girl Chat";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = null;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Width = 380;
            Height = 470;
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
            StackPanel body = new StackPanel();

            Grid header = new Grid();
            header.Background = Brushes.Transparent;
            header.MouseLeftButtonDown += delegate { DragMove(); };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titles = new StackPanel();
            TextBlock title = Text("DeepSeek 鲸鱼娘", 14, Palette.TextPrimary, FontWeights.SemiBold);
            titles.Children.Add(title);
            string origin = _settings.Origin.Length > 0 ? _settings.Origin : "未配置";
            string subtitleText = origin + (_settings.Model.Length > 0 ? " · " + _settings.Model : string.Empty);
            TextBlock subtitle = Text(subtitleText, 11, Palette.TextMuted, FontWeights.Normal);
            subtitle.TextTrimming = TextTrimming.CharacterEllipsis;
            subtitle.Margin = new Thickness(0, 2, 0, 0);
            titles.Children.Add(subtitle);
            titles.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(titles, 0);
            header.Children.Add(titles);

            Grid right = new Grid();
            right.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            right.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _statusDot = new Border();
            _statusDot.Width = 8;
            _statusDot.Height = 8;
            _statusDot.CornerRadius = new CornerRadius(4);
            _statusDot.Background = _settings.Ready ? Palette.StateOk : Palette.StateBad;
            _statusDot.VerticalAlignment = VerticalAlignment.Center;
            _statusDot.Margin = new Thickness(0, 0, 10, 0);
            Grid.SetColumn(_statusDot, 0);
            right.Children.Add(_statusDot);

            Button close = new Button();
            close.Content = "✕";
            close.Width = 22;
            close.Height = 22;
            close.FontSize = 11;
            close.Foreground = Palette.TextMuted;
            close.Background = Brushes.Transparent;
            close.BorderThickness = new Thickness(0);
            close.Cursor = Cursors.Hand;
            close.ToolTip = "关闭";
            close.Click += delegate { Close(); };
            Grid.SetColumn(close, 1);
            right.Children.Add(close);
            right.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right, 1);
            header.Children.Add(right);
            body.Children.Add(header);

            body.Children.Add(Line());

            _messages = new StackPanel();
            _messages.Margin = new Thickness(0, 4, 0, 4);
            _scroll = new ScrollViewer();
            _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _scroll.Height = 320;
            _scroll.Content = _messages;
            _scroll.PanningMode = PanningMode.VerticalOnly;
            body.Children.Add(_scroll);

            body.Children.Add(Line());

            Grid compose = new Grid();
            compose.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            compose.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _input = new TextBox();
            _input.FontSize = 13;
            _input.FontFamily = Palette.UiFont;
            _input.Foreground = Palette.TextPrimary;
            _input.Background = Palette.FieldBg;
            _input.CaretBrush = Palette.AccentBlue;
            _input.BorderBrush = Palette.PanelBorder;
            _input.BorderThickness = new Thickness(1);
            _input.Padding = new Thickness(8, 6, 8, 6);
            _input.MaxLength = 2000;
            _input.VerticalContentAlignment = VerticalAlignment.Center;
            _input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    Send();
                }
            };
            Grid.SetColumn(_input, 0);
            compose.Children.Add(_input);

            _sendButton = new Button();
            _sendButton.Content = "发送";
            _sendButton.FontSize = 12.5;
            _sendButton.FontFamily = Palette.UiFont;
            _sendButton.Foreground = Palette.TextPrimary;
            _sendButton.Background = Palette.FieldBg;
            _sendButton.BorderBrush = Palette.PanelBorder;
            _sendButton.BorderThickness = new Thickness(1);
            _sendButton.Padding = new Thickness(14, 6, 14, 6);
            _sendButton.Margin = new Thickness(8, 0, 0, 0);
            _sendButton.Cursor = Cursors.Hand;
            _sendButton.Click += delegate { Send(); };
            Grid.SetColumn(_sendButton, 1);
            compose.Children.Add(_sendButton);
            body.Children.Add(compose);

            Border frame = new Border();
            frame.Background = Palette.PanelBg;
            frame.BorderBrush = Palette.PanelBorder;
            frame.BorderThickness = new Thickness(1);
            frame.CornerRadius = new CornerRadius(8);
            frame.Padding = new Thickness(13, 10, 13, 11);
            frame.Child = body;
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.Color = Colors.Black;
            shadow.BlurRadius = 22;
            shadow.ShadowDepth = 4;
            shadow.Direction = 270;
            shadow.Opacity = 0.5;
            frame.Effect = shadow;
            Content = frame;

            Loaded += delegate
            {
                Greet();
                _input.Focus();
            };
        }

        private static Border Line()
        {
            Border line = new Border();
            line.Height = 1;
            line.Background = Palette.Separator;
            line.Margin = new Thickness(0, 9, 0, 9);
            return line;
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
            double top = Math.Max(work.Top + 8, Math.Min(anchor.Bottom - Height, work.Bottom - Height - 8));
            Left = left;
            Top = top;
        }

        private void Greet()
        {
            UsageSnapshot snap = _snapshot();
            string line;
            if (snap != null && snap.Ok)
            {
                line = "我在。今天跑了 " + snap.TodayRequests.ToString("N0") + " 次请求，花了 " +
                       Money(snap.TodayCost) + "。想问什么？";
            }
            else
            {
                line = "我在。用量库暂时读不到，不过聊天还能用。";
            }
            AppendBubble(line, false, false);
        }

        private void Send()
        {
            if (_busy)
            {
                return;
            }
            string text = _input.Text.Trim();
            if (text.Length == 0)
            {
                return;
            }
            _input.Clear();

            AppendBubble(text, true, false);
            _history.Add(new ChatMessage("user", text));
            Trim();

            TextBlock waiting = (TextBlock)((Border)AppendBubble("…", false, false)).Child;
            DoubleAnimation pulse = new DoubleAnimation(1.0, 0.25, TimeSpan.FromMilliseconds(650));
            pulse.AutoReverse = true;
            pulse.RepeatBehavior = RepeatBehavior.Forever;
            waiting.BeginAnimation(OpacityProperty, pulse);
            Border pending = (Border)waiting.Parent;

            _busy = true;
            _sendButton.IsEnabled = false;
            _sendButton.Opacity = 0.55;
            ScrollToEnd();

            string prompt = BuildSystemPrompt();
            List<ChatMessage> payload = new List<ChatMessage>(_history);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string error;
                string reply = ChatClient.Send(_settings, payload, prompt, out error);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _messages.Children.Remove(pending);
                    if (reply != null)
                    {
                        _history.Add(new ChatMessage("assistant", reply));
                        AppendBubble(reply, false, false);
                    }
                    else
                    {
                        AppendBubble(error, false, true);
                    }
                    _busy = false;
                    _sendButton.IsEnabled = true;
                    _sendButton.Opacity = 1.0;
                    ScrollToEnd();
                    _input.Focus();
                }));
            });
        }

        private void Trim()
        {
            while (_history.Count > MaxHistory)
            {
                _history.RemoveAt(0);
            }
        }

        private Border AppendBubble(string text, bool fromUser, bool isError)
        {
            TextBlock body = Text(text, 13, isError ? Palette.StateBad : (fromUser ? Brushes.White : Palette.TextPrimary),
                FontWeights.Normal);
            body.TextWrapping = TextWrapping.Wrap;
            body.MaxWidth = 236;

            Border bubble = new Border();
            bubble.Background = fromUser ? Palette.UserBubble : Palette.FieldBg;
            bubble.BorderBrush = fromUser ? Palette.UserBubble : Palette.PanelBorder;
            bubble.BorderThickness = new Thickness(1);
            bubble.CornerRadius = new CornerRadius(8);
            bubble.Padding = new Thickness(10, 7, 10, 7);
            bubble.Margin = new Thickness(fromUser ? 48 : 0, 0, fromUser ? 0 : 48, 7);
            bubble.HorizontalAlignment = fromUser ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            bubble.Child = body;
            bubble.Opacity = 0;
            _messages.Children.Add(bubble);

            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150));
            bubble.BeginAnimation(OpacityProperty, fade);
            return bubble;
        }

        private void ScrollToEnd()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                _scroll.ScrollToEnd();
            }));
        }

        /// <summary>Keeps her grounded: the current cc-switch numbers ride along with every turn.</summary>
        private string BuildSystemPrompt()
        {
            StringBuilder prompt = new StringBuilder();
            prompt.Append("你是「DeepSeek 鲸鱼娘」，一只住在用户 Windows 桌面右下角的小助手。");
            prompt.Append("说话简短亲切，一次 1~3 句，除非用户要求展开。");
            prompt.Append("你能读到用户的 cc-switch 用量账本，只依据下面的数字回答，不要编造：\n");

            UsageSnapshot snap = _snapshot();
            if (snap != null && snap.Ok)
            {
                prompt.Append("- 供应商/模型: ").Append(snap.ProviderName).Append(" / ").Append(
                    snap.Model.Length > 0 ? snap.Model : snap.LastModel).Append('\n');
                prompt.Append("- 今日: ").Append(snap.TodayRequests).Append(" 次请求，花费 ")
                    .Append(Money(snap.TodayCost))
                    .Append("，输入 ").Append(snap.TodayInput).Append(" tokens，输出 ")
                    .Append(snap.TodayOutput).Append(" tokens，缓存读取 ")
                    .Append(snap.TodayCacheRead).Append('\n');
                prompt.Append("- 本月: ").Append(snap.MonthRequests).Append(" 次，")
                    .Append(Money(snap.MonthCost)).Append('\n');
                prompt.Append("- 累计: ").Append(snap.TotalRequests).Append(" 次，")
                    .Append(Money(snap.TotalCost)).Append('\n');
                prompt.Append("- 最近 7 天花费: ");
                for (int i = 0; i < 7; i++)
                {
                    prompt.Append(snap.WeekDay[i].ToString("MM-dd", CultureInfo.InvariantCulture))
                        .Append('=').Append(Money(snap.WeekCost[i])).Append(' ');
                }
                prompt.Append('\n');
            }
            else
            {
                prompt.Append("- 用量数据当前不可用，如果用户问到用量，就说读不到 cc-switch 的数据库。\n");
            }
            return prompt.ToString();
        }

        private const double UsdToCny = 7.2;

        private static string Money(double value)
        {
            double cny = value * UsdToCny;
            return "¥" + cny.ToString(cny < 1 ? "F3" : "F2", CultureInfo.InvariantCulture);
        }
    }
}

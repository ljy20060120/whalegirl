using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace WhaleGirl
{
    /// <summary>
    /// The drill-down the panel has no room for: today's price-bracket split, the top
    /// sessions, the last two weeks, and a CSV export of the raw ledger.
    /// </summary>
    internal sealed class DetailsWindow : Window
    {
        private readonly string _dbPath;
        private readonly Func<UsageSnapshot> _reload;
        private readonly Func<double, string> _money;
        private readonly StackPanel _content = new StackPanel();
        private readonly TextBlock _status = new TextBlock();
        private UsageSnapshot _snap;

        public DetailsWindow(UsageSnapshot snap, string dbPath, Func<UsageSnapshot> reload,
            Func<double, string> money, Rect anchor)
        {
            _snap = snap;
            _dbPath = dbPath;
            _reload = reload;
            _money = money;

            Title = "DeepSeek 鲸鱼娘 · 用量详情";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = null;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Width = 396;
            Height = Math.Min(620, Math.Max(360, SystemParameters.WorkArea.Height - 70));
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            Build();
            Render();
            PlaceNear(anchor);

            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                    return;
                }
                if (e.Key == Key.F5)
                {
                    Reload();
                }
            };
        }

        public void UpdateSnapshot(UsageSnapshot snap)
        {
            _snap = snap;
            Render();
        }

        private void Build()
        {
            StackPanel stack = new StackPanel();

            Grid header = new Grid();
            header.MouseLeftButtonDown += delegate { DragMove(); };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel titles = new StackPanel();
            titles.Children.Add(Text("用量详情", 15, Palette.TextPrimary, FontWeights.SemiBold));
            TextBlock subtitle = Text("峰谷收益 · 会话榜 · 近 14 天", 11, Palette.TextMuted, FontWeights.Normal);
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
            line.Margin = new Thickness(0, 9, 0, 8);
            stack.Children.Add(line);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = _content;
            stack.Children.Add(scroll);

            _status.FontSize = 11;
            _status.Foreground = Palette.TextMuted;
            _status.TextWrapping = TextWrapping.Wrap;
            _status.Margin = new Thickness(0, 8, 0, 0);
            _status.Visibility = Visibility.Collapsed;
            stack.Children.Add(_status);

            Border frame = new Border();
            frame.Background = Palette.PanelBg;
            frame.BorderBrush = Palette.PanelBorder;
            frame.BorderThickness = new Thickness(1);
            frame.CornerRadius = new CornerRadius(8);
            frame.Padding = new Thickness(15, 12, 15, 14);
            frame.Child = stack;
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.Color = Colors.Black;
            shadow.BlurRadius = 24;
            shadow.ShadowDepth = 5;
            shadow.Direction = 270;
            shadow.Opacity = 0.5;
            frame.Effect = shadow;
            Content = frame;
        }

        private void Render()
        {
            _content.Children.Clear();

            if (_snap == null || !_snap.Ok)
            {
                _content.Children.Add(Text("账本读不出来：", 12.5, Palette.StateBad, FontWeights.SemiBold));
                _content.Children.Add(Text(_snap == null ? "没有数据" : _snap.Error, 11.5,
                    Palette.TextMuted, FontWeights.Normal));
                AddButtons();
                return;
            }

            // ---- price bracket split
            Section("峰谷收益");
            double saving = _snap.PeakCostToday / 2.0;
            Row("今日高峰", _money(_snap.PeakCostToday) + " · " + _snap.PeakRequestsToday + " 次", false);
            Row("今日空闲", _money(_snap.OffPeakCostToday) + " · " + _snap.OffPeakRequestsToday + " 次", false);
            Border divider = new Border();
            divider.Height = 1;
            divider.Background = Palette.Separator;
            divider.Margin = new Thickness(0, 5, 0, 5);
            _content.Children.Add(divider);
            Row("全挪到空闲可省", _money(saving), true);
            Hint("官方价差：空闲 = 高峰半价；节假日与周末全天按空闲计（见 holidays.txt）。");

            // ---- today's sessions
            Section("今日会话 Top 5");
            if (_snap.TopSessions.Count == 0)
            {
                Hint("今天还没有会话记录。");
            }
            foreach (SessionRow session in _snap.TopSessions)
            {
                Grid row = new Grid();
                row.Margin = new Thickness(0, 3, 0, 0);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock id = Text(session.ShortId + "…", 11.5, Palette.TextMuted, FontWeights.Normal);
                id.FontFamily = Palette.MonoFont;
                Grid.SetColumn(id, 0);
                row.Children.Add(id);

                TextBlock count = Text(session.Requests + " 次 · " +
                    (session.AvgLatencyMs > 0
                        ? (session.AvgLatencyMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "s"
                        : "—"), 11.5, Palette.TextMuted, FontWeights.Normal);
                Grid.SetColumn(count, 1);
                row.Children.Add(count);

                TextBlock cost = Text(_money(session.Cost), 12, Palette.TextPrimary, FontWeights.SemiBold);
                cost.FontFamily = Palette.MonoFont;
                cost.TextAlignment = TextAlignment.Right;
                Grid.SetColumn(cost, 2);
                row.Children.Add(cost);
                _content.Children.Add(row);
            }

            // ---- last 14 days
            Section("近 14 天");
            double max = 0.001;
            foreach (DayRow day in _snap.RecentDays)
            {
                if (day.Cost > max)
                {
                    max = day.Cost;
                }
            }
            foreach (DayRow day in _snap.RecentDays)
            {
                Grid row = new Grid();
                row.Margin = new Thickness(0, 2, 0, 0);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });

                TextBlock date = Text(day.Day.ToString("MM-dd", CultureInfo.InvariantCulture), 11.5,
                    day.Day.Date == DateTime.Today ? Palette.AccentAmber : Palette.TextMuted, FontWeights.Normal);
                date.FontFamily = Palette.MonoFont;
                Grid.SetColumn(date, 0);
                row.Children.Add(date);

                Border track = new Border();
                track.Height = 5;
                track.CornerRadius = new CornerRadius(2);
                track.Background = Palette.Separator;
                track.VerticalAlignment = VerticalAlignment.Center;
                track.Margin = new Thickness(2, 0, 10, 0);

                Border fill = new Border();
                fill.Height = 5;
                fill.CornerRadius = new CornerRadius(2);
                fill.HorizontalAlignment = HorizontalAlignment.Left;
                fill.Background = day.Cost > 0 ? Palette.AccentBlueSoft : Brushes.Transparent;
                fill.Width = day.Cost > 0 ? Math.Max(3, 120 * day.Cost / max) : 0;
                track.Child = fill;
                Grid.SetColumn(track, 1);
                row.Children.Add(track);

                TextBlock amount = Text(day.Cost > 0 ? _money(day.Cost) + " · " + day.Requests : "—",
                    11.5, day.Cost > 0 ? Palette.TextPrimary : Palette.TextMuted, FontWeights.Normal);
                amount.TextAlignment = TextAlignment.Right;
                Grid.SetColumn(amount, 2);
                row.Children.Add(amount);
                _content.Children.Add(row);
            }

            // ---- provenance + actions
            string stamp = _snap.LastUnix > 0
                ? DateTimeOffset.FromUnixTimeSeconds(_snap.LastUnix).ToLocalTime()
                    .ToString("yyyy-MM-dd HH:mm")
                : "无";
            Hint("数据源：" + (_snap.SourceLabel.Length > 0 ? _snap.SourceLabel : "cc-switch") +
                 " · 最后一条记录 " + stamp + " · F5 刷新");
            AddButtons();
        }

        private void AddButtons()
        {
            WrapPanel buttons = new WrapPanel();
            buttons.Margin = new Thickness(0, 10, 0, 0);
            buttons.Children.Add(Button("刷新", delegate { Reload(); }));
            buttons.Children.Add(Button("导出近 14 天 CSV", delegate { Export(); }));
            buttons.Children.Add(Button("打开导出目录", delegate { OpenExportFolder(); }));
            _content.Children.Add(buttons);
        }

        private void Reload()
        {
            try
            {
                UsageSnapshot fresh = _reload();
                _snap = fresh;
                Render();
            }
            catch (Exception ex)
            {
                _status.Text = "刷新失败：" + ex.Message;
                _status.Foreground = Palette.StateBad;
                _status.Visibility = Visibility.Visible;
            }
        }

        private void Export()
        {
            try
            {
                int rows;
                string path = UsageExport.Csv(_dbPath, 14, out rows);
                _status.Text = "已导出 " + rows + " 行 → " + path;
                _status.Foreground = Palette.StateOk;
            }
            catch (Exception ex)
            {
                _status.Text = "导出失败：" + ex.Message;
                _status.Foreground = Palette.StateBad;
            }
            _status.Visibility = Visibility.Visible;
        }

        private void OpenExportFolder()
        {
            try
            {
                string dir = UsageExport.ExportDirectory();
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "\"" + dir + "\"",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _status.Text = "打不开目录：" + ex.Message;
                _status.Foreground = Palette.StateBad;
                _status.Visibility = Visibility.Visible;
            }
        }

        private void Section(string title)
        {
            TextBlock label = Text(title, 12.5, Palette.AccentBlue, FontWeights.SemiBold);
            label.Margin = new Thickness(0, _content.Children.Count == 0 ? 0 : 14, 0, 4);
            _content.Children.Add(label);
        }

        private void Hint(string text)
        {
            TextBlock block = Text(text, 10.5, Palette.TextMuted, FontWeights.Normal);
            block.TextWrapping = TextWrapping.Wrap;
            block.Margin = new Thickness(0, 4, 0, 0);
            _content.Children.Add(block);
        }

        private void Row(string label, string value, bool highlight)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 2, 0, 0);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock caption = Text(label, 12, highlight ? Palette.TextPrimary : Palette.TextMuted,
                highlight ? FontWeights.SemiBold : FontWeights.Normal);
            caption.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(caption, 0);
            row.Children.Add(caption);

            TextBlock content = Text(value, highlight ? 14 : 12.5,
                highlight ? Palette.StateOk : Palette.TextPrimary,
                highlight ? FontWeights.SemiBold : FontWeights.Normal);
            content.FontFamily = Palette.MonoFont;
            content.TextAlignment = TextAlignment.Right;
            Grid.SetColumn(content, 1);
            row.Children.Add(content);
            _content.Children.Add(row);
        }

        private Border Button(string label, Action action)
        {
            Border border = new Border();
            border.Background = Palette.FieldBg;
            border.BorderBrush = Palette.PanelBorder;
            border.BorderThickness = new Thickness(1);
            border.CornerRadius = new CornerRadius(5);
            border.Padding = new Thickness(10, 5, 10, 5);
            border.Margin = new Thickness(0, 0, 6, 6);
            border.Cursor = Cursors.Hand;
            TextBlock text = Text(label, 11.5, Palette.TextPrimary, FontWeights.Normal);
            border.Child = text;
            border.MouseLeftButtonUp += delegate
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    _status.Text = ex.Message;
                    _status.Foreground = Palette.StateBad;
                    _status.Visibility = Visibility.Visible;
                }
            };
            border.MouseEnter += delegate
            {
                border.Background = Palette.PanelBorder;
            };
            border.MouseLeave += delegate
            {
                border.Background = Palette.FieldBg;
            };
            return border;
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
            double left = anchor.Right + 14;
            if (left + Width > work.Right - 8)
            {
                left = anchor.Left - Width - 14;
            }
            left = Math.Max(work.Left + 8, Math.Min(left, work.Right - Width - 8));
            double top = Math.Max(work.Top + 8, Math.Min(anchor.Top, work.Bottom - Height - 8));
            Left = left;
            Top = top;
        }
    }
}

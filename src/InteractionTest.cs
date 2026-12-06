using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WhaleGirl
{
    /// <summary>Drives every interaction offscreen and reports pass/fail, so the behaviour
    /// can be verified without an interactive desktop.</summary>
    internal static class InteractionTest
    {
        private static string _step = "setup";
        private static int _pass;
        private static int _fail;
        private static PetWindow _window;

        [STAThread]
        private static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string root = args.Length > 0 ? args[0] : ".";
            try
            {
                Run(root);
            }
            catch (Exception ex)
            {
                Exception cause = ex;
                while (cause.InnerException != null) { cause = cause.InnerException; }
                Console.WriteLine("HARNESS ERROR at step " + _step + ": " + cause.GetType().Name + " - " + cause.Message);
                _fail++;
            }
            Console.WriteLine();
            Console.WriteLine("passed " + _pass + ", failed " + _fail);
            Environment.Exit(_fail == 0 ? 0 : 1);
        }

        private static void Run(string root)
        {
            PetWindow.RootDirectory = root;
            _window = new PetWindow();
            Invoke("OnLoaded", null, null);
            Pump(800);

            FrameworkElement content = (FrameworkElement)_window.Content;
            content.Measure(new Size(268, 566));
            content.Arrange(new Rect(0, 0, 268, 566));
            content.UpdateLayout();

            Border panel = (Border)Get("_panel");
            Grid group = (Grid)Get("_petGroup");

            _step = "1 toggle panel";
            // 1. panel opens and closes
            bool openAtStart = panel.Visibility == Visibility.Visible;
            Invoke("TogglePanel");
            Pump(400);
            bool closed = panel.Visibility == Visibility.Collapsed;
            Invoke("TogglePanel");
            Pump(400);
            bool reopened = panel.Visibility == Visibility.Visible;
            Check("click toggles the usage panel", openAtStart && closed && reopened,
                "open=" + openAtStart + " closed=" + closed + " reopened=" + reopened);

            _step = "2 wheel";
            // 2. mouse wheel cycles the headline metric
            string before = Get("_metric").ToString();
            Invoke("CycleMetric", 1);
            string after = Get("_metric").ToString();
            TextBlock caption = (TextBlock)Get("_todayCaption");
            Check("wheel switches the headline", before == "TodayCost" && after == "TodayTokens" &&
                caption.Text.StartsWith("今日 token"), before + " -> " + after + " / " + caption.Text);

            _step = "3 bar click";
            // 3. clicking a chart bar pins that day, clicking again releases it
            Invoke("OnBarClick", 3);
            TextBlock big = (TextBlock)Get("_todayCost");
            bool pinned = Get("_metric").ToString() == "PickedDay" && (int)Get("_pickedDay") == 3;
            string pinnedText = big.Text;
            Invoke("OnBarClick", 3);
            bool released = Get("_metric").ToString() == "TodayCost";
            Check("bar click pins one day", pinned && released,
                "pinned=" + pinned + " text=" + pinnedText + " released=" + released);

            _step = "4 pet";
            // 4. double click pets her
            int petsBefore = (int)Get("_pets");
            int childrenBefore = ((Canvas)Get("_stage")).Children.Count;
            Invoke("Pet");
            int petsAfter = (int)Get("_pets");
            int childrenAfter = ((Canvas)Get("_stage")).Children.Count;
            Check("double click pets her", petsAfter == petsBefore + 1 && childrenAfter > childrenBefore,
                "pets " + petsBefore + " -> " + petsAfter + ", floats " + childrenBefore + " -> " + childrenAfter);

            _step = "5 hover";
            // 5. hovering reveals the chat bubble button
            Button chat = (Button)Get("_chatButton");
            bool hiddenWhileIdle = !chat.IsHitTestVisible;
            Invoke("SetHover", true);
            Pump(200);
            bool shownOnHover = chat.IsHitTestVisible;
            Invoke("SetHover", false);
            Pump(200);
            bool hiddenAgain = !chat.IsHitTestVisible;
            Check("hover reveals the chat button", hiddenWhileIdle && shownOnHover && hiddenAgain,
                "idle=" + hiddenWhileIdle + " hover=" + shownOnHover + " leave=" + hiddenAgain);

            _step = "6 snap";
            // 6. side edges snap, and she flips to face back inside
            Rect work = SystemParameters.WorkArea;
            _window.Left = work.Right - _window.Width - 8;
            _window.Top = work.Bottom - _window.Height - 120;
            Invoke("EndMove");
            bool snappedRight = Math.Abs(_window.Left - (work.Right - _window.Width)) < 0.6;
            bool flipped = Math.Abs((double)Get("_mirrorTarget") + 1.0) < 0.01;
            Check("right edge snaps and mirrors", snappedRight && flipped,
                "left=" + _window.Left + " target=" + Get("_mirrorTarget"));

            _window.Left = work.Left + 8;
            Invoke("EndMove");
            bool snappedLeft = Math.Abs(_window.Left - work.Left) < 0.6;
            bool unflipped = Math.Abs((double)Get("_mirrorTarget") - 1.0) < 0.01;
            Check("left edge snaps and flips back", snappedLeft && unflipped,
                "left=" + _window.Left + " target=" + Get("_mirrorTarget"));

            _step = "7 run cycle";
            // 7. dragging plays the run cycle that matches the direction
            Dictionary<string, BitmapSource[]> sprites =
                (Dictionary<string, BitmapSource[]>)Get("_sprites");
            Set("_moving", true);
            Set("_faceRight", true);
            Pump(450);
            Image pet = (Image)Get("_pet");
            bool runningRight = Array.IndexOf(sprites["runright"], pet.Source) >= 0;
            Set("_faceRight", false);
            Pump(450);
            bool runningLeft = Array.IndexOf(sprites["runleft"], pet.Source) >= 0;
            Set("_moving", false);
            Check("drag runs toward the drag direction", runningRight && runningLeft,
                "right=" + runningRight + " left=" + runningLeft);

            _step = "8 one shot";
            // 8. one shot animation plays then returns to idle
            Invoke("PlayOneShot", "failed");
            Image frame = (Image)Get("_pet");
            bool startedAtA = ReferenceEquals(frame.Source, sprites["failed"][0]);
            Pump(2600);
            bool backToIdle = Get("_oneShot") == null && Get("_state").ToString() == "idle" &&
                Array.IndexOf(sprites["idle"], frame.Source) >= 0;
            Check("one shot animation returns to idle", startedAtA && backToIdle,
                "startedAtA=" + startedAtA + " backToIdle=" + backToIdle);

            _step = "9 gaze";
            // 9. gaze follows the cursor across the atlas
            BitmapSource[] looks = (BitmapSource[])Get("_lookFrames");
            double artLeft = (double)Static("PetLeft");
            double artWidth = (double)Static("PetWidth");
            double artTop = (double)Static("PetTop");
            double artHeight = (double)Static("PetHeight");
            Point origin = new Point(0, 0);
            DpiScale unit = new DpiScale(1.0, 1.0);
            int centerX = (int)(artLeft + artWidth / 2.0);
            int centerY = (int)(artTop + artHeight * 0.35);
            MethodInfo look = typeof(PetWindow).GetMethod("LookFrameFor",
                BindingFlags.NonPublic | BindingFlags.Instance);
            int up = Index(look.Invoke(_window, new object[] { origin, unit,
                new System.Drawing.Point(centerX, centerY - 200) }), looks);
            int right = Index(look.Invoke(_window, new object[] { origin, unit,
                new System.Drawing.Point(centerX + 200, centerY) }), looks);
            int down = Index(look.Invoke(_window, new object[] { origin, unit,
                new System.Drawing.Point(centerX, centerY + 200) }), looks);
            int left = Index(look.Invoke(_window, new object[] { origin, unit,
                new System.Drawing.Point(centerX - 200, centerY) }), looks);
            object tooFar = look.Invoke(_window, new object[] { origin, unit,
                new System.Drawing.Point(centerX + 4000, centerY) });
            Check("gaze maps the cursor onto 16 directions",
                up == 0 && right == 4 && down == 8 && left == 12 && tooFar == null,
                "up=" + up + " right=" + right + " down=" + down + " left=" + left +
                " tooFar=" + (tooFar == null ? "none" : "look"));

            _step = "10 peak badge";
            // 10. peak / idle billing badge
            Invoke("RenderPeakBadge");
            Border badge = (Border)Get("_peakBadge");
            TextBlock badgeText = (TextBlock)Get("_peakText");
            Check("peak hours badge", badge.Visibility == Visibility.Visible &&
                (badgeText.Text == "高峰" || badgeText.Text == "空闲"), badgeText.Text);

            _step = "11 balance";
            // 11. balance row renders the live value
            BalanceInfo balance = new BalanceInfo();
            balance.Ok = true;
            balance.Currency = "CNY";
            balance.Total = 4.64;
            balance.LowThreshold = 5.0;
            Set("_balance", balance);
            Invoke("RenderBalance");
            TextBlock balanceText = (TextBlock)Get("_balanceText");
            Check("balance row shows the value", balanceText.Text == "¥4.64", balanceText.Text);

            _step = "12 layout";
            // 12. the panel never covers her
            double panelBottom = Canvas.GetTop(panel) + panel.ActualHeight;
            double petTop = Canvas.GetTop(group);
            Check("panel does not overlap the character", panelBottom + 8 < petTop,
                "panelBottom=" + panelBottom.ToString("F1") + " petTop=" + petTop.ToString("F1"));

            _step = "13 speech";
            InteractionOptions options = (InteractionOptions)Get("_options");
            Border speech = (Border)Get("_speech");
            TextBlock speechText = (TextBlock)Get("_speechText");
            options.ClickSpeech = true;
            speech.Visibility = Visibility.Collapsed;
            Invoke("SpeakOnClick");
            bool spoke = speech.Visibility == Visibility.Visible && speechText.Text.Length > 0;
            Check("click makes her talk", spoke, "line=" + speechText.Text);

            _step = "14 speech off";
            options.ClickSpeech = false;
            speech.Visibility = Visibility.Collapsed;
            speechText.Text = string.Empty;
            Invoke("SpeakOnClick");
            Check("speech toggle silences her", speech.Visibility == Visibility.Collapsed &&
                speechText.Text.Length == 0, "visibility=" + speech.Visibility);
            options.ClickSpeech = true;

            _step = "15 wheel toggle";
            options.WheelMetric = false;
            Set("_metric", Enum.Parse(typeof(PetWindow).GetNestedType("Metric", BindingFlags.NonPublic), "TodayCost"));
            Invoke("CycleMetric", 1);
            string blocked = Get("_metric").ToString();
            options.WheelMetric = true;
            Invoke("CycleMetric", 1);
            string allowed = Get("_metric").ToString();
            Check("wheel toggle gates the metric switch", blocked == "TodayCost" && allowed == "TodayTokens",
                "off=" + blocked + " on=" + allowed);

            _step = "16 snap toggle";
            options.EdgeSnap = false;
            _window.Left = work.Left + 8;
            Invoke("EndMove");
            bool stayedFree = Math.Abs(_window.Left - work.Left) > 1.0;
            options.EdgeSnap = true;
            _window.Left = work.Left + 8;
            Invoke("EndMove");
            bool snappedNow = Math.Abs(_window.Left - work.Left) < 0.6;
            Check("snap toggle gates edge snapping", stayedFree && snappedNow,
                "free=" + stayedFree + " snapped=" + snappedNow);

            _step = "17 drag toggle";
            options.DragRun = false;
            Set("_moving", true);
            Set("_faceRight", true);
            Pump(400);
            bool idledWhileDragging = Array.IndexOf(sprites["runright"], pet.Source) < 0 &&
                Array.IndexOf(sprites["runleft"], pet.Source) < 0;
            options.DragRun = true;
            Pump(400);
            bool ranWhileDragging = Array.IndexOf(sprites["runright"], pet.Source) >= 0;
            Set("_moving", false);
            Check("drag toggle gates the run cycle", idledWhileDragging && ranWhileDragging,
                "off=idle:" + idledWhileDragging + " on=run:" + ranWhileDragging);

            _step = "18 budget alert";
            options.BudgetAlert = true;
            options.DailyBudget = 0.01;
            Set("_budgetAlertDate", string.Empty);
            speech.Visibility = Visibility.Collapsed;
            Invoke("CheckBudget", Get("_snap"));
            bool fired = (string)Get("_budgetAlertDate") == DateTime.Now.ToString("yyyy-MM-dd") &&
                speech.Visibility == Visibility.Visible;
            Check("budget alert fires once", fired, "line=" + speechText.Text);
            options.DailyBudget = 1.0;

            _step = "19 balance alert";
            options.BalanceAlert = true;
            options.Sound = false;
            BalanceInfo low = new BalanceInfo();
            low.Ok = true;
            low.Currency = "CNY";
            low.Total = 1.20;
            low.LowThreshold = 5.0;
            Set("_balance", low);
            Set("_balanceAlerted", false);
            Set("_lastBalanceTotal", 1.20);
            speech.Visibility = Visibility.Collapsed;
            Invoke("CheckBalanceAlerts", false);
            bool warned = (bool)Get("_balanceAlerted") && speech.Visibility == Visibility.Visible;
            Check("low balance warning", warned, "line=" + speechText.Text);

            _step = "20 tone";
            bool toneOk = true;
            try
            {
                Tone.Press();
                Tone.Billing();
                Tone.Alert();
                Tone.Arrival();
            }
            catch (Exception)
            {
                toneOk = false;
            }
            Check("sound effects do not throw", toneOk, "4 blips rendered");

            _step = "21 options window";
            Invoke("OpenSettings");
            object settingsWindow = Get("_settingsWindow");
            bool windowOk = settingsWindow != null;
            if (windowOk)
            {
                ((Window)settingsWindow).Close();
            }
            Check("interaction options window opens", windowOk, windowOk ? "created" : "null");

            _window.Close();
        }

        // ------------------------------------------------------------- plumbing

        private static void Check(string label, bool ok, string detail)
        {
            Console.WriteLine((ok ? "PASS  " : "FAIL  ") + label + "   [" + detail + "]");
            if (ok)
            {
                _pass++;
            }
            else
            {
                _fail++;
            }
        }

        private static FieldInfo Info(string name)
        {
            Type type = typeof(PetWindow);
            while (type != null)
            {
                FieldInfo field = type.GetField(name,
                    BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    return field;
                }
                type = type.BaseType;
            }
            throw new MissingFieldException(name);
        }

        private static object Get(string name)
        {
            return Info(name).GetValue(_window);
        }

        private static object Static(string name)
        {
            return typeof(PetWindow).GetField(name,
                BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        }

        private static int Index(object frame, BitmapSource[] set)
        {
            return frame == null ? -1 : Array.IndexOf(set, frame);
        }

        private static void Set(string name, object value)
        {
            Info(name).SetValue(_window, value);
        }

        private static object Invoke(string name, params object[] args)
        {
            int wanted = args == null ? 0 : args.Length;
            foreach (MethodInfo method in typeof(PetWindow).GetMethods(
                BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (method.Name == name && method.GetParameters().Length == wanted)
                {
                    return method.Invoke(_window, args);
                }
            }
            throw new MissingMethodException("PetWindow." + name + "/" + wanted);
        }

        private static void Pump(int milliseconds)
        {
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher.CurrentDispatcher);
            timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
            timer.Tick += delegate { frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }
    }
}

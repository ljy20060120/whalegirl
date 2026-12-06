using System;
using System.Collections.Generic;
using System.Globalization;

namespace WhaleGirl
{
    /// <summary>Every optional behaviour the pet can do, persisted in config.ini under opt_*.</summary>
    internal sealed class InteractionOptions
    {
        public bool ClickSpeech = true;
        public bool IdleActions = true;
        public bool AutoRoam = true;
        public bool HoverScale = true;
        public bool GazeFollow = true;
        public bool DragRun = true;
        public bool EdgeSnap = true;
        public bool PressBounce = true;
        public bool Petting = true;
        public bool WheelMetric = true;
        public bool Sound = true;
        public bool BalanceAlert = true;
        public bool BudgetAlert = true;
        public bool PeakNotice = true;
        public bool EventSpeech;
        public double DailyBudget = 1.0;

        public static InteractionOptions From(Func<string, string> get)
        {
            InteractionOptions options = new InteractionOptions();
            options.ClickSpeech = Flag(get, "opt_click_speech", true);
            options.IdleActions = Flag(get, "opt_idle_actions", true);
            options.AutoRoam = Flag(get, "opt_auto_roam", true);
            options.HoverScale = Flag(get, "opt_hover_scale", true);
            options.GazeFollow = Flag(get, "opt_gaze", true);
            options.DragRun = Flag(get, "opt_drag_run", true);
            options.EdgeSnap = Flag(get, "opt_edge_snap", true);
            options.PressBounce = Flag(get, "opt_press_bounce", true);
            options.Petting = Flag(get, "opt_petting", true);
            options.WheelMetric = Flag(get, "opt_wheel", true);
            options.Sound = Flag(get, "opt_sound", true);
            options.BalanceAlert = Flag(get, "opt_balance_alert", true);
            options.BudgetAlert = Flag(get, "opt_budget_alert", true);
            options.PeakNotice = Flag(get, "opt_peak_notice", true);
            options.EventSpeech = Flag(get, "opt_event_speech", false);

            double budget;
            if (double.TryParse(get("daily_budget"), NumberStyles.Any, CultureInfo.InvariantCulture,
                out budget) && budget > 0)
            {
                options.DailyBudget = budget;
            }
            return options;
        }

        public Dictionary<string, string> ToConfig()
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            map["opt_click_speech"] = Bit(ClickSpeech);
            map["opt_idle_actions"] = Bit(IdleActions);
            map["opt_auto_roam"] = Bit(AutoRoam);
            map["opt_hover_scale"] = Bit(HoverScale);
            map["opt_gaze"] = Bit(GazeFollow);
            map["opt_drag_run"] = Bit(DragRun);
            map["opt_edge_snap"] = Bit(EdgeSnap);
            map["opt_press_bounce"] = Bit(PressBounce);
            map["opt_petting"] = Bit(Petting);
            map["opt_wheel"] = Bit(WheelMetric);
            map["opt_sound"] = Bit(Sound);
            map["opt_balance_alert"] = Bit(BalanceAlert);
            map["opt_budget_alert"] = Bit(BudgetAlert);
            map["opt_peak_notice"] = Bit(PeakNotice);
            map["opt_event_speech"] = Bit(EventSpeech);
            map["daily_budget"] = DailyBudget.ToString("0.####", CultureInfo.InvariantCulture);
            return map;
        }

        public string Describe()
        {
            int on = 0;
            foreach (KeyValuePair<string, string> pair in ToConfig())
            {
                if (pair.Value == "1")
                {
                    on++;
                }
            }
            return on + " 项已开启";
        }

        private static string Bit(bool value)
        {
            return value ? "1" : "0";
        }

        private static bool Flag(Func<string, string> get, string key, bool fallback)
        {
            string raw = get(key);
            if (raw.Length == 0)
            {
                return fallback;
            }
            return raw != "0";
        }
    }
}

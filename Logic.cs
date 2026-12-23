// Plain logic for the window: what the choices mean, the texts that follow from them and the
// colour maths. No Windows Forms here, so tests/LogicTests.cs can run it.
// C# 5 only (the compiler that ships with Windows).

using System;
using System.Drawing;
using System.Globalization;

namespace StayAwake
{
    // A session that "Restart to update" hands to the new version: until when (UTC, or null for
    // until stopped), what the screen does and since when it runs (UTC, or null when the
    // version that handed it on did not say).
    internal sealed class ResumeState
    {
        public DateTime? EndUtc;
        public int Screen;
        public DateTime? StartUtc;
    }

    internal static class AwakeLogic
    {
        // "Keep awake" choices, in the order of the dropdown.
        public const int UntilStopped = 0;
        public const int Timed = 1;
        public static readonly string[] KeepAwakeChoices = { "Until stopped", "For a set time" };

        // "Screen" choices, in the order of the dropdown.
        public const int ScreenTimeout = 0;
        public const int ScreenOffNow = 1;
        public const int ScreenOn = 2;
        public static readonly string[] ScreenChoices = { "Turn off after normal time-out", "Turn off now", "Keep screen on" };

        public static TimeSpan Duration(int hours, int minutes)
        {
            return new TimeSpan(hours, minutes, 0);
        }

        // Start needs at least one minute when a set time is chosen. Stop is always possible.
        public static bool CanStart(bool active, int keepAwake, int hours, int minutes)
        {
            return active || keepAwake != Timed || Duration(hours, minutes).TotalMinutes >= 1;
        }

        public static string Clock(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
        }

        // The big line in the window.
        public static string BigText(bool active, DateTime now, DateTime startTime, DateTime? endTime)
        {
            if (!active) return "Off";
            if (endTime.HasValue) return Clock(endTime.Value - now) + " left";
            return "On for " + Clock(now - startTime);
        }

        // The line under it while off.
        public static string IdleDetail(int keepAwake, int hours, int minutes)
        {
            return keepAwake == Timed && Duration(hours, minutes).TotalMinutes < 1
                ? "Choose at least 1 minute."
                : "Normal power settings apply.";
        }

        // When a set time ends, in local time: the time alone for an end later today, with the
        // date in front for an end on another day (a set time can be up to 999 hours). The spaces
        // in it do not break, so a line never ends between the date and the time.
        public static string EndText(DateTime end, DateTime now)
        {
            return end.ToString(end.Date == now.Date ? "t" : "g").Replace(' ', '\u00A0');
        }

        // What Windows is asked for while the app is on (SetThreadExecutionState): always
        // "keep the PC awake, until told otherwise", and the screen too for "Keep screen on".
        public const uint EsSystemRequired = 0x00000001;
        public const uint EsDisplayRequired = 0x00000002;
        public const uint EsContinuous = 0x80000000;

        public static uint ExecutionFlags(int screen)
        {
            return EsContinuous | EsSystemRequired | (screen == ScreenOn ? EsDisplayRequired : 0);
        }

        // Stop and exit: nothing is asked any more, normal power settings apply.
        public const uint ReleaseFlags = EsContinuous;

        // A set time is over once its end is reached. Until stopped (no end) never is.
        public static bool IsOver(DateTime? endUtc, DateTime nowUtc)
        {
            return endUtc.HasValue && nowUtc >= endUtc.Value;
        }

        // A click on a dropdown right after its list closed is the click that closed it. Both
        // numbers are Environment.TickCount, which starts again from its lowest number after 49.7
        // days: the difference is counted without a sign, so it stays right for an app that runs
        // for weeks.
        public const int ReopenGuardMs = 250;

        public static bool ClosedJustNow(int nowTicks, int closedAtTicks)
        {
            return unchecked((uint)(nowTicks - closedAtTicks)) < ReopenGuardMs;
        }

        // The keys a duration field takes: 0 to 9 only. Other digits (Arabic-Indic, full-width)
        // are not numbers to TypedNumber, so they are not typed either.
        public static bool IsPlainDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        // The line under it while on. endTime and now are local time.
        public static string ActiveDetail(int screen, DateTime? endTime, DateTime now)
        {
            string what = screen == ScreenOn ? "PC and screen kept on"
                : screen == ScreenOffNow ? "PC kept awake, screen turned off"
                : "PC kept awake, screen follows normal time-out";
            if (endTime.HasValue) return what + ". Until " + EndText(endTime.Value, now) + ".";
            return what + ". Runs until you press Stop.";
        }

        // The text of the tray icon, in the window's own words (Off, On, until stopped).
        // endTime and now are local time.
        public static string TrayTip(bool active, DateTime? endTime, DateTime now)
        {
            string tip = active
                ? (endTime.HasValue ? "Stay Awake: on until " + EndText(endTime.Value, now) : "Stay Awake: on until stopped")
                : "Stay Awake: off";
            // Windows shows at most 63 characters.
            return tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        // What is typed in a duration field: the number, kept inside the field's range, so 90
        // in the minutes field is 59 and not its first digit. Null (the field keeps the value
        // it had) while the field is empty or holds something that is not a plain number.
        public static int? TypedNumber(string text, int minimum, int maximum)
        {
            int v;
            if (!OnlyDigits(text, 9) || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out v)) return null;
            return Math.Max(minimum, Math.Min(maximum, v));
        }

        // The end of a set time is kept in UTC; the "Until ..." texts show it in local time.
        public static DateTime? LocalEnd(DateTime? endUtc)
        {
            if (!endUtc.HasValue) return null;
            return endUtc.Value.ToLocalTime();
        }

        // "Restart to update" starts the new version with "--resume <end> <screen> <start>": the
        // end as UTC ticks (0 for until stopped), the number of the screen choice and the start
        // as UTC ticks. Versions up to 2.2.2 hand on the end and the screen choice only.
        public const string ResumeSwitch = "--resume";
        public const int MaxResumeHours = 1000;

        public static string ResumeArguments(DateTime? endUtc, int screen, DateTime startUtc)
        {
            long ticks = endUtc.HasValue ? endUtc.Value.Ticks : 0;
            return ResumeSwitch + " " + ticks.ToString(CultureInfo.InvariantCulture) + " " + screen.ToString(CultureInfo.InvariantCulture)
                + " " + startUtc.Ticks.ToString(CultureInfo.InvariantCulture);
        }

        // Reads those arguments again. Null (start as Off) unless the end and the screen choice
        // are plain numbers, the screen choice exists and the end is in the future and at most
        // 1000 hours away. The start is optional: one that is missing, not a plain number or in
        // the future is left out, and the session is carried on all the same.
        public static ResumeState ParseResume(string[] args, DateTime nowUtc)
        {
            if (args == null) return null;
            int at = Array.IndexOf(args, ResumeSwitch);
            if (at < 0 || at + 2 >= args.Length) return null;
            string end = args[at + 1], mode = args[at + 2];
            if (!OnlyDigits(end, 19) || !OnlyDigits(mode, 1)) return null;
            long ticks;
            if (!long.TryParse(end, NumberStyles.None, CultureInfo.InvariantCulture, out ticks)) return null;
            int screen = mode[0] - '0';
            if (screen >= ScreenChoices.Length) return null;
            var state = new ResumeState { Screen = screen };
            if (ticks != 0)
            {
                if (ticks <= nowUtc.Ticks || ticks > nowUtc.AddHours(MaxResumeHours).Ticks) return null;
                state.EndUtc = new DateTime(ticks, DateTimeKind.Utc);
            }
            long startTicks;
            if (at + 3 < args.Length && OnlyDigits(args[at + 3], 19)
                && long.TryParse(args[at + 3], NumberStyles.None, CultureInfo.InvariantCulture, out startTicks)
                && startTicks > 0 && startTicks <= nowUtc.Ticks)
                state.StartUtc = new DateTime(startTicks, DateTimeKind.Utc);
            return state;
        }

        // The set time of a session that runs from start to end, in whole minutes: what the
        // Duration fields show after "Restart to update".
        public static TimeSpan SetTime(DateTime startUtc, DateTime endUtc)
        {
            double minutes = Math.Round((endUtc - startUtc).TotalMinutes);
            return minutes <= 0 ? TimeSpan.Zero : TimeSpan.FromMinutes(minutes);
        }

        // "Restart to update" always starts the new version with "--restarted", followed by the
        // session to carry on with when one is running. The switch tells the new copy that the
        // copy that started it is on its way out.
        public const string RestartedSwitch = "--restarted";
        public const int RestartWaitMs = 10 * 1000;

        // inTray: the window is hidden, so the new version opens without its window too.
        public static string RestartArguments(bool active, DateTime? endUtc, int screen, DateTime startUtc, bool inTray)
        {
            return RestartedSwitch + (inTray ? " " + TraySwitch : "") + (active ? " " + ResumeArguments(endUtc, screen, startUtc) : "");
        }

        // "--tray": open without the window, with only the tray icon. Windows starts the app this
        // way at sign-in.
        public const string TraySwitch = "--tray";

        public static bool StartsInTray(string[] args)
        {
            return args != null && Array.IndexOf(args, TraySwitch) >= 0;
        }

        // "Start automatically when opened". A restart to update is not opening the app: it carries
        // on with the running session, or stays Off.
        public static bool StartsWhenOpened(bool setting, string[] args)
        {
            return setting && (args == null || Array.IndexOf(args, RestartedSwitch) < 0);
        }

        // The setting cards get lower when the window would otherwise be higher than the screen.
        public static int CardHeight(int windowHeight, int screenHeight, int normal, int compact)
        {
            return windowHeight > screenHeight ? compact : normal;
        }

        // Where the top of the window goes so that its bottom stays on the screen.
        public static int TopThatFits(int top, int height, int screenTop, int screenBottom)
        {
            return top + height <= screenBottom ? top : Math.Max(screenTop, screenBottom - height);
        }

        // Only one Stay Awake runs at a time. How long a copy that has just started waits for
        // the running one to go away: not at all when a person starts it (it shows the running
        // one's window instead), and up to 10 seconds after "Restart to update", because the
        // previous version is still closing then.
        public static int InstanceWaitMs(string[] args)
        {
            if (args == null) return 0;
            return Array.IndexOf(args, RestartedSwitch) >= 0 || Array.IndexOf(args, ResumeSwitch) >= 0 ? RestartWaitMs : 0;
        }

        private static bool OnlyDigits(string s, int maxLength)
        {
            if (string.IsNullOrEmpty(s) || s.Length > maxLength) return false;
            foreach (char c in s) if (c < '0' || c > '9') return false;
            return true;
        }

        // The update notice. saved: the new version is downloaded next to the app and can be
        // installed. Not saved: it can only be downloaded from the release page.
        public static string UpdateMessage(string version, bool saved)
        {
            return "Version " + version + (saved ? " is ready to install." : " is available.");
        }

        public static string UpdateButton(bool saved) { return saved ? "Restart" : "Download"; }

        public static string UpdateButtonName(bool saved) { return saved ? "Restart to update" : "Download update"; }

        public static string UpdateMenuText(string version, bool saved)
        {
            return (saved ? "Restart to update to " : "Download version ") + version;
        }

        public static string UpdateBalloon(string version, bool saved)
        {
            return saved
                ? "Version " + version + " is ready. It installs when you exit, or right-click this icon and choose Restart to update."
                : "Version " + version + " is available. Right-click this icon and choose Download version " + version + ".";
        }

        public static string VersionText(Version version)
        {
            return "Version " + version.ToString(3);
        }

        // Up and Down in a dropdown: one step, stopping at the first and the last choice.
        public static int Step(int index, int delta, int count)
        {
            if (count <= 0) return 0;
            return Math.Max(0, Math.Min(count - 1, index + delta));
        }
    }

    // The app's entry in Windows' list of startup apps (the Run key of the registry).
    internal static class SignInLogic
    {
        public static string Command(string exePath)
        {
            return "\"" + exePath + "\" " + AwakeLogic.TraySwitch;
        }

        // The program in an entry that Command made; null for anything else.
        public static string ExePath(string command)
        {
            if (string.IsNullOrEmpty(command) || command[0] != '"') return null;
            int end = command.IndexOf('"', 1);
            return end > 1 ? command.Substring(1, end - 1) : null;
        }

        // approved: what Windows remembers about the entry (the StartupApproved key). An odd first
        // byte means that it was turned off in Settings > Apps > Startup or in Task Manager. An
        // entry for a copy of the app in another folder is not this app's.
        public static bool IsOn(string command, byte[] approved, string exePath)
        {
            if (!string.Equals(ExePath(command), exePath, StringComparison.OrdinalIgnoreCase) || exePath == null) return false;
            return approved == null || approved.Length == 0 || (approved[0] & 1) == 0;
        }
    }

    internal static class ColorLogic
    {
        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        private static double Channel(int value)
        {
            double c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        // Relative luminance and contrast ratio as WCAG defines them (1 to 21).
        public static double Luminance(Color c)
        {
            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        public static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        // Moves a fill colour away from the text colour, in small steps, until the text on it
        // reaches the wanted contrast. The Windows accent can be any colour (yellow, for example).
        public static Color ReadableFill(Color fill, Color text, double wanted)
        {
            Color target = Luminance(text) > 0.5 ? Color.Black : Color.White;
            Color c = fill;
            for (int i = 1; i <= 20 && Contrast(c, text) < wanted; i++)
                c = Mix(fill, target, i / 20f);
            return c;
        }
    }

    // The colours of the window, light or dark: Fluent 2 tokens, flattened onto the card and app
    // backgrounds because WinForms has no alpha blending between controls.
    internal sealed class Palette
    {
        public Color App, Hero, Card, CardStroke;
        public Color Control, ControlHover, ControlPressed, ControlDisabled, ControlStroke, ControlStrokeBottom, ControlStrokeStrong, InputActive;
        public Color ButtonStroke;
        public Color Fg1, Fg2, FgDisabled, FgHover;
        public Color Accent, AccentHover, AccentPressed, OnAccent;
        public Color SuccessFill, SuccessStroke, SuccessIcon;
        public Color Flyout, FlyoutStroke, SubtleHover, SubtleSelected;

        private static Color Hex(string hex) { return ColorTranslator.FromHtml(hex); }

        // accentBase is the Windows accent colour (Settings > Personalization > Colors).
        public static Palette For(bool dark, Color accentBase)
        {
            var p = new Palette();
            if (dark)
            {
                p.App = Hex("#202020"); p.Hero = Hex("#2B2B2B"); p.Card = Hex("#2B2B2B"); p.CardStroke = Hex("#3D3D3D");
                p.Control = Hex("#2B2B2B"); p.ControlHover = Hex("#343434"); p.ControlPressed = Hex("#262626");
                p.ControlDisabled = Hex("#2B2B2B"); p.ControlStroke = Hex("#3D3D3D"); p.ControlStrokeBottom = Hex("#5C5C5C");
                p.ControlStrokeStrong = Hex("#C8C8C8"); p.InputActive = Hex("#1F1F1F"); p.ButtonStroke = Hex("#5C5C5C");
                p.Fg1 = Hex("#FFFFFF"); p.Fg2 = Hex("#C8C8C8"); p.FgDisabled = Hex("#7A7A7A");
                p.OnAccent = Color.Black;
                p.Accent = ColorLogic.ReadableFill(ColorLogic.Mix(accentBase, Color.White, 0.45f), p.OnAccent, 4.5);
                p.SuccessFill = Hex("#052505"); p.SuccessStroke = Hex("#107C10"); p.SuccessIcon = Hex("#54B054");
                p.Flyout = Hex("#2C2C2C"); p.FlyoutStroke = Hex("#494949"); p.SubtleHover = Hex("#393939");
            }
            else
            {
                p.App = Hex("#F3F3F3"); p.Hero = Hex("#FFFFFF"); p.Card = Hex("#FBFBFB"); p.CardStroke = Hex("#E0E0E0");
                p.Control = Hex("#FFFFFF"); p.ControlHover = Hex("#F5F5F5"); p.ControlPressed = Hex("#EFEFEF");
                p.ControlDisabled = Hex("#F5F5F5"); p.ControlStroke = Hex("#E0E0E0"); p.ControlStrokeBottom = Hex("#C7C7C7");
                p.ControlStrokeStrong = Hex("#5C5C5C"); p.InputActive = Hex("#FFFFFF"); p.ButtonStroke = Hex("#C7C7C7");
                p.Fg1 = Hex("#242424"); p.Fg2 = Hex("#5C5C5C"); p.FgDisabled = Hex("#A0A0A0");
                p.OnAccent = Color.White;
                p.Accent = ColorLogic.ReadableFill(ColorLogic.Mix(accentBase, Color.Black, 0.15f), p.OnAccent, 4.5);
                p.SuccessFill = Hex("#F1FAF1"); p.SuccessStroke = Hex("#9FD89F"); p.SuccessIcon = Hex("#107C10");
                p.Flyout = Hex("#F9F9F9"); p.FlyoutStroke = Hex("#C4C4C4"); p.SubtleHover = Hex("#EDEDED");
            }
            // Hover and pressed move away from the text colour, so the text stays readable.
            p.AccentHover = ColorLogic.Mix(p.Accent, dark ? Color.White : Color.Black, 0.10f);
            p.AccentPressed = ColorLogic.Mix(p.Accent, dark ? Color.White : Color.Black, 0.18f);
            p.SubtleSelected = ColorLogic.Mix(p.Flyout, p.SubtleHover, 0.6f);
            p.FgHover = p.Fg1;
            return p;
        }

        // A Windows contrast theme (Settings > Accessibility): only the theme's own colours.
        public static Palette HighContrast(Color back, Color text, Color highlight, Color onHighlight, Color disabled)
        {
            var p = new Palette();
            p.App = p.Hero = p.Card = p.SuccessFill = p.Flyout = p.SubtleSelected = back;
            p.Control = p.ControlHover = p.ControlPressed = p.ControlDisabled = p.InputActive = back;
            p.CardStroke = p.ControlStroke = p.ControlStrokeBottom = p.ControlStrokeStrong = p.ButtonStroke = text;
            p.SuccessStroke = p.SuccessIcon = p.FlyoutStroke = text;
            p.Fg1 = p.Fg2 = text;
            p.FgDisabled = disabled;
            p.Accent = p.AccentHover = p.AccentPressed = p.SubtleHover = highlight;
            p.OnAccent = p.FgHover = onHighlight;
            return p;
        }
    }
}

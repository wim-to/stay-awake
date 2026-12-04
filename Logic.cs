// Plain logic for the window: what the choices mean, the texts that follow from them and the
// colour maths. No Windows Forms here, so tests/LogicTests.cs can run it.
// C# 5 only (the compiler that ships with Windows).

using System;
using System.Drawing;

namespace StayAwake
{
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

        // The line under it while on.
        public static string ActiveDetail(int screen, DateTime? endTime)
        {
            string what = screen == ScreenOn ? "PC and screen kept on"
                : screen == ScreenOffNow ? "PC kept awake, screen turned off"
                : "PC kept awake, screen follows normal time-out";
            if (endTime.HasValue) return string.Format("{0}. Until {1:t}.", what, endTime.Value);
            return what + ". Runs until you press Stop.";
        }

        public static string TrayTip(bool active, DateTime? endTime)
        {
            string tip = active
                ? (endTime.HasValue ? "Stay Awake: active until " + endTime.Value.ToString("t") : "Stay Awake: active (unlimited)")
                : "Stay Awake: idle";
            // Windows shows at most 63 characters.
            return tip.Length > 63 ? tip.Substring(0, 63) : tip;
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
        public Color Fg1, Fg2, FgDisabled;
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
            return p;
        }
    }
}

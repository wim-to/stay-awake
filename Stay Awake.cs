// Stay Awake: keeps Windows awake for a set or unlimited time, with the screen kept on or turned off.
// Build: build.cmd  (uses the C# compiler that ships with Windows / .NET Framework 4.x, so C# 5 only)
//
// The look follows Fluent 2 (Windows 11), like the other Windows apps (Time Tracker, Planner):
// Segoe UI Variable, 4 px corners on controls and 8 px on cards, the Windows accent colour,
// and light or dark following the Windows setting. See DESIGN.md.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace StayAwake
{
    internal static class Native
    {
        [Flags]
        public enum ExecutionState : uint
        {
            SystemRequired = 0x00000001,
            DisplayRequired = 0x00000002,
            Continuous = 0x80000000
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern ExecutionState SetThreadExecutionState(ExecutionState esFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public const uint WM_SYSCOMMAND = 0x0112;
        public const int SC_MONITORPOWER = 0xF170;
        public const int MONITOR_OFF = 2;

        // Dark title bar: attribute 20 on Windows 10 20H1 and later, 19 on older builds.
        public static void SetDarkTitleBar(IntPtr hwnd, bool dark)
        {
            int on = dark ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, 20, ref on, 4) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref on, 4);
        }

        // Windows 11 rounded corners for popups such as the tray menu (DWMWCP_ROUNDSMALL).
        public static void SetSmallRoundCorners(IntPtr hwnd)
        {
            int pref = 3;
            try { DwmSetWindowAttribute(hwnd, 33, ref pref, 4); } catch (DllNotFoundException) { }
        }
    }

    // Fluent 2 colour tokens, the same values as Time Tracker's index.css, flattened onto the
    // card and app backgrounds because WinForms has no alpha blending between controls.
    internal static class Theme
    {
        public static bool Dark;
        public static float Scale = 1f;

        public static Color App, Card, CardStroke;
        public static Color Control, ControlHover, ControlPressed, ControlDisabled, ControlStroke, ControlStrokeStrong, InputActive;
        public static Color Fg1, Fg2, Fg3, FgDisabled;
        public static Color Accent, OnAccent, Success;
        public static Color Flyout, FlyoutStroke, SubtleHover;

        // Start is green and Stop is red whatever the accent, as in Time Tracker.
        public static readonly Color Start = Hex("#047857");
        public static readonly Color StartHover = Hex("#065F46");
        public static readonly Color StartPressed = Hex("#064E3B");
        public static readonly Color Stop = Hex("#C42B1C");
        public static readonly Color StopHover = Hex("#A82315");
        public static readonly Color StopPressed = Hex("#8E1D11");

        public static Font Body, BodyStrong, Caption, TitleLarge;

        public static int S(float px) { return (int)Math.Round(px * Scale); }

        public static Color Hex(string hex) { return ColorTranslator.FromHtml(hex); }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static void Load()
        {
            Dark = ReadDword(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0;
            Color accentBase = Hex("#0078D4");
            int abgr = ReadDword(@"Software\Microsoft\Windows\DWM", "AccentColor", -1);
            if (abgr != -1) accentBase = Color.FromArgb(abgr & 0xFF, (abgr >> 8) & 0xFF, (abgr >> 16) & 0xFF);

            if (Dark)
            {
                App = Hex("#202020"); Card = Hex("#282828"); CardStroke = Hex("#3A3A3A");
                Control = Hex("#363636"); ControlHover = Hex("#3C3C3C"); ControlPressed = Hex("#2F2F2F");
                ControlDisabled = Hex("#323232"); ControlStroke = Hex("#424242"); ControlStrokeStrong = Hex("#9A9A9A");
                InputActive = Hex("#1F1F1F");
                Fg1 = Hex("#FFFFFF"); Fg2 = Hex("#CFCFCF"); Fg3 = Hex("#A0A0A0"); FgDisabled = Hex("#767676");
                Accent = Mix(accentBase, Color.White, 0.45f); OnAccent = Color.Black; Success = Hex("#6CCB5F");
                Flyout = Hex("#2C2C2C"); FlyoutStroke = Hex("#494949"); SubtleHover = Hex("#393939");
            }
            else
            {
                App = Hex("#F3F3F3"); Card = Hex("#FBFBFB"); CardStroke = Hex("#E5E5E5");
                Control = Hex("#FEFEFE"); ControlHover = Hex("#F6F6F6"); ControlPressed = Hex("#F0F0F0");
                ControlDisabled = Hex("#F5F5F5"); ControlStroke = Hex("#E0E0E0"); ControlStrokeStrong = Hex("#8A8A8A");
                InputActive = Hex("#FFFFFF");
                Fg1 = Hex("#1A1A1A"); Fg2 = Hex("#5C5C5C"); Fg3 = Hex("#696969"); FgDisabled = Hex("#A0A0A0");
                Accent = Mix(accentBase, Color.Black, 0.15f); OnAccent = Color.White; Success = Hex("#0F7B0F");
                Flyout = Hex("#F9F9F9"); FlyoutStroke = Hex("#C4C4C4"); SubtleHover = Hex("#EDEDED");
            }

            if (Body == null)
            {
                // Fluent type ramp: Body 14px, Body Strong 14px semibold, Caption 12px, Title Large 28px semibold.
                string text = FamilyOr("Segoe UI Variable Text", "Segoe UI");
                Body = new Font(text, 10.5f);
                Caption = new Font(text, 9f);
                BodyStrong = new Font(FamilyOr("Segoe UI Semibold", "Segoe UI"), 10.5f);
                TitleLarge = new Font(FamilyOr("Segoe UI Semibold", "Segoe UI"), 21f);
            }
        }

        private static string FamilyOr(string wanted, string fallback)
        {
            using (var f = new Font(wanted, 10f))
                return string.Equals(f.Name, wanted, StringComparison.OrdinalIgnoreCase) ? wanted : fallback;
        }

        private static int ReadDword(string key, string name, int fallback)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(key))
                {
                    object v = k == null ? null : k.GetValue(name);
                    return v is int ? (int)v : fallback;
                }
            }
            catch (Exception) { return fallback; }
        }

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // A Fluent card: 8 px corners, card fill and a 1 px stroke.
    internal class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.App);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.S(8)))
            using (var fill = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Theme.CardStroke))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // A Fluent button with 4 px corners. Colours are set per use (Start, Stop).
    internal class FluentButton : Button
    {
        public Color Fill, FillHover, FillPressed, TextColor;
        private bool hover, pressed;

        public FluentButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill = !Enabled ? Theme.ControlDisabled : pressed ? FillPressed : hover ? FillHover : Fill;
            Color text = Enabled ? TextColor : Theme.FgDisabled;
            var rect = new RectangleF(0, 0, Width, Height);
            bool focusRing = Focused && ShowFocusCues;
            if (focusRing)
            {
                // Fluent keyboard focus: a 2 px ring in the primary text colour around the button.
                using (var ring = Theme.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), Theme.S(6)))
                using (var pen = new Pen(Theme.Fg1, 2f))
                    g.DrawPath(pen, ring);
                rect.Inflate(-Theme.S(3), -Theme.S(3));
            }
            using (var path = Theme.Rounded(rect, Theme.S(4)))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            if (!Enabled)
            {
                using (var path = Theme.Rounded(new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1, rect.Height - 1), Theme.S(4)))
                using (var pen = new Pen(Theme.ControlStroke))
                    g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(rect), text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    // A Fluent radio button: a 20 px circle, filled with the accent and a dot when chosen.
    internal class FluentRadio : RadioButton
    {
        private bool hover;

        public FluentRadio()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float d = Theme.S(20);
            float x = 1, y = (Height - d) / 2f;
            var circle = new RectangleF(x, y, d - 1, d - 1);

            if (Checked)
            {
                Color fill = Enabled ? Theme.Accent : Theme.FgDisabled;
                using (var b = new SolidBrush(fill)) g.FillEllipse(b, circle);
                float dot = Theme.S(hover && Enabled ? 12 : 10);
                using (var b = new SolidBrush(Enabled ? Theme.OnAccent : Theme.Card))
                    g.FillEllipse(b, x + (d - 1 - dot) / 2f, y + (d - 1 - dot) / 2f, dot, dot);
            }
            else
            {
                using (var b = new SolidBrush(hover && Enabled ? Theme.ControlHover : Theme.Control)) g.FillEllipse(b, circle);
                using (var p = new Pen(Enabled ? Theme.Fg2 : Theme.FgDisabled)) g.DrawEllipse(p, circle);
            }

            if (Focused && ShowFocusCues)
                using (var p = new Pen(Theme.Fg1, 2f))
                    g.DrawEllipse(p, x - 2, y - 2, d + 3, d + 3);

            var textRect = new Rectangle((int)(d + Theme.S(10)), 0, Width - (int)(d + Theme.S(10)), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Theme.Fg1 : Theme.FgDisabled,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    // A Fluent check box: a 20 px square with 4 px corners, filled with the accent and a tick when on.
    internal class FluentCheck : CheckBox
    {
        private bool hover;

        public FluentCheck()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float d = Theme.S(20);
            float x = 1, y = (Height - d) / 2f;
            var box = new RectangleF(x, y, d - 1, d - 1);

            using (var path = Theme.Rounded(box, Theme.S(4)))
            {
                if (Checked)
                {
                    using (var b = new SolidBrush(Enabled ? Theme.Accent : Theme.FgDisabled)) g.FillPath(b, path);
                    using (var p = new Pen(Enabled ? Theme.OnAccent : Theme.Card, Theme.S(2)))
                    {
                        p.StartCap = p.EndCap = LineCap.Round;
                        p.LineJoin = LineJoin.Round;
                        g.DrawLines(p, new[]
                        {
                            new PointF(x + d * 0.27f, y + d * 0.52f),
                            new PointF(x + d * 0.43f, y + d * 0.68f),
                            new PointF(x + d * 0.73f, y + d * 0.34f)
                        });
                    }
                }
                else
                {
                    using (var b = new SolidBrush(hover && Enabled ? Theme.ControlHover : Theme.Control)) g.FillPath(b, path);
                    using (var p = new Pen(Enabled ? Theme.Fg2 : Theme.FgDisabled)) g.DrawPath(p, path);
                }
            }

            if (Focused && ShowFocusCues)
                using (var path = Theme.Rounded(new RectangleF(x - 2, y - 2, d + 3, d + 3), Theme.S(6)))
                using (var p = new Pen(Theme.Fg1, 2f))
                    g.DrawPath(p, path);

            var textRect = new Rectangle((int)(d + Theme.S(10)), 0, Width - (int)(d + Theme.S(10)), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Theme.Fg1 : Theme.FgDisabled,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    // Settings that last between runs, in HKEY_CURRENT_USER\Software\Stay Awake.
    internal static class Settings
    {
        private const string Key = @"Software\Stay Awake";

        public static bool StartOnOpen
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(Key))
                    {
                        object v = k == null ? null : k.GetValue("StartOnOpen");
                        return v is int && (int)v != 0;
                    }
                }
                catch (Exception) { return false; }
            }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(Key))
                        k.SetValue("StartOnOpen", value ? 1 : 0, RegistryValueKind.DWord);
                }
                catch (Exception) { }
            }
        }
    }

    // A Fluent number box: rounded field, stronger bottom stroke, accent underline while focused.
    // Up and Down (and the mouse wheel) change the value.
    internal class NumberBox : Control
    {
        private readonly TextBox box;
        private int value;
        public int Minimum, Maximum = 99;
        public event EventHandler ValueChanged;

        public NumberBox(string accessibleName)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            box = new TextBox { BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center, AccessibleName = accessibleName, MaxLength = 3 };
            AccessibleName = accessibleName;
            Controls.Add(box);
            box.GotFocus += delegate { Invalidate(); box.SelectAll(); };
            box.LostFocus += delegate { Commit(); Invalidate(); };
            box.TextChanged += delegate
            {
                int v;
                if (int.TryParse(box.Text, out v) && v >= Minimum && v <= Maximum && v != value)
                {
                    value = v;
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            };
            box.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Up) { Value = value + 1; e.Handled = true; box.SelectAll(); }
                else if (e.KeyCode == Keys.Down) { Value = value - 1; e.Handled = true; box.SelectAll(); }
            };
            box.MouseWheel += (s, e) => { if (box.Focused) Value = value + Math.Sign(e.Delta); };
        }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(Minimum, Math.Min(Maximum, value));
                bool changed = v != this.value;
                this.value = v;
                box.Text = v.ToString();
                if (changed && ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        private void Commit() { Value = value; }

        protected override void OnEnabledChanged(EventArgs e) { box.Enabled = Enabled; ApplyColors(); base.OnEnabledChanged(e); }

        public void ApplyColors()
        {
            box.Font = Font;
            box.BackColor = !Enabled ? Theme.ControlDisabled : box.Focused ? Theme.InputActive : Theme.Control;
            box.ForeColor = Enabled ? Theme.Fg1 : Theme.FgDisabled;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int h = box.PreferredHeight;
            box.SetBounds(Theme.S(6), (Height - h) / 2, Width - Theme.S(12), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            box.BackColor = !Enabled ? Theme.ControlDisabled : box.Focused ? Theme.InputActive : Theme.Control;
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = Theme.Rounded(r, Theme.S(4)))
            {
                using (var b = new SolidBrush(box.BackColor)) g.FillPath(b, path);
                using (var p = new Pen(Theme.ControlStroke)) g.DrawPath(p, path);
                if (Enabled)
                {
                    // Bottom stroke: strong at rest, a 2 px accent line while focused.
                    var old = g.Clip;
                    float lineH = box.Focused ? Theme.S(2) : 1;
                    g.SetClip(new RectangleF(0, Height - lineH, Width, lineH));
                    using (var b = new SolidBrush(box.Focused ? Theme.Accent : Theme.ControlStrokeStrong)) g.FillPath(b, path);
                    g.Clip = old;
                }
            }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); box.Focus(); }
    }

    // Tray menu in Fluent style: flyout colours, rounded hover highlight, rounded corners on Windows 11.
    internal class FluentMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Theme.Flyout); }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var p = new Pen(Theme.FlyoutStroke))
                e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(Theme.S(4), 1, e.Item.Width - Theme.S(8), e.Item.Height - 2);
            using (var path = Theme.Rounded(r, Theme.S(4)))
            using (var b = new SolidBrush(Theme.SubtleHover))
                g.FillPath(b, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Fg1 : Theme.FgDisabled;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var p = new Pen(Theme.FlyoutStroke))
                e.Graphics.DrawLine(p, 0, y, e.Item.Width, y);
        }
    }

    public class MainForm : Form
    {
        private readonly Card heroCard;
        private readonly Card optionsCard;
        private readonly Card updateCard;
        private readonly Label lblUpdate;
        private readonly FluentButton btnRestart;
        private readonly ToolStripMenuItem trayUpdate;
        private readonly Updater updater;
        private readonly Label lblBig;
        private readonly Label lblDetail;
        private readonly Label lblKeepAwake;
        private readonly Label lblScreen;
        private readonly Label lblH;
        private readonly Label lblM;
        private readonly FluentRadio rbUnlimited;
        private readonly FluentRadio rbDuration;
        private readonly NumberBox nudHours;
        private readonly NumberBox nudMinutes;
        private readonly FluentRadio rbScreenTimeout;
        private readonly FluentRadio rbScreenOffNow;
        private readonly FluentRadio rbScreenOn;
        private readonly FluentCheck cbStartOnOpen;
        private readonly FluentButton btnStartStop;
        private readonly Timer tick;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu;
        private readonly ToolStripMenuItem trayStartStop;
        private readonly Icon iconIdle;
        private readonly Icon iconActive;
        private readonly Icon trayIdle;
        private readonly Icon trayActive;

        private bool active;
        private DateTime startTime;
        private DateTime? endTime;
        private bool reallyExit;

        public MainForm()
        {
            Text = "Stay Awake";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.Body;

            iconIdle = LoadIcon("icon-idle.ico", Size.Empty);
            iconActive = LoadIcon("icon.ico", Size.Empty);
            trayIdle = LoadIcon("icon-idle.ico", SystemInformation.SmallIconSize);
            trayActive = LoadIcon("icon.ico", SystemInformation.SmallIconSize);
            Icon = iconIdle;

            Func<float, int> S = Theme.S;
            int pad = S(20), inner = S(16), cardW = S(340);

            // Hero card: the state in Title Large, Start or Stop as the card's action, then what it means.
            heroCard = new Card { Location = new Point(pad, pad), Size = new Size(cardW, S(172)) };
            lblBig = new Label { Font = Theme.TitleLarge, Location = new Point(inner, S(14)), Size = new Size(cardW - 2 * inner, S(42)), TextAlign = ContentAlignment.MiddleLeft };
            btnStartStop = new FluentButton { Font = Theme.BodyStrong, Location = new Point(inner, S(64)), Size = new Size(cardW - 2 * inner, S(40)) };
            btnStartStop.Click += delegate { if (active) StopAwake(); else StartAwake(); };
            lblDetail = new Label { Location = new Point(inner, S(114)), Size = new Size(cardW - 2 * inner, S(44)) };
            heroCard.Controls.AddRange(new Control[] { lblBig, btnStartStop, lblDetail });

            // Options card: how long, and what the screen does.
            optionsCard = new Card { Location = new Point(pad, pad + S(172) + S(12)), Size = new Size(cardW, S(296)) };
            int rowW = cardW - 2 * inner;
            lblKeepAwake = new Label { Text = "Keep awake", Font = Theme.BodyStrong, Location = new Point(inner, S(14)), Size = new Size(rowW, S(22)) };
            rbUnlimited = new FluentRadio { Text = "Unlimited (until stopped)", Location = new Point(inner, S(40)), Size = new Size(rowW, S(32)), Checked = true };
            rbDuration = new FluentRadio { Text = "For", Location = new Point(inner, S(74)), Size = new Size(S(70), S(32)) };
            nudHours = new NumberBox("Hours") { Location = new Point(inner + S(72), S(74)), Size = new Size(S(56), S(32)), Minimum = 0, Maximum = 999, Font = Theme.Body };
            lblH = new Label { Text = "h", Location = new Point(inner + S(132), S(74)), Size = new Size(S(20), S(32)), TextAlign = ContentAlignment.MiddleLeft };
            nudMinutes = new NumberBox("Minutes") { Location = new Point(inner + S(154), S(74)), Size = new Size(S(56), S(32)), Minimum = 0, Maximum = 59, Font = Theme.Body };
            lblM = new Label { Text = "min", Location = new Point(inner + S(214), S(74)), Size = new Size(S(40), S(32)), TextAlign = ContentAlignment.MiddleLeft };
            nudHours.Value = 1;
            nudMinutes.Value = 0;

            // The screen options are their own radio group, so they sit in a borderless panel.
            var screenGroup = new Panel { Location = new Point(inner, S(120)), Size = new Size(rowW, S(126)) };
            lblScreen = new Label { Text = "Screen", Font = Theme.BodyStrong, Location = new Point(0, 0), Size = new Size(rowW, S(22)) };
            rbScreenTimeout = new FluentRadio { Text = "Turn off after normal time-out", Location = new Point(0, S(26)), Size = new Size(rowW, S(32)) };
            rbScreenOffNow = new FluentRadio { Text = "Turn off now", Location = new Point(0, S(60)), Size = new Size(rowW, S(32)) };
            rbScreenOn = new FluentRadio { Text = "Keep screen on", Location = new Point(0, S(94)), Size = new Size(rowW, S(32)), Checked = true };
            screenGroup.Controls.AddRange(new Control[] { lblScreen, rbScreenTimeout, rbScreenOffNow, rbScreenOn });

            // Remembered between runs: start keeping awake as soon as the app opens.
            cbStartOnOpen = new FluentCheck { Text = "Start automatically when opened", Location = new Point(inner, S(252)), Size = new Size(rowW, S(32)), Checked = Settings.StartOnOpen };
            cbStartOnOpen.CheckedChanged += delegate { Settings.StartOnOpen = cbStartOnOpen.Checked; };

            optionsCard.Controls.AddRange(new Control[] { lblKeepAwake, rbUnlimited, rbDuration, nudHours, lblH, nudMinutes, lblM, screenGroup, cbStartOnOpen });
            rbDuration.CheckedChanged += delegate { UpdateUi(); };
            nudHours.ValueChanged += delegate { UpdateUi(); };
            nudMinutes.ValueChanged += delegate { UpdateUi(); };
            // Typing in a duration field chooses "For".
            nudHours.Enter += delegate { if (!active) rbDuration.Checked = true; };
            nudMinutes.Enter += delegate { if (!active) rbDuration.Checked = true; };

            // Update card: shown only when a new version is downloaded (Updater.cs).
            updateCard = new Card { Location = new Point(pad, optionsCard.Bottom + S(12)), Size = new Size(cardW, S(104)), Visible = false };
            lblUpdate = new Label { Location = new Point(inner, S(12)), Size = new Size(rowW, S(36)) };
            btnRestart = new FluentButton { Text = "Restart", AccessibleName = "Restart to update", Font = Theme.BodyStrong, Location = new Point(inner, S(52)), Size = new Size(rowW, S(36)) };
            btnRestart.Click += delegate { RestartToUpdate(); };
            updateCard.Controls.AddRange(new Control[] { lblUpdate, btnRestart });

            Controls.AddRange(new Control[] { heroCard, optionsCard, updateCard });
            ClientSize = new Size(cardW + 2 * pad, optionsCard.Bottom + pad);

            tick = new Timer { Interval = 1000 };
            tick.Tick += OnTick;

            // Tray
            menu = new ContextMenuStrip { ShowImageMargin = false, Font = Theme.Body, Renderer = new FluentMenuRenderer(), Padding = new Padding(0, S(4), 0, S(4)) };
            trayStartStop = new ToolStripMenuItem("Start", null, delegate { if (active) StopAwake(); else StartAwake(); });
            menu.Items.Add(new ToolStripMenuItem("Show window", null, delegate { ShowFromTray(); }));
            menu.Items.Add(trayStartStop);
            trayUpdate = new ToolStripMenuItem("Restart to update", null, delegate { RestartToUpdate(); }) { Visible = false };
            menu.Items.Add(trayUpdate);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { reallyExit = true; Close(); }));
            foreach (ToolStripItem item in menu.Items)
                if (item is ToolStripMenuItem) item.Padding = new Padding(S(8), S(5), S(24), S(5));
            menu.HandleCreated += delegate { Native.SetSmallRoundCorners(menu.Handle); };

            tray = new NotifyIcon { Icon = trayIdle, Text = "Stay Awake: idle", Visible = true, ContextMenuStrip = menu };
            tray.DoubleClick += delegate { ShowFromTray(); };

            Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            ApplyTheme();
            UpdateUi();

            updater = new Updater(this, OnUpdateReady);
            updater.Start();

            if (cbStartOnOpen.Checked) StartAwake();
        }

        // A new version is downloaded: offer "Restart"; otherwise it installs when the app exits.
        private void OnUpdateReady(string version)
        {
            lblUpdate.Text = "Version " + version + " is ready to install.";
            trayUpdate.Text = "Restart to update to " + version;
            trayUpdate.Visible = true;
            if (!updateCard.Visible)
            {
                updateCard.Visible = true;
                ClientSize = new Size(ClientSize.Width, updateCard.Bottom + Theme.S(20));
            }
            if (!Visible)
                tray.ShowBalloonTip(3000, "Stay Awake", "Version " + version + " is ready. It installs when you exit, or right-click this icon and choose Restart to update.", ToolTipIcon.Info);
        }

        private void RestartToUpdate()
        {
            if (!updater.InstallAndRestart()) return;
            reallyExit = true;
            Close();
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color) return;
            if (InvokeRequired) { BeginInvoke(new Action(ReloadTheme)); return; }
            ReloadTheme();
        }

        private void ReloadTheme()
        {
            Theme.Load();
            ApplyTheme();
            UpdateUi();
        }

        // Light or dark follows Windows (Settings > Personalization > Colors > app mode).
        private void ApplyTheme()
        {
            BackColor = Theme.App;
            foreach (var card in new[] { heroCard, optionsCard, updateCard })
            {
                card.BackColor = Theme.Card;
                ApplyColors(card);
                card.Invalidate(true);
            }
            if (IsHandleCreated) Native.SetDarkTitleBar(Handle, Theme.Dark);
            menu.Invalidate();
        }

        private static void ApplyColors(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is Label) { c.BackColor = Theme.Card; if (c.ForeColor != Theme.Success) c.ForeColor = Theme.Fg1; }
                else if (c is NumberBox) ((NumberBox)c).ApplyColors();
                else if (c is Panel) { c.BackColor = Theme.Card; ApplyColors(c); }
                c.Invalidate();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.SetDarkTitleBar(Handle, Theme.Dark);
        }

        private TimeSpan ChosenDuration()
        {
            return new TimeSpan(nudHours.Value, nudMinutes.Value, 0);
        }

        private void StartAwake()
        {
            if (rbDuration.Checked)
            {
                var span = ChosenDuration();
                if (span.TotalMinutes < 1) return; // Start is disabled then; this covers the tray item.
                endTime = DateTime.Now + span;
            }
            else
            {
                endTime = null;
            }

            active = true;
            startTime = DateTime.Now;
            ApplyExecutionState();
            tick.Start();
            UpdateUi();

            if (rbScreenOffNow.Checked) TurnScreenOff();
        }

        private void StopAwake()
        {
            active = false;
            endTime = null;
            tick.Stop();
            Native.SetThreadExecutionState(Native.ExecutionState.Continuous); // release
            UpdateUi();
        }

        private void ApplyExecutionState()
        {
            var flags = Native.ExecutionState.Continuous | Native.ExecutionState.SystemRequired;
            if (rbScreenOn.Checked) flags |= Native.ExecutionState.DisplayRequired;
            Native.SetThreadExecutionState(flags);
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!active) return;
            if (endTime.HasValue && DateTime.Now >= endTime.Value)
            {
                StopAwake();
                tray.ShowBalloonTip(3000, "Stay Awake", "Time is up. Normal power settings are back.", ToolTipIcon.Info);
                return;
            }
            ApplyExecutionState();
            UpdateStatusText();
        }

        private void UpdateUi()
        {
            bool canStart = active || !rbDuration.Checked || ChosenDuration().TotalMinutes >= 1;

            btnStartStop.Text = active ? "Stop" : "Start";
            btnStartStop.AccessibleName = active ? "Stop" : "Start";
            btnStartStop.Enabled = canStart;
            btnStartStop.Fill = active ? Theme.Stop : Theme.Start;
            btnStartStop.FillHover = active ? Theme.StopHover : Theme.StartHover;
            btnStartStop.FillPressed = active ? Theme.StopPressed : Theme.StartPressed;
            btnStartStop.TextColor = Color.White;
            btnStartStop.Invalidate();
            btnRestart.Fill = Theme.Start;
            btnRestart.FillHover = Theme.StartHover;
            btnRestart.FillPressed = Theme.StartPressed;
            btnRestart.TextColor = Color.White;
            btnRestart.Invalidate();

            trayStartStop.Text = active ? "Stop" : "Start";
            trayStartStop.Enabled = canStart;
            rbUnlimited.Enabled = rbDuration.Enabled = !active;
            nudHours.Enabled = nudMinutes.Enabled = !active;
            lblH.ForeColor = lblM.ForeColor = active ? Theme.FgDisabled : Theme.Fg1;
            rbScreenTimeout.Enabled = rbScreenOffNow.Enabled = rbScreenOn.Enabled = !active;
            Icon = active ? iconActive : iconIdle;
            tray.Icon = active ? trayActive : trayIdle;
            UpdateStatusText();
        }

        private static string Clock(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
        }

        private void UpdateStatusText()
        {
            string big, detail;
            if (!active)
            {
                big = "Off";
                detail = rbDuration.Checked && ChosenDuration().TotalMinutes < 1
                    ? "Choose at least 1 minute."
                    : "Normal power settings apply.";
                lblBig.ForeColor = Theme.Fg1;
                lblDetail.ForeColor = Theme.Fg2;
            }
            else
            {
                string what = rbScreenOn.Checked ? "PC and screen kept on"
                    : rbScreenOffNow.Checked ? "PC kept awake, screen turned off"
                    : "PC kept awake, screen follows normal time-out";
                if (endTime.HasValue)
                {
                    big = Clock(endTime.Value - DateTime.Now) + " left";
                    detail = string.Format("{0}.\nUntil {1:t}.", what, endTime.Value);
                }
                else
                {
                    big = "On for " + Clock(DateTime.Now - startTime);
                    detail = what + ".\nRuns until you press Stop.";
                }
                lblBig.ForeColor = Theme.Success;
                lblDetail.ForeColor = Theme.Fg2;
            }
            lblBig.Text = big;
            lblDetail.Text = detail;

            string tip = active
                ? (endTime.HasValue ? "Stay Awake: active until " + endTime.Value.ToString("t") : "Stay Awake: active (unlimited)")
                : "Stay Awake: idle";
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        private void TurnScreenOff()
        {
            // Short delay so the mouse-up from clicking Start doesn't immediately wake the screen.
            var t = new Timer { Interval = 700 };
            t.Tick += delegate
            {
                t.Stop();
                t.Dispose();
                Native.SendMessage(Handle, Native.WM_SYSCOMMAND, (IntPtr)Native.SC_MONITORPOWER, (IntPtr)Native.MONITOR_OFF);
            };
            t.Start();
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Closing the window while active keeps running in the tray.
            if (!reallyExit && active && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                tray.ShowBalloonTip(2500, "Stay Awake", "Still running in the tray. Right-click the icon to exit.", ToolTipIcon.Info);
                return;
            }
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            Native.SetThreadExecutionState(Native.ExecutionState.Continuous);
            updater.InstallOnExit();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosing(e);
        }

        // Icons are embedded resources, generated by make-icon.ps1.
        private static Icon LoadIcon(string name, Size size)
        {
            using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream(name))
                return size.IsEmpty ? new Icon(stream) : new Icon(stream, size);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // Sharp text and drawing on high-DPI screens; layout sizes are scaled with Theme.S.
            try { Native.SetProcessDPIAware(); } catch (EntryPointNotFoundException) { }
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
                Theme.Scale = g.DpiX / 96f;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.Load();
            Application.Run(new MainForm());
        }
    }
}

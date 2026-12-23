// Stay Awake: keeps Windows awake for a set or unlimited time, with the screen kept on or turned off.
// Build: build.cmd  (uses the C# compiler that ships with Windows / .NET Framework 4.x, so C# 5 only)
//
// The look follows Windows 11 Settings (Fluent 2): a status card with Start or Stop, then one
// setting card per option with an icon, a title and a dropdown or switch at the right. Segoe UI
// Variable, 4 px corners on controls, 6 px on setting cards and 8 px on the status card, the
// Windows accent colour, and light or dark following the Windows setting.
// The design choices are written down in README.md, "Design".

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Windows' own libraries (kernel32, user32, dwmapi) are only ever loaded from the Windows folder,
// never from the folder the app happens to be in.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace StayAwake
{
    internal static class Native
    {
        // The flags are in AwakeLogic (ExecutionFlags, ReleaseFlags).
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint SetThreadExecutionState(uint esFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string name);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int processId);

        public static readonly IntPtr HWND_BROADCAST = (IntPtr)0xFFFF;
        public const int ASFW_ANY = -1;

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

    // The current look: the colours for light or dark (Palette in Logic.cs), the fonts, the icon
    // glyphs and the scale of the screen.
    internal static class Theme
    {
        public static bool Dark;
        public static float Scale = 1f;

        public static Color App, Hero, Card, CardStroke;
        public static Color Control, ControlHover, ControlPressed, ControlDisabled, ControlStroke, ControlStrokeBottom, ControlStrokeStrong, InputActive;
        public static Color ButtonStroke;
        public static Color Fg1, Fg2, FgDisabled, FgHover;
        public static Color Accent, AccentHover, AccentPressed, OnAccent;
        public static Color SuccessFill, SuccessStroke, SuccessIcon;
        public static Color Flyout, FlyoutStroke, SubtleHover, SubtleSelected;

        public static Font Body, BodyStrong, Caption, Subtitle, TitleLarge;

        // Icons are glyphs from the Windows icon font: Segoe Fluent Icons on Windows 11, Segoe MDL2
        // Assets on Windows 10. Both use the same code points.
        public static Font Icon, IconSmall;
        public static bool HasIcons;
        public const char GlyphClock = '\uE823';
        public const char GlyphScreen = '\uE7F4';
        public const char GlyphSignIn = '\uE77B';
        public const char GlyphPower = '\uE7E8';
        public const char GlyphChevronDown = '\uE70D';
        public const char GlyphCompleted = '\uE930';

        public static int S(float px) { return (int)Math.Round(px * Scale); }

        public static Color Hex(string hex) { return ColorTranslator.FromHtml(hex); }

        public static void Load()
        {
            Dark = ReadDword(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0;
            Color accentBase = Hex("#0078D4");
            int abgr = ReadDword(@"Software\Microsoft\Windows\DWM", "AccentColor", -1);
            if (abgr != -1) accentBase = Color.FromArgb(abgr & 0xFF, (abgr >> 8) & 0xFF, (abgr >> 16) & 0xFF);

            Palette p = SystemInformation.HighContrast
                ? Palette.HighContrast(SystemColors.Window, SystemColors.WindowText, SystemColors.Highlight, SystemColors.HighlightText, SystemColors.GrayText)
                : Palette.For(Dark, accentBase);
            App = p.App; Hero = p.Hero; Card = p.Card; CardStroke = p.CardStroke;
            Control = p.Control; ControlHover = p.ControlHover; ControlPressed = p.ControlPressed;
            ControlDisabled = p.ControlDisabled; ControlStroke = p.ControlStroke; ControlStrokeBottom = p.ControlStrokeBottom;
            ControlStrokeStrong = p.ControlStrokeStrong; InputActive = p.InputActive; ButtonStroke = p.ButtonStroke;
            Fg1 = p.Fg1; Fg2 = p.Fg2; FgDisabled = p.FgDisabled; FgHover = p.FgHover;
            Accent = p.Accent; AccentHover = p.AccentHover; AccentPressed = p.AccentPressed; OnAccent = p.OnAccent;
            SuccessFill = p.SuccessFill; SuccessStroke = p.SuccessStroke; SuccessIcon = p.SuccessIcon;
            Flyout = p.Flyout; FlyoutStroke = p.FlyoutStroke; SubtleHover = p.SubtleHover; SubtleSelected = p.SubtleSelected;

            if (Body == null)
            {
                // Fluent type ramp: Body 14px, Body Strong 14px semibold, Caption 12px, Subtitle 20px
                // semibold, Title Large 28px semibold. Nothing is smaller than 12px.
                string text = FamilyOr("Segoe UI Variable Text", "Segoe UI");
                string strong = FamilyOr("Segoe UI Semibold", "Segoe UI");
                Body = new Font(text, 10.5f);
                Caption = new Font(text, 9f);
                BodyStrong = new Font(strong, 10.5f);
                Subtitle = new Font(strong, 15f);
                TitleLarge = new Font(strong, 21f);

                string icons = FamilyOr("Segoe Fluent Icons", "Segoe MDL2 Assets");
                Icon = new Font(icons, 20f * Scale, FontStyle.Regular, GraphicsUnit.Pixel);
                IconSmall = new Font(icons, 12f * Scale, FontStyle.Regular, GraphicsUnit.Pixel);
                HasIcons = string.Equals(Icon.Name, icons, StringComparison.OrdinalIgnoreCase);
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

        // Smooth corners, with whole and half coordinates meaning what they say: a 1 px line
        // drawn at x + 0.5 fills exactly the pixel x, in its own colour. Without the pixel
        // offset the same line is spread over two pixels at half strength.
        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
        }

        public const TextFormatFlags PlainText = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        public static int TextWidth(string text, Font font)
        {
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), PlainText | TextFormatFlags.SingleLine).Width;
        }

        public static int TextHeight(string text, Font font, int width)
        {
            return TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue), PlainText | TextFormatFlags.WordBreak).Height;
        }

        // Draws one icon glyph centred in a rectangle. Without an icon font (before Windows 10)
        // nothing is drawn instead of an empty box.
        public static void DrawGlyph(Graphics g, char glyph, Font font, Rectangle r, Color color)
        {
            if (!HasIcons) return;
            TextRenderer.DrawText(g, glyph.ToString(), font, r, color,
                PlainText | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping);
        }
    }

    // Text without the extra side padding of a standard label, so it lines up with what is drawn
    // around it. Still a label for screen readers.
    internal class FluentLabel : Label
    {
        public bool Wrap;

        public FluentLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            TextFormatFlags flags = Theme.PlainText | (Wrap
                ? TextFormatFlags.WordBreak
                : TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, flags);
        }
    }

    // A Fluent card: card fill (its BackColor) and a 1 px stroke. As a Windows 11 setting card it
    // also draws an icon at the left and a title; the control for the setting sits at the right.
    internal class Card : Panel
    {
        public int Radius = 6;
        public char Glyph;
        public string Title;
        public const int TitleLeft = 52;

        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        // Where the title ends, so the control at the right never covers it.
        public int TitleRight
        {
            get { return Theme.S(TitleLeft) + (string.IsNullOrEmpty(Title) ? 0 : Theme.TextWidth(Title, Theme.Body)); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.App);
            Theme.Smooth(g);
            using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.S(Radius)))
            using (var fill = new SolidBrush(BackColor))
            using (var pen = new Pen(Theme.CardStroke))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            if (Glyph != '\0')
                Theme.DrawGlyph(g, Glyph, Theme.Icon, new Rectangle(Theme.S(16), (Height - Theme.S(20)) / 2, Theme.S(20), Theme.S(20)), Theme.Fg1);
            if (!string.IsNullOrEmpty(Title))
                TextRenderer.DrawText(g, Title, Theme.Body, new Rectangle(Theme.S(TitleLeft), 0, Width - Theme.S(TitleLeft) - Theme.S(16), Height), Theme.Fg1,
                    Theme.PlainText | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // A Fluent success message bar: an icon, one message and room for a button at the right.
    internal class MessageBar : Panel
    {
        private string message = "";
        public int ReservedRight;

        public MessageBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AccessibleRole = AccessibleRole.Alert;
        }

        public string Message
        {
            get { return message; }
            set { message = value ?? ""; AccessibleName = message; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.App);
            Theme.Smooth(g);
            using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.S(4)))
            using (var fill = new SolidBrush(BackColor))
            using (var pen = new Pen(Theme.SuccessStroke))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            Theme.DrawGlyph(g, Theme.GlyphCompleted, Theme.Icon, new Rectangle(Theme.S(12), (Height - Theme.S(20)) / 2, Theme.S(20), Theme.S(20)), Theme.SuccessIcon);
            int left = Theme.S(44);
            int width = Width - left - ReservedRight;
            int textHeight = Math.Min(Height - 2, Theme.TextHeight(message, Theme.Body, width));
            TextRenderer.DrawText(g, message, Theme.Body, new Rectangle(left, (Height - textHeight) / 2, width, textHeight), Theme.Fg1,
                Theme.PlainText | TextFormatFlags.WordBreak);
        }
    }

    // A Fluent button with 4 px corners. Colours are set per use: accent for Start, neutral with
    // a stroke for Stop and Restart.
    internal class FluentButton : Button
    {
        public Color Fill, FillHover, FillPressed, TextColor, Stroke;
        private bool hover, pressed;

        public FluentButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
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
            Theme.Smooth(g);

            Color fill = !Enabled ? Theme.ControlDisabled : pressed ? FillPressed : hover ? FillHover : Fill;
            Color text = Enabled ? TextColor : Theme.FgDisabled;
            Color stroke = !Enabled ? Theme.ControlStroke : Stroke;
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
            if (!stroke.IsEmpty)
            {
                using (var path = Theme.Rounded(new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1, rect.Height - 1), Theme.S(4)))
                using (var pen = new Pen(stroke))
                    g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(rect), text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    // A Fluent dropdown: a field that shows the current choice and a chevron, and opens a menu
    // with all choices. Space, Enter, F4 or Alt+Down open it; Up and Down change the choice.
    // Screen readers see a combo box with the setting's name and the current choice as its value.
    internal class FluentDropdown : Control
    {
        private readonly string[] items;
        private readonly ContextMenuStrip menu;
        private int selected;
        private bool hover, open;
        private int closedAt;
        public event EventHandler SelectedIndexChanged;

        public FluentDropdown(string accessibleName, string[] items)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            this.items = items;
            AccessibleName = accessibleName;
            TabStop = true;
            Font = Theme.Body;
            closedAt = unchecked(Environment.TickCount - 10000);

            menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = false, Font = Theme.Body, Renderer = new FluentMenuRenderer(), Padding = new Padding(0, Theme.S(4), 0, Theme.S(4)) };
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                menu.Items.Add(new ToolStripMenuItem(items[i], null, delegate { SelectedIndex = index; }));
            }
            menu.HandleCreated += delegate { Native.SetSmallRoundCorners(menu.Handle); };
            menu.Closed += delegate { open = false; closedAt = Environment.TickCount; Invalidate(); NotifyExpanded(); };
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = AwakeLogic.Step(value, 0, items.Length);
                if (v == selected) return;
                selected = v;
                Invalidate();
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public string SelectedText { get { return items[selected]; } }

        // Wide enough for the current choice, and never narrower than 148 px.
        public int PreferredWidth
        {
            get { return Math.Max(Theme.S(148), Theme.S(12) + Theme.TextWidth(SelectedText, Font) + Theme.S(8) + Theme.S(14) + Theme.S(8) + 1); }
        }

        public void OpenMenu()
        {
            if (!Enabled || open) return;
            // The menu is at least as wide as the field; the current choice is marked.
            var basePadding = new Padding(Theme.S(12), Theme.S(7), Theme.S(12), Theme.S(7));
            int widest = 0;
            for (int i = 0; i < menu.Items.Count; i++)
            {
                var item = (ToolStripMenuItem)menu.Items[i];
                item.Checked = i == selected;
                item.Padding = basePadding;
                widest = Math.Max(widest, item.GetPreferredSize(Size.Empty).Width);
            }
            int extra = Width - widest - 2;
            if (extra > 0)
                foreach (ToolStripItem item in menu.Items)
                    item.Padding = new Padding(basePadding.Left, basePadding.Top, basePadding.Right + extra, basePadding.Bottom);
            open = true;
            Invalidate();
            NotifyExpanded();
            // A list that is wider than the field lines up with the field's right edge, so it
            // stays inside the window.
            int left = Math.Min(0, Width - menu.GetPreferredSize(Size.Empty).Width);
            menu.Show(this, new Point(left, Height + Theme.S(2)));
            menu.Items[selected].Select();
        }

        // Tells screen readers that the list opened or closed.
        private void NotifyExpanded()
        {
            if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            // A click on the field while the menu is open has just closed it: leave it closed.
            if (AwakeLogic.ClosedJustNow(Environment.TickCount, closedAt)) return;
            OpenMenu();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Up || key == Keys.Down || key == Keys.Home || key == Keys.End || key == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            // Alt+F4 is not F4: it closes the window, as everywhere in Windows.
            if (e.KeyCode == Keys.F4 && e.Alt) return;
            if (e.KeyCode == Keys.F4 || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.Alt && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)))
            {
                OpenMenu();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down) { SelectedIndex = AwakeLogic.Step(selected, 1, items.Length); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { SelectedIndex = AwakeLogic.Step(selected, -1, items.Length); e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { SelectedIndex = 0; e.Handled = true; }
            else if (e.KeyCode == Keys.End) { SelectedIndex = items.Length - 1; e.Handled = true; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            Theme.Smooth(g);

            Color fill = !Enabled ? Theme.ControlDisabled : open ? Theme.ControlPressed : hover ? Theme.ControlHover : Theme.Control;
            Color text = Enabled ? Theme.Fg1 : Theme.FgDisabled;
            using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.S(4)))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var p = new Pen(Theme.ControlStroke)) g.DrawPath(p, path);
                if (Enabled)
                {
                    // A slightly stronger bottom stroke, as on Windows 11 controls.
                    // g.Clip hands out a copy each time, so it is disposed here.
                    using (var old = g.Clip)
                    {
                        g.SetClip(new RectangleF(0, Height - 1, Width, 1));
                        using (var whole = Theme.Rounded(new RectangleF(0, 0, Width, Height), Theme.S(4)))
                        using (var b = new SolidBrush(Theme.ControlStrokeBottom)) g.FillPath(b, whole);
                        g.Clip = old;
                    }
                }
            }

            int chevron = Theme.S(14);
            var chevronRect = new Rectangle(Width - Theme.S(8) - chevron, (Height - chevron) / 2, chevron, chevron);
            var textRect = new Rectangle(Theme.S(12), 0, chevronRect.X - Theme.S(8) - Theme.S(12), Height);
            TextRenderer.DrawText(g, SelectedText, Font, textRect, text,
                Theme.PlainText | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Color chevronColor = Enabled ? Theme.Fg2 : Theme.FgDisabled;
            if (Theme.HasIcons)
            {
                Theme.DrawGlyph(g, Theme.GlyphChevronDown, Theme.IconSmall, chevronRect, chevronColor);
            }
            else
            {
                float cx = chevronRect.X + chevron / 2f, cy = chevronRect.Y + chevron / 2f, d = chevron / 4f;
                using (var p = new Pen(chevronColor, Math.Max(1f, Theme.Scale)))
                    g.DrawLines(p, new[] { new PointF(cx - d, cy - d / 2), new PointF(cx, cy + d / 2), new PointF(cx + d, cy - d / 2) });
            }

            if (Focused && ShowFocusCues)
                using (var ring = Theme.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), Theme.S(4)))
                using (var pen = new Pen(Theme.Fg1, 2f))
                    g.DrawPath(pen, ring);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new DropdownAccessible(this); }

        private sealed class DropdownAccessible : ControlAccessibleObject
        {
            private readonly FluentDropdown owner;

            public DropdownAccessible(FluentDropdown owner) : base(owner) { this.owner = owner; }

            public override AccessibleRole Role { get { return AccessibleRole.ComboBox; } }

            public override string Value
            {
                get { return owner.SelectedText; }
                set { }
            }

            public override string DefaultAction { get { return "Open"; } }

            public override void DoDefaultAction() { owner.OpenMenu(); }

            public override AccessibleStates State
            {
                get { return base.State | AccessibleStates.HasPopup | (owner.open ? AccessibleStates.Expanded : AccessibleStates.Collapsed); }
            }
        }
    }

    // A Fluent toggle switch: "On" or "Off" in words, then a 40 x 20 px track with a thumb, filled
    // with the accent when on. A click with the left mouse button or Space toggles it. Screen
    // readers see a check button.
    internal class FluentSwitch : Control
    {
        private bool isOn, hover;
        public event EventHandler CheckedChanged;

        public FluentSwitch(string accessibleName)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            AccessibleName = accessibleName;
            TabStop = true;
            Font = Theme.Body;
        }

        public bool Checked
        {
            get { return isOn; }
            set
            {
                if (value == isOn) return;
                isOn = value;
                Invalidate();
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        // Room for the longer of the two words, the track, and room around them for the focus ring.
        public Size PreferredSwitchSize
        {
            get
            {
                int words = Math.Max(Theme.TextWidth("On", Font), Theme.TextWidth("Off", Font));
                return new Size(Theme.S(8) + words + Theme.S(10) + Theme.S(40) + Theme.S(4), Theme.S(28));
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }

        // Only the left button: a right or middle click changes nothing.
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) Checked = !Checked;
            base.OnMouseClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            Theme.Smooth(g);

            float w = Theme.S(40), h = Theme.S(20);
            float x = Width - Theme.S(4) - w, y = (Height - h) / 2f;
            using (var track = Theme.Rounded(new RectangleF(x + 0.5f, y + 0.5f, w - 1, h - 1), (h - 1) / 2f))
            {
                if (isOn)
                {
                    using (var whole = Theme.Rounded(new RectangleF(x, y, w, h), h / 2f))
                    using (var b = new SolidBrush(hover ? Theme.AccentHover : Theme.Accent)) g.FillPath(b, whole);
                }
                else
                {
                    using (var p = new Pen(hover ? Theme.Fg1 : Theme.Fg2)) g.DrawPath(p, track);
                }
            }
            float thumb = Theme.S(hover ? 14 : 12);
            float thumbX = isOn ? x + w - Theme.S(4) - Theme.S(12) - (thumb - Theme.S(12)) / 2f : x + Theme.S(4) - (thumb - Theme.S(12)) / 2f;
            using (var b = new SolidBrush(isOn ? Theme.OnAccent : hover ? Theme.Fg1 : Theme.Fg2))
                g.FillEllipse(b, thumbX, y + (h - thumb) / 2f, thumb, thumb);

            var textRect = new Rectangle(Theme.S(8), 0, (int)x - Theme.S(10) - Theme.S(8), Height);
            TextRenderer.DrawText(g, isOn ? "On" : "Off", Font, textRect, Theme.Fg1,
                Theme.PlainText | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Right);

            if (Focused && ShowFocusCues)
                using (var ring = Theme.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), Theme.S(4)))
                using (var pen = new Pen(Theme.Fg1, 2f))
                    g.DrawPath(pen, ring);
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new SwitchAccessible(this); }

        private sealed class SwitchAccessible : ControlAccessibleObject
        {
            private readonly FluentSwitch owner;

            public SwitchAccessible(FluentSwitch owner) : base(owner) { this.owner = owner; }

            public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }

            public override string Value
            {
                get { return owner.Checked ? "On" : "Off"; }
                set { }
            }

            public override string DefaultAction { get { return owner.Checked ? "Uncheck" : "Check"; } }

            public override void DoDefaultAction() { owner.Checked = !owner.Checked; }

            public override AccessibleStates State
            {
                get { return owner.Checked ? base.State | AccessibleStates.Checked : base.State; }
            }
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

    // Opening the app when the person signs in to Windows: an entry in the Run key of the current
    // user. Windows keeps its own on/off for it (StartupApproved), which people change in Settings
    // > Apps > Startup or in Task Manager, so the state is always read from Windows.
    internal static class SignInStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string Entry = "Stay Awake";

        public static bool On
        {
            get { return SignInLogic.IsOn(Read(RunKey) as string, Read(ApprovedKey) as byte[], Application.ExecutablePath); }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue(Entry, SignInLogic.Command(Application.ExecutablePath));
                        else k.DeleteValue(Entry, false);
                    }
                    using (var k = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                        if (k != null) k.DeleteValue(Entry, false);
                }
                catch (Exception) { }
            }
        }

        // The app was moved to another folder: the entry follows it, as long as its old place is empty.
        public static void Repair()
        {
            try
            {
                string path = SignInLogic.ExePath(Read(RunKey) as string);
                if (path == null || System.IO.File.Exists(path)) return;
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    k.SetValue(Entry, SignInLogic.Command(Application.ExecutablePath));
            }
            catch (Exception) { }
        }

        private static object Read(string key)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(key))
                    return k == null ? null : k.GetValue(Entry);
            }
            catch (Exception) { return null; }
        }
    }

    // A Fluent number box: rounded field, stronger bottom stroke, accent underline while focused.
    // Up and Down (and the mouse wheel) change the value. Only the text box inside takes the
    // keyboard focus: the frame around it is not a Tab stop, so Tab and Shift+Tab pass through.
    internal class NumberBox : Control
    {
        private readonly TextBox box;
        private int value;
        public int Minimum, Maximum = 99;
        public event EventHandler ValueChanged;

        public NumberBox(string accessibleName)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            box = new TextBox { BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center, AccessibleName = accessibleName, MaxLength = 3 };
            AccessibleName = accessibleName;
            Controls.Add(box);
            box.GotFocus += delegate { Invalidate(); box.SelectAll(); };
            box.LostFocus += delegate { Commit(); Invalidate(); };
            box.TextChanged += delegate
            {
                // A number above the range counts as the highest (90 minutes is 59, not 9); the
                // field shows that when it is left.
                int? typed = AwakeLogic.TypedNumber(box.Text, Minimum, Maximum);
                if (typed.HasValue && typed.Value != value)
                {
                    value = typed.Value;
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            };
            box.KeyPress += (s, e) => { if (!AwakeLogic.IsPlainDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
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
            Theme.Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (var path = Theme.Rounded(r, Theme.S(4)))
            {
                using (var b = new SolidBrush(box.BackColor)) g.FillPath(b, path);
                using (var p = new Pen(Theme.ControlStroke)) g.DrawPath(p, path);
                if (Enabled)
                {
                    // Bottom stroke: strong at rest, a 2 px accent line while focused.
                    // g.Clip hands out a copy each time, so it is disposed here.
                    float lineH = box.Focused ? Theme.S(2) : 1;
                    using (var old = g.Clip)
                    {
                        g.SetClip(new RectangleF(0, Height - lineH, Width, lineH));
                        using (var whole = Theme.Rounded(new RectangleF(0, 0, Width, Height), Theme.S(4)))
                        using (var b = new SolidBrush(box.Focused ? Theme.Accent : Theme.ControlStrokeStrong)) g.FillPath(b, whole);
                        g.Clip = old;
                    }
                }
            }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); box.Focus(); }

        // A click on the frame around the text box puts the cursor in the text box.
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && box.Enabled) box.Focus();
        }
    }

    // Menus in Fluent style (the tray menu and the dropdown lists): flyout colours, rounded hover
    // highlight, an accent mark on the chosen item, rounded corners on Windows 11.
    internal class FluentMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Theme.Flyout); }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var p = new Pen(Theme.FlyoutStroke))
                e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var menuItem = e.Item as ToolStripMenuItem;
            bool chosen = menuItem != null && menuItem.Checked;
            bool hot = e.Item.Selected && e.Item.Enabled;
            if (!hot && !chosen) return;
            var g = e.Graphics;
            Theme.Smooth(g);
            // The same 4 px at both sides of the list, also when the item is wider than the list.
            float right = Math.Min(e.Item.Width, e.ToolStrip.Width - e.Item.Bounds.X) - Theme.S(4);
            var r = new RectangleF(Theme.S(4), 1, right - Theme.S(4), e.Item.Height - 2);
            using (var path = Theme.Rounded(r, Theme.S(4)))
            using (var b = new SolidBrush(hot ? Theme.SubtleHover : Theme.SubtleSelected))
                g.FillPath(b, path);
            if (chosen)
            {
                // The chosen item: a short accent bar at the left, as in Windows 11 lists.
                float barH = Theme.S(16), barW = Theme.S(3);
                using (var bar = Theme.Rounded(new RectangleF(Theme.S(4), (e.Item.Height - barH) / 2f, barW, barH), barW / 2f))
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillPath(b, bar);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? Theme.FgDisabled : e.Item.Selected ? Theme.FgHover : Theme.Fg1;
            // In the middle of its row, where the highlight and the accent bar are.
            e.TextRectangle = new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
            e.TextFormat |= TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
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
        private readonly MessageBar updateBar;
        private readonly Card keepCard;
        private readonly Card durationCard;
        private readonly Card screenCard;
        private readonly Card signInCard;
        private readonly Card startOnOpenCard;
        private readonly FluentButton btnRestart;
        private readonly ToolStripMenuItem trayUpdate;
        private readonly Updater updater;
        private readonly FluentLabel lblBig;
        private readonly FluentLabel lblDetail;
        private readonly FluentLabel lblH;
        private readonly FluentLabel lblM;
        private readonly FluentLabel lblVersion;
        private readonly FluentDropdown ddKeepAwake;
        private readonly FluentDropdown ddScreen;
        private readonly NumberBox nudHours;
        private readonly NumberBox nudMinutes;
        private readonly FluentSwitch swSignIn;
        private readonly FluentSwitch swStartOnOpen;
        private readonly FluentButton btnStartStop;
        private readonly Timer tick;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu;
        private readonly ToolStripMenuItem trayStartStop;
        private readonly Icon iconIdle;
        private readonly Icon iconActive;
        private readonly Icon trayIdle;
        private readonly Icon trayActive;
        private readonly int pad, cardW, heroTextW;

        private bool active;
        // Start and end are kept in UTC, so a change of the clock for summer time or another
        // time zone does not move the end. Only the "Until ..." texts show local time.
        private DateTime startTime;
        private DateTime? endTime;
        private bool updateSaved;
        private bool reallyExit;
        private bool showUpdate;
        private bool startHidden;
        private bool readingSignIn;

        // previewUpdate: only for scripts\screenshots.ps1, shows the update notice for that version
        // without an update being there.
        // resume: the session to carry on with after "Restart to update", or null.
        // startNow: "Start automatically when opened" applies. inTray: open without the window.
        internal MainForm(string previewUpdate, ResumeState resume, bool startNow, bool inTray)
        {
            startHidden = inTray;
            Text = "Stay Awake";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            Font = Theme.Body;

            iconIdle = LoadIcon("icon-idle.ico", Size.Empty);
            iconActive = LoadIcon("icon.ico", Size.Empty);
            trayIdle = LoadIcon("icon-idle.ico", SystemInformation.SmallIconSize);
            trayActive = LoadIcon("icon.ico", SystemInformation.SmallIconSize);
            Icon = iconIdle;

            Func<float, int> S = Theme.S;
            pad = S(16);
            cardW = S(368);

            // Status card: the state in Title Large with what it means under it, and Start or Stop
            // as the card's action at the right.
            heroCard = new Card { Radius = 8, TabIndex = 0 };
            heroTextW = cardW - 2 * S(20) - S(16) - S(96);
            lblBig = new FluentLabel { Font = Theme.TitleLarge };
            lblDetail = new FluentLabel { Font = Theme.Caption, Wrap = true };
            btnStartStop = new FluentButton { Font = Theme.BodyStrong, Size = new Size(S(96), S(36)) };
            btnStartStop.Click += delegate { if (active) StopAwake(); else StartAwake(); };
            heroCard.Controls.AddRange(new Control[] { lblBig, lblDetail, btnStartStop });

            // Update notice: a message bar, shown only when a new version is there (Updater.cs).
            // ShowUpdateNotice gives the button its text: "Restart", or "Download" when the new
            // version could not be saved next to the app.
            updateBar = new MessageBar { Visible = false, TabIndex = 1 };
            btnRestart = new FluentButton { Font = Theme.BodyStrong };
            btnRestart.Click += delegate { RestartToUpdate(); };
            updateBar.Controls.Add(btnRestart);

            // One setting card per option. How long:
            keepCard = new Card { Glyph = Theme.GlyphClock, Title = "Keep awake", TabIndex = 2 };
            ddKeepAwake = new FluentDropdown("Keep awake", AwakeLogic.KeepAwakeChoices);
            keepCard.Controls.Add(ddKeepAwake);

            // The hours and minutes, only there while "For a set time" is chosen.
            durationCard = new Card { Title = "Duration", Visible = false, TabIndex = 3 };
            nudHours = new NumberBox("Hours") { Size = new Size(S(52), S(32)), Minimum = 0, Maximum = 999, Font = Theme.Body, TabIndex = 0 };
            lblH = new FluentLabel { Text = "h", Font = Theme.Caption };
            nudMinutes = new NumberBox("Minutes") { Size = new Size(S(52), S(32)), Minimum = 0, Maximum = 59, Font = Theme.Body, TabIndex = 1 };
            lblM = new FluentLabel { Text = "min", Font = Theme.Caption };
            nudHours.Value = 1;
            nudMinutes.Value = 0;
            durationCard.Controls.AddRange(new Control[] { nudHours, lblH, nudMinutes, lblM });

            // What the screen does.
            screenCard = new Card { Glyph = Theme.GlyphScreen, Title = "Screen", TabIndex = 4 };
            ddScreen = new FluentDropdown("Screen", AwakeLogic.ScreenChoices);
            ddScreen.SelectedIndex = AwakeLogic.ScreenOn;
            screenCard.Controls.Add(ddScreen);

            // Windows opens the app, in the tray, when the person signs in.
            SignInStart.Repair();
            signInCard = new Card { Glyph = Theme.GlyphSignIn, Title = "Open when you sign in", TabIndex = 5 };
            swSignIn = new FluentSwitch("Open when you sign in") { Checked = SignInStart.On };
            swSignIn.Size = swSignIn.PreferredSwitchSize;
            swSignIn.CheckedChanged += delegate
            {
                if (readingSignIn) return;
                SignInStart.On = swSignIn.Checked;
                ReadSignIn(); // Shows what Windows really has, also when it refused the change.
            };
            signInCard.Controls.Add(swSignIn);

            // Remembered between runs: start keeping awake as soon as the app opens.
            startOnOpenCard = new Card { Glyph = Theme.GlyphPower, Title = "Start automatically when opened", TabIndex = 6 };
            swStartOnOpen = new FluentSwitch("Start automatically when opened") { Checked = Settings.StartOnOpen };
            swStartOnOpen.Size = swStartOnOpen.PreferredSwitchSize;
            swStartOnOpen.CheckedChanged += delegate
            {
                Settings.StartOnOpen = swStartOnOpen.Checked;
                // Shows what was really saved, also when Windows refused the change.
                swStartOnOpen.Checked = Settings.StartOnOpen;
            };
            startOnOpenCard.Controls.Add(swStartOnOpen);

            lblVersion = new FluentLabel { Font = Theme.Caption, Text = AwakeLogic.VersionText(Assembly.GetExecutingAssembly().GetName().Version) };

            ddKeepAwake.SelectedIndexChanged += delegate { UpdateUi(); };
            ddScreen.SelectedIndexChanged += delegate { UpdateUi(); };
            nudHours.ValueChanged += delegate { UpdateUi(); };
            nudMinutes.ValueChanged += delegate { UpdateUi(); };
            // Typing in a duration field chooses "For a set time".
            nudHours.Enter += delegate { if (!active) ddKeepAwake.SelectedIndex = AwakeLogic.Timed; };
            nudMinutes.Enter += delegate { if (!active) ddKeepAwake.SelectedIndex = AwakeLogic.Timed; };

            Controls.AddRange(new Control[] { heroCard, updateBar, keepCard, durationCard, screenCard, signInCard, startOnOpenCard, lblVersion });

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

            tray = new NotifyIcon { Icon = trayIdle, Text = AwakeLogic.TrayTip(false, null, DateTime.Now), Visible = true, ContextMenuStrip = menu };
            // One click opens the window, as with the other icons in the Windows 11 tray.
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };

            Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.TimeChanged += OnTimeChanged;

            ApplyTheme();
            UpdateUi();

            updater = new Updater(this, OnUpdateReady);
            updater.Start();

            if (previewUpdate != null) ShowUpdateNotice(previewUpdate, true);
            if (resume != null) ResumeAwake(resume);
            else if (startNow) StartAwake();
        }

        // Puts everything in its place from top to bottom and makes the window fit. The status
        // card grows with its text, and the update notice and the Duration row come and go.
        private void Relayout()
        {
            // A minimized window keeps its size; the layout is done when it is shown again.
            if (WindowState == FormWindowState.Minimized) return;
            Func<float, int> S = Theme.S;
            SuspendLayout();
            int y = S(12);

            int detailH = Math.Max(S(16), Theme.TextHeight(lblDetail.Text, lblDetail.Font, heroTextW));
            int heroH = S(20) + S(36) + S(2) + detailH + S(20);
            heroCard.SetBounds(pad, y, cardW, heroH);
            lblBig.SetBounds(S(20), S(20), heroTextW, S(36));
            lblDetail.SetBounds(S(20), S(20) + S(36) + S(2), heroTextW, detailH);
            btnStartStop.Location = new Point(cardW - S(20) - btnStartStop.Width, (heroH - btnStartStop.Height) / 2);

            // The rest of the window is fixed in height, except for the setting cards.
            bool timed = ddKeepAwake.SelectedIndex == AwakeLogic.Timed;
            Rectangle screen = (IsHandleCreated ? Screen.FromControl(this) : Screen.PrimaryScreen).WorkingArea;
            int frame = SizeFromClientSize(Size.Empty).Height;
            int normalH = frame + y + heroH + (showUpdate ? S(56) : 0) + S(12) + 4 * S(64) + 3 * S(4)
                + (timed ? S(52) + S(4) : 0) + S(8) + S(16) + S(12);
            int cardH = AwakeLogic.CardHeight(normalH, screen.Height, S(64), S(48));

            y += heroH;
            updateBar.Visible = showUpdate;
            if (showUpdate)
            {
                y += S(8);
                updateBar.SetBounds(pad, y, cardW, S(48));
                btnRestart.Location = new Point(cardW - S(8) - btnRestart.Width, (S(48) - btnRestart.Height) / 2);
                y += S(48);
            }

            y += S(12);
            keepCard.SetBounds(pad, y, cardW, cardH);
            PlaceAtRight(keepCard, ddKeepAwake);
            y += cardH + S(4);

            durationCard.Visible = timed;
            if (timed)
            {
                durationCard.SetBounds(pad, y, cardW, S(52));
                int x = cardW - S(16);
                x = PlaceLeftOf(x, lblM, Theme.TextWidth(lblM.Text, lblM.Font) + 1, S(16));
                x = PlaceLeftOf(x - S(16), nudMinutes, nudMinutes.Width, nudMinutes.Height);
                x = PlaceLeftOf(x - S(16), lblH, Theme.TextWidth(lblH.Text, lblH.Font) + 1, S(16));
                PlaceLeftOf(x - S(16), nudHours, nudHours.Width, nudHours.Height);
                y += S(52) + S(4);
            }

            screenCard.SetBounds(pad, y, cardW, cardH);
            PlaceAtRight(screenCard, ddScreen);
            y += cardH + S(4);

            signInCard.SetBounds(pad, y, cardW, cardH);
            PlaceSwitch(signInCard, swSignIn);
            y += cardH + S(4);

            startOnOpenCard.SetBounds(pad, y, cardW, cardH);
            PlaceSwitch(startOnOpenCard, swStartOnOpen);
            y += cardH;

            y += S(8);
            lblVersion.SetBounds(pad, y, cardW, S(16));
            y += S(16) + S(12);

            bool grows = IsHandleCreated && y > ClientSize.Height;
            ClientSize = new Size(cardW + 2 * pad, y);
            if (grows) Top = AwakeLogic.TopThatFits(Top, Height, screen.Top, screen.Bottom);
            ResumeLayout(false);
        }

        // The first layout is made before Windows has chosen the screen, and screens can change while
        // the window is hidden: fit it to the screen it is on now.
        private void FitScreen()
        {
            Relayout();
            Rectangle screen = Screen.FromControl(this).WorkingArea;
            Top = AwakeLogic.TopThatFits(Top, Height, screen.Top, screen.Bottom);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            FitScreen();
        }

        // A switch at the right of its card. It has 4 px around it for the focus ring.
        private static void PlaceSwitch(Card card, FluentSwitch toggle)
        {
            toggle.Location = new Point(card.Width - Theme.S(16) + Theme.S(4) - toggle.Width, (card.Height - toggle.Height) / 2);
        }

        // What Windows has for "Open when you sign in"; it can also be changed in Windows Settings.
        private void ReadSignIn()
        {
            readingSignIn = true;
            swSignIn.Checked = SignInStart.On;
            readingSignIn = false;
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            ReadSignIn();
        }

        // Opened in the tray: the window is made, but stays hidden until it is asked for.
        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && value)
            {
                startHidden = false;
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        // A dropdown at the right of its card, as wide as its choice needs and the title allows.
        private static void PlaceAtRight(Card card, FluentDropdown dropdown)
        {
            int room = card.Width - Theme.S(16) - card.TitleRight - Theme.S(16);
            int w = Math.Min(dropdown.PreferredWidth, room);
            dropdown.SetBounds(card.Width - Theme.S(16) - w, (card.Height - Theme.S(32)) / 2, w, Theme.S(32));
        }

        // In the Duration row, from right to left. Returns the control's left edge.
        private int PlaceLeftOf(int right, Control c, int width, int height)
        {
            c.SetBounds(right - width, (Theme.S(52) - height) / 2, width, height);
            return right - width;
        }

        // A new version is there. saved: it is downloaded next to the app, so offer "Restart"
        // (otherwise it installs when the app exits). Not saved (the app's folder cannot be
        // written to): offer "Download", which opens the release page.
        private void OnUpdateReady(string version, bool saved)
        {
            ShowUpdateNotice(version, saved);
            if (!Visible)
                tray.ShowBalloonTip(3000, "Stay Awake", AwakeLogic.UpdateBalloon(version, saved), ToolTipIcon.Info);
        }

        private void ShowUpdateNotice(string version, bool saved)
        {
            updateSaved = saved;
            updateBar.Message = AwakeLogic.UpdateMessage(version, saved);
            btnRestart.Text = AwakeLogic.UpdateButton(saved);
            btnRestart.AccessibleName = AwakeLogic.UpdateButtonName(saved);
            btnRestart.Size = new Size(Theme.TextWidth(btnRestart.Text, Theme.BodyStrong) + Theme.S(34), Theme.S(32));
            updateBar.ReservedRight = Theme.S(8) + btnRestart.Width + Theme.S(12);
            updateBar.Invalidate();
            trayUpdate.Text = AwakeLogic.UpdateMenuText(version, saved);
            trayUpdate.Visible = true;
            showUpdate = true;
            Relayout();
        }

        // "Restart": installs and starts the new version, which carries on with the session that
        // is running now. "Download": opens the release page.
        private void RestartToUpdate()
        {
            if (!updateSaved) { updater.OpenReleasePage(); return; }
            string arguments = AwakeLogic.RestartArguments(active, endTime, ddScreen.SelectedIndex, startTime, !Visible);
            if (!updater.InstallAndRestart(arguments)) return;
            reallyExit = true;
            Close();
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color && e.Category != UserPreferenceCategory.Accessibility) return;
            if (InvokeRequired) { BeginInvoke(new Action(ReloadTheme)); return; }
            ReloadTheme();
        }

        // The PC woke up. Windows ends an app's request to stay awake when a person puts the PC
        // to sleep (Sleep, the lid, the power button), so a session that is still on asks again.
        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume) return;
            // The request belongs to the window's own thread.
            if (InvokeRequired) { BeginInvoke(new Action(AskAgain)); return; }
            AskAgain();
        }

        private void AskAgain()
        {
            if (!active) return;
            Native.SetThreadExecutionState(AwakeLogic.ReleaseFlags);
            ApplyExecutionState();
        }

        // The clock or the time zone of Windows changed: "Until ..." follows the new local time.
        private void OnTimeChanged(object sender, EventArgs e)
        {
            if (InvokeRequired) { BeginInvoke(new Action(ShowNewLocalTime)); return; }
            ShowNewLocalTime();
        }

        private void ShowNewLocalTime()
        {
            TimeZoneInfo.ClearCachedData();
            UpdateStatusText();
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
            heroCard.BackColor = Theme.Hero;
            lblBig.BackColor = lblDetail.BackColor = Theme.Hero;
            lblBig.ForeColor = Theme.Fg1;
            lblDetail.ForeColor = Theme.Fg2;
            updateBar.BackColor = Theme.SuccessFill;
            foreach (var card in new[] { keepCard, durationCard, screenCard, signInCard, startOnOpenCard })
                card.BackColor = Theme.Card;
            lblH.BackColor = lblM.BackColor = Theme.Card;
            nudHours.ApplyColors();
            nudMinutes.ApplyColors();
            lblVersion.BackColor = Theme.App;
            lblVersion.ForeColor = Theme.Fg2;
            Invalidate(true);
            if (IsHandleCreated) Native.SetDarkTitleBar(Handle, Theme.Dark);
            menu.Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.SetDarkTitleBar(Handle, Theme.Dark);
        }

        private void StartAwake()
        {
            if (ddKeepAwake.SelectedIndex == AwakeLogic.Timed)
            {
                if (!AwakeLogic.CanStart(false, AwakeLogic.Timed, nudHours.Value, nudMinutes.Value)) return;
                endTime = DateTime.UtcNow + AwakeLogic.Duration(nudHours.Value, nudMinutes.Value);
            }
            else
            {
                endTime = null;
            }

            BeginAwake(DateTime.UtcNow);

            if (ddScreen.SelectedIndex == AwakeLogic.ScreenOffNow) TurnScreenOff();
        }

        // After "Restart to update": carry on with the session the previous version was running.
        // The screen is not turned off again; the person has just clicked Restart. With the start
        // handed on too, "On for ..." counts on and the Duration fields show the set time again.
        private void ResumeAwake(ResumeState resume)
        {
            ddScreen.SelectedIndex = resume.Screen;
            ddKeepAwake.SelectedIndex = resume.EndUtc.HasValue ? AwakeLogic.Timed : AwakeLogic.UntilStopped;
            if (resume.EndUtc.HasValue && resume.StartUtc.HasValue)
            {
                TimeSpan set = AwakeLogic.SetTime(resume.StartUtc.Value, resume.EndUtc.Value);
                if (set.TotalMinutes >= 1 && set.TotalHours < nudHours.Maximum + 1)
                {
                    nudHours.Value = (int)set.TotalHours;
                    nudMinutes.Value = set.Minutes;
                }
            }
            endTime = resume.EndUtc;
            BeginAwake(resume.StartUtc ?? DateTime.UtcNow);
        }

        private void BeginAwake(DateTime startUtc)
        {
            active = true;
            startTime = startUtc;
            ApplyExecutionState();
            tick.Start();
            UpdateUi();
        }

        private void StopAwake()
        {
            active = false;
            endTime = null;
            tick.Stop();
            Native.SetThreadExecutionState(AwakeLogic.ReleaseFlags);
            UpdateUi();
        }

        private void ApplyExecutionState()
        {
            Native.SetThreadExecutionState(AwakeLogic.ExecutionFlags(ddScreen.SelectedIndex));
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!active) return;
            if (AwakeLogic.IsOver(endTime, DateTime.UtcNow))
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
            bool canStart = AwakeLogic.CanStart(active, ddKeepAwake.SelectedIndex, nudHours.Value, nudMinutes.Value);

            // Start is the primary action in the accent colour; Stop and Restart are neutral buttons.
            btnStartStop.Text = active ? "Stop" : "Start";
            btnStartStop.AccessibleName = active ? "Stop" : "Start";
            btnStartStop.Enabled = canStart;
            btnStartStop.Fill = active ? Theme.Control : Theme.Accent;
            btnStartStop.FillHover = active ? Theme.ControlHover : Theme.AccentHover;
            btnStartStop.FillPressed = active ? Theme.ControlPressed : Theme.AccentPressed;
            btnStartStop.TextColor = active ? Theme.Fg1 : Theme.OnAccent;
            btnStartStop.Stroke = active ? Theme.ButtonStroke : Color.Empty;
            btnStartStop.Invalidate();
            btnRestart.Fill = Theme.Control;
            btnRestart.FillHover = Theme.ControlHover;
            btnRestart.FillPressed = Theme.ControlPressed;
            btnRestart.TextColor = Theme.Fg1;
            btnRestart.Stroke = Theme.ButtonStroke;
            btnRestart.Invalidate();

            trayStartStop.Text = active ? "Stop" : "Start";
            trayStartStop.Enabled = canStart;
            ddKeepAwake.Enabled = ddScreen.Enabled = !active;
            nudHours.Enabled = nudMinutes.Enabled = !active;
            lblH.ForeColor = lblM.ForeColor = active ? Theme.FgDisabled : Theme.Fg2;
            Icon = active ? iconActive : iconIdle;
            tray.Icon = active ? trayActive : trayIdle;
            UpdateStatusText();
            Relayout();
        }

        private void UpdateStatusText()
        {
            DateTime? endLocal = AwakeLogic.LocalEnd(endTime);
            DateTime nowLocal = DateTime.Now;
            string big = AwakeLogic.BigText(active, DateTime.UtcNow, startTime, endTime);
            string detail = active
                ? AwakeLogic.ActiveDetail(ddScreen.SelectedIndex, endLocal, nowLocal)
                : AwakeLogic.IdleDetail(ddKeepAwake.SelectedIndex, nudHours.Value, nudMinutes.Value);

            // A very long time ("On for 100:00:00") gets the next smaller size instead of being cut off.
            Font bigFont = Theme.TextWidth(big, Theme.TitleLarge) <= heroTextW ? Theme.TitleLarge : Theme.Subtitle;
            if (lblBig.Font != bigFont) lblBig.Font = bigFont;
            lblBig.Text = big;
            if (lblDetail.Text != detail)
            {
                lblDetail.Text = detail;
                Relayout();
            }

            tray.Text = AwakeLogic.TrayTip(active, endLocal, nowLocal);
        }

        private void TurnScreenOff()
        {
            // Short delay so the mouse-up from clicking Start doesn't immediately wake the screen.
            var t = new Timer { Interval = 700 };
            t.Tick += delegate
            {
                t.Stop();
                t.Dispose();
                if (!active) return; // Stopped again in the meantime.
                Native.SendMessage(Handle, Native.WM_SYSCOMMAND, (IntPtr)Native.SC_MONITORPOWER, (IntPtr)Native.MONITOR_OFF);
            };
            t.Start();
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            FitScreen();
            Activate();
        }

        // Stay Awake was started a second time: that copy asks this one to show its window.
        protected override void WndProc(ref Message m)
        {
            if (SingleInstance.ShowMessage != 0 && m.Msg == SingleInstance.ShowMessage)
            {
                ShowFromTray();
                return;
            }
            base.WndProc(ref m);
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
            // Nothing is cleaned up here: Windows also asks this when it shuts down, and that
            // shutdown can still be cancelled, after which the app carries on as it was.
            base.OnFormClosing(e);
        }

        // The window is really closed: the app exits.
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.TimeChanged -= OnTimeChanged;
            tick.Stop();
            Native.SetThreadExecutionState(AwakeLogic.ReleaseFlags);
            updater.InstallOnExit();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosed(e);
        }

        // Icons are embedded resources, generated by make-icon.ps1.
        private static Icon LoadIcon(string name, Size size)
        {
            using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream(name))
                return size.IsEmpty ? new Icon(stream) : new Icon(stream, size);
        }
    }

    // Only one Stay Awake runs at a time for each person signed in to Windows. The running copy
    // holds a named mutex; a second copy asks the running one to show its window and exits.
    internal sealed class SingleInstance : IDisposable
    {
        private const string MutexName = @"Local\StayAwake-3c1f6a52-8f0b-4d67-9a54-2f1c7e0b6d19";

        // A message of this app's own that every copy knows by the same number. 0 when Windows
        // could not register it.
        public static readonly int ShowMessage = RegisterShowMessage();

        private System.Threading.Mutex mutex;
        private bool owned;

        private static int RegisterShowMessage()
        {
            try { return (int)Native.RegisterWindowMessage("StayAwake.Show-3c1f6a52-8f0b-4d67-9a54-2f1c7e0b6d19"); }
            catch (Exception) { return 0; }
        }

        // True when this copy is the one that runs. waitMs: how long to wait for a copy that is
        // still closing (after "Restart to update").
        public bool Acquire(int waitMs)
        {
            try
            {
                mutex = new System.Threading.Mutex(false, MutexName);
            }
            catch (Exception)
            {
                // Windows refused the mutex itself: run without the check instead of not at all.
                return true;
            }
            try
            {
                owned = mutex.WaitOne(waitMs, false);
            }
            catch (System.Threading.AbandonedMutexException)
            {
                // The copy that held it was ended without cleaning up: it is this copy's now.
                owned = true;
            }
            return owned;
        }

        // Asks the running copy to show its window, and lets it come to the front.
        public static void ShowRunning()
        {
            if (ShowMessage == 0) return;
            try
            {
                Native.AllowSetForegroundWindow(Native.ASFW_ANY);
                Native.PostMessage(Native.HWND_BROADCAST, (uint)ShowMessage, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception) { }
        }

        public void Dispose()
        {
            if (mutex == null) return;
            if (owned)
            {
                try { mutex.ReleaseMutex(); } catch (Exception) { }
                owned = false;
            }
            mutex.Close();
            mutex = null;
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Before anything else, and before the leftovers of an update are cleaned up
            // (Updater.Start): a second copy must not touch the files of the running one.
            using (var instance = new SingleInstance())
            {
                if (!instance.Acquire(AwakeLogic.InstanceWaitMs(args)))
                {
                    if (!AwakeLogic.StartsInTray(args)) SingleInstance.ShowRunning();
                    return;
                }
                Run(args);
            }
        }

        private static void Run(string[] args)
        {
            // Sharp text and drawing on high-DPI screens; layout sizes are scaled with Theme.S.
            try { Native.SetProcessDPIAware(); } catch (EntryPointNotFoundException) { }
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
                Theme.Scale = g.DpiX / 96f;

            // For the screenshots only: "--show-update-notice 1.5.0" shows the update notice. It
            // only works in a build that never updates itself (version 0.0.0), not in a release.
            string previewUpdate = UpdateLogic.PreviewVersion(args, Assembly.GetExecutingAssembly().GetName().Version);

            // After "Restart to update": the session the previous version was running.
            ResumeState resume = AwakeLogic.ParseResume(args, DateTime.UtcNow);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.Load();
            Application.Run(new MainForm(previewUpdate, resume, AwakeLogic.StartsWhenOpened(Settings.StartOnOpen, args), AwakeLogic.StartsInTray(args)));
        }
    }
}

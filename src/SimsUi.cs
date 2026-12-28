// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
//
// Shared look for the launcher and the setup, in the style of the game's user interface:
// dark blue panels, light blue frames, rounded buttons, a comic-style font and an own logo
// (a monitor with a widescreen arrow). No names, logos or graphics of the game are used.
// Everything is drawn by code.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// The two languages of the launcher and the setup: German if Windows is set to German, otherwise English, until the user chooses
// one with the LanguageSwitch
static class T
{
    static bool german = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
    public static bool De
    {
        get { return german; }
        set { german = value; CultureInfo.DefaultThreadCurrentUICulture = Thread.CurrentThread.CurrentUICulture = Culture; } // for the messages of .NET
    }
    public static CultureInfo Culture { get { return CultureInfo.GetCultureInfo(german ? "de-DE" : "en-US"); } }
    public static string Code { get { return german ? "de" : "en"; } }
    public static string S(string en, string de) { return german ? de : en; }

    // The choice is kept with the settings of the launcher
    public static void Load(string ini)
    {
        string[] lines;
        try { lines = File.ReadAllLines(ini); }
        catch (IOException) { return; }
        catch (UnauthorizedAccessException) { return; }
        foreach (string l in lines)
        {
            string s = l.Replace(" ", "").ToLowerInvariant();
            if (s == "language=de" || s == "language=en") De = s == "language=de";
        }
    }
}

static class SimsTheme
{
    public static readonly Color BgTop = Color.FromArgb(38, 72, 150);
    public static readonly Color BgBottom = Color.FromArgb(10, 24, 70);
    public static readonly Color PanelFill = Color.FromArgb(150, 8, 20, 62);
    public static readonly Color PanelBorder = Color.FromArgb(120, 170, 240);
    public static readonly Color Title = Color.FromArgb(175, 210, 255);
    public static readonly Color Text = Color.FromArgb(240, 245, 255);
    public static readonly Color TextDim = Color.FromArgb(150, 170, 215);
    public static readonly Color Field = Color.FromArgb(14, 32, 88);
    public static readonly Color FieldBorder = Color.FromArgb(95, 140, 215);
    public static readonly Color Highlight = Color.FromArgb(70, 125, 215);
    public static readonly Color Good = Color.FromArgb(140, 235, 110);
    public static readonly Color Warn = Color.FromArgb(255, 200, 95);
    public static readonly Color Bad = Color.FromArgb(255, 125, 115);

    static string family;
    // The game uses a comic-style font; Comic Sans MS ships with Windows. Fallback: Segoe UI.
    public static string FontFamilyName
    {
        get
        {
            if (family == null)
            {
                family = "Segoe UI";
                try
                {
                    using (var fc = new InstalledFontCollection())
                        foreach (var f in fc.Families) if (f.Name == "Comic Sans MS") { family = f.Name; break; }
                }
                catch { }
            }
            return family;
        }
    }
    public static Font Font(float size, FontStyle style = FontStyle.Regular) { return new Font(FontFamilyName, size * fontZoom, style); }

    // Enlargement of all fonts and sizes: the Windows scaling (125 %, 150 % …), but never so much that a window of this
    // height (at 100 %) no longer fits on the screen. Otherwise the buttons could end up below the taskbar.
    public static float Zoom = 1;
    static float fontZoom = 1;
    public static void FitScreen(int height)
    {
        float scaling;
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scaling = g.DpiY / 96f;
        float room = Screen.FromPoint(Control.MousePosition).WorkingArea.Height / (float)height;
        Zoom = Math.Max(0.6f, Math.Min(scaling, room));
        fontZoom = Zoom / scaling; // font sizes are in points, Windows enlarges those by itself
    }
    public static int Zoomed(float size) { return (int)Math.Round(size * Zoom); }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Own logo: a monitor with a double arrow (widescreen). Drawn into the square r.
    public static void DrawLogo(Graphics g, RectangleF r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Math.Min(r.Width, r.Height), x0 = r.X + (r.Width - s) / 2, y0 = r.Y + (r.Height - s) / 2;
        Func<float, float, float, float, RectangleF> R = (x, y, w, h) => new RectangleF(x0 + x * s, y0 + y * s, w * s, h * s);
        var navy = Color.FromArgb(10, 22, 60);
        float line = Math.Max(1f, s / 24f);
        // stand
        var neck = R(0.42f, 0.70f, 0.16f, 0.16f);
        using (var b = new LinearGradientBrush(neck, Color.FromArgb(120, 165, 235), Color.FromArgb(45, 85, 170), LinearGradientMode.Horizontal)) g.FillRectangle(b, neck);
        var foot = R(0.24f, 0.83f, 0.52f, 0.11f);
        using (var path = Round(foot, foot.Height / 2))
        {
            using (var b = new LinearGradientBrush(foot, Color.FromArgb(160, 200, 250), Color.FromArgb(45, 85, 170), LinearGradientMode.Vertical)) g.FillPath(b, path);
            using (var p = new Pen(navy, line)) g.DrawPath(p, path);
        }
        // frame
        var body = R(0.03f, 0.08f, 0.94f, 0.66f);
        using (var path = Round(body, s * 0.09f))
        {
            using (var b = new LinearGradientBrush(body, Color.FromArgb(190, 220, 255), Color.FromArgb(55, 100, 190), LinearGradientMode.Vertical)) g.FillPath(b, path);
            using (var p = new Pen(navy, line)) g.DrawPath(p, path);
        }
        // screen
        var scr = R(0.10f, 0.15f, 0.80f, 0.52f);
        using (var path = Round(scr, s * 0.04f))
        {
            using (var b = new LinearGradientBrush(scr, Color.FromArgb(40, 80, 165), Color.FromArgb(8, 20, 62), LinearGradientMode.Vertical)) g.FillPath(b, path);
            var gloss = new RectangleF(scr.X, scr.Y, scr.Width, scr.Height * 0.45f);
            using (var gp = Round(gloss, s * 0.04f))
            using (var b = new LinearGradientBrush(gloss, Color.FromArgb(60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical)) g.FillPath(b, gp);
        }
        // double arrow across the screen
        float cy = scr.Y + scr.Height / 2, ax = scr.X + scr.Width * 0.10f, bx = scr.Right - scr.Width * 0.10f;
        float head = scr.Height * 0.36f, half = scr.Height * 0.30f;
        using (var p = new Pen(Good, Math.Max(1.2f, s * 0.085f)) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
            g.DrawLine(p, ax + head * 0.8f, cy, bx - head * 0.8f, cy);
        using (var b = new SolidBrush(Good))
        {
            g.FillPolygon(b, new[] { new PointF(ax, cy), new PointF(ax + head, cy - half), new PointF(ax + head, cy + half) });
            g.FillPolygon(b, new[] { new PointF(bx, cy), new PointF(bx - head, cy - half), new PointF(bx - head, cy + half) });
        }
    }

    // Window icon made from the logo (sizes 16..48 as 32-bit images, 256 as PNG)
    static Icon appIcon;
    public static Icon AppIcon
    {
        get
        {
            if (appIcon == null)
                try { appIcon = new Icon(new MemoryStream(IconBytes(16, 20, 24, 32, 48))); } catch { }
            return appIcon;
        }
    }

    public static Bitmap LogoBitmap(int n)
    {
        var bmp = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            DrawLogo(g, new RectangleF(0, 0, n, n));
        }
        return bmp;
    }

    public static byte[] IconBytes(params int[] sizes)
    {
        var images = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
        {
            int n = sizes[i];
            using (var bmp = LogoBitmap(n))
            using (var ms = new MemoryStream())
            {
                if (n >= 256) bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                else
                {
                    var w = new BinaryWriter(ms);
                    int maskRow = ((n + 31) / 32) * 4;
                    w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
                    w.Write(0); w.Write(n * n * 4 + maskRow * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                    for (int y = n - 1; y >= 0; y--)
                        for (int x = 0; x < n; x++) { var c = bmp.GetPixel(x, y); w.Write(c.B); w.Write(c.G); w.Write(c.R); w.Write(c.A); }
                    w.Write(new byte[maskRow * n]);
                    w.Flush();
                }
                images[i] = ms.ToArray();
            }
        }
        using (var ms = new MemoryStream())
        {
            var w = new BinaryWriter(ms);
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int n = sizes[i];
                w.Write((byte)(n >= 256 ? 0 : n)); w.Write((byte)(n >= 256 ? 0 : n)); w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32); w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (var img in images) w.Write(img);
            w.Flush();
            return ms.ToArray();
        }
    }

    // Colours and fonts for ordinary controls (labels, fields, lists); called once for the whole form
    public static void Apply(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is SimsButton || c is SimsBox || c is SimsHeader || c is SimsCheckBox) { }
            else if (c is ComboBox) StyleCombo((ComboBox)c);
            else if (c is TextBox || c is NumericUpDown) { c.BackColor = Field; c.ForeColor = Text; if (c is TextBox) ((TextBox)c).BorderStyle = BorderStyle.FixedSingle; else ((NumericUpDown)c).BorderStyle = BorderStyle.FixedSingle; }
            else if (c is Label) { c.BackColor = Color.Transparent; if (c.ForeColor == SystemColors.ControlText) c.ForeColor = Text; }
            else if (c is Panel) c.BackColor = Color.Transparent; // TableLayoutPanel, FlowLayoutPanel
            Apply(c);
        }
    }

    public const int ComboHeight = 28; // at 100 %
    public static void StyleCombo(ComboBox cb)
    {
        cb.FlatStyle = FlatStyle.Flat;
        cb.BackColor = Field;
        cb.ForeColor = Text;
        cb.DrawMode = DrawMode.OwnerDrawFixed;
        cb.ItemHeight = cb.DropDownStyle == ComboBoxStyle.DropDownList ? Math.Max(cb.Font.Height, (int)(ComboHeight * Zoom) - 6) // Windows adds 6 pixels for the frame
            : cb.Font.Height + 4;
        cb.DrawItem += (o, e) =>
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(sel ? Highlight : Field)) e.Graphics.FillRectangle(b, e.Bounds);
            var col = cb.Enabled ? Text : TextDim;
            TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), cb.Font, new Rectangle(e.Bounds.X + 3, e.Bounds.Y, e.Bounds.Width - 3, e.Bounds.Height), col,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
    }

    // Labels: no grey etched "disabled" text on the dark background, just a dimmer colour
    public static void SetDim(Label l, bool enabled) { l.ForeColor = enabled ? Text : TextDim; }
}

// Form with the blue gradient background
class SimsForm : Form
{
    public SimsForm()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = SimsTheme.BgBottom;
        ForeColor = SimsTheme.Text;
        Font = SimsTheme.Font(9.5f);
        AutoScaleMode = AutoScaleMode.None; // see SimsTheme.FitScreen
    }
    // Enlarging changes the size after Windows has placed the window, so it has to be centred again (WinForms does this
    // by itself for dialogs only). Otherwise its lower part with the buttons could end up outside the screen.
    protected override void OnLoad(EventArgs e)
    {
        if (SimsTheme.Zoom != 1) Scale(new SizeF(SimsTheme.Zoom, SimsTheme.Zoom));
        base.OnLoad(e);
        if (!Modal && StartPosition == FormStartPosition.CenterScreen) CenterToScreen();
    }

    // The program runs until its main window is closed. ReplaceBy puts another one in its place, for the change of the language.
    static ApplicationContext running;
    public static void Run(SimsForm main) { Application.Run(running = new ApplicationContext(main)); }
    protected void ReplaceBy(SimsForm next, Control focus)
    {
        next.ActiveControl = focus;
        next.StartPosition = FormStartPosition.Manual;
        next.Location = Location;
        running.MainForm = next;
        next.Show();
        next.Location = Location; // enlarging moves it, see OnLoad
        Close();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var r = ClientRectangle;
        if (r.Width <= 0 || r.Height <= 0) return;
        using (var b = new LinearGradientBrush(r, SimsTheme.BgTop, SimsTheme.BgBottom, LinearGradientMode.Vertical)) e.Graphics.FillRectangle(b, r);
        // faint diagonal stripes, like the game's panels
        using (var p = new Pen(Color.FromArgb(10, 255, 255, 255), 6))
            for (int x = -r.Height; x < r.Width; x += 26) e.Graphics.DrawLine(p, x, r.Height, x + r.Height, 0);
    }
}

// Title bar inside the window: logo, big title, subtitle
class SimsHeader : Control
{
    public string Subtitle;
    readonly int width; // at 100 %
    public SimsHeader(string title, string subtitle, int width)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Text = title; Subtitle = subtitle;
        this.width = width;
        Size = new Size(width, 74);
        Anchor = AnchorStyles.Left | AnchorStyles.Right; // as wide as the window
        Margin = new Padding(3, 0, 3, 10);
    }
    // When the window is enlarged, the header is already as wide as the window. Enlarging that would count twice, because
    // Windows has enlarged the texts in the window before.
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        Width = width;
        base.ScaleControl(factor, specified);
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        foreach (Control c in Controls) c.Left = Width - c.Width; // the LanguageSwitch
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float z = SimsTheme.Zoom, w = Width / z, h = Height / z;
        g.ScaleTransform(z, z); // all sizes below are for 100 %
        SimsTheme.DrawLogo(g, new RectangleF(2, 4, 56, 56));
        using (var f = new Font(SimsTheme.FontFamilyName, 28f, FontStyle.Bold, GraphicsUnit.Pixel))
        {
            using (var sh = new SolidBrush(Color.FromArgb(120, 0, 0, 30))) g.DrawString(Text, f, sh, 70, 3);
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, 10, 40), Color.White, SimsTheme.Title, LinearGradientMode.Vertical)) g.DrawString(Text, f, b, 68, 1);
        }
        using (var f = new Font(SimsTheme.FontFamilyName, 9.5f * 96 / 72, FontStyle.Regular, GraphicsUnit.Pixel))
        using (var b = new SolidBrush(SimsTheme.TextDim)) g.DrawString(Subtitle ?? "", f, b, 70, 44);
        using (var p = new Pen(Color.FromArgb(90, SimsTheme.PanelBorder), 1)) g.DrawLine(p, 68, h - 2, w - 2, h - 2);
    }
}

// Switch for the language at the top right of the header: both are visible, the current one is highlighted
class LanguageSwitch : Panel
{
    public LanguageSwitch(SimsHeader header, Action changed)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
        BackColor = Color.Transparent;
        SetBounds(0, 6, 164, 30); // the header puts it at the right
        Controls.Add(new Half("Deutsch", true, changed));
        Controls.Add(new Half("English", false, changed));
        header.Controls.Add(this);
    }
    public Control Current { get { return Controls[T.De ? 0 : 1]; } }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 1, Width - 3, Height - 3);
        using (var path = SimsTheme.Round(r, r.Height / 2))
        {
            using (var b = new SolidBrush(SimsTheme.Field)) e.Graphics.FillPath(b, path);
            using (var p = new Pen(SimsTheme.FieldBorder, 1.3f)) e.Graphics.DrawPath(p, path);
        }
    }

    class Half : RadioButton
    {
        bool hover;
        public Half(string name, bool german, Action changed)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = SimsTheme.Font(9f);
            Text = name;
            SetBounds(german ? 3 : 82, 3, 79, 24);
            Checked = T.De == german;
            CheckedChanged += (o, e) =>
            {
                if (!Checked) return;
                T.De = german;
                BeginInvoke(changed); // later, because the window with this control closes
            };
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            InvokePaintBackground(this, e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Checked)
            {
                var r = new RectangleF(1, 1, Width - 3, Height - 3);
                using (var path = SimsTheme.Round(r, r.Height / 2))
                {
                    using (var b = new LinearGradientBrush(r, Color.FromArgb(95, 145, 230), Color.FromArgb(28, 62, 150), LinearGradientMode.Vertical)) g.FillPath(b, path);
                    using (var p = new Pen(Focused ? Color.White : Color.FromArgb(200, 225, 255), 1.4f)) g.DrawPath(p, path);
                }
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled && (Checked || hover) ? Color.White : SimsTheme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

// Rounded panel with a title, used instead of the grey GroupBox
class SimsBox : GroupBox
{
    public SimsBox(string title)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        Text = title;
        BackColor = Color.Transparent;
        ForeColor = SimsTheme.Text;
    }
    public override Rectangle DisplayRectangle
    {
        get
        {
            int th = TitleFont.Height + 6;
            return new Rectangle(Padding.Left + 4, th + Padding.Top, Math.Max(0, Width - Padding.Horizontal - 8), Math.Max(0, Height - th - Padding.Vertical - 4));
        }
    }
    // AutoSize: size from the contents plus the own title and frame (the GroupBox calculation assumes the system font).
    // The Visible property of the contents must not matter: it is false as long as the window has not been shown, and
    // Windows would then place the window with a much too small height.
    public override Size GetPreferredSize(Size proposed)
    {
        int th = TitleFont.Height + 6, w = 0, h = 0;
        int innerW = proposed.Width > 0 && proposed.Width < 10000 ? proposed.Width - Padding.Horizontal - 8 : 0;
        foreach (Control c in Controls)
        {
            var ps = c.GetPreferredSize(new Size(Math.Max(0, innerW - c.Margin.Horizontal), 0));
            w = Math.Max(w, ps.Width + c.Margin.Horizontal);
            h += ps.Height + c.Margin.Vertical;
        }
        return new Size(w + Padding.Horizontal + 8, h + th + Padding.Vertical + 4);
    }
    Font titleFont;
    Font TitleFont { get { return titleFont ?? (titleFont = SimsTheme.Font(10.5f, FontStyle.Bold)); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int th = TitleFont.Height;
        var r = new RectangleF(1, th / 2f, Width - 3, Height - th / 2f - 2);
        using (var path = SimsTheme.Round(r, 10))
        {
            using (var b = new SolidBrush(SimsTheme.PanelFill)) g.FillPath(b, path);
            using (var p = new Pen(SimsTheme.PanelBorder, 1.6f)) g.DrawPath(p, path);
        }
        var sz = TextRenderer.MeasureText(Text, TitleFont);
        var tr = new RectangleF(14, 0, sz.Width + 10, th + 2);
        using (var path = SimsTheme.Round(tr, (th + 2) / 2f))
        {
            using (var b = new LinearGradientBrush(tr, Color.FromArgb(70, 120, 210), Color.FromArgb(25, 55, 140), LinearGradientMode.Vertical)) g.FillPath(b, path);
            using (var p = new Pen(SimsTheme.PanelBorder, 1.2f)) g.DrawPath(p, path);
        }
        TextRenderer.DrawText(g, Text, TitleFont, Rectangle.Round(tr), SimsTheme.Title, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

// Rounded, shiny button; Primary = green like the arrow in the logo
class SimsButton : Button
{
    public bool Primary;
    bool hover, down;
    public SimsButton()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        ForeColor = Color.White;
        Font = SimsTheme.Font(10f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        Height = 34;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Parent != null) InvokePaintBackground(this, e); // transparent corners
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f);
        Color top, bot;
        if (!Enabled) { top = Color.FromArgb(90, 105, 140); bot = Color.FromArgb(55, 65, 95); }
        else if (Primary) { top = hover ? Color.FromArgb(150, 235, 110) : Color.FromArgb(120, 215, 85); bot = Color.FromArgb(35, 125, 35); }
        else { top = hover ? Color.FromArgb(125, 175, 245) : Color.FromArgb(95, 145, 230); bot = Color.FromArgb(28, 62, 150); }
        if (down) { var t = top; top = bot; bot = t; }
        using (var path = SimsTheme.Round(r, r.Height / 2))
        {
            using (var b = new LinearGradientBrush(r, top, bot, LinearGradientMode.Vertical)) g.FillPath(b, path);
            var gloss = new RectangleF(r.X + r.Height / 4, r.Y + 2, r.Width - r.Height / 2, r.Height * 0.42f);
            using (var gp = SimsTheme.Round(gloss, gloss.Height / 2))
            using (var b = new LinearGradientBrush(gloss, Color.FromArgb(Enabled ? 110 : 40, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical)) g.FillPath(b, gp);
            using (var p = new Pen(Enabled ? (Focused ? Color.White : Color.FromArgb(200, 225, 255)) : Color.FromArgb(120, 140, 180), Focused ? 2f : 1.4f)) g.DrawPath(p, path);
        }
        var tr = Rectangle.Round(r);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(tr.X + 1, tr.Y + 1, tr.Width, tr.Height), Color.FromArgb(120, 0, 0, 40), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, Text, Font, tr, Enabled ? Color.White : Color.FromArgb(185, 195, 215), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// Check box with a rounded field and a green tick
class SimsCheckBox : CheckBox
{
    public SimsCheckBox()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        ForeColor = SimsTheme.Text;
        Cursor = Cursors.Hand;
    }
    public override Size GetPreferredSize(Size proposed)
    {
        var s = TextRenderer.MeasureText(Text, Font);
        return new Size(s.Width + SimsTheme.Zoomed(28), Math.Max(SimsTheme.Zoomed(22), s.Height + 6));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Parent != null) InvokePaintBackground(this, e);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int box = SimsTheme.Zoomed(16);
        var plain = g.Save();
        g.TranslateTransform(2, (Height - box) / 2);
        g.ScaleTransform(SimsTheme.Zoom, SimsTheme.Zoom);
        var r = new RectangleF(0, 0, 16, 16);
        using (var path = SimsTheme.Round(r, 4))
        {
            using (var b = new LinearGradientBrush(r, SimsTheme.Field, Color.FromArgb(30, 60, 140), LinearGradientMode.Vertical)) g.FillPath(b, path);
            using (var p = new Pen(Focused ? Color.White : SimsTheme.PanelBorder, 1.4f)) g.DrawPath(p, path);
        }
        if (Checked)
            using (var p = new Pen(Enabled ? SimsTheme.Good : SimsTheme.TextDim, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[] { new PointF(3.5f, 8.5f), new PointF(7f, 12f), new PointF(13f, 3.5f) });
        g.Restore(plain);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(box + 9, 0, Width - box - 9, Height), Enabled ? ForeColor : SimsTheme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
    }
}

// Message box in the same look
static class SimsMsg
{
    public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None)
    {
        using (var f = new SimsForm())
        {
            f.Text = caption;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = owner == null;
            f.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            f.AutoSize = true; f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            f.Padding = new Padding(14);
            try { var o = owner as Form; f.Icon = o != null && o.Icon != null ? o.Icon : SimsTheme.AppIcon; } catch { }
            var root = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.Transparent };
            f.Controls.Add(root);
            var mark = new SymbolBox(icon) { Width = 44, Height = 52, Margin = new Padding(0, 0, 12, 0) };
            root.Controls.Add(mark, 0, 0);
            var lbl = new Label { Text = text, AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = SimsTheme.Text, BackColor = Color.Transparent, Margin = new Padding(0, 6, 0, 14) };
            root.Controls.Add(lbl, 1, 0);
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0) };
            root.Controls.Add(row, 0, 1);
            root.SetColumnSpan(row, 2);
            Func<string, DialogResult, bool, SimsButton> add = (t, r, primary) =>
            {
                var b = new SimsButton { Text = t, DialogResult = r, Width = 110, Primary = primary, Margin = new Padding(6, 0, 0, 0) };
                row.Controls.Add(b);
                return b;
            };
            switch (buttons)
            {
                case MessageBoxButtons.YesNo:
                    f.CancelButton = add(T.S("No", "Nein"), DialogResult.No, false);
                    f.AcceptButton = add(T.S("Yes", "Ja"), DialogResult.Yes, true);
                    break;
                case MessageBoxButtons.OKCancel:
                    f.CancelButton = add(T.S("Cancel", "Abbrechen"), DialogResult.Cancel, false);
                    f.AcceptButton = add("OK", DialogResult.OK, true);
                    break;
                default:
                    var ok = add("OK", DialogResult.OK, true);
                    f.AcceptButton = ok; f.CancelButton = ok;
                    break;
            }
            if (icon == MessageBoxIcon.Error) System.Media.SystemSounds.Hand.Play();
            else if (icon == MessageBoxIcon.Warning) System.Media.SystemSounds.Exclamation.Play();
            return owner != null ? f.ShowDialog(owner) : f.ShowDialog();
        }
    }

    // Round sign: red "!" for errors, orange "!" for warnings, blue "?" for questions, blue "i" otherwise
    class SymbolBox : Control
    {
        readonly MessageBoxIcon icon;
        public SymbolBox(MessageBoxIcon i)
        {
            icon = i;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c; string sign;
            if (icon == MessageBoxIcon.Error) { c = Color.FromArgb(220, 60, 50); sign = "!"; }
            else if (icon == MessageBoxIcon.Warning) { c = Color.FromArgb(240, 170, 40); sign = "!"; }
            else if (icon == MessageBoxIcon.Question) { c = Color.FromArgb(60, 125, 225); sign = "?"; }
            else { c = Color.FromArgb(60, 125, 225); sign = "i"; }
            float z = SimsTheme.Zoom;
            var r = new RectangleF(4 * z, 8 * z, 34 * z, 34 * z);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
            using (var p = new Pen(Color.White, 2)) g.DrawEllipse(p, r);
            using (var f = SimsTheme.Font(17f, FontStyle.Bold))
                TextRenderer.DrawText(g, sign, f, Rectangle.Round(r), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

// Desktop shortcuts through the Windows Script Host (no extra libraries)
static class ShellLink
{
    public static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }

    public static void Create(string lnkPath, string target, string args, string workDir, string icon, string description)
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(t);
        object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
        Type lt = lnk.GetType();
        lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
        if (!string.IsNullOrEmpty(args)) lt.InvokeMember("Arguments", BindingFlags.SetProperty, null, lnk, new object[] { args });
        lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir });
        if (!string.IsNullOrEmpty(icon)) lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { icon });
        if (!string.IsNullOrEmpty(description)) lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { description });
        lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
    }

    public static string Target(string lnkPath)
    {
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            return lnk.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, lnk, null) as string;
        }
        catch { return null; }
    }
}

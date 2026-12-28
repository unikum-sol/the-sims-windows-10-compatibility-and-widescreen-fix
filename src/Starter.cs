// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Die Sims Starter - Einstellungsmenue und Startprogramm
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("SimsWrap Starter")]
[assembly: System.Reflection.AssemblyProduct("the-sims-windows-10-compatibility-and-widescreen-fix")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors, AGPL-3.0-or-later")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]

static class Native
{
    [DllImport("user32")] public static extern bool SetProcessDPIAware();
    [DllImport("user32", CharSet = CharSet.Ansi)] public static extern bool EnumDisplaySettingsA(string dev, int n, ref DEVMODE dm);

    // Prozess angehalten starten, um die Spielaufloesung im Speicher einzutragen
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct STARTUPINFO
    {
        public int cb; public string lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, int flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32", SetLastError = true)] public static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int n, out IntPtr read);
    [DllImport("kernel32", SetLastError = true)] public static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int n, out IntPtr written);
    [DllImport("kernel32", SetLastError = true)] public static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, IntPtr size, int prot, out int old);
    [DllImport("kernel32")] public static extern bool FlushInstructionCache(IntPtr h, IntPtr addr, IntPtr size);
    [DllImport("kernel32")] public static extern int ResumeThread(IntPtr h);
    [DllImport("kernel32")] public static extern bool TerminateProcess(IntPtr h, int code);
    [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("ntdll")] public static extern int NtQueryInformationProcess(IntPtr h, int cls, IntPtr[] info, int len, out int retLen);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields;
        public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
}

class Item
{
    public string Text; public object Value;
    public Item(string t, object v) { Text = t; Value = v; }
    public override string ToString() { return Text; }
}

class Mode { public int W, H, Hz; }

class Settings
{
    public bool Enabled = true;
    public string Mode = "Fullscreen";
    public string Monitor = "";
    public int OutputW, OutputH, OutputHz;
    public int WindowW, WindowH;
    public string Scaling = "aspect";
    public string Filter = "smooth";
    public int MaxFps = 60;
    public bool Log = true;
    public int GameW = 1024, GameH = 768;
    public bool SkipIntro = true, SkipVerify = true, NoSound = false, NoDx6 = false;
    public bool AskAccess = true; // vor dem Start fragen, ob ein geschuetzter Spielordner freigegeben werden soll
    public string Language = "";  // "de" oder "en", sonst wie Windows

    public static Settings Load(string path)
    {
        var s = new Settings();
        if (!File.Exists(path)) return s;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            int eq = line.IndexOf('=');
            if (eq < 0 || line.StartsWith(";") || line.StartsWith("[")) continue;
            string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
            int n; int.TryParse(v, out n);
            switch (k)
            {
                case "enabled": s.Enabled = n != 0; break;
                case "mode": s.Mode = v; break;
                case "monitor": s.Monitor = v; break;
                case "outputwidth": s.OutputW = n; break;
                case "outputheight": s.OutputH = n; break;
                case "outputrefresh": s.OutputHz = n; break;
                case "windowwidth": s.WindowW = n; break;
                case "windowheight": s.WindowH = n; break;
                case "scaling": s.Scaling = v.ToLowerInvariant(); break;
                case "filter": s.Filter = v.ToLowerInvariant(); break;
                case "maxfps": s.MaxFps = n; break;
                case "log": s.Log = n != 0; break;
                case "gameresolution":
                    {
                        // "1024", "800" (alte Form) oder "BreitexHoehe"
                        var p = v.ToLowerInvariant().Split('x');
                        int gw, gh;
                        if (p.Length == 2 && int.TryParse(p[0], out gw) && int.TryParse(p[1], out gh) && gw >= 640 && gh >= 480 && gw <= 4096 && gh <= 4096) { s.GameW = gw; s.GameH = gh; }
                        else if (n == 800) { s.GameW = 800; s.GameH = 600; }
                        else { s.GameW = 1024; s.GameH = 768; }
                        break;
                    }
                case "skipintro": s.SkipIntro = n != 0; break;
                case "skipverify": s.SkipVerify = n != 0; break;
                case "nosound": s.NoSound = n != 0; break;
                case "nodx6": s.NoDx6 = n != 0; break;
                case "askaccess": s.AskAccess = n != 0; break;
                case "language": s.Language = v.ToLowerInvariant(); break;
            }
        }
        return s;
    }

    public void Save(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine(T.S("; Settings for The Sims (written by 'Die Sims Starter')", "; Einstellungen fuer Die Sims (geschrieben von 'Die Sims Starter')"));
        sb.AppendLine("[Display]");
        sb.AppendLine("Enabled=" + (Enabled ? 1 : 0));
        sb.AppendLine("Mode=" + Mode);
        sb.AppendLine("Monitor=" + Monitor);
        sb.AppendLine("OutputWidth=" + OutputW);
        sb.AppendLine("OutputHeight=" + OutputH);
        sb.AppendLine("OutputRefresh=" + OutputHz);
        sb.AppendLine("WindowWidth=" + WindowW);
        sb.AppendLine("WindowHeight=" + WindowH);
        sb.AppendLine("Scaling=" + Scaling);
        sb.AppendLine("Filter=" + Filter);
        sb.AppendLine("MaxFps=" + MaxFps);
        sb.AppendLine("Log=" + (Log ? 1 : 0));
        sb.AppendLine("[Game]");
        sb.AppendLine("GameResolution=" + GameW + "x" + GameH);
        sb.AppendLine("SkipIntro=" + (SkipIntro ? 1 : 0));
        sb.AppendLine("SkipVerify=" + (SkipVerify ? 1 : 0));
        sb.AppendLine("NoSound=" + (NoSound ? 1 : 0));
        sb.AppendLine("NoDx6=" + (NoDx6 ? 1 : 0));
        sb.AppendLine("AskAccess=" + (AskAccess ? 1 : 0));
        sb.AppendLine("[Launcher]");
        sb.AppendLine("Language=" + Language);
        // Von einer CD kopierte Dateien tragen oft noch das Merkmal "Schreibgeschuetzt"
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) try { File.SetAttributes(path, FileAttributes.Normal); } catch { }
        File.WriteAllText(path, sb.ToString(), Encoding.ASCII);
    }
}

partial class StarterForm : SimsForm
{
    static readonly string dir = AppDomain.CurrentDomain.BaseDirectory, userDir = GameCheck.UserDir(dir); // userDir: Ersatz fuer einen schreibgeschuetzten Spielordner
    static readonly string exePath = Path.Combine(dir, "Sims.exe");
    readonly string profilePath; // gesetzt beim Direktstart ueber eine Desktop-Verknuepfung
    Settings s;

    ComboBox cbMode, cbMonitor, cbOutput, cbWindow, cbGameRes, cbScaling, cbFilter;
    ComboBox cbFps;
    SimsCheckBox chkIntro, chkVerify, chkSound, chkLog, chkDx6;
    Label lblOutput, lblWindow, lblStatus;
    SimsButton btnPlay, btnSave;
    readonly LanguageSwitch language;

    // current: Einstellungen aus einem schon offenen Fenster, siehe LanguageChanged
    public StarterForm(string profile = null, Settings current = null)
    {
        if (profile != null) profilePath = Path.IsPathRooted(profile) ? profile : Newest(profile);
        s = current ?? Settings.Load(profilePath ?? Newest("SimsWrap.ini"));
        FormClosed += (o, e) => closed = true;

        Text = T.S("SimsWrap – Settings for The Sims", "SimsWrap – Einstellungen für Die Sims");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        try { Icon = SimsTheme.AppIcon; } catch { }

        var root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
        Controls.Add(root);

        var header = new SimsHeader("SimsWrap", T.S("Launcher for The Sims (2000) on Windows 10", "Starter für Die Sims (2000) unter Windows 10"), 640);
        root.Controls.Add(header);
        language = new LanguageSwitch(header, LanguageChanged);

        // ---- Anzeige ----
        var gAnz = Group(T.S("Display", "Anzeige"));
        var t = Grid();
        cbMode = Combo();
        cbMode.Items.Add(new Item(T.S("Fullscreen (borderless, scaled to the monitor)", "Vollbild (randlos, auf Monitor skaliert)"), "Fullscreen"));
        cbMode.Items.Add(new Item(T.S("Window", "Fenster"), "Window"));
        cbMode.Items.Add(new Item(T.S("Original fullscreen (no scaling, only 800×600/1024×768)", "Original-Vollbild (ohne Skalierung, nur 800×600/1024×768)"), "Original"));
        Row(t, T.S("Display mode:", "Anzeigemodus:"), cbMode);

        cbMonitor = Combo();
        foreach (var sc in Screen.AllScreens.OrderByDescending(x => x.Primary))
        {
            var cur = CurrentMode(sc.DeviceName);
            string name = string.Format("{0}  –  {1}×{2}{3}", sc.DeviceName.Replace(@"\\.\", ""), cur.W, cur.H, sc.Primary ? T.S("  (main display)", "  (Hauptbildschirm)") : "");
            cbMonitor.Items.Add(new Item(name, sc.DeviceName));
        }
        Row(t, "Monitor:", cbMonitor);

        cbOutput = Combo();
        lblOutput = Row(t, T.S("Screen resolution:", "Bildschirmauflösung:"), cbOutput);
        cbWindow = Combo();
        lblWindow = Row(t, T.S("Window size:", "Fenstergröße:"), cbWindow);

        cbGameRes = Combo();
        foreach (var g in GameResolutions)
            cbGameRes.Items.Add(new Item(string.Format("{0}  –  {1} × {2}{3}", RatioNames[g[2]], g[0], g[1],
                g[0] == 1024 && g[1] == 768 ? T.S("  (original, recommended)", "  (Original, empfohlen)") : g[0] == 800 ? T.S("  (original)", "  (Original)") : T.S("  (widescreen)", "  (Breitbild)")), g[0] + "x" + g[1]));
        Row(t, T.S("Game resolution (internal):", "Spielauflösung (intern):"), cbGameRes);

        cbScaling = Combo();
        cbScaling.Items.Add(new Item(T.S("Keep the aspect ratio (black borders)", "Seitenverhältnis beibehalten (schwarze Ränder)"), "aspect"));
        cbScaling.Items.Add(new Item(T.S("Stretch to the whole screen", "Auf ganzen Bildschirm strecken"), "stretch"));
        cbScaling.Items.Add(new Item(T.S("Integer (pixel perfect)", "Ganzzahlig (pixelgenau)"), "integer"));
        Row(t, T.S("Scaling:", "Skalierung:"), cbScaling);

        cbFilter = Combo();
        cbFilter.Items.Add(new Item(T.S("Smooth", "Weich (geglättet)"), "smooth"));
        cbFilter.Items.Add(new Item(T.S("Sharp (pixels)", "Scharf (Pixel)"), "sharp"));
        Row(t, T.S("Image filter:", "Bildfilter:"), cbFilter);

        cbFps = Combo();
        cbFps.Items.Add(new Item(T.S("Unlimited", "Unbegrenzt"), 0));
        foreach (int f in FpsSteps) cbFps.Items.Add(new Item(f + " fps" + (f == 60 ? T.S("  (recommended)", "  (empfohlen)") : ""), f));
        Row(t, T.S("Frame rate limit:", "Bildrate begrenzen:"), cbFps);
        gAnz.Controls.Add(t);
        root.Controls.Add(gAnz);

        // ---- Spiel ----
        var gSp = Group(T.S("Game", "Spiel"));
        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(6, 4, 6, 4) };
        chkIntro = new SimsCheckBox { Text = T.S("Skip the intro video", "Intro-Video überspringen"), AutoSize = true };
        chkVerify = new SimsCheckBox { Text = T.S("Skip the system check at startup (recommended on Windows 10)", "Systemprüfung beim Start überspringen (empfohlen unter Windows 10)"), AutoSize = true };
        chkSound = new SimsCheckBox { Text = T.S("Start without sound and music (only if sound causes problems)", "Ohne Ton und Musik starten (nur bei Soundproblemen)"), AutoSize = true };
        chkDx6 = new SimsCheckBox { Text = T.S("Turn off DirectX 6 3D (-nodx6, only if the game crashes; roofs are missing then)", "DirectX-6-3D abschalten (-nodx6, nur bei Abstürzen; Dächer fehlen dann)"), AutoSize = true };
        chkLog = new SimsCheckBox { Text = T.S("Write the log file SimsWrap.log (for troubleshooting)", "Protokolldatei SimsWrap.log schreiben (zur Fehlersuche)"), AutoSize = true };
        flow.Controls.AddRange(new Control[] { chkIntro, chkVerify, chkSound, chkDx6, chkLog });
        gSp.Controls.Add(flow);
        root.Controls.Add(gSp);

        // ---- Knoepfe ----
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
        btnPlay = new SimsButton { Text = T.S("Play", "Spielen"), Width = 124, Height = 36, Primary = true };
        btnSave = new SimsButton { Text = T.S("Save", "Speichern"), Width = 112, Height = 36 };
        var btnClose = new SimsButton { Text = T.S("Close", "Schließen"), Width = 112, Height = 36 };
        btnPlay.Click += (o, e) => Play();
        btnSave.Click += (o, e) => SaveAndOfferShortcut();
        btnClose.Click += (o, e) => Close();
        btnMusic = new SimsButton { Text = T.S("Get music…", "Musik holen…"), Width = 132, Height = 36, Visible = false }; // nur wenn sie fehlt, siehe LookForMusic
        btnMusic.Click += (o, e) => FetchMusic();
        btnUpdate = new SimsButton { Text = "Updates", Width = 126, Height = 36 };
        btnUpdate.Click += (o, e) => OpenUpdates(null);
        buttons.Controls.AddRange(new Control[] { btnPlay, btnSave, btnClose, btnUpdate, btnMusic });
        root.Controls.Add(buttons);
        AcceptButton = btnPlay;
        CancelButton = btnClose;

        lblStatus = new Label { AutoSize = true, MaximumSize = new Size(640, 0), ForeColor = SimsTheme.TextDim, Margin = new Padding(3, 6, 3, 0) };
        root.Controls.Add(lblStatus);
        root.Controls.Add(new Label
        {
            Text = T.S("the-sims-windows-10-compatibility-and-widescreen-fix · free software under the GNU AGPL v3 or later\nABSOLUTELY NO WARRANTY · License: SimsWrap_LICENSE.txt\nUnofficial fan project, not affiliated with Electronic Arts or Maxis.",
                       "the-sims-windows-10-compatibility-and-widescreen-fix · freie Software unter der GNU AGPL v3 oder neuer\nOHNE JEDE GEWÄHRLEISTUNG · Lizenz: SimsWrap_LICENSE.txt\nInoffizielles Fan-Projekt, nicht mit Electronic Arts oder Maxis verbunden."),
            AutoSize = true, ForeColor = SimsTheme.TextDim, Font = SimsTheme.Font(7.5f), Margin = new Padding(3, 8, 3, 0)
        });

        cbMode.SelectedIndexChanged += (o, e) => UpdateEnabled();
        cbMonitor.SelectedIndexChanged += (o, e) => FillResolutions();
        cbScaling.SelectedIndexChanged += (o, e) => FillWindowSizes();
        cbGameRes.SelectedIndexChanged += (o, e) => { FillWindowSizes(); UpdateEnabled(); };
        chkSound.CheckedChanged += (o, e) => ShowMusic();
        Shown += (o, e) => { LookForMusic(); LookForUpdate(); };
        SimsTheme.Apply(this);
        ApplyToUi();

        var wrong = GameCheck.WrongFile(exePath);
        if (!File.Exists(exePath)) lblStatus.Text = T.S("Attention: Sims.exe was not found in this folder!", "Achtung: Sims.exe wurde in diesem Ordner nicht gefunden!");
        else if (wrong != null) lblStatus.Text = T.S("Attention: ", "Achtung: ") + wrong.What;
        else if (!File.Exists(Path.Combine(dir, "ddraw.dll")) || !File.Exists(Path.Combine(dir, "SimsWrap.dll"))) lblStatus.Text = T.S("Attention: ddraw.dll / SimsWrap.dll are missing, scaling is not possible.", "Achtung: ddraw.dll / SimsWrap.dll fehlen, Skalierung ist nicht möglich.");
        else if (GameCheck.HasSafeDisc(exePath)) lblStatus.Text = T.S("Attention: This Sims.exe still has the SafeDisc copy protection and does not start on Windows 10.", "Achtung: Diese Sims.exe hat noch den Kopierschutz SafeDisc und startet unter Windows 10 nicht.");
        else lblStatus.Text = Ready;
    }

    // Breite, Hoehe, Seitenverhaeltnis (Index in RatioNames)
    static readonly string[] RatioNames = { "4:3", "16:9", "16:10", "21:9" };
    static readonly int[][] GameResolutions = {
        new[] { 1024, 768, 0 }, new[] { 800, 600, 0 },
        new[] { 1280, 720, 1 }, new[] { 1366, 768, 1 }, new[] { 1600, 900, 1 }, new[] { 1920, 1080, 1 },
        new[] { 1280, 800, 2 }, new[] { 1440, 900, 2 }, new[] { 1680, 1050, 2 }, new[] { 1920, 1200, 2 },
        new[] { 1720, 720, 3 }, new[] { 1920, 800, 3 }, new[] { 2048, 864, 3 } };
    // Breiter kann Die Sims intern nicht zeichnen (Grenze in der Sims.exe, Direct3D); der Wrapper skaliert auf den Monitor hoch.
    const int MaxGameW = 2048;
    static readonly int[] FpsSteps = { 30, 50, 60, 75, 100, 120, 144, 165, 240 };

    int[] SelectedGameRes()
    {
        var it = cbGameRes.SelectedItem as Item;
        var p = (it != null ? (string)it.Value : "1024x768").Split('x');
        return new[] { int.Parse(p[0]), int.Parse(p[1]) };
    }
    static bool IsOriginalRes(int w, int h) { return (w == 1024 && h == 768) || (w == 800 && h == 600); }

    static GroupBox Group(string text)
    {
        return new SimsBox(text) { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 10), Margin = new Padding(3, 3, 3, 8) };
    }
    static TableLayoutPanel Grid()
    {
        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 198)); // fest, damit das Fenster in beiden Sprachen gleich breit ist
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        return t;
    }
    static ComboBox Combo() { return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 440 }; }
    static Label Row(TableLayoutPanel t, string label, Control c)
    {
        // Feste Zeilenhoehe: Die Hoehe der selbst gezeichneten Auswahlfelder kennt erst Windows, wenn es sie erzeugt hat
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, SimsTheme.ComboHeight));
        c.Margin = new Padding(3, 3, 3, 0);
        var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 10, 3) };
        t.Controls.Add(l);
        t.Controls.Add(c);
        return l;
    }

    static Mode CurrentMode(string dev)
    {
        var dm = new Native.DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(Native.DEVMODE)) };
        Native.EnumDisplaySettingsA(dev, -1, ref dm);
        return new Mode { W = dm.dmPelsWidth, H = dm.dmPelsHeight, Hz = dm.dmDisplayFrequency };
    }
    static List<Mode> Modes(string dev)
    {
        var res = new Dictionary<long, Mode>();
        var dm = new Native.DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(Native.DEVMODE)) };
        for (int i = 0; Native.EnumDisplaySettingsA(dev, i, ref dm); i++)
        {
            if (dm.dmBitsPerPel < 32 || dm.dmPelsWidth < 800 || dm.dmPelsHeight < 600) continue;
            long key = ((long)dm.dmPelsWidth << 32) | (uint)dm.dmPelsHeight;
            Mode m;
            if (!res.TryGetValue(key, out m)) res[key] = m = new Mode { W = dm.dmPelsWidth, H = dm.dmPelsHeight };
            if (dm.dmDisplayFrequency > m.Hz) m.Hz = dm.dmDisplayFrequency;
        }
        return res.Values.OrderByDescending(m => m.W * m.H).ThenByDescending(m => m.W).ToList();
    }

    static string Ratio(int w, int h)
    {
        double r = (double)w / h;
        if (Math.Abs(r - 4.0 / 3) < 0.02) return "4:3";
        if (Math.Abs(r - 5.0 / 4) < 0.02) return "5:4";
        if (Math.Abs(r - 16.0 / 9) < 0.02) return "16:9";
        if (Math.Abs(r - 16.0 / 10) < 0.02) return "16:10";
        if (Math.Abs(r - 21.0 / 9) < 0.05 || Math.Abs(r - 64.0 / 27) < 0.05) return "21:9";
        return "";
    }

    string SelectedMonitor() { var it = cbMonitor.SelectedItem as Item; return it != null ? (string)it.Value : Screen.PrimaryScreen.DeviceName; }

    void FillResolutions()
    {
        string dev = SelectedMonitor();
        var cur = CurrentMode(dev);
        cbOutput.Items.Clear();
        cbOutput.Items.Add(new Item(string.Format(T.S("Keep the desktop resolution ({0}×{1}, recommended)", "Desktop-Auflösung beibehalten ({0}×{1}, empfohlen)"), cur.W, cur.H), null));
        foreach (var m in Modes(dev))
        {
            string r = Ratio(m.W, m.H);
            cbOutput.Items.Add(new Item(string.Format("{0} × {1}{2}{3}", m.W, m.H, r.Length > 0 ? "  (" + r + ")" : "", m.Hz > 0 ? "  " + m.Hz + " Hz" : ""), m));
        }
        int sel = 0;
        for (int i = 1; i < cbOutput.Items.Count; i++)
        {
            var m = (Mode)((Item)cbOutput.Items[i]).Value;
            if (m.W == s.OutputW && m.H == s.OutputH) { sel = i; break; }
        }
        cbOutput.SelectedIndex = sel;
        FillWindowSizes();
    }

    void FillWindowSizes()
    {
        string dev = SelectedMonitor();
        var sc = Screen.AllScreens.FirstOrDefault(x => x.DeviceName == dev) ?? Screen.PrimaryScreen;
        int maxW = sc.WorkingArea.Width - 20, maxH = sc.WorkingArea.Height - 50;
        var prev = cbWindow.SelectedItem as Item;
        int pw = s.WindowW, ph = s.WindowH;
        if (prev != null && prev.Value != null) { var pm = (Mode)prev.Value; pw = pm.W; ph = pm.H; }
        cbWindow.Items.Clear();
        var gr = SelectedGameRes();
        double ratio = (double)gr[0] / gr[1];
        string rname = Ratio(gr[0], gr[1]);
        cbWindow.Items.Add(new Item(T.S("Automatic (largest " + (rname.Length > 0 ? rname + " " : "") + "window that fits)", "Automatisch (größtes passendes " + (rname.Length > 0 ? rname + "-" : "") + "Fenster)"), null));
        var sizes = new List<int[]> {
            new[] { 800, 600 }, new[] { 1024, 768 }, new[] { 1152, 864 }, new[] { 1280, 960 }, new[] { 1400, 1050 }, new[] { 1440, 1080 }, new[] { 1600, 1200 }, new[] { 1920, 1440 }, new[] { 2048, 1536 }, new[] { 2560, 1920 }, new[] { 2880, 2160 },
            new[] { 1280, 720 }, new[] { 1366, 768 }, new[] { 1600, 900 }, new[] { 1920, 1080 }, new[] { 2560, 1440 }, new[] { 3840, 2160 },
            new[] { 1280, 800 }, new[] { 1440, 900 }, new[] { 1680, 1050 }, new[] { 1920, 1200 }, new[] { 2560, 1600 },
            new[] { 1280, 540 }, new[] { 1720, 720 }, new[] { 1920, 800 }, new[] { 2560, 1080 }, new[] { 3440, 1440 }, new[] { 3840, 1600 }, new[] { 5120, 2160 } };
        var sel = cbScaling.SelectedItem as Item;
        bool stretch = sel != null && (string)sel.Value == "stretch";
        int idx = 0;
        foreach (var z in sizes.OrderBy(z => z[0] * z[1]).ThenBy(z => z[0]))
        {
            if (z[0] > maxW || z[1] > maxH) continue;
            if (!stretch && Math.Abs((double)z[0] / z[1] - ratio) > 0.01 && !(rname.Length > 0 && Ratio(z[0], z[1]) == rname)) continue;
            cbWindow.Items.Add(new Item(string.Format("{0} × {1}  ({2})", z[0], z[1], Ratio(z[0], z[1])), new Mode { W = z[0], H = z[1] }));
            if (z[0] == pw && z[1] == ph) idx = cbWindow.Items.Count - 1;
        }
        cbWindow.SelectedIndex = idx;
    }

    static void SelectByValue(ComboBox cb, object v)
    {
        for (int i = 0; i < cb.Items.Count; i++)
            if (Equals(((Item)cb.Items[i]).Value, v)) { cb.SelectedIndex = i; return; }
        if (cb.Items.Count > 0) cb.SelectedIndex = 0;
    }

    void ApplyToUi()
    {
        SelectByValue(cbMode, !s.Enabled ? "Original" : s.Mode.Equals("window", StringComparison.OrdinalIgnoreCase) ? "Window" : "Fullscreen");
        int mi = 0;
        for (int i = 0; i < cbMonitor.Items.Count; i++)
            if (string.Equals((string)((Item)cbMonitor.Items[i]).Value, s.Monitor, StringComparison.OrdinalIgnoreCase)) mi = i;
        SelectByValue(cbScaling, s.Scaling);
        if (cbMonitor.Items.Count > 0) cbMonitor.SelectedIndex = mi;
        FillResolutions();
        SelectByValue(cbGameRes, s.GameW + "x" + s.GameH);
        if (cbGameRes.SelectedIndex == 0 && !(s.GameW == 1024 && s.GameH == 768))
        {
            // Eigene Aufloesung aus der INI (von Hand eingetragen) in die Liste aufnehmen
            cbGameRes.Items.Add(new Item(string.Format(T.S("Custom", "Eigene") + "  –  {0} × {1}", s.GameW, s.GameH), s.GameW + "x" + s.GameH));
            cbGameRes.SelectedIndex = cbGameRes.Items.Count - 1;
        }
        FillWindowSizes();
        SelectByValue(cbFilter, s.Filter);
        int fps = Math.Max(0, Math.Min(1000, s.MaxFps));
        if (fps != 0 && Array.IndexOf(FpsSteps, fps) < 0) cbFps.Items.Add(new Item(T.S("Custom", "Eigene") + "  –  " + fps + " fps", fps)); // von Hand in der INI
        SelectByValue(cbFps, fps);
        chkIntro.Checked = s.SkipIntro; chkVerify.Checked = s.SkipVerify; chkSound.Checked = s.NoSound; chkDx6.Checked = s.NoDx6; chkLog.Checked = s.Log;
        UpdateEnabled();
    }

    void UpdateEnabled()
    {
        string m = (string)((Item)cbMode.SelectedItem).Value;
        bool wrap = m != "Original";
        cbOutput.Enabled = m == "Fullscreen"; SimsTheme.SetDim(lblOutput, cbOutput.Enabled);
        cbWindow.Enabled = m == "Window"; SimsTheme.SetDim(lblWindow, cbWindow.Enabled);
        cbMonitor.Enabled = wrap;
        cbScaling.Enabled = cbFilter.Enabled = cbFps.Enabled = wrap;
        var gr = SelectedGameRes();
        if (!wrap && !IsOriginalRes(gr[0], gr[1]) && lblStatus != null)
            lblStatus.Text = OnlyWithWrapper;
        else if (lblStatus != null && lblStatus.Text == OnlyWithWrapper) lblStatus.Text = "";
    }
    static string OnlyWithWrapper { get { return T.S("Note: Widescreen only works with the wrapper. In original fullscreen, the game starts at 1024×768.", "Hinweis: Breitbild geht nur mit dem Wrapper. Im Original-Vollbild startet das Spiel mit 1024×768."); } }

    void Collect()
    {
        string m = (string)((Item)cbMode.SelectedItem).Value;
        s.Enabled = m != "Original";
        s.Mode = m == "Window" ? "Window" : "Fullscreen";
        s.Monitor = SelectedMonitor();
        var o = ((Item)cbOutput.SelectedItem).Value as Mode;
        s.OutputW = o != null ? o.W : 0; s.OutputH = o != null ? o.H : 0; s.OutputHz = o != null ? o.Hz : 0;
        var w = ((Item)cbWindow.SelectedItem).Value as Mode;
        s.WindowW = w != null ? w.W : 0; s.WindowH = w != null ? w.H : 0;
        var gr = SelectedGameRes();
        s.GameW = gr[0]; s.GameH = gr[1];
        s.Scaling = (string)((Item)cbScaling.SelectedItem).Value;
        s.Filter = (string)((Item)cbFilter.SelectedItem).Value;
        s.MaxFps = (int)((Item)cbFps.SelectedItem).Value;
        s.SkipIntro = chkIntro.Checked; s.SkipVerify = chkVerify.Checked; s.NoSound = chkSound.Checked; s.NoDx6 = chkDx6.Checked; s.Log = chkLog.Checked;
    }

    static string Newest(string name) { return GameCheck.Newest(dir, name); }

    // Speichert die Einstellungen im Spielordner. Ist er schreibgeschuetzt (z. B. unter "Programme"), im Benutzerprofil.
    // Liefert den Pfad der geschriebenen Datei.
    static string SaveSettings(Settings s, string name)
    {
        string f = Path.Combine(dir, name);
        try { s.Save(f); return f; }
        catch (Exception e) { if (!(e is UnauthorizedAccessException || e is IOException || e is System.Security.SecurityException)) throw; }
        Directory.CreateDirectory(userDir);
        f = Path.Combine(userDir, name);
        s.Save(f);
        return f;
    }
    static string NotSaved(Exception e) { return T.S("The settings could not be saved:\n", "Einstellungen konnten nicht gespeichert werden:\n") + e.Message; }

    // Die Sprache gilt fuer alle Verknuepfungen gemeinsam, deshalb zaehlt nur die SimsWrap.ini und nicht das Profil
    public static void UseLanguage() { T.Load(Newest("SimsWrap.ini")); }

    // Das Fenster oeffnet sich in der gewaehlten Sprache neu. Gespeichert wird nur die Sprache, andere Aenderungen nimmt das neue Fenster mit.
    void LanguageChanged()
    {
        Collect();
        s.Language = T.Code;
        Exception error = null;
        try { var saved = Settings.Load(Newest("SimsWrap.ini")); saved.Language = s.Language; SaveSettings(saved, "SimsWrap.ini"); }
        catch (Exception e) { if (!(e is UnauthorizedAccessException || e is IOException)) throw; error = e; }
        var next = new StarterForm(null, s);
        ReplaceBy(next, next.language.Current);
        if (error != null) SimsMsg.Show(next, NotSaved(error), next.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    void Play()
    {
        Collect();
        string ini;
        try { ini = SaveSettings(s, "SimsWrap.ini"); }
        catch (Exception e) { SimsMsg.Show(this, NotSaved(e), Text, MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
        if (LaunchGame(this, ini)) Close();
    }

    // Direktstart ueber eine Desktop-Verknuepfung: "Die Sims Starter.exe" /play "SimsWrap_Profile_BxH.ini"
    public bool PlayProfile()
    {
        if (profilePath == null || !File.Exists(profilePath))
        {
            SimsMsg.Show(null, T.S("The settings of this shortcut were not found:\n", "Die Einstellungen dieser Verknüpfung wurden nicht gefunden:\n") + profilePath +
                T.S("\n\nPlease click \"Save\" in the launcher and create the shortcut again.", "\n\nBitte im Starter auf „Speichern“ klicken und die Verknüpfung neu anlegen."), "SimsWrap", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        return UpdateBeforePlay() || LaunchGame(null, profilePath);
    }

    // Aufloesung, mit der das Spiel tatsaechlich laeuft (ohne Wrapper kein Breitbild)
    int[] EffectiveGameRes()
    {
        if (!s.Enabled && !IsOriginalRes(s.GameW, s.GameH)) return new[] { 1024, 768 };
        return new[] { s.GameW, s.GameH };
    }

    void SaveAndOfferShortcut()
    {
        Collect();
        try { SaveSettings(s, "SimsWrap.ini"); }
        catch (Exception e) { SimsMsg.Show(this, NotSaved(e), Text, MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
        lblStatus.Text = T.S("Settings saved.", "Einstellungen gespeichert.");
        var gr = EffectiveGameRes();
        string res = gr[0] + "x" + gr[1];
        string name = "The Sims " + res;
        if (SimsMsg.Show(this, T.S("Settings saved.\n\nCreate a desktop shortcut called \"" + name + "\"?\nIt starts the game right away with these settings, without this window.",
                "Einstellungen gespeichert.\n\nSoll eine Desktop-Verknüpfung „" + name + "“ erstellt werden?\nSie startet das Spiel sofort mit diesen Einstellungen, ohne dieses Fenster."), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        try
        {
            // Eigenes Profil je Verknuepfung: spaeter gespeicherte Einstellungen aendern sie nicht
            string name2 = "SimsWrap_Profile_" + res + ".ini", saved = SaveSettings(s, name2);
            string profile = Path.GetDirectoryName(saved).Equals(userDir, StringComparison.OrdinalIgnoreCase) ? saved : name2;
            string lnk = Path.Combine(ShellLink.Desktop, name + ".lnk");
            ShellLink.Create(lnk, Application.ExecutablePath, "/play \"" + profile + "\"", dir,
                (File.Exists(exePath) ? exePath : Application.ExecutablePath) + ",0", T.S("Start The Sims at " + res + " (saved settings)", "Die Sims mit " + res + " starten (gespeicherte Einstellungen)"));
            lblStatus.Text = T.S("Settings saved, shortcut \"" + name + "\" created on the desktop.", "Einstellungen gespeichert, Verknüpfung „" + name + "“ auf dem Desktop angelegt.");
        }
        catch (Exception e)
        {
            SimsMsg.Show(this, T.S("The shortcut could not be created:\n", "Die Verknüpfung konnte nicht angelegt werden:\n") + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Startet das Spiel mit den Einstellungen in s (gespeichert in ini); true, wenn es laeuft und der Starter fertig ist
    bool LaunchGame(IWin32Window owner, string ini)
    {
        launching = true;
        try { return Launch(owner, ini); } finally { launching = false; }
    }

    bool Launch(IWin32Window owner, string ini)
    {
        if (!ReadyToStart(owner)) return false;
        notes.Clear();
        MakeUsable(owner, ini);
        Environment.SetEnvironmentVariable("SIMSWRAP_INI", ini.Equals(Path.Combine(dir, "SimsWrap.ini"), StringComparison.OrdinalIgnoreCase) ? null : ini);
        bool canWrite = GameCheck.CanWrite(dir);
        if (!canWrite) try { Directory.CreateDirectory(userDir); } catch (IOException) { }
        logPath = Path.Combine(canWrite ? dir : userDir, "SimsWrap.log");
        Environment.SetEnvironmentVariable("SIMSWRAP_LOG", logPath);
        Environment.SetEnvironmentVariable("SIMSWRAP_LANGUAGE", T.Code);
        var args = new List<string>();
        // Breitbild: Das Spiel kennt nur 800x600 und 1024x768. Es wird mit -r1024x768 gestartet und die
        // beiden Konstanten 1024/768 werden vor dem Start im Speicher durch die gewuenschte Aufloesung ersetzt.
        bool wide = s.Enabled && !IsOriginalRes(s.GameW, s.GameH);
        if (!(s.GameW == 800 && s.GameH == 600)) args.Add("-r1024x768");
        if (s.SkipIntro) args.Add("-skip_intro");
        if (s.SkipVerify) args.Add("-skip_verify");
        if (s.NoSound) args.Add("-nosound");
        if (s.NoDx6) args.Add("-nodx6");
        try
        {
            // Windows hat fuer Sims.exe automatisch "DWM8And16BitMitigation" eingetragen; die schaltet den
            // echten Desktop auf 16 Bit um und umgeht den Wrapper. Ueber __COMPAT_LAYER wird sie fuer diesen Start ersetzt.
            if (s.Enabled) Environment.SetEnvironmentVariable("__COMPAT_LAYER", "HighDpiAware");
            var game = StartGame(string.Join(" ", args), wide ? s.GameW : 0, wide ? s.GameH : 0);
            try { return WatchStart(owner, game); } finally { game.Release(); }
        }
        catch (Exception e)
        {
            var w = e as System.ComponentModel.Win32Exception;
            if (w != null && w.NativeErrorCode == 740 /*ERROR_ELEVATION_REQUIRED*/) return RestartAsAdmin(owner, ini);
            // In den Texten von Windows steht "%1" fuer den Dateinamen
            string text = T.S("The game could not be started:\n", "Spiel konnte nicht gestartet werden:\n") + e.Message.Replace("%1", "Sims.exe");
            if (w != null && (w.NativeErrorCode == 193 /*ERROR_BAD_EXE_FORMAT*/ || w.NativeErrorCode == 216 /*ERROR_EXE_MACHINE_TYPE_MISMATCH*/))
                text += T.S("\n\nThis Sims.exe is probably damaged or does not belong to the game.", "\n\nVermutlich ist diese Sims.exe beschädigt oder gehört nicht zum Spiel.");
            SimsMsg.Show(owner, text, "SimsWrap", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    // Fuer Sims.exe ist "Als Administrator ausfuehren" festgelegt: Das geht nur, wenn auch der Starter so laeuft
    bool RestartAsAdmin(IWin32Window owner, string ini)
    {
        if (SimsMsg.Show(owner, T.S("Sims.exe is set to \"Run as administrator\". That is why the game can only be started with administrator rights.\n\nStart it with administrator rights now? Windows will then ask once more.",
                "Für Sims.exe ist „Als Administrator ausführen“ festgelegt. Das Spiel lässt sich deshalb nur mit Administratorrechten starten.\n\nJetzt mit Administratorrechten starten? Windows fragt dann noch einmal nach."),
                "SimsWrap", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
        try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/play \"" + ini + "\"") { Verb = "runas", UseShellExecute = true, WorkingDirectory = dir }); return true; }
        catch (System.ComponentModel.Win32Exception) { return false; } // Rueckfrage von Windows abgelehnt
    }
}

partial class StarterForm
{
    // ---- Breitbild-Patch, unabhaengig von der Spielversion ----
    // Sims.exe setzt nach der Option "-r1024x768" zwei Konstanten (Breite 1024, Hoehe 768). Diese Stellen werden in der
    // exe-Datei gesucht (ueber den Verweis auf den Text "r1024x768", sonst ueber ein allgemeines Muster) und nach dem
    // angehaltenen Start im Arbeitsspeicher ersetzt. Klappt etwas nicht, startet das Spiel ohne Rueckfrage mit 1024x768.

    class PatchSite { public int WidthRva, HeightRva; public string How; }

    static PatchSite FindResolutionSite(string exe)
    {
        byte[] d = File.ReadAllBytes(exe);
        int pe = BitConverter.ToInt32(d, 0x3C);
        if (pe <= 0 || pe + 0xF8 > d.Length || BitConverter.ToInt32(d, pe) != 0x4550) return null;
        int nsec = BitConverter.ToInt16(d, pe + 6), optSize = BitConverter.ToInt16(d, pe + 20);
        uint imageBase = BitConverter.ToUInt32(d, pe + 24 + 28);
        var secs = new List<int[]>(); // va, vsize, rawptr, rawsize, exec
        for (int i = 0; i < nsec; i++)
        {
            int o = pe + 24 + optSize + 40 * i;
            int vs = BitConverter.ToInt32(d, o + 8), va = BitConverter.ToInt32(d, o + 12), rs = BitConverter.ToInt32(d, o + 16), rp = BitConverter.ToInt32(d, o + 20);
            int ch = BitConverter.ToInt32(d, o + 36);
            secs.Add(new[] { va, Math.Max(vs, rs), rp, Math.Min(rs, Math.Max(0, d.Length - rp)), (ch & 0x20000020) != 0 ? 1 : 0 });
        }
        Func<int, int> rvaOf = fo => { foreach (var s in secs) if (fo >= s[2] && fo < s[2] + s[3]) return s[0] + fo - s[2]; return -1; };

        // 1. Ueber den Text "r1024x768"
        byte[] str = Encoding.ASCII.GetBytes("r1024x768\0");
        for (int i = IndexOf(d, str, 0); i >= 0; i = IndexOf(d, str, i + 1))
        {
            int srva = rvaOf(i);
            if (srva < 0) continue;
            byte[] push = new byte[5]; push[0] = 0x68; BitConverter.GetBytes((uint)(imageBase + srva)).CopyTo(push, 1);
            foreach (var s in secs)
            {
                if (s[4] == 0) continue;
                int end = s[2] + s[3];
                for (int p = IndexOf(d, push, s[2]); p >= 0 && p < end; p = IndexOf(d, push, p + 1))
                {
                    int wi = -1, hi = -1;
                    for (int q = p + 5; q < Math.Min(end, p + 5 + 96) && (wi < 0 || hi < 0); q++)
                    {
                        int imm = MovImmOffset(d, q);
                        if (imm < 0 || imm + 4 > end) continue;
                        int v = BitConverter.ToInt32(d, imm);
                        if (v == 1024 && wi < 0) wi = imm; else if (v == 768 && hi < 0) hi = imm;
                    }
                    if (wi >= 0 && hi >= 0) return new PatchSite { WidthRva = rvaOf(wi), HeightRva = rvaOf(hi), How = "Verweis auf r1024x768" };
                }
            }
        }
        // 2. Allgemeines Muster: mov [ebp-x],400h direkt gefolgt von mov [ebp-y],300h (nur wenn eindeutig)
        PatchSite found = null; int count = 0;
        foreach (var s in secs)
        {
            if (s[4] == 0) continue;
            for (int p = s[2]; p + 14 <= s[2] + s[3]; p++)
            {
                if (d[p] == 0xC7 && d[p + 1] == 0x45 && BitConverter.ToInt32(d, p + 3) == 1024 && d[p + 7] == 0xC7 && d[p + 8] == 0x45 && BitConverter.ToInt32(d, p + 10) == 768)
                { count++; found = new PatchSite { WidthRva = rvaOf(p + 3), HeightRva = rvaOf(p + 10), How = "Muster" }; }
            }
        }
        return count == 1 ? found : null;
    }

    // Liefert die Position des 32-Bit-Wertes, wenn bei p ein "mov ziel, imm32" beginnt, sonst -1
    static int MovImmOffset(byte[] d, int p)
    {
        if (p + 11 > d.Length) return -1;
        if (d[p] >= 0xB8 && d[p] <= 0xBF) return p + 1;                         // mov reg, imm32
        if (d[p] != 0xC7) return -1;
        byte m = d[p + 1];
        int mod = m >> 6, reg = (m >> 3) & 7, rm = m & 7;
        if (reg != 0) return -1;
        int len = 2;
        if (mod == 3) return p + 2;                                              // mov reg, imm32 (C7 C0+r)
        if (rm == 4) len++;                                                      // SIB
        if (mod == 0 && rm == 5) len += 4;                                       // [disp32]
        else if (mod == 1) len += 1;                                             // [reg+disp8]
        else if (mod == 2) len += 4;                                             // [reg+disp32]
        else if (mod == 0 && rm == 4 && (d[p + 2] & 7) == 5) len += 4;           // SIB ohne Basis
        return p + len;
    }

    static int IndexOf(byte[] d, byte[] pat, int start)
    {
        for (int i = Math.Max(0, start); i <= d.Length - pat.Length; i++)
        {
            if (d[i] != pat[0]) continue;
            int k = 1; while (k < pat.Length && d[i + k] == pat[k]) k++;
            if (k == pat.Length) return i;
        }
        return -1;
    }

    // Hinweise des Starters stehen im Protokoll des Wrappers
    readonly List<string> notes = new List<string>();
    void Note(string text) { notes.Add(text); Environment.SetEnvironmentVariable("SIMSWRAP_STARTERNOTE", string.Join(" | ", notes)); }

    RunningGame StartGame(string args, int gw, int gh)
    {
        string note = null;
        PatchSite site = null;
        if (gw > MaxGameW)
        {
            // Sims.exe legt ihre Zeichenflaechen hoechstens 2048 Pixel breit an (Direct3D-Grenze des Spiels).
            // Breiter geht nicht; das Seitenverhaeltnis bleibt erhalten, der Wrapper skaliert hoch.
            int nh = (int)Math.Round(gh * (double)MaxGameW / gw / 2) * 2;
            Note(string.Format("Spielaufloesung {0}x{1} auf {2}x{3} begrenzt (Die Sims zeichnet hoechstens {2} Pixel breit).", gw, gh, MaxGameW, nh));
            gw = MaxGameW; gh = nh;
        }
        if (gw > 0)
        {
            try { site = FindResolutionSite(exePath); } catch (Exception e) { note = "Analyse der Sims.exe fehlgeschlagen: " + e.Message; }
            if (site == null && note == null) note = "In dieser Sims.exe wurde die Aufloesungs-Stelle nicht gefunden.";
        }
        if (site != null)
        {
            Environment.SetEnvironmentVariable("SIMSWRAP_GAMERES", gw + "x" + gh);
            string err;
            var wide = Launch(args, p => PatchInMemory(p, site, gw, gh), out err);
            if (wide != null) return wide;
            note = err;
        }
        // Ohne Breitbild (oder nicht moeglich): normal mit 1024x768 starten, ohne Rueckfrage
        Environment.SetEnvironmentVariable("SIMSWRAP_GAMERES", null);
        if (note != null) Note("Breitbild " + gw + "x" + gh + " nicht moeglich, Start mit 1024x768. " + note);
        string none;
        return Launch(args, null, out none);
    }

    // Startet das Spiel. Mit patch: angehalten starten, patch ausfuehren; liefert der einen Fehler, wird der Prozess beendet
    // und null geliefert.
    RunningGame Launch(string args, Func<IntPtr, string> patch, out string err)
    {
        err = null;
        var si = new Native.STARTUPINFO { cb = Marshal.SizeOf(typeof(Native.STARTUPINFO)) };
        Native.PROCESS_INFORMATION pi;
        var cmd = new StringBuilder("\"" + exePath + "\" " + args);
        // DEFAULT_ERROR_MODE: Windows soll fehlende DLL-Dateien melden, auch wenn das beim Aufrufer des Starters abgeschaltet ist
        const int CREATE_SUSPENDED = 4, CREATE_DEFAULT_ERROR_MODE = 0x04000000;
        if (!Native.CreateProcessW(exePath, cmd, IntPtr.Zero, IntPtr.Zero, false, CREATE_DEFAULT_ERROR_MODE | (patch != null ? CREATE_SUSPENDED : 0), IntPtr.Zero, dir, ref si, out pi))
            throw new System.ComponentModel.Win32Exception();
        var game = new RunningGame { Handle = pi.hProcess, Pid = pi.dwProcessId, Args = args };
        try
        {
            NativeWatch.AllowSetForegroundWindow(pi.dwProcessId); // das Spiel darf sein Fenster selbst nach vorn holen
            if (patch == null) return game;
            try { err = patch(pi.hProcess); } catch (Exception e) { err = e.Message; }
            if (err != null) { game.Kill(); game.Release(); return null; }
            Native.ResumeThread(pi.hThread);
            return game;
        }
        finally { Native.CloseHandle(pi.hThread); }
    }

    static string PatchInMemory(IntPtr hp, PatchSite site, int w, int h)
    {
        // Tatsaechliche Ladeadresse aus dem PEB (meist 0x400000)
        var pbi = new IntPtr[6]; int rl;
        if (Native.NtQueryInformationProcess(hp, 0, pbi, IntPtr.Size * 6, out rl) != 0) return "Prozessinformationen nicht lesbar.";
        var buf = new byte[4]; IntPtr n;
        if (!Native.ReadProcessMemory(hp, new IntPtr(pbi[1].ToInt64() + 8), buf, 4, out n)) return "PEB nicht lesbar.";
        long baseAddr = BitConverter.ToUInt32(buf, 0);
        string e1 = WriteInt(hp, new IntPtr(baseAddr + site.WidthRva), 1024, w);
        if (e1 != null) return e1;
        string e2 = WriteInt(hp, new IntPtr(baseAddr + site.HeightRva), 768, h);
        if (e2 != null) { WriteInt(hp, new IntPtr(baseAddr + site.WidthRva), w, 1024); return e2; }
        return null;
    }

    static string WriteInt(IntPtr hp, IntPtr addr, int expect, int value)
    {
        var cur = new byte[4]; IntPtr n;
        if (!Native.ReadProcessMemory(hp, addr, cur, 4, out n)) return "Speicher nicht lesbar.";
        // Weicht der Speicher von der Datei ab (gepackte oder verschluesselte exe), wird nichts veraendert
        if (BitConverter.ToInt32(cur, 0) != expect) return "Programmcode im Speicher weicht von der Datei ab (gepackte oder geschuetzte exe).";
        int old;
        Native.VirtualProtectEx(hp, addr, new IntPtr(4), 0x40, out old);
        bool ok = Native.WriteProcessMemory(hp, addr, BitConverter.GetBytes(value), 4, out n);
        Native.VirtualProtectEx(hp, addr, new IntPtr(4), old, out old);
        Native.FlushInstructionCache(hp, addr, new IntPtr(4));
        return ok ? null : "Speicher nicht beschreibbar.";
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        try { Native.SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        SimsTheme.FitScreen(800);
        StarterForm.UseLanguage();
        if (args.Length == 1 && args[0].Equals(StarterForm.OpenFolders, StringComparison.OrdinalIgnoreCase)) return StarterForm.OpenFoldersNow();
        string signal = null; // siehe StarterForm.Updated
        if (args.Length > 1 && args[0].Equals(StarterForm.Updated, StringComparison.OrdinalIgnoreCase)) { signal = args[1]; args = args.Skip(2).ToArray(); }
        // /play [Profil]: sofort mit gespeicherten Einstellungen starten (Desktop-Verknuepfung), ohne Fenster
        if (args.Length > 0 && (args[0].Equals("/play", StringComparison.OrdinalIgnoreCase) || args[0].Equals("-play", StringComparison.OrdinalIgnoreCase)))
        {
            using (var f = new StarterForm(args.Length > 1 ? args[1] : "SimsWrap.ini"))
            {
                if (signal != null) StarterForm.Report(signal);
                f.PlayProfile();
            }
            return 0;
        }
        var form = new StarterForm();
        if (signal != null) form.Shown += (o, e) => { form.ShowUpdated(); StarterForm.Report(signal); };
        SimsForm.Run(form);
        return 0;
    }
}

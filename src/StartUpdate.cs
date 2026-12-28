// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Teil des Starters: sucht nach neuen Versionen und installiert sie, aber erst nach einem Klick
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// Was sich der Starter zu Updates merkt. Die Datei liegt immer im Benutzerprofil und getrennt von den Einstellungen des Spiels,
// damit eine Suche im Hintergrund nie Einstellungen ueberschreibt.
class UpdateMemory
{
    public static readonly string[] Choices = { "start", "daily", "weekly", "monthly", "never" };
    readonly string file;
    readonly object gate = new object();
    string check = "weekly", error = "";
    DateTime last;         // letzte erfolgreiche Suche
    Version found, shown;  // gefundene Version, und die, fuer die sich das Fenster schon geoeffnet hat

    public UpdateMemory(string userDir) { file = Path.Combine(userDir, "Update.ini"); lock (gate) Load(); }

    public string Check { get { lock (gate) return check; } set { Change(() => check = value); } }

    // Neuere Version, von der der Starter schon weiss. Bei "nie" gibt es keinen Hinweis.
    public Version Known { get { lock (gate) return check != "never" && found != null && found > Release.Own ? found : null; } }
    public bool IsNews { get { lock (gate) return Known != null && Known != shown; } }
    public void MarkShown() { Change(() => shown = found); }

    // Es zaehlen ganze Tage: Wer jeden Abend spielt, soll bei "taeglich" auch jeden Abend suchen
    public bool Due
    {
        get
        {
            lock (gate)
            {
                if (check == "never") return false;
                int days = (DateTime.Today - last.ToLocalTime().Date).Days;
                return days < 0 || days >= (check == "start" ? 0 : check == "daily" ? 1 : check == "monthly" ? 30 : 7);
            }
        }
    }

    public void Searched(Release r) { Change(() => { last = DateTime.UtcNow; found = r.IsNewer ? r.Version : null; error = ""; }); }
    public void Failed(string why) { Change(() => error = why); }

    // Fuer die Suche ohne Fenster. Ohne Verbindung bleibt alles still (null), der naechste Start versucht es wieder.
    public Release Search()
    {
        try
        {
            var r = Release.Latest();
            if (r != null) Searched(r); else Failed(NoUse);
            return r;
        }
        catch (Exception e)
        {
            var w = e as WebException;
            Failed(e.GetType().Name + (w != null ? " " + w.Status : "") + ": " + e.Message);
            return null;
        }
    }

    public static string NoUse { get { return T.S("The answer from GitHub was not usable.", "Die Antwort von GitHub war nicht verwertbar."); } }

    bool Load()
    {
        string[] lines;
        try { lines = File.Exists(file) ? File.ReadAllLines(file) : new string[0]; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        foreach (string l in lines)
        {
            int eq = l.IndexOf('=');
            if (eq < 0 || l.StartsWith(";")) continue;
            string v = l.Substring(eq + 1).Trim();
            Version n;
            switch (l.Substring(0, eq).Trim().ToLowerInvariant())
            {
                case "check": if (Choices.Contains(v)) check = v; break;
                case "last": DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out last); break;
                case "found": found = Version.TryParse(v, out n) ? n : null; break;
                case "shown": shown = Version.TryParse(v, out n) ? n : null; break;
                case "error": error = v; break;
            }
        }
        return true;
    }

    // Vor jeder Aenderung neu lesen, ein zweiter Starter kann inzwischen geschrieben haben. Ist die Datei gerade gesperrt, bleibt sie,
    // wie sie ist, sonst wuerden Standardwerte die Auswahl des Nutzers ersetzen.
    void Change(Action change)
    {
        lock (gate)
        {
            bool read = Load();
            change();
            if (!read) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file, new[] { T.S("; Search for new versions of SimsWrap (written by 'Die Sims Starter')", "; Suche nach neuen Versionen von SimsWrap (geschrieben von 'Die Sims Starter')"), "Check=" + check,
                    "Last=" + last.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), "Found=" + found, "Shown=" + shown, "Error=" + Regex.Replace(error, @"\s+", " ") }, Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

partial class StarterForm
{
    // So ruft der alte Starter nach einem Update den neuen auf: /updated <Signal> [/play "<Profil>"]. Schon installierte Starter
    // verlassen sich darauf, deshalb darf sich daran nie etwas aendern.
    public const string Updated = "/updated";

    UpdateMemory memory;
    SimsButton btnUpdate;
    bool launching; // Das Spiel startet gerade, kein Fenster dazwischen oeffnen

    void LookForUpdate()
    {
        memory = new UpdateMemory(userDir);
        ShowUpdate();
        ThreadPool.QueueUserWorkItem(x => CleanUp());
        if (!memory.Due && !memory.IsNews) return;
        ThreadPool.QueueUserWorkItem(x =>
        {
            var r = memory.Search();
            // Jede neue Version oeffnet das Fenster einmal von selbst, danach erinnert nur noch der gruene Knopf daran.
            // CanFocus: Gerade ist kein anderes Fenster des Starters offen.
            try { BeginInvoke((Action)(() => { ShowUpdate(); if (r != null && memory.IsNews && !launching && CanFocus) OpenUpdates(r); })); }
            catch (InvalidOperationException) { } // Fenster schon geschlossen
        });
    }

    void ShowUpdate()
    {
        var v = memory.Known;
        btnUpdate.Text = v != null ? "Update " + v : "Updates";
        btnUpdate.Primary = v != null;
        btnUpdate.Invalidate();
        ShowIdle();
    }

    void OpenUpdates(Release known)
    {
        using (var f = new UpdateForm(dir, userDir, memory, known, null))
        {
            f.ShowDialog(this);
            if (f.Installed) { Close(); return; }
        }
        ShowUpdate();
    }

    // Direktstart ueber eine Verknuepfung: Hier gibt es kein Starterfenster. Was beim letzten Mal gefunden wurde, kommt einmal vor dem
    // Spiel; gesucht wird nebenbei, waehrend das Spiel startet. true: Die neue Version hat schon uebernommen.
    bool UpdateBeforePlay()
    {
        memory = new UpdateMemory(userDir);
        ThreadPool.QueueUserWorkItem(x => CleanUp());
        if (memory.IsNews)
        {
            // Nur wenn GitHub gerade erreichbar ist: Eine Fehlermeldung vor dem Spiel hilft niemandem
            Release r = null;
            var search = new Thread(() => r = memory.Search()) { IsBackground = true };
            search.Start();
            if (search.Join(3000) && r != null && memory.IsNews)
                using (var f = new UpdateForm(dir, userDir, memory, r, "/play \"" + profilePath + "\"")) { f.ShowDialog(); return f.Installed; }
        }
        else if (memory.Due) ThreadPool.QueueUserWorkItem(x => memory.Search());
        return false;
    }

    // Reste eines Updates loeschen. Laeuft noch ein anderer Starter, gehoeren sie vielleicht zu seinem Update.
    void CleanUp()
    {
        try
        {
            string me = Process.GetCurrentProcess().ProcessName;
            for (int n = 0; Process.GetProcessesByName(me).Length > 1; n++) { if (n == 20) return; Thread.Sleep(500); }
            Replaced.Clean(dir);
            if (Directory.Exists(userDir)) foreach (string d in Directory.GetDirectories(userDir, UpdateForm.TempPrefix + "*")) Directory.Delete(d, true);
        }
        catch (Exception) { } // Der naechste Start versucht es wieder
    }

    // Meldet dem alten Starter, dass die neue Version laeuft. Bleibt das aus, holt er die alten Dateien zurueck.
    public static void Report(string signal)
    {
        try { using (var e = EventWaitHandle.OpenExisting(signal)) e.Set(); }
        catch (WaitHandleCannotBeOpenedException) { }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }
    public void ShowUpdated() { lblStatus.Text = T.S("SimsWrap has been updated to version ", "SimsWrap ist jetzt auf Version ") + Release.Own + "."; }
}

class UpdateForm : SimsForm
{
    public const string TempPrefix = "Update_";
    const string Starter = "Die Sims Starter.exe";
    enum State { Searching, Current, Newer, Loading, Installing, Failed }

    public bool Installed; // Der neue Starter laeuft, dieser hier soll sich beenden

    readonly string dir, userDir, restart; // restart: Argumente fuer den neuen Starter beim Direktstart, dann gibt es kein Starterfenster
    readonly bool byItself;                // ohne Klick des Nutzers geoeffnet
    readonly UpdateMemory memory;
    readonly Label lblState, lblInfo;
    readonly TextBox txtNotes;
    readonly ProgressBar bar;
    readonly SimsButton btnMain, btnClose;
    State state;
    Release release;
    volatile bool cancel;

    // known: das Ergebnis einer Suche, die gerade gelaufen ist, dann oeffnet sich das Fenster von selbst. Ohne sucht es selbst.
    public UpdateForm(string dir, string userDir, UpdateMemory memory, Release known, string restart)
    {
        this.dir = dir; this.userDir = userDir; this.memory = memory; this.restart = restart;
        byItself = known != null;
        Text = "SimsWrap Updates";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = restart != null;
        StartPosition = restart != null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        try { Icon = SimsTheme.AppIcon; } catch { }

        var root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
        Controls.Add(root);
        root.Controls.Add(new SimsHeader("Updates", T.S("Installed: SimsWrap ", "Installiert ist SimsWrap ") + Release.Own, 540));
        lblState = new Label { AutoSize = false, Width = 540, Height = 28, Font = SimsTheme.Font(12f, FontStyle.Bold), Margin = new Padding(3, 0, 3, 2), Name = "lblState" };
        lblInfo = new Label { AutoSize = false, Width = 540, Height = 58, ForeColor = SimsTheme.TextDim, Margin = new Padding(3, 0, 3, 4), Name = "lblInfo" };
        txtNotes = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 540, Height = 170, Margin = new Padding(3), TabStop = false, Name = "txtNotes" };
        bar = new ProgressBar { Width = 540, Height = 14, Maximum = 1000 };
        var room = new Panel { Width = 540, Height = 14, Margin = new Padding(3, 4, 3, 4) }; // behaelt den Platz, wenn der Balken ausgeblendet ist
        room.Controls.Add(bar);
        root.Controls.AddRange(new Control[] { lblState, lblInfo, txtNotes, room });

        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0), Padding = new Padding(0, 0, 0, 5) }; // unten Platz, weil SimsTheme das Auswahlfeld hoeher macht
        row.Controls.Add(new Label { Text = T.S("Search automatically:", "Automatisch suchen:"), AutoSize = true, Margin = new Padding(3, 7, 8, 3) });
        var cbCheck = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Name = "cbCheck" };
        cbCheck.Items.AddRange(new object[] { T.S("at every start", "bei jedem Start"), T.S("daily", "täglich"), T.S("weekly (recommended)", "wöchentlich (empfohlen)"), T.S("monthly", "monatlich"), T.S("never", "nie") });
        cbCheck.SelectedIndex = Array.IndexOf(UpdateMemory.Choices, memory.Check);
        cbCheck.SelectedIndexChanged += (o, e) => memory.Check = UpdateMemory.Choices[cbCheck.SelectedIndex];
        row.Controls.Add(cbCheck);
        root.Controls.Add(row);

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 7, 0, 0) };
        btnMain = new SimsButton { Width = 190, Height = 36, Name = "btnMain" };
        btnClose = new SimsButton { Width = 120, Height = 36, Name = "btnClose" };
        var btnPage = new SimsButton { Text = T.S("Download page", "Download-Seite"), Width = 160, Height = 36, Name = "btnPage" };
        btnMain.Click += (o, e) => { if (state == State.Newer) Fetch(); else Search(); };
        btnPage.Click += (o, e) => { try { using (Process.Start(Release.Page)) { } } catch (Win32Exception) { } }; // kein Prozess (null), wenn der Browser schon laeuft
        buttons.Controls.AddRange(new Control[] { btnMain, btnClose, btnPage });
        root.Controls.Add(buttons);
        CancelButton = btnClose; // schliesst damit das Fenster

        SimsTheme.Apply(this);
        if (known != null) Found(known); else Set(State.Searching, Looking, "");
        Shown += (o, e) => { if (restart != null) Activate(); if (known == null) Search(); };
        FormClosing += (o, e) =>
        {
            cancel = true; // ein Download hoert von selbst auf
            if (state == State.Installing && !Installed && e.CloseReason != CloseReason.WindowsShutDown) e.Cancel = true;
        };
    }

    static string Looking { get { return T.S("Searching for updates…", "Suche nach Updates …"); } }

    void Set(State s, string title, string info)
    {
        state = s;
        lblState.Text = title;
        lblState.ForeColor = s == State.Newer ? SimsTheme.Good : s == State.Failed ? SimsTheme.Warn : SimsTheme.Text;
        lblInfo.Text = info;
        bar.Style = s == State.Loading ? ProgressBarStyle.Blocks : ProgressBarStyle.Marquee;
        bar.Value = 0;
        bar.Visible = s == State.Searching || s == State.Loading || s == State.Installing;
        btnMain.Text = s == State.Failed ? T.S("Try again", "Nochmal versuchen") : s == State.Searching || s == State.Current ? T.S("Search again", "Nochmal suchen") : T.S("Update now", "Jetzt aktualisieren");
        btnMain.Primary = s == State.Newer;
        btnMain.Enabled = s == State.Newer || s == State.Failed || s == State.Current;
        btnClose.Text = s == State.Newer ? T.S("Later", "Später") : s == State.Loading ? T.S("Cancel", "Abbrechen") : T.S("Close", "Schließen");
        btnClose.Enabled = s != State.Installing;
        btnMain.Invalidate(); btnClose.Invalidate();
        // Hat sich das Fenster von selbst geoeffnet, darf eine Eingabetaste, die dem Starter galt, nichts installieren. Und nie ins
        // Auswahlfeld, dort wuerde das Mausrad den Abstand verstellen.
        bool enter = btnMain.Enabled && !(byItself && s == State.Newer);
        AcceptButton = enter ? btnMain : null;
        ActiveControl = enter ? btnMain : s == State.Newer ? (Control)btnClose : txtNotes;
    }

    // Fuehrt work im Hintergrund aus und danach done(Ergebnis, Fehler) wieder im Fenster
    void Background<TResult>(Func<TResult> work, Action<TResult, Exception> done)
    {
        ThreadPool.QueueUserWorkItem(x =>
        {
            var r = default(TResult); Exception error = null;
            try { r = work(); } catch (Exception e) { error = e; }
            try { BeginInvoke((Action)(() => done(r, error))); } catch (InvalidOperationException) { } // Fenster schon geschlossen
        });
    }

    // ---------------------------------------------------------------- suchen
    void Search()
    {
        Set(State.Searching, Looking, T.S("The launcher asks GitHub for the latest version.", "Der Starter fragt GitHub nach der neuesten Version."));
        Background<Release>(Release.Latest, (r, error) =>
        {
            if (r == null)
            {
                string why = error != null ? Reason(error) : UpdateMemory.NoUse;
                memory.Failed(why);
                Set(State.Failed, T.S("The search did not work.", "Die Suche hat nicht geklappt."), why);
                return;
            }
            memory.Searched(r);
            Found(r);
        });
    }

    void Found(Release r)
    {
        release = r;
        memory.MarkShown();
        txtNotes.Text = News(r);
        txtNotes.Select(0, 0); // sonst waere alles markiert
        if (r.IsNewer) Offer(null);
        else Set(State.Current, T.S("SimsWrap is up to date.", "SimsWrap ist aktuell."), T.S("There is no newer version.", "Es gibt keine neuere Version."));
    }

    bool NeedsAdmin { get { return !GameRepair.IsElevated() && !GameCheck.CanWrite(dir); } }

    void Offer(string note)
    {
        Set(State.Newer, "Version " + release.Version + T.S(" is available.", " ist da."), note ?? T.S("Your settings and savegames are kept. ", "Einstellungen und Spielstände bleiben erhalten. ") +
            (restart != null ? T.S("The game starts afterwards, also if you choose \"Later\".", "Das Spiel startet danach, auch bei „Später“.") : T.S("The launcher opens again afterwards.", "Danach öffnet sich der Starter neu.")) +
            (NeedsAdmin ? T.S(" Windows asks for administrator rights because the game folder is protected.", " Weil der Spielordner geschützt ist, fragt Windows nach Administratorrechten.") : ""));
    }

    static string Reason(Exception e)
    {
        if (e is InvalidDataException) return T.S("The data from GitHub is damaged or does not belong to this version. Nothing was changed.", "Die Daten von GitHub sind beschädigt oder passen nicht zu dieser Version. Es wurde nichts geändert.");
        if (e is IOException && e.InnerException is SocketException) return T.S("The connection to GitHub was interrupted.", "Die Verbindung zu GitHub wurde unterbrochen.");
        var w = e as WebException;
        if (w == null) return e.Message;
        var r = w.Response as HttpWebResponse;
        if (r != null && ((int)r.StatusCode == 403 || (int)r.StatusCode == 429)) return T.S("GitHub does not accept more requests from this connection right now. It works again in an hour.", "GitHub nimmt von diesem Anschluss gerade keine weiteren Abfragen an. In einer Stunde geht es wieder.");
        if (r != null) return T.S("GitHub reports an error (", "GitHub meldet einen Fehler (") + (int)r.StatusCode + ").";
        if (w.Status == WebExceptionStatus.Timeout) return T.S("GitHub does not answer.", "GitHub antwortet nicht.");
        if (w.Status == WebExceptionStatus.TrustFailure || w.Status == WebExceptionStatus.SecureChannelFailure) return T.S("A secure connection to GitHub is not possible. Are the date and time of this PC correct?", "Es ist keine sichere Verbindung zu GitHub möglich. Stimmen Datum und Uhrzeit des PCs?");
        return T.S("There is no connection to GitHub. Is this PC connected to the internet?", "Es gibt keine Verbindung zu GitHub. Ist der PC mit dem Internet verbunden?");
    }

    static int Heading(string[] lines, string start) { return Array.FindIndex(lines, l => Regex.IsMatch(l, @"^#+\s*" + start + @"\b", RegexOptions.IgnoreCase)); }

    // Die Neuigkeiten aus den Release-Notizen: der Absatz "New in …" bzw. "Neu in …" bis zum Ende seiner Liste, ohne die Zeichen fuer
    // Fettdruck, Links und Bilder. Fehlt der Absatz in der eigenen Sprache, hilft der andere.
    static string News(Release r)
    {
        var lines = r.Notes.Replace("\r", "").Split('\n');
        int from = Heading(lines, T.S("New in", "Neu in"));
        if (from < 0) from = Heading(lines, T.S("Neu in", "New in"));
        var part = new List<string>();
        bool list = false;
        foreach (string l in lines.Skip(from + 1))
        {
            bool item = Regex.IsMatch(l, @"^(\s*[-*+]\s|\s{2,}\S)");
            if (from >= 0 && (l.StartsWith("#") || list && !item && l.Trim().Length > 0)) break;
            list |= item;
            part.Add(l);
        }
        string t = string.Join("\n", part);
        t = Regex.Replace(t, @"!\[[^\]]*\]\([^)]*\)|<[^>]+>", "");
        t = Regex.Replace(t, @"\[([^\]]*)\]\([^)]*\)", "$1");
        t = Regex.Replace(t, @"\*\*|__|`", "");
        t = Regex.Replace(t, @"^(\s*)[-*+]\s+", "$1• ", RegexOptions.Multiline);
        t = Regex.Replace(t, @"^#+\s*", "", RegexOptions.Multiline);
        t = Regex.Replace(t, @"\n{3,}", "\n\n").Trim();
        if (t.Length > 6000) t = t.Substring(0, 6000) + " …";
        return T.S("New in version ", "Neu in Version ") + r.Version + ":\r\n\r\n" + (t.Length > 0 ? t.Replace("\n", "\r\n") : T.S("The download page tells you more.", "Näheres steht auf der Download-Seite."));
    }

    // ---------------------------------------------------------------- laden und installieren
    static string StillRunning { get { return T.S("The Sims is running. Please quit the game first.", "Die Sims läuft gerade. Bitte das Spiel zuerst beenden."); } }

    void Fetch()
    {
        if (GameCheck.IsRunning(dir)) { Offer(StillRunning); return; }
        string temp = Path.Combine(userDir, TempPrefix + Guid.NewGuid().ToString("N").Substring(0, 8));
        cancel = false;
        Set(State.Loading, T.S("Downloading version " + release.Version + "…", "Version " + release.Version + " wird geladen …"), "");
        Background<FileStream>(() =>
        {
            FileStream setup = null;
            try
            {
                Directory.CreateDirectory(temp);
                return setup = release.Download(temp, n =>
                {
                    if (cancel) return false;
                    BeginInvoke((Action)(() => { bar.Value = (int)(n * 1000 / release.Size); lblInfo.Text = (n >> 10) + T.S(" of ", " von ") + (release.Size >> 10) + " KB"; }));
                    return true;
                });
            }
            finally { if (setup == null) Remove(temp); }
        }, (setup, error) =>
        {
            if (cancel) { if (setup != null) { setup.Dispose(); Remove(temp); } return; } // Fenster schliesst sich gerade
            if (setup != null) { Install(setup, temp); return; }
            string why = Reason(error);
            memory.Failed(why);
            Set(State.Failed, T.S("The update could not be downloaded.", "Das Update ließ sich nicht laden."), why);
        });
    }

    static void Remove(string folder)
    {
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // Das gepruefte Setup bleibt geoeffnet, bis es fertig ist: So kann es niemand mehr austauschen, bevor Windows es mit Administratorrechten startet.
    void Install(FileStream setup, string temp)
    {
        bool admin = NeedsAdmin;
        Set(State.Installing, T.S("Installing version " + release.Version + "…", "Version " + release.Version + " wird installiert …"),
            admin ? T.S("Windows now asks for administrator rights.", "Windows fragt jetzt nach Administratorrechten.") : T.S("This only takes a few seconds.", "Das dauert nur wenige Sekunden."));
        Background<string>(() =>
        {
            try { return InstallAndStart(setup.Name, admin); }
            finally { setup.Dispose(); Remove(temp); }
        }, (why, error) =>
        {
            if (error == null && why == null) { Installed = true; Close(); return; }
            why = why ?? error.Message;
            memory.Failed(why);
            Set(State.Failed, T.S("The update did not work.", "Das Update hat nicht geklappt."), why);
        });
    }

    // Laeuft im Hintergrund. null: Die neue Version laeuft. Sonst der Grund, warum es bei der alten bleibt.
    string InstallAndStart(string setup, bool admin)
    {
        int code = Run(setup, "/install /quiet /noshortcut /update", admin);
        if (code == Refused) return T.S("This game folder cannot be changed without administrator rights. ", "Ohne Administratorrechte lässt sich dieser Spielordner nicht ändern. ") + WhatIsLeft();
        if (code == 3) return T.S("New files disappeared right after copying, probably because of a virus scanner. ", "Neue Dateien sind direkt nach dem Kopieren verschwunden, vermutlich durch einen Virenscanner. ") + WhatIsLeft();
        if (code == 4) return StillRunning;
        if (code != 0) return T.S("The files in the game folder could not be replaced. ", "Die Dateien im Spielordner ließen sich nicht ersetzen. ") + WhatIsLeft();
        string why = InstalledVersion() == release.Version ? StartNew() : T.S("wrong version", "falsche Version");
        if (why == null) return null;
        if (admin) Invoke((Action)(() => lblInfo.Text = T.S("The new version does not start. To go back, Windows asks for administrator rights once more.", "Die neue Version startet nicht. Für den Weg zurück fragt Windows noch einmal nach Administratorrechten.")));
        Run(setup, "/undo /quiet", admin);
        return "Version " + release.Version + T.S(" does not start on this PC (", " startet auf diesem PC nicht (") + why + "). " + WhatIsLeft();
    }

    string WhatIsLeft()
    {
        return InstalledVersion() == Release.Own ? T.S("You still have version ", "Es bleibt bei Version ") + Release.Own + "." : T.S("Please run the setup from the download page.", "Bitte das Setup von der Download-Seite ausführen.");
    }

    // Version des Starters im Spielordner. FileVersionInfo taugt hier nicht: Fuer den Pfad des laufenden Programms liefert Windows
    // dessen eigene Daten, auch wenn die Datei inzwischen ersetzt ist.
    Version InstalledVersion()
    {
        byte[] d;
        try { d = File.ReadAllBytes(Path.Combine(dir, Starter)); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        for (int i = 0; i + 16 <= d.Length; i += 4)
            if (BitConverter.ToUInt32(d, i) == 0xFEEF04BD && BitConverter.ToUInt32(d, i + 4) == 0x10000) // VS_FIXEDFILEINFO
                return new Version(BitConverter.ToUInt16(d, i + 10), BitConverter.ToUInt16(d, i + 8), BitConverter.ToUInt16(d, i + 14));
        return null;
    }

    const int Refused = -1, Hangs = -2; // sonst der Code des Setups, siehe Installer.cs

    int Run(string setup, string action, bool admin)
    {
        string folder = dir.TrimEnd('\\');
        if (folder.EndsWith(":")) folder += @"\."; // ein Laufwerk: Ein \ direkt vor dem Anfuehrungszeichen wuerde es aufheben
        var start = new ProcessStartInfo(setup, "/dir \"" + folder + "\" " + action) { UseShellExecute = admin, WorkingDirectory = Path.GetDirectoryName(setup) };
        if (admin) start.Verb = "runas";
        try
        {
            // Im Thread des Fensters gestartet, damit die Rueckfrage von Windows davor erscheint
            using (var p = (Process)Invoke((Func<Process>)(() => Process.Start(start)))) return p.WaitForExit(300000) ? p.ExitCode : Hangs;
        }
        catch (Win32Exception e) { if (e.NativeErrorCode == 1223 /*ERROR_CANCELLED*/) return Refused; throw; }
    }

    // Startet den neuen Starter ohne Administratorrechte und wartet, bis er sich meldet
    string StartNew()
    {
        string signal = @"Local\SimsWrap_" + Guid.NewGuid().ToString("N");
        using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, signal))
        {
            Process p;
            try { p = Process.Start(new ProcessStartInfo(Path.Combine(dir, Starter), StarterForm.Updated + " " + signal + (restart != null ? " " + restart : "")) { UseShellExecute = false, WorkingDirectory = dir }); }
            catch (Win32Exception e) { return e.Message; }
            using (p)
            {
                for (int n = 0; n < 300; n++)
                {
                    if (ready.WaitOne(200)) return null;
                    if (p.HasExited) return ready.WaitOne(0) ? null : T.S("ended with code 0x", "beendet mit Code 0x") + p.ExitCode.ToString("X");
                }
                try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { } catch (Win32Exception) { }
                return T.S("no response", "keine Rückmeldung");
            }
        }
    }
}

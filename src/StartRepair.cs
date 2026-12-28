// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Teil des Starters: sorgt dafuer, dass das Spiel speichern und Ton ausgeben kann, und holt fehlende Musik von der CD
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

partial class StarterForm
{
    public const string OpenFolders = "/access"; // so ruft sich der Starter mit Administratorrechten selbst auf

    SimsButton btnMusic;
    GameRepair.Music music; // null, solange nicht nachgesehen wurde
    bool noSounds;

    // ---------------------------------------------------------------- vor dem Start
    // Das Spiel startet danach in jedem Fall: Auch ohne Freigabe kann Windows das Speichern umleiten.
    void MakeUsable(IWin32Window owner, string ini)
    {
        bool sound = s.NoSound || GameRepair.SoundStaysOn(dir) || GameRepair.AddEmptyIntro(dir), save = GameRepair.CanSave(dir);
        if (!(sound && save) && s.AskAccess)
        {
            string what = save ? "Die Sims bleibt in diesem Ordner ganz ohne Ton" : "Die Sims kann in diesem Ordner nicht speichern" + (sound ? "" : " und bleibt ganz ohne Ton");
            if (Ask(owner, what + ", denn Windows schützt ihn vor Änderungen:\n" + dir + "\n\n" +
                "Soll der Starter die Ordner „UserData“ (Spielstände) und „Music“ zum Schreiben freigeben? Windows fragt dafür einmal nach Administratorrechten. Das Spiel selbst bleibt geschützt.\n\n" +
                "Bei „Nein“ startet das Spiel trotzdem, und diese Frage kommt nicht wieder. Das Setup kann die Freigabe später nachholen.", MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                if (OpenAsAdmin())
                {
                    sound = sound || GameRepair.AddEmptyIntro(dir);
                    save = GameRepair.CanSave(dir);
                    if (!(sound && save)) Tell(owner, "Der Ordner ist weiterhin vor Änderungen geschützt. Vielleicht blockiert ein Virenscanner oder der „Überwachte Ordnerzugriff“ von Windows das Schreiben.\n\n" +
                        "Das Spiel startet jetzt trotzdem. " + (save ? "Es bleibt aber ohne Ton." : "Speichern geht dann vermutlich nicht."), MessageBoxIcon.Warning);
                }
            }
            else
            {
                s.AskAccess = false;
                try { s.Save(ini); }
                catch (Exception e) { if (!(e is UnauthorizedAccessException || e is IOException)) throw; SaveSettings(Path.GetFileName(ini)); }
            }
        }
        if (save) TakeOverRedirected(owner);
        Note("Speichern im Spielordner " + (save ? "moeglich" : "NICHT moeglich") + ", Ton " + (s.NoSound ? "abgewaehlt" : sound ? "an" : "AUS (keine Musikdateien)"));
    }

    bool OpenAsAdmin()
    {
        Enabled = false; // kein zweiter Klick, solange die Freigabe laeuft
        try
        {
            using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, OpenFolders) { Verb = "runas", UseShellExecute = true, WorkingDirectory = dir }))
            {
                while (!p.WaitForExit(50)) Application.DoEvents();
                return p.ExitCode == 0;
            }
        }
        catch (Win32Exception) { return false; } // Rueckfrage von Windows abgelehnt
        finally { Enabled = true; }
    }

    // Laeuft mit Administratorrechten, ohne Fenster
    public static int OpenFoldersNow()
    {
        try { GameRepair.OpenForUsers(AppDomain.CurrentDomain.BaseDirectory); return 0; }
        catch (Exception e) { Tell(null, "Die Ordner konnten nicht freigegeben werden:\n" + e.Message, MessageBoxIcon.Error); return 1; }
    }

    static void TakeOverRedirected(IWin32Window owner)
    {
        const string why = "Windows hatte deine Spielstände bisher in einen Ersatzordner umgeleitet, weil der Spielordner geschützt war. ";
        try
        {
            var r = GameRepair.TakeOverRedirected(AppDomain.CurrentDomain.BaseDirectory);
            if (r == null) return;
            Tell(owner, r.OriginalsAreNewer
                ? why + "Im Spielordner liegt aber ein neuerer Stand vom " + r.Original.ToString("dd.MM.yyyy HH:mm") + ", mit ihm geht es weiter.\n\nDer umgeleitete Stand vom " + r.Copy.ToString("dd.MM.yyyy HH:mm") + " ist gesichert in:\n" + r.Backup
                : why + "Jetzt kann das Spiel dort selbst speichern. Der Starter hat sie deshalb übernommen, es geht mit deinem letzten Stand weiter.\n\nWas vorher im Spielordner lag, ist gesichert in:\n" + r.Backup, MessageBoxIcon.Information);
        }
        catch (Exception e)
        {
            if (!(e is UnauthorizedAccessException || e is IOException)) throw;
            Tell(owner, why + "Sie ließen sich nicht in den Spielordner übernehmen:\n" + e.Message + "\n\nEs ist nichts verloren, und das Spiel startet trotzdem. Beim Speichern kann es aber Fehler melden.", MessageBoxIcon.Warning);
        }
    }

    // ---------------------------------------------------------------- Musik
    // Laufwerke und Netzwerkordner antworten manchmal erst nach Sekunden, deshalb im Hintergrund
    void LookForMusic()
    {
        ThreadPool.QueueUserWorkItem(x =>
        {
            GameRepair.Music m = null; bool silent = false;
            try { m = GameRepair.FindMusic(dir, true); silent = !GameRepair.HasSounds(dir); } catch (Exception) { }
            try { BeginInvoke((Action)(() => { music = m; noSounds = silent; ShowMusic(); })); } catch (InvalidOperationException) { } // Fenster schon geschlossen
        });
    }
    bool MusicMissing { get { return music != null && music.Place == null; } }

    void ShowMusic()
    {
        btnMusic.Visible = MusicMissing && !chkSound.Checked;
        ShowIdle();
    }

    // Ersetzt nur den Text fuer den Ruhezustand, keine andere Meldung
    void ShowIdle()
    {
        if (lblStatus.Text.Length == 0 || lblStatus.Text == idle) lblStatus.Text = idle = IdleText();
    }
    string idle = Ready;
    const string Ready = "Bereit.", NoMusic = "Die Musik des Spiels fehlt. Geräusche und Stimmen laufen trotzdem.", NoSounds = "Achtung: Der Ordner SoundData fehlt oder ist unvollständig. Das Spiel bleibt ohne Ton.";
    string IdleText()
    {
        string hint = chkSound.Checked ? null : noSounds ? NoSounds : MusicMissing ? NoMusic : null;
        return hint ?? (memory != null && memory.Known != null ? "Bereit. Version " + memory.Known + " von SimsWrap ist da." : Ready);
    }

    void FetchMusic()
    {
        string from = music != null ? music.Source : null;
        if (from != null && Ask(this, "Die Musik wurde hier gefunden:\n" + from + "\n\nAus dem Netzwerk kann Die Sims sie nicht abspielen. Soll der Starter sie in den Spielordner kopieren?\n\nBei „Nein“ kannst du einen anderen Ort auswählen.", MessageBoxIcon.Question) != DialogResult.Yes) from = null;
        if (from == null)
        {
            using (var d = new FolderBrowserDialog { Description = "Die CD von Die Sims einlegen und hier das Laufwerk auswählen, oder einen Ordner, in dem der Ordner „Music“ von der CD liegt.", ShowNewFolderButton = false })
            {
                if (d.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty(d.SelectedPath)) return;
                from = GameRepair.MusicIn(d.SelectedPath);
            }
            if (from == null) { Tell(this, "Dort ist keine Musik von Die Sims.\n\nGesucht wird der Ordner „Music“ von der Spiel-CD. Darin liegen die Ordner „Modes“ und „Stations“.", MessageBoxIcon.Warning); return; }
        }
        string target = Path.Combine(dir, "Music");
        try
        {
            long size = GameRepair.MusicSize(from);
            if (FreeSpace() < size + (50 << 20)) { Tell(this, "Für die Musik (" + MB(size) + ") ist auf dem Laufwerk des Spiels nicht genug Platz frei.", MessageBoxIcon.Warning); return; }
            try { Directory.CreateDirectory(target); } catch (UnauthorizedAccessException) { }
            if (!GameCheck.CanWrite(target))
            {
                if (Ask(this, "Windows schützt den Spielordner vor Änderungen. Soll der Starter die Ordner „Music“ und „UserData“ (Spielstände) zum Schreiben freigeben?\n\nWindows fragt dafür einmal nach Administratorrechten.", MessageBoxIcon.Question) != DialogResult.Yes || !OpenAsAdmin()) return;
                if (!GameCheck.CanWrite(target)) { Tell(this, "Der Ordner ist weiterhin vor Änderungen geschützt:\n" + target, MessageBoxIcon.Warning); return; }
            }
            if (!CopyWithProgress(from, size)) return;
            music = new GameRepair.Music { Place = target };
            ShowMusic();
            lblStatus.Text = "Die Musik (" + MB(size) + ") liegt jetzt im Spielordner. Die CD braucht das Spiel dafür nicht mehr.";
        }
        catch (Exception e)
        {
            if (!(e is UnauthorizedAccessException || e is IOException)) throw;
            Tell(this, "Die Musik konnte nicht kopiert werden:\n" + e.Message, MessageBoxIcon.Error);
        }
    }
    long FreeSpace()
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir))).AvailableFreeSpace; }
        catch (ArgumentException) { return long.MaxValue; } // Spielordner im Netzwerk
    }
    static string MB(long bytes) { return Math.Max(1, bytes >> 20) + " MB"; }

    // false: abgebrochen. Ein Fehler beim Kopieren kommt als Ausnahme heraus.
    bool CopyWithProgress(string from, long size)
    {
        long done = 0; bool cancel = false, complete = false; Exception error = null;
        using (var f = new SimsForm { Text = "SimsWrap", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(14), Icon = Icon })
        {
            var root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.Transparent };
            var text = new Label { AutoSize = true, ForeColor = SimsTheme.Text, BackColor = Color.Transparent, Margin = new Padding(3, 0, 3, 8), Text = "Musik wird kopiert …" };
            var bar = new ProgressBar { Width = 420, Height = 18, Maximum = 1000 };
            var stop = new SimsButton { Text = "Abbrechen", Width = 120, Anchor = AnchorStyles.Right, Margin = new Padding(3, 12, 3, 0) };
            stop.Click += (o, e) => { cancel = true; stop.Enabled = false; };
            root.Controls.AddRange(new Control[] { text, bar, stop });
            f.Controls.Add(root);
            var work = new Thread(() =>
            {
                try { complete = GameRepair.CopyMusic(from, dir, n => { Interlocked.Exchange(ref done, n); return !cancel; }); }
                catch (Exception e) { error = e; }
            }) { IsBackground = true };
            var timer = new System.Windows.Forms.Timer { Interval = 100 };
            timer.Tick += (o, e) =>
            {
                long n = Interlocked.Read(ref done);
                bar.Value = (int)Math.Min(1000, n * 1000 / Math.Max(1, size));
                text.Text = "Musik wird kopiert … " + (n >> 20) + " von " + MB(size);
                if (!work.IsAlive) { timer.Stop(); f.Tag = this; f.Close(); }
            };
            // Das Fenster schliesst sich erst, wenn wirklich nichts mehr kopiert wird
            f.FormClosing += (o, e) => { if (f.Tag == null) { cancel = true; e.Cancel = true; } };
            f.Shown += (o, e) => { work.Start(); timer.Start(); };
            f.ShowDialog(this);
            timer.Dispose();
        }
        if (error != null) throw error is UnauthorizedAccessException || error is IOException ? error : new IOException(error.Message, error);
        return complete;
    }
}

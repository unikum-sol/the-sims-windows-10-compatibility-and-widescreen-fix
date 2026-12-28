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
            string what = save ? T.S("The Sims has no sound at all in this folder", "Die Sims bleibt in diesem Ordner ganz ohne Ton")
                : T.S("The Sims cannot save in this folder", "Die Sims kann in diesem Ordner nicht speichern") + (sound ? "" : T.S(" and has no sound at all", " und bleibt ganz ohne Ton"));
            if (Ask(owner, what + T.S(" because Windows protects it against changes:\n" + dir + "\n\n" +
                "Should the launcher make the folders \"UserData\" (savegames) and \"Music\" writable? Windows asks for administrator rights once. The game itself stays protected.\n\n" +
                "If you choose \"No\", the game starts anyway and this question does not come back. The setup can still do this later.",
                ", denn Windows schützt ihn vor Änderungen:\n" + dir + "\n\n" +
                "Soll der Starter die Ordner „UserData“ (Spielstände) und „Music“ zum Schreiben freigeben? Windows fragt dafür einmal nach Administratorrechten. Das Spiel selbst bleibt geschützt.\n\n" +
                "Bei „Nein“ startet das Spiel trotzdem, und diese Frage kommt nicht wieder. Das Setup kann die Freigabe später nachholen."), MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                if (OpenAsAdmin())
                {
                    sound = sound || GameRepair.AddEmptyIntro(dir);
                    save = GameRepair.CanSave(dir);
                    if (!(sound && save)) Tell(owner, T.S("The folder is still protected against changes. Perhaps a virus scanner or \"Controlled folder access\" in Windows blocks writing.\n\n" +
                        "The game starts anyway. " + (save ? "It has no sound, though." : "Saving will probably not work."),
                        "Der Ordner ist weiterhin vor Änderungen geschützt. Vielleicht blockiert ein Virenscanner oder der „Überwachte Ordnerzugriff“ von Windows das Schreiben.\n\n" +
                        "Das Spiel startet jetzt trotzdem. " + (save ? "Es bleibt aber ohne Ton." : "Speichern geht dann vermutlich nicht.")), MessageBoxIcon.Warning);
                }
            }
            else
            {
                s.AskAccess = false;
                try { s.Save(ini); }
                catch (Exception e) { if (!(e is UnauthorizedAccessException || e is IOException)) throw; SaveSettings(s, Path.GetFileName(ini)); }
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
        try { GameRepair.OpenForUsers(dir); return 0; }
        catch (Exception e) { Tell(null, T.S("The folders could not be made writable:\n", "Die Ordner konnten nicht freigegeben werden:\n") + e.Message, MessageBoxIcon.Error); return 1; }
    }

    static void TakeOverRedirected(IWin32Window owner)
    {
        string why = T.S("Until now, Windows had redirected your savegames to another folder because the game folder was protected. ", "Windows hatte deine Spielstände bisher in einen Ersatzordner umgeleitet, weil der Spielordner geschützt war. ");
        try
        {
            var r = GameRepair.TakeOverRedirected(dir);
            if (r == null) return;
            string date = T.S("yyyy-MM-dd HH:mm", "dd.MM.yyyy HH:mm"), original = r.Original.ToString(date, T.Culture), copy = r.Copy.ToString(date, T.Culture);
            Tell(owner, why + (r.OriginalsAreNewer
                ? T.S("But the game folder contains a newer savegame from " + original + ", and the game continues with that one.\n\nThe redirected savegame from " + copy + " is backed up in:\n",
                    "Im Spielordner liegt aber ein neuerer Stand vom " + original + ", mit ihm geht es weiter.\n\nDer umgeleitete Stand vom " + copy + " ist gesichert in:\n")
                : T.S("Now the game can save there itself. That is why the launcher has taken them over, and you continue with your latest savegame.\n\nWhat was in the game folder before is backed up in:\n",
                    "Jetzt kann das Spiel dort selbst speichern. Der Starter hat sie deshalb übernommen, es geht mit deinem letzten Stand weiter.\n\nWas vorher im Spielordner lag, ist gesichert in:\n")) + r.Backup, MessageBoxIcon.Information);
        }
        catch (Exception e)
        {
            if (!(e is UnauthorizedAccessException || e is IOException)) throw;
            Tell(owner, why + T.S("They could not be taken over into the game folder:\n" + e.Message + "\n\nNothing is lost, and the game starts anyway. But it may report errors when saving.",
                "Sie ließen sich nicht in den Spielordner übernehmen:\n" + e.Message + "\n\nEs ist nichts verloren, und das Spiel startet trotzdem. Beim Speichern kann es aber Fehler melden."), MessageBoxIcon.Warning);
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
    static string Ready { get { return T.S("Ready.", "Bereit."); } }
    string IdleText()
    {
        if (noSounds && !chkSound.Checked) return T.S("Attention: The folder SoundData is missing or incomplete. The game has no sound.", "Achtung: Der Ordner SoundData fehlt oder ist unvollständig. Das Spiel bleibt ohne Ton.");
        if (MusicMissing && !chkSound.Checked) return T.S("The music of the game is missing. Effects and voices play anyway.", "Die Musik des Spiels fehlt. Geräusche und Stimmen laufen trotzdem.");
        if (memory != null && memory.Known != null) return T.S("Ready. Version " + memory.Known + " of SimsWrap is available.", "Bereit. Version " + memory.Known + " von SimsWrap ist da.");
        return Ready;
    }

    void FetchMusic()
    {
        string from = music != null ? music.Source : null;
        if (from != null && Ask(this, T.S("The music was found here:\n" + from + "\n\nThe Sims cannot play it from the network. Should the launcher copy it into the game folder?\n\nIf you choose \"No\", you can pick another place.",
            "Die Musik wurde hier gefunden:\n" + from + "\n\nAus dem Netzwerk kann Die Sims sie nicht abspielen. Soll der Starter sie in den Spielordner kopieren?\n\nBei „Nein“ kannst du einen anderen Ort auswählen."), MessageBoxIcon.Question) != DialogResult.Yes) from = null;
        if (from == null)
        {
            using (var d = new FolderBrowserDialog { Description = T.S("Insert the CD of The Sims and choose its drive here, or a folder that contains the folder \"Music\" from the CD.", "Die CD von Die Sims einlegen und hier das Laufwerk auswählen, oder einen Ordner, in dem der Ordner „Music“ von der CD liegt."), ShowNewFolderButton = false })
            {
                if (d.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty(d.SelectedPath)) return;
                from = GameRepair.MusicIn(d.SelectedPath);
            }
            if (from == null) { Tell(this, T.S("The music of The Sims is not in that place.\n\nThe launcher looks for the folder \"Music\" from the game CD. It contains the folders \"Modes\" and \"Stations\".", "Dort ist keine Musik von Die Sims.\n\nGesucht wird der Ordner „Music“ von der Spiel-CD. Darin liegen die Ordner „Modes“ und „Stations“."), MessageBoxIcon.Warning); return; }
        }
        string target = Path.Combine(dir, "Music");
        try
        {
            long size = GameRepair.MusicSize(from);
            if (FreeSpace() < size + (50 << 20)) { Tell(this, T.S("There is not enough free space for the music (" + MB(size) + ") on the drive of the game.", "Für die Musik (" + MB(size) + ") ist auf dem Laufwerk des Spiels nicht genug Platz frei."), MessageBoxIcon.Warning); return; }
            try { Directory.CreateDirectory(target); } catch (UnauthorizedAccessException) { }
            if (!GameCheck.CanWrite(target))
            {
                if (Ask(this, T.S("Windows protects the game folder against changes. Should the launcher make the folders \"Music\" and \"UserData\" (savegames) writable?\n\nWindows asks for administrator rights once.",
                    "Windows schützt den Spielordner vor Änderungen. Soll der Starter die Ordner „Music“ und „UserData“ (Spielstände) zum Schreiben freigeben?\n\nWindows fragt dafür einmal nach Administratorrechten."), MessageBoxIcon.Question) != DialogResult.Yes || !OpenAsAdmin()) return;
                if (!GameCheck.CanWrite(target)) { Tell(this, T.S("The folder is still protected against changes:\n", "Der Ordner ist weiterhin vor Änderungen geschützt:\n") + target, MessageBoxIcon.Warning); return; }
            }
            if (!CopyWithProgress(from, size)) return;
            music = new GameRepair.Music { Place = target };
            ShowMusic();
            lblStatus.Text = T.S("The music (" + MB(size) + ") is now in the game folder. The game no longer needs the CD for it.", "Die Musik (" + MB(size) + ") liegt jetzt im Spielordner. Die CD braucht das Spiel dafür nicht mehr.");
        }
        catch (Exception e)
        {
            if (!(e is UnauthorizedAccessException || e is IOException)) throw;
            Tell(this, T.S("The music could not be copied:\n", "Die Musik konnte nicht kopiert werden:\n") + e.Message, MessageBoxIcon.Error);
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
            var text = new Label { AutoSize = true, ForeColor = SimsTheme.Text, BackColor = Color.Transparent, Margin = new Padding(3, 0, 3, 8), Text = T.S("Copying the music…", "Musik wird kopiert …") };
            var bar = new ProgressBar { Width = 420, Height = 18, Maximum = 1000 };
            var stop = new SimsButton { Text = T.S("Cancel", "Abbrechen"), Width = 120, Anchor = AnchorStyles.Right, Margin = new Padding(3, 12, 3, 0) };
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
                text.Text = T.S("Copying the music… " + (n >> 20) + " of ", "Musik wird kopiert … " + (n >> 20) + " von ") + MB(size);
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

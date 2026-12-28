// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Teil des Starters: Pruefungen vor dem Start, Beobachten des Starts, Fehlerbericht
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class NativeWatch
{
    [DllImport("kernel32")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32")] public static extern bool GetExitCodeProcess(IntPtr h, out uint code);
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32")] public static extern bool EnumChildWindows(IntPtr h, EnumProc cb, IntPtr l);
    [DllImport("user32")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr h, StringBuilder b, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, StringBuilder l, uint flags, uint ms, out IntPtr res);

    public static string ClassName(IntPtr h) { var b = new StringBuilder(256); GetClassNameW(h, b, b.Capacity); return b.ToString(); }
    public static string Text(IntPtr h)
    {
        var b = new StringBuilder(2048); IntPtr r;
        SendMessageTimeoutW(h, 0x0D /*WM_GETTEXT*/, new IntPtr(b.Capacity), b, 2 /*ABORTIFHUNG*/, 300, out r);
        return b.ToString().Trim();
    }
    public static bool Responds(IntPtr h) { IntPtr r; return SendMessageTimeoutW(h, 0 /*WM_NULL*/, IntPtr.Zero, null, 2 /*ABORTIFHUNG*/, 1000, out r) != IntPtr.Zero; }
    // Sichtbare Fenster eines Prozesses: Spielfenster oder (dialogs) dessen Meldungsfenster
    public static IntPtr FindWindowOf(int pid, bool dialogs)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            int p; GetWindowThreadProcessId(h, out p);
            if (p != pid || !IsWindowVisible(h) || (ClassName(h) == "#32770") != dialogs) return true;
            found = h; return false;
        }, IntPtr.Zero);
        return found;
    }
    public static string DialogText(IntPtr h)
    {
        var parts = new List<string> { Text(h) };
        EnumChildWindows(h, (c, l) => { if (ClassName(c) == "Static") { string t = Text(c); if (t.Length > 0) parts.Add(t); } return true; }, IntPtr.Zero);
        return string.Join(" – ", parts.Where(t => t.Length > 0));
    }
    public static void ToFront(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9 /*RESTORE*/);
        SetForegroundWindow(h);
    }
}

// Das gestartete Spiel; das Handle bleibt offen, solange der Starter den Start beobachtet
class RunningGame
{
    public IntPtr Handle; public int Pid; public DateTime Started = DateTime.Now; public string Args;
    public bool Ended(int waitMs) { return NativeWatch.WaitForSingleObject(Handle, (uint)waitMs) == 0; }
    public uint ExitCode() { uint c; return NativeWatch.GetExitCodeProcess(Handle, out c) ? c : 0; }
    public void Kill() { Native.TerminateProcess(Handle, 1); Ended(3000); }
    public void Release() { if (Handle != IntPtr.Zero) Native.CloseHandle(Handle); Handle = IntPtr.Zero; }
}

partial class StarterForm
{
    const int AskAfterMs = 45000;       // so lange auf ein Spielfenster warten, dann nachfragen
    const int WatchAfterWindowMs = 60000; // so lange nach dem Erscheinen des Fensters noch auf Abstuerze achten

    string logPath; // Protokoll des Wrappers fuer diesen Start
    bool closed;

    // ---------------------------------------------------------------- vor dem Start
    bool ReadyToStart(IWin32Window owner)
    {
        if (!File.Exists(exePath)) { Tell(owner, T.S("Sims.exe was not found:\n", "Sims.exe nicht gefunden:\n") + exePath, MessageBoxIcon.Error); return false; }
        return RightFile(owner) && NotRunningYet(owner) && WrapperComplete(owner) && NoCopyProtection(owner);
    }

    static DialogResult Ask(IWin32Window owner, string text, MessageBoxIcon icon) { return SimsMsg.Show(owner, text, "SimsWrap", MessageBoxButtons.YesNo, icon); }
    static void Tell(IWin32Window owner, string text, MessageBoxIcon icon) { SimsMsg.Show(owner, text, "SimsWrap", MessageBoxButtons.OK, icon); }

    // Zum Beispiel ein umbenanntes Archiv: Das lehnt Windows nur mit einer unverstaendlichen Meldung ab
    bool RightFile(IWin32Window owner)
    {
        var wrong = GameCheck.WrongFile(exePath);
        if (wrong != null) Tell(owner, wrong.What + T.S(" The Sims cannot start like this.\n\n", " So kann Die Sims nicht starten.\n\n") + wrong.Advice, MessageBoxIcon.Error);
        return wrong == null;
    }

    bool NotRunningYet(IWin32Window owner)
    {
        foreach (var p in Process.GetProcessesByName("Sims"))
        {
            using (p)
            {
                try { if (!string.Equals(Path.GetFullPath(p.MainModule.FileName), Path.GetFullPath(exePath), StringComparison.OrdinalIgnoreCase)) continue; }
                catch { continue; } // gehoert einem anderen Benutzer oder ist gerade beendet
                IntPtr w = NativeWatch.FindWindowOf(p.Id, false);
                if (w == IntPtr.Zero) w = NativeWatch.FindWindowOf(p.Id, true);
                if (w != IntPtr.Zero)
                {
                    if (Ask(owner, T.S("The Sims is already running. Switch to the running game?", "Die Sims läuft bereits. Zum laufenden Spiel wechseln?"), MessageBoxIcon.Question) == DialogResult.Yes) NativeWatch.ToFront(w);
                    return false;
                }
                if (Ask(owner, T.S("A game process without a window is still running from an earlier start.\nEnd it and start the game again?", "Von einem früheren Start läuft noch ein Spielprozess ohne Fenster.\nSoll er beendet und das Spiel neu gestartet werden?"), MessageBoxIcon.Question) != DialogResult.Yes) return false;
                try { p.Kill(); p.WaitForExit(3000); }
                catch (Exception e) { Tell(owner, T.S("The old game process could not be ended:\n", "Der alte Spielprozess konnte nicht beendet werden:\n") + e.Message, MessageBoxIcon.Error); return false; }
            }
        }
        return true;
    }

    // Ohne SimsWrap.dll beendet sich das Spiel beim Start ohne jede Meldung, deshalb vorher nachsehen
    bool WrapperComplete(IWin32Window owner)
    {
        string ddraw = Path.Combine(dir, "ddraw.dll"), wrap = Path.Combine(dir, "SimsWrap.dll");
        var missing = new List<string>();
        string blocked = null;
        foreach (string f in new[] { ddraw, wrap })
        {
            if (!File.Exists(f)) { missing.Add(Path.GetFileName(f)); continue; }
            try { File.ReadAllBytes(f); } catch (Exception e) { blocked = Path.GetFileName(f) + ": " + e.Message; }
        }
        if (!s.Enabled && missing.Contains("ddraw.dll")) return true; // Original-Vollbild ohne Wrapper
        string scanner = T.S("Possible reason: A virus scanner has deleted, locked or quarantined the file. Please look there and release the file. Then run SimsWrap-Setup.exe again.",
            "Möglicher Grund: Ein Virenscanner hat die Datei gelöscht, gesperrt oder in Quarantäne verschoben. Bitte dort nachsehen und die Datei freigeben. Danach SimsWrap-Setup.exe noch einmal ausführen.");
        if (missing.Count > 0) { Tell(owner, T.S("SimsWrap is not complete, so the game cannot start.\n\nMissing: ", "SimsWrap ist nicht vollständig, so kann das Spiel nicht starten.\n\nEs fehlt: ") + string.Join(", ", missing) + "\n\n" + scanner, MessageBoxIcon.Error); return false; }
        if (blocked != null) { Tell(owner, T.S("A file of SimsWrap cannot be read, so the game cannot start.\n\n", "Eine Datei von SimsWrap ist nicht lesbar, so kann das Spiel nicht starten.\n\n") + blocked + "\n\n" + scanner, MessageBoxIcon.Error); return false; }
        if (s.Enabled && !GameCheck.IsOurDdraw(ddraw))
        {
            Tell(owner, T.S("The ddraw.dll in the game folder does not belong to SimsWrap but probably to another program.\n\nPlease run SimsWrap-Setup.exe again. It backs up the existing file.",
                "Die ddraw.dll im Spielordner gehört nicht zu SimsWrap, sondern vermutlich zu einem anderen Programm.\n\nBitte SimsWrap-Setup.exe noch einmal ausführen. Die vorhandene Datei wird dabei gesichert."), MessageBoxIcon.Error);
            return false;
        }
        return true;
    }

    bool NoCopyProtection(IWin32Window owner)
    {
        if (!GameCheck.HasSafeDisc(exePath)) return true;
        return Ask(owner, T.S("This Sims.exe still has the CD copy protection SafeDisc. Windows 10 and Windows 11 do not run it. The game does not start with it, not even with SimsWrap.\n\n" +
            "You need a Sims.exe without SafeDisc. SimsWrap_README.md tells you more under \"Installation\", step 1.\n\nTry anyway?",
            "Diese Sims.exe hat noch den CD-Kopierschutz SafeDisc. Windows 10 und Windows 11 führen ihn nicht aus. Das Spiel startet damit nicht, auch nicht mit SimsWrap.\n\n" +
            "Nötig ist eine Sims.exe ohne SafeDisc. Mehr dazu steht in SimsWrap_README.md unter „Installation“, Schritt 1.\n\nTrotzdem versuchen?"), MessageBoxIcon.Warning) == DialogResult.Yes;
    }

    // ---------------------------------------------------------------- beim Start
    void Busy(bool on)
    {
        if (IsDisposed) return;
        btnPlay.Enabled = btnSave.Enabled = btnUpdate.Enabled = btnMusic.Enabled = language.Enabled = !on;
        lblStatus.Text = on ? T.S("Starting the game…", "Das Spiel wird gestartet …") : idle = IdleText();
        Refresh();
    }

    // Wartet, bis das Spiel sein Fenster zeigt, holt es nach vorn und achtet danach noch kurz auf Abstuerze.
    // true: Das Spiel laeuft (oder wurde normal beendet), der Starter kann sich schliessen.
    bool WatchStart(IWin32Window owner, RunningGame game)
    {
        var clock = Stopwatch.StartNew();
        long shownAt = -1, askAt = AskAfterMs;
        string ownMessage = null;
        IntPtr win = IntPtr.Zero;
        Busy(true);
        try
        {
            while (true)
            {
                if (game.Ended(shownAt < 0 ? 50 : 200))
                {
                    uint code = game.ExitCode();
                    if (shownAt >= 0 && !IsCrash(code)) return true;
                    if (owner != null && !IsDisposed) Show();
                    if (ownMessage != null && !IsCrash(code)) { statusAfter = T.S("The game quit with a message: ", "Das Spiel hat sich mit einer Meldung beendet: ") + ownMessage; return false; }
                    string sec = (clock.ElapsedMilliseconds / 1000.0).ToString("0.0", T.Culture);
                    StartFailed(owner, game, T.S("The Sims quit again after " + sec + " seconds.", "Die Sims hat sich nach " + sec + " Sekunden wieder beendet."), code, ownMessage);
                    return false;
                }
                Application.DoEvents();
                if (closed) return true; // Starter wurde waehrenddessen geschlossen
                if (shownAt >= 0)
                {
                    if (clock.ElapsedMilliseconds - shownAt < WatchAfterWindowMs) continue;
                    // Fertig, wenn das Fenster noch da ist und reagiert. Sonst ist das Spiel vermutlich abgestuerzt und endet erst,
                    // wenn die Absturzmeldung von Windows geschlossen ist.
                    if (!NativeWatch.IsWindow(win)) win = NativeWatch.FindWindowOf(game.Pid, false);
                    if (win != IntPtr.Zero && NativeWatch.Responds(win)) return true;
                    continue;
                }

                IntPtr dlg = NativeWatch.FindWindowOf(game.Pid, true);
                if (dlg != IntPtr.Zero)
                {
                    if (ownMessage == null) { ownMessage = NativeWatch.DialogText(dlg); NativeWatch.ToFront(dlg); }
                    askAt = clock.ElapsedMilliseconds + AskAfterMs; // Meldung steht noch offen: nicht zusaetzlich nachfragen
                    continue;
                }
                win = NativeWatch.FindWindowOf(game.Pid, false);
                if (win != IntPtr.Zero)
                {
                    shownAt = clock.ElapsedMilliseconds;
                    NativeWatch.ToFront(win);
                    if (owner != null) Hide();
                    continue;
                }
                if (clock.ElapsedMilliseconds < askAt) continue;
                if (Ask(owner, T.S("The game has been started, but it does not show a window yet.\n\nKeep waiting? If you choose \"No\", the game is ended and an error report is written.", "Das Spiel wurde gestartet, zeigt aber noch kein Fenster.\n\nWeiter warten? Bei „Nein“ wird das Spiel beendet und ein Fehlerbericht geschrieben."), MessageBoxIcon.Question) == DialogResult.Yes
                    || NativeWatch.FindWindowOf(game.Pid, false) != IntPtr.Zero) { askAt = clock.ElapsedMilliseconds + AskAfterMs; continue; }
                game.Kill();
                long waited = clock.ElapsedMilliseconds / 1000;
                StartFailed(owner, game, T.S("The Sims did not show a window within " + waited + " seconds and was ended.", "Die Sims hat nach " + waited + " Sekunden kein Fenster gezeigt und wurde beendet."), null, null);
                return false;
            }
        }
        finally { Busy(false); if (statusAfter != null && !IsDisposed) lblStatus.Text = statusAfter; statusAfter = null; }
    }
    string statusAfter;

    // NTSTATUS-Fehler (0xC...) und unbehandelte Ausnahmen (0xE...); kleine Werte und -1 sind gewoehnliche Rueckgabewerte
    static bool IsCrash(uint code) { return (code >= 0xC0000000 && code < 0xF0000000) || (code >= 0x80000000 && code < 0x80000010); }

    bool FreshLog(RunningGame g) { try { return File.Exists(logPath) && File.GetLastWriteTime(logPath) >= g.Started.AddSeconds(-1); } catch { return false; } }

    string Cause(RunningGame g, uint? code)
    {
        bool loaded = FreshLog(g), known = s.Log && s.Enabled; // ohne Protokoll ist nicht bekannt, ob SimsWrap geladen wurde
        if (code == null) return T.S("unknown. The error report has the details.", "unbekannt. Einzelheiten stehen im Fehlerbericht.");
        switch (code.Value)
        {
            case 0xE0434352: return loaded || !known ? T.S("an error in SimsWrap. The error report has the details.", "ein Fehler in SimsWrap. Einzelheiten stehen im Fehlerbericht.")
                : T.S("SimsWrap.dll could not be loaded. Often a virus scanner blocks the file.", "SimsWrap.dll konnte nicht geladen werden. Oft blockiert ein Virenscanner die Datei.");
            case 0xC0000135: return T.S("A DLL file is missing. Windows names it in its own message.", "Eine DLL-Datei fehlt. Windows nennt sie in seiner eigenen Meldung.");
            case 0xC000007B: return T.S("A DLL file in the game folder is damaged or does not belong to the game.", "Eine DLL-Datei im Spielordner ist beschädigt oder gehört nicht zum Spiel.");
            case 0xC0000138: case 0xC0000139: return T.S("A DLL file in the game folder does not match this version of the game.", "Eine DLL-Datei im Spielordner passt nicht zu dieser Spielversion.");
            case 0xC0000142: return T.S("A DLL file of the game could not be started.", "Eine DLL-Datei des Spiels ließ sich nicht starten.");
            case 0xC0000022: return T.S("Windows or a virus scanner denied access.", "Windows oder ein Virenscanner hat den Zugriff verweigert.");
        }
        string early = known && !loaded ? T.S(" before SimsWrap was loaded", ", noch bevor SimsWrap geladen wurde") : "";
        if (IsCrash(code.Value)) return T.S("The game crashed" + early + ". Missing or damaged game files can be the reason.", "Das Spiel ist abgestürzt" + early + ". Das kann an fehlenden oder beschädigten Spieldateien liegen.");
        return T.S("The game quit by itself" + early + ". This happens, for example, if game files are missing or if Sims.exe has a copy protection.", "Das Spiel hat sich selbst beendet" + early + ". Das passiert zum Beispiel, wenn Spieldateien fehlen oder die Sims.exe einen Kopierschutz hat.");
    }

    void StartFailed(IWin32Window owner, RunningGame g, string what, uint? code, string ownMessage)
    {
        statusAfter = T.S("The last start failed.", "Der letzte Start ist fehlgeschlagen.");
        string cause = Cause(g, code);
        string file = null, problem = null;
        try { file = WriteReport(g, what, cause, code, ownMessage); } catch (Exception e) { problem = e.Message; }
        string text = what + T.S("\n\nLikely cause: ", "\n\nWahrscheinliche Ursache: ") + cause + (code > 0 ? T.S("\nError code: 0x", "\nFehlercode: 0x") + code.Value.ToString("X8") : "");
        if (file == null) { Tell(owner, text + T.S("\n\nAn error report could not be written: ", "\n\nEin Fehlerbericht konnte nicht geschrieben werden: ") + problem, MessageBoxIcon.Error); return; }
        if (Ask(owner, text + T.S("\n\nAn error report was saved:\n" + file + "\n\nOpen it now? It is not sent automatically.", "\n\nEin Fehlerbericht wurde gespeichert:\n" + file + "\n\nJetzt öffnen? Er wird nicht automatisch verschickt."), MessageBoxIcon.Error) == DialogResult.Yes)
        {
            try { Process.Start(new ProcessStartInfo("notepad.exe", "\"" + file + "\"") { UseShellExecute = true }); }
            catch (Exception e) { Tell(owner, T.S("The error report could not be opened:\n", "Der Fehlerbericht konnte nicht geöffnet werden:\n") + e.Message, MessageBoxIcon.Error); }
        }
    }

    // ---------------------------------------------------------------- Fehlerbericht (nur als Datei auf diesem PC)
    string WriteReport(RunningGame g, string what, string cause, uint? code, string ownMessage)
    {
        var sb = new StringBuilder();
        Action<string, Func<string>> add = (name, f) => { string v; try { v = f(); } catch (Exception e) { v = Unreadable(e); } sb.AppendLine(name.PadRight(22) + v); };
        Action<string> head = t => { sb.AppendLine(); sb.AppendLine(t); sb.AppendLine(new string('-', t.Length)); };
        string title = T.S("SimsWrap error report", "SimsWrap Fehlerbericht");
        sb.AppendLine(title); sb.AppendLine(new string('=', title.Length));
        add(T.S("Time:", "Zeit:"), () => g.Started.ToString("yyyy-MM-dd HH:mm:ss"));
        add("SimsWrap:", () => Application.ProductVersion);
        add("Windows:", WindowsVersion);
        add(".NET Framework:", () => Convert.ToString(Reg(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release")));
        add(T.S("Result:", "Ergebnis:"), () => what);
        if (code != null) add(T.S("Error code:", "Fehlercode:"), () => "0x" + code.Value.ToString("X8"));
        add(T.S("Likely cause:", "Vermutung:"), () => cause);
        if (ownMessage != null) add(T.S("Message of the game:", "Meldung des Spiels:"), () => ownMessage.Replace("\r", "").Replace("\n", " "));

        head(T.S("Game folder", "Spielordner"));
        add(T.S("Folder:", "Ordner:"), () => dir);
        add(T.S("Writable:", "Beschreibbar:"), () => GameCheck.CanWrite(dir) ? T.S("yes", "ja") : T.S("no, settings and log are in ", "nein, Einstellungen und Protokoll liegen in ") + userDir);
        foreach (string n in new[] { "Sims.exe", "ddraw.dll", "SimsWrap.dll" }) { string f = n; add(f + ":", () => FileLine(f)); }
        add(T.S("Other DLLs:", "Weitere DLLs:"), () => string.Join(", ", Directory.GetFiles(dir, "*.dll").Select(Path.GetFileName).Where(f => !new[] { "ddraw.dll", "simswrap.dll" }.Contains(f.ToLowerInvariant()))));
        add(T.S("Saving possible:", "Speichern möglich:"), () => GameRepair.CanSave(dir) ? T.S("yes", "ja") : T.S("NO, UserData is write protected", "NEIN, UserData ist schreibgeschützt"));
        add(T.S("Sound:", "Ton:"), () => (GameRepair.SoundStaysOn(dir) ? T.S("on", "an") : T.S("OFF, because the game finds no music", "AUS, weil das Spiel keine Musik findet")) + (GameRepair.HasSounds(dir) ? "" : ", SoundData " + T.S("MISSING", "FEHLT")));
        add(T.S("Data folders:", "Datenordner:"), () => string.Join(", ", new[] { "GameData", "UserData", "UIGraphics", "SoundData", "Music" }.Select(f => f + (Directory.Exists(Path.Combine(dir, f)) ? "" : T.S(" MISSING", " FEHLT")))));

        head("Start");
        add(T.S("Options:", "Optionen:"), () => g.Args);
        add(T.S("Settings:", "Einstellungen:"), () => string.Format(T.S("Wrapper={0} Mode={1} Monitor={2} Output={3}x{4} Window={5}x{6} Game={7}x{8}", "Wrapper={0} Modus={1} Monitor={2} Ausgabe={3}x{4} Fenster={5}x{6} Spiel={7}x{8}"), s.Enabled ? T.S("on", "an") : T.S("off", "aus"), s.Mode, s.Monitor, s.OutputW, s.OutputH, s.WindowW, s.WindowH, s.GameW, s.GameH));
        add(T.S("Displays:", "Bildschirme:"), () => string.Join(", ", Screen.AllScreens.Select(x => x.DeviceName.Replace(@"\\.\", "") + " " + x.Bounds.Width + "x" + x.Bounds.Height + (x.Primary ? T.S(" (main)", " (Haupt)") : ""))));
        foreach (var h in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            var hive = h;
            object v = null; try { v = Reg(hive, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", exePath); } catch { }
            if (v != null) add(T.S("Compatibility:", "Kompatibilität:"), () => v + (hive == RegistryHive.LocalMachine ? T.S("  (for all users)", "  (für alle Benutzer)") : ""));
        }

        head(T.S("Windows event log", "Windows-Ereignisanzeige"));
        sb.AppendLine(code != null && IsCrash(code.Value) ? WindowsEvents(g.Started) : T.S("(not queried)", "(nicht abgefragt)"));

        head("SimsWrap.log");
        try { sb.AppendLine(FreshLog(g) ? LogExcerpt() : T.S("(No log was written during this start.)", "(Bei diesem Start wurde kein Protokoll geschrieben.)")); }
        catch (Exception e) { sb.AppendLine(Unreadable(e)); }

        // Der Windows-Benutzername steht nur in Pfaden: durch einen Platzhalter ersetzen
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string text = profile.Length > 3 ? System.Text.RegularExpressions.Regex.Replace(sb.ToString(), System.Text.RegularExpressions.Regex.Escape(profile), "%USERPROFILE%", System.Text.RegularExpressions.RegexOptions.IgnoreCase) : sb.ToString();
        string name2 = T.S("SimsWrap_error_report.txt", "SimsWrap_Fehlerbericht.txt"); // beide kennt auch das Setup, zum Deinstallieren
        foreach (string folder in new[] { dir, userDir })
        {
            string f = Path.Combine(folder, name2);
            try { Directory.CreateDirectory(folder); File.WriteAllText(f, text, new UTF8Encoding(true)); return f; }
            catch (Exception) { if (folder == userDir) throw; }
        }
        return null;
    }

    static string Unreadable(Exception e) { return T.S("(not readable: ", "(nicht lesbar: ") + e.Message + ")"; }

    string FileLine(string name)
    {
        string f = Path.Combine(dir, name);
        if (!File.Exists(f)) return T.S("MISSING", "FEHLT");
        var fi = new FileInfo(f);
        string hash; using (var sha = System.Security.Cryptography.SHA256.Create()) using (var st = File.OpenRead(f)) hash = BitConverter.ToString(sha.ComputeHash(st)).Replace("-", "").Substring(0, 16);
        string line = fi.Length + T.S(" bytes, ", " Bytes, ") + fi.LastWriteTime.ToString("yyyy-MM-dd") + ", SHA-256 " + hash + "…";
        if (name == "Sims.exe")
        {
            var i = GameCheck.Inspect(f);
            line += ", SafeDisc: " + (i.SafeDisc ? T.S("YES", "JA") : T.S("no", "nein")) + T.S(", sections: ", ", Abschnitte: ") + string.Join(" ", i.Sections) + T.S(" (entry in ", " (Einsprung in ") + i.EntrySection + ")";
        }
        else if (name == "ddraw.dll") line += GameCheck.IsOurDdraw(f) ? T.S(", from SimsWrap", ", von SimsWrap") : T.S(", NOT from SimsWrap", ", NICHT von SimsWrap");
        else if (name == "SimsWrap.dll") line += T.S(", version ", ", Version ") + FileVersionInfo.GetVersionInfo(f).FileVersion;
        return line;
    }

    static object Reg(RegistryHive hive, string key, string value)
    {
        using (var b = RegistryKey.OpenBaseKey(hive, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default))
        using (var k = b.OpenSubKey(key)) return k == null ? null : k.GetValue(value);
    }

    static string WindowsVersion()
    {
        const string k = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        string build = Convert.ToString(Reg(RegistryHive.LocalMachine, k, "CurrentBuild"));
        string name = Convert.ToString(Reg(RegistryHive.LocalMachine, k, "ProductName"));
        int n; if (int.TryParse(build, out n) && n >= 22000) name = name.Replace("Windows 10", "Windows 11"); // dort steht auch bei Windows 11 noch "10"
        return name + " " + Reg(RegistryHive.LocalMachine, k, "DisplayVersion") + ", Build " + build + "." + Reg(RegistryHive.LocalMachine, k, "UBR") + (Environment.Is64BitOperatingSystem ? T.S(", 64-bit", ", 64 Bit") : T.S(", 32-bit", ", 32 Bit"));
    }

    // Windows traegt Abstuerze mit Modul bzw. .NET-Fehlertext ein, oft erst ein bis zwei Sekunden spaeter
    string WindowsEvents(DateTime since)
    {
        for (int attempt = 0; ; attempt++)
        {
            var res = new List<string>();
            try
            {
                using (var log = new EventLog("Application"))
                {
                    var entries = log.Entries;
                    for (int i = entries.Count - 1, n = 0; i >= 0 && n < 200; i--, n++)
                    {
                        EventLogEntry e; try { e = entries[i]; } catch { continue; }
                        if (e.TimeGenerated < since.AddSeconds(-2)) break;
                        if (e.Source != ".NET Runtime" && e.Source != "Application Error") continue;
                        string m = e.Message;
                        // Bei Abstuerzen steht der ganze Pfad im Eintrag, bei .NET-Fehlern nur der Dateiname
                        if (m.IndexOf(e.Source == "Application Error" ? exePath : "Sims.exe", StringComparison.OrdinalIgnoreCase) >= 0) res.Add("[" + e.Source + "] " + (m.Length > 1500 ? m.Substring(0, 1500) + " …" : m).Trim());
                    }
                }
            }
            catch (Exception e) { return Unreadable(e); }
            if (res.Count > 0 || attempt >= 5) return res.Count > 0 ? string.Join(Environment.NewLine, res) : T.S("(no entries about Sims.exe)", "(keine Einträge zu Sims.exe)");
            Thread.Sleep(500);
        }
    }

    // Anfang und Ende des Protokolls reichen: vorn stehen System und Einstellungen, hinten der letzte Schritt
    string LogExcerpt()
    {
        var lines = new List<string>();
        using (var r = new StreamReader(new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) { string l; while ((l = r.ReadLine()) != null) lines.Add(l); }
        if (lines.Count > 220) { int cut = lines.Count - 200; lines.RemoveRange(60, cut); lines.Insert(60, T.S("[… " + cut + " lines left out …]", "[… " + cut + " Zeilen ausgelassen …]")); }
        return string.Join(Environment.NewLine, lines);
    }
}

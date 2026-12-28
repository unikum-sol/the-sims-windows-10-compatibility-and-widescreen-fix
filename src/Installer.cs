// SPDX-License-Identifier: AGPL-3.0-or-later
// SimsWrap Setup - installs the SimsWrap DirectDraw wrapper into a The Sims (2000) game folder.
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
//
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. This program is distributed WITHOUT ANY
// WARRANTY. See the LICENSE file or <https://www.gnu.org/licenses/>.
//
// Command line (optional):  /dir "<game folder>"  /install  /uninstall  /quiet  /noshortcut  /language de|en
// The launcher updates itself with  /dir "<game folder>" /install /quiet /noshortcut /update  and goes back with  /dir "<game folder>" /undo /quiet
// Launchers that are already installed call every later setup like this, so never change these switches or the exit codes:
// 0 done, 1 failed, 2 wrong call, 3 files disappeared right after copying (virus scanner), 4 the game is running
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("SimsWrap Setup")]
[assembly: AssemblyProduct("the-sims-windows-10-compatibility-and-widescreen-fix")]
[assembly: AssemblyCopyright("Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors, AGPL-3.0-or-later")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

// Files carried inside this exe as resources: resource name -> file name in the game folder
static class Payload
{
    public static readonly string[][] Files =
    {
        new[] { "ddraw.dll", "ddraw.dll" },
        new[] { "SimsWrap.dll", "SimsWrap.dll" },
        new[] { "Starter.exe", "Die Sims Starter.exe" },
        new[] { "README.md", "SimsWrap_README.md" },
        new[] { "LICENSE", "SimsWrap_LICENSE.txt" },
    };
    public const string StarterFile = "Die Sims Starter.exe";
    public const string ForeignDdrawBackup = "ddraw.dll.before-simswrap";

    public static Stream Open(string res)
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(res);
    }
    public static bool Complete()
    {
        return Files.All(f => Open(f[0]) != null);
    }
}

class Installer
{
    // Functions instead of texts, so that the log changes its language together with the window
    public readonly List<Func<string>> Log = new List<Func<string>>();
    public void W(Func<string> line) { Log.Add(line); }

    public static bool IsInstalled(string dir)
    {
        return File.Exists(Path.Combine(dir, "SimsWrap.dll")) && File.Exists(Path.Combine(dir, "ddraw.dll")) && GameCheck.IsOurDdraw(Path.Combine(dir, "ddraw.dll"));
    }

    // keepOld: leaves the replaced files next to the new ones, for the way back
    public void Install(string dir, bool shortcut, bool keepOld = false)
    {
        Directory.CreateDirectory(dir);
        string ddraw = Path.Combine(dir, "ddraw.dll");
        if (File.Exists(ddraw) && !GameCheck.IsOurDdraw(ddraw))
        {
            string bak = Path.Combine(dir, Payload.ForeignDdrawBackup);
            if (!File.Exists(bak)) { File.Copy(ddraw, bak); W(() => T.S("Existing foreign ddraw.dll backed up as ", "Vorhandene fremde ddraw.dll gesichert als ") + Payload.ForeignDdrawBackup); }
        }
        Replaced.Clean(dir); // from the last update, if the launcher was not allowed to delete it
        ReplaceFiles(dir);
        if (!keepOld) Replaced.Clean(dir);
        // Old generated graphics would no longer match a new wrapper version
        string cache = Path.Combine(dir, "SimsWrap_Cache");
        if (Directory.Exists(cache)) { try { Directory.Delete(cache, true); W(() => T.S("Cleared SimsWrap_Cache", "SimsWrap_Cache geleert")); } catch { } }
        if (File.Exists(Path.Combine(dir, "SimsWrap.ini"))) W(() => T.S("Existing settings (SimsWrap.ini) kept", "Vorhandene Einstellungen (SimsWrap.ini) beibehalten"));
        if (!File.Exists(Path.Combine(dir, "Sims.exe"))) W(() => T.S("Note: no Sims.exe found in this folder.", "Hinweis: In diesem Ordner wurde keine Sims.exe gefunden."));
        var wrong = GameCheck.WrongFile(Path.Combine(dir, "Sims.exe"));
        if (wrong != null) W(() => T.S("Note: ", "Hinweis: ") + wrong.What);
        if (File.Exists(Path.Combine(dir, "Sims.exe"))) MakeUsable(dir);
        CheckFiles(dir);
        if (shortcut)
        {
            try { CreateShortcut(dir); W(() => T.S("Desktop shortcut created", "Verknüpfung auf dem Desktop angelegt")); }
            catch (Exception e) { W(() => T.S("Desktop shortcut not possible: ", "Desktop-Verknüpfung nicht möglich: ") + e.Message); }
        }
    }

    // Replaces all files or none, because a mix of two versions might not start. A file in use cannot be deleted, but it can be
    // renamed: that is how the launcher can stay open during its own update.
    void ReplaceFiles(string dir)
    {
        var names = Payload.Files.Select(f => Path.Combine(dir, f[1])).ToArray();
        var placed = new List<string>();
        string ending = Replaced.Ending();
        try
        {
            // First write everything next to the old files: a missing right or a full disk shows up before anything has changed
            for (int i = 0; i < names.Length; i++)
                using (var src = Payload.Open(Payload.Files[i][0]))
                {
                    if (src == null) throw new Exception(T.S("Setup is incomplete, missing: ", "Setup ist unvollständig, es fehlt: ") + Payload.Files[i][0]);
                    using (var o = File.Create(names[i] + Replaced.New)) src.CopyTo(o);
                }
            foreach (string f in names)
            {
                if (File.Exists(f))
                {
                    File.SetAttributes(f, FileAttributes.Normal);
                    Replaced.Move(f, f + ending);
                }
                Replaced.Move(f + Replaced.New, f);
                placed.Add(f);
            }
        }
        catch
        {
            foreach (string f in names) try { File.Delete(f + Replaced.New); } catch { }
            foreach (string f in placed) try { File.Delete(f); } catch { }
            try { Replaced.Restore(dir, ending); } catch { }
            throw;
        }
        foreach (var f in Payload.Files) W(() => T.S("Copied: ", "Kopiert: ") + f[1]);
    }

    // The game must be able to save, and it must not switch off its sound because the music is missing, see GameRepair
    void MakeUsable(string dir)
    {
        bool save = false;
        try
        {
            // An administrator may always write, so look at what the other users may do
            save = GameRepair.IsElevated() ? GameRepair.UsersCanSave(dir) : GameRepair.CanSave(dir);
            if (!save)
            {
                GameRepair.OpenForUsers(dir);
                save = true;
                W(() => T.S("Saving made possible: the folders UserData and Music are now writable", "Speichern ermöglicht: Die Ordner UserData und Music sind jetzt beschreibbar"));
            }
        }
        catch (Exception e) { W(() => T.S("WARNING: the game may not be able to save in this folder: ", "WARNUNG: Das Spiel kann in diesem Ordner vielleicht nicht speichern: ") + e.Message); }
        try
        {
            var r = save ? GameRepair.TakeOverRedirected(dir) : null;
            if (r != null) W(() => (r.OriginalsAreNewer ? T.S("Older savegames that Windows had redirected were put aside: ", "Ältere Spielstände, die Windows umgeleitet hatte, beiseitegelegt: ")
                : T.S("Savegames that Windows had redirected taken over, backup: ", "Von Windows umgeleitete Spielstände übernommen, Sicherung: ")) + r.Backup);
        }
        catch (Exception e) { W(() => T.S("WARNING: savegames that Windows had redirected could not be taken over: ", "WARNUNG: Von Windows umgeleitete Spielstände ließen sich nicht übernehmen: ") + e.Message); }
        try
        {
            if (!GameRepair.SoundStaysOn(dir) && GameRepair.AddEmptyIntro(dir)) W(() => T.S("Sound stays on without the CD: empty file Music\\sims.wve created", "Der Ton bleibt auch ohne CD an: leere Datei Music\\sims.wve angelegt"));
            if (GameRepair.FindMusic(dir, false).Place == null) W(() => T.S("Note: the music was not found. The launcher can copy it from the CD (button \"Get music\").", "Hinweis: Die Musik wurde nicht gefunden. Der Starter kann sie von der CD kopieren (Knopf „Musik holen“)."));
        }
        catch (Exception e) { W(() => T.S("Note: music not checked: ", "Hinweis: Musik nicht geprüft: ") + e.Message); }
    }

    // Virus scanners may remove or lock a new file a moment after it was written. The game would then quit without any message.
    void CheckFiles(string dir)
    {
        System.Threading.Thread.Sleep(1500);
        foreach (var f in Payload.Files)
        {
            try
            {
                using (var src = Payload.Open(f[0]))
                    if (File.ReadAllBytes(Path.Combine(dir, f[1])).Length == src.Length) continue;
            }
            catch { }
            Problems.Add(f[1]);
        }
        if (Problems.Count > 0) W(() => T.S("WARNING: missing or locked right after copying: ", "WARNUNG: Direkt nach dem Kopieren verschwunden oder gesperrt: ") + string.Join(", ", Problems));
    }
    public readonly List<string> Problems = new List<string>();

    public void Uninstall(string dir)
    {
        string ddraw = Path.Combine(dir, "ddraw.dll");
        if (File.Exists(ddraw) && GameCheck.IsOurDdraw(ddraw)) { File.Delete(ddraw); W(() => T.S("Removed: ddraw.dll", "Entfernt: ddraw.dll")); }
        foreach (var f in Payload.Files.Skip(1))
        {
            string p = Path.Combine(dir, f[1]);
            if (File.Exists(p)) { File.Delete(p); W(() => T.S("Removed: ", "Entfernt: ") + f[1]); }
        }
        Replaced.Clean(dir);
        foreach (var extra in new[] { "SimsWrap.ini", "SimsWrap.log", "SimsWrap_Fehlerbericht.txt", "SimsWrap_error_report.txt", "SimsWrap_foto.bmp", "SimsWrap_foto.anf", "SimsWrap_maustrace.anf" })
        {
            string p = Path.Combine(dir, extra);
            if (File.Exists(p)) { try { File.Delete(p); W(() => T.S("Removed: ", "Entfernt: ") + extra); } catch { } }
        }
        string cache = Path.Combine(dir, "SimsWrap_Cache");
        if (Directory.Exists(cache)) { try { Directory.Delete(cache, true); W(() => T.S("Removed: SimsWrap_Cache", "Entfernt: SimsWrap_Cache")); } catch { } }
        // Settings and logs that the launcher keeps in the user profile if the game folder is write protected
        string user = GameCheck.UserDir(dir);
        if (Directory.Exists(user))
        {
            try
            {
                var backups = Directory.GetDirectories(user).Where(GameRepair.IsBackup).ToArray();
                foreach (var d in Directory.GetDirectories(user).Except(backups)) Directory.Delete(d, true);
                foreach (var f in Directory.GetFiles(user)) File.Delete(f);
                W(() => T.S("Removed settings in the user profile", "Einstellungen im Benutzerprofil entfernt"));
                if (backups.Length > 0) W(() => T.S("Kept: backups of savegames in ", "Behalten: Sicherungen von Spielständen in ") + user); else Directory.Delete(user);
            }
            catch { }
        }
        try { if (GameRepair.RemoveEmptyIntro(dir)) W(() => T.S("Removed: ", "Entfernt: ") + @"Music\sims.wve"); } catch { }
        string bak = Path.Combine(dir, Payload.ForeignDdrawBackup);
        if (File.Exists(bak) && !File.Exists(ddraw)) { File.Move(bak, ddraw); W(() => T.S("Restored the previous ddraw.dll", "Vorherige ddraw.dll wiederhergestellt")); }
        // Profiles that the launcher created with "Save"
        try
        {
            foreach (var prof in Directory.GetFiles(dir, "SimsWrap_Profile_*.ini"))
            { try { File.Delete(prof); W(() => T.S("Removed: ", "Entfernt: ") + Path.GetFileName(prof)); } catch { } }
        }
        catch { }
        // Desktop shortcuts, but only those that lead to the launcher in this folder: there may be another installation
        string starter = Path.Combine(dir, Payload.StarterFile);
        try
        {
            foreach (var l in Directory.GetFiles(ShellLink.Desktop, "*.lnk").Where(x => LeadsTo(x, starter)))
            { try { File.Delete(l); W(() => T.S("Removed desktop shortcut: ", "Desktop-Verknüpfung entfernt: ") + Path.GetFileNameWithoutExtension(l)); } catch { } }
        }
        catch { }
    }

    static bool LeadsTo(string shortcut, string file)
    {
        string t = ShellLink.Target(shortcut);
        try { return !string.IsNullOrEmpty(t) && string.Equals(Path.GetFullPath(t), Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase); }
        catch (ArgumentException) { return false; } // a shortcut to something else than a file
        catch (NotSupportedException) { return false; }
        catch (IOException) { return false; }
    }

    static void CreateShortcut(string dir)
    {
        string target = Path.Combine(dir, Payload.StarterFile), exe = Path.Combine(dir, "Sims.exe");
        string en = Path.Combine(ShellLink.Desktop, "The Sims (SimsWrap).lnk"), de = Path.Combine(ShellLink.Desktop, "Die Sims (SimsWrap).lnk");
        string other = T.S(de, en); // from an earlier installation in the other language
        if (File.Exists(other) && LeadsTo(other, target)) File.Delete(other);
        ShellLink.Create(T.S(en, de), target, null, dir, (File.Exists(exe) ? exe : target) + ",0", null);
    }

    // The language chosen here also applies to the launcher. It uses the newer one of these two files, so their times must not change.
    public void PassLanguage(string dir)
    {
        string own = Path.Combine(dir, "SimsWrap.ini"), user = Path.Combine(GameCheck.UserDir(dir), "SimsWrap.ini");
        try
        {
            if (!File.Exists(own) && !File.Exists(user)) File.WriteAllText(own, "[Launcher]\r\n");
            foreach (string f in new[] { own, user }.Where(File.Exists))
            {
                var time = File.GetLastWriteTimeUtc(f);
                File.SetAttributes(f, FileAttributes.Normal);
                File.WriteAllLines(f, File.ReadAllLines(f).Where(l => !l.StartsWith("Language=", StringComparison.OrdinalIgnoreCase)).Concat(new[] { "Language=" + T.Code }).ToArray());
                File.SetLastWriteTimeUtc(f, time);
            }
        }
        catch (Exception e) { W(() => T.S("Note: the launcher could not take over the language: ", "Hinweis: Der Starter konnte die Sprache nicht übernehmen: ") + e.Message); }
    }

    // Possible game folders: registry entries of the original installer plus common paths
    public static List<string> FindGameFolders()
    {
        var res = new List<string>();
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            try
            {
                using (var hk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (var k = hk.OpenSubKey(@"SOFTWARE\Maxis\The Sims"))
                {
                    if (k == null) continue;
                    foreach (var name in new[] { "SIMS_DATA", "InstallPath", "Install Dir", "Path" })
                    {
                        var v = k.GetValue(name) as string;
                        if (!string.IsNullOrEmpty(v)) res.Add(v.TrimEnd('\\'));
                    }
                }
            }
            catch { }
        }
        foreach (var pf in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
        {
            if (string.IsNullOrEmpty(pf)) continue;
            foreach (var sub in new[] { @"Maxis\The Sims", @"Maxis\Die Sims", @"EA Games\The Sims", @"The Sims", @"Die Sims" })
                res.Add(Path.Combine(pf, sub));
        }
        return res.Where(p => { try { return File.Exists(Path.Combine(p, "Sims.exe")); } catch { return false; } })
                  .Select(p => RealCase(Path.GetFullPath(p))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Registry entries are often lower case; show the folder as it is spelled on disk
    static string RealCase(string p)
    {
        try
        {
            var di = new DirectoryInfo(p);
            if (di.Parent == null) return di.FullName.ToUpperInvariant();
            string parent = RealCase(di.Parent.FullName);
            var m = new DirectoryInfo(parent).GetDirectories(di.Name);
            return m.Length > 0 ? Path.Combine(parent, m[0].Name) : p;
        }
        catch { return p; }
    }

    public static bool IsAccessDenied(Exception e)
    {
        return e is UnauthorizedAccessException || (e is IOException && (e.HResult & 0xFFFF) == 5);
    }
}

class SetupForm : SimsForm
{
    readonly ComboBox cbDir;
    readonly SimsCheckBox chkShortcut, chkStart;
    readonly SimsButton btnInstall, btnUninstall, btnClose, btnBrowse;
    readonly TextBox txtLog;
    readonly Label lblState;
    readonly LanguageSwitch language;
    List<Func<string>> log = new List<Func<string>>();
    public static bool LanguageChosen; // with the switch, then the launcher should use it too

    public SetupForm(string dir, string autoAction, bool noShortcut)
    {
        Text = T.S("SimsWrap Setup – The Sims (2000) on Windows 10", "SimsWrap Setup – Die Sims (2000) unter Windows 10");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        try { Icon = SimsTheme.AppIcon; } catch { }

        var root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
        Controls.Add(root);
        var header = new SimsHeader("SimsWrap Setup", T.S("Setup for The Sims (2000) on Windows 10 – compatibility & widescreen fix", "Setup für Die Sims (2000) unter Windows 10 – Kompatibilitäts- & Breitbild-Fix"), 640);
        root.Controls.Add(header);
        language = new LanguageSwitch(header, LanguageChanged);
        root.Controls.Add(new Label
        {
            Text = T.S("Installs the DirectDraw wrapper, the settings launcher and the documentation into your game folder.\nNo game file is changed. Your own copy of the game is required.\nIn protected folders like \"Program Files\", UserData and Music become writable so the game can save.",
                       "Installiert den DirectDraw-Wrapper, das Einstellungsprogramm und die Anleitung in deinen Spielordner.\nEs wird keine Spieldatei verändert. Du brauchst eine eigene Kopie des Spiels.\nIn geschützten Ordnern wie „Programme“ werden UserData und Music zum Speichern freigegeben."),
            AutoSize = true, ForeColor = SimsTheme.TextDim, Margin = new Padding(3, 0, 3, 10)
        });

        root.Controls.Add(new Label { Text = T.S("Game folder (contains Sims.exe):", "Spielordner (enthält Sims.exe):"), AutoSize = true, Margin = new Padding(3, 4, 3, 2) });
        var dirRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        cbDir = new ComboBox { Width = 480, DropDownStyle = ComboBoxStyle.DropDown, Name = "cbDir" };
        foreach (var f in Installer.FindGameFolders()) cbDir.Items.Add(f);
        btnBrowse = new SimsButton { Text = T.S("Browse…", "Durchsuchen…"), Width = 140, Height = 32, Name = "btnBrowse", Margin = new Padding(6, 0, 0, 0) };
        btnBrowse.Click += (o, e) => Browse();
        dirRow.Controls.Add(cbDir);
        dirRow.Controls.Add(btnBrowse);
        root.Controls.Add(dirRow);
        lblState = new Label { AutoSize = true, Margin = new Padding(3, 4, 3, 6) };
        root.Controls.Add(lblState);

        chkShortcut = new SimsCheckBox { Text = T.S("Create a desktop shortcut to the launcher", "Verknüpfung zum Starter auf dem Desktop anlegen"), AutoSize = true, Checked = !noShortcut };
        chkStart = new SimsCheckBox { Text = T.S("Open the launcher after installing", "Starter nach der Installation öffnen"), AutoSize = true, Checked = false };
        root.Controls.Add(chkShortcut);
        root.Controls.Add(chkStart);

        txtLog = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 640, Height = 180, Margin = new Padding(3, 8, 3, 3), Name = "txtLog" };
        root.Controls.Add(txtLog);

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };
        btnInstall = new SimsButton { Text = T.S("Install", "Installieren"), Width = 150, Height = 36, Primary = true, Name = "btnInstall" };
        btnUninstall = new SimsButton { Text = T.S("Uninstall", "Deinstallieren"), Width = 150, Height = 36, Name = "btnUninstall" };
        btnClose = new SimsButton { Text = T.S("Close", "Schließen"), Width = 120, Height = 36 };
        btnInstall.Click += (o, e) => Run(false);
        btnUninstall.Click += (o, e) => Run(true);
        btnClose.Click += (o, e) => Close();
        buttons.Controls.AddRange(new Control[] { btnInstall, btnUninstall, btnClose });
        root.Controls.Add(buttons);
        AcceptButton = btnInstall;
        CancelButton = btnClose;

        root.Controls.Add(new Label
        {
            Text = T.S("the-sims-windows-10-compatibility-and-widescreen-fix · free software under the GNU AGPL v3 or later\nABSOLUTELY NO WARRANTY · Unofficial fan project, not affiliated with Electronic Arts or Maxis.",
                       "the-sims-windows-10-compatibility-and-widescreen-fix · freie Software unter der GNU AGPL v3 oder neuer\nOHNE JEDE GEWÄHRLEISTUNG · Inoffizielles Fan-Projekt, nicht mit Electronic Arts oder Maxis verbunden."),
            AutoSize = true, ForeColor = SimsTheme.TextDim, Font = SimsTheme.Font(7.5f), Margin = new Padding(3, 8, 3, 0)
        });

        SimsTheme.Apply(this);
        cbDir.TextChanged += (o, e) => UpdateState();
        if (!string.IsNullOrEmpty(dir)) cbDir.Text = dir;
        else if (cbDir.Items.Count > 0) cbDir.SelectedIndex = 0;
        UpdateState();
        if (!Payload.Complete())
        {
            btnInstall.Enabled = false;
            log.Add(() => T.S("This setup is incomplete (embedded files are missing). Please download it again.", "Dieses Setup ist unvollständig (eingebettete Dateien fehlen). Bitte neu herunterladen."));
            ShowLog();
        }
        if (autoAction != null) Shown += (o, e) => Run(autoAction == "uninstall");
    }

    string Dir() { return (cbDir.Text ?? "").Trim().Trim('"'); }

    void ShowLog()
    {
        txtLog.Text = string.Join(Environment.NewLine, log.Select(l => l()));
        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.ScrollToCaret(); // the result is in the last line
    }

    // The window opens again in the chosen language and keeps what was entered
    void LanguageChanged()
    {
        LanguageChosen = true;
        var next = new SetupForm(cbDir.Text, null, !chkShortcut.Checked) { log = log };
        next.chkStart.Checked = chkStart.Checked;
        next.ShowLog();
        ReplaceBy(next, next.language.Current);
    }

    void Browse()
    {
        using (var d = new FolderBrowserDialog { Description = T.S("Select the folder that contains Sims.exe", "Ordner auswählen, der die Sims.exe enthält"), ShowNewFolderButton = false })
        {
            if (Directory.Exists(Dir())) d.SelectedPath = Dir();
            if (d.ShowDialog(this) == DialogResult.OK) cbDir.Text = d.SelectedPath;
        }
    }

    void UpdateState()
    {
        string d = Dir();
        bool exists = d.Length > 0 && Directory.Exists(d);
        bool sims = exists && File.Exists(Path.Combine(d, "Sims.exe"));
        bool inst = exists && Installer.IsInstalled(d);
        var wrong = sims ? GameCheck.WrongFile(Path.Combine(d, "Sims.exe")) : null;
        bool safeDisc = sims && GameCheck.HasSafeDisc(Path.Combine(d, "Sims.exe"));
        if (d.Length == 0) { lblState.Text = T.S("Please choose the game folder.", "Bitte den Spielordner auswählen."); lblState.ForeColor = SimsTheme.TextDim; }
        else if (!exists) { lblState.Text = T.S("This folder does not exist.", "Diesen Ordner gibt es nicht."); lblState.ForeColor = SimsTheme.Bad; }
        else if (!sims) { lblState.Text = T.S("No Sims.exe in this folder – is it the right one?", "In diesem Ordner ist keine Sims.exe – ist es der richtige?"); lblState.ForeColor = SimsTheme.Warn; }
        else if (wrong != null) { lblState.Text = T.S("Attention: ", "Achtung: ") + wrong.What; lblState.ForeColor = SimsTheme.Warn; }
        else if (safeDisc) { lblState.Text = T.S("Game found, but this Sims.exe still has the SafeDisc copy protection and cannot start on Windows 10.", "Spiel gefunden, aber diese Sims.exe hat noch den Kopierschutz SafeDisc und startet unter Windows 10 nicht."); lblState.ForeColor = SimsTheme.Warn; }
        else if (inst) { lblState.Text = T.S("✔ Game found. SimsWrap is already installed – \"Install\" updates it.", "✔ Spiel gefunden. SimsWrap ist bereits installiert – „Installieren“ aktualisiert es."); lblState.ForeColor = SimsTheme.Good; }
        else { lblState.Text = T.S("✔ Game found.", "✔ Spiel gefunden."); lblState.ForeColor = SimsTheme.Good; }
        btnUninstall.Enabled = inst;
    }

    // A game that still runs from this folder locks the files. After a failed start it can be left over without a window.
    bool GameClosed(string d)
    {
        foreach (var p in Process.GetProcessesByName("Sims"))
            using (p)
                try
                {
                    bool here = true;
                    try { here = string.Equals(Path.GetFullPath(p.MainModule.FileName), Path.GetFullPath(Path.Combine(d, "Sims.exe")), StringComparison.OrdinalIgnoreCase); }
                    catch (Win32Exception) { } // not readable, for example started as administrator: assume it is this game
                    if (!here) continue;
                    if (p.MainWindowHandle != IntPtr.Zero)
                    {
                        SimsMsg.Show(this, T.S("The game is running. Please quit it first.", "Das Spiel läuft gerade. Bitte zuerst beenden."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return false;
                    }
                    if (SimsMsg.Show(this, T.S("A game process without a window is still running from an earlier start. End it now?", "Von einem früheren Start läuft noch ein Spielprozess ohne Fenster. Soll er jetzt beendet werden?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
                    p.Kill();
                    p.WaitForExit(3000);
                }
                catch (InvalidOperationException) { } // has ended in the meantime
                catch (Win32Exception e)
                {
                    SimsMsg.Show(this, T.S("The old game process could not be ended:\n", "Der alte Spielprozess konnte nicht beendet werden:\n") + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
        return true;
    }

    void Run(bool uninstall)
    {
        string d = Dir();
        if (d.Length == 0 || !Directory.Exists(d)) { SimsMsg.Show(this, T.S("Please choose an existing game folder.", "Bitte einen vorhandenen Spielordner auswählen."), Text); return; }
        if (!uninstall && !File.Exists(Path.Combine(d, "Sims.exe")) &&
            SimsMsg.Show(this, T.S("There is no Sims.exe in this folder. Install anyway?", "In diesem Ordner ist keine Sims.exe. Trotzdem installieren?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        if (!GameClosed(d)) return;
        var inst = new Installer();
        log = inst.Log;
        try
        {
            if (uninstall) inst.Uninstall(d); else inst.Install(d, chkShortcut.Checked);
            if (!uninstall && LanguageChosen) inst.PassLanguage(d);
            inst.W(() => "");
            inst.W(() => uninstall ? T.S("Uninstall complete.", "Deinstallation abgeschlossen.") : inst.Problems.Count > 0 ? T.S("Installation is not complete, see the warning.", "Die Installation ist nicht vollständig, siehe Warnung.") : T.S("Installation complete. Start the game with \"Die Sims Starter.exe\".", "Installation abgeschlossen. Das Spiel über „Die Sims Starter.exe“ starten."));
            ShowLog();
            UpdateState();
            var wrong = uninstall ? null : GameCheck.WrongFile(Path.Combine(d, "Sims.exe"));
            if (inst.Problems.Count > 0)
                SimsMsg.Show(this, T.S("These files were missing or locked right after copying:\n", "Diese Dateien waren direkt nach dem Kopieren verschwunden oder gesperrt:\n") + string.Join(", ", inst.Problems) + "\n\n" +
                    T.S("Probably a virus scanner removed them. The game cannot start without them. Please release the files there and run this setup again.", "Vermutlich hat ein Virenscanner sie entfernt. Ohne sie startet das Spiel nicht. Bitte die Dateien dort freigeben und das Setup noch einmal ausführen."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else if (wrong != null)
                SimsMsg.Show(this, T.S("SimsWrap is installed, but the game cannot start yet. ", "SimsWrap ist installiert, aber das Spiel kann noch nicht starten. ") + wrong.What + "\n\n" + wrong.Advice, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else if (!uninstall && GameCheck.HasSafeDisc(Path.Combine(d, "Sims.exe")))
                SimsMsg.Show(this, T.S("SimsWrap is installed, but this Sims.exe still has the SafeDisc copy protection. Windows 10 and 11 do not run it, so the game will not start yet.\n\nYou need a Sims.exe without SafeDisc, see SimsWrap_README.md, \"Installation\", step 1.",
                    "SimsWrap ist installiert, aber diese Sims.exe hat noch den Kopierschutz SafeDisc. Windows 10 und 11 führen ihn nicht aus, das Spiel startet deshalb noch nicht.\n\nNötig ist eine Sims.exe ohne SafeDisc, siehe SimsWrap_README.md, „Installation“, Schritt 1."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (!uninstall && chkStart.Checked) Process.Start(new ProcessStartInfo(Path.Combine(d, Payload.StarterFile)) { WorkingDirectory = d });
        }
        catch (Exception e)
        {
            inst.W(() => T.S("ERROR: ", "FEHLER: ") + e.Message);
            ShowLog();
            if (Installer.IsAccessDenied(e) && !GameRepair.IsElevated())
            {
                if (SimsMsg.Show(this, T.S("Writing to this folder needs administrator rights. Restart setup as administrator?", "Für diesen Ordner sind Administratorrechte nötig. Setup als Administrator neu starten?"),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    try
                    {
                        string args = "/dir \"" + d + "\" " + (uninstall ? "/uninstall" : "/install") + (chkShortcut.Checked ? "" : " /noshortcut") + (LanguageChosen ? " /language " + T.Code : "");
                        Process.Start(new ProcessStartInfo(Application.ExecutablePath, args) { Verb = "runas", UseShellExecute = true });
                        Close();
                    }
                    catch (Win32Exception) { }
                }
            }
        }
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        string dir = null, action = null, language = null; bool quiet = false, noShortcut = false, update = false;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].ToLowerInvariant();
            if ((a == "/dir" || a == "-dir") && i + 1 < args.Length) dir = args[++i];
            else if (a == "/install" || a == "-install") action = "install";
            else if (a == "/uninstall" || a == "-uninstall") action = "uninstall";
            else if (a == "/undo") action = "undo";
            else if (a == "/update") update = true;
            else if (a == "/quiet" || a == "-quiet") quiet = true;
            else if (a == "/noshortcut" || a == "-noshortcut") noShortcut = true;
            else if (a == "/language" && i + 1 < args.Length) language = args[++i].ToLowerInvariant();
        }
        bool languageGiven = language == "de" || language == "en";
        if (languageGiven) T.De = language == "de";
        if (quiet)
        {
            // Without window, e.g. for scripts: exit code 0 = ok
            if (dir == null || action == null) { Console.Error.WriteLine("usage: /dir <folder> /install|/uninstall|/undo [/quiet] [/noshortcut] [/update] [/language de|en]"); return 2; }
            var inst = new Installer();
            int code = 0;
            try
            {
                if (GameCheck.IsRunning(dir)) { code = 4; inst.W(() => "ERROR: the game is running"); }
                else if (action == "uninstall") inst.Uninstall(dir);
                else if (action == "undo") { Replaced.Restore(dir); inst.W(() => "Previous version restored"); }
                else
                {
                    inst.Install(dir, !noShortcut, update);
                    if (languageGiven) inst.PassLanguage(dir);
                    if (inst.Problems.Count > 0) { code = 3; if (update) Replaced.Restore(dir); }
                }
            }
            catch (Exception e) { code = 1; inst.W(() => "ERROR: " + e.Message); }
            try { File.WriteAllLines(Path.Combine(Path.GetTempPath(), "SimsWrapSetup.log"), inst.Log.Select(l => l()).ToArray()); } catch { } // the log must not change the result
            return code;
        }
        try { NativeDpi.SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        SimsTheme.FitScreen(600);
        SetupForm.LanguageChosen = languageGiven; // also after the restart as administrator
        if (!languageGiven)
        {
            // The same language as in the launcher that is already installed
            string game = dir ?? Installer.FindGameFolders().FirstOrDefault();
            if (game != null && Directory.Exists(game)) T.Load(GameCheck.Newest(game, "SimsWrap.ini"));
        }
        SimsForm.Run(new SetupForm(dir, action == "undo" ? null : action, noShortcut));
        return 0;
    }
}

static class NativeDpi
{
    [System.Runtime.InteropServices.DllImport("user32")] public static extern bool SetProcessDPIAware();
}

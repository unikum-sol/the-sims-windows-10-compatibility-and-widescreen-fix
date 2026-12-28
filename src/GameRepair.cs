// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Two things that keep the game from saving or from playing any sound, and how to put them right. Shared by the launcher and the setup.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Win32;

static class GameRepair
{
    // ---------------------------------------------------------------- Saving
    // The Sims keeps its savegames in the game folder, in UserData (some expansion packs add UserData2, UserData3 …). Normal users may
    // not write there if the game is installed under "Program Files". Windows can redirect old programs to the user profile, but this
    // does not work everywhere: without it, the game only reports that the house could not be saved.

    static string[] SaveFolders(string dir)
    {
        return Directory.Exists(dir) ? Directory.GetDirectories(dir, "UserData*").Where(d => Regex.IsMatch(Path.GetFileName(d), "^UserData[0-9]*$", RegexOptions.IgnoreCase)).ToArray() : new string[0];
    }

    static bool IsLink(FileSystemInfo e) { return (e.Attributes & FileAttributes.ReparsePoint) != 0; }

    // A folder and everything in it, without following links that lead elsewhere
    static IEnumerable<FileSystemInfo> Entries(DirectoryInfo folder)
    {
        yield return folder;
        if (IsLink(folder)) yield break;
        foreach (var e in folder.EnumerateFileSystemInfos())
        {
            var d = e as DirectoryInfo;
            if (d == null) yield return e;
            else foreach (var below in Entries(d)) yield return below;
        }
    }

    // May this process replace all savegames? The files are only opened, nothing is written.
    public static bool CanSave(string dir)
    {
        try { return SaveFolders(dir).All(f => Entries(new DirectoryInfo(f)).All(MayWrite)); }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return true; } // something is changing right now, for example files are being copied
    }

    static bool MayWrite(FileSystemInfo e)
    {
        const uint Delete = 0x10000, WriteAttributes = 0x100, WriteData = 2, AddFile = 2, AddFolder = 4, BackupSemantics = 0x02000000;
        bool folder = e is DirectoryInfo;
        // The mark "read-only", which files from a CD often have, is no obstacle: the game removes it by itself
        uint access = folder ? AddFile | AddFolder : (e.Attributes & FileAttributes.ReadOnly) != 0 ? Delete | WriteAttributes : Delete | WriteData;
        IntPtr h = CreateFileW(e.FullName, access, 7, IntPtr.Zero, 3, folder ? BackupSemantics : 0, IntPtr.Zero);
        if (h != new IntPtr(-1)) { CloseHandle(h); return true; }
        return Marshal.GetLastWin32Error() != 5; // ERROR_ACCESS_DENIED
    }

    // The same for the normal users of this PC, judged by the access rights: an administrator may always write
    public static bool UsersCanSave(string dir) { return SaveFolders(dir).All(f => Entries(new DirectoryInfo(f)).All(e => UsersMayWrite(e, true))); }

    // singleAccounts: it is enough if one account may write, for example in a folder that belongs to one user
    static bool UsersMayWrite(FileSystemInfo e, bool singleAccounts)
    {
        FileSystemRights everyone = 0;
        var accounts = new Dictionary<string, FileSystemRights>();
        foreach (FileSystemAccessRule r in GetSecurity(e).GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (r.AccessControlType != AccessControlType.Allow || (r.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue;
            string sid = r.IdentityReference.Value;
            // Everyone, signed-in users, authenticated users, group "Users"
            if (sid == "S-1-1-0" || sid == "S-1-5-4" || sid == "S-1-5-11" || sid == "S-1-5-32-545") everyone |= r.FileSystemRights;
            // Single accounts, for example the owner of a folder in the user profile, but not the built-in administrators
            else if (sid.StartsWith("S-1-5-21-", StringComparison.Ordinal) && !Regex.IsMatch(sid, "-(500|512|518|519)$")) { FileSystemRights had; accounts.TryGetValue(sid, out had); accounts[sid] = had | r.FileSystemRights; }
        }
        const FileSystemRights need = FileSystemRights.Modify;
        return (everyone & need) == need || singleAccounts && accounts.Values.Any(a => ((a | everyone) & need) == need);
    }

    static FileSystemSecurity GetSecurity(FileSystemInfo e)
    {
        var d = e as DirectoryInfo;
        return d != null ? (FileSystemSecurity)d.GetAccessControl(AccessControlSections.Access) : ((FileInfo)e).GetAccessControl(AccessControlSections.Access);
    }

    // Lets the normal users of this PC change the savegames and the music. Everything else in the game folder stays protected.
    // Needs administrator rights if the folder belongs to an administrator.
    public static void OpenForUsers(string dir)
    {
        string music = Path.Combine(dir, "Music");
        Directory.CreateDirectory(music);
        var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        foreach (string f in SaveFolders(dir).Concat(new[] { music }))
            // The folder comes first and passes the right on, so usually nothing is left to do for its contents
            foreach (var e in Entries(new DirectoryInfo(f)))
            {
                if (IsLink(e) || UsersMayWrite(e, false)) continue;
                var s = GetSecurity(e);
                var d = e as DirectoryInfo;
                s.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.Modify, d != null ? InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit : InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
                if (d != null) d.SetAccessControl((DirectorySecurity)s); else ((FileInfo)e).SetAccessControl((FileSecurity)s);
            }
    }

    public static bool IsElevated()
    {
        try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        catch { return false; }
    }

    // ---------------------------------------------------------------- Savegames that Windows has redirected
    // As long as the game folder was protected, Windows may have put the savegames into the "VirtualStore" of the user profile. The game
    // still gets these copies first after the folder has become writable, and saving then fails halfway: it deletes the copy, and the
    // original behind it blocks the name for the new file. So the copies have to take the place of the originals.

    public class Redirected
    {
        public string Backup;          // folder with everything that was replaced or put aside
        public bool OriginalsAreNewer; // then they stay, and the redirected files were only put aside
        public DateTime Original, Copy; // last saved
    }

    static string RedirectedDir(string dir)
    {
        string full = Path.GetFullPath(dir).TrimEnd('\\'), root = Path.GetPathRoot(full);
        if (!root.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase)) return null;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VirtualStore", full.Substring(root.Length).TrimStart('\\'));
    }

    const string BackupPrefix = "Spielstand_"; // the same in both languages: earlier setups recognise the backups by it and keep them
    public static bool IsBackup(string folder) { return Path.GetFileName(folder).StartsWith(BackupPrefix, StringComparison.OrdinalIgnoreCase); }

    // Only call this if the savegames are writable and the game is not running. Returns null if there is nothing to tell: nothing was
    // redirected, or Windows has made copies that never changed (it does so as soon as the game opens a file).
    // Nothing is deleted: replaced originals are copied to the backup before, the redirected files are moved there afterwards.
    public static Redirected TakeOverRedirected(string dir)
    {
        string store = RedirectedDir(dir);
        if (store == null) return null;
        var folders = SaveFolders(store).Where(f => Entries(new DirectoryInfo(f)).Any(e => e is FileInfo)).ToArray();
        if (folders.Length == 0) return null;
        var res = new Redirected { Backup = Path.Combine(GameCheck.UserDir(dir), BackupPrefix + DateTime.Now.ToString("yyyy-MM-dd_HHmmss")) };
        bool changed = false;
        foreach (string from in folders)
        {
            string name = Path.GetFileName(from), to = Path.Combine(dir, name);
            // The game writes the neighbourhood every time it saves. If the original is newer, the game has last run without
            // redirection, for example as administrator. Mixing both could damage the savegame, so one side counts as a whole.
            string a = Path.Combine(to, "Neighborhood.iff"), b = Path.Combine(from, "Neighborhood.iff");
            bool keep = File.Exists(a) && File.Exists(b) && File.GetLastWriteTimeUtc(a) > File.GetLastWriteTimeUtc(b);
            if (keep) { res.OriginalsAreNewer = true; res.Original = File.GetLastWriteTime(a); res.Copy = File.GetLastWriteTime(b); }
            else
                foreach (var e in Entries(new DirectoryInfo(from)).OfType<FileInfo>())
                {
                    string rel = e.FullName.Substring(from.Length + 1), target = Path.Combine(to, rel);
                    if (File.Exists(target))
                    {
                        if (SameContent(target, e.FullName)) continue;
                        CopyFile(target, Path.Combine(res.Backup, T.S("Game folder", "Spielordner"), name, rel));
                    }
                    changed = true;
                    CopyFile(e.FullName, target);
                    if (!SameContent(target, e.FullName)) throw new IOException(target);
                }
            string aside = Path.Combine(res.Backup, T.S("Redirected", "Umgeleitet"));
            Directory.CreateDirectory(aside);
            Directory.Move(from, Path.Combine(aside, name));
        }
        return changed || res.OriginalsAreNewer ? res : null;
    }

    static void CopyFile(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        if (File.Exists(to)) File.SetAttributes(to, FileAttributes.Normal);
        File.Copy(from, to, true);
        File.SetAttributes(to, FileAttributes.Normal);
    }

    static bool SameContent(string a, string b)
    {
        if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
        byte[] x = File.ReadAllBytes(a), y = File.ReadAllBytes(b);
        for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
        return true;
    }

    // ---------------------------------------------------------------- Sound
    // Sims.exe looks for Music\Sims.wve (the intro) in the place named in the registry, then on the drives C to Y, then in the game
    // folder. If it finds none, it switches off all sound, not only the music but also effects and voices. The original setup leaves the
    // music on the CD, so the game is silent without it. It always is after an installation over the network, because Sims.exe refuses
    // places like \\server\folder. An empty Sims.wve in the game folder is enough to make it play everything else.

    const string Intro = "sims.wve";

    static string Registered(string value)
    {
        try
        {
            using (var hk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
            using (var k = hk.OpenSubKey(@"SOFTWARE\Maxis\The Sims"))
            {
                string v = k == null ? null : k.GetValue(value) as string;
                if (v == null || (v = v.Trim()).Length == 0 || !Path.IsPathRooted(v)) return null;
                return Path.GetFullPath(v).Length > 0 ? v : null; // an unusable entry ends in an exception
            }
        }
        catch { return null; }
    }
    static bool IsNetwork(string path) { return path.StartsWith(@"\\", StringComparison.Ordinal); }

    // The first place outside the game folder where the game finds its music, in the same order as Sims.exe. This may take a while if
    // a network drive does not answer.
    static string MusicElsewhere(bool networkDrives)
    {
        string reg = Registered("SIMS_MUSIC");
        if (reg != null && !IsNetwork(reg) && HasIntro(Path.Combine(reg, "Music"))) return Path.Combine(reg, "Music");
        return DriveInfo.GetDrives().Where(d => d.Name[0] >= 'C' && d.Name[0] <= 'Y' && (networkDrives || d.DriveType != DriveType.Network))
            .Select(d => d.Name + "Music").FirstOrDefault(HasIntro);
    }

    // Does the game keep its sound switched on?
    public static bool SoundStaysOn(string dir) { return File.Exists(Path.Combine(dir, "Music", Intro)) || MusicElsewhere(true) != null; }

    public static bool AddEmptyIntro(string dir)
    {
        string f = Path.Combine(dir, "Music", Intro);
        try { Directory.CreateDirectory(Path.GetDirectoryName(f)); if (!File.Exists(f)) File.WriteAllBytes(f, new byte[0]); return true; }
        catch (Exception e) { if (e is UnauthorizedAccessException || e is IOException) return false; throw; }
    }
    public static bool RemoveEmptyIntro(string dir)
    {
        var f = new FileInfo(Path.Combine(dir, "Music", Intro));
        if (!f.Exists || f.Length != 0) return false;
        f.Delete();
        return true;
    }

    // Without these files there are no effects and voices either way
    public static bool HasSounds(string dir)
    {
        if (File.Exists(Path.Combine(dir, "SoundData", "SimsSound.hit"))) return true;
        string reg = Registered("SIMS_SOUND");
        return reg != null && File.Exists(Path.Combine(reg, "SimsSound.hit"));
    }

    public class Music
    {
        public string Place;  // where the game gets its music, null if it finds none
        public string Source; // music that the game cannot use in its place, but that can be copied
    }

    public static Music FindMusic(string dir, bool network)
    {
        string own = Path.Combine(dir, "Music"), reg = Registered("SIMS_MUSIC"), place = IsMusic(own) ? own : MusicElsewhere(network);
        return new Music { Place = place, Source = place == null && network && reg != null && IsNetwork(reg) ? MusicIn(reg) : null };
    }

    static bool HasIntro(string music) { var f = new FileInfo(Path.Combine(music, Intro)); return f.Exists && f.Length > 0; }

    // The music of the game, not just any folder with this name
    static bool IsMusic(string music)
    {
        try
        {
            if (HasIntro(music)) return true;
            return new[] { "Modes", "Stations" }.Select(s => Path.Combine(music, s)).Any(s => Directory.Exists(s) && Directory.EnumerateFiles(s, "*", SearchOption.AllDirectories).Any());
        }
        catch (Exception e) { if (e is UnauthorizedAccessException || e is IOException) return false; throw; }
    }

    // The music folder in a chosen place: the CD, a copy of it or the folder "Music" itself. Null if it is not there.
    public static string MusicIn(string chosen)
    {
        return new[] { Path.Combine(chosen, "Music"), chosen }.FirstOrDefault(IsMusic);
    }

    public static long MusicSize(string music) { return new DirectoryInfo(music).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); }

    // go(bytes so far): false cancels. Copies all or nothing, because a part of the music would look like all of it the next time.
    public static bool CopyMusic(string from, string dir, Func<long, bool> go)
    {
        var added = new List<string>();
        bool complete = false;
        try { return complete = CopyFiles(new DirectoryInfo(from).FullName.TrimEnd('\\'), Path.Combine(dir, "Music"), added, go); }
        finally
        {
            if (!complete)
            {
                foreach (string f in added) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                AddEmptyIntro(dir);
            }
        }
    }

    static bool CopyFiles(string from, string to, List<string> added, Func<long, bool> go)
    {
        long done = 0;
        var buf = new byte[1 << 20];
        foreach (var f in new DirectoryInfo(from).GetFiles("*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(to, f.FullName.Substring(from.Length + 1)), part = target + ".part";
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            added.Add(part);
            using (var r = f.OpenRead())
            using (var w = File.Create(part))
            {
                int n;
                while ((n = r.Read(buf, 0, buf.Length)) > 0) { w.Write(buf, 0, n); if (!go(done += n)) return false; }
            }
            var old = new FileInfo(target);
            if (!old.Exists || old.Length == 0) added.Add(target);
            if (old.Exists) { old.Attributes = FileAttributes.Normal; old.Delete(); }
            File.Move(part, target);
        }
        return true;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr template);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
}

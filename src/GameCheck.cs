// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Checks on the files in the game folder, shared by the launcher and the setup (read only)
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;

static class GameCheck
{
    // Is this ddraw.dll our own export stub? (it references the SimsWrap assembly)
    public static bool IsOurDdraw(string path)
    {
        try
        {
            if (new FileInfo(path).Length > 4 * 1024 * 1024) return false;
            return IndexOf(File.ReadAllBytes(path), "SimsWrap") >= 0;
        }
        catch { return false; }
    }

    // What a file named Sims.exe really is. The game is a 32-bit program, everything else cannot be the game.
    public enum ExeKind { Program32, Program64, Program16, SelfExtractor, Archive, Empty, Damaged, NoProgram }

    public class ExeInfo
    {
        public ExeKind Kind = ExeKind.NoProgram;
        public bool SafeDisc, ArchiveCut;
        public string EntrySection = "";
        public List<string> Sections = new List<string>();
    }

    // Looks for the CD copy protection SafeDisc, whose driver Windows 10 and 11 do not run:
    // - Version 1: Sims.exe is only a small loader with a section ".txt2" and the SafeDisc signature, the game itself is in Sims.icd.
    // - Version 2 and later: the program starts in a section "stxt...".
    // The signature alone proves nothing, it also stays behind in files that have no protection any more.
    public static ExeInfo Inspect(string exe)
    {
        var r = new ExeInfo();
        byte[] d = File.ReadAllBytes(exe);
        if (d.Length == 0) { r.Kind = ExeKind.Empty; return r; }
        if (d.Length < 2 || d[0] != (byte)'M' || d[1] != (byte)'Z')
        {
            foreach (string start in new[] { "PK\x03\x04", "Rar!", "7z\xBC\xAF", "MSCF" }) if (HasAt(d, 0, start)) r.Kind = ExeKind.Archive;
            r.ArchiveCut = ZipCut(d, HasAt(d, 0, "PK\x03\x04") ? 0 : -1);
            return r;
        }
        // Programs for Windows have a second header: "PE" since Windows 95, "NE" and others before. Programs for DOS have none,
        // their relocation table starts below 0x40. If neither fits, part of the file is missing.
        r.Kind = ExeKind.Damaged;
        if (d.Length < 0x40) return r;
        int pe = BitConverter.ToInt32(d, 0x3C);
        if (!HasAt(d, pe, "PE\0\0"))
        {
            if (HasAt(d, pe, "NE") || HasAt(d, pe, "LE") || HasAt(d, pe, "LX") || BitConverter.ToUInt16(d, 0x18) < 0x40)
            {
                int zip = IndexOf(d, "PK\x03\x04");
                r.Kind = zip >= 0 ? ExeKind.SelfExtractor : ExeKind.Program16;
                r.ArchiveCut = ZipCut(d, zip);
            }
            return r;
        }
        if (pe > d.Length - 0xF8) return r;
        int machine = BitConverter.ToUInt16(d, pe + 4);
        if (machine == 0x8664 || machine == 0xAA64) { r.Kind = ExeKind.Program64; return r; }
        bool complete = true;
        int count = BitConverter.ToUInt16(d, pe + 6), optional = BitConverter.ToUInt16(d, pe + 20);
        uint entry = BitConverter.ToUInt32(d, pe + 40);
        for (int i = 0; i < count; i++)
        {
            int o = pe + 24 + optional + 40 * i;
            if (o + 40 > d.Length) { complete = false; break; }
            string name = Encoding.ASCII.GetString(d, o, 8).TrimEnd('\0');
            uint vsize = BitConverter.ToUInt32(d, o + 8), va = BitConverter.ToUInt32(d, o + 12), raw = BitConverter.ToUInt32(d, o + 16), pos = BitConverter.ToUInt32(d, o + 20);
            r.Sections.Add(name);
            if (entry >= va && entry - va < Math.Max(vsize, raw)) r.EntrySection = name;
            // Windows rounds the position down to 512 bytes and refuses a file that ends before its sections do (error 193)
            if (raw != 0 && (long)(pos & ~511u) + raw > d.Length) complete = false;
        }
        if (complete) r.Kind = ExeKind.Program32;
        r.SafeDisc = r.EntrySection.StartsWith("stxt", StringComparison.Ordinal)
            || (r.Sections.Contains(".txt2") && IndexOf(d, "BoG_ *90.0&!!  Yy>") >= 0);
        return r;
    }

    public static bool HasSafeDisc(string exe)
    {
        try { return Inspect(exe).SafeDisc; } catch { return false; }
    }

    public class Wrong
    {
        public string En, De, EnDo, DeDo, Exe; public long Size;
        public string What { get { return T.S("This Sims.exe " + En, "Diese Sims.exe " + De) + "."; } }
        public string Advice { get { return T.S(EnDo + "\n\nWrong file (", DeDo + "\n\nFalsche Datei (") + Size.ToString("N0", T.Culture) + T.S(" bytes", " Bytes") + "):\n" + Exe; } }
    }

    // Why this file cannot be the game, or null if nothing speaks against it. Windows only says that the version of "%1" is not
    // compatible. A file that cannot be read is not judged here, Windows names the reason when it is started.
    public static Wrong WrongFile(string exe)
    {
        ExeInfo info; long size;
        try { info = Inspect(exe); size = new FileInfo(exe).Length; } catch { return null; }
        string en, de;
        switch (info.Kind)
        {
            case ExeKind.Program32: return null;
            case ExeKind.SelfExtractor: en = "is not the game but a self-extracting archive (an old 16-bit program)"; de = "ist nicht das Spiel, sondern ein selbstentpackendes Archiv (ein altes 16-Bit-Programm)"; break;
            case ExeKind.Archive: en = "is not the game but an archive (a packed file)"; de = "ist nicht das Spiel, sondern ein Archiv (eine gepackte Datei)"; break;
            case ExeKind.Program16: en = "is not the game but an old 16-bit program"; de = "ist nicht das Spiel, sondern ein altes 16-Bit-Programm"; break;
            case ExeKind.Program64: en = "is a 64-bit program, but The Sims from 2000 is a 32-bit program"; de = "ist ein 64-Bit-Programm, Die Sims von 2000 ist aber ein 32-Bit-Programm"; break;
            case ExeKind.Empty: en = "is empty"; de = "ist leer"; break;
            case ExeKind.Damaged: en = "is damaged or incomplete"; de = "ist beschädigt oder unvollständig"; break;
            default: en = "is not a program"; de = "ist kein Programm"; break;
        }
        string enDo = "Please copy the right Sims.exe into the game folder.", deDo = "Bitte die richtige Sims.exe in den Spielordner kopieren.";
        if (info.ArchiveCut)
        {
            enDo = "The archive itself is incomplete as well, nothing can be unpacked from it. " + enDo;
            deDo = "Auch das Archiv selbst ist unvollständig, daraus lässt sich nichts entpacken. " + deDo;
        }
        else if (info.Kind == ExeKind.SelfExtractor || info.Kind == ExeKind.Archive)
        {
            // Old self-extracting archives cannot unpack themselves on 64-bit Windows, so name another way
            enDo = "The archive was probably renamed instead of unpacked. Please open it with a program such as 7-Zip and copy the Sims.exe from it into the game folder.";
            deDo = "Vermutlich wurde das Archiv umbenannt statt entpackt. Bitte das Archiv mit einem Packprogramm wie 7-Zip öffnen und die Sims.exe daraus in den Spielordner kopieren.";
        }
        return new Wrong { En = en, De = de, EnDo = enDo, DeDo = deDo, Exe = exe, Size = size };
    }

    public static bool IsRunning(string dir)
    {
        foreach (var p in Process.GetProcessesByName("Sims"))
            using (p)
                try { if (string.Equals(Path.GetFullPath(p.MainModule.FileName), Path.GetFullPath(Path.Combine(dir, "Sims.exe")), StringComparison.OrdinalIgnoreCase)) return true; }
                catch (InvalidOperationException) { }     // has ended in the meantime
                catch (Win32Exception) { return true; }   // not readable, for example started as administrator: assume it is this game
        return false;
    }

    // If the game folder is write protected (for example under "Program Files"), settings, log and error report
    // go to the user profile, separately for each game folder.
    public static string UserDir(string gameDir)
    {
        uint h = 2166136261;
        foreach (char c in Path.GetFullPath(gameDir).TrimEnd('\\').ToLowerInvariant()) h = unchecked((h ^ c) * 16777619);
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SimsWrap", h.ToString("X8"));
    }

    // The settings that count: those in the game folder or, if they are newer, those in the user profile
    public static string Newest(string dir, string name)
    {
        string a = Path.Combine(dir, name), b = Path.Combine(UserDir(dir), name);
        return File.Exists(b) && (!File.Exists(a) || File.GetLastWriteTimeUtc(b) > File.GetLastWriteTimeUtc(a)) ? b : a;
    }

    public static bool CanWrite(string dir)
    {
        string f = Path.Combine(dir, "SimsWrap_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
        try { using (new FileStream(f, FileMode.CreateNew, FileAccess.Write, FileShare.None, 16, FileOptions.DeleteOnClose)) { } return true; }
        catch { return false; }
    }

    // Does the first file of the ZIP archive that starts at pos go beyond the end? Then the archive was cut off and cannot be unpacked.
    static bool ZipCut(byte[] d, int pos)
    {
        if (pos < 0) return false;
        if (pos + 30 > d.Length) return true;
        uint packed = BitConverter.ToUInt32(d, pos + 18);
        if ((d[pos + 6] & 8) != 0 || packed == 0xFFFFFFFF) return false; // the size is stored elsewhere
        return pos + 30L + BitConverter.ToUInt16(d, pos + 26) + BitConverter.ToUInt16(d, pos + 28) + packed > d.Length;
    }

    static bool HasAt(byte[] d, int pos, string text)
    {
        if (pos < 0 || pos > d.Length - text.Length) return false;
        for (int i = 0; i < text.Length; i++) if (d[pos + i] != text[i]) return false;
        return true;
    }

    static int IndexOf(byte[] d, string text)
    {
        byte[] pat = Encoding.ASCII.GetBytes(text);
        for (int i = 0; i <= d.Length - pat.Length; i++)
        {
            if (d[i] != pat[0]) continue;
            int k = 1; while (k < pat.Length && d[i + k] == pat[k]) k++;
            if (k == pat.Length) return i;
        }
        return -1;
    }
}

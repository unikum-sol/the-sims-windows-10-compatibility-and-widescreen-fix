// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Files that an update replaces are put aside first and not deleted: some of them are in use, because the launcher starts its own
// update, and they are the way back if the new version does not start. Shared by the launcher and the setup.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

static class Replaced
{
    public const string New = ".simswrap-new", Old = ".simswrap-old";
    static readonly string[] Files = { "ddraw.dll", "SimsWrap.dll", "Die Sims Starter.exe", "SimsWrap_README.md", "SimsWrap_LICENSE.txt" }; // as in Payload.Files

    // The files of one update get the same ending, so that the way back finds those that belong together
    public static string Ending() { return Old + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture); }

    static string[] Aside(string dir) { return Files.SelectMany(f => Directory.GetFiles(dir, f + Old + "*")).ToArray(); }

    static bool Delete(string file)
    {
        try { File.Delete(file); return true; }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }

    // Virus scanners hold a new file for a moment, so this keeps trying for five seconds
    public static void Move(string from, string to)
    {
        for (int n = 1; ; n++)
        {
            try { File.Move(from, to); return; }
            catch (Exception e) { if (n == 20 || !(e is UnauthorizedAccessException || e is IOException) || !File.Exists(from) || File.Exists(to)) throw; }
            Thread.Sleep(250);
        }
    }

    // Deletes what is no longer needed. What is still in use or protected stays until the next time.
    public static void Clean(string dir) { foreach (string f in Aside(dir)) Delete(f); }

    // Puts the files with this ending back, or those of the last update
    public static void Restore(string dir, string ending = null)
    {
        ending = ending ?? Aside(dir).Select(f => f.Substring(f.LastIndexOf(Old, StringComparison.Ordinal))).OrderBy(e => e, StringComparer.Ordinal).LastOrDefault();
        if (ending == null) throw new FileNotFoundException("Nothing to restore");
        Exception error = null;
        foreach (string f in Files.Select(n => Path.Combine(dir, n)).Where(n => File.Exists(n + ending)))
            try
            {
                if (File.Exists(f) && !Delete(f)) Move(f, f + Ending()); // in use
                Move(f + ending, f);
            }
            catch (Exception e) { error = e; } // bring back the other files first
        if (error != null) throw error;
    }
}

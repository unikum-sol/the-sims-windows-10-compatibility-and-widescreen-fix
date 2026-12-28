// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Looks on GitHub for a newer version of SimsWrap, downloads its setup and checks it. Only used by the launcher.
// Nothing is sent except the request itself. All methods wait for the network, so call them in the background.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

class Release
{
    const string Repo = "unikum-sol/the-sims-windows-10-compatibility-and-widescreen-fix", SetupFile = "SimsWrap-Setup.exe";
    public const string Page = "https://github.com/" + Repo + "/releases/latest"; // for the browser
#if UPDATETEST
    static readonly string Api = Environment.GetEnvironmentVariable("TEST_API"), Downloads = Environment.GetEnvironmentVariable("TEST_DOWNLOADS");
#else
    const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest", Downloads = "https://github.com/" + Repo + "/releases/download/";
#endif
    const int MaxAnswer = 4 << 20, MaxSetup = 100 << 20; // bytes

    public Version Version;
    public string Notes, Url, Sha256;
    public long Size;

    public static readonly Version Own = Short(Assembly.GetExecutingAssembly().GetName().Version);
    static Version Short(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
    public bool IsNewer { get { return Version > Own; } }

    // The latest release. Null if it does not contain a setup that can be checked. Drafts and pre-releases are never reported by GitHub.
    public static Release Latest()
    {
        string json;
        using (var r = Open(Api, "application/vnd.github+json"))
        using (var s = r.GetResponseStream())
        using (var all = new MemoryStream())
        {
            CopyTo(s, all, MaxAnswer, null);
            json = Encoding.UTF8.GetString(all.ToArray());
        }
        try { return Parse(json); }
        catch (ArgumentException) { return null; }         // no JSON, for example the sign-in page of a hotel network
        catch (InvalidOperationException) { return null; } // JSON of another kind
    }

    public static Release Parse(string json)
    {
        var d = new JavaScriptSerializer { MaxJsonLength = MaxAnswer }.Deserialize<Dictionary<string, object>>(json);
        var tag = Regex.Match(Text(d, "tag_name"), @"^v?([0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5})$");
        object list;
        if (!tag.Success || !d.TryGetValue("assets", out list) || !(list is ArrayList)) return null;
        foreach (object o in (ArrayList)list)
        {
            var a = o as Dictionary<string, object>;
            if (a == null || Text(a, "name") != SetupFile) continue;
            var hash = Regex.Match(Text(a, "digest"), "^sha256:([0-9a-f]{64})$", RegexOptions.IgnoreCase);
            long size;
            if (!hash.Success || Text(a, "state") != "uploaded" || !long.TryParse(Text(a, "size"), out size) || size <= 0 || size > MaxSetup) return null;
            // The address is put together here and not taken from the answer: it always leads to a release of this project
            return new Release { Version = new Version(tag.Groups[1].Value), Notes = Text(d, "body"), Url = Downloads + tag.Value + "/" + SetupFile, Sha256 = hash.Groups[1].Value.ToLowerInvariant(), Size = size };
        }
        return null;
    }
    static string Text(Dictionary<string, object> d, string key) { object v; return d != null && d.TryGetValue(key, out v) && v != null ? v.ToString() : ""; }

    static HttpWebResponse Open(string url, string accept)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; // older programs like this one offer less by default, which GitHub refuses
        var q = (HttpWebRequest)WebRequest.Create(url);
        q.UserAgent = "SimsWrap/" + Own; // GitHub refuses requests without a name
        q.Accept = accept;
        q.Timeout = q.ReadWriteTimeout = 15000;
        return (HttpWebResponse)q.GetResponse();
    }

    // go(bytes so far): false cancels
    static bool CopyTo(Stream from, Stream to, long max, Func<long, bool> go)
    {
        var buf = new byte[1 << 16];
        long done = 0;
        int n;
        while ((n = from.Read(buf, 0, buf.Length)) > 0)
        {
            if ((done += n) > max) throw new InvalidDataException("too long");
            to.Write(buf, 0, n);
            if (go != null && !go(done)) return false;
        }
        return true;
    }

    // Downloads the setup into this folder and checks it. Returns the open file, so that nobody can change it before it is started.
    // Null if go cancelled. An InvalidDataException means that this is not the setup it should be.
    public FileStream Download(string folder, Func<long, bool> go)
    {
        string file = Path.Combine(folder, SetupFile);
        using (var r = Open(Url, "application/octet-stream"))
        using (var s = r.GetResponseStream())
        using (var w = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            if (!CopyTo(s, w, Size, go)) return null;
        var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (f.Length != Size) throw new InvalidDataException("size");
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant() != Sha256) throw new InvalidDataException("SHA-256");
            // An older setup in a newer release would be offered again after every update
            var v = FileVersionInfo.GetVersionInfo(file);
            if (v.ProductName != Repo.Substring(Repo.IndexOf('/') + 1) || new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart) != Version) throw new InvalidDataException("version");
            return f;
        }
        catch { f.Dispose(); throw; }
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// Testprogramm: benutzt DirectDraw wie Die Sims (exklusives Vollbild, 16 Bit, Flip-Kette)
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int F1(IntPtr a);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int F2(IntPtr a, IntPtr b);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int F3(IntPtr a, IntPtr b, IntPtr c);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int F4(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int F5(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int F6(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e, IntPtr f);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumCb(IntPtr desc, IntPtr ctx);

class TestForm : Form
{
    public int MouseX = -1, MouseY = -1, Clicks;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x200 || m.Msg == 0x201)
        {
            int v = m.LParam.ToInt32();
            MouseX = (short)(v & 0xFFFF); MouseY = (short)(v >> 16);
            if (m.Msg == 0x201) { Clicks++; Program.Log("Klick bei " + MouseX + "," + MouseY); }
        }
        if (m.Msg == 0x100 && m.WParam.ToInt32() == 0x1B) Program.Quit = true; // ESC
        base.WndProc(ref m);
    }
}

static class Program
{
    [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr LoadLibraryA(string n);
    [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr m, string n);
    [DllImport("gdi32", CharSet = CharSet.Ansi)] static extern bool TextOutA(IntPtr dc, int x, int y, string s, int n);
    [DllImport("gdi32")] static extern int SetBkColor(IntPtr dc, int c);
    [DllImport("gdi32")] static extern int SetTextColor(IntPtr dc, int c);
    [DllImport("user32")] static extern bool GetCursorPos(out Point p);

    static StreamWriter log;
    public static bool Quit;
    public static void Log(string s) { log.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff ") + s); log.Flush(); }

    static IntPtr M(IntPtr o, int i) { return Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * 4); }
    static T D<T>(IntPtr o, int i) where T : class { Delegate d = Marshal.GetDelegateForFunctionPointer(M(o, i), typeof(T)); if (!(d is T)) d = Delegate.CreateDelegate(typeof(T), d, "Invoke"); return d as T; }
    static IntPtr Guid(string g) { IntPtr p = Marshal.AllocHGlobal(16); Marshal.Copy(new Guid(g).ToByteArray(), 0, p, 16); return p; }

    [STAThread]
    static void Main(string[] args)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        log = new StreamWriter(Path.Combine(dir, "DDTest.log"), false);
        int seconds = args.Length > 0 ? int.Parse(args[0]) : 8;
        int W = args.Length > 1 ? int.Parse(args[1]) : 1024, H = args.Length > 2 ? int.Parse(args[2]) : 768;
        try { Run(dir, seconds, W, H); }
        catch (Exception e) { Log("FEHLER: " + e); }
        log.Close();
    }

    static void Check(string what, int hr) { Log(what + " -> 0x" + hr.ToString("X8")); if (hr != 0) throw new Exception(what + " fehlgeschlagen"); }

    static bool args3d;
    static void Run(string dir, int seconds, int W, int H)
    {
        args3d = Environment.GetCommandLineArgs().Length > 4;
        var form = new TestForm { Text = "DDTest", FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), Size = new Size(W, H), BackColor = Color.Black };
        form.Show();
        Application.DoEvents();

        IntPtr dll = LoadLibraryA(Path.Combine(dir, "ddraw.dll"));
        Log("ddraw.dll geladen: 0x" + dll.ToString("X"));
        var create = Marshal.GetDelegateForFunctionPointer(GetProcAddress(dll, "DirectDrawCreate"), typeof(F3)) as F3;
        IntPtr pp = Marshal.AllocHGlobal(4);
        Check("DirectDrawCreate", create(IntPtr.Zero, pp, IntPtr.Zero));
        IntPtr dd1 = Marshal.ReadIntPtr(pp);
        Check("QI IDirectDraw2", D<F3>(dd1, 0)(dd1, Guid("B3A6F3E0-2B43-11CF-A2DE-00AA00B93356"), pp));
        IntPtr dd = Marshal.ReadIntPtr(pp);

        // Modi aufzaehlen
        int modes = 0; var sb = new StringBuilder();
        EnumCb cb = (d, c) => { modes++; sb.Append(Marshal.ReadInt32(d, 12) + "x" + Marshal.ReadInt32(d, 8) + "x" + Marshal.ReadInt32(d, 72 + 12) + " "); return 1; };
        Check("EnumDisplayModes", D<F5>(dd, 8)(dd, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, Marshal.GetFunctionPointerForDelegate(cb)));
        Log("  Modi (" + modes + "): " + sb);

        Check("SetCooperativeLevel EXCLUSIVE|FULLSCREEN", D<F3>(dd, 20)(dd, form.Handle, new IntPtr(0x10 | 0x01)));
        Check("SetDisplayMode " + W + "x" + H + "x16", D<F6>(dd, 21)(dd, new IntPtr(W), new IntPtr(H), new IntPtr(16), IntPtr.Zero, IntPtr.Zero));

        IntPtr desc = Marshal.AllocHGlobal(124);
        for (int i = 0; i < 124; i += 4) Marshal.WriteInt32(desc, i, 0);
        Marshal.WriteInt32(desc, 0, 108);
        Check("GetDisplayMode", D<F2>(dd, 12)(dd, desc));
        Log("  Modus: " + Marshal.ReadInt32(desc, 12) + "x" + Marshal.ReadInt32(desc, 8) + "x" + Marshal.ReadInt32(desc, 72 + 12) + " R=" + Marshal.ReadInt32(desc, 72 + 16).ToString("X"));

        for (int i = 0; i < 124; i += 4) Marshal.WriteInt32(desc, i, 0);
        Marshal.WriteInt32(desc, 0, 108);
        Marshal.WriteInt32(desc, 4, 1 | 0x20);           // CAPS | BACKBUFFERCOUNT
        Marshal.WriteInt32(desc, 20, 1);
        Marshal.WriteInt32(desc, 104, 0x200 | 0x10 | 0x8 | (args3d ? 0x2000 : 0)); // PRIMARY | FLIP | COMPLEX (| 3DDEVICE)
        Check("CreateSurface Primary+Flip", D<F4>(dd, 6)(dd, desc, pp, IntPtr.Zero));
        IntPtr front = Marshal.ReadIntPtr(pp);

        IntPtr caps = Marshal.AllocHGlobal(16); Marshal.WriteInt32(caps, 0, 4); // BACKBUFFER
        Check("GetAttachedSurface", D<F3>(front, 12)(front, caps, pp));
        IntPtr back = Marshal.ReadIntPtr(pp);
        Check("Back GetCaps", D<F2>(back, 14)(back, caps));
        Log("  Back caps=0x" + Marshal.ReadInt32(caps).ToString("X"));
        Check("Front GetCaps", D<F2>(front, 14)(front, caps));
        Log("  Front caps=0x" + Marshal.ReadInt32(caps).ToString("X"));

        Check("QI Back -> Surface4", D<F3>(back, 0)(back, Guid("0B2B8630-AD35-11D0-8EA6-00609797EA5B"), pp));
        IntPtr back4 = Marshal.ReadIntPtr(pp);

        // Ein normales Offscreen-Surface ohne Pixelformat (Spiel macht das fuer Sprites)
        for (int i = 0; i < 124; i += 4) Marshal.WriteInt32(desc, i, 0);
        Marshal.WriteInt32(desc, 0, 108); Marshal.WriteInt32(desc, 4, 1 | 2 | 4);
        Marshal.WriteInt32(desc, 8, 64); Marshal.WriteInt32(desc, 12, 64); Marshal.WriteInt32(desc, 104, 0x40);
        Check("CreateSurface Offscreen 64x64", D<F4>(dd, 6)(dd, desc, pp, IntPtr.Zero));
        IntPtr sprite = Marshal.ReadIntPtr(pp);
        for (int i = 0; i < 124; i += 4) Marshal.WriteInt32(desc, i, 0);
        Marshal.WriteInt32(desc, 0, 108);
        Check("Sprite Lock", D<F5>(sprite, 25)(sprite, IntPtr.Zero, desc, new IntPtr(1), IntPtr.Zero));
        int sbpp = Marshal.ReadInt32(desc, 72 + 12), spitch = Marshal.ReadInt32(desc, 16);
        IntPtr sbits = Marshal.ReadIntPtr(desc, 36);
        Log("  Sprite bpp=" + sbpp + " pitch=" + spitch);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                Marshal.WriteInt16(sbits, y * spitch + x * 2, (short)(((x / 8 + y / 8) & 1) == 0 ? 0xFFE0 : 0x001F));
        D<F2>(sprite, 32)(sprite, IntPtr.Zero);

        var lockFn = D<F5>(back4, 25); var unlockFn = D<F2>(back4, 32);
        var getDC = D<F2>(back, 17); var relDC = D<F2>(back, 26);
        var flip = D<F3>(front, 11); var bltFast = D<F6>(back, 7);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int frame = 0;
        IntPtr dcp = Marshal.AllocHGlobal(4);
        while (!Quit && sw.ElapsedMilliseconds < seconds * 1000)
        {
            Application.DoEvents();
            for (int i = 0; i < 124; i += 4) Marshal.WriteInt32(desc, i, 0);
            Marshal.WriteInt32(desc, 0, 124);
            int hr = lockFn(back4, IntPtr.Zero, desc, new IntPtr(1), IntPtr.Zero);
            if (hr != 0) { Log("Lock back4 0x" + hr.ToString("X8")); break; }
            int pitch = Marshal.ReadInt32(desc, 16);
            IntPtr bits = Marshal.ReadIntPtr(desc, 36);
            short[] row = new short[W];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int r = (x * 31 / W), g = (y * 63 / H), b = (frame / 2) & 31;
                    short c = (short)((r << 11) | (g << 5) | b);
                    if (x == 0 || y == 0 || x == W - 1 || y == H - 1 || x % 128 == 0 || y % 128 == 0) c = -1;
                    if (form.MouseX >= 0 && (Math.Abs(x - form.MouseX) < 2 && Math.Abs(y - form.MouseY) < 20 || Math.Abs(y - form.MouseY) < 2 && Math.Abs(x - form.MouseX) < 20)) c = unchecked((short)0xF800);
                    row[x] = c;
                }
                Marshal.Copy(row, 0, new IntPtr(bits.ToInt32() + y * pitch), W);
            }
            unlockFn(back4, IntPtr.Zero);
            bltFast(back, new IntPtr(W - 100), new IntPtr(36), sprite, IntPtr.Zero, IntPtr.Zero);
            if (getDC(back, dcp) == 0)
            {
                IntPtr dc = Marshal.ReadIntPtr(dcp);
                SetBkColor(dc, 0); SetTextColor(dc, 0xFFFFFF);
                string s = "DDTest " + W + "x" + H + "  Frame " + frame + "  Maus (Spiel-Koordinaten): " + form.MouseX + "," + form.MouseY + "  Klicks: " + form.Clicks;
                TextOutA(dc, 10, 10, s, s.Length);
                relDC(back, dc);
            }
            hr = flip(front, IntPtr.Zero, new IntPtr(1));
            if (hr != 0) { Log("Flip 0x" + hr.ToString("X8")); break; }
            frame++;
        }
        Log("Frames: " + frame + " in " + sw.ElapsedMilliseconds + " ms  (" + (frame * 1000.0 / Math.Max(1, sw.ElapsedMilliseconds)).ToString("F1") + " fps)");
        Log("Letzte Maus (Spiel-Koordinaten): " + form.MouseX + "," + form.MouseY + "  Klicks: " + form.Clicks);
        D<F1>(sprite, 2)(sprite);
        D<F1>(back4, 2)(back4);
        D<F1>(back, 2)(back);
        Log("Front Release -> " + D<F1>(front, 2)(front));
        D<F1>(dd, 2)(dd);
        D<F1>(dd1, 2)(dd1);
        Log("Ende OK");
    }
}

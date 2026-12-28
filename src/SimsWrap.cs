// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// SimsWrap - selbstgebauter DirectDraw-Wrapper fuer Die Sims (2000)
// Das Spiel glaubt, es laeuft exklusiv im Vollbild (800x600 / 1024x768, 16 Bit).
// In Wirklichkeit laeuft es in einem randlosen Vollbild- oder normalen Fenster;
// das Bild wird auf die echte Aufloesung skaliert, Mauskoordinaten werden umgerechnet.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")] // bleibt 1.0.0.0, ddraw.il bindet an diese Version
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]

namespace SimsWrap
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int D0();
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int D1(IntPtr a);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int D2(IntPtr a, IntPtr b);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int D3(IntPtr a, IntPtr b, IntPtr c);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int D4(IntPtr a, IntPtr b, IntPtr c, IntPtr d);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int D5(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int D6(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e, IntPtr f);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int D7(IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e, IntPtr f, IntPtr g);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate IntPtr WndProcD(IntPtr h, uint m, IntPtr w, IntPtr l);

    static class Cfg
    {
        public static bool Enabled = true;
        public static bool Fullscreen = true;
        public static string Monitor = "";
        public static int OutputW = 0, OutputH = 0, OutputHz = 0;
        public static int WindowW = 0, WindowH = 0;
        public static string Scaling = "aspect";   // aspect | stretch | integer
        public static bool Smooth = true;
        public static int MaxFps = 60;
        public static bool Log = true;

        public static void Load(string path)
        {
            if (!File.Exists(path)) return;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                string v = line.Substring(eq + 1).Trim();
                int n; int.TryParse(v, out n);
                switch (k)
                {
                    case "enabled": Enabled = n != 0; break;
                    case "mode": Fullscreen = !v.Equals("window", StringComparison.OrdinalIgnoreCase); break;
                    case "monitor": Monitor = v; break;
                    case "outputwidth": OutputW = n; break;
                    case "outputheight": OutputH = n; break;
                    case "outputrefresh": OutputHz = n; break;
                    case "windowwidth": WindowW = n; break;
                    case "windowheight": WindowH = n; break;
                    case "scaling": Scaling = v.ToLowerInvariant(); break;
                    case "filter": Smooth = !v.Equals("sharp", StringComparison.OrdinalIgnoreCase); break;
                    case "maxfps": MaxFps = n; break;
                    case "log": Log = n != 0; break;
                }
            }
        }
    }

    static class L
    {
        static StreamWriter w;
        static readonly object lk = new object();
        static Dictionary<string, int> counts = new Dictionary<string, int>();
        public static void Open(string path)
        {
            if (!Cfg.Log) return;
            // Spielordner schreibgeschuetzt: in den Temp-Ordner ausweichen, damit ein Fehler Spuren hinterlaesst
            foreach (string p in new[] { path, Path.Combine(Path.GetTempPath(), "SimsWrap.log") })
                try { w = new StreamWriter(p, false, Encoding.UTF8); w.AutoFlush = true; return; } catch { }
        }
        public static void W(string s)
        {
            if (w == null) return;
            lock (lk) { try { w.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " [" + Thread.CurrentThread.ManagedThreadId + "] " + s); } catch { } }
        }
        // Nur die ersten n Aufrufe einer Art protokollieren
        public static void Lim(string key, int n, string s)
        {
            if (w == null) return;
            lock (lk)
            {
                int c; counts.TryGetValue(key, out c); c++; counts[key] = c;
                if (c <= n) W(s + (c == n ? "  (weitere werden nicht mehr protokolliert)" : ""));
            }
        }
    }

    static class N
    {
        [DllImport("kernel32", CharSet = CharSet.Ansi)] public static extern IntPtr LoadLibraryA(string n);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] public static extern IntPtr GetProcAddress(IntPtr m, string n);
        [DllImport("kernel32")] public static extern IntPtr GetModuleHandleA(IntPtr n);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] public static extern uint GetSystemDirectoryA(StringBuilder b, uint n);
        [DllImport("kernel32")] public static extern bool VirtualProtect(IntPtr a, UIntPtr s, uint p, out uint o);
        [DllImport("kernel32", EntryPoint = "CreateFileA")] public static extern IntPtr CreateFileA(IntPtr name, uint acc, uint share, IntPtr sa, uint disp, uint fl, IntPtr tmpl);
        [DllImport("kernel32", EntryPoint = "CreateFileA", CharSet = CharSet.Ansi)] public static extern IntPtr CreateFileAStr(string name, uint acc, uint share, IntPtr sa, uint disp, uint fl, IntPtr tmpl);
        [DllImport("user32")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32")] public static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32")] public static extern bool ScreenToClient(IntPtr h, ref POINT p);
        [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32")] public static extern bool PostMessageA(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
        [DllImport("user32")] public static extern int GetWindowLongA(IntPtr h, int i);
        [DllImport("user32")] public static extern int SetWindowLongA(IntPtr h, int i, int v);
        [DllImport("user32", EntryPoint = "SetWindowLongA")] public static extern IntPtr SetWindowLongPtrA(IntPtr h, int i, IntPtr v);
        [DllImport("user32")] public static extern IntPtr CallWindowProcA(IntPtr p, IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32")] public static extern bool AdjustWindowRectEx(ref RECT r, int style, bool menu, int ex);
        [DllImport("user32")] public static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr fn);
        [DllImport("user32")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonEnumProc cb, IntPtr d);
        [DllImport("user32", CharSet = CharSet.Ansi)] public static extern bool GetMonitorInfoA(IntPtr m, ref MONITORINFOEX mi);
        [DllImport("user32", CharSet = CharSet.Ansi)] public static extern int ChangeDisplaySettingsExA(string dev, ref DEVMODE dm, IntPtr h, uint f, IntPtr p);
        [DllImport("user32", CharSet = CharSet.Ansi)] public static extern bool EnumDisplaySettingsA(string dev, int n, ref DEVMODE dm);
        [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32")] public static extern bool InvalidateRect(IntPtr h, IntPtr r, bool erase);
        [DllImport("gdi32")] public static extern int SetStretchBltMode(IntPtr dc, int m);
        [DllImport("gdi32")] public static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr p);
        [DllImport("gdi32")] public static extern int StretchDIBits(IntPtr dc, int xd, int yd, int wd, int hd, int xs, int ys, int ws, int hs, IntPtr bits, IntPtr bmi, uint usage, uint rop);
        [DllImport("gdi32")] public static extern bool PatBlt(IntPtr dc, int x, int y, int w, int h, uint rop);
        [DllImport("dwmapi")] public static extern int DwmFlush();
        [DllImport("winmm")] public static extern uint timeBeginPeriod(uint p);
        [DllImport("user32")] public static extern bool SetProcessDPIAware();
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int MessageBoxW(IntPtr h, string text, string caption, uint type);

        public delegate bool MonEnumProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr d);
    }

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct MONITORINFOEX
    {
        public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields;
        public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    // Eine "logische" Oberflaeche (Front- oder Backbuffer) mit ihren Interface-Zeigern je Version
    class LSurf
    {
        public int Role;            // 1 = Front (Primary), 2 = Back
        public bool Chain;          // Front hat Backbuffer
        public LSurf Back;
        public Dictionary<int, IntPtr> Ifaces = new Dictionary<int, IntPtr>();
    }

    public static class Wrapper
    {
        // ---------- DirectDraw-Konstanten ----------
        const int DDSD_CAPS = 1, DDSD_HEIGHT = 2, DDSD_WIDTH = 4, DDSD_PITCH = 8, DDSD_BACKBUFFERCOUNT = 0x20, DDSD_REFRESHRATE = 0x40000, DDSD_PIXELFORMAT = 0x1000;
        const int DDSCAPS_BACKBUFFER = 4, DDSCAPS_COMPLEX = 8, DDSCAPS_FLIP = 0x10, DDSCAPS_FRONTBUFFER = 0x20, DDSCAPS_OFFSCREENPLAIN = 0x40,
                  DDSCAPS_PRIMARYSURFACE = 0x200, DDSCAPS_SYSTEMMEMORY = 0x800, DDSCAPS_TEXTURE = 0x1000, DDSCAPS_3DDEVICE = 0x2000,
                  DDSCAPS_VIDEOMEMORY = 0x4000, DDSCAPS_VISIBLE = 0x8000, DDSCAPS_ZBUFFER = 0x20000, DDSCAPS_LOCALVIDMEM = 0x10000000, DDSCAPS_NONLOCALVIDMEM = 0x8000000;
        const int DDPF_RGB = 0x40;
        const int DDSCL_EXCLUSIVE = 0x10, DDSCL_NORMAL = 8, DDSCL_FULLSCREEN = 1;
        const int DDLOCK_WAIT = 1, DDLOCK_READONLY = 0x10, DDLOCK_NOSYSLOCK = 0x800;
        const int DDBLT_WAIT = 0x1000000;
        const int DD_OK = 0;
        const int OFF_CAPS = 104, OFF_PF = 72;

        static readonly Guid IID_DD1 = new Guid("6C14DB80-A733-11CE-A521-0020AF0BE560");
        static readonly Guid IID_DD2 = new Guid("B3A6F3E0-2B43-11CF-A2DE-00AA00B93356");
        static readonly Guid IID_DD4 = new Guid("9C59509A-39BD-11D1-8C4A-00C04FD930C5");
        static readonly Guid IID_DD7 = new Guid("15E65EC0-3B9C-11D2-B92F-00609797EA5B");
        static readonly Guid IID_S1 = new Guid("6C14DB81-A733-11CE-A521-0020AF0BE560");
        static readonly Guid IID_S2 = new Guid("57805885-6EEC-11CF-9441-A82303C10E27");
        static readonly Guid IID_S3 = new Guid("DA044E00-69B2-11D0-A1D5-00AA00B8DFBB");
        static readonly Guid IID_S4 = new Guid("0B2B8630-AD35-11D0-8EA6-00609797EA5B");
        static readonly Guid IID_S7 = new Guid("06675A80-3B9B-11D2-B92F-00609797EA5B");

        // ---------- Zustand ----------
        static readonly object Lk = new object();
        static bool inited;
        static volatile bool initDone;
        static string wrapDir = "."; // erst true, wenn Init() vollstaendig durchgelaufen ist
        static IntPtr realDll;
        static IntPtr pCreate, pCreateEx, pEnumA, pEnumW, pEnumExA, pEnumExW, pCreateClipper, pCanUnload, pGetClassObject;

        static IntPtr hwnd;
        static bool emu;            // Vollbild-Emulation aktiv
        static bool modeSet;
        static int vw = 800, vh = 600, vbpp = 16;
        static LSurf front;
        static bool dirty;
        static Stopwatch clock = Stopwatch.StartNew();
        static long lastPresentTicks, lastFlipTicks;
        static bool displayChanged;
        static long presentTicksSum, presentCount;
        static RECT monRect, workRect;
        static string monDevice;

        static Dictionary<IntPtr, KeyValuePair<LSurf, int>> surfMap = new Dictionary<IntPtr, KeyValuePair<LSurf, int>>();
        static Dictionary<long, IntPtr> origs = new Dictionary<long, IntPtr>();         // (vtbl,index) -> Original
        static HashSet<IntPtr> patchedVtbls = new HashSet<IntPtr>();
        static Dictionary<IntPtr, Delegate> callCache = new Dictionary<IntPtr, Delegate>();
        static List<Delegate> keepAlive = new List<Delegate>();

        static IntPtr origWndProc;
        static WndProcD wndProcDelegate;
        static IntPtr wndProcPtr;
        static IntPtr lockDesc = Marshal.AllocHGlobal(256);
        static IntPtr bmi = Marshal.AllocHGlobal(64);

        // ======================================================================
        // Initialisierung
        // ======================================================================
        // Ein Fehler hier wuerde Sims.exe ohne jede Meldung beenden, deshalb abfangen und anzeigen
        // Sprache des Starters, ohne ihn die von Windows
        static string Text(string en, string de) { return (Environment.GetEnvironmentVariable("SIMSWRAP_LANGUAGE") ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "de" ? de : en; }
        static void Init()
        {
            if (initDone) return;
            try { InitCore(); }
            catch (Exception e)
            {
                L.W("SimsWrap konnte nicht gestartet werden: " + e);
                N.MessageBoxW(IntPtr.Zero, Text("SimsWrap could not be started:\n", "SimsWrap konnte nicht gestartet werden:\n") + e.Message, "SimsWrap", 0x10010 /*ICONERROR | SETFOREGROUND*/);
                Environment.Exit(1);
            }
        }
        static void InitCore()
        {
            lock (Lk)
            {
                if (inited) return;
                inited = true;
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                try
                {
                    string mine = typeof(Wrapper).Assembly.Location;
                    if (!string.IsNullOrEmpty(mine)) dir = Path.GetDirectoryName(mine);
                }
                catch { }
                wrapDir = dir;
                // Eine Desktop-Verknuepfung des Starters startet mit ihrem eigenen Profil (SIMSWRAP_INI)
                string ini = Environment.GetEnvironmentVariable("SIMSWRAP_INI");
                if (string.IsNullOrEmpty(ini) || !File.Exists(ini)) ini = Path.Combine(dir, "SimsWrap.ini");
                string cfgError = null;
                try { Cfg.Load(ini); } catch (Exception e) { cfgError = e.Message; } // z. B. von einem anderen Programm gesperrt
                string log = Environment.GetEnvironmentVariable("SIMSWRAP_LOG"); // vom Starter, wenn der Spielordner schreibgeschuetzt ist
                L.Open(string.IsNullOrEmpty(log) ? Path.Combine(dir, "SimsWrap.log") : log);
                L.W("SimsWrap 1.2.0 geladen. Befehlszeile: " + Environment.CommandLine);
                if (cfgError != null) L.W("Einstellungen nicht lesbar, Voreinstellungen gelten: " + cfgError);
                L.W("Einstellungen aus " + ini);
                L.W(string.Format("Config: Enabled={0} Vollbild={1} Monitor='{2}' Ausgabe={3}x{4}@{5} Fenster={6}x{7} Skalierung={8} Weich={9} MaxFps={10}",
                    Cfg.Enabled, Cfg.Fullscreen, Cfg.Monitor, Cfg.OutputW, Cfg.OutputH, Cfg.OutputHz, Cfg.WindowW, Cfg.WindowH, Cfg.Scaling, Cfg.Smooth, Cfg.MaxFps));
                string gres = Environment.GetEnvironmentVariable("SIMSWRAP_GAMERES"), snote = Environment.GetEnvironmentVariable("SIMSWRAP_STARTERNOTE");
                if (gres != null) L.W("Starter: Breitbild " + gres + " eingetragen");
                if (snote != null) L.W("Starter: " + snote);

                var sb = new StringBuilder(260);
                N.GetSystemDirectoryA(sb, 260);
                string sys = Path.Combine(sb.ToString(), "ddraw.dll");
                realDll = N.LoadLibraryA(sys);
                if (realDll == IntPtr.Zero) throw new Exception(Text("DirectDraw of Windows is missing (", "DirectDraw von Windows fehlt (") + sys + ").");
                L.W("Echte ddraw.dll: " + sys + " -> 0x" + realDll.ToString("X"));
                pCreate = N.GetProcAddress(realDll, "DirectDrawCreate");
                pCreateEx = N.GetProcAddress(realDll, "DirectDrawCreateEx");
                pEnumA = N.GetProcAddress(realDll, "DirectDrawEnumerateA");
                pEnumW = N.GetProcAddress(realDll, "DirectDrawEnumerateW");
                pEnumExA = N.GetProcAddress(realDll, "DirectDrawEnumerateExA");
                pEnumExW = N.GetProcAddress(realDll, "DirectDrawEnumerateExW");
                pCreateClipper = N.GetProcAddress(realDll, "DirectDrawCreateClipper");
                pCanUnload = N.GetProcAddress(realDll, "DllCanUnloadNow");
                pGetClassObject = N.GetProcAddress(realDll, "DllGetClassObject");
                // Interne Exporte, die D3DIM.DLL/D3DIM700.DLL aus "DDRAW.dll" importieren
                fAcquire = Fwd<D0>("AcquireDDThreadLock"); fRelease = Fwd<D0>("ReleaseDDThreadLock");
                fIntLock = Fwd<D2>("DDInternalLock"); fIntUnlock = Fwd<D1>("DDInternalUnlock");
                fParse = Fwd<D2>("D3DParseUnknownCommand"); fComplete = Fwd<D1>("CompleteCreateSysmemSurface");
                N.timeBeginPeriod(1);
                try { N.SetProcessDPIAware(); } catch { }
                InstallCrashLogger();
                try
                {
                    var mods = new StringBuilder();
                    foreach (ProcessModule m in Process.GetCurrentProcess().Modules) mods.Append(Path.GetFileName(m.FileName)).Append(" ");
                    L.W("Geladene Module: " + mods);
                    L.W("__COMPAT_LAYER=" + Environment.GetEnvironmentVariable("__COMPAT_LAYER"));
                }
                catch { }
                if (Cfg.Enabled) InstallIatHooks();
                initDone = true;
            }
        }

        // ======================================================================
        // Exporte (werden von ddraw.dll-Stubs aufgerufen)
        // ======================================================================
        static string GuidArg(IntPtr g)
        {
            if (g == IntPtr.Zero) return "NULL (Hauptadapter)";
            if (g.ToInt32() > 0 && g.ToInt32() < 0x10000) return "Sonderwert " + g.ToInt32();
            try { return ReadGuid(g).ToString(); } catch { return "?"; }
        }
        // Echte Adapter-GUIDs (nicht NULL, nicht DDCREATE_EMULATIONONLY/HARDWAREONLY) durch den Hauptadapter ersetzen
        static IntPtr FixGuid(IntPtr g)
        {
            if (!Cfg.Enabled || g == IntPtr.Zero || (g.ToInt32() > 0 && g.ToInt32() < 0x10000)) return g;
            L.W("  -> Adapter-GUID ersetzt durch Hauptadapter");
            return IntPtr.Zero;
        }
        public static int DirectDrawCreate(IntPtr guid, IntPtr ppDD, IntPtr outer)
        {
            Init();
            L.W("DirectDrawCreate guid=" + GuidArg(guid) + " ppDD=0x" + ppDD.ToString("X"));
            int hr = Call3(pCreate, FixGuid(guid), ppDD, outer);
            L.W("DirectDrawCreate -> 0x" + hr.ToString("X8") + " obj=0x" + (hr == 0 ? Marshal.ReadIntPtr(ppDD).ToString("X") : "-"));
            if (hr == 0 && Cfg.Enabled) { SafeHookDD(Marshal.ReadIntPtr(ppDD), 1); Reapply("DirectDrawCreate"); }
            return hr;
        }
        public static int DirectDrawCreateEx(IntPtr guid, IntPtr ppDD, IntPtr iid, IntPtr outer)
        {
            Init();
            L.W("DirectDrawCreateEx guid=" + GuidArg(guid));
            int hr = Call4(pCreateEx, FixGuid(guid), ppDD, iid, outer);
            L.W("DirectDrawCreateEx -> 0x" + hr.ToString("X8"));
            if (hr == 0 && Cfg.Enabled) { SafeHookDD(Marshal.ReadIntPtr(ppDD), 7); Reapply("DirectDrawCreateEx"); }
            return hr;
        }

        // DirectDrawEnumerate: nur den Hauptadapter (GUID NULL) an das Spiel weitergeben
        static IntPtr enumGameCb, enumGameCtx;
        static D4 enumCbA = EnumCbA;
        static D5 enumCbExA = EnumCbExA;
        static int EnumCbA(IntPtr g, IntPtr desc, IntPtr name, IntPtr ctx)
        {
            string d = Marshal.PtrToStringAnsi(desc) + " / " + Marshal.PtrToStringAnsi(name);
            if (g != IntPtr.Zero && Cfg.Enabled) { L.W("  Adapter verborgen: " + GuidArg(g) + " " + d); return 1; }
            L.W("  Adapter gemeldet: " + GuidArg(g) + " " + d);
            return Fn<D4>(enumGameCb)(g, desc, name, enumGameCtx);
        }
        static int EnumCbExA(IntPtr g, IntPtr desc, IntPtr name, IntPtr ctx, IntPtr mon)
        {
            string d = Marshal.PtrToStringAnsi(desc) + " / " + Marshal.PtrToStringAnsi(name);
            if (g != IntPtr.Zero && Cfg.Enabled) { L.W("  Adapter verborgen: " + GuidArg(g) + " " + d); return 1; }
            L.W("  Adapter gemeldet: " + GuidArg(g) + " " + d);
            return Fn<D5>(enumGameCb)(g, desc, name, enumGameCtx, mon);
        }
        public static int DirectDrawEnumerateA(IntPtr cb, IntPtr ctx)
        {
            Init(); L.W("DirectDrawEnumerateA");
            enumGameCb = cb; enumGameCtx = ctx;
            return Call2(pEnumA, Marshal.GetFunctionPointerForDelegate(enumCbA), ctx);
        }
        public static int DirectDrawEnumerateW(IntPtr cb, IntPtr ctx) { Init(); L.W("DirectDrawEnumerateW"); return Call2(pEnumW, cb, ctx); }
        public static int DirectDrawEnumerateExA(IntPtr cb, IntPtr ctx, IntPtr fl)
        {
            Init(); L.W("DirectDrawEnumerateExA flags=0x" + fl.ToInt32().ToString("X"));
            enumGameCb = cb; enumGameCtx = ctx;
            return Call3(pEnumExA, Marshal.GetFunctionPointerForDelegate(enumCbExA), ctx, fl);
        }
        public static int DirectDrawEnumerateExW(IntPtr cb, IntPtr ctx, IntPtr fl) { Init(); L.W("DirectDrawEnumerateExW"); return Call3(pEnumExW, cb, ctx, fl); }
        public static int DirectDrawCreateClipper(IntPtr fl, IntPtr pp, IntPtr outer) { Init(); return Call3(pCreateClipper, fl, pp, outer); }
        public static int DllCanUnloadNow() { return 1; }
        // ---- Weiterleitungen fuer Direct3D (D3DIM importiert diese aus ddraw.dll) ----
        static D0 fAcquire, fRelease; static D2 fIntLock, fParse; static D1 fIntUnlock, fComplete;
        static T Fwd<T>(string name) where T : class
        {
            IntPtr p = N.GetProcAddress(realDll, name);
            if (p == IntPtr.Zero) { L.W("Export fehlt in System-ddraw: " + name); return null; }
            return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }
        public static int AcquireDDThreadLock() { Init(); L.Lim("fw_acq", 1, "D3D: AcquireDDThreadLock (weitergeleitet)"); return fAcquire != null ? fAcquire() : 0; }
        public static int ReleaseDDThreadLock() { Init(); return fRelease != null ? fRelease() : 0; }
        public static int DDInternalLock(IntPtr a, IntPtr b) { Init(); L.Lim("fw_lock", 1, "D3D: DDInternalLock (weitergeleitet)"); return fIntLock != null ? fIntLock(a, b) : unchecked((int)0x80004005); }
        public static int DDInternalUnlock(IntPtr a) { Init(); return fIntUnlock != null ? fIntUnlock(a) : unchecked((int)0x80004005); }
        public static int D3DParseUnknownCommand(IntPtr a, IntPtr b) { Init(); return fParse != null ? fParse(a, b) : unchecked((int)0x80004005); }
        public static int CompleteCreateSysmemSurface(IntPtr a) { Init(); return fComplete != null ? fComplete(a) : unchecked((int)0x80004005); }

        public static int DllGetClassObject(IntPtr clsid, IntPtr iid, IntPtr ppv) { Init(); return Call3(pGetClassObject, clsid, iid, ppv); }

        // ======================================================================
        // Hilfen: Aufruf von Funktionszeigern, VTable-Patching
        // ======================================================================
        static T Fn<T>(IntPtr p) where T : class
        {
            lock (callCache)
            {
                Delegate d;
                if (!callCache.TryGetValue(p, out d) || !(d is T))
                {
                    d = Marshal.GetDelegateForFunctionPointer(p, typeof(T));
                    // Zeiger auf einen .NET-Delegate liefert dessen Originaltyp zurueck -> umbinden
                    if (!(d is T)) d = Delegate.CreateDelegate(typeof(T), d, "Invoke");
                    callCache[p] = d;
                }
                return d as T;
            }
        }
        static int Call1(IntPtr f, IntPtr a) { return Fn<D1>(f)(a); }
        static int Call2(IntPtr f, IntPtr a, IntPtr b) { return Fn<D2>(f)(a, b); }
        static int Call3(IntPtr f, IntPtr a, IntPtr b, IntPtr c) { return Fn<D3>(f)(a, b, c); }
        static int Call4(IntPtr f, IntPtr a, IntPtr b, IntPtr c, IntPtr d) { return Fn<D4>(f)(a, b, c, d); }
        static int Call5(IntPtr f, IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e) { return Fn<D5>(f)(a, b, c, d, e); }
        static int Call6(IntPtr f, IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e, IntPtr g) { return Fn<D6>(f)(a, b, c, d, e, g); }

        static IntPtr Vtbl(IntPtr obj) { return Marshal.ReadIntPtr(obj); }
        static IntPtr Orig(IntPtr obj, int idx)
        {
            IntPtr vt = Vtbl(obj);
            IntPtr o;
            lock (origs) { if (origs.TryGetValue(((long)(uint)vt.ToInt32() << 8) | (uint)idx, out o)) return o; }
            return Marshal.ReadIntPtr(vt, idx * 4); // nicht gepatcht
        }
        static void Patch(IntPtr vt, int idx, Delegate hook)
        {
            long key = ((long)(uint)vt.ToInt32() << 8) | (uint)idx;
            lock (origs)
            {
                if (origs.ContainsKey(key)) return;
                IntPtr slot = new IntPtr(vt.ToInt32() + idx * 4);
                origs[key] = Marshal.ReadIntPtr(slot);
                keepAlive.Add(hook);
                IntPtr hp = Marshal.GetFunctionPointerForDelegate(hook);
                hookPtrs[key] = hp;
                ourPtrs.Add(hp);
                WriteSlot(slot, hp);
            }
        }
        static Dictionary<long, IntPtr> hookPtrs = new Dictionary<long, IntPtr>();
        static HashSet<IntPtr> ourPtrs = new HashSet<IntPtr>();
        static void WriteSlot(IntPtr slot, IntPtr v)
        {
            uint old;
            N.VirtualProtect(slot, new UIntPtr(4), 0x04, out old);
            Marshal.WriteIntPtr(slot, v);
            N.VirtualProtect(slot, new UIntPtr(4), old, out old);
        }
        // ddraw (bzw. die Windows-Kompatibilitaets-Shims) schreibt seine VTables bei
        // jedem neu erzeugten Objekt teilweise zurueck -> eigene Hooks erneut eintragen.
        static void Reapply(string why)
        {
            int n = 0;
            lock (origs)
            {
                foreach (var kv in hookPtrs)
                {
                    IntPtr slot = new IntPtr((int)(kv.Key >> 8) + (int)(kv.Key & 0xFF) * 4);
                    IntPtr cur = Marshal.ReadIntPtr(slot);
                    if (cur == kv.Value) continue;
                    if (!ourPtrs.Contains(cur)) origs[kv.Key] = cur;
                    WriteSlot(slot, kv.Value);
                    n++;
                }
            }
            if (n > 0) L.Lim("reapply", 30, "Hooks erneuert nach " + why + ": " + n + " Eintraege");
        }
        static int AddRef(IntPtr obj) { return Call1(Marshal.ReadIntPtr(Vtbl(obj), 4), obj); }
        static int RawRelease(IntPtr obj) { return Call1(Orig(obj, 2), obj); }

        static int DDVer(Guid g)
        {
            if (g == IID_DD1) return 1; if (g == IID_DD2) return 2; if (g == IID_DD4) return 4; if (g == IID_DD7) return 7; return 0;
        }
        static int SVer(Guid g)
        {
            if (g == IID_S1) return 1; if (g == IID_S2) return 2; if (g == IID_S3) return 3; if (g == IID_S4) return 4; if (g == IID_S7) return 7; return 0;
        }
        static Guid SIID(int v)
        {
            switch (v) { case 1: return IID_S1; case 2: return IID_S2; case 3: return IID_S3; case 4: return IID_S4; default: return IID_S7; }
        }
        static Guid ReadGuid(IntPtr p) { byte[] b = new byte[16]; Marshal.Copy(p, b, 0, 16); return new Guid(b); }

        // ======================================================================
        // IDirectDraw-Hooks
        // ======================================================================
        static D3 ddQI = DD_QueryInterface;
        static D4 ddCreateSurface = DD_CreateSurface;
        static D5 ddEnumModes = DD_EnumDisplayModes;
        static D1 ddFlipToGDI = DD_FlipToGDISurface;
        static D2 ddGetDisplayMode = DD_GetDisplayMode;
        static D1 ddRestoreMode = DD_RestoreDisplayMode;
        static D3 ddSetCoop = DD_SetCooperativeLevel;
        static D4 ddSetMode1 = DD_SetDisplayMode1;
        static D6 ddSetMode2 = DD_SetDisplayMode2;
        static D3 ddWaitVB = DD_WaitForVerticalBlank;

        // Version des DD-Interfaces je VTable merken
        static Dictionary<IntPtr, int> ddVtblVer = new Dictionary<IntPtr, int>();

        static void SafeHookDD(IntPtr dd, int ver)
        {
            try { HookDD(dd, ver); } catch (Exception e) { L.W("HookDD Fehler: " + e); }
        }
        static void HookDD(IntPtr dd, int ver)
        {
            IntPtr vt = Vtbl(dd);
            lock (ddVtblVer) { if (ddVtblVer.ContainsKey(vt)) return; ddVtblVer[vt] = ver; }
            L.W("Hooke IDirectDraw" + (ver == 1 ? "" : ver.ToString()) + " VTable 0x" + vt.ToString("X"));
            Patch(vt, 0, ddQI);
            Patch(vt, 6, ddCreateSurface);
            Patch(vt, 8, ddEnumModes);
            Patch(vt, 10, ddFlipToGDI);
            Patch(vt, 12, ddGetDisplayMode);
            Patch(vt, 19, ddRestoreMode);
            Patch(vt, 20, ddSetCoop);
            Patch(vt, 21, ver == 1 ? (Delegate)ddSetMode1 : ddSetMode2);
            Patch(vt, 22, ddWaitVB);
            // Alle uebrigen Methoden nur protokollieren (Diagnose)
            string p = "DD" + ver + "::";
            LogHook(vt, 2, 1, p + "Release");
            LogHook(vt, 3, 1, p + "Compact");
            LogHook(vt, 4, 4, p + "CreateClipper");
            LogHook(vt, 5, 5, p + "CreatePalette");
            LogHook(vt, 7, 3, p + "DuplicateSurface");
            LogHook(vt, 9, 5, p + "EnumSurfaces");
            LogHook(vt, 11, 3, p + "GetCaps");
            LogHook(vt, 13, 3, p + "GetFourCCCodes");
            LogHook(vt, 14, 2, p + "GetGDISurface");
            LogHook(vt, 15, 2, p + "GetMonitorFrequency");
            LogHook(vt, 16, 2, p + "GetScanLine");
            LogHook(vt, 17, 2, p + "GetVerticalBlankStatus");
            LogHook(vt, 18, 2, p + "Initialize");
            if (ver >= 2) LogHook(vt, 23, 4, p + "GetAvailableVidMem");
            if (ver >= 4)
            {
                LogHook(vt, 24, 3, p + "GetSurfaceFromDC");
                LogHook(vt, 25, 1, p + "RestoreAllSurfaces");
                LogHook(vt, 26, 1, p + "TestCooperativeLevel");
                LogHook(vt, 27, 3, p + "GetDeviceIdentifier");
            }
        }

        static void LogHook(IntPtr vt, int idx, int arity, string name)
        {
            Delegate d;
            switch (arity)
            {
                case 1: d = new D1(a => { int r = Call1(Orig(a, idx), a); L.Lim(name, 15, name + " -> 0x" + r.ToString("X8")); return r; }); break;
                case 2: d = new D2((a, b) => { int r = Call2(Orig(a, idx), a, b); L.Lim(name, 15, name + " -> 0x" + r.ToString("X8")); return r; }); break;
                case 3: d = new D3((a, b, c) => { int r = Call3(Orig(a, idx), a, b, c); L.Lim(name, 15, name + "(0x" + b.ToString("X") + ") -> 0x" + r.ToString("X8") + CapsInfo(name, b, c, r)); return r; }); break;
                case 4: d = new D4((a, b, c, e) => { int r = Call4(Orig(a, idx), a, b, c, e); L.Lim(name, 15, name + "(0x" + b.ToString("X") + ") -> 0x" + r.ToString("X8") + VidMemInfo(name, b, c, e, r)); return r; }); break;
                default: d = new D5((a, b, c, e, f) => { int r = Call5(Orig(a, idx), a, b, c, e, f); L.Lim(name, 15, name + "(0x" + b.ToString("X") + ") -> 0x" + r.ToString("X8")); return r; }); break;
            }
            Patch(vt, idx, d);
        }
        // Alte Spiele rechnen Grafikspeicher mit int32: > 2 GB wird negativ -> auf 512 MB begrenzen
        const uint VidMemLimit = 0x20000000;
        static uint ClampMem(IntPtr p, int off)
        {
            uint v = (uint)Marshal.ReadInt32(p, off);
            if (v > VidMemLimit) Marshal.WriteInt32(p, off, (int)VidMemLimit);
            return v;
        }
        static string CapsInfo(string name, IntPtr hw, IntPtr hel, int r)
        {
            if (r != 0 || !name.EndsWith("GetCaps")) return "";
            try
            {
                string s = "";
                if (hw != IntPtr.Zero)
                {
                    int size = Marshal.ReadInt32(hw);
                    uint tot = ClampMem(hw, 60), fr = ClampMem(hw, 64);
                    s = string.Format("  HW: size={0} dwCaps=0x{1:X} dwCaps2=0x{2:X} VidMemTotal={3}MB Frei={4}MB", size, Marshal.ReadInt32(hw, 4), Marshal.ReadInt32(hw, 8), tot >> 20, fr >> 20);
                    if (size >= 136) s += string.Format(" ddsCaps=0x{0:X}", Marshal.ReadInt32(hw, 132));
                }
                if (hel != IntPtr.Zero) { ClampMem(hel, 60); ClampMem(hel, 64); }
                return s;
            }
            catch { return ""; }
        }
        static string VidMemInfo(string name, IntPtr caps, IntPtr total, IntPtr free, int r)
        {
            if (r != 0 || !name.EndsWith("GetAvailableVidMem")) return "";
            try
            {
                uint t = total != IntPtr.Zero ? ClampMem(total, 0) : 0, f = free != IntPtr.Zero ? ClampMem(free, 0) : 0;
                return string.Format("  caps=0x{0:X} gesamt={1}MB frei={2}MB (auf max. 512MB begrenzt)", Marshal.ReadInt32(caps), t >> 20, f >> 20);
            }
            catch { return ""; }
        }
        static int DDVerOf(IntPtr dd)
        {
            int v; lock (ddVtblVer) { if (ddVtblVer.TryGetValue(Vtbl(dd), out v)) return v; } return 1;
        }

        static int DD_QueryInterface(IntPtr self, IntPtr riid, IntPtr ppv)
        {
            int hr = Call3(Orig(self, 0), self, riid, ppv);
            try
            {
                Guid g = ReadGuid(riid);
                L.Lim("ddqi", 20, "IDirectDraw::QueryInterface " + g + " -> 0x" + hr.ToString("X8"));
                if (hr == 0) { int v = DDVer(g); if (v > 0) HookDD(Marshal.ReadIntPtr(ppv), v); Reapply("DD-QueryInterface"); }
            }
            catch (Exception e) { L.W("DD_QI: " + e); }
            return hr;
        }

        static int DD_SetCooperativeLevel(IntPtr self, IntPtr h, IntPtr flagsP)
        {
            int flags = flagsP.ToInt32();
            L.W("SetCooperativeLevel hwnd=0x" + h.ToString("X") + " flags=0x" + flags.ToString("X"));
            try
            {
                if (Cfg.Enabled && (flags & DDSCL_EXCLUSIVE) != 0 && h != IntPtr.Zero)
                {
                    if (hwnd != h)
                    {
                        hwnd = h;
                        Subclass(h);
                    }
                    emu = true;
                    ApplyWindow();
                    int keep = flags & 0x400 /*MULTITHREADED*/ | flags & 0x8000 /*FPUSETUP*/ | flags & 0x1000 /*FPUPRESERVE*/;
                    int hr = Call3(Orig(self, 20), self, h, new IntPtr(DDSCL_NORMAL | keep));
                    L.W("  -> emuliert als DDSCL_NORMAL, hr=0x" + hr.ToString("X8"));
                    return hr;
                }
            }
            catch (Exception e) { L.W("SetCoop: " + e); }
            return Call3(Orig(self, 20), self, h, flagsP);
        }

        static int DD_SetDisplayMode1(IntPtr self, IntPtr w, IntPtr h, IntPtr bpp)
        {
            if (!emu) L.W(string.Format("SetDisplayMode {0}x{1}x{2} OHNE exklusiven Modus -> durchgereicht", w, h, bpp));
            if (emu) { SetVirtualMode(w.ToInt32(), h.ToInt32(), bpp.ToInt32()); return DD_OK; }
            return Call4(Orig(self, 21), self, w, h, bpp);
        }
        static int DD_SetDisplayMode2(IntPtr self, IntPtr w, IntPtr h, IntPtr bpp, IntPtr rate, IntPtr fl)
        {
            if (!emu) L.W(string.Format("SetDisplayMode2 {0}x{1}x{2} OHNE exklusiven Modus -> durchgereicht", w, h, bpp));
            if (emu) { SetVirtualMode(w.ToInt32(), h.ToInt32(), bpp.ToInt32()); return DD_OK; }
            return Call6(Orig(self, 21), self, w, h, bpp, rate, fl);
        }
        static void SetVirtualMode(int w, int h, int bpp)
        {
            L.W(string.Format("SetDisplayMode {0}x{1}x{2} -> virtuell", w, h, bpp));
            vw = w; vh = h; vbpp = bpp; modeSet = true;
            try { ApplyWindow(); } catch (Exception e) { L.W("ApplyWindow: " + e); }
        }

        static int DD_RestoreDisplayMode(IntPtr self)
        {
            L.W("RestoreDisplayMode" + (emu ? " (ignoriert)" : ""));
            if (emu) return DD_OK;
            return Call1(Orig(self, 19), self);
        }
        static int DD_FlipToGDISurface(IntPtr self)
        {
            if (emu) return DD_OK;
            return Call1(Orig(self, 10), self);
        }
        static int DD_WaitForVerticalBlank(IntPtr self, IntPtr fl, IntPtr ev)
        {
            if (emu) { try { N.DwmFlush(); } catch { Thread.Sleep(1); } return DD_OK; }
            return Call3(Orig(self, 22), self, fl, ev);
        }

        static void WritePixelFormat(IntPtr pf, int bpp)
        {
            for (int i = 0; i < 32; i += 4) Marshal.WriteInt32(pf, i, 0);
            Marshal.WriteInt32(pf, 0, 32);
            Marshal.WriteInt32(pf, 4, DDPF_RGB);
            Marshal.WriteInt32(pf, 12, bpp);
            if (bpp == 16) { Marshal.WriteInt32(pf, 16, 0xF800); Marshal.WriteInt32(pf, 20, 0x07E0); Marshal.WriteInt32(pf, 24, 0x001F); }
            else { Marshal.WriteInt32(pf, 16, 0xFF0000); Marshal.WriteInt32(pf, 20, 0x00FF00); Marshal.WriteInt32(pf, 24, 0x0000FF); }
        }
        static void FillModeDesc(IntPtr d, int size, int w, int h, int bpp)
        {
            for (int i = 0; i < size; i += 4) Marshal.WriteInt32(d, i, 0);
            Marshal.WriteInt32(d, 0, size);
            Marshal.WriteInt32(d, 4, DDSD_WIDTH | DDSD_HEIGHT | DDSD_PITCH | DDSD_PIXELFORMAT | DDSD_REFRESHRATE);
            Marshal.WriteInt32(d, 8, h);
            Marshal.WriteInt32(d, 12, w);
            Marshal.WriteInt32(d, 16, w * bpp / 8);
            Marshal.WriteInt32(d, 24, 60);
            WritePixelFormat(new IntPtr(d.ToInt32() + OFF_PF), bpp);
        }

        static int DD_GetDisplayMode(IntPtr self, IntPtr desc)
        {
            if (emu && modeSet && desc != IntPtr.Zero)
            {
                int size = Marshal.ReadInt32(desc);
                if (size != 108 && size != 124) size = DDVerOf(self) >= 4 ? 124 : 108;
                FillModeDesc(desc, size, vw, vh, vbpp);
                L.Lim("gdm", 10, string.Format("GetDisplayMode -> virtuell {0}x{1}x{2}", vw, vh, vbpp));
                return DD_OK;
            }
            int hr = Call2(Orig(self, 12), self, desc);
            if (hr == 0) L.Lim("gdm", 10, string.Format("GetDisplayMode -> echt {0}x{1}x{2}", Marshal.ReadInt32(desc, 12), Marshal.ReadInt32(desc, 8), Marshal.ReadInt32(desc, OFF_PF + 12)));
            else L.Lim("gdm", 10, "GetDisplayMode -> 0x" + hr.ToString("X8"));
            return hr;
        }

        static readonly int[][] FakeModes = { new[] { 640, 480 }, new[] { 800, 600 }, new[] { 1024, 768 } };

        // Breitbild-Aufloesung vom Starter. Das Spiel sucht sie in der Modusliste; fehlt sie dort (weil der Monitor
        // sie nicht kennt, etwa 21:9 oder 1366x768), stuerzt es beim Laden ab. Deshalb wird sie immer mit gemeldet.
        static int[] StarterGameRes()
        {
            string g = Environment.GetEnvironmentVariable("SIMSWRAP_GAMERES");
            int x, w, h;
            if (g != null && (x = g.IndexOf('x')) > 0 && int.TryParse(g.Substring(0, x), out w) && int.TryParse(g.Substring(x + 1), out h)
                && w >= 640 && h >= 480 && w <= 8192 && h <= 8192) return new[] { w, h };
            return null;
        }
        static int DD_EnumDisplayModes(IntPtr self, IntPtr flags, IntPtr filter, IntPtr ctx, IntPtr cb)
        {
            if (!Cfg.Enabled) return Call5(Orig(self, 8), self, flags, filter, ctx, cb);
            try
            {
                int size = DDVerOf(self) >= 4 ? 124 : 108;
                int fFlags = 0, fW = 0, fH = 0, fBpp = 0;
                if (filter != IntPtr.Zero)
                {
                    fFlags = Marshal.ReadInt32(filter, 4);
                    fH = Marshal.ReadInt32(filter, 8); fW = Marshal.ReadInt32(filter, 12);
                    if ((fFlags & DDSD_PIXELFORMAT) != 0) fBpp = Marshal.ReadInt32(filter, OFF_PF + 12);
                }
                // 1. Echte Modi einsammeln (Filter wendet die echte ddraw an)
                var real = new List<byte[]>();
                D2 collect = (pd, c) =>
                {
                    int sz = Marshal.ReadInt32(pd); if (sz != 108 && sz != 124) sz = size;
                    byte[] buf = new byte[size]; Marshal.Copy(pd, buf, 0, Math.Min(sz, size));
                    BitConverter.GetBytes(size).CopyTo(buf, 0);
                    real.Add(buf); return 1;
                };
                int hrReal = Call5(Orig(self, 8), self, flags, filter, IntPtr.Zero, Marshal.GetFunctionPointerForDelegate(collect));
                GC.KeepAlive(collect);
                var have = new HashSet<long>();
                foreach (var b in real) have.Add(((long)BitConverter.ToInt32(b, 12) << 24) ^ ((long)BitConverter.ToInt32(b, 8) << 8) ^ BitConverter.ToInt32(b, OFF_PF + 12));
                // 2. Klassische Modi und die Breitbild-Aufloesung ergaenzen, falls die echte Liste sie nicht hat
                int added = 0;
                var modes = new List<int[]>(FakeModes);
                var gr = StarterGameRes();
                if (gr != null) modes.Add(gr);
                foreach (int bpp in new[] { 16, 32 })
                    foreach (var m in modes)
                    {
                        if ((fFlags & DDSD_WIDTH) != 0 && fW != m[0]) continue;
                        if ((fFlags & DDSD_HEIGHT) != 0 && fH != m[1]) continue;
                        if (fBpp != 0 && fBpp != bpp) continue;
                        if (have.Contains(((long)m[0] << 24) ^ ((long)m[1] << 8) ^ bpp)) continue;
                        IntPtr t = Marshal.AllocHGlobal(size);
                        FillModeDesc(t, size, m[0], m[1], bpp);
                        byte[] buf = new byte[size]; Marshal.Copy(t, buf, 0, size); Marshal.FreeHGlobal(t);
                        real.Add(buf); added++;
                    }
                IntPtr d = Marshal.AllocHGlobal(size);
                var fn = Fn<D2>(cb);
                int count = 0;
                try
                {
                    foreach (var b in real)
                    {
                        Marshal.Copy(b, 0, d, size);
                        count++;
                        if (fn(d, ctx) == 0) break;
                    }
                }
                finally { Marshal.FreeHGlobal(d); }
                L.Lim("enum", 5, string.Format("EnumDisplayModes(flags=0x{0:X}): {1} echte (hr=0x{2:X8}) + {3} ergaenzte Modi, {4} gemeldet", flags.ToInt32(), real.Count - added, hrReal, added, count));
                return DD_OK;
            }
            catch (Exception e) { L.W("EnumModes: " + e); return Call5(Orig(self, 8), self, flags, filter, ctx, cb); }
        }

        static int DD_CreateSurface(IntPtr self, IntPtr desc, IntPtr pp, IntPtr outer)
        {
            int r = DD_CreateSurfaceImpl(self, desc, pp, outer);
            try { Reapply("CreateSurface"); } catch { }
            return r;
        }
        static int DD_CreateSurfaceImpl(IntPtr self, IntPtr desc, IntPtr pp, IntPtr outer)
        {
            if (!emu || desc == IntPtr.Zero)
            {
                int r0 = Call4(Orig(self, 6), self, desc, pp, outer);
                try
                {
                    if (desc != IntPtr.Zero)
                    {
                        int fl0 = Marshal.ReadInt32(desc, 4);
                        L.Lim("cs0", 30, string.Format("CreateSurface (ohne Emulation) flags=0x{0:X} {1}x{2} caps=0x{3:X} bb={4} -> 0x{5:X8}",
                            fl0, Marshal.ReadInt32(desc, 12), Marshal.ReadInt32(desc, 8), (fl0 & DDSD_CAPS) != 0 ? Marshal.ReadInt32(desc, OFF_CAPS) : 0, Marshal.ReadInt32(desc, 20), r0));
                    }
                }
                catch { }
                return r0;
            }
            try
            {
                int size = Marshal.ReadInt32(desc);
                int flags = Marshal.ReadInt32(desc, 4);
                int caps = (flags & DDSD_CAPS) != 0 ? Marshal.ReadInt32(desc, OFF_CAPS) : 0;
                int ddv = DDVerOf(self);
                int sver = ddv >= 7 ? 7 : ddv >= 4 ? 4 : 1;
                if ((caps & DDSCAPS_PRIMARYSURFACE) != 0)
                {
                    int bb = (flags & DDSD_BACKBUFFERCOUNT) != 0 ? Marshal.ReadInt32(desc, 20) : 0;
                    L.W(string.Format("CreateSurface PRIMARY caps=0x{0:X} backbuffer={1} (DD v{2}) -> emuliert {3}x{4}x{5}", caps, bb, ddv, vw, vh, vbpp));
                    bool want3d = (caps & DDSCAPS_3DDEVICE) != 0;
                    IntPtr f = CreatePlain(self, size, vw, vh, vbpp, outer, want3d);
                    if (f == IntPtr.Zero) return Call4(Orig(self, 6), self, desc, pp, outer);
                    var F = new LSurf { Role = 1, Chain = bb > 0 };
                    Register(f, F, sver);
                    if (bb > 0)
                    {
                        IntPtr b = CreatePlain(self, size, vw, vh, vbpp, outer, want3d);
                        if (b != IntPtr.Zero)
                        {
                            var B = new LSurf { Role = 2 };
                            Register(b, B, sver);
                            F.Back = B;
                        }
                        else F.Chain = false;
                    }
                    lock (Lk) { front = F; dirty = true; }
                    Marshal.WriteIntPtr(pp, f);
                    return DD_OK;
                }
                // 0x800000 = DDSCAPS_EXECUTEBUFFER (Direct3D-Befehlspuffer, kein Bild)
                // Ohne eigenes Pixelformat bekaemen Offscreen-, 3D- und Textur-Surfaces das echte 32-Bit-
                // Desktopformat; das Spiel erwartet aber das virtuelle 16-Bit-Format (sonst scheitert Blt).
                bool special = (caps & (DDSCAPS_ZBUFFER | 0x800000)) != 0 || (flags & DDSD_PIXELFORMAT) != 0;
                if (!special)
                {
                    // Offscreen ohne Pixelformat: muss das virtuelle 16-Bit-Format bekommen, nicht das 32-Bit-Desktopformat
                    IntPtr d2 = Marshal.AllocHGlobal(size);
                    try
                    {
                        CopyMem(desc, d2, size);
                        Marshal.WriteInt32(d2, 4, flags | DDSD_PIXELFORMAT);
                        WritePixelFormat(new IntPtr(d2.ToInt32() + OFF_PF), vbpp);
                        int hr = Call4(Orig(self, 6), self, d2, pp, outer);
                        if (hr != 0 && (caps & DDSCAPS_SYSTEMMEMORY) == 0)
                        {
                            int c2 = (caps & ~(DDSCAPS_VIDEOMEMORY | DDSCAPS_LOCALVIDMEM | DDSCAPS_NONLOCALVIDMEM)) | DDSCAPS_SYSTEMMEMORY;
                            Marshal.WriteInt32(d2, 4, flags | DDSD_PIXELFORMAT | DDSD_CAPS);
                            Marshal.WriteInt32(d2, OFF_CAPS, c2);
                            hr = Call4(Orig(self, 6), self, d2, pp, outer);
                        }
                        L.Lim("cs", 40, string.Format("CreateSurface {0}x{1} caps=0x{2:X} -> {3}bpp erzwungen, hr=0x{4:X8}",
                            Marshal.ReadInt32(desc, 12), Marshal.ReadInt32(desc, 8), caps, vbpp, hr));
                        return hr;
                    }
                    finally { Marshal.FreeHGlobal(d2); }
                }
                int r = Call4(Orig(self, 6), self, desc, pp, outer);
                L.Lim("cs2", 20, string.Format("CreateSurface (unveraendert) {3}x{4} caps=0x{0:X} flags=0x{1:X} pf={5} -> 0x{2:X8}", caps, flags, r,
                    Marshal.ReadInt32(desc, 12), Marshal.ReadInt32(desc, 8),
                    (flags & DDSD_PIXELFORMAT) != 0 ? string.Format("flags 0x{0:X} {1}bpp R=0x{2:X}", Marshal.ReadInt32(desc, OFF_PF + 4), Marshal.ReadInt32(desc, OFF_PF + 12), Marshal.ReadInt32(desc, OFF_PF + 16)) : "-"));
                return r;
            }
            catch (Exception e)
            {
                L.W("CreateSurface Fehler: " + e);
                return Call4(Orig(self, 6), self, desc, pp, outer);
            }
        }

        static void CopyMem(IntPtr src, IntPtr dst, int n)
        {
            byte[] b = new byte[n]; Marshal.Copy(src, b, 0, n); Marshal.Copy(b, 0, dst, n);
        }

        static IntPtr CreatePlain(IntPtr dd, int size, int w, int h, int bpp, IntPtr outer, bool want3d)
        {
            if (want3d)
            {
                IntPtr r3 = CreatePlainCaps(dd, size, w, h, bpp, outer, DDSCAPS_OFFSCREENPLAIN | DDSCAPS_3DDEVICE | DDSCAPS_VIDEOMEMORY);
                if (r3 != IntPtr.Zero) return r3;
            }
            return CreatePlainCaps(dd, size, w, h, bpp, outer, DDSCAPS_OFFSCREENPLAIN | DDSCAPS_SYSTEMMEMORY);
        }
        static IntPtr CreatePlainCaps(IntPtr dd, int size, int w, int h, int bpp, IntPtr outer, int caps)
        {
            IntPtr d = Marshal.AllocHGlobal(size);
            IntPtr pp = Marshal.AllocHGlobal(4);
            try
            {
                for (int i = 0; i < size; i += 4) Marshal.WriteInt32(d, i, 0);
                Marshal.WriteInt32(d, 0, size);
                Marshal.WriteInt32(d, 4, DDSD_CAPS | DDSD_WIDTH | DDSD_HEIGHT | DDSD_PIXELFORMAT);
                Marshal.WriteInt32(d, 8, h);
                Marshal.WriteInt32(d, 12, w);
                WritePixelFormat(new IntPtr(d.ToInt32() + OFF_PF), bpp);
                Marshal.WriteInt32(d, OFF_CAPS, caps);
                Marshal.WriteIntPtr(pp, IntPtr.Zero);
                int hr = Call4(Orig(dd, 6), dd, d, pp, outer);
                L.W(string.Format("  Ersatz-Surface {0}x{1}x{2} caps=0x{3:X} -> 0x{4:X8}", w, h, bpp, caps, hr));
                return hr == 0 ? Marshal.ReadIntPtr(pp) : IntPtr.Zero;
            }
            finally { Marshal.FreeHGlobal(d); Marshal.FreeHGlobal(pp); }
        }

        // ======================================================================
        // IDirectDrawSurface-Hooks (nur fuer unsere Front-/Backbuffer aktiv)
        // ======================================================================
        static D3 sQI = S_QueryInterface;
        static D1 sRelease = S_Release;
        static D6 sBlt = S_Blt;
        static D6 sBltFast = S_BltFast;
        static D3 sFlip = S_Flip;
        static D3 sGetAttached = S_GetAttachedSurface;
        static D2 sGetCaps = S_GetCaps;
        static D2 sReleaseDC = S_ReleaseDC;
        static D2 sGetDesc = S_GetSurfaceDesc;
        static D2 sSetClipper = S_SetClipper;
        static D2 sUnlock = S_Unlock;

        static void Register(IntPtr iface, LSurf s, int ver)
        {
            lock (surfMap) { surfMap[iface] = new KeyValuePair<LSurf, int>(s, ver); s.Ifaces[ver] = iface; }
            IntPtr vt = Vtbl(iface);
            bool fresh;
            lock (patchedVtbls) fresh = patchedVtbls.Add(vt);
            if (fresh)
            {
                L.W("Hooke IDirectDrawSurface v" + ver + " VTable 0x" + vt.ToString("X"));
                Patch(vt, 0, sQI);
                Patch(vt, 2, sRelease);
                Patch(vt, 5, sBlt);
                Patch(vt, 7, sBltFast);
                Patch(vt, 11, sFlip);
                Patch(vt, 12, sGetAttached);
                Patch(vt, 14, sGetCaps);
                Patch(vt, 22, sGetDesc);
                Patch(vt, 26, sReleaseDC);
                Patch(vt, 28, sSetClipper);
                Patch(vt, 32, sUnlock);
            }
        }
        static bool Find(IntPtr iface, out LSurf s, out int ver)
        {
            lock (surfMap)
            {
                KeyValuePair<LSurf, int> kv;
                if (surfMap.TryGetValue(iface, out kv)) { s = kv.Key; ver = kv.Value; return true; }
            }
            s = null; ver = 0; return false;
        }
        // Interface einer logischen Oberflaeche in gewuenschter Version holen (ggf. per QI)
        static IntPtr GetIface(LSurf s, int ver)
        {
            IntPtr p;
            lock (surfMap) { if (s.Ifaces.TryGetValue(ver, out p)) return p; }
            IntPtr any = IntPtr.Zero;
            lock (surfMap) foreach (var kv in s.Ifaces) { any = kv.Value; break; }
            if (any == IntPtr.Zero) return IntPtr.Zero;
            IntPtr g = Marshal.AllocHGlobal(16), pp = Marshal.AllocHGlobal(4);
            try
            {
                Marshal.Copy(SIID(ver).ToByteArray(), 0, g, 16);
                int hr = Call3(Orig(any, 0), any, g, pp);
                if (hr != 0) return IntPtr.Zero;
                p = Marshal.ReadIntPtr(pp);
                Register(p, s, ver);
                return p;
            }
            finally { Marshal.FreeHGlobal(g); Marshal.FreeHGlobal(pp); }
        }

        static int S_QueryInterface(IntPtr self, IntPtr riid, IntPtr ppv)
        {
            int r = S_QueryInterfaceImpl(self, riid, ppv);
            try { Reapply("Surface-QueryInterface"); } catch { }
            return r;
        }
        static int S_QueryInterfaceImpl(IntPtr self, IntPtr riid, IntPtr ppv)
        {
            int hr = Call3(Orig(self, 0), self, riid, ppv);
            try
            {
                LSurf s; int v;
                bool ours = Find(self, out s, out v);
                L.Lim("sqiall", 40, "Surface" + (ours ? (s.Role == 1 ? "(Front)" : "(Back)") : "") + "::QueryInterface " + ReadGuid(riid) + " -> 0x" + hr.ToString("X8"));
                if (hr == 0 && ours)
                {
                    int nv = SVer(ReadGuid(riid));
                    L.Lim("sqi", 20, "Surface(" + (s.Role == 1 ? "Front" : "Back") + ")::QueryInterface v" + nv);
                    if (nv > 0)
                    {
                        IntPtr p = Marshal.ReadIntPtr(ppv);
                        LSurf o; int ov;
                        if (!Find(p, out o, out ov)) Register(p, s, nv);
                    }
                }
            }
            catch (Exception e) { L.W("S_QI: " + e); }
            return hr;
        }

        static int S_Release(IntPtr self)
        {
            int r = Call1(Orig(self, 2), self);
            if (r == 0)
            {
                LSurf s; int v;
                if (Find(self, out s, out v))
                {
                    lock (surfMap)
                    {
                        surfMap.Remove(self);
                        s.Ifaces.Remove(v);
                    }
                    lock (Lk)
                    {
                        if (s == front && s.Ifaces.Count == 0)
                        {
                            L.W("Primary freigegeben");
                            // Backbuffer gehoert implizit zur Primary
                            if (s.Back != null)
                            {
                                List<IntPtr> bl;
                                lock (surfMap) { bl = new List<IntPtr>(s.Back.Ifaces.Values); foreach (var p in bl) surfMap.Remove(p); s.Back.Ifaces.Clear(); }
                                foreach (var p in bl) { int rr = RawRelease(p); while (rr > 0) rr = RawRelease(p); }
                            }
                            front = null;
                        }
                    }
                }
            }
            return r;
        }

        static int S_Flip(IntPtr self, IntPtr target, IntPtr flags)
        {
            LSurf s; int v;
            Count(self, 4, 0);
            if (!Find(self, out s, out v) || s.Role != 1) return Call3(Orig(self, 11), self, target, flags);
            try
            {
                if (s.Back != null)
                {
                    IntPtr b = GetIface(s.Back, v);
                    if (b != IntPtr.Zero)
                    {
                        int hr = Call6(Orig(self, 5), self, IntPtr.Zero, b, IntPtr.Zero, new IntPtr(DDBLT_WAIT), IntPtr.Zero);
                        if (hr != 0) L.Lim("flipblt", 5, "Flip-Kopie fehlgeschlagen 0x" + hr.ToString("X8"));
                    }
                }
                L.Lim("flip", 3, "Flip");
                Present(self, v);
                Limit();
            }
            catch (Exception e) { L.W("Flip: " + e); }
            return DD_OK;
        }

        static void Limit()
        {
            if (Cfg.MaxFps <= 0) return;
            long interval = Stopwatch.Frequency / Cfg.MaxFps;
            long now = clock.ElapsedTicks;
            long wait = lastFlipTicks + interval - now;
            if (wait > 0)
            {
                int ms = (int)(wait * 1000 / Stopwatch.Frequency);
                if (ms > 0) Thread.Sleep(ms);
            }
            lastFlipTicks = clock.ElapsedTicks;
        }

        static int S_GetAttachedSurface(IntPtr self, IntPtr caps, IntPtr pp)
        {
            LSurf s; int v;
            if (Find(self, out s, out v) && s.Role == 1 && s.Back != null && caps != IntPtr.Zero)
            {
                int c = Marshal.ReadInt32(caps);
                if ((c & (DDSCAPS_BACKBUFFER | DDSCAPS_FLIP)) != 0)
                {
                    IntPtr b = GetIface(s.Back, v);
                    if (b != IntPtr.Zero)
                    {
                        AddRef(b);
                        Marshal.WriteIntPtr(pp, b);
                        L.Lim("gas", 5, "GetAttachedSurface(BACKBUFFER) -> Ersatz-Backbuffer");
                        return DD_OK;
                    }
                }
            }
            return Call3(Orig(self, 12), self, caps, pp);
        }

        static void MarkDirty(bool present, IntPtr iface, int ver)
        {
            dirty = true;
            if (!present) return;
            long now = clock.ElapsedTicks;
            int fps = Cfg.MaxFps > 0 ? Cfg.MaxFps : 60;
            if (now - lastPresentTicks >= Stopwatch.Frequency / fps) Present(iface, ver);
        }

        static int S_Blt(IntPtr self, IntPtr dr, IntPtr src, IntPtr sr, IntPtr fl, IntPtr fx)
        {
            int hr = Call6(Orig(self, 5), self, dr, src, sr, fl, fx);
            LSurf s; int v;
            Count(self, 0, hr);
            if (hr != 0) L.Lim("bltinfo", 8, "Blt-Fehler: flags=0x" + fl.ToInt32().ToString("X") + " Ziel " + RectS(dr) + " Quelle " + RectS(sr) + " " + SurfInfo(src) + " -> Ziel " + SurfInfo(self) + (fx != IntPtr.Zero ? " fx.dwDDFX=0x" + Marshal.ReadInt32(fx, 4).ToString("X") : ""));
            if (Find(self, out s, out v) && s.Role == 1) { L.Lim("bltf", 3, "Blt auf Primary"); MarkDirty(true, self, v); }
            return hr;
        }
        static int S_BltFast(IntPtr self, IntPtr x, IntPtr y, IntPtr src, IntPtr sr, IntPtr tr)
        {
            int hr = Call6(Orig(self, 7), self, x, y, src, sr, tr);
            LSurf s; int v;
            Count(self, 1, hr);
            if (Find(self, out s, out v) && s.Role == 1) { L.Lim("bltff", 3, "BltFast auf Primary"); MarkDirty(true, self, v); }
            return hr;
        }
        static int S_Unlock(IntPtr self, IntPtr p)
        {
            int hr = Call2(Orig(self, 32), self, p);
            LSurf s; int v;
            Count(self, 2, hr);
            if (Find(self, out s, out v) && s.Role == 1) MarkDirty(true, self, v);
            return hr;
        }
        static int S_ReleaseDC(IntPtr self, IntPtr dc)
        {
            int hr = Call2(Orig(self, 26), self, dc);
            LSurf s; int v;
            Count(self, 3, hr);
            if (Find(self, out s, out v) && s.Role == 1) MarkDirty(true, self, v);
            return hr;
        }
        static int FixCaps(LSurf s, int c)
        {
            c &= ~(DDSCAPS_OFFSCREENPLAIN | DDSCAPS_SYSTEMMEMORY);
            c |= DDSCAPS_VIDEOMEMORY | DDSCAPS_LOCALVIDMEM;
            if (s.Role == 1) { c |= DDSCAPS_PRIMARYSURFACE | DDSCAPS_VISIBLE | DDSCAPS_FRONTBUFFER; if (s.Chain) c |= DDSCAPS_FLIP | DDSCAPS_COMPLEX; }
            else c |= DDSCAPS_BACKBUFFER | DDSCAPS_FLIP | DDSCAPS_COMPLEX;
            return c;
        }
        static int S_GetCaps(IntPtr self, IntPtr caps)
        {
            int hr = Call2(Orig(self, 14), self, caps);
            LSurf s; int v;
            if (hr == 0 && caps != IntPtr.Zero && Find(self, out s, out v)) Marshal.WriteInt32(caps, FixCaps(s, Marshal.ReadInt32(caps)));
            return hr;
        }
        static int S_GetSurfaceDesc(IntPtr self, IntPtr desc)
        {
            int hr = Call2(Orig(self, 22), self, desc);
            LSurf s; int v;
            if (hr == 0 && desc != IntPtr.Zero && Find(self, out s, out v))
            {
                Marshal.WriteInt32(desc, OFF_CAPS, FixCaps(s, Marshal.ReadInt32(desc, OFF_CAPS)));
                if (s.Role == 1 && s.Chain)
                {
                    Marshal.WriteInt32(desc, 4, Marshal.ReadInt32(desc, 4) | DDSD_BACKBUFFERCOUNT);
                    Marshal.WriteInt32(desc, 20, 1);
                }
            }
            return hr;
        }
        static int S_SetClipper(IntPtr self, IntPtr clipper)
        {
            LSurf s; int v;
            if (Find(self, out s, out v) && s.Role == 1) { L.Lim("clip", 3, "SetClipper auf Primary ignoriert"); return DD_OK; }
            return Call2(Orig(self, 28), self, clipper);
        }

        // ======================================================================
        // Darstellung: Primary auf das Fenster skalieren (GDI StretchDIBits)
        // ======================================================================
        static void DestRect(out int dx, out int dy, out int dw, out int dh, out int cw, out int ch)
        {
            RECT rc; N.GetClientRect(hwnd, out rc);
            cw = Math.Max(1, rc.right - rc.left); ch = Math.Max(1, rc.bottom - rc.top);
            if (Cfg.Scaling == "stretch") { dx = 0; dy = 0; dw = cw; dh = ch; return; }
            double s = Math.Min((double)cw / vw, (double)ch / vh);
            if (Cfg.Scaling == "integer" && s >= 1) s = Math.Floor(s);
            dw = (int)Math.Round(vw * s); dh = (int)Math.Round(vh * s);
            dx = (cw - dw) / 2; dy = (ch - dh) / 2;
        }


        // Diagnose: liegt "SimsWrap_foto.anf" im Spielordner, wird das aktuelle Spielbild als
        // SimsWrap_foto.bmp gespeichert (funktioniert auch bei gesperrtem Bildschirm).
        static int snapCheck;
        static void TrySnapshot(IntPtr bits, int w, int h, int pitch, int bpp)
        {
            try
            {
                string req = Path.Combine(wrapDir, "SimsWrap_foto.anf");
                if (!File.Exists(req) || bpp != 16) return;
                File.Delete(req);
                int rowOut = (w * 3 + 3) & ~3;
                byte[] img = new byte[54 + rowOut * h];
                Action<int, int> i32 = (o, v) => { img[o] = (byte)v; img[o + 1] = (byte)(v >> 8); img[o + 2] = (byte)(v >> 16); img[o + 3] = (byte)(v >> 24); };
                img[0] = (byte)'B'; img[1] = (byte)'M'; i32(2, img.Length); i32(10, 54); i32(14, 40); i32(18, w); i32(22, h);
                img[26] = 1; img[28] = 24; i32(34, rowOut * h);
                byte[] row = new byte[pitch];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(bits.ToInt32() + y * pitch), row, 0, pitch);
                    int o = 54 + (h - 1 - y) * rowOut;
                    for (int x = 0; x < w; x++)
                    {
                        int v = row[x * 2] | (row[x * 2 + 1] << 8);
                        img[o++] = (byte)((v & 0x1F) * 255 / 31);
                        img[o++] = (byte)(((v >> 5) & 0x3F) * 255 / 63);
                        img[o++] = (byte)(((v >> 11) & 0x1F) * 255 / 31);
                    }
                }
                File.WriteAllBytes(Path.Combine(wrapDir, "SimsWrap_foto.bmp"), img);
                L.W("Spielbild gespeichert: SimsWrap_foto.bmp");
            }
            catch (Exception e) { L.W("Foto: " + e.Message); }
        }

        // ---- Diagnose-Zaehler: [Art, Ziel] Art 0=Blt 1=BltFast 2=Unlock 3=ReleaseDC 4=Flip; Ziel 0=Front 1=Back 2=andere
        static int[,] cnt = new int[5, 3]; static int cntFail;
        static int cGetCur, cSetCur, cMouseMsg, cUnique; static uint lastHash;
        static long lastStats;
        static void Count(IntPtr self, int kind, int hr)
        {
            LSurf s; int v; int t = 2;
            if (Find(self, out s, out v)) t = s.Role == 1 ? 0 : s.Role == 2 ? 1 : 2;
            cnt[kind, t]++;
            if (hr != 0) { cntFail++; L.Lim("cfail" + kind, 5, "Zeichenaufruf " + kind + " fehlgeschlagen: 0x" + hr.ToString("X8")); }
        }

        static string RectS(IntPtr r) { return r == IntPtr.Zero ? "(ganz)" : string.Format("({0},{1})-({2},{3})", Marshal.ReadInt32(r), Marshal.ReadInt32(r, 4), Marshal.ReadInt32(r, 8), Marshal.ReadInt32(r, 12)); }
        static string SurfInfo(IntPtr surf)
        {
            if (surf == IntPtr.Zero) return "NULL";
            try
            {
                IntPtr d = Marshal.AllocHGlobal(124);
                try
                {
                    for (int i = 0; i < 124; i += 4) Marshal.WriteInt32(d, i, 0);
                    Marshal.WriteInt32(d, 0, 108);
                    int hr = Call2(Orig(surf, 22), surf, d);
                    if (hr != 0) { Marshal.WriteInt32(d, 0, 124); hr = Call2(Orig(surf, 22), surf, d); }
                    if (hr != 0) return "?(0x" + hr.ToString("X8") + ")";
                    return string.Format("{0}x{1} caps=0x{2:X} pf.flags=0x{3:X} bpp={4} R=0x{5:X}", Marshal.ReadInt32(d, 12), Marshal.ReadInt32(d, 8), Marshal.ReadInt32(d, OFF_CAPS), Marshal.ReadInt32(d, OFF_PF + 4), Marshal.ReadInt32(d, OFF_PF + 12), Marshal.ReadInt32(d, OFF_PF + 16));
                }
                finally { Marshal.FreeHGlobal(d); }
            }
            catch (Exception e) { return "?" + e.Message; }
        }
        static void StatsTick()
        {
            long now = clock.ElapsedMilliseconds;
            if (now - lastStats < 5000) return;
            lastStats = now;
            var sb = new StringBuilder("Statistik (F/B/andere): ");
            string[] nm = { "Blt", "BltFast", "Unlock", "ReleaseDC", "Flip" };
            for (int k = 0; k < 5; k++) sb.AppendFormat("{0}={1}/{2}/{3} ", nm[k], cnt[k, 0], cnt[k, 1], cnt[k, 2]);
            sb.Append("Fehler=" + cntFail);
            sb.AppendFormat(" | verschiedene Bilder={0} GetCursorPos={1} SetCursorPos={2} Mausnachrichten={3} selbstgepostet={4}", cUnique, cGetCur, cSetCur, cMouseMsg, cPosted);
            L.Lim("stats", 40, sb.ToString());
        }
        static void Present(IntPtr iface, int ver)
        {
            if (hwnd == IntPtr.Zero || iface == IntPtr.Zero) return;
            if (N.IsIconic(hwnd)) { dirty = false; return; }
            long t0 = clock.ElapsedTicks;
            StatsTick();
            TraceCheck();
            int size = ver >= 4 ? 124 : 108;
            for (int i = 0; i < size; i += 4) Marshal.WriteInt32(lockDesc, i, 0);
            Marshal.WriteInt32(lockDesc, 0, size);
            int hr = Call5(Orig(iface, 25), iface, IntPtr.Zero, lockDesc, new IntPtr(DDLOCK_WAIT | DDLOCK_READONLY | DDLOCK_NOSYSLOCK), IntPtr.Zero);
            if (hr != 0) { L.Lim("lockfail", 5, "Present: Lock fehlgeschlagen 0x" + hr.ToString("X8")); return; }
            try
            {
                int h = Marshal.ReadInt32(lockDesc, 8), w = Marshal.ReadInt32(lockDesc, 12), pitch = Marshal.ReadInt32(lockDesc, 16);
                IntPtr bits = Marshal.ReadIntPtr(lockDesc, 36);
                int bpp = Marshal.ReadInt32(lockDesc, OFF_PF + 12);
                int bytesPP = Math.Max(1, bpp / 8);
                // BITMAPINFOHEADER + 3 Masken
                Marshal.WriteInt32(bmi, 0, 40);
                Marshal.WriteInt32(bmi, 4, pitch / bytesPP);
                Marshal.WriteInt32(bmi, 8, -h);
                Marshal.WriteInt16(bmi, 12, 1);
                Marshal.WriteInt16(bmi, 14, (short)bpp);
                Marshal.WriteInt32(bmi, 16, 3); // BI_BITFIELDS
                for (int i = 20; i < 40; i += 4) Marshal.WriteInt32(bmi, i, 0);
                Marshal.WriteInt32(bmi, 40, Marshal.ReadInt32(lockDesc, OFF_PF + 16));
                Marshal.WriteInt32(bmi, 44, Marshal.ReadInt32(lockDesc, OFF_PF + 20));
                Marshal.WriteInt32(bmi, 48, Marshal.ReadInt32(lockDesc, OFF_PF + 24));

                int dx, dy, dw, dh, cw, ch;
                DestRect(out dx, out dy, out dw, out dh, out cw, out ch);
                IntPtr dc = N.GetDC(hwnd);
                if (dc != IntPtr.Zero)
                {
                    const uint BLACKNESS = 0x42;
                    if (dy > 0) { N.PatBlt(dc, 0, 0, cw, dy, BLACKNESS); N.PatBlt(dc, 0, dy + dh, cw, ch - dy - dh, BLACKNESS); }
                    if (dx > 0) { N.PatBlt(dc, 0, dy, dx, dh, BLACKNESS); N.PatBlt(dc, dx + dw, dy, cw - dx - dw, dh, BLACKNESS); }
                    bool scaled = dw != w || dh != h;
                    N.SetStretchBltMode(dc, scaled && Cfg.Smooth ? 4 /*HALFTONE*/ : 3 /*COLORONCOLOR*/);
                    N.SetBrushOrgEx(dc, 0, 0, IntPtr.Zero);
                    N.StretchDIBits(dc, dx, dy, dw, dh, 0, 0, w, h, bits, bmi, 0, 0x00CC0020);
                    N.ReleaseDC(hwnd, dc);
                }
                if (++snapCheck % 30 == 0) TrySnapshot(bits, w, h, pitch, bpp);
                unchecked
                {
                    uint hs = 2166136261;
                    for (int yy = 0; yy < h; yy += 7)
                    {
                        IntPtr rowp = new IntPtr(bits.ToInt32() + yy * pitch);
                        for (int xx = (yy * 13) % 16; xx < w * bytesPP / 4; xx += 16) hs = (hs ^ (uint)Marshal.ReadInt32(rowp, xx * 4)) * 16777619;
                    }
                    if (hs != lastHash) { cUnique++; lastHash = hs; }
                }
                L.Lim("present", 2, string.Format("Present {0}x{1}x{2} pitch={3} -> {4},{5} {6}x{7} (Client {8}x{9})", w, h, bpp, pitch, dx, dy, dw, dh, cw, ch));
            }
            finally
            {
                Call2(Orig(iface, 32), iface, IntPtr.Zero);
                dirty = false;
                lastPresentTicks = clock.ElapsedTicks;
                presentTicksSum += lastPresentTicks - t0; presentCount++;
                if (presentCount == 300 || presentCount % 3000 == 0)
                    L.W(string.Format("Leistung: Present im Schnitt {0:F2} ms ({1} Bilder)", presentTicksSum * 1000.0 / Stopwatch.Frequency / presentCount, presentCount));
            }
        }

        static void PresentFront()
        {
            LSurf f; lock (Lk) f = front;
            if (f == null) return;
            IntPtr p = IntPtr.Zero; int v = 0;
            lock (surfMap) foreach (var kv in f.Ifaces) { p = kv.Value; v = kv.Key; break; }
            if (p != IntPtr.Zero) Present(p, v);
        }

        // ======================================================================
        // Fenster: Groesse/Stil setzen, Subclassing fuer Maus-Umrechnung
        // ======================================================================
        static bool FindMonitor()
        {
            bool found = false;
            RECT pr = new RECT(), pw = new RECT(); string pd = null;
            N.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref RECT r, IntPtr d) =>
            {
                var mi = new MONITORINFOEX(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
                if (N.GetMonitorInfoA(m, ref mi))
                {
                    if (pd == null || (mi.dwFlags & 1) != 0) { if (!found) { pr = mi.rcMonitor; pw = mi.rcWork; pd = mi.szDevice; } }
                    if (Cfg.Monitor.Length > 0 && string.Equals(mi.szDevice, Cfg.Monitor, StringComparison.OrdinalIgnoreCase))
                    { pr = mi.rcMonitor; pw = mi.rcWork; pd = mi.szDevice; found = true; }
                }
                return true;
            }, IntPtr.Zero);
            monRect = pr; workRect = pw; monDevice = pd;
            return pd != null;
        }

        static void ApplyWindow()
        {
            if (hwnd == IntPtr.Zero) return;
            FindMonitor();
            if (Cfg.Fullscreen)
            {
                if (!displayChanged && Cfg.OutputW > 0 && Cfg.OutputH > 0 &&
                    (monRect.right - monRect.left != Cfg.OutputW || monRect.bottom - monRect.top != Cfg.OutputH))
                {
                    displayChanged = true;
                    var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                    N.EnumDisplaySettingsA(monDevice, -1, ref dm);
                    dm.dmPelsWidth = Cfg.OutputW; dm.dmPelsHeight = Cfg.OutputH;
                    dm.dmFields = 0x80000 | 0x100000; // PELSWIDTH | PELSHEIGHT
                    if (Cfg.OutputHz > 0) { dm.dmDisplayFrequency = Cfg.OutputHz; dm.dmFields |= 0x400000; }
                    int r = N.ChangeDisplaySettingsExA(monDevice, ref dm, IntPtr.Zero, 4 /*CDS_FULLSCREEN*/, IntPtr.Zero);
                    L.W(string.Format("Ausgabeaufloesung {0}x{1} auf {2} -> {3}", Cfg.OutputW, Cfg.OutputH, monDevice, r));
                    FindMonitor();
                }
                int style = unchecked((int)(0x80000000 | 0x10000000 | 0x04000000)); // POPUP|VISIBLE|CLIPSIBLINGS
                N.SetWindowLongA(hwnd, -16, style);
                N.SetWindowLongA(hwnd, -20, 0x40000); // APPWINDOW
                // HWND_TOP: Sonst kann das Spiel hinter anderen Fenstern bleiben, und es sieht aus, als waere nichts passiert
                N.SetWindowPos(hwnd, IntPtr.Zero, monRect.left, monRect.top, monRect.right - monRect.left, monRect.bottom - monRect.top,
                    0x0020 | 0x0040); // FRAMECHANGED | SHOWWINDOW
                L.W(string.Format("Fenster: randloses Vollbild {0}x{1} auf {2}", monRect.right - monRect.left, monRect.bottom - monRect.top, monDevice));
            }
            else
            {
                int ww = Cfg.WindowW, wh = Cfg.WindowH;
                int aw = workRect.right - workRect.left, ah = workRect.bottom - workRect.top;
                if (ww <= 0 || wh <= 0)
                {
                    double s = Math.Min(aw * 0.9 / vw, ah * 0.9 / vh);
                    ww = (int)(vw * s); wh = (int)(vh * s);
                }
                int style = 0x00C00000 | 0x00080000 | 0x00020000 | 0x10000000 | 0x04000000; // CAPTION|SYSMENU|MINIMIZEBOX|VISIBLE|CLIPSIBLINGS
                var r = new RECT { left = 0, top = 0, right = ww, bottom = wh };
                N.AdjustWindowRectEx(ref r, style, false, 0x40000);
                int fw = r.right - r.left, fh = r.bottom - r.top;
                int x = workRect.left + Math.Max(0, (aw - fw) / 2), y = workRect.top + Math.Max(0, (ah - fh) / 2);
                N.SetWindowLongA(hwnd, -16, style);
                N.SetWindowLongA(hwnd, -20, 0x40000);
                N.SetWindowPos(hwnd, new IntPtr(-2) /*NOTOPMOST*/, x, y, fw, fh, 0x0020 | 0x0040);
                L.W(string.Format("Fenster: {0}x{1} (Client) bei {2},{3}", ww, wh, x, y));
            }
            dirty = true;
        }

        static void Subclass(IntPtr h)
        {
            if (wndProcDelegate == null)
            {
                wndProcDelegate = WndProc;
                wndProcPtr = Marshal.GetFunctionPointerForDelegate(wndProcDelegate);
            }
            origWndProc = N.SetWindowLongPtrA(h, -4, wndProcPtr);
            N.SetTimer(h, new IntPtr(0x5157), 15, IntPtr.Zero);
            L.W("Fenster-Subclassing aktiv, alte WndProc 0x" + origWndProc.ToString("X"));
        }

        static IntPtr MakeLParam(int x, int y) { return new IntPtr((y << 16) | (x & 0xFFFF)); }

        static void ClientToVirtual(ref int x, ref int y)
        {
            int dx, dy, dw, dh, cw, ch;
            DestRect(out dx, out dy, out dw, out dh, out cw, out ch);
            x = (int)Math.Floor((x - dx) * (double)vw / dw);
            y = (int)Math.Floor((y - dy) * (double)vh / dh);
            x = Math.Max(0, Math.Min(vw - 1, x));
            y = Math.Max(0, Math.Min(vh - 1, y));
        }
        static void VirtualToClient(ref int x, ref int y)
        {
            int dx, dy, dw, dh, cw, ch;
            DestRect(out dx, out dy, out dw, out dh, out cw, out ch);
            x = dx + (int)Math.Round((x + 0.5) * dw / vw);
            y = dy + (int)Math.Round((y + 0.5) * dh / vh);
        }

        static IntPtr WndProc(IntPtr h, uint msg, IntPtr w, IntPtr l)
        {
            try
            {
                if (emu && h == hwnd)
                {
                    if ((msg >= 0x200 && msg <= 0x209) || (msg >= 0x20B && msg <= 0x20D))
                    {
                        cMouseMsg++;
                        if ((w.ToInt32() & SELF_POSTED) != 0)
                            return N.CallWindowProcA(origWndProc, h, msg, new IntPtr(w.ToInt32() & ~SELF_POSTED), l);
                        int v = l.ToInt32();
                        int x = (short)(v & 0xFFFF), y = (short)((v >> 16) & 0xFFFF);
                        int ox = x, oy = y;
                        ClientToVirtual(ref x, ref y);
                        l = MakeLParam(x, y);
                        if (msg == 0x200) Trace("Msg", x, y);
                        if (msg == 0x200) L.Lim("mm", 40, string.Format("WM_MOUSEMOVE Client {0},{1} -> Spiel {2},{3} w=0x{4:X}", ox, oy, x, y, w.ToInt32()));
                        if (msg != 0x200) L.Lim("mouse", 30, string.Format("Maus 0x{0:X} Client {1},{2} -> Spiel {3},{4}", msg, ox, oy, x, y));
                    }
                    else if (msg == 0x20A || msg == 0x20E) // Mausrad: Bildschirmkoordinaten
                    {
                        int v = l.ToInt32();
                        var p = new POINT { x = (short)(v & 0xFFFF), y = (short)((v >> 16) & 0xFFFF) };
                        N.ScreenToClient(hwnd, ref p);
                        ClientToVirtual(ref p.x, ref p.y);
                        l = MakeLParam(p.x, p.y);
                    }
                    else if (msg == 0x0113 && w.ToInt32() == 0x5157) // unser Timer
                    {
                        if (dirty) PresentFront();
                        return IntPtr.Zero;
                    }
                    else if (msg == 0x0005) // WM_SIZE: Spiel sieht immer die virtuelle Groesse
                    {
                        dirty = true;
                        if (w.ToInt32() != 1) l = MakeLParam(vw, vh);
                    }
                    else if (msg == 0x0014) return new IntPtr(1); // WM_ERASEBKGND
                    else if (msg == 0x000F) { dirty = true; }    // WM_PAINT
                    else if (msg == 0x007E) return IntPtr.Zero;   // WM_DISPLAYCHANGE
                }
            }
            catch (Exception e) { L.Lim("wndproc", 5, "WndProc: " + e); }
            return N.CallWindowProcA(origWndProc, h, msg, w, l);
        }

        // ======================================================================
        // IAT-Hooks in Sims.exe (USER32): Maus-/Fensterfunktionen auf virtuelle Werte abbilden
        // ======================================================================
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_GetCursorPos(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_SetCursorPos(int x, int y);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_HwndPtr(IntPtr h, IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_GetSystemMetrics(int i);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_ChangeDisplaySettingsA(IntPtr dm, int fl);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_EnumDisplaySettingsA(IntPtr dev, int n, IntPtr dm);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_MoveWindow(IntPtr h, int x, int y, int cx, int cy, int rep);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_SetWindowLongA(IntPtr h, int i, int v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int H_PostMessageA(IntPtr h, uint m, IntPtr w, IntPtr l);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr H_CreateFileA(IntPtr name, uint acc, uint share, IntPtr sa, uint disp, uint fl, IntPtr tmpl);

        static IntPtr origEnumDisplaySettingsA;

        static void InstallIatHooks()
        {
            var hooks = new Dictionary<string, Delegate>(StringComparer.OrdinalIgnoreCase)
            {
                { "GetCursorPos", new H_GetCursorPos(Hk_GetCursorPos) },
                { "SetCursorPos", new H_SetCursorPos(Hk_SetCursorPos) },
                { "ClientToScreen", new H_HwndPtr(Hk_ClientToScreen) },
                { "ScreenToClient", new H_HwndPtr(Hk_ScreenToClient) },
                { "GetClientRect", new H_HwndPtr(Hk_GetClientRect) },
                { "GetWindowRect", new H_HwndPtr(Hk_GetWindowRect) },
                { "GetSystemMetrics", new H_GetSystemMetrics(Hk_GetSystemMetrics) },
                { "ChangeDisplaySettingsA", new H_ChangeDisplaySettingsA(Hk_ChangeDisplaySettingsA) },
                { "EnumDisplaySettingsA", new H_EnumDisplaySettingsA(Hk_EnumDisplaySettingsA) },
                { "SetWindowPos", new H_SetWindowPos(Hk_SetWindowPos) },
                { "MoveWindow", new H_MoveWindow(Hk_MoveWindow) },
                { "SetWindowLongA", new H_SetWindowLongA(Hk_SetWindowLongA) },
                { "PostMessageA", new H_PostMessageA(Hk_PostMessageA) },
            };
            foreach (var d in hooks.Values) keepAlive.Add(d);
            try
            {
                IntPtr mod = N.GetModuleHandleA(IntPtr.Zero);
                int n = PatchIat(mod, "user32.dll", hooks);
                var khooks = new Dictionary<string, Delegate>(StringComparer.OrdinalIgnoreCase) { { "CreateFileA", new H_CreateFileA(Hk_CreateFileA) } };
                foreach (var d in khooks.Values) keepAlive.Add(d);
                n += PatchIat(mod, "kernel32.dll", khooks);
                L.W("IAT-Hooks in Hauptprogramm gesetzt: " + n);
            }
            catch (Exception e) { L.W("IAT-Hooks Fehler: " + e); }
        }

        static int PatchIat(IntPtr mod, string dll, Dictionary<string, Delegate> hooks)
        {
            int b = mod.ToInt32();
            int nt = b + Marshal.ReadInt32(mod, 0x3C);
            int impRva = Marshal.ReadInt32(new IntPtr(nt + 128));
            if (impRva == 0) return 0;
            int count = 0;
            for (int d = b + impRva; ; d += 20)
            {
                int oft = Marshal.ReadInt32(new IntPtr(d)), nameRva = Marshal.ReadInt32(new IntPtr(d + 12)), ft = Marshal.ReadInt32(new IntPtr(d + 16));
                if (nameRva == 0) break;
                string name = Marshal.PtrToStringAnsi(new IntPtr(b + nameRva));
                if (!string.Equals(name, dll, StringComparison.OrdinalIgnoreCase)) continue;
                int names = b + (oft != 0 ? oft : ft);
                for (int i = 0; ; i++)
                {
                    int t = Marshal.ReadInt32(new IntPtr(names + i * 4));
                    if (t == 0) break;
                    if (t < 0) continue; // Ordinal
                    string fn = Marshal.PtrToStringAnsi(new IntPtr(b + t + 2));
                    Delegate h;
                    if (!hooks.TryGetValue(fn, out h)) continue;
                    IntPtr slot = new IntPtr(b + ft + i * 4);
                    if (fn == "EnumDisplaySettingsA") origEnumDisplaySettingsA = Marshal.ReadIntPtr(slot);
                    uint old;
                    N.VirtualProtect(slot, new UIntPtr(4), 0x04, out old);
                    Marshal.WriteIntPtr(slot, Marshal.GetFunctionPointerForDelegate(h));
                    N.VirtualProtect(slot, new UIntPtr(4), old, out old);
                    count++;
                }
            }
            return count;
        }


        // ---- Breitbild: verbreiterte UI-Grafiken ----
        // Die Hintergrundleiste der Kataloge (PanelBack.bmp, 804 px) ist fuer 1024x768 gemacht. Bei breiteren
        // Spielaufloesungen zeigt der Katalog mehr Spalten; ohne breitere Leiste stehen sie auf dem Rasen.
        // Der Wrapper liefert dann eine passend verbreiterte Kopie aus SimsWrap_Cache\ aus.
        static int GameWidth()
        {
            if (modeSet) return vw;
            // Vom Starter gesetzt, wenn er die Breitbild-Aufloesung erfolgreich eingetragen hat
            string g = Environment.GetEnvironmentVariable("SIMSWRAP_GAMERES");
            int x, w;
            if (g != null && (x = g.IndexOf('x')) > 0 && int.TryParse(g.Substring(0, x), out w)) return w;
            return 1024;
        }

        static IntPtr Hk_CreateFileA(IntPtr name, uint acc, uint share, IntPtr sa, uint disp, uint fl, IntPtr tmpl)
        {
            try
            {
                string p = name != IntPtr.Zero ? Marshal.PtrToStringAnsi(name) : null;
                if (p != null && p.EndsWith("PanelBack.bmp", StringComparison.OrdinalIgnoreCase))
                {
                    int gw = GameWidth();
                    if (gw > 1024)
                    {
                        string alt = WidePanelBack(p, gw);
                        if (alt != null)
                        {
                            L.Lim("wideui", 5, "Breitbild-UI: " + p + " -> " + alt);
                            return N.CreateFileAStr(alt, acc, share, sa, disp, fl, tmpl);
                        }
                    }
                }
            }
            catch (Exception e) { L.Lim("wideuiErr", 3, "Breitbild-UI: " + e.Message); }
            return N.CreateFileA(name, acc, share, sa, disp, fl, tmpl);
        }

        // Verbreitert die Leiste um (Spielbreite - 1024) Bildpunkte. Unterstuetzt 8-Bit-RLE8 sowie unkomprimierte
        // 8/16/24/32-Bit-BMPs; bei allem anderen bleibt das Original (Rueckgabe null).
        static string WidePanelBack(string src, int gameW)
        {
            string full = Path.IsPathRooted(src) ? src : Path.Combine(Environment.CurrentDirectory, src);
            if (!File.Exists(full)) return null;
            byte[] d = File.ReadAllBytes(full);
            if (d.Length < 54 || d[0] != (byte)'B' || d[1] != (byte)'M') return null;
            int off = BitConverter.ToInt32(d, 10);
            int w = BitConverter.ToInt32(d, 18), h = BitConverter.ToInt32(d, 22);
            int bpp = BitConverter.ToInt16(d, 28), comp = BitConverter.ToInt32(d, 30);
            int newW = w + (gameW - 1024);
            if (newW <= w || w < 8) return null;
            string dir = Path.Combine(wrapDir ?? Environment.CurrentDirectory, "SimsWrap_Cache");
            string dst = Path.Combine(dir, Path.GetFileNameWithoutExtension(full) + "_" + newW + "_v2.bmp");
            if (File.Exists(dst) && File.GetLastWriteTimeUtc(dst) >= File.GetLastWriteTimeUtc(full)) return dst;
            int ah = Math.Abs(h), cut = w * 3 / 4, extra = newW - w;
            byte[] outb;
            if (comp == 0 && (bpp == 8 || bpp == 16 || bpp == 24 || bpp == 32))
            {
                // Unkomprimiert: Zeilen direkt verbreitern
                int bp = bpp / 8, stride = (w * bp + 3) & ~3, nstride = (newW * bp + 3) & ~3;
                if (off + stride * ah > d.Length) return null;
                outb = new byte[off + nstride * ah];
                Array.Copy(d, 0, outb, 0, off);
                for (int y = 0; y < ah; y++)
                    for (int x = 0; x < newW; x++)
                    {
                        int sx = x < cut ? x : x < cut + extra ? cut : x - extra;
                        Array.Copy(d, off + y * stride + sx * bp, outb, off + y * nstride + x * bp, bp);
                    }
                BitConverter.GetBytes(nstride * ah).CopyTo(outb, 34);
            }
            else if (comp == 1 && bpp == 8)
            {
                outb = WidenRle8(d, off, w, ah, newW, cut);
                if (outb == null) return null;
            }
            else return null;
            BitConverter.GetBytes(outb.Length).CopyTo(outb, 2);
            BitConverter.GetBytes(newW).CopyTo(outb, 18);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(dst, outb);
            L.W(string.Format("Breitbild-UI: {0} ({1}x{2}, {3} Bit, comp={4}) -> {5} ({6}x{2})", Path.GetFileName(full), w, h, bpp, comp, dst, newW));
            return dst;
        }

        static byte[] WidenRle8(byte[] d, int off, int w, int ah, int newW, int cut)
        {
            // 1. Bildpunkte auslesen
            var px = new byte[ah, w];
            {
                int i = off, x = 0, y = 0;
                while (i + 1 < d.Length && y < ah)
                {
                    int c = d[i++], v = d[i++];
                    if (c > 0) { for (int k = 0; k < c && x < w; k++) px[y, x++] = (byte)v; }
                    else if (v == 0) { x = 0; y++; }
                    else if (v == 1) break;
                    else if (v == 2) { x += d[i++]; y += d[i++]; }
                    else { for (int k = 0; k < v; k++) { if (x < w) px[y, x++] = d[i]; i++; } if ((v & 1) != 0) i++; }
                }
            }
            // 2. Verbreitern: die Spalte bei 3/4 der Breite wiederholen (dort ist die Leiste einfarbig)
            int extra = newW - w;
            var o = new byte[ah, newW];
            for (int y = 0; y < ah; y++)
                for (int x = 0; x < newW; x++)
                    o[y, x] = px[y, x < cut ? x : x < cut + extra ? cut : x - extra];
            // 3. Als RLE8 speichern wie das Original (gleiche Palette, gleiche Zeilenreihenfolge)
            var rle = new List<byte>();
            for (int y = 0; y < ah; y++)
            {
                for (int x = 0; x < newW; )
                {
                    byte v = o[y, x]; int n = 1;
                    while (x + n < newW && n < 255 && o[y, x + n] == v) n++;
                    rle.Add((byte)n); rle.Add(v); x += n;
                }
                rle.Add(0); rle.Add(y == ah - 1 ? (byte)1 : (byte)0);
            }
            var outb = new byte[off + rle.Count];
            Array.Copy(d, 0, outb, 0, off);
            rle.CopyTo(outb, off);
            BitConverter.GetBytes(rle.Count).CopyTo(outb, 34);
            return outb;
        }

        // Vom Spiel selbst gepostete Mausnachrichten tragen bereits Spielkoordinaten (1024x768).
        // Sie werden markiert, damit die Fensterprozedur sie nicht ein zweites Mal umrechnet.
        const int SELF_POSTED = 0x10000000;
        static int cPosted;
        static int Hk_PostMessageA(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (emu && h == hwnd && ((m >= 0x200 && m <= 0x209) || (m >= 0x20B && m <= 0x20D)))
            {
                cPosted++;
                L.Lim("post", 10, string.Format("Spiel postet Mausnachricht 0x{0:X} bei {1},{2}", m, (short)(l.ToInt32() & 0xFFFF), (short)(l.ToInt32() >> 16)));
                w = new IntPtr(w.ToInt32() | SELF_POSTED);
                if (m == 0x200) Trace("Post", (short)(l.ToInt32() & 0xFFFF), (short)(l.ToInt32() >> 16));
            }
            return N.PostMessageA(h, m, w, l) ? 1 : 0;
        }

        // Diagnose: liegt "SimsWrap_maustrace.anf" im Spielordner, werden die naechsten 400
        // Mauspositionen, die das Spiel sieht (Quelle + Koordinate), protokolliert.
        static int traceLeft, traceCheck;
        static void Trace(string src, int x, int y)
        {
            if (traceLeft <= 0) return;
            traceLeft--;
            L.W(string.Format("MT {0,-6} {1,4},{2,4}", src, x, y));
        }
        static void TraceCheck()
        {
            if (++traceCheck % 30 != 0) return;
            try { string f = Path.Combine(wrapDir, "SimsWrap_maustrace.anf"); if (File.Exists(f)) { File.Delete(f); traceLeft = 400; L.W("Maus-Aufzeichnung gestartet"); } } catch { }
        }
        static int gcpCount;
        static int Hk_GetCursorPos(IntPtr p)
        {
            L.Lim("hk_gcp", 3, "Spiel: GetCursorPos");
            cGetCur++;
            POINT pt;
            if (!N.GetCursorPos(out pt)) return 0;
            if (emu && hwnd != IntPtr.Zero)
            {
                try { N.ScreenToClient(hwnd, ref pt); ClientToVirtual(ref pt.x, ref pt.y); } catch { }
                Trace("GetPos", pt.x, pt.y);
                if (++gcpCount % 600 == 0) L.Lim("gcp2", 20, "GetCursorPos -> Spiel " + pt.x + "," + pt.y);
            }
            Marshal.WriteInt32(p, 0, pt.x); Marshal.WriteInt32(p, 4, pt.y);
            return 1;
        }
        static int Hk_SetCursorPos(int x, int y)
        {
            cSetCur++; L.Lim("setcur", 10, "Spiel: SetCursorPos(" + x + "," + y + ")");
            if (emu && hwnd != IntPtr.Zero)
            {
                VirtualToClient(ref x, ref y);
                var pt = new POINT { x = x, y = y };
                N.ClientToScreen(hwnd, ref pt);
                return N.SetCursorPos(pt.x, pt.y) ? 1 : 0;
            }
            return N.SetCursorPos(x, y) ? 1 : 0;
        }
        static int Hk_ClientToScreen(IntPtr h, IntPtr p)
        {
            L.Lim("hk_c2s", 3, "Spiel: ClientToScreen");
            if (emu && h == hwnd) return 1;
            var pt = new POINT { x = Marshal.ReadInt32(p), y = Marshal.ReadInt32(p, 4) };
            bool r = N.ClientToScreen(h, ref pt);
            Marshal.WriteInt32(p, 0, pt.x); Marshal.WriteInt32(p, 4, pt.y);
            return r ? 1 : 0;
        }
        static int Hk_ScreenToClient(IntPtr h, IntPtr p)
        {
            L.Lim("hk_s2c", 3, "Spiel: ScreenToClient");
            if (emu && h == hwnd) return 1;
            var pt = new POINT { x = Marshal.ReadInt32(p), y = Marshal.ReadInt32(p, 4) };
            bool r = N.ScreenToClient(h, ref pt);
            Marshal.WriteInt32(p, 0, pt.x); Marshal.WriteInt32(p, 4, pt.y);
            return r ? 1 : 0;
        }
        static void WriteRect(IntPtr p, int l, int t, int r, int b)
        {
            Marshal.WriteInt32(p, 0, l); Marshal.WriteInt32(p, 4, t); Marshal.WriteInt32(p, 8, r); Marshal.WriteInt32(p, 12, b);
        }
        static int Hk_GetClientRect(IntPtr h, IntPtr p)
        {
            L.Lim("hk_gcr", 5, "Spiel: GetClientRect(0x" + h.ToString("X") + ")" + (emu && h == hwnd ? " -> virtuell" : ""));
            if (emu && h == hwnd) { WriteRect(p, 0, 0, vw, vh); return 1; }
            RECT r; bool ok = N.GetClientRect(h, out r); WriteRect(p, r.left, r.top, r.right, r.bottom); return ok ? 1 : 0;
        }
        static int Hk_GetWindowRect(IntPtr h, IntPtr p)
        {
            L.Lim("hk_gwr", 5, "Spiel: GetWindowRect(0x" + h.ToString("X") + ")");
            if (emu && h == hwnd) { WriteRect(p, 0, 0, vw, vh); return 1; }
            RECT r; bool ok = N.GetWindowRect(h, out r); WriteRect(p, r.left, r.top, r.right, r.bottom); return ok ? 1 : 0;
        }
        static int Hk_GetSystemMetrics(int i)
        {
            L.Lim("hk_gsm" + i, 3, "Spiel: GetSystemMetrics(" + i + ") -> " + N.GetSystemMetrics(i));
            if (emu && modeSet) { if (i == 0) return vw; if (i == 1) return vh; }
            return N.GetSystemMetrics(i);
        }
        static int Hk_ChangeDisplaySettingsA(IntPtr dm, int fl)
        {
            L.Lim("cds", 5, "ChangeDisplaySettingsA vom Spiel -> ignoriert");
            return 0; // DISP_CHANGE_SUCCESSFUL
        }
        static int Hk_EnumDisplaySettingsA(IntPtr dev, int n, IntPtr dm)
        {
            int r = Fn<D3>(origEnumDisplaySettingsA)(dev, new IntPtr(n), dm);
            if (r != 0 && n == -1 && emu && modeSet)
            {
                Marshal.WriteInt32(dm, 104, vbpp);
                Marshal.WriteInt32(dm, 108, vw);
                Marshal.WriteInt32(dm, 112, vh);
            }
            if (n < 0 || n < 3) L.Lim("eds", 10, string.Format("EnumDisplaySettingsA({0}) -> {1} ({2}x{3}x{4})", n, r, Marshal.ReadInt32(dm, 108), Marshal.ReadInt32(dm, 112), Marshal.ReadInt32(dm, 104)));
            return r;
        }
        static int Hk_SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f)
        {
            L.Lim("hk_swp_all", 8, string.Format("Spiel: SetWindowPos(0x{0:X}, {1},{2} {3}x{4}, f=0x{5:X})", h, x, y, cx, cy, f));
            if (emu && h == hwnd)
            {
                L.Lim("swp", 5, string.Format("Spiel: SetWindowPos {0},{1} {2}x{3} f=0x{4:X} -> Groesse/Pos ignoriert", x, y, cx, cy, f));
                f |= 0x0001 | 0x0002 | 0x0004; // NOSIZE | NOMOVE | NOZORDER
                return N.SetWindowPos(h, after, x, y, cx, cy, f) ? 1 : 0;
            }
            return N.SetWindowPos(h, after, x, y, cx, cy, f) ? 1 : 0;
        }
        [DllImport("user32")] static extern bool MoveWindow(IntPtr h, int x, int y, int cx, int cy, bool rep);
        static int Hk_MoveWindow(IntPtr h, int x, int y, int cx, int cy, int rep)
        {
            if (emu && h == hwnd) { L.Lim("mw", 5, "Spiel: MoveWindow ignoriert"); return 1; }
            return MoveWindow(h, x, y, cx, cy, rep != 0) ? 1 : 0;
        }
        static int Hk_SetWindowLongA(IntPtr h, int i, int v)
        {
            L.Lim("hk_swl" + i, 5, string.Format("Spiel: SetWindowLongA(0x{0:X}, {1}, 0x{2:X})", h, i, v));
            if (emu && h == hwnd)
            {
                if (i == -4) { IntPtr prev = origWndProc; origWndProc = new IntPtr(v); L.W("Spiel setzt WndProc neu -> umgeleitet"); return prev.ToInt32(); }
                if (i == -16 || i == -20) { L.Lim("swl", 5, "Spiel: SetWindowLong(" + i + ", 0x" + v.ToString("X") + ") ignoriert"); return N.GetWindowLongA(h, i); }
            }
            return N.SetWindowLongA(h, i, v);
        }
        // ======================================================================
        // Absturz-Rekorder: bei Zugriffsverletzung im Spielcode Register + Aufrufkette protokollieren
        // ======================================================================
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int VehD(IntPtr ep);
        [DllImport("kernel32")] static extern IntPtr AddVectoredExceptionHandler(uint first, VehD h);
        static VehD vehDelegate;
        static int vehCount, excCount, exeLo = 0x401000, exeHi = 0x5B3000;
        static void InstallCrashLogger()
        {
            try
            {
                int b = N.GetModuleHandleA(IntPtr.Zero).ToInt32();
                int nt = b + Marshal.ReadInt32(new IntPtr(b + 0x3C));
                exeLo = b + 0x1000; exeHi = b + Marshal.ReadInt32(new IntPtr(nt + 0x50));
            }
            catch { }
            try { vehDelegate = Veh; AddVectoredExceptionHandler(1, vehDelegate); } catch (Exception e) { L.W("VEH: " + e.Message); }
        }
        static int Veh(IntPtr ep)
        {
            try
            {
                IntPtr er = Marshal.ReadIntPtr(ep, 0), ctx = Marshal.ReadIntPtr(ep, 4);
                uint code = (uint)Marshal.ReadInt32(er, 0);
                int addr = Marshal.ReadInt32(er, 12);
                if (code != 0xC0000005 && code > 0xFFFF && code != 0xE06D7363 && code != 0x406D1388 && code != 0x40010006 && code != 0x4001000A && excCount < 15)
                {
                    excCount++;
                    int esp0 = Marshal.ReadInt32(ctx, 196);
                    var sb0 = new StringBuilder();
                    for (int i = 0; i < 300; i++)
                    {
                        int v = Marshal.ReadInt32(new IntPtr(esp0 + i * 4));
                        if (v >= exeLo && v < exeHi) sb0.AppendFormat(" {0:X}", v);
                    }
                    L.W(string.Format("Ausnahme 0x{0:X8} bei 0x{1:X8}, Spiel-Adressen auf dem Stack:{2}", code, addr, sb0));
                }
                if (code == 0xC0000005 && addr >= exeLo && addr < exeHi && vehCount < 3)
                {
                    vehCount++;
                    L.W(string.Format("ABSTURZ (Zugriffsverletzung) bei 0x{0:X8}, Zugriff {1} auf 0x{2:X8}", addr, Marshal.ReadInt32(er, 20) == 0 ? "lesend" : "schreibend", Marshal.ReadInt32(er, 24)));
                    L.W(string.Format("  EAX={0:X8} EBX={1:X8} ECX={2:X8} EDX={3:X8} ESI={4:X8} EDI={5:X8} EBP={6:X8} ESP={7:X8}",
                        Marshal.ReadInt32(ctx, 176), Marshal.ReadInt32(ctx, 164), Marshal.ReadInt32(ctx, 172), Marshal.ReadInt32(ctx, 168),
                        Marshal.ReadInt32(ctx, 160), Marshal.ReadInt32(ctx, 156), Marshal.ReadInt32(ctx, 180), Marshal.ReadInt32(ctx, 196)));
                    int esp = Marshal.ReadInt32(ctx, 196);
                    var sb = new StringBuilder("  moegliche Ruecksprungadressen:");
                    for (int i = 0; i < 400; i++)
                    {
                        int v = Marshal.ReadInt32(new IntPtr(esp + i * 4));
                        if (v >= exeLo && v < exeHi) sb.AppendFormat(" {0:X}", v);
                    }
                    L.W(sb.ToString());
                }
            }
            catch { }
            return 0; // EXCEPTION_CONTINUE_SEARCH
        }
    }
}
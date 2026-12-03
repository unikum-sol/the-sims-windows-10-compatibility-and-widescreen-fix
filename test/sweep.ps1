# SPDX-License-Identifier: AGPL-3.0-or-later
param([int]$x0 = 700, [int]$y = 600, [int]$steps = 300, [int]$ms = 8)
Add-Type @"
using System; using System.Runtime.InteropServices; using System.Threading;
public static class SW { [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); [DllImport("winmm.dll")] public static extern int timeBeginPeriod(int p);
 public static void Run(int x0, int y, int steps, int ms) { SetProcessDPIAware(); timeBeginPeriod(1); for (int i = 0; i < steps; i++) { SetCursorPos(x0 + i, y); Thread.Sleep(ms); } } }
"@
[SW]::Run($x0, $y, $steps, $ms)

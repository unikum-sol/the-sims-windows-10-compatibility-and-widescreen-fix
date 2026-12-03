// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// Build helper: writes the program icon (the logo from SimsUi.cs) as an .ico file.
using System.IO;

static class MakeIcon
{
    static int Main(string[] args)
    {
        if (args.Length < 1) return 1;
        File.WriteAllBytes(args[0], SimsTheme.IconBytes(16, 20, 24, 32, 40, 48, 64, 256));
        return 0;
    }
}

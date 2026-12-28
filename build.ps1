# SPDX-License-Identifier: AGPL-3.0-or-later
# Builds SimsWrap.dll (C#), ddraw.dll (IL exports), the launcher, the setup and the test program.
# Needs only the .NET Framework 4.x that ships with Windows 10.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw   = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'
$csc  = Join-Path $fw 'csc.exe'
$ilasm = Join-Path $fw 'ilasm.exe'
$bin  = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null

& $csc /nologo /target:library /platform:x86 /unsafe /optimize+ /out:"$bin\SimsWrap.dll" "$root\src\SimsWrap.cs"
if ($LASTEXITCODE) { throw 'SimsWrap.dll failed' }

Push-Location $bin
try {
    & $ilasm /nologo /quiet /dll /output:"$bin\ddraw.dll" "$root\src\ddraw.il"
    if ($LASTEXITCODE) { throw 'ddraw.dll failed' }
} finally { Pop-Location }

# Own program icon, drawn from the logo in SimsUi.cs (no icon of the game is used)
$icon = "$bin\SimsWrap.ico"
$mk = "$bin\MakeIcon.exe"
& $csc /nologo /target:exe /platform:x86 /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"$mk" "$root\src\MakeIcon.cs" "$root\src\SimsUi.cs"
if ($LASTEXITCODE) { throw 'MakeIcon failed' }
& $mk "$icon"
if ($LASTEXITCODE) { throw 'Icon failed' }
Remove-Item $mk
$extra = @("/win32icon:$icon")
& $csc /nologo /target:winexe /platform:x86 /optimize+ @extra /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /out:"$bin\Die Sims Starter.exe" "$root\src\Starter.cs" "$root\src\StartWatch.cs" "$root\src\StartRepair.cs" "$root\src\StartUpdate.cs" "$root\src\Release.cs" "$root\src\Replaced.cs" "$root\src\GameCheck.cs" "$root\src\GameRepair.cs" "$root\src\SimsUi.cs"
if ($LASTEXITCODE) { throw 'Launcher failed' }

# Setup: carries the built files, README and LICENSE as embedded resources
$res = @("/resource:$bin\ddraw.dll,ddraw.dll", "/resource:$bin\SimsWrap.dll,SimsWrap.dll", "/resource:$bin\Die Sims Starter.exe,Starter.exe")
foreach ($f in 'README.md', 'LICENSE') {
    if (-not (Test-Path "$root\$f")) { throw "$f missing" }
    $res += "/resource:$root\$f,$f"
}
& $csc /nologo /target:winexe /platform:x86 /optimize+ @extra @res /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"$bin\SimsWrap-Setup.exe" "$root\src\Installer.cs" "$root\src\Replaced.cs" "$root\src\GameCheck.cs" "$root\src\GameRepair.cs" "$root\src\SimsUi.cs"
if ($LASTEXITCODE) { throw 'Setup failed' }

# The launcher compares these versions when it updates itself, so they must be the same everywhere
$versions = @('SimsWrap.dll', 'Die Sims Starter.exe', 'SimsWrap-Setup.exe' | ForEach-Object { (Get-Item "$bin\$_").VersionInfo.FileVersion })
$versions += 'Die Sims Starter.exe', 'SimsWrap-Setup.exe' | ForEach-Object { [Reflection.AssemblyName]::GetAssemblyName("$bin\$_").Version.ToString() }
if (@($versions | Select-Object -Unique).Count -ne 1) { throw "Different versions: $versions" }

if (Test-Path "$root\test\DDTest.cs") {
    & $csc /nologo /target:winexe /platform:x86 /unsafe /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"$root\test\DDTest.exe" "$root\test\DDTest.cs"
    if ($LASTEXITCODE) { throw 'Test program failed' }
}
Write-Host 'Build OK'

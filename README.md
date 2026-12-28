<a id="english"></a>

# The Sims – Windows 10 Compatibility & Widescreen Fix (16:9 / 16:10 / 21:9)

**English** · [Deutsch](#deutsch)

**Makes The Sims (2000) run again on Windows 10.** Out of the box, the game no longer starts on Windows 10 – this project fixes that. Also tested on Windows 11 26H2, where it works as well.
It consists of a DirectDraw wrapper, a settings launcher and a setup program. The game runs in borderless fullscreen or in a window, scaled to modern monitor resolutions and, if you like, in **16:9, 16:10 or 21:9**.

**Only for the original version of The Sims from 2000 (CD).** This fix will most likely not work with *The Sims: Legacy Collection*, the new release from 2025 (see [Compatibility](#compatibility)).

> **Note:** This is an unofficial fan project. It is not affiliated with Electronic Arts or Maxis.
> "The Sims" ("Die Sims") is a trademark of Electronic Arts Inc.
> This repository contains **no game files**. You need your own, legally obtained copy of the game.

## Screenshots

All pictures were taken with this fix on Windows 10.

**Same house, same zoom level – original 4:3 compared with widescreen:**

| 4:3 – 1024×768 (original) | 16:9 – 1920×1080 |
|---|---|
| <img src="docs/screenshots/game-4x3-1024x768.jpg" alt="The Sims at 1024x768 (4:3)" width="400"> | <img src="docs/screenshots/game-16x9-1920x1080.jpg" alt="The Sims at 1920x1080 (16:9)" width="400"> |

**21:9 – 2048×864** (the widest picture the game can draw; it is scaled up to the monitor):

<img src="docs/screenshots/game-21x9-2048x864.jpg" alt="The Sims at 2048x864 (21:9)" width="820">

| Buy mode with the widened catalog bar (16:9) | One zoom level further out (16:9) |
|---|---|
| <img src="docs/screenshots/game-16x9-buy-mode.jpg" alt="Buy mode at 1920x1080" width="400"> | <img src="docs/screenshots/game-16x9-zoomed-out.jpg" alt="Zoomed out at 1920x1080" width="400"> |

**Launcher and setup:**

| Launcher | Choosing the game resolution |
|---|---|
| <img src="docs/screenshots/launcher-en.png" alt="Launcher" width="400"> | <img src="docs/screenshots/launcher-resolutions-en.png" alt="Launcher with the list of game resolutions" width="400"> |

| Setup | Setup after installing |
|---|---|
| <img src="docs/screenshots/setup-en.png" alt="Setup" width="400"> | <img src="docs/screenshots/setup-installed-en.png" alt="Setup after installing" width="400"> |

"Save" in the launcher offers a desktop shortcut for the chosen resolution:

<img src="docs/screenshots/launcher-shortcut-en.png" alt="Question about the desktop shortcut" width="430">

When there is a new version, the launcher shows what has changed (example):

<img src="docs/screenshots/launcher-update-en.png" alt="Window that offers an update" width="430">

<sub>Game screenshots: The Sims © Electronic Arts Inc. They are shown only to illustrate what this fix does.</sub>

## What it does

- **ddraw.dll + SimsWrap.dll** replace DirectDraw for the game:
  - The game believes it runs exclusively at 800×600 or 1024×768 with 16-bit colour.
  - In reality it runs in a normal window. The picture is scaled, and the desktop resolution stays unchanged.
  - Mouse coordinates are converted to match.
  - Several Windows 10 problems are worked around: reset DirectDraw function tables, Direct3D imports from ddraw.dll and 32-bit surfaces.
- **Die Sims Starter.exe** is a settings launcher. There you choose:
  - display mode, monitor and resolution;
  - scaling, image filter and frame rate limit;
  - the internal game resolution.

  Before it starts the game, the launcher checks the files in the game folder. It also makes sure that the game can save and that its sound stays on. It then stays open until the game window appears. If the game does not start, it names the likely cause and writes an error report (see [Troubleshooting](#troubleshooting)).

  It also finds new versions of this fix and installs them when you click (see [Updates](#updates)).

  When you click **Save**, the launcher offers to create a desktop shortcut named after the resolution, for example **The Sims 1920x1080**. It starts the game straight away with exactly these settings, without opening the launcher. Each shortcut keeps its own settings (`SimsWrap_Profile_<resolution>.ini`), so later changes in the launcher do not affect it.
- **Widescreen:** The game only knows 800×600 and 1024×768. The launcher offers 16:9 (1280×720 to 1920×1080), 16:10 (1280×800 to 1920×1200) and 21:9 (1720×720, 1920×800, 2048×864).
  - The launcher searches Sims.exe for the place where 1024×768 is set.
  - It starts the game suspended and replaces the two values **in memory only**. The exe file is never modified.
  - The wrapper widens the catalog bar in buy, build and live mode at runtime from the original graphic. The result is stored in `SimsWrap_Cache`.
- **SimsWrap-Setup.exe** is a graphical installer. It copies all files into your game folder.
- **English and German:** The launcher and the setup speak both languages. They follow the language of Windows, and the switch at the top right changes it at any time. The launcher remembers your choice.

## Installation

1. **Replace `Sims.exe` first.** The original CD version is protected by SafeDisc, which Windows 10 cannot run (see [Compatibility](#compatibility)). So the game needs a `Sims.exe` **without SafeDisc**:
   - Back up the original `Sims.exe` in the game folder, for example by renaming it to `Sims.exe.original`.
   - Copy the SafeDisc-free `Sims.exe` into the game folder, overwriting the old one. It must match your game version and language.
   - If you have it in an archive (ZIP or self-extracting), unpack the archive first, for example with 7-Zip. Renaming the archive to `Sims.exe` does not work, and old self-extracting archives do not start on 64-bit Windows.
   - Known to work: the German `Sims.exe` (build of 06.01.2000) with a size of 2,166,784 bytes and this SHA-256 checksum. Other versions and languages have a different one.
     ```
     4D523452BC70DDD11D1E691B2E06647EABA5397CAF15A949C458B8EABB2E38CC
     ```
     To check your file, open PowerShell in the game folder and run `Get-FileHash Sims.exe`.
   - This project does **not** provide such a file. Check whether you may use it where you live: in some countries, for example Germany, bypassing copy protection is restricted.
   - Without this step the game will not start, even with the wrapper installed.
2. Download **SimsWrap-Setup.exe** from the [latest release](https://github.com/unikum-sol/the-sims-windows-10-compatibility-and-widescreen-fix/releases/latest) and run it.
3. Choose the game folder (the folder that contains `Sims.exe`). Setup suggests the folder from the original installation if it finds one.
4. Click **Install**. Setup:
   - copies `ddraw.dll`, `SimsWrap.dll`, `Die Sims Starter.exe`, this guide and the licence;
   - backs up a different `ddraw.dll` that is already there;
   - in a protected folder, for example under `C:\Program Files`, makes `UserData` (the savegames) and `Music` writable for the users of this PC so that the game can save. Everything else stays protected;
   - adds an empty file `Music\sims.wve` if the music is missing, because the game would otherwise switch off all sound;
   - creates a desktop shortcut if you want one.
5. Always start the game with **Die Sims Starter.exe** or the desktop shortcut.

**Update:** the launcher tells you when there is a new version (see [Updates](#updates)). Your settings are kept.

**Uninstall:** run Setup, choose the game folder and click **Uninstall**. A previously backed-up `ddraw.dll` is restored. The launcher's desktop shortcuts and their settings files are removed as well. `UserData` and `Music` stay writable, and copied music and backups of savegames are kept.

**Command line (optional):** `SimsWrap-Setup.exe /dir "C:\Games\The Sims" /install /quiet`
(also `/uninstall`, `/noshortcut` and `/language en` or `/language de`).

If the game folder needs administrator rights, for example under `C:\Program Files`, Setup offers to restart as administrator. The launcher does not need administrator rights: it then keeps its settings in `%LOCALAPPDATA%\SimsWrap`. It only asks for them if `UserData` or `Music` still have to be made writable, or to install an update.

## Updates

Since version 1.1.0, the launcher finds new versions by itself:

- Once a week, when it starts, it asks GitHub for the latest release. If there is a new version, a window shows what has changed.
- Nothing is installed until you click **Update now**. With **Later** everything stays as it is, and a green button in the launcher reminds you.
- The update takes a few seconds. After that the launcher opens again. Your settings and savegames are kept.
- The button **Updates** in the launcher searches right away. There you can also choose how often it searches: at every start, daily, weekly, monthly or never.
- If you start the game with a desktop shortcut, the search runs in the background. The launcher then shows a new version once, before the next start of the game.

The game must be closed during an update. If the game folder is protected, Windows asks for administrator rights.

**What is checked:** the launcher only downloads the Setup of this project from GitHub and compares its SHA-256 checksum with the one that GitHub states. If they do not match, nothing is changed. If the new version does not start, the launcher puts the old one back.

**What is sent:** only the request to GitHub, with the name and version of the program (`SimsWrap/1.2.0`). As with every website, GitHub sees your IP address.

**By hand:** download the new Setup from the [latest release](https://github.com/unikum-sol/the-sims-windows-10-compatibility-and-widescreen-fix/releases/latest), run it and click **Install**. Versions before 1.1.0 cannot search for updates, so this is the way from there to a newer version.

## Building

Needs only the .NET Framework 4.x that ships with Windows 10:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The results are placed in `bin\`. `SimsWrap-Setup.exe` already contains all other files.

## Compatibility

- **Original version only:** This fix is made for the original game from 2000. It has not been tested with *The Sims: Legacy Collection*, the new release from 2025, and will most likely not work there. That version draws its picture with Vulkan. The original uses DirectDraw, and that is the part the wrapper replaces. According to EA, the Legacy Collection runs on Windows 10 and 11 by itself and supports widescreen.
- Developed and tested with the German version of the base game (build of 06.01.2000) on Windows 10 22H2. Also tested on Windows 11 26H2, where it works as well. A `Sims.exe` without SafeDisc is needed there too.
- The wrapper is not tied to one build of the original game:
  - The widescreen spot is found by pattern search.
  - If it is not found, or if the program code is packed or encrypted, the game starts at 1024×768 without asking.
  - The reason is then written to `SimsWrap.log`.
- **Copy protection:** Windows 10 has blocked the driver of the CD copy protection SafeDisc since 2015. Versions with SafeDisc therefore cannot start on Windows 10 at all. You need a `Sims.exe` without SafeDisc (see installation step 1). This project does not solve that and provides no such file.
- Expansion packs, older collections such as the *Complete Collection* and other language versions are untested. Reports are welcome, preferably as an issue.
- The neighbourhood and family screens are fixed 800×600 graphics and have borders in widescreen.
- The game cannot draw wider than 2048 pixels internally (a Direct3D limit built into Sims.exe). On 21:9 monitors such as 2560×1080 or 3440×1440, choose 2048×864; the wrapper scales it up to the monitor. If `SimsWrap.ini` asks for a wider resolution, the launcher reduces it to 2048 pixels wide with the same aspect ratio.
- At the farthest zoom level the game only draws the area around the lot (about 1700 pixels wide). At wider resolutions there are black bars on the left and right there; one zoom level closer, the picture is full.

## Troubleshooting

**The game does not start after clicking "Play".** Up to version 1.0.2 the launcher simply closed, even if the game had quit right away. Now it shows a message. Possible causes:

- `Sims.exe` still has the SafeDisc copy protection. Launcher and Setup point this out (see [Installation](#installation), step 1).
- `Sims.exe` is not the game at all, for example a renamed archive, an old 16-bit program or an incomplete copy. Windows then reports an unsupported 16-bit application or an incompatible version. Launcher and Setup point this out as well.
- `SimsWrap.dll` or `ddraw.dll` is missing or locked, for example by a virus scanner. Release the file there and run Setup again.
- Files of the game are missing, or the game has crashed.

**No sound at all, not even effects and voices.** The original setup leaves the music on the CD. If the game does not find its music, it switches off all sound. This happens without the CD, and always after an installation over the network, because the game refuses paths such as `\\server\folder`.

- Since version 1.1.0, effects and voices play even without the music.
- To get the music as well, click **Get music…** in the launcher. It copies the `Music` folder (about 195 MB) from the CD, a copy of the CD or the network into the game folder. The game then no longer needs the CD for its music. The button is only shown if the music is missing.

**The game cannot save ("Fehler beim Speichern des Hauses", error saving the house).** The game keeps its savegames in its own folder, in `UserData`. Windows does not let normal users write there if the game is installed under `C:\Program Files`. Sometimes Windows redirects the files to the user profile without telling you, sometimes saving simply fails.

- Run Setup 1.1.0 or later and click **Install**. It makes `UserData` writable. The launcher checks this before every start as well and offers to do the same.
- If Windows has redirected savegames before, they are taken over into the game folder. Files that they replace are backed up in `%LOCALAPPDATA%\SimsWrap`.

The error report `SimsWrap_error_report.txt` contains the Windows version, details of the game files, the settings, the matching entries of the Windows event log and `SimsWrap.log`. It is only saved on your PC and never sent automatically. If you ask for help, please attach it.

- With `Log=1` in `SimsWrap.ini`, the wrapper writes `SimsWrap.log` into the game folder. If that folder is write protected, log and error report are placed in `%LOCALAPPDATA%\SimsWrap`.
- An empty file `SimsWrap_foto.anf` in the game folder saves the current game picture as `SimsWrap_foto.bmp`.
- An empty file `SimsWrap_maustrace.anf` records the next 400 mouse positions in the log.
- Choose "Original fullscreen" in the launcher to switch the wrapper off.

## Licence

Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors.

This program is free software under the **GNU Affero General Public License, version 3 or (at your option) any later version**, see [LICENSE](LICENSE).
It comes with ABSOLUTELY NO WARRANTY. The licence applies only to the code in this repository, not to the game.

---

<a id="deutsch"></a>

# Die Sims – Windows-10-Kompatibilitäts- & Breitbild-Fix (16:9 / 16:10 / 21:9)

[English](#english) · **Deutsch**

**Macht Die Sims (2000) unter Windows 10 wieder lauffähig.** Von Haus aus startet das Spiel unter Windows 10 nicht mehr – dieses Projekt behebt das. Auch unter Windows 11 26H2 getestet, dort funktioniert es ebenfalls.
Es besteht aus einem DirectDraw-Wrapper, einem Einstellungsprogramm und einem Setup. Das Spiel läuft im randlosen Vollbild oder im Fenster, auf moderne Monitorauflösungen skaliert und auf Wunsch in **16:9, 16:10 oder 21:9**.

**Nur für die Original-Version von Die Sims aus dem Jahr 2000 (CD).** Mit *Die Sims: Legacy Collection*, der Neuauflage von 2025, funktioniert dieser Fix sehr wahrscheinlich nicht (siehe [Kompatibilität](#kompatibilität)).

> **Hinweis:** Dies ist ein inoffizielles Fan-Projekt. Es ist nicht mit Electronic Arts oder Maxis verbunden.
> „Die Sims“ („The Sims“) ist eine Marke von Electronic Arts Inc.
> Dieses Repository enthält **keine Spieldateien**. Du brauchst eine eigene, rechtmäßig erworbene Kopie des Spiels.

## Bilder

Alle Bilder entstanden mit diesem Fix unter Windows 10.

**Gleiches Haus, gleiche Zoomstufe – Original 4:3 im Vergleich zu Breitbild:**

| 4:3 – 1024×768 (Original) | 16:9 – 1920×1080 |
|---|---|
| <img src="docs/screenshots/game-4x3-1024x768.jpg" alt="Die Sims mit 1024x768 (4:3)" width="400"> | <img src="docs/screenshots/game-16x9-1920x1080.jpg" alt="Die Sims mit 1920x1080 (16:9)" width="400"> |

**21:9 – 2048×864** (das breiteste Bild, das das Spiel zeichnen kann; es wird auf den Monitor hochskaliert):

<img src="docs/screenshots/game-21x9-2048x864.jpg" alt="Die Sims mit 2048x864 (21:9)" width="820">

| Kaufmodus mit verbreiterter Katalogleiste (16:9) | Eine Zoomstufe weiter weg (16:9) |
|---|---|
| <img src="docs/screenshots/game-16x9-buy-mode.jpg" alt="Kaufmodus mit 1920x1080" width="400"> | <img src="docs/screenshots/game-16x9-zoomed-out.jpg" alt="Weiter herausgezoomt mit 1920x1080" width="400"> |

**Starter und Setup:**

| Starter | Spielauflösung auswählen |
|---|---|
| <img src="docs/screenshots/launcher.png" alt="Starter" width="400"> | <img src="docs/screenshots/launcher-resolutions.png" alt="Starter mit der Liste der Spielauflösungen" width="400"> |

| Setup | Setup nach der Installation |
|---|---|
| <img src="docs/screenshots/setup.png" alt="Setup" width="400"> | <img src="docs/screenshots/setup-installed.png" alt="Setup nach der Installation" width="400"> |

„Speichern“ im Starter bietet eine Desktop-Verknüpfung für die gewählte Auflösung an:

<img src="docs/screenshots/launcher-shortcut.png" alt="Frage nach der Desktop-Verknüpfung" width="430">

Gibt es eine neue Version, zeigt der Starter, was sich geändert hat (Beispiel):

<img src="docs/screenshots/launcher-update.png" alt="Fenster, das ein Update anbietet" width="430">

<sub>Spielbilder: Die Sims © Electronic Arts Inc. Sie zeigen nur, was dieser Fix bewirkt.</sub>

## Was es macht

- **ddraw.dll + SimsWrap.dll** ersetzen DirectDraw für das Spiel:
  - Das Spiel glaubt, es laufe exklusiv in 800×600 oder 1024×768 mit 16 Bit.
  - In Wirklichkeit läuft es in einem normalen Fenster. Das Bild wird skaliert, und die Desktop-Auflösung bleibt unverändert.
  - Mauskoordinaten werden passend umgerechnet.
  - Mehrere Windows-10-Probleme sind umgangen: zurückgesetzte DirectDraw-Funktionstabellen, Direct3D-Importe aus ddraw.dll und 32-Bit-Surfaces.
- **Die Sims Starter.exe** ist ein Einstellungsprogramm. Dort wählst du:
  - Anzeigemodus, Monitor und Auflösung;
  - Skalierung, Bildfilter und Bildratenbegrenzung;
  - die interne Spielauflösung.

  Vor dem Start prüft der Starter die Dateien im Spielordner. Er sorgt auch dafür, dass das Spiel speichern kann und der Ton an bleibt. Danach bleibt er offen, bis das Spielfenster erscheint. Startet das Spiel nicht, nennt er die wahrscheinliche Ursache und schreibt einen Fehlerbericht (siehe [Fehlersuche](#fehlersuche)).

  Außerdem findet er neue Versionen dieses Fixes und installiert sie auf Klick (siehe [Aktualisieren](#aktualisieren)).

  Beim Klick auf **Speichern** bietet der Starter eine Desktop-Verknüpfung an, die nach der Auflösung benannt ist, zum Beispiel **The Sims 1920x1080**. Sie startet das Spiel sofort mit genau diesen Einstellungen, ohne den Starter zu öffnen. Jede Verknüpfung behält ihre eigenen Einstellungen (`SimsWrap_Profile_<Auflösung>.ini`); spätere Änderungen im Starter ändern sie nicht.
- **Breitbild:** Das Spiel kennt nur 800×600 und 1024×768. Der Starter bietet 16:9 (1280×720 bis 1920×1080), 16:10 (1280×800 bis 1920×1200) und 21:9 (1720×720, 1920×800, 2048×864) an.
  - Der Starter sucht in der Sims.exe die Stelle, an der 1024×768 festgelegt wird.
  - Er startet das Spiel angehalten und ersetzt die beiden Werte **nur im Arbeitsspeicher**. Die exe-Datei wird nie verändert.
  - Die Katalogleiste im Kauf-, Bau- und Lebensmodus verbreitert der Wrapper zur Laufzeit aus der Originalgrafik. Das Ergebnis liegt in `SimsWrap_Cache`.
- **SimsWrap-Setup.exe** ist ein grafisches Installationsprogramm. Es kopiert alle Dateien in deinen Spielordner.
- **Deutsch und Englisch:** Starter und Setup gibt es in beiden Sprachen. Sie richten sich nach der Sprache von Windows, und mit dem Schalter oben rechts stellst du sie jederzeit um. Der Starter merkt sich deine Wahl.

## Installation

1. **Zuerst die `Sims.exe` ersetzen.** Die Original-CD-Version ist mit SafeDisc geschützt, und das kann Windows 10 nicht ausführen (siehe [Kompatibilität](#kompatibilität)). Das Spiel braucht deshalb eine `Sims.exe` **ohne SafeDisc**:
   - Die originale `Sims.exe` im Spielordner sichern, zum Beispiel in `Sims.exe.original` umbenennen.
   - Die SafeDisc-freie `Sims.exe` in den Spielordner kopieren und die alte damit überschreiben. Sie muss zu deiner Spielversion und Sprache passen.
   - Liegt sie in einem Archiv (ZIP oder selbstentpackend), das Archiv zuerst entpacken, zum Beispiel mit 7-Zip. Es nur in `Sims.exe` umzubenennen, funktioniert nicht, und alte selbstentpackende Archive starten unter 64-Bit-Windows nicht.
   - Nachweislich funktioniert die deutsche `Sims.exe` (Build vom 06.01.2000) mit 2.166.784 Bytes und dieser SHA-256-Prüfsumme. Andere Versionen und Sprachen haben eine andere.
     ```
     4D523452BC70DDD11D1E691B2E06647EABA5397CAF15A949C458B8EABB2E38CC
     ```
     Zum Prüfen PowerShell im Spielordner öffnen und `Get-FileHash Sims.exe` eingeben.
   - Dieses Projekt stellt eine solche Datei **nicht** bereit. Prüfe, ob du sie bei dir verwenden darfst: In manchen Ländern, zum Beispiel in Deutschland, ist das Umgehen eines Kopierschutzes eingeschränkt.
   - Ohne diesen Schritt startet das Spiel nicht, auch nicht mit installiertem Wrapper.
2. **SimsWrap-Setup.exe** aus dem [neuesten Release](https://github.com/unikum-sol/the-sims-windows-10-compatibility-and-widescreen-fix/releases/latest) herunterladen und starten.
3. Den Spielordner auswählen (den Ordner mit der `Sims.exe`). Das Setup schlägt den Ordner der Originalinstallation vor, wenn es einen findet.
4. Auf **Installieren** klicken. Das Setup:
   - kopiert `ddraw.dll`, `SimsWrap.dll`, `Die Sims Starter.exe`, diese Anleitung und die Lizenz;
   - sichert eine dort schon vorhandene andere `ddraw.dll`;
   - gibt in einem geschützten Ordner, zum Beispiel unter `C:\Programme`, `UserData` (die Spielstände) und `Music` für die Benutzer dieses PCs zum Schreiben frei, damit das Spiel speichern kann. Alles andere bleibt geschützt;
   - legt eine leere Datei `Music\sims.wve` an, wenn die Musik fehlt, weil das Spiel sonst den ganzen Ton abschaltet;
   - legt auf Wunsch eine Verknüpfung auf dem Desktop an.
5. Das Spiel immer über **Die Sims Starter.exe** oder die Desktop-Verknüpfung starten.

**Update:** Der Starter meldet sich, wenn es eine neue Version gibt (siehe [Aktualisieren](#aktualisieren)). Deine Einstellungen bleiben erhalten.

**Deinstallieren:** Das Setup starten, den Spielordner auswählen und auf **Deinstallieren** klicken. Eine zuvor gesicherte `ddraw.dll` wird wiederhergestellt. Die Desktop-Verknüpfungen des Starters und ihre Einstellungsdateien werden ebenfalls entfernt. `UserData` und `Music` bleiben beschreibbar, und kopierte Musik sowie Sicherungen von Spielständen bleiben erhalten.

**Befehlszeile (optional):** `SimsWrap-Setup.exe /dir "C:\Spiele\Die Sims" /install /quiet`
(außerdem `/uninstall`, `/noshortcut` und `/language de` oder `/language en`).

Braucht der Spielordner Administratorrechte, zum Beispiel unter `C:\Programme`, bietet das Setup an, sich als Administrator neu zu starten. Der Starter braucht keine Administratorrechte: Er legt seine Einstellungen dann in `%LOCALAPPDATA%\SimsWrap` ab. Er fragt nur danach, wenn `UserData` oder `Music` noch freigegeben werden müssen oder wenn er ein Update installiert.

## Aktualisieren

Ab Version 1.1.0 findet der Starter neue Versionen selbst:

- Einmal pro Woche fragt er beim Start GitHub nach dem neuesten Release. Gibt es eine neue Version, zeigt ein Fenster, was sich geändert hat.
- Installiert wird erst, wenn du auf **Jetzt aktualisieren** klickst. Bei **Später** bleibt alles, wie es ist, und ein grüner Knopf im Starter erinnert dich daran.
- Das Update dauert wenige Sekunden. Danach öffnet sich der Starter neu. Einstellungen und Spielstände bleiben erhalten.
- Der Knopf **Updates** im Starter sucht sofort. Dort stellst du auch ein, wie oft er von selbst sucht: bei jedem Start, täglich, wöchentlich, monatlich oder nie.
- Startest du das Spiel über eine Desktop-Verknüpfung, läuft die Suche nebenbei. Eine neue Version zeigt der Starter dann einmal, und zwar vor dem nächsten Spielstart.

Während des Updates darf das Spiel nicht laufen. Ist der Spielordner geschützt, fragt Windows nach Administratorrechten.

**Was geprüft wird:** Der Starter lädt nur das Setup dieses Projekts von GitHub und vergleicht dessen SHA-256-Prüfsumme mit der, die GitHub nennt. Stimmen sie nicht überein, wird nichts geändert. Startet die neue Version nicht, holt der Starter die alte zurück.

**Was gesendet wird:** Nur die Anfrage an GitHub mit Name und Version des Programms (`SimsWrap/1.2.0`). Wie bei jeder Webseite sieht GitHub dabei deine IP-Adresse.

**Von Hand:** Das neue Setup aus dem [neuesten Release](https://github.com/unikum-sol/the-sims-windows-10-compatibility-and-widescreen-fix/releases/latest) herunterladen, starten und auf **Installieren** klicken. Versionen vor 1.1.0 können nicht nach Updates suchen, von dort führt nur dieser Weg zu einer neueren Version.

## Bauen

Benötigt nur das .NET Framework 4.x, das bei Windows 10 dabei ist:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Die Ergebnisse landen in `bin\`. `SimsWrap-Setup.exe` enthält bereits alle anderen Dateien.

## Kompatibilität

- **Nur die Original-Version:** Dieser Fix ist für das Original aus dem Jahr 2000 gemacht. Mit *Die Sims: Legacy Collection*, der Neuauflage von 2025, ist er nicht getestet und funktioniert dort sehr wahrscheinlich nicht. Sie zeichnet ihr Bild mit Vulkan. Das Original nutzt DirectDraw, und genau das ersetzt der Wrapper. Laut EA läuft die Legacy Collection von sich aus unter Windows 10 und 11 und unterstützt Breitbild.
- Entwickelt und getestet mit der deutschen Version des Grundspiels (Build vom 06.01.2000) unter Windows 10 22H2. Auch unter Windows 11 26H2 getestet, dort funktioniert es ebenfalls. Eine `Sims.exe` ohne SafeDisc ist auch dort nötig.
- Der Wrapper hängt nicht an einem bestimmten Build des Originals:
  - Die Breitbild-Stelle wird per Mustersuche gefunden.
  - Wird sie nicht gefunden oder ist der Programmcode gepackt bzw. verschlüsselt, startet das Spiel ohne Rückfrage mit 1024×768.
  - Der Grund steht dann in `SimsWrap.log`.
- **Kopierschutz:** Den Treiber des CD-Kopierschutzes SafeDisc blockiert Windows 10 seit 2015. Versionen mit SafeDisc starten deshalb unter Windows 10 grundsätzlich nicht. Du brauchst eine `Sims.exe` ohne SafeDisc (siehe Installation, Schritt 1). Dieses Projekt löst das nicht und stellt keine solche Datei bereit.
- Erweiterungspacks, ältere Sammlungen wie die *Complete Collection* und andere Sprachversionen sind ungetestet. Erfahrungsberichte sind willkommen, gern als Issue.
- Die Nachbarschafts- und Familienbildschirme sind feste 800×600-Grafiken und haben im Breitbild Ränder.
- Breiter als 2048 Pixel kann das Spiel intern nicht zeichnen (eine Direct3D-Grenze in der Sims.exe). Auf 21:9-Monitoren wie 2560×1080 oder 3440×1440 2048×864 wählen; der Wrapper skaliert das auf den Monitor hoch. Verlangt die `SimsWrap.ini` eine breitere Auflösung, verkleinert der Starter sie auf 2048 Pixel Breite mit gleichem Seitenverhältnis.
- In der weitesten Zoomstufe zeichnet das Spiel nur die Umgebung des Grundstücks (etwa 1700 Pixel breit). Bei breiteren Auflösungen bleiben dort links und rechts schwarze Streifen; eine Zoomstufe näher ist das Bild voll.

## Fehlersuche

**Nach dem Klick auf „Spielen“ startet das Spiel nicht.** Bis Version 1.0.2 schloss sich der Starter einfach, auch wenn sich das Spiel sofort wieder beendet hatte. Jetzt zeigt er eine Meldung. Mögliche Ursachen:

- Die `Sims.exe` hat noch den Kopierschutz SafeDisc. Starter und Setup weisen darauf hin (siehe Installation, Schritt 1).
- Die `Sims.exe` ist gar nicht das Spiel, sondern zum Beispiel ein umbenanntes Archiv, ein altes 16-Bit-Programm oder eine unvollständige Kopie. Windows meldet dann eine nicht unterstützte 16-Bit-Anwendung oder eine nicht kompatible Version. Auch darauf weisen Starter und Setup hin.
- `SimsWrap.dll` oder `ddraw.dll` fehlt oder ist gesperrt, zum Beispiel durch einen Virenscanner. Die Datei dort freigeben und das Setup noch einmal ausführen.
- Dateien des Spiels fehlen, oder das Spiel ist abgestürzt.

**Gar kein Ton, auch keine Geräusche und Stimmen.** Das Original-Setup lässt die Musik auf der CD. Findet das Spiel seine Musik nicht, schaltet es den ganzen Ton ab. Das passiert ohne CD und immer nach einer Installation über das Netzwerk, denn Pfade wie `\\server\ordner` lehnt das Spiel ab.

- Ab Version 1.1.0 laufen Geräusche und Stimmen auch ohne die Musik.
- Für die Musik im Starter auf **Musik holen…** klicken. Der Starter kopiert den Ordner `Music` (etwa 195 MB) von der CD, einer Kopie der CD oder aus dem Netzwerk in den Spielordner. Danach braucht das Spiel für die Musik keine CD mehr. Der Knopf erscheint nur, wenn die Musik fehlt.

**Das Spiel kann nicht speichern („Fehler beim Speichern des Hauses“).** Die Spielstände liegen im Spielordner unter `UserData`. Ist das Spiel unter `C:\Programme` installiert, lässt Windows normale Benutzer dort nicht schreiben. Manchmal leitet Windows die Dateien unbemerkt ins Benutzerprofil um, manchmal schlägt das Speichern einfach fehl.

- Das Setup ab Version 1.1.0 starten und auf **Installieren** klicken. Es macht `UserData` beschreibbar. Auch der Starter prüft das vor jedem Start und bietet die Freigabe an.
- Hatte Windows Spielstände umgeleitet, werden sie in den Spielordner übernommen. Dateien, die sie ersetzen, sind in `%LOCALAPPDATA%\SimsWrap` gesichert.

Der Fehlerbericht `SimsWrap_Fehlerbericht.txt` enthält die Windows-Version, Angaben zu den Spieldateien, die Einstellungen, die passenden Einträge der Windows-Ereignisanzeige und `SimsWrap.log`. Er wird nur auf deinem PC gespeichert und nie automatisch verschickt. Wenn du um Hilfe bittest, häng ihn bitte an.

- Mit `Log=1` in der `SimsWrap.ini` schreibt der Wrapper `SimsWrap.log` in den Spielordner. Ist dieser schreibgeschützt, liegen Protokoll und Fehlerbericht in `%LOCALAPPDATA%\SimsWrap`.
- Eine leere Datei `SimsWrap_foto.anf` im Spielordner speichert das aktuelle Spielbild als `SimsWrap_foto.bmp`.
- Eine leere Datei `SimsWrap_maustrace.anf` zeichnet die nächsten 400 Mauspositionen im Protokoll auf.
- Im Starter „Original-Vollbild“ wählen: Dann ist der Wrapper aus.

## Lizenz

Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors.

Dieses Programm ist freie Software unter der **GNU Affero General Public License, Version 3 oder (nach deiner Wahl) jeder späteren Version**, siehe [LICENSE](LICENSE).
Es wird OHNE JEDE GEWÄHRLEISTUNG bereitgestellt. Die Lizenz gilt nur für den Code in diesem Repository, nicht für das Spiel.

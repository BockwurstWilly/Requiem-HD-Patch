# Requiem: Avenging Angel – HD Patch & Launcher

Unofficial patch for the **GOG edition** on **Windows 10 and 11**. Play with the original engine, high-resolution graphics, CD music, EAX and modern mouse controls.

| Download | English | Deutsch |
| --- | --- | --- |
| [**2.3 · Stable**](https://github.com/BockwurstWilly/Requiem-HD-Patch/releases/tag/v2.3) | Current stable release | Aktuelle stabile Version |
| [**2.4 Beta 1 R3 · Pre-release**](https://github.com/BockwurstWilly/Requiem-HD-Patch/releases/tag/v2.4.0-beta.1.3) | New launcher, Glide Alt+Tab and diagnostics | Neuer Launcher, Alt+Tab unter Glide und Diagnose |

**[Download R3 ZIP](https://github.com/BockwurstWilly/Requiem-HD-Patch/releases/download/v2.4.0-beta.1.3/RequiemHD_Patch_2.4.0-beta.1.3.zip)** · [R3 source code](https://github.com/BockwurstWilly/Requiem-HD-Patch/tree/v2.4.0-beta.1.3) · [Deutsch](#deutsch)

![Requiem HD 2.4 Beta 1 R3 launcher showing graphics settings](docs/screens/launcher_r3.png)

## What's new in 2.4 Beta 1 R3

The redesigned launcher uses the original game engine. Glide now starts from a local copy of `3DFX.exe` for Alt+Tab. Fresh installs use direct menu mouse input. Updates keep your settings.

The optional **Mouse → Engine fix** is off by default. It targets microstutter only on the verified German v1.1 Glide build. Results may vary. Direct3D is unaffected.

### Diagnostics · Diagnose

Startup failures, errors and exits within 30 seconds can open a report, even if you quit intentionally. Review the local file in `%LOCALAPPDATA%\RequiemHD\Diagnose` before sharing. **Yes** opens a draft addressed to **bockwurstwilly@posteo.de**. Nothing is sent automatically.

Bei Startproblemen, Fehlern oder einem Spielende innerhalb von 30 Sekunden kann ein Bericht erscheinen, auch wenn du selbst beendet hast. Prüfe den lokalen Bericht vor dem Teilen. **Ja** öffnet einen E-Mail-Entwurf. Du entscheidest, ob du ihn abschickst.

## What it does

| Area | Solution |
|---|---|
| Invisible videos, flickering main menu | GOG mixes an old DirectDraw wrapper with nGlide. The patch uses dgVoodoo2 for both Glide and DirectDraw. |
| Picture | Rendered at the highest 4:3 resolution the monitor offers, 8x anti-aliasing, scaled cleanly with borders. |
| Frame drops in fullscreen | In exclusive fullscreen the game can fall to about 27 fps. The patch uses borderless fullscreen to avoid the exclusive fullscreen slowdown. |
| Missing CD music | The OGG music GOG ships is never loaded on current Windows. The setup wires it up again. |
| 3D audio | EAX and DirectSound3D, the game's original features, through DSOAL and OpenAL Soft; optional headphone HRTF. |
| Mouse look | Made for 400 dpi mice: far too fast and coarse today, slow movements swallowed by Windows pointer acceleration. The patch scales the look speed and reads raw mouse input. |
| Menu cursor | Several times too fast on large screens. Slowed down to desktop speed. |
| Subtitles | Off-screen comments, announcements and many dialogues are audio only in the original, even with "text on screen". The patch shows their text as well (can be switched off). |
| Controls | Modern layout (WASD and mouse) on a fresh install; the original layout can be loaded in the launcher at any time. |
| German | The German patch v1.1 by ganimed is included, unchanged and with his permission. Preselected on a German Windows. |

## Installation

1. Install the game from GOG.
2. Download `RequiemHD_Patch_<version>.zip` from [Releases](../../releases), unpack it and run `RequiemHD_Setup.exe`.
   The setup finds the game, checks the game files and installs. The release notes list the SHA-256 checksum.
3. Start the game with **Requiem - HD Launcher** (desktop, start menu or game folder).

The installer of the German patch asks for administrator rights once; confirm the Windows prompt.

**Uninstall:** Windows "Apps & Features", the start menu entry, the launcher's About page, or run the setup again. The
state before the HD patch is restored (with the German patch, if it was installed); savegames and settings stay.

GOG Galaxy's "Verify / Repair" removes the patch. Run the setup again afterwards; your settings stay.

## Building

The main branch contains the stable 2.3 code. For R3, use the [tagged source](https://github.com/BockwurstWilly/Requiem-HD-Patch/tree/v2.4.0-beta.1.3) and the matching R3 installer.

- Windows with Visual Studio 2022 Build Tools (x86 `cl` and `rc`, Roslyn `csc`) and .NET Framework 4.
- Third-party binaries are not part of the repository. Run `tools\extract-payload.ps1` once with a released
  `RequiemHD_Setup.exe` to fill `payload\`.
- `build.ps1` builds `dinput.dll`, the launcher and the setup. Output: `out\RequiemHD_Setup.exe` and the release
  package in `out\release\`.
- The version lives in `src\common\Text.cs` (`Version.Text`), both `AssemblyInfo.cs` files and `reqfix_dinput.rc`.
- `tests\e2e.ps1 -GameCopy <folder>` installs, updates and uninstalls on a copy of an unpatched GOG folder and
  compares it byte for byte with the start.
- Setup switches: `/install /silent /dir="<folder>" /german /nodesktop /nostartmenu`, `/uninstall`.
  Launcher switches: `/lang=en|de`, `/snapshot=<folder>` (renders every page to a PNG).

## Layout

```
src\dinput\     dinput.dll proxy: timer resolution, mouse look, raw mouse, menu cursor, subtitles, diagnostics
src\launcher\   the HD launcher (C#, WinForms)
src\setup\      the setup with backup and byte-exact uninstall
src\common\     shared code: game detection, settings, texts, look
payload\        own settings (dgVoodoo.conf, reqfix.ini) and licence texts
tests\          end-to-end test of the setup
tools\          extract-payload.ps1
```

Game files are not part of the repository.

## Technical notes

- The patch does not change `3DFX.exe` or `D3D.exe` on disk. `dinput.dll` is loaded by the game as usual and patches in
  memory; it recognises the code by byte patterns, so the English and the German builds both work.
- The game paces itself with `grBufferSwap(1)` followed by a busy wait on `grBufferNumPending()`. There is no frame
  limiter of its own, and game time comes from `timeGetTime()` with the frame delta capped at 100 ms.
- Mouse look turns by mouse counts times the sensitivity slider, in degrees, independent of frame time. The look
  code's reads of the slider value are redirected to a scaled copy (`[Mouse] LookScale` in `reqfix.ini`).
- Windows applies GOG's compatibility database to `3DFX.exe`; its shim rejects `RegisterRawInputDevices`. The proxy
  calls `NtUserRegisterRawInputDevices` directly.
- Only the script command "speak" shows subtitle text. The proxy hooks the three sound start functions and shows the
  `Sound.txt` text through the game's own subtitle function.
- Diagnostics: an empty file `reqfix_debug.txt` in the game folder makes the proxy write `reqfix_mouse.log` (mouse
  polls and, once per second, frame rate and frame pacing).

## Credits

- [dgVoodoo2](https://github.com/dege-diosg/dgVoodoo2) 2.87.5 by Dege – freeware, unmodified binaries
- [DSOAL](https://github.com/kcat/dsoal) and [OpenAL Soft](https://github.com/kcat/openal-soft) by Chris Robinson and
  contributors – LGPL, unmodified binaries
- German patch v1.1 by ganimed – included unchanged with the author's permission
- Requiem: Avenging Angel © 1999 The 3DO Company. All trademarks belong to their owners. This is an unofficial fan
  project and contains no game files.

Made by BockwurstWilly using generative AI. Licence: [PolyForm Noncommercial 1.0.0](LICENSE) (own code; the bundled
components keep their own licences, see `THIRD-PARTY.txt`).

## Deutsch

Inoffizieller HD-Patch für die GOG-Version von **Requiem: Avenging Angel** unter Windows 10/11: sichtbare Videos,
sauberes Bild in Monitorauflösung, CD-Musik und EAX, Maus wie in einem modernen Shooter, vollständige Untertitel und
ein Launcher für alle Einstellungen. Der Deutschpatch v1.1 von ganimed ist enthalten (mit seiner Erlaubnis).

### Neu in 2.4 Beta 1 R3

Der überarbeitete Launcher startet das Spiel mit der Originalengine. Für Alt+Tab verwendet Glide eine lokale Kopie von `3DFX.exe`. Bei Neuinstallationen reagiert die Menümaus direkt. Beim Update bleiben deine Einstellungen erhalten.

Der optionale **Engine-Fix** unter **Maus** ist standardmäßig aus. Du kannst ihn bei Mikrorucklern mit der geprüften deutschen v1.1 unter Glide testen. Ein allgemeiner Vorteil ist bisher nicht belegt. Direct3D bleibt unverändert.

Installiere das Spiel über GOG. Anschließend `RequiemHD_Patch_<Version>.zip` aus den [Releases](../../releases)
entpacken, `RequiemHD_Setup.exe` starten, danach über „Requiem - HD Launcher“ spielen. Die Deinstallation stellt den
Stand vor dem HD-Patch bytegenau wieder her. Die ausführliche Anleitung liegt als `Liesmich - Readme.txt` im Paket.

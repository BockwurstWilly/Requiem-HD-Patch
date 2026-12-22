Requiem: Avenging Angel (GOG) - HD Patch 2.4 Beta 1 R4

INTERNE DIAGNOSE / INTERNAL DIAGNOSTICS
R4 als Update installieren. Im Launcher "Diagnose" oder F4 waehlen.
Pro Durchlauf nur einen Test starten, Grafikeinstellungen gleich lassen.
1 Normaler Start. 2 Ohne Raw Input. 3 Nur System-DirectInput (lokale
DLL leitet weiter, ohne Timer-, Eingabe-, Engine- und Untertitel-Fixes).
4 Ohne zusaetzliche Untertitel. Die Auswahl wird nicht gespeichert.
Die normalen Launcher-Einstellungen werden wie beim Spielen uebernommen.
Auch nach regulaerem Spielende liegt ein Vergleichsbericht unter
%LOCALAPPDATA%\RequiemHD\Diagnose. Bei langen Berichten "Kopieren" nutzen
und selbst in eine E-Mail einfuegen. Kein automatischer Versand.
Zum Zurueckwechseln das R3-Setup als Update ausfuehren.
"First chance" kann abgefangene Ausnahmen enthalten und belegt keine Ursache.

Install R4 as an update. Click Diagnostics or press F4. Keep graphics fixed.
1 Normal launch. 2 No raw input. 3 System DirectInput only (proxy forwards
without timer, input, engine or subtitle fixes). 4 No extra subtitles.
Each test lasts one launch. Normal launcher settings are saved as usual.
Even a clean exit saves a local comparison report in the folder above.
First-chance exceptions may be handled. They do not prove a crash cause.
Copy long reports manually. Run the R3 installer again to return to R3.

R4 | Absturzbericht / Crash report
Die Zeile "Startup" zeigt die erste Beobachtung des Spielfensters und
ausgewaehlter DLLs in den ersten 5 Sekunden. Zeiten ab Start der Beobachtung
in Millisekunden. * kennzeichnet DLLs aus dem Spielordner. Die Stichproben
koennen kurze Ladevorgaenge verpassen. Geladen bedeutet nicht initialisiert.
Startup records first observations of the game window and selected DLLs
during the first 5 seconds, in ms from the start of sampling. * marks DLLs
in the game directory. Brief loads can be missed. Loading does not prove
successful initialization.

NEU IN 2.4 BETA 1
Der neue C#-Launcher startet Glide mit einer lokalen Kopie von 3DFX.exe
(RequiemGlide.exe) fuer Alt+Tab. Die Menue-Maus reagiert bei Neuinstallation
direkt. Bei Updates bleiben vorhandene Einstellungen erhalten.
Maus > Engine-Fix (Glide) ist standardmaessig aus. Bei Mikrorucklern testen.
Er greift nur mit der geprueften 3DFX.exe des German Patch v1.1.
Bei Startfehlern, Fehlercodes oder Spielende vor 30 Sekunden erscheint ein
Bericht. Das gilt auch bei schnellem Beenden von Hand. Die Datei liegt in
%LOCALAPPDATA%\RequiemHD\Diagnose. Pruefe sie vor dem Teilen. Ein Klick auf
Ja bereitet eine Mail an bockwurstwilly@posteo.de vor.
Es wird nichts automatisch versendet.

NEW IN 2.4 BETA 1
The new C# launcher uses a local copy of 3DFX.exe for Glide and Alt+Tab.
Direct menu input is the default on fresh installs. Updates keep existing settings.
Mouse > Engine-Fix (Glide) is off by default. Try it for microstutter with
the verified German patch v1.1 Glide executable. It has no effect in Direct3D.
Launch errors, nonzero exits and exits within 30 seconds (including manual
exits) produce a report in %LOCALAPPDATA%\RequiemHD\Diagnose. Review it
before sharing. Yes prepares a message to bockwurstwilly@posteo.de.
Nothing is sent automatically.

=============================================

DEUTSCH
-------
Fuer die GOG-Version (1.3) unter Windows 10/11, englisch oder mit Deutschpatch.

Installation
  RequiemHD_Setup.exe starten. Das Setup findet das Spiel automatisch (GOG-Registry),
  prueft die Spieldateien und installiert. Danach das Spiel ueber "Requiem - HD Launcher"
  starten (Desktop / Startmenue / Spielordner).

Deutschpatch (enthalten)
  Der Deutschpatch v1.1 von ganimed ist im Setup enthalten - mit seiner
  Erlaubnis und unveraendert. Vielen Dank! Bei deutschem Windows ist "Deutschpatch
  mitinstallieren" vorausgewaehlt; das Setup spielt ihn dann vor dem HD-Patch auf. Ohne
  Haekchen wird die englische Version gepatcht. Ist der Deutschpatch schon installiert
  (auch v1.0), erkennt das Setup ihn und laesst ihn, wie er ist.
  Hinweis: Der Deutschpatch-Installer fordert Administratorrechte an; Windows fragt dann
  einmal nach ("Moechten Sie zulassen ..."). Bitte mit "Ja" bestaetigen.
  Deinstallation: Startmenue "Requiem - HD Patch entfernen", Launcher -> Info ->
  "HD-Patch deinstallieren", Windows "Apps & Features" -> "Requiem: Avenging Angel - HD Patch"
  oder das Setup erneut starten -> "Deinstallieren". Der Stand vor dem HD-Patch wird
  wiederhergestellt (mit Deutschpatch, falls er installiert war); Spielstaende und
  Spieleinstellungen bleiben erhalten. Die HD-Konfiguration wird entfernt.

Was der Patch behebt
  * Unsichtbare Videos und flackerndes Hauptmenue (GOG-DirectDraw-Wrapper + nGlide)
  * Fehlende CD-Musik (Windows-Kompatibilitaets-Shim hebelt GOGs OGG-Musik aus)
  * Ruckeln (grobe 15,6-ms-Timer-Aufloesung unter Windows 10/11)
  * Maus mit modernen Maeusen: zu schnell, grob gestuft, langsame Bewegungen verschluckt
    (Windows-Mausbeschleunigung), Menue-Cursor viel zu schnell, durchflackernder Cursor
  * Einbrueche im Vollbild: Im exklusiven Vollbild faellt das Spiel nach kurzer Zeit auf ca.
    27 Bilder/s (jedes zweite Bild haengt ~70 ms beim Bildwechsel). Der Patch nutzt dgVoodoos
    randloses Vollbild ("fake"), um diese Einbrueche zu vermeiden.
  * Fehlende Untertitel: Kommentare aus dem Off (z.B. Malachi), Durchsagen und viele
    Gespraeche spielt das Original nur als Ton ab, auch mit "Text auf Bildschirm". Der Patch
    zeigt dafuer den Text aus Sound.txt an (Launcher -> Audio, abschaltbar).

Was der Patch bringt
  * Bild: Glide und DirectDraw ueber dgVoodoo2 (Direct3D 11), automatisch passend zur
    Monitoraufloesung, 8x Kantenglaettung, sauberes 4:3
  * Ton: EAX und DirectSound3D (Original-Features des Spiels) ueber DSOAL/OpenAL Soft,
    wahlweise Kopfhoerer-3D-Klang (HRTF); EAX ist nach der Installation vorausgewaehlt
  * Moderne Steuerung (WASD + Maus) wird bei der Neuinstallation eingerichtet (abwaehlbar;
    bei Updates bleibt die eigene Belegung). Die Original-Belegung (ESDF) ist im Launcher
    jederzeit wieder ladbar.
  * HD Launcher: Grafik, Audio, Maus und Tastenbelegung an einer Stelle

Hinweise
  * GOG Galaxy "Dateien pruefen/reparieren" macht den Patch rueckgaengig -> Setup erneut
    ausfuehren ("Aktualisieren", Einstellungen bleiben).
  * Startest du das Spiel direkt (GOG Galaxy, 3DFX.exe), ist der Patch ebenfalls aktiv;
    die Startdiagnose und die Glide-Kopie fuer Alt+Tab erfordern den Launcher.
  * Diagnose bei Maus- oder Ruckelproblemen: leere Datei reqfix_debug.txt in den Spielordner
    legen -> reqfix_mouse.log (Mausabfragen und je Sekunde Bilder/s und Bildwechsel-Zeiten).

ENGLISH
-------
For the GOG release (1.3) on Windows 10/11. Run RequiemHD_Setup.exe: it finds the game,
checks the files and installs. The German patch v1.1 by ganimed is included (unchanged, with
his permission); it is preselected on a German Windows and installed before the HD patch,
otherwise the English game is patched. Then start the game with "Requiem - HD Launcher".
Uninstall via Windows "Apps & Features" (restores the state before the HD patch, keeps
saved games and game settings, removes HD settings).

Fixes: invisible FMVs and flickering menu, missing CD music, stutter (timer resolution),
modern mice (too fast, coarse steps, slow motion swallowed by Windows acceleration, menu
cursor far too fast), fullscreen frame drops (exclusive fullscreen falls to ~27 fps; the
patch uses dgVoodoo's borderless "fake" fullscreen), missing subtitles for
off-screen speech (comments, announcements and many conversations played as audio only;
optional in the launcher). Adds: dgVoodoo2 (Direct3D 11, scaled to the monitor, 8x MSAA),
EAX via DSOAL (preselected), HRTF headphone option, and a launcher for graphics, audio,
mouse and key bindings. New installs get modern WASD + mouse controls (optional; updates keep
your bindings, the original ESDF layout can be restored in the launcher).

Technical details
-----------------
  * dgVoodoo2 2.87.5 (Dege): DDraw.dll, D3DImm.dll, Glide*.dll, dgVoodoo.conf, dgVoodooCpl.exe
  * DSOAL r697 + OpenAL Soft (Chris Robinson, LGPL): dsound.dll, dsoal-aldrv.dll, alsoft.ini
  * dinput.dll (Requiem HD Patch, source included in the patch project):
    - timeBeginPeriod(1): the game times frames with timeGetTime() at 15.6 ms otherwise
    - mouse look reads a copy of the sensitivity scaled by LookScale (in memory, exe untouched)
    - Raw Input mouse counts instead of DirectInput's accelerated, pixel-rounded motion;
      for "3DFX.exe" the GOG shim (IgnoreAltTab) blocks RegisterRawInputDevices (error 87),
      the proxy registers through win32u!NtUserRegisterRawInputDevices
    - optional menu cursor scaling to desktop speed while a menu is open (no DirectInput polling)
    - subtitles: only the script speak command shows text, and only without its "no wait"
      argument; the three sound start functions are detoured in memory and show the
      Sound.txt text of every dialogue .mp3 that starts (if "text on screen" is on; a lower
      priority line never replaces a higher priority text still on screen)
  * mss32.dll: 3 bytes, import "WINMM.dll" -> "OGGMM.dll" (a copy of GOG's WINMM.DLL),
    because the compatibility shim loads the system winmm.dll before GOG's OGG player
  * Gamers\latest.cfg: byte 0x17 = 1 (EAX). Format: u32 name length, name, u32 flags
    (bit0 always run, bit1 free look, bit2 invert mouse, bit18 text on screen), f32 sensitivity, u32 video mode,
    u8, f32, u8 3D sound provider (0 none, 1 EAX, 2 A3D, 3 DS3D hw, 4 DS3D sw, 5 RSX),
    3 x f32 volumes, 256 bytes input code -> action
  * Settings files: dgVoodoo.conf, reqfix.ini, alsoft.ini, Gamers\latest.cfg

Requiem: Avenging Angel (c) 1999 The 3DO Company. This patch contains no game files.

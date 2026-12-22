# Requiem: Avenging Angel – HD Patch & Launcher

**Diagnostic build for startup issues • Diagnoseversion für Startprobleme**

Für den Test das Setup aus dem R4-Release als Update installieren. Im Launcher **F4** drücken und die Tests 1, 2 und 3 nacheinander mit denselben Grafikeinstellungen starten. Für jeden Test den Launcher erneut öffnen. Die Auswahl gilt jeweils für einen Start.

Die Berichte liegen unter `%LOCALAPPDATA%\RequiemHD\Diagnose`. Bitte vor dem Teilen prüfen. Es wird nichts automatisch versendet. Auch ein freiwilliges Beenden innerhalb von 30 Sekunden kann einen Bericht auslösen. Zur Rückkehr [R3](https://github.com/BockwurstWilly/Requiem-HD-Patch/releases/tag/v2.4.0-beta.1.3) erneut installieren.

Install the R4 setup as an update. Press **F4** in the launcher and run tests 1, 2 and 3 separately, keeping graphics settings unchanged. Each selection lasts one launch. Review local reports before sharing. Nothing is sent automatically. Exiting within 30 seconds can trigger a report even if you quit intentionally. Run the R3 installer again to return to R3.

## Build

Use the R4 installer with `tools/extract-payload.ps1 -Setup <absolute path>`, then run `build.ps1` with Visual Studio 2022 Build Tools on Windows. See [README.txt](README.txt) for test modes.

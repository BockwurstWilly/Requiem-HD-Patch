# End-to-end test of RequiemHD_Setup.exe against a pristine copy of the GOG game folder.
#   e2e.ps1 -GameCopy <folder with an unpatched GOG install>
# Install -> verify -> update (settings must survive) -> uninstall -> byte-compare with the start state.
param([Parameter(Mandatory)] [string]$GameCopy)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$setup = Join-Path $root 'out\RequiemHD_Setup.exe'
$log = Join-Path $env:TEMP 'RequiemHD_Setup.log'
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }
function Snap($dir) {
    Get-ChildItem $dir -Recurse -File | Sort-Object FullName |
        ForEach-Object { '{0}|{1}' -f $_.FullName.Substring($dir.Length), (Get-FileHash $_.FullName -Algorithm SHA1).Hash }
}
function Setup([string[]]$a) {
    $p = Start-Process $setup -ArgumentList $a -Wait -PassThru
    # an uninstall started from the game folder continues in a temporary copy
    Start-Sleep -Milliseconds 500
    while (Get-Process RequiemHD_Uninstall -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 300 }
    $p.ExitCode
}

# The Apps & Features key exists once per user: keep the real installation's entry and put it back at the end
$appsKey = 'HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\RequiemHDPatch'
$appsBackup = Join-Path $env:TEMP 'RequiemHD_e2e_apps.reg'
Remove-Item $appsBackup -ErrorAction SilentlyContinue
if (Test-Path "Registry::$appsKey") { reg.exe export $appsKey $appsBackup /y | Out-Null }

$before = Snap $GameCopy
$cfgBefore = [IO.File]::ReadAllBytes("$GameCopy\Gamers\latest.cfg")

"== install"
$rc = Setup @('/install', '/silent', "/dir=`"$GameCopy`"", '/nodesktop', '/nostartmenu')
Check ($rc -eq 0) "setup exit code 0 ($rc)"
foreach ($f in Get-ChildItem "$root\payload" -File) {
    Check ((Get-FileHash $f.FullName).Hash -eq (Get-FileHash "$GameCopy\$($f.Name)").Hash) "installed $($f.Name)"
}
Check ((Get-FileHash "$root\out\obj\dinput.dll").Hash -eq (Get-FileHash "$GameCopy\dinput.dll").Hash) 'installed dinput.dll'
Check ((Get-FileHash "$root\out\obj\RequiemLauncher.exe").Hash -eq (Get-FileHash "$GameCopy\RequiemLauncher.exe").Hash) 'installed launcher'
Check ((Get-FileHash "$GameCopy\OGGMM.dll").Hash -eq (Get-FileHash "$GameCopy\WINMM.DLL").Hash) 'OGGMM.dll = GOG WINMM.DLL'
$a = [IO.File]::ReadAllBytes("$GameCopy\_HDPatch_Backup\mss32.dll"); $b = [IO.File]::ReadAllBytes("$GameCopy\mss32.dll")
$d = @(0..($a.Length - 1) | Where-Object { $a[$_] -ne $b[$_] })
Check ($d.Count -eq 3 -and [Text.Encoding]::ASCII.GetString($b, $d[0], 9) -eq 'OGGMM.dll') 'mss32.dll: only the import name changed'
$cfg = [IO.File]::ReadAllBytes("$GameCopy\Gamers\latest.cfg")
$cd = @(0..($cfg.Length - 1) | Where-Object { $cfg[$_] -ne $cfgBefore[$_] })
$hdr = @($cd | Where-Object { $_ -lt 0x24 })
Check ($cfg[0x17] -eq 1 -and ($hdr.Count -eq 0 -or ($hdr.Count -eq 1 -and $hdr[0] -eq 0x17))) 'latest.cfg: EAX set, other settings untouched'
$k = $cfg[0x24..0x123]
Check ($k[0x11] -eq 0 -and $k[0x1E] -eq 2 -and $k[0x1F] -eq 1 -and $k[0x20] -eq 3 -and $k[0x12] -eq 30 -and $k[0xFC] -eq 14) 'fresh install: modern controls (WASD, E use, mouse fire)'
Check (Test-Path "$GameCopy\_HDPatch\RequiemHD_Setup.exe") 'uninstaller copy'
Check (Test-Path "$GameCopy\Requiem - HD Launcher.lnk") 'shortcut in game folder'
$k = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RequiemHDPatch' -ErrorAction SilentlyContinue
Check ($k -and $k.InstallLocation -eq $GameCopy) 'Apps & Features entry'

"== update keeps settings"
(Get-Content "$GameCopy\reqfix.ini") -replace '^LookScale=.*', 'LookScale=0.40' | Set-Content "$GameCopy\reqfix.ini"
Check ((Select-String -Path "$GameCopy\dgVoodoo.conf" -Pattern '^FullscreenAttributes\s*= fake$' -Quiet)) 'fresh install: fake fullscreen'
# a conf from 2.1 (no fullscreen attributes) gets fake fullscreen on update, the player's own values stay
(Get-Content "$GameCopy\dgVoodoo.conf") -replace '^(Antialiasing\s*)= 8x', '$1= 4x' -replace '^(FullscreenAttributes\s*=).*', '$1 ' | Set-Content "$GameCopy\dgVoodoo.conf"
# a binding of the player's own must survive the update
$c = [IO.File]::ReadAllBytes("$GameCopy\Gamers\latest.cfg"); $c[0x24 + 0x22] = 0x13; [IO.File]::WriteAllBytes("$GameCopy\Gamers\latest.cfg", $c)
$rc = Setup @('/install', '/silent', "/dir=`"$GameCopy`"", '/nodesktop', '/nostartmenu')
Check ($rc -eq 0) "update exit code 0 ($rc)"
Check (([IO.File]::ReadAllBytes("$GameCopy\Gamers\latest.cfg"))[0x24 + 0x22] -eq 0x13) 'update keeps the player''s key bindings'
Check ((Select-String -Path "$GameCopy\reqfix.ini" -Pattern '^LookScale=0.40$' -Quiet)) 'reqfix.ini kept'
Check ((Select-String -Path "$GameCopy\dgVoodoo.conf" -Pattern '^Antialiasing\s*= 4x$' -Quiet)) 'dgVoodoo.conf kept'
Check ((Select-String -Path "$GameCopy\dgVoodoo.conf" -Pattern '^FullscreenAttributes\s*= fake$' -Quiet)) 'update: fake fullscreen added to an old dgVoodoo.conf'
Check ((Get-FileHash "$GameCopy\_HDPatch_Backup\DDraw.dll" -Algorithm SHA1).Hash -eq 'FEEEAB6442E73D65A7778C5EB38E5EA3BC53B985') 'backup still holds the GOG DDraw.dll'
Check ([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$GameCopy\_HDPatch_Backup\mss32.dll")).Contains('WINMM.dll')) 'backup still holds the unpatched mss32.dll'

"== uninstall (Apps & Features path: the copy in _HDPatch)"
$p = Start-Process "$GameCopy\_HDPatch\RequiemHD_Setup.exe" -ArgumentList '/uninstall', '/silent' -Wait -PassThru
Start-Sleep -Milliseconds 500
while (Get-Process RequiemHD_Uninstall -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 300 }
Get-Content $log -Encoding UTF8 | Select-String '^!!' | ForEach-Object { "      log: $_" }
$after = Snap $GameCopy
$diff = Compare-Object $before $after | ForEach-Object { '{0} {1}' -f $_.SideIndicator, $_.InputObject }
$onlyCfg = @($diff | Where-Object { $_ -notmatch '\\Gamers\\latest\.cfg\|' })
Check ($onlyCfg.Count -eq 0) 'game folder byte-identical to the start (except latest.cfg)'
$diff | ForEach-Object { "      $_" }
Check (-not (Test-Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RequiemHDPatch')) 'Apps & Features entry removed'
Start-Sleep 4
Check (-not (Test-Path (Join-Path $env:TEMP 'RequiemHD_Uninstall.exe'))) 'temporary uninstaller removed itself'

if (Test-Path $appsBackup) {
    cmd /c "reg import `"$appsBackup`" >nul 2>nul"   # reg.exe reports success on stderr
    Remove-Item $appsBackup
    "      (Apps & Features entry of the real installation restored)"
}

"== $(if ($script:fails) { "$($script:fails) FAILED" } else { 'ALL PASSED' })"
exit $script:fails

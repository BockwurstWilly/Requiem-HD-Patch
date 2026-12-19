# Builds the Requiem HD Patch: dinput.dll (MSVC x86), RequiemLauncher.exe and RequiemHD_Setup.exe (C#, .NET Framework 4).
# Output: out\RequiemHD_Setup.exe (single file, everything embedded) and out\release\ (package for upload)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$payload = Join-Path $root 'payload'
$out = Join-Path $root 'out'
$obj = Join-Path $out 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null

$vcvars = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars32.bat'
$csc = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
$fw = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'

function Invoke-Checked([string]$what, [scriptblock]$cmd) {
    & $cmd
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)" }
}

# --- dinput.dll proxy -------------------------------------------------------------------------
Write-Host '== dinput.dll'
Invoke-Checked 'dinput.dll' {
    cmd /c "call `"$vcvars`" >nul 2>nul && cd /d `"$obj`" && rc /nologo /fo reqfix_dinput.res `"$src\dinput\reqfix_dinput.rc`" && cl /nologo /W3 /WX /O1 /LD /GS- /MT /D_CRT_SECURE_NO_WARNINGS `"$src\dinput\reqfix_dinput.c`" reqfix_dinput.res /link /DEF:`"$src\dinput\reqfix_dinput.def`" winmm.lib user32.lib kernel32.lib /OUT:dinput.dll"
}

# --- icon (generated, so the package carries no game artwork) -----------------------------------
$ico = Join-Path $obj 'requiem.ico'
Add-Type -AssemblyName System.Drawing
$frames = foreach ($size in 256, 48, 32, 16) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::FromArgb(255, 20, 16, 14))
    $red = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 170, 28, 20))
    $w = [Math]::Max(2, [int]($size * 0.16))
    $g.FillRectangle($red, [int](($size - $w) / 2), [int]($size * 0.10), $w, [int]($size * 0.80))
    $g.FillRectangle($red, [int]($size * 0.22), [int]($size * 0.30), [int]($size * 0.56), $w)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 226, 210, 182)), ([Math]::Max(1, $size / 32))
    $g.DrawRectangle($pen, 0, 0, $size - 1, $size - 1)
    $g.Dispose()
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , @($size, $ms.ToArray())
}
$fs = [IO.File]::Create($ico)
$w = New-Object IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $s = if ($f[0] -ge 256) { 0 } else { $f[0] }
    $w.Write([byte]$s); $w.Write([byte]$s); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$f[1].Length); $w.Write([uint32]$offset)
    $offset += $f[1].Length
}
foreach ($f in $frames) { $w.Write($f[1]) }
$w.Close()

# --- C# ---------------------------------------------------------------------------------------
$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.CSharp.dll',
          'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll') |
    ForEach-Object { "/reference:$fw\$_" }
$common = Get-ChildItem "$src\common\*.cs" | ForEach-Object { $_.FullName }
$cscBase = @('/nologo', '/target:winexe', '/optimize+', '/warnaserror+', '/platform:anycpu', '/langversion:7.3',
             "/win32manifest:$src\app.manifest", "/win32icon:$ico", '/utf8output',
             "/resource:$src\res\labs.png,res/labs.png") + $refs

Write-Host '== RequiemLauncher.exe'
$launcher = Join-Path $obj 'RequiemLauncher.exe'
Invoke-Checked 'launcher' { & $csc @cscBase "/out:$launcher" @common (Get-ChildItem "$src\launcher\*.cs" | ForEach-Object { $_.FullName }) }

Write-Host '== RequiemHD_Setup.exe'
$resources = @()
foreach ($f in Get-ChildItem $payload -File) { $resources += "/resource:$($f.FullName),payload/$($f.Name)" }
$resources += "/resource:$obj\dinput.dll,payload/dinput.dll"
$resources += "/resource:$launcher,payload/RequiemLauncher.exe"
$resources += "/resource:$root\README.txt,payload/doc/README.txt"
$resources += "/resource:$root\THIRD-PARTY.txt,payload/doc/THIRD-PARTY.txt"
foreach ($f in Get-ChildItem "$payload\licenses" -File) { $resources += "/resource:$($f.FullName),payload/doc/licenses/$($f.Name)" }
# German patch v1.1 by ganimed, embedded unchanged with the author's permission (run silently by the setup)
$german = Join-Path $payload 'german\GermanPatch.exe'
if (-not (Test-Path $german)) { throw "missing: $german (tools\extract-payload.ps1 or the installer from the German patch v1.1 zip)" }
$resources += "/resource:$german,german/GermanPatch.exe"
$setup = Join-Path $out 'RequiemHD_Setup.exe'
Invoke-Checked 'setup' { & $csc @cscBase "/out:$setup" @common (Get-ChildItem "$src\setup\*.cs" | ForEach-Object { $_.FullName }) @resources }

$hash = (Get-FileHash $setup -Algorithm SHA256).Hash
Write-Host ("== done: {0} ({1:N1} MB) SHA256 {2}" -f $setup, ((Get-Item $setup).Length / 1MB), $hash)

# --- release package ----------------------------------------------------------------------------
# out\release\RequiemHD_Patch_<version>\ : setup, readme, third-party notices, checksum  + the same as .zip
$version = ([regex]::Match((Get-Content "$src\common\Text.cs" -Raw), 'Text = "([^"]+)"')).Groups[1].Value
$name = "RequiemHD_Patch_$version"
$rel = Join-Path $out "release\$name"
if (Test-Path $rel) { Remove-Item $rel -Recurse -Force }
New-Item -ItemType Directory -Force "$rel\Lizenzen - Licenses" | Out-Null
Copy-Item $setup "$rel\RequiemHD_Setup.exe"
Copy-Item "$root\README.txt" "$rel\Liesmich - Readme.txt"
Copy-Item "$root\THIRD-PARTY.txt" "$rel\Lizenzen - Licenses\THIRD-PARTY.txt"
Copy-Item "$payload\licenses\*" "$rel\Lizenzen - Licenses\"
"$hash *RequiemHD_Setup.exe" | Set-Content "$rel\RequiemHD_Setup.exe.sha256" -Encoding ASCII
$zip = Join-Path $out "release\$name.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path $rel -DestinationPath $zip
Write-Host ("== release: {0} ({1:N1} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))

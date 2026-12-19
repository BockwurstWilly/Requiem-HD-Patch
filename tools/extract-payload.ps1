# Restores payload\ (third-party files the build embeds) from a released RequiemHD_Setup.exe.
# The setup carries every file it installs as a manifest resource "payload/...".
#   tools\extract-payload.ps1 [-Setup <path to RequiemHD_Setup.exe>]
# Default: the setup inside releases\RequiemHD_Patch_2.2.zip. Setups from 2.3 on also carry german\GermanPatch.exe;
# for 2.2 put the installer from the German patch v1.1 zip there by hand.
param([string]$Setup)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$payload = Join-Path $root 'payload'

if (-not $Setup) {
    $zip = Join-Path $root 'releases\RequiemHD_Patch_2.2.zip'
    $tmp = Join-Path $env:TEMP ('requiem_payload_' + [guid]::NewGuid().ToString('N'))
    Expand-Archive $zip $tmp
    $Setup = (Get-ChildItem $tmp -Recurse -Filter 'RequiemHD_Setup.exe' | Select-Object -First 1).FullName
}

# load from bytes so the setup file is not locked
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($Setup))
# built by build.ps1 itself or taken from the project root, so not restored here
$skip = @('payload/dinput.dll', 'payload/RequiemLauncher.exe', 'payload/doc/README.txt', 'payload/doc/THIRD-PARTY.txt')
foreach ($name in $asm.GetManifestResourceNames()) {
    if ($skip -contains $name) { continue }
    if ($name.StartsWith('payload/')) { $rel = $name.Substring('payload/'.Length) -replace '^doc/licenses/', 'licenses/' }
    elseif ($name.StartsWith('german/')) { $rel = $name }   # embedded German patch installer (since 2.3)
    else { continue }
    $dest = Join-Path $payload ($rel -replace '/', '\')
    New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
    $in = $asm.GetManifestResourceStream($name)
    $out = [IO.File]::Create($dest)
    try { $in.CopyTo($out) } finally { $out.Close(); $in.Close() }
    Write-Host "restored: $rel"
}

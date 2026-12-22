param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$R3)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$base="$root\out\round-$([guid]::NewGuid().ToString('N'))"
$dir="$base\Game"
New-Item $base,$dir -ItemType Directory | Out-Null
$env:TEMP=$base
$env:TMP=$base
foreach($name in 'media','Gamers','MUSIC','3DFX.exe','D3D.exe','mss32.dll','WINMM.DLL','DDraw.dll','Glide.dll','Glide2x.dll','Glide3x.dll','dinput.dll'){
 if(Test-Path "$Game\$name"){Copy-Item "$Game\$name" $dir -Recurse}
}
$R4="$root\out\RequiemHD_Setup.exe"
$before=$null
foreach($setup in $R3,$R4,$R3){
 $app=Start-Process -FilePath $setup -ArgumentList "/install /silent /portable /nodesktop /nostartmenu /dir=`"$dir`"" -WindowStyle Hidden -Wait -PassThru
 if ($app.ExitCode){throw 'install'}
 $asm=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($setup))
 foreach($name in 'dinput.dll','RequiemLauncher.exe'){
  $s=$asm.GetManifestResourceStream("payload/$name")
  if((Get-FileHash -InputStream $s).Hash -ne (Get-FileHash "$dir\$name").Hash){throw $name}
  $s.Dispose()
 }
 $now=(Get-FileHash "$dir\reqfix.ini").Hash
 if($before -and $before -ne $now){throw 'config changed'}
 $before=$now
 Write-Host "PASS $($asm.GetName().Version) installer, dinput, launcher, settings"
}

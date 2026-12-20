param([Parameter(Mandatory)][string]$Fixtures,[string]$OldSetup)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$base="$root\out\accept-$([guid]::NewGuid().ToString('N'))"
$setup="$root\out\RequiemHD_Setup.exe"
New-Item $base -ItemType Directory | Out-Null
$env:TEMP=$base
$env:TMP=$base
function Invoke-BetaSetup([string]$verb,[int]$expected=0){
 if(!$dir.StartsWith("$base\") -or !(Test-Path "$dir\3DFX.exe")){throw 'invalid fixture'}
 $app=Start-Process -FilePath $setup -ArgumentList "/$verb /silent /portable /nodesktop /nostartmenu /dir=`"$dir`"" -WindowStyle Hidden -Wait -PassThru
 if ($app.ExitCode -ne $expected){Get-Content "$base\RequiemHD_Setup.log";throw "$verb failed"}
}
function Test-BetaFile($a,$b){
 if((Get-FileHash $a).Hash -ne (Get-FileHash $b).Hash){throw "Mismatch $a"}
}
foreach($case in @('de11','gog_en_clean','upgrade')){
 if($case -eq 'upgrade' -and !$OldSetup){continue}
 $orig=if($case -eq 'upgrade'){"$Fixtures\de11"}else{"$Fixtures\$case"}
 $dir="$base\$case Spiel"
 New-Item $dir,"$dir\media","$dir\MUSIC","$dir\Gamers" -ItemType Directory | Out-Null
 Copy-Item "$orig\media\DIBs" "$dir\media" -Recurse
 $names='3DFX.exe','D3D.exe','mss32.dll','WINMM.DLL','DDraw.dll','Glide.dll','Glide2x.dll','Glide3x.dll','dinput.dll'
 foreach($n in $names){if(Test-Path "$orig\$n"){Copy-Item "$orig\$n" $dir}}
 if(Test-Path "$orig\Gamers\latest.cfg"){Copy-Item "$orig\Gamers\latest.cfg" "$dir\Gamers"}
 Set-Content "$dir\Gamers\test.sav" 'keep'
 if($case -eq 'upgrade'){
  $old=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($OldSetup))
  if($old.GetName().Version.ToString() -ne '2.3.0.0'){throw 'wrong baseline'}
  New-Item "$dir\_HDPatch_Backup" -ItemType Directory | Out-Null
  foreach($n in $names[2,4,5,6,7,8]){if(Test-Path "$dir\$n"){Copy-Item "$dir\$n" "$dir\_HDPatch_Backup"}}
  foreach($name in $old.GetManifestResourceNames()){
   if($name -match '^payload/([^/]+)$'){
    $dest=[IO.File]::Create("$dir\$($Matches[1])")
    $stream=$old.GetManifestResourceStream($name)
    $stream.CopyTo($dest);$stream.Dispose();$dest.Dispose()
   }
  }
  $before=(Get-FileHash "$dir\reqfix.ini").Hash
 }else{
  Set-Content "$dir\RequiemGlide.exe" 'unrelated'
  Invoke-BetaSetup install 1
  if((Get-Content "$dir\RequiemGlide.exe") -ne 'unrelated' -or (Test-Path "$dir\_HDPatch_Backup")){throw 'collision'}
  Rename-Item -LiteralPath "$dir\RequiemGlide.exe" -NewName 'unrelated.txt'
 }
 Invoke-BetaSetup install
 Test-BetaFile "$dir\RequiemGlide.exe" "$orig\3DFX.exe"
 Test-BetaFile "$dir\RequiemLauncher.exe" "$root\out\obj\RequiemLauncher.exe"
 Test-BetaFile "$dir\dinput.dll" "$root\out\obj\dinput.dll"
 Test-BetaFile "$dir\_HDPatch\RequiemHD_Setup.exe" $setup
 if($case -eq 'upgrade'){
  if((Get-FileHash "$dir\reqfix.ini").Hash -ne $before){throw '2.3 settings'}
 }else{
  if(!(Select-String "$dir\reqfix.ini" -Pattern '^MouseBudget=0$' -Quiet)){throw 'default'}
  $lang=if($case -eq 'de11'){'de'}else{'en'}
  $run=Start-Process -FilePath "$dir\RequiemLauncher.exe" -ArgumentList "/lang=$lang /snapshot=`"$base\$lang`"" -WindowStyle Hidden -Wait -PassThru
  if($run.ExitCode -or (Get-ChildItem "$base\$lang\page*.png").Count -ne 5){throw 'snapshot'}
  (Get-Content "$dir\reqfix.ini" -Raw).Replace('MouseBudget=0','MouseBudget=1') | Set-Content "$dir\reqfix.ini" -Encoding ascii
 }
 $before=(Get-FileHash "$dir\reqfix.ini").Hash
 Invoke-BetaSetup install
 if((Get-FileHash "$dir\reqfix.ini").Hash -ne $before){throw 'update'}
 if($case -eq 'upgrade'){Set-Content "$dir\RequiemGlide.exe" 'changed'}
 Invoke-BetaSetup uninstall
 foreach($n in $names){if(Test-Path "$orig\$n"){Test-BetaFile "$orig\$n" "$dir\$n"}elseif(Test-Path "$dir\$n"){throw "extra $n"}}
 if($case -eq 'upgrade'){if((Get-Content "$dir\RequiemGlide.exe") -ne 'changed'){throw 'modified alias'}}elseif(Test-Path "$dir\RequiemGlide.exe"){throw 'alias'}
 if((Test-Path "$dir\_HDPatch") -or (Test-Path "$dir\RequiemLauncher.exe") -or (Get-Content "$dir\Gamers\test.sav") -ne 'keep'){throw 'uninstall'}
 Write-Host "PASS $case install, update, uninstall, original hashes, save"
}
Write-Host $base

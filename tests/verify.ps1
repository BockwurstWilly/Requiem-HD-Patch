param([string]$Game)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$here=$PWD.Path
$obj="$here\out\checks"
New-Item $obj -ItemType Directory -Force | Out-Null
$csc='C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
$vc='C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars32.bat'
$files=(Get-ChildItem src/common/*.cs,src/launcher/*.cs).FullName
Set-Location $obj
Copy-Item "$here\out\obj\dinput.dll" .
cmd /c "call `"$vc`" >nul && cl /nologo /W3 /WX /O1 /MT `"$here\tests\child.c`" /link /OUT:child.exe"
if($LASTEXITCODE){throw 'child build'}
foreach ($n in 'ProbeChecks','Checks','ReportChecks'){
 $inputfile=if($n -eq 'Checks'){"$here\Checks.cs"}else{"$here\tests\$n.cs"}
 & $csc /nologo /target:exe /define:CHECKS "/win32manifest:$here\src\app.manifest" /main:RequiemHD.Checks /codepage:65001 /r:System.Management.dll "/resource:$here\src\res\labs.png,res/labs.png" "/out:$n.exe" @files $inputfile
 if($LASTEXITCODE){throw 'compile'}
 $extra=@{}
 if($n -eq "Checks"){$extra.ArgumentList='"'+$Game+'"'}
 $run=Start-Process @extra -FilePath "$obj\$n.exe" -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput "$obj\$n.log" -RedirectStandardError "$obj\$n.err"
 Get-Content "$n.log","$n.err"
 if($run.ExitCode){throw $n}
}
cmd /c "call `"$vc`" >nul && cl /nologo /W3 /WX /O1 /MT /D_CRT_SECURE_NO_WARNINGS `"$here\tests\test.c`" /link winmm.lib user32.lib kernel32.lib advapi32.lib /OUT:test.exe"
if($LASTEXITCODE){throw 'compile test.c'}
python "$here\tests\checks.py" "$Game"
if($LASTEXITCODE){throw 'engine'}



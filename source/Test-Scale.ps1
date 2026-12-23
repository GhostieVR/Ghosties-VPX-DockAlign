param([Parameter(Mandatory)][string]$Compiler,[Parameter(Mandatory)][string]$Standard,[Parameter(Mandatory)][string]$Wide,[string]$TestDirectory=$env:TEMP)
$ErrorActionPreference='Stop'
$dir=(New-Item -ItemType Directory -Path (Join-Path $TestDirectory ([guid]::NewGuid().ToString()))).FullName
$probe="$dir\probe.exe"
& $Compiler -municode "$PSScriptRoot\ScaleProbe.c" -lole32 -lshell32 -o $probe
if($LASTEXITCODE){throw 'Scale probe failed to compile'}
$standard=(Resolve-Path $Standard).Path
$wide=(Resolve-Path $Wide).Path
$type=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot) 'DockAlign.exe')).GetType('DockAlign')
$read=$type.GetMethod('TableWidth',[Reflection.BindingFlags]'Static,NonPublic')
$paths=@($standard,$wide,$standard)
$expected=@($paths | ForEach-Object {$read.Invoke($null,@([string]$_))/100})
if($expected[1] -le $expected[0]){throw 'Choose a wider second table'}
$globalIni="$dir\global.ini";$localIni="$dir\table.ini"
function CheckScale([double]$multiplier){
    $rows=@(& $probe -Ini $globalIni -TableIni $localIni @paths)
    if($LASTEXITCODE -or $rows.Count -ne 3){throw 'Width lookup failed'}
    for($i=0;$i -lt 3;$i++){
        $native,$span=$rows[$i].Split(' ')
        if([math]::Abs([double]$native-$expected[$i]) -gt .000001 -or
           [math]::Abs([double]$span*$multiplier-$expected[$i]) -gt .000001){throw "Scale mismatch at $i"}
    }
    "PASS standard, wide, standard at controller multiplier $multiplier"
}
CheckScale 1
"[PlayerVR]`r`nControllerLockbarScale = 0.8" | Set-Content $globalIni -Encoding ascii
CheckScale 0.8
"[PlayerVR]`r`nControllerLockbarScale = 1.25" | Set-Content $localIni -Encoding ascii
CheckScale 1.25
$rows=@(& $probe $standard "$dir\missing.vpx" $wide)
if(!$LASTEXITCODE -or $rows[1] -ne 'ERROR' -or $rows[2] -eq 'ERROR'){throw 'Missing table did not fail independently'}
'PASS missing table cannot inherit the preceding width'

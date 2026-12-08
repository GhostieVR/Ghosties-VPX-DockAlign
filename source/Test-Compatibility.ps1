param([string]$Compiler,[string]$OpenXRInclude,[string]$TestDirectory,[string]$Table)
$ErrorActionPreference='Stop'
$cc=(Resolve-Path $Compiler).Path
$rc=Join-Path (Split-Path $cc) 'x86_64-w64-mingw32-windres.exe'
$inc=(Resolve-Path $OpenXRInclude).Path
$dir=(New-Item -ItemType Directory -Path (Join-Path $TestDirectory ([guid]::NewGuid().ToString()))).FullName
$pkg=Split-Path $PSScriptRoot
Copy-Item "$pkg/layer","$pkg/plugin","$pkg/DockAlign.exe" $dir -Recurse
$null=New-Item -ItemType Directory "$dir/settings"
[IO.File]::WriteAllBytes("$dir/plugin/home.bin",[Text.Encoding]::Unicode.GetBytes($dir))
'0.70 0.03 0.05 -0.02'|Set-Content "$dir/settings/cabinet.txt" -Encoding ascii
'off off'|Set-Content "$dir/settings/alignment-sounds.txt" -Encoding ascii
'[Input]'|Set-Content "$dir/settings/VPinballX.ini" -Encoding ascii
$exe="$dir/VPinballX_BGFX64.exe"
$app=[Reflection.Assembly]::LoadFrom("$dir/DockAlign.exe").GetType('DockAlign')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$check=$app.GetMethod('Compatibility',$flags)
$app.GetField('Root',$flags).SetValue($null,$dir)
function Expect($code){
    $actual=$check.Invoke($null,@($exe,0))
    if($actual -ne $code){throw "Expected build state $code, got $actual"}
}
function HostBuild($version,$product){
    @"
1 VERSIONINFO
FILEVERSION $version
PRODUCTVERSION $version
BEGIN
 BLOCK "StringFileInfo"
 BEGIN
  BLOCK "040904b0"
  BEGIN
   VALUE "ProductName", "$product\0"
  END
 END
 BLOCK "VarFileInfo"
 BEGIN
  VALUE "Translation", 0x409, 1200
 END
END
"@|Set-Content "$dir/version.rc" -Encoding ascii
    & $rc "$dir/version.rc" -O coff -o "$dir/version.o"
    if($LASTEXITCODE){throw 'Version resource failed'}
    & $cc "-I$inc" "$PSScriptRoot/simulation.c" "$dir/version.o" -o $exe
    if($LASTEXITCODE){throw 'Host compilation failed'}
}
& $cc -DMOCK -shared "-I$inc" "$PSScriptRoot/simulation.c" -o "$dir/mock.dll"
if($LASTEXITCODE){throw 'Runtime compilation failed'}
'{"file_format_version":"1.0.0","runtime":{"library_path":".\\mock.dll"}}'|Set-Content "$dir/runtime.json" -Encoding ascii
$loader='C:\vPinball\VisualPinball\openxr_loader64.dll'
function RunHost($scenario){
    # Each simulation ends by changing its calibration and writing a height lock.
    '0.70 0.03 0.05 -0.02' | Set-Content "$dir/settings/cabinet.txt" -Encoding ascii
    if(Test-Path "$dir/settings/height-lock.txt"){Remove-Item -LiteralPath "$dir/settings/height-lock.txt"}
    $p=New-Object Diagnostics.ProcessStartInfo
    $p.UseShellExecute=$false
    $p.FileName=$exe
    $p.WorkingDirectory=$dir
    $p.Arguments='"'+$loader+'" mock.dll plugin\DockAlignPlugin.dll'
    foreach($key in 'XR_API_LAYER_PATH','XR_ENABLE_API_LAYERS','DOCKALIGN_PROFILE','DOCKALIGN_LOG','DOCKALIGN_TRIAL','TEST_MISSING','TEST_PASSTHROUGH','TEST_SKIPPED'){$p.EnvironmentVariables.Remove($key)}
    $p.EnvironmentVariables['XR_RUNTIME_JSON']="$dir/runtime.json"
    $p.EnvironmentVariables['TEST_VERSIONED_MESSAGES']='1'
    if($scenario -ne 'sameSeries'){$p.EnvironmentVariables['TEST_NEWER']='1'}
    $p.EnvironmentVariables['DOCKALIGN_TABLE']=(Resolve-Path $Table).Path
    $width=$app.GetMethod('TableWidth',$flags).Invoke($null,@((Resolve-Path $Table).Path))
    $p.EnvironmentVariables['TEST_NATIVE_M']=($width/100).ToString([Globalization.CultureInfo]::InvariantCulture)
    if($scenario -eq 'skip'){$p.EnvironmentVariables['TEST_SKIPPED']='1'}
    if($scenario -eq 'missing'){
        $p.EnvironmentVariables['TEST_MISSING']='1'
        $p.EnvironmentVariables['TEST_PASSTHROUGH']='1'
    }
    $proc=[Diagnostics.Process]::Start($p)
    if(!$proc.WaitForExit(60000)){$proc.Kill();throw 'Synthetic host timed out'}
    if($proc.ExitCode){throw "Host failed ($scenario)"}
}
$real='C:\vPinball\VisualPinball BGFX\VPinballX_BGFX64.exe'
$verifiedHashes=@(
    '0FADE422A9F6A0AEEFA743220B3C13CB631BF73826DC8D39BC6A015B0469634D',
    '11CE7185CADC2048940E5FE1AB0E5FAEF3D86ED1E29A7E9598D066A8F7BAEDD4'
)
foreach($player in @($real,'C:\vPinball\VisualPinball\VPinballX_BGFX64.exe')){
    if(!(Test-Path $player)){continue}
    $hash=(Get-FileHash $player).Hash
    if($hash -notin $verifiedHashes){continue}
    $copyDir=New-Item -ItemType Directory "$dir/changed-$([guid]::NewGuid())"
    $copy="$($copyDir.FullName)\VPinballX_BGFX64.exe"
    Copy-Item $player $copy
    if($check.Invoke($null,@($copy,0)) -ne 1){throw 'Verified build rejected'}
    $choice="$dir/settings/compat-$hash.txt"
    [IO.File]::WriteAllText($choice,'skip')
    if($check.Invoke($null,@($copy,2)) -ne 1){throw 'Verified build must bypass the old skip and prompt'}
    [IO.File]::WriteAllText($choice,'allow')
    if($check.Invoke($null,@($copy,1)) -ne 1){throw 'Verified build lost saved allow'}
    $stream=[IO.File]::Open($copy,'Append')
    try{$stream.WriteByte(0)}finally{$stream.Dispose()}
    if($check.Invoke($null,@($copy,0)) -ne 2){throw 'Changed fingerprint not detected'}
    "PASS verified executable, saved choices and changed copy: $player"
}
HostBuild '10,8,0,2051' 'Visual Pinball BGFX'
Expect 0
RunHost skip
HostBuild '10,8,1,6935' 'Visual Pinball BGFX'
$select=$app.GetMethod('SelectPlayerFolder',$flags)
$select.Invoke($null,@($dir))
$failed=$false
try{$select.Invoke($null,@("$dir/settings"))}catch{$failed=$true}
$chosen=$app.GetMethod('PlayerFolder',$flags).Invoke($null,@("$dir/settings/automatic-folder.txt","$dir/settings/vpx-folder.txt"))
if(!$failed -or $chosen -ne $dir){throw 'Invalid selection replaced launch folder'}
Write-Host 'PASS selected VPX folder survives invalid selection and reload'
Expect 2
[IO.File]::WriteAllText("$dir/settings/compat-$((Get-FileHash $exe).Hash).txt",'allow')
Expect 3
RunHost sameSeries
$decision="$dir/settings/compat-$((Get-FileHash $exe).Hash).txt"
[IO.File]::WriteAllText($decision,'skip')
Expect 4
RunHost skip
HostBuild '10,9,0,1' 'Unrelated product'
Expect 0
RunHost skip
HostBuild '10,9,0,1' 'Visual Pinball BGFX'
Expect 2
$decision="$dir/settings/compat-$((Get-FileHash $exe).Hash).txt"
[IO.File]::WriteAllText($decision,'skip')
Expect 4
RunHost skip
[IO.File]::WriteAllText($decision,'allow')
Expect 3
$start=$app.GetMethod('Configure',$flags).Invoke($null,@((Resolve-Path $Table).Path,"$dir/settings",'70'))
if($start.EnvironmentVariables['DOCKALIGN_TRIAL'] -ne '1'){throw 'Private launch did not enable trial'}
RunHost missing
RunHost approved
$stream=[IO.File]::Open($exe,'Append')
try{$stream.WriteByte(0)}finally{$stream.Dispose()}
Expect 2
Write-Output 'PASS older and unrelated hosts, skip, approved trial, native fallback, private launch and changed build reset.'

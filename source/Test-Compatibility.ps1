param([string]$Compiler,[string]$OpenXRInclude,[string]$TestDirectory,[string]$Table,[string]$Standalone109,[string]$Editor109)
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
    if($check.Invoke($null,@($copy,0)) -ne 1){throw 'Changed copy of a known release asked for approval'}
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
# Any build of a known release (10.8.1, 10.9.0) needs no approval, and an old Skip no longer applies.
Expect 1
[IO.File]::WriteAllText("$dir/settings/compat-$((Get-FileHash $exe).Hash).txt",'skip')
Expect 1
if($check.Invoke($null,@($exe,1)) -ne 1){throw 'Known 10.8.1 build asked for approval'}
RunHost sameSeries
# Another 10.8 release still asks.
HostBuild '10,8,2,1' 'Visual Pinball BGFX'
Expect 2
$decision="$dir/settings/compat-$((Get-FileHash $exe).Hash).txt"
[IO.File]::WriteAllText($decision,'allow')
Expect 3
RunHost sameSeries
[IO.File]::WriteAllText($decision,'skip')
Expect 4
RunHost skip
HostBuild '10,9,0,1' 'Unrelated product'
Expect 0
RunHost skip
HostBuild '10,9,0,1' 'Visual Pinball BGFX'
Expect 1
if($check.Invoke($null,@($exe,1)) -ne 1 -or $check.Invoke($null,@($exe,-1)) -ne 109){throw 'Unlisted 10.9.0 build asked for approval'}
if($check.Invoke($null,@($exe,-2)) -ne 0){throw 'Games list enabled without VPX symbols'}
RunHost approved
'PASS unlisted 10.8.1 and 10.9.0 builds: no approval, old skip ignored'
# A different release (10.9.1) is the only kind that asks.
HostBuild '10,9,1,1' 'Visual Pinball BGFX'
Expect 2
$decision="$dir/settings/compat-$((Get-FileHash $exe).Hash).txt"
[IO.File]::WriteAllText($decision,'skip')
Expect 4
RunHost skip
[IO.File]::WriteAllText($decision,'allow')
Expect 3
if($check.Invoke($null,@($exe,-2)) -ne 0){throw 'Games list enabled without VPX symbols'}
$start=$app.GetMethod('Configure',$flags).Invoke($null,@((Resolve-Path $Table).Path,"$dir/settings",'70'))
if($start.EnvironmentVariables['DOCKALIGN_TRIAL'] -ne '1'){throw 'Private launch did not enable trial'}
RunHost missing
RunHost approved
$stream=[IO.File]::Open($exe,'Append')
try{$stream.WriteByte(0)}finally{$stream.Dispose()}
Expect 2
Write-Output 'PASS older and unrelated hosts, and a later release: skip, approved trial, native fallback, private launch and changed build reset.'
# Optional folders of an official 10.9.0 package, each with its PDB.
# An unlisted 10.9.0 build needs no approval. Its games list support must come
# from that build's own symbols, and never for the editor edition.
function Games($player){$check.Invoke($null,@($player,-2))}
if($Standalone109){
    $folder=(New-Item -ItemType Directory "$dir/standalone").FullName
    $player="$folder\VPinballX_BGFX64.exe"
    Copy-Item (Join-Path $Standalone109 'VPinballX_BGFX64.exe'),(Join-Path $Standalone109 'VPinballX_BGFX64.pdb') $folder
    if((Get-FileHash $player).Hash -in 'EEB68B1D3EE965D2D81BCA545597D1F8DC2E27E6149E9453710872E55508A157','9ADD5C9B04F4A8B96368CE9A94066997072E3E97749A611DF501BF4E4E72256B'){
        # Verified Beta 2 (7328) or RC (7447): no prompt, and its built-in layout needs no PDB.
        $bare=(New-Item -ItemType Directory "$dir/beta2").FullName
        Copy-Item $player $bare
        if($check.Invoke($null,@("$bare\VPinballX_BGFX64.exe",0)) -ne 1 -or (Games "$bare\VPinballX_BGFX64.exe") -ne 1){throw 'Verified standalone rejected'}
        'PASS verified standalone (Beta 2 or RC): no prompt, games list features without its PDB'
        # One appended byte makes an unlisted 10.9.0 copy that still matches its PDB.
        $stream=[IO.File]::Open($player,'Append')
        try{$stream.WriteByte(0)}finally{$stream.Dispose()}
    }
    $hash=(Get-FileHash $player).Hash
    $choice="$dir/settings/compat-$hash.txt"
    $layout="$dir/settings/layout-$hash.txt"
    if($check.Invoke($null,@($player,0)) -ne 1 -or $check.Invoke($null,@($player,1)) -ne 1 -or $check.Invoke($null,@($player,-1)) -ne 109){throw 'Unlisted 10.9.0 standalone asked for approval'}
    if(Test-Path $choice){throw 'A choice was saved for a known release'}
    if((Games $player) -ne 1 -or !(Test-Path $layout)){throw 'Unlisted 10.9.0 standalone did not resolve its layout'}
    $saved=Get-Content $layout -Raw
    Remove-Item "$folder\VPinballX_BGFX64.pdb"
    if((Games $player) -ne 1 -or (Get-Content $layout -Raw) -ne $saved){throw 'Saved layout not reused'}
    Remove-Item $layout
    if((Games $player) -ne 0 -or (Test-Path $layout)){throw 'Games list enabled without symbols or a saved layout'}
    [IO.File]::WriteAllText($layout,$saved)
    [IO.File]::WriteAllText($choice,'skip')
    if($check.Invoke($null,@($player,0)) -ne 1 -or (Games $player) -ne 1){throw 'An old Skip still applies to a known release'}
    "PASS unlisted 10.9.0 standalone: no approval, layout from its PDB, saved layout reused, off without symbols, old skip ignored"
}
if($Editor109){
    $folder=(New-Item -ItemType Directory "$dir/editor").FullName
    $player="$folder\VPinballX_BGFX64.exe"
    Copy-Item (Join-Path $Editor109 'VPinballX_BGFX64.exe'),(Join-Path $Editor109 'VPinballX_BGFX64.pdb') $folder
    if($check.Invoke($null,@($player,0)) -ne 1 -or (Games $player) -ne 0){throw 'Editor edition must align without approval and without games list features'}
    'PASS 10.9.0 editor edition: no approval, no games list features'
}

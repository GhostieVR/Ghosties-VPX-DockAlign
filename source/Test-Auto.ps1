param([string]$Compiler,[string]$OpenXRInclude,[string]$TestDirectory,[Parameter(Mandatory)][string]$Table,[switch]$Standalone109,[switch]$NextGame,[string]$WheelLift)
$ErrorActionPreference='Stop'
$cc=(Resolve-Path $Compiler).Path
$inc=(Resolve-Path $OpenXRInclude).Path
$dir=(New-Item -ItemType Directory -Path (Join-Path $TestDirectory ([guid]::NewGuid().ToString()))).FullName
Copy-Item (Join-Path (Split-Path $PSScriptRoot) 'layer') $dir -Recurse
New-Item -ItemType Directory "$dir\settings" | Out-Null
[IO.File]::WriteAllBytes("$dir\home.bin",[Text.Encoding]::Unicode.GetBytes($dir))
'0.70 0.03 0.05 -0.02' | Set-Content -Encoding ascii "$dir\settings\cabinet.txt"
'off off' | Set-Content -Encoding ascii "$dir\settings\alignment-sounds.txt"
& $cc "-I$inc" "$PSScriptRoot\simulation.c" -o "$dir\VPinballX_BGFX64.exe"
if($LASTEXITCODE){throw 'client compile'}
& $cc -DMOCK -shared "-I$inc" "$PSScriptRoot\simulation.c" -o "$dir\mock.dll"
if($LASTEXITCODE){throw 'mock compile'}
$hashName=if($Standalone109){'STANDALONE_7267_HASH'}else{'HOST_HASH'}
$hash=(Get-FileHash "$dir\VPinballX_BGFX64.exe").Hash
('#define '+$hashName+' "'+$hash+'"') | Set-Content -Encoding ascii "$dir\host.h"
& $cc -Wall -shared -include "$dir\host.h" "$PSScriptRoot\plugin.c" -ladvapi32 -lversion -luser32 -o "$dir\test.dll"
if($LASTEXITCODE){throw 'plugin compile'}
'{"file_format_version":"1.0.0","runtime":{"library_path":".\\mock.dll"}}' | Set-Content -Encoding ascii "$dir\runtime.json"
$p=New-Object Diagnostics.ProcessStartInfo
$p.UseShellExecute=$false
$p.FileName="$dir\VPinballX_BGFX64.exe"
$p.WorkingDirectory=$dir
$p.Arguments='"C:\vPinball\VisualPinball\openxr_loader64.dll" mock.dll test.dll'
foreach($key in 'XR_API_LAYER_PATH','XR_ENABLE_API_LAYERS','DOCKALIGN_PROFILE','DOCKALIGN_LOG'){$p.EnvironmentVariables.Remove($key)}
$p.EnvironmentVariables['XR_RUNTIME_JSON']="$dir\runtime.json"
$app=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot) 'DockAlign.exe')).GetType('DockAlign')
$p.EnvironmentVariables['DOCKALIGN_TABLE']=(Resolve-Path $Table).Path
$width=$app.GetMethod('TableWidth',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@((Resolve-Path $Table).Path))
$p.EnvironmentVariables['TEST_NATIVE_M']=($width/100).ToString([Globalization.CultureInfo]::InvariantCulture)
$key=$app.GetMethod('TableKey',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@((Resolve-Path $Table).Path))
$local="$dir\settings\$key.position"
Copy-Item "$dir\settings\cabinet.txt" $local
'0.70 -0.2 0.1 0.1' | Set-Content -Encoding ascii "$dir\settings\cabinet.txt"
$p.EnvironmentVariables['TEST_POSITION_FILE']=$local
$p.EnvironmentVariables['TEST_LATE_TABLE']='1'
$source='normal'
$p.EnvironmentVariables.Remove('DOCKALIGN_TRIAL')
$p.EnvironmentVariables.Remove('DOCKALIGN_VPX109')
if($Standalone109){
    $p.EnvironmentVariables['TEST_NEWER']='1'
    $p.EnvironmentVariables['TEST_VERSIONED_MESSAGES']='1'
    $p.EnvironmentVariables['TEST_WHEEL']='1'
    $p.EnvironmentVariables.Remove('TEST_WHEEL_LIFT')
    if($WheelLift.Length){
        $WheelLift | Set-Content -Encoding ascii "$dir\settings\wheel-lift.txt"
        $p.EnvironmentVariables['TEST_WHEEL_LIFT']=$WheelLift
    }
    $p.EnvironmentVariables.Remove('TEST_NEXT_GAME')
    if($NextGame){$p.EnvironmentVariables['TEST_NEXT_GAME']='1'}
    $source='normal109'
}
$proc=[Diagnostics.Process]::Start($p)
if(!$proc.WaitForExit(60000)){$proc.Kill();throw 'Timeout'}
if($proc.ExitCode){throw "Automatic load failed in $dir"}
if(!(Select-String -Path "$dir\settings\alignment.log" -Pattern 'Automatic DockAlign enabled')){throw 'Plugin missing'}
if($Standalone109 -and $NextGame){
    if(Test-Path "$dir\settings\height-lock.txt"){throw 'Previous game capture survived another game'}
    'PASS another game invalidates pending capture'
    return
}
if (!(Select-String -Path "$dir\settings\height-lock.txt" -Pattern "^v4 \d+ \d+ $source 0\.02000000 ")) {throw 'Direct height lock missing'}
if((Get-Content "$dir\settings\cabinet.txt") -ne '0.70 -0.2 0.1 0.1'){throw 'Cabinet profile changed'}
if([IO.File]::ReadAllText("$dir\settings\$key.recent") -ne (Resolve-Path $Table).Path){throw 'Direct recent table missing'}
'PASS direct launch uses managed table key, local position and recent history'
"PASS automatic plugin load with installed OpenXR loader in $dir"

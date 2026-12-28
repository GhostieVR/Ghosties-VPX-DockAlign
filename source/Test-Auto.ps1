param([string]$Compiler,[string]$OpenXRInclude,[string]$TestDirectory,[Parameter(Mandatory)][string]$Table,[switch]$Standalone109,[switch]$NextGame,[string]$WheelLift,[switch]$CabinetOverlay,[switch]$FirstHeight,[ValidateSet("table","global","off")][string]$BackToBack)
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
& $cc -Wall -shared -DDOCKALIGN_TEST_ROOM -include "$dir\host.h" "$PSScriptRoot\plugin.c" -ladvapi32 -lversion -luser32 -lwinmm -o "$dir\test.dll"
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
    $p.EnvironmentVariables.Remove('TEST_CABINET_D3D11')
    $p.EnvironmentVariables.Remove('TEST_PREF_DIR')
    if($CabinetOverlay){
        New-Item -ItemType Directory "$dir\settings\10.9" -Force | Out-Null
        'SDLJoy_separate_plunger' | Set-Content -Encoding ascii "$dir\settings\10.9\SDLJoy_0300fa665e0400008e02000000000000_1.preset"
        'start=7' | Set-Content -Encoding ascii "$dir\settings\10.9\arcade2tv-xr-purple-v1-SDLJoy_0300fa665e0400008e02000000000000_1.inputs"
        'coin=FallbackCoin' | Set-Content -Encoding ascii "$dir\settings\wheel-labels.txt"
        New-Item -ItemType Directory "$dir\vpxpref" -Force | Out-Null
        @(
            '[Input]'
            'Devices = SDLJoy_0300fa665e0400008e02000000000000_1'
            'Mapping.Plunger0.Position = SDLJoy_separate_plunger;516;P;0;1;1'
            'Mapping.Start = SDLJoy_0300fa665e0400008e02000000000000_1;7'
            'Mapping.LaunchBall = SDLJoy_0300fa665e0400008e02000000000000_1;258'
            'Mapping.UIUp = SDLJoy_0300fa665e0400008e02000000000000_1;2'
            'Mapping.UIDown = SDLJoy_0300fa665e0400008e02000000000000_1;6'
            'Mapping.InGameUI = SDLJoy_0300fa665e0400008e02000000000000_1;517;o;0.5'
            'Mapping.ExitGame = SDLJoy_0300fa665e0400008e02000000000000_1;515;x;-0.5'
            'Mapping.CoinDoor = SDLJoy_0300fa665e0400008e02000000000000_1;515;o;0.5'
            'Mapping.VRUp = SDLJoy_0300fa665e0400008e02000000000000_1;0'
            'Mapping.VRDown = SDLJoy_0300fa665e0400008e02000000000000_1;514;o;0.5'
            'Mapping.Service2 = SDLJoy_0300fa665e0400008e02000000000000_1;256'
            'Mapping.Service3 = SDLJoy_0300fa665e0400008e02000000000000_1;257'
            'Mapping.Credit1 = SDLJoy_0300fa665e0400008e02000000000000_1;10'
            'Mapping.LeftFlipper = SDLJoy_0300fa665e0400008e02000000000000_1;4'
            'Mapping.RightFlipper = SDLJoy_0300fa665e0400008e02000000000000_1;5'
            'Mapping.LeftMagna = SDLJoy_0300fa665e0400008e02000000000000_1;2'
            'Mapping.RightMagna = SDLJoy_0300fa665e0400008e02000000000000_1;6'
            'Mapping.VRControllerCalibration = SDLJoy_0300fa665e0400008e02000000000000_1;1'
        ) | Set-Content -Encoding ascii "$dir\vpxpref\VPinballX.ini"
        $p.EnvironmentVariables['TEST_PREF_DIR']="$dir\vpxpref\"
        $p.EnvironmentVariables['TEST_CABINET_D3D11']='1'
    }
    $source='normal109'
}
if($BackToBack){
    if(!$Standalone109){throw 'Use -Standalone109 for the game-end test'}
    Copy-Item (Join-Path (Split-Path $PSScriptRoot) 'DockAlign.exe') $dir
    $second="$dir\second.vpx"
    Copy-Item -LiteralPath $Table -Destination $second
    $key2=$app.GetMethod('TableKey',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($second))
    $other="$dir\settings\$key2.position"
    $p.EnvironmentVariables['APPDATA']=$dir
    $p.EnvironmentVariables['TEST_SECOND']=$second
    $p.EnvironmentVariables['TEST_BACK_TO_BACK']=$BackToBack
    if($BackToBack -ne 'off'){
        $mode=if($BackToBack -eq 'table'){'1 table'}else{'1'}
        $mode | Set-Content -Encoding ascii "$dir\settings\auto-save.txt"
    }
    "Testing $BackToBack in $dir"
}
if($FirstHeight){
    if(!$Standalone109 -or !$CabinetOverlay){throw 'Use -Standalone109 -CabinetOverlay with -FirstHeight'}
    $p.EnvironmentVariables['TEST_FIRST_HEIGHT']='1'
}
$proc=[Diagnostics.Process]::Start($p)
if(!$proc.WaitForExit(60000)){$proc.Kill();throw 'Timeout'}
if($proc.ExitCode){throw "Automatic load failed in $dir"}
if(!(Select-String -Path "$dir\settings\alignment.log" -Pattern 'Automatic DockAlign enabled')){throw 'Plugin missing'}
if($FirstHeight){return}
if($CabinetOverlay){
    if($Standalone109 -and $WheelLift -ne 'native' -and !$BackToBack -and !$FirstHeight){
        $checks=Get-Content "$dir/settings/alignment.log" -Raw
        foreach($why in 'No tracked pair available','Settled grips outside the 15 cm check radius'){
            if(!$checks.Contains("Dock check unmeasured. $why")){throw "Missing dock diagnostic ($why) in $dir"}
        }
        'PASS sleeping and out-of-range grips leave explicit unmeasured diagnostics'
    }
    $pixels=0..6 | ForEach-Object {(Get-FileHash "$dir/panel-$_.bmp").Hash}
    if($pixels[0] -eq $pixels[1] -or $pixels[0] -ne $pixels[2] -or $pixels[0] -eq $pixels[3]){throw 'Button press, release or game labels missing in stereo readback'}
    if(($pixels[3..5] | Sort-Object -Unique).Count -ne 3 -or $pixels[3] -ne $pixels[6]){throw 'Plunger travel or return missing'}
    'PASS rendered partial pull, full pull and exact return to rest'
    'PASS rendered press, exact release and changed game labels'
}
if($BackToBack){
    $log=Get-Content "$dir\settings\alignment.log" -Raw
    $saved=@(Get-ChildItem "$dir\settings\before-alignment-*.receipt").Count
    $global=(Get-Content "$dir\settings\cabinet.txt").Trim()
    $first=(Get-Content $local).Trim()
    if(([regex]::Matches($log,'Captured final table room')).Count -ne 4){throw 'Expected four distinct game-end captures'}
    if($BackToBack -eq 'off'){
        if($saved -or (Test-Path $other) -or $first -ne '0.55 0 0 0.02'){throw 'Disabled save wrote a profile'}
    }else{
        if($saved -ne 2 -or $log -notmatch 'angle differs'){throw "Expected two receipts and rejected yaw in $dir"}
        if($BackToBack -eq 'table'){
            if($first -ne '0.55 -0.01 -0.02 0.05' -or (Get-Content $other).Trim() -ne '0.7 -0.16 0.11 0.08'){throw 'Wrong per-table positions'}
        }else{
            # Cabinet defaults move by the amount adjusted, from 0.70 -0.2 0.1 0.1: by -0.01 -0.02 +0.03 in the
            # first game and +0.04 +0.01 -0.02 in the second. The first table has its own position, which moves
            # with the first game's adjustment. The second table gets no file of its own.
            if((Test-Path $other) -or $first -ne '0.55 -0.01 -0.02 0.05' -or $global -ne '0.7 -0.17 0.09 0.11'){throw "Wrong shared position $global, first table $first"}
        }
    }
    if($BackToBack -ne 'global' -and $global -ne '0.70 -0.2 0.1 0.1'){throw 'Cabinet defaults changed'}
    "PASS back-to-back $BackToBack"
    return
}
if($Standalone109 -and ($NextGame -or $CabinetOverlay)){
    if(Test-Path "$dir\settings\height-lock.txt"){throw 'Previous game capture survived another game'}
    if($CabinetOverlay){"PASS cabinet overlay lifecycle and next-game capture invalidation. Eye images in $dir"}
    else{'PASS another game invalidates pending capture'}
    return
}
if (!(Select-String -Path "$dir\settings\height-lock.txt" -Pattern "^v4 \d+ \d+ $source 0\.02000000 ")) {throw 'Direct height lock missing'}
if((Get-Content "$dir\settings\cabinet.txt") -ne '0.70 -0.2 0.1 0.1'){throw 'Cabinet profile changed'}
if([IO.File]::ReadAllText("$dir\settings\$key.recent") -ne (Resolve-Path $Table).Path){throw 'Direct recent table missing'}
'PASS direct launch uses managed table key, local position and recent history'
"PASS automatic plugin load with installed OpenXR loader in $dir"

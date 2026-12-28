param(
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$OpenXRInclude,
    [Parameter(Mandatory)][string]$Table,
    [Parameter(Mandatory)][string]$TestDirectory,
    [switch]$TestOnly
)
$ErrorActionPreference='Stop'
$package=Split-Path $PSScriptRoot
$exe=Join-Path $package 'DockAlign.exe'
$dll=Join-Path $package 'layer\DockAlign.dll'
$include=(Resolve-Path $OpenXRInclude).Path
$cc=(Resolve-Path $Compiler).Path
$tablePath=(Resolve-Path $Table).Path
$test=(New-Item -ItemType Directory -Path (Join-Path $TestDirectory ([guid]::NewGuid().ToString())) -Force).FullName
if (!$TestOnly) {
    & "$PSScriptRoot\Build.ps1" -Compiler $cc -OpenXRInclude $include
}
$capture=New-Item -ItemType Directory -Path "$test\capture"
Copy-Item -LiteralPath $exe -Destination $capture.FullName
$controls=New-Item -ItemType Directory -Path "$test\controls"
Copy-Item -LiteralPath $exe -Destination $controls.FullName
Copy-Item "$package\plugin" $controls.FullName -Recurse
Copy-Item "$package\layer" $controls.FullName -Recurse
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 "/out:$test\ControlsTest.exe" "$PSScriptRoot\ControlsTest.cs"
if ($LASTEXITCODE) {throw 'Controller test compilation failed'}
& "$test\ControlsTest.exe" "$capture\DockAlign.exe" --capture $tablePath
if ($LASTEXITCODE) {throw 'Height capture test failed'}
& "$test\ControlsTest.exe" "$controls\DockAlign.exe" --virtual
if ($LASTEXITCODE) {throw 'Controller test failed'}
& $cc "-I$include" -municode "$PSScriptRoot\SoundTest.c" -lole32 -lshell32 -o "$test\SoundTest.exe"
if ($LASTEXITCODE) {throw 'Sound test compilation failed'}
& "$test\SoundTest.exe" "$test\test-sounds.txt"
if ($LASTEXITCODE) {throw 'Sound test failed'}
& $cc -DMOCK -shared "-I$include" "$PSScriptRoot\simulation.c" -o "$test\mock.dll"
if ($LASTEXITCODE) {throw 'Mock compilation failed'}
& $cc "-I$include" "$PSScriptRoot\simulation.c" -o "$test\simulation.exe"
if ($LASTEXITCODE) {throw 'Simulation compilation failed'}
'{"file_format_version":"1.0.0","runtime":{"library_path":".\\mock.dll"}}' | Set-Content -Encoding ascii "$test\runtime.json"
$original="$env:APPDATA\VPinballX\10.8\VPinballX.ini"
$hash=(Get-FileHash $original).Hash
$assembly=[Reflection.Assembly]::LoadFrom($exe)
$configure=$assembly.GetType('DockAlign').GetMethod('Configure',[Reflection.BindingFlags]'Static,NonPublic')
'97.5'|Set-Content -Encoding ascii "$test\scale-percent.txt"
$start=$configure.Invoke($null,@($tablePath,$test,'70'))
$width=$assembly.GetType('DockAlign').GetMethod('TableWidth',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($tablePath))
$side=[regex]::Match($start.Arguments,'-TableIni "([^"]+)"').Groups[1].Value
$match=Select-String -LiteralPath $side -Pattern '^LockbarWidth = ([0-9.]+)'
if(!$match -or [math]::Abs([double]$match.Matches[0].Groups[1].Value-$width*0.975) -gt 0.00001){throw 'Incorrect per-table startup width'}
'PASS private launcher applies 97.5 percent to native table width'
if ($start.EnvironmentVariables['SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS'] -ne '1') {throw 'Missing background controller input for VR'}
if (!$start.Arguments.Contains('-TableIni "') -or !$start.Arguments.Contains('-Play "'+$tablePath+'"')) {throw 'Missing private table settings or play argument'}
$ini=Join-Path $test 'VPinballX.ini'
if (!(Select-String -Path $ini -Pattern '^Mapping.VRControllerCalibration = .*OpenXR;12')) {throw 'Missing alignment action'}
$bytes=[Text.Encoding]::GetEncoding(28591)
$content=$bytes.GetString([IO.File]::ReadAllBytes($ini))
$content=$content.Replace('Mapping.VRControllerCalibration = OpenXR;12','Mapping.VRControllerCalibration = OpenXR;12 | Key;62')
[IO.File]::WriteAllBytes($ini,$bytes.GetBytes($content))
$start=$configure.Invoke($null,@($tablePath,$test,'70'))
if (!(Select-String -Path $ini -SimpleMatch 'Mapping.VRControllerCalibration = OpenXR;12 | Key;62')) {throw 'Secondary binding lost'}
if ((Get-FileHash $original).Hash -ne $hash) {throw 'Original settings changed'}
Write-Output 'PASS isolated configuration, quoted table arguments, repeat setup and secondary binding retention.'
# Exercise the exact child environment, replacing the player and runtime with a test client and simulated poses.
'0.70 0.03 0.05 -0.02' | Set-Content -Encoding ascii "$test\cabinet.txt"
'off off' | Set-Content -Encoding ascii "$test\alignment-sounds.txt"
$start.EnvironmentVariables['XR_RUNTIME_JSON']="$test\runtime.json"
$start.FileName="$test\simulation.exe"
$start.Arguments='"C:\vPinball\VisualPinball\openxr_loader64.dll" "'+$test+'\mock.dll"'
$isolated="$test\exit-check"
$null=New-Item -ItemType Directory "$isolated\settings"
Copy-Item $exe $isolated
Copy-Item "$package\layer" $isolated -Recurse
Copy-Item "$test\cabinet.txt","$test\alignment-sounds.txt" "$isolated\settings"
'1'|Set-Content -Encoding ascii "$isolated\settings\auto-save.txt"
$width=$assembly.GetType('DockAlign').GetMethod('TableWidth',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($tablePath))
'105.0' | Set-Content -Encoding ascii "$isolated\settings\scale-percent.txt"
$start.EnvironmentVariables['TEST_NATIVE_M']=($width*1.05/100).ToString([Globalization.CultureInfo]::InvariantCulture)
$start.EnvironmentVariables['TEST_FINAL_Y']='7.25'
$start.EnvironmentVariables['XR_API_LAYER_PATH']="$isolated\layer"
$start.EnvironmentVariables['DOCKALIGN_PROFILE']="$isolated\settings\cabinet.txt"
$start.EnvironmentVariables['DOCKALIGN_LOG']="$isolated\settings\alignment.log"
$start.WorkingDirectory=$isolated
@('[Player]','LockbarHeight = 87','[PlayerVR]','ControllerCabZOffset = 3','TableOffsetZ = 4') | Set-Content -Encoding ascii "$isolated\baseline.ini"
@('[PlayerVR]','TableOffsetZ = 1') | Set-Content -Encoding ascii "$isolated\table.ini"
$start.Arguments+=' -Ini "'+$isolated+'\baseline.ini" -TableIni "'+$isolated+'\table.ini"'
$start.RedirectStandardOutput=$true
$start.RedirectStandardError=$true
$process=[Diagnostics.Process]::Start($start)
$stdout=$process.StandardOutput.ReadToEndAsync()
$stderr=$process.StandardError.ReadToEndAsync()
if (!$process.WaitForExit(60000)) { $process.Kill(); throw 'Simulation exceeded one minute' }
Write-Output $stdout.Result
if ($process.ExitCode) {throw "Simulation failed $($process.ExitCode) $($stderr.Result)"}
if (!(Select-String -Path "$isolated\settings\height-lock.txt" -Pattern '^v4 \d+ \d+ private 0\.02000000 ')) {throw 'Private height lock missing'}
for($i=0;$i -lt 100 -and !(Test-Path "$isolated\settings\last-save.txt");$i++){Start-Sleep -Milliseconds 100}
if((Get-Content "$isolated\settings\cabinet.txt") -ne '0.55 0.01 0.02 -0.01'){throw "Silent exit capture failed in $isolated"}
if((Get-FileHash $original).Hash -ne $hash){throw 'Global settings changed'}
'PASS real layer launched silent helper, waited for final settings and saved three axes with no UI.'
# Repeat the actual exit-helper path in table-only mode. The simulated game
# writes its final calibration to the override, leaving a distinct global file.
$key=$assembly.GetType('DockAlign').GetMethod('TableKey',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($tablePath))
$local="$isolated\settings\$key.position"
'0.70 0.03 0.05 -0.02'|Set-Content -Encoding ascii $local
'1 table'|Set-Content -Encoding ascii "$isolated\settings\auto-save.txt"
$start.EnvironmentVariables['TEST_POSITION_FILE']=$local
$globalHash=(Get-FileHash "$isolated\settings\cabinet.txt").Hash
$start.RedirectStandardOutput=$false
$start.RedirectStandardError=$false
$process=[Diagnostics.Process]::Start($start)
if (!$process.WaitForExit(60000)) { $process.Kill(); throw 'Table profile simulation timed out' }
if($process.ExitCode){throw 'Table profile simulation failed'}
for($i=0;$i -lt 100 -and (Get-Content $local) -ne '0.55 0.01 0.02 -0.01';$i++){Start-Sleep -Milliseconds 100}
if((Get-Content $local) -ne '0.55 0.01 0.02 -0.01'){throw 'Table-only exit failed'}
if((Get-FileHash "$isolated\settings\cabinet.txt").Hash -ne $globalHash){throw 'Table-only exit changed cabinet defaults'}
if([IO.File]::ReadAllText("$isolated\settings\$key.recent") -ne $tablePath){throw 'Missing private recent table'}
'PASS private launch, table position reload, recent history and table-only three-axis exit with cabinet unchanged.'
# VPX 10.9 rumbles the Quest controllers. Only the X-Arcade cabinet type mutes them.
$modeFile="$isolated\settings\cabinet-mode.txt"
$vibrationLog="$isolated\settings\alignment.log"
foreach($case in @(@('muted',''),@('muted','xr'),@('kept','generic'),@('kept','pinone'))){
    if($case[1]){$case[1]|Set-Content -Encoding ascii $modeFile}elseif(Test-Path $modeFile){Remove-Item -LiteralPath $modeFile}
    if(Test-Path $vibrationLog){Remove-Item -LiteralPath $vibrationLog}
    $start.EnvironmentVariables['TEST_VIBRATION']=$case[0]
    $process=[Diagnostics.Process]::Start($start)
    if (!$process.WaitForExit(60000)) { $process.Kill(); throw 'Vibration simulation timed out' }
    if($process.ExitCode){throw "Vibration simulation failed ($($case[0]) '$($case[1])')"}
    $told=@(Select-String -LiteralPath $vibrationLog -SimpleMatch 'vibration from VPX is muted on the X-Arcade').Count
    $asked=@(Select-String -LiteralPath $vibrationLog -SimpleMatch 'VPX asked the Quest controllers to vibrate').Count
    $want=[int]($case[0] -eq 'muted')
    if($told -ne $want -or $asked -ne $want){throw "Vibration log wrong ($($case[0]) '$($case[1])'): $told $asked"}
}
$start.EnvironmentVariables.Remove('TEST_VIBRATION')
if(Test-Path $modeFile){Remove-Item -LiteralPath $modeFile}
'PASS Quest controller vibration muted for the X-Arcade (no file, xr) and kept for generic and pinone, logged once.'
Write-Output "Simulation log in $test"

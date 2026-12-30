param(
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$OpenXRInclude,
    [Parameter(Mandatory)][string]$Table,
    [Parameter(Mandatory)][string]$TestDirectory,
    # Glass height at the lockbar end of $Table in cm, read by some other tool.
    [Parameter(Mandatory)][double]$GlassCm
)
# The layer cancels the table's own glass height (VPX's default 210 units for every
# table unless standard-height.txt says otherwise) and a table-only save keeps the
# height that gave. Run after Build.ps1, in its own PowerShell process (it loads
# DockAlign.exe). A table whose glass is not the default tests the no-file case best.
$ErrorActionPreference='Stop'
$inv=[Globalization.CultureInfo]::InvariantCulture
$package=Split-Path $PSScriptRoot
$exe=Join-Path $package 'DockAlign.exe'
$include=(Resolve-Path $OpenXRInclude).Path
$cc=(Resolve-Path $Compiler).Path
$tablePath=(Resolve-Path $Table).Path
$test=(New-Item -ItemType Directory -Path (Join-Path $TestDirectory ([guid]::NewGuid().ToString())) -Force).FullName
& $cc -DMOCK -shared "-I$include" "$PSScriptRoot\simulation.c" -o "$test\mock.dll"
if ($LASTEXITCODE) {throw 'Mock compilation failed'}
& $cc "-I$include" "$PSScriptRoot\simulation.c" -o "$test\simulation.exe"
if ($LASTEXITCODE) {throw 'Simulation compilation failed'}
'{"file_format_version":"1.0.0","runtime":{"library_path":".\\mock.dll"}}' | Set-Content -Encoding ascii "$test\runtime.json"
$assembly=[Reflection.Assembly]::LoadFrom($exe)
$type=$assembly.GetType('DockAlign')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
'97.5'|Set-Content -Encoding ascii "$test\scale-percent.txt"
$start=$type.GetMethod('Configure',$flags).Invoke($null,@($tablePath,$test,'70'))
$width=$type.GetMethod('TableWidth',$flags).Invoke($null,@($tablePath))
$key=$type.GetMethod('TableKey',$flags).Invoke($null,@($tablePath))
$start.EnvironmentVariables['XR_RUNTIME_JSON']="$test\runtime.json"
$start.FileName="$test\simulation.exe"
$start.EnvironmentVariables['TEST_NATIVE_M']=($width*1.05/100).ToString($inv)
$start.EnvironmentVariables['TEST_FINAL_Y']='7.25'
$start.UseShellExecute=$false

function Invoke-Case([string]$name,[string]$auto,[string]$standardText,[double]$shift,[switch]$Calibrated){
    $home2="$test\$name"
    $null=New-Item -ItemType Directory "$home2\settings"
    if($Calibrated){'1' | Set-Content -Encoding ascii "$home2\settings\auto-calibrated.txt"}
    Copy-Item $exe $home2
    Copy-Item "$package\layer" $home2 -Recurse
    '0.70 0.03 0.05 -0.02' | Set-Content -Encoding ascii "$home2\settings\cabinet.txt"
    'off off' | Set-Content -Encoding ascii "$home2\settings\alignment-sounds.txt"
    '105.0' | Set-Content -Encoding ascii "$home2\settings\scale-percent.txt"
    $auto | Set-Content -Encoding ascii "$home2\settings\auto-save.txt"
    if($standardText){$standardText | Set-Content -Encoding ascii "$home2\settings\standard-height.txt"}
    @('[Player]','LockbarHeight = 87','[PlayerVR]','ControllerCabZOffset = 3','TableOffsetZ = 4') | Set-Content -Encoding ascii "$home2\baseline.ini"
    @('[PlayerVR]','TableOffsetZ = 1') | Set-Content -Encoding ascii "$home2\table.ini"
    $start.Arguments='"C:\vPinball\VisualPinball\openxr_loader64.dll" "'+$test+'\mock.dll" -Ini "'+$home2+'\baseline.ini" -TableIni "'+$home2+'\table.ini"'
    $start.EnvironmentVariables['XR_API_LAYER_PATH']="$home2\layer"
    $start.EnvironmentVariables['DOCKALIGN_PROFILE']="$home2\settings\cabinet.txt"
    $start.EnvironmentVariables['DOCKALIGN_LOG']="$home2\settings\alignment.log"
    $start.EnvironmentVariables['TEST_STANDARD']=$shift.ToString('R',$inv)
    $start.WorkingDirectory=$home2
    $process=[Diagnostics.Process]::Start($start)
    if (!$process.WaitForExit(90000)) { $process.Kill(); throw "$name simulation timed out" }
    if ($process.ExitCode) {throw "$name simulation failed $($process.ExitCode) in $home2"}
    for($i=0;$i -lt 100 -and !(Test-Path "$home2\settings\last-save.txt");$i++){Start-Sleep -Milliseconds 100}
    $home2
}
function Assert-Line([string]$file,[string]$pattern,[string]$what){
    if(!(Select-String -LiteralPath $file -Pattern $pattern)){throw "$what missing in $file"}
}

# The layer applies glass x scale. Ask for 6 cm less than that: the table must rise 6 cm.
$glass=$GlassCm*1.05
$want=($glass-6).ToString('0.######',$inv)

$h=Invoke-Case 'off' '1' 'off' 0
if((Get-Content "$h\settings\cabinet.txt") -ne '0.55 0.01 0.02 -0.01'){throw "With off the save changed: $(Get-Content "$h\settings\cabinet.txt")"}
Assert-Line "$h\settings\alignment.log" '^Standard height off\.' 'Off log line'
Assert-Line "$h\settings\height-lock.txt" '^StandardHeight=0\.00000000$' 'Zero standard in the lock'
'PASS off in standard-height.txt: deliveries, lock and save unchanged.'

# No file: the table lands as if its glass were VPX's default 210 units.
$default=210*2.54*1.0625/50
$shift=[Math]::Round(($GlassCm-$default)*1.05/100,6)
$h=Invoke-Case 'default' '1' '' $shift
$moved=[Math]::Abs($shift*100).ToString('0.0',$inv).Replace('.','\.')
Assert-Line "$h\settings\alignment.log" ('^Standard height\. Table glass '+$glass.ToString('0.0',$inv).Replace('.','\.')+' cm, wanted '+($default*1.05).ToString('0.0',$inv).Replace('.','\.')+' cm, table moved [+-]'+$moved+' cm\.$') 'Default log line'
if((Get-Content "$h\settings\cabinet.txt") -ne '0.55 0.01 0.02 -0.01'){throw "Default cabinet save should hold the movement only: $(Get-Content "$h\settings\cabinet.txt")"}
"PASS no file: table moved $(($shift*100).ToString('0.0',$inv)) cm to the default glass height, cabinet save kept the movement only."

$h=Invoke-Case 'cabinet' '1' $want 0.06
Assert-Line "$h\settings\alignment.log" ('^Standard height\. Table glass '+$glass.ToString('0.0',$inv).Replace('.','\.')+' cm, wanted .* cm, table moved \+6\.0 cm\.$') 'Standard height log line'
Assert-Line "$h\settings\height-lock.txt" '^StandardHeight=0\.0(600000|599999)\d$' 'Standard in the lock'
if((Get-Content "$h\settings\cabinet.txt") -ne '0.55 0.01 0.02 -0.01'){throw "Cabinet save should hold the movement only: $(Get-Content "$h\settings\cabinet.txt")"}
if(Test-Path "$h\settings\$key.position"){throw 'Cabinet save created a table position'}
'PASS standard raised every delivery 6 cm, glass matched the independent reading, cabinet save kept the movement only.'

$h=Invoke-Case 'table' '1 table' $want 0.06
$local="$h\settings\$key.position"
for($i=0;$i -lt 100 -and !(Test-Path $local);$i++){Start-Sleep -Milliseconds 100}
if(!(Test-Path $local)){throw "No table position saved in $h"}
# Cabinet 0.02 up + standard 0.06 = 0.08 delivered, moved -0.03 by the player.
if((Get-Content $local) -ne '0.55 0.01 0.02 0.05'){throw "Table-only save lost the standard height: $(Get-Content $local)"}
if((Get-Content "$h\settings\cabinet.txt") -ne '0.55 0 0 0.02'){throw 'Table-only save changed cabinet defaults'}
'PASS first table-only save holds cabinet + standard + movement, cabinet defaults unchanged.'

# Automatic: the first adjustment goes to cabinet defaults and marks the calibration.
$h=Invoke-Case 'auto-first' '1 auto' $want 0.06
if((Get-Content "$h\settings\cabinet.txt") -ne '0.55 0.01 0.02 -0.01'){throw "Automatic first save should update cabinet defaults: $(Get-Content "$h\settings\cabinet.txt")"}
if(Test-Path "$h\settings\$key.position"){throw 'Automatic first save created a table position'}
if(!(Test-Path "$h\settings\auto-calibrated.txt")){throw 'Automatic first save did not mark the calibration'}
'PASS Automatic: first adjustment updated cabinet defaults and marked the calibration.'

# Automatic after that: the adjustment is saved for the table only.
$h=Invoke-Case 'auto-later' '1 auto' $want 0.06 -Calibrated
$local="$h\settings\$key.position"
for($i=0;$i -lt 100 -and !(Test-Path $local);$i++){Start-Sleep -Milliseconds 100}
if(!(Test-Path $local)){throw "Automatic later save made no table position in $h"}
if((Get-Content $local) -ne '0.55 0.01 0.02 0.05'){throw "Automatic later save is wrong: $(Get-Content $local)"}
if((Get-Content "$h\settings\cabinet.txt") -ne '0.55 0 0 0.02'){throw 'Automatic later save changed cabinet defaults'}
'PASS Automatic: a later adjustment saved for the table only, cabinet defaults unchanged.'

$h=Invoke-Case 'invalid' '1' '55' 0
Assert-Line "$h\settings\alignment.log" '^Standard height ignored\.' 'Out-of-range warning'
if((Get-Content "$h\settings\cabinet.txt") -ne '0.55 0.01 0.02 -0.01'){throw 'Out-of-range value changed the save'}
'PASS out-of-range value ignored with a log line.'
Write-Output "Logs in $test"

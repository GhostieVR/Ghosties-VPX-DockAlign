param(
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$OpenXRInclude
)
$ErrorActionPreference='Stop'
$package=Split-Path $PSScriptRoot
$exe=Join-Path $package 'DockAlign.exe'
$dll=Join-Path $package 'layer\DockAlign.dll'
$include=(Resolve-Path $OpenXRInclude).Path
$cc=(Resolve-Path $Compiler).Path
& $cc -Wall -O2 -shared "-I$include" "$PSScriptRoot\align.c" "$PSScriptRoot\cabinet_xr.c" -lwinmm -lole32 -lshell32 -lgdi32 -luser32 -ld3d11 -ldxgi -o $dll
if ($LASTEXITCODE) {throw 'Layer compilation failed'}
& $cc -Wall -O2 -shared "$PSScriptRoot\plugin.c" -ladvapi32 -lversion -luser32 -lwinmm -o "$package\plugin\DockAlignPlugin.dll"
if ($LASTEXITCODE) {throw 'Plugin compilation failed'}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 "/out:$exe" "/win32icon:$PSScriptRoot\Ghost.ico" "/resource:$PSScriptRoot\Ghost.png,Ghost.png" "$PSScriptRoot\Capture.cs" "$PSScriptRoot\Theme.cs" "$PSScriptRoot\DockAlign.cs" /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll "$PSScriptRoot\Updates.cs" "$PSScriptRoot\Preferences.cs" "$PSScriptRoot\Purple.cs" "$PSScriptRoot\ControlSetup.cs" "$PSScriptRoot\Automatic.cs" "$PSScriptRoot\Cabinet.cs" "$PSScriptRoot\Hardware.cs" "$PSScriptRoot\Actions.cs" "$PSScriptRoot\Sounds.cs" "$PSScriptRoot\Plunger.cs" "$PSScriptRoot\Status.cs" "$PSScriptRoot\Setup.cs" "$PSScriptRoot\Tuning.cs" "$PSScriptRoot\Tables.cs"
if ($LASTEXITCODE) {throw 'Settings utility compilation failed'}

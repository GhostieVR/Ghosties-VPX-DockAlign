param([string]$TestDirectory=$env:TEMP,[switch]$Live)
$ErrorActionPreference='Stop'
$dir=(New-Item -ItemType Directory -Path (Join-Path $TestDirectory ([guid]::NewGuid().ToString()))).FullName
$files=Get-ChildItem $PSScriptRoot -Filter *.cs | Where-Object Name -ne 'ControlsTest.cs' | ForEach-Object FullName
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /reference:System.Runtime.Serialization.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll '/main:DockAlign.PreferenceTests' "/out:$dir\Test.exe" $files
if($LASTEXITCODE){throw 'Preference test compilation failed'}
if($Live){ & "$dir\Test.exe" $dir live }else{ & "$dir\Test.exe" $dir }
if($LASTEXITCODE){throw 'Preference tests failed'}

param([string]$TestDirectory=$env:TEMP,[string]$Notes='',[switch]$Live)
$ErrorActionPreference='Stop'
$dir=(New-Item -ItemType Directory (Join-Path $TestDirectory ([guid]::NewGuid().ToString()))).FullName
$pkg=Split-Path $PSScriptRoot
Copy-Item "$pkg/DockAlign.exe","$pkg/plugin","$pkg/layer" $dir -Recurse
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll "/out:$dir/UpdateTest.exe" "$PSScriptRoot\tests\UpdateTest.cs"
if($LASTEXITCODE){throw 'Update test compilation failed'}
Push-Location $dir
try{
    if($Live){ & "$dir/UpdateTest.exe" $Notes live }else{ & "$dir/UpdateTest.exe" $Notes }
    if($LASTEXITCODE){throw "Update checks failed in $dir"}
    "Update screenshots in $dir"
}finally{Pop-Location}

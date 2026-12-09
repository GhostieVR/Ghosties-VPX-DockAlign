param([string]$TestDirectory=$env:TEMP,[string]$Player109,[string]$Player108)
$ErrorActionPreference='Stop'
$dir=(New-Item -ItemType Directory (Join-Path $TestDirectory ([guid]::NewGuid().ToString()))).FullName
$pkg=Split-Path $PSScriptRoot
Copy-Item "$pkg/DockAlign.exe","$pkg/plugin","$pkg/layer" $dir -Recurse
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 "/out:$dir/TableUi.exe" "$PSScriptRoot\tests\TableUi.cs"
if($LASTEXITCODE){throw 'Table UI test compilation failed'}
Push-Location $dir
try{
    if($Player109 -and $Player108){ & "$dir/TableUi.exe" $Player109 $Player108 }else{ & "$dir/TableUi.exe" }
    if($LASTEXITCODE){throw "Table UI checks failed in $dir"}
    "Table UI screenshots in $dir"
}finally{Pop-Location}

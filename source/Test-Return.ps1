param([Parameter(Mandatory)][string]$Compiler,[string]$TestDirectory=$env:TEMP)
$ErrorActionPreference='Stop'
# Run separately from other synthetic VPX hosts. The real launcher checks for them.
if(Get-Process VPinballX_BGFX64 -ErrorAction SilentlyContinue){throw 'Run this check when no VPX test or game is open.'}
$dir=(New-Item -ItemType Directory (Join-Path $TestDirectory ([guid]::NewGuid()))).FullName
$hostDir=(New-Item -ItemType Directory "$dir\test player").FullName
$pkg=Split-Path $PSScriptRoot
Copy-Item "$pkg\DockAlign.exe","$pkg\layer","$pkg\plugin" $dir -Recurse
New-Item -ItemType Directory "$dir\settings" | Out-Null
[IO.File]::WriteAllText("$dir\settings\launch-folder.txt",$hostDir)
$exe="$hostDir\VPinballX_BGFX64.exe"
@"
#include <stdio.h>
#include <windows.h>
int main(int argc,char **argv){
    if(argc==1){
        FILE *f=fopen("returned.txt","w");if(!f)return 3;
        fputs("returned",f);fclose(f);return 0;
    }
    FILE *f=fopen("../settings/alignment.log","w");if(!f)return 4;
    if(argv[1][0]=='p')fputs("VPX headset detection. Waiting for a VR game session.\n",f);
    else fprintf(f,"OpenXR session started in VPX %lu.\n",GetCurrentProcessId()+(argv[1][0]=='s'));
    fputs("A later unrelated log line.\n",f);fclose(f);
    return argv[1][0]=='c';
}
"@ | Set-Content "$dir\host.c" -Encoding ascii
& $Compiler "$dir\host.c" -o $exe
if($LASTEXITCODE){throw 'Test host compilation failed'}
('#define STANDALONE_7267_HASH "'+(Get-FileHash $exe).Hash+'"') | Set-Content "$dir\hash.h" -Encoding ascii
& $Compiler -shared -include "$dir\hash.h" "$PSScriptRoot\plugin.c" -ladvapi32 -lversion -luser32 -lwinmm -o "$dir\plugin\DockAlignPlugin.dll"
if($LASTEXITCODE){throw 'Test plugin compilation failed'}
Add-Type -AssemblyName System.Windows.Forms
$t=[Reflection.Assembly]::LoadFrom("$dir\DockAlign.exe").GetType('DockAlign')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$form=[Activator]::CreateInstance($t,$flags,$null,[object[]]@(,$null),$null)
function SetField($name,$value){$t.GetField($name,$flags).SetValue($form,$value)}
function Poll{$t.GetMethod('Poll',$flags).Invoke($form,$null)}
try {
    foreach($mode in 'probe','stale','crash','blocked','delayed','ok'){
        $marker="$hostDir\returned.txt"
        if(Test-Path $marker){Remove-Item -LiteralPath $marker}
        $p=[Diagnostics.Process]::Start((New-Object Diagnostics.ProcessStartInfo -Property @{FileName=$exe;WorkingDirectory=$hostDir;Arguments=$mode;UseShellExecute=$false;CreateNoWindow=$true}))
        if(!$p.WaitForExit(8000)){throw 'Host timeout'}
        SetField game $p
        SetField launchedPid $p.Id
        SetField launchedFolder $hostDir
        $guard=$null
        if($mode -in 'blocked','delayed'){$guard=[IO.File]::Open("$dir\settings\alignment-write.lock",'OpenOrCreate','Write','None')}
        try {
            Poll
            if($guard){
                if(Test-Path $marker){throw 'Reopened while save held the lock'}
                if($mode -eq 'delayed'){$guard.Dispose()}else{SetField returnDeadline ([Environment]::TickCount-1)}
                Poll
            }
        }finally{if($guard){$guard.Dispose()}}
        $expected=$mode -in 'ok','delayed'
        for($i=0;$i -lt 40 -and $expected -and !(Test-Path $marker);$i++){Start-Sleep -Milliseconds 50}
        Start-Sleep -Milliseconds 150
        if((Test-Path $marker) -ne $expected){throw "Unexpected return for $mode"}
        "PASS frontend process $mode"
    }
}finally{$form.Dispose()}

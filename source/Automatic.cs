using System;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed partial class DockAlign {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadLibraryW(string path);
    [DllImport("kernel32.dll",ExactSpelling=true)]
    static extern IntPtr GetProcAddress(IntPtr module,string name);
    [DllImport("kernel32.dll")]static extern bool FreeLibrary(IntPtr module);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)]
    delegate int CheckBuild(string exe,string root,int ask);
    // Standalone has no version resource. Use the same fingerprints as the plugin.
    const int QueryProfileFamily=-1;
    // 1 when the games list features can run: a verified standalone (7267, 7328, 7447), or another
    // 10.9 standalone player whose own PDB supplies the layout (a release after 10.9.0 must be allowed first).
    const int QueryGamesList=-2;
    static int Compatibility(string exe,int ask){
        exe=Path.GetFullPath(exe);
        if(!File.Exists(exe))return 0;
        if(ask>0)Directory.CreateDirectory(Data);
        IntPtr dll=LoadLibraryW(Path.Combine(Home,"plugin","DockAlignPlugin.dll"));
        if(dll==IntPtr.Zero)throw new IOException("Keep the supplied plugin folder beside DockAlign.exe.");
        try{
            IntPtr proc=GetProcAddress(dll,"DockAlignCheckBuild");
            if(proc==IntPtr.Zero)throw new IOException("Update the plugin folder beside DockAlign.exe.");
            return ((CheckBuild)Marshal.GetDelegateForFunctionPointer(proc,typeof(CheckBuild)))(exe,Home,ask);
        }finally{FreeLibrary(dll);}
    }
    static string BuildLabel(int state){
        switch(state){
            case 1:return "Supported";
            case 2:case 3:case 4:return "Newer VPX release";
            default:return "Unsupported or missing";
        }
    }
    static int RequireBuild(string exe){
        int state=Compatibility(exe,0);
        if(state==2)state=Compatibility(exe,1);
        if(state==0)throw new Exception("Alignment needs VPinballX_BGFX64.exe, Windows x64, version 10.8.1 build 5436 or later. You can still launch VPX directly.");
        if(state!=1 && state!=3)throw new Exception("Alignment is off for this build. Open VPX directly to play, or select this executable under Automatic alignment and choose Compatibility settings.");
        return state;
    }
    static bool PluginCurrent(string folder){
        string installed=Path.Combine(folder,"plugins","DockAlign","DockAlignPlugin.dll");
        string supplied=Path.Combine(Home,"plugin","DockAlignPlugin.dll");
        return File.Exists(installed)&&File.Exists(supplied)&&Hash(File.ReadAllBytes(installed))==Hash(File.ReadAllBytes(supplied));
    }
    static string cachedExe;
    static DateTime cachedWrite;
    static long cachedLength;
    static bool cached109;
    static bool Is109(string folder){
        var file=new FileInfo(Path.Combine(folder,"VPinballX_BGFX64.exe"));
        if(!file.Exists)return false;
        if(file.FullName!=cachedExe || file.LastWriteTimeUtc!=cachedWrite || file.Length!=cachedLength){
            var v=FileVersionInfo.GetVersionInfo(file.FullName);
            cached109=v.FileMajorPart==10 && v.FileMinorPart==9;
            if(v.FileMajorPart==0)cached109=Compatibility(file.FullName,QueryProfileFamily)==109;
            cachedExe=file.FullName;
            cachedWrite=file.LastWriteTimeUtc;
            cachedLength=file.Length;
        }
        return cached109;
    }
    // A replacement standalone executable may have no Windows version resource.
    // Never interpret an unidentified replacement as permission to edit 10.8.
    static void RequireInputTarget(){
        string exe=Path.Combine(Root,"VPinballX_BGFX64.exe");
        if(File.Exists(exe) && FileVersionInfo.GetVersionInfo(exe).FileMajorPart==0 && !Is109(Root))
            throw new IOException("Cannot identify the VPX settings folder for this executable. Select a supported build before saving controls.");
        if(!File.Exists(exe) && Directory.Exists(Path.Combine(Root,"plugins","DockAlign")))
            throw new IOException("The selected VPX executable is missing. Select the player before saving controls.");
    }
    static string GlobalProfile(bool newer){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "VPinballX",newer?"10.9":"10.8","VPinballX.ini");
    }
    static string Normal {get{return GlobalProfile(Is109(Root));}}
    static string PlayerData(string data,bool newer){return newer?Path.Combine(data,"10.9"):data;}
    static string InputData {get{return PlayerData(Data,Is109(Root));}}
    static string ControlSource {get{return Is109(Root) && OwnsNormal()?Normal:PrivateIni;}}
    static string AutoFile { get { return Path.Combine(Data,"automatic-folder.txt"); } }
    static string AutoRoot { get { return File.Exists(AutoFile)?File.ReadAllText(AutoFile).Trim():Root; } }
    static bool EnabledForNormal(string file) {
        return File.Exists(file) && Read(File.ReadAllText(file,Bytes),"Plugin.DockAlign","Enable")=="1";
    }
    static readonly Color WarningAmber=Color.FromArgb(255,200,95);
    const string PluginUpdate="Plugin update available. Close VPX and select Install or refresh.";
    const string PluginReady="Automatic alignment is on and the plugin is current.";
    static string PermissionLabel(int state){
        switch(state){
            case 1:case 3:return "Alignment enabled";
            case 4:return "Alignment skipped for this build";
            case 2:return "Choose whether to allow alignment";
            default:return "Alignment unavailable";
        }
    }
    static bool SelectedLinked(){return LinkedTo(Root);}
    static bool OwnsNormal(){return SelectedLinked() || (Is109(Root)==Is109(AutoRoot) && LinkedTo(AutoRoot));}
    static bool LinkedTo(string folder){
        string target=Path.Combine(folder,"plugins","DockAlign");
        string file=Path.Combine(target,"home.bin");
        return File.Exists(Path.Combine(target,"plugin.cfg")) && File.Exists(Path.Combine(target,"DockAlignPlugin.dll")) &&
            File.Exists(file) && String.Equals(Encoding.Unicode.GetString(File.ReadAllBytes(file)),Home,
            StringComparison.OrdinalIgnoreCase) && EnabledForNormal(GlobalProfile(Is109(folder)));
    }
    static string PluginStatus(string folder,int state){
        if(state==0)return "Choose VPinballX_BGFX64.exe from VPX BGFX for Windows x64, version 10.8.1 build 5436 or later.";
        if(state!=1 && state!=3)return "Open Compatibility settings to allow alignment for this newer VPX release.";
        string target=Path.Combine(folder,"plugins","DockAlign");
        if(File.Exists(Path.Combine(target,"DockAlignPlugin.dll")) && !PluginCurrent(folder))return PluginUpdate;
        if(!LinkedTo(folder))return "Automatic alignment is off. Close VPX and select Install or refresh to enable it.";
        return PluginReady;
    }
    static void RequireClosed() {
        if(Process.GetProcesses().Any(p=>p.ProcessName.StartsWith("VPinballX",StringComparison.OrdinalIgnoreCase)
            && !SeparateLegacyLauncher(p)))
            throw new Exception("Close VPX before changing automatic setup so it cannot overwrite your settings.");
    }
    static bool SeparateLegacyLauncher(Process p){
        if(!p.ProcessName.Equals("VPinballX_GL64_Launcher",StringComparison.OrdinalIgnoreCase))return false;
        try{return p.MainModule.FileVersionInfo.FileVersion.StartsWith("10.8.0.",StringComparison.Ordinal);}
        catch{return false;}
    }
    static string MergeCabinet(string current,string saved,string id,string rod) {
        foreach(string device in new[]{id,rod})
            if(!Regex.IsMatch(device,@"^SDLJoy_[0-9a-f]{32}_[1-9]\d*$"))
                throw new Exception("Check the saved cabinet and plunger devices in control setup.");
        var devices=Read(current,"Input","Devices").Split(';').Where(x=>x.Length>0).ToList();
        foreach(string device in new[]{id,rod}) if(!devices.Contains(device)) devices.Add(device);
        current=Put(current,"Input","Devices",String.Join(";",devices));
        foreach(string suffix in new[]{"Type","Name","NoAutoLayout"}) {
            string key="Device."+id+"."+suffix;
            string v=Read(saved,"Input",key);
            if(v.Length>0) current=Put(current,"Input",key,v);
        }
        var names=Regex.Matches(current+"\n"+saved,@"(?im)^\s*(Mapping\.\w+)\s*=")
            .Cast<Match>().Select(m=>m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach(string key in names) {
            string old=Read(current,"Input",key), source=Read(saved,"Input",key);
            var add=source.Split('|').Select(x=>x.Trim()).Where(x=>Uses(x,id)).ToList();
            if(add.Count==0 && !UsesAny(old,id)) continue;
            var keep=old.Split('|').Select(x=>x.Trim()).Where(x=>x.Length>0 && !Uses(x,id)).ToList();
            if(old.Length==0) keep.AddRange(source.Split('|').Select(x=>x.Trim()).Where(x=>x.StartsWith("Key;") || x.StartsWith("OpenXR;")));
            current=Put(current,"Input",key,String.Join(" | ",keep.Concat(add).Distinct()));
        }
        foreach(bool nudge in new[]{false,true}) {
            string kind=nudge?"Nudge":"Plunger", device=nudge?id:rod;
            string axis=nudge?"AccX":"Position", count=kind+"SensorCount";
            int n;
            if(!int.TryParse(Read(saved,"Input",count),out n)) continue;
            for(int i=0;i<n;i++) {
                string src="Mapping."+kind+i+".";
                bool legacy=nudge && !Uses(Read(saved,"Input",src+axis),device) && Uses(Read(saved,"Input",src+"X"),device);
                if(!legacy && !Uses(Read(saved,"Input",src+axis),device))continue;
                current=Sensor(current,device,nudge,0,false);
                if(legacy)break;
                int slot=0;
                if(nudge) {
                    slot=Enumerable.Range(0,int.Parse(Read(current,"Input",count))).First(j=>
                        Uses(Read(current,"Input","Mapping.Nudge"+j+".AccX"),device));
                }
                foreach(string field in nudge?NudgeFields:new[]{"Position","Velocity"})
                    current=Put(current,"Input","Mapping."+kind+slot+"."+field,Read(saved,"Input",src+field));
                string key=nudge?"SimulatedPlumb":"PlungerRetract";
                current=Put(current,"Player",key,Read(saved,"Player",key));
                decimal angle;
                if(nudge && NudgeTune.ValidAngle(Read(saved,"Player","PlumbThresholdAngle"),out angle))
                    current=Put(current,"Player","PlumbThresholdAngle",angle.ToString(Inv));
                break;
            }
        }
        return current;
    }
    static bool UsesAny(string value,string id){return value.Split('|').Any(x=>Uses(x,id));}
    static string AlignmentSettings(string text,bool newer){
        if(newer){
            text=Put(text,"PlayerVR","OverrideLockbarWidth","1");
            text=Put(text,"PlayerVR","ControllerCabWidthOffset","0");
        }else text=Put(text,"PlayerVR","ControllerLockbarScale","1");
        return Put(text,"PlayerVR","ControllerCabYOffset","0");
    }
    // VPX 10.9 offers its own default layout for a controller it has not seen, in a dialog at launch,
    // unless Device.<id>.NoAutoLayout is set. With the X-Arcade chosen, DockAlign owns the cabinet's
    // layout, so the offer is switched off for the cabinet: every port of it the profile already
    // names, and the one id its VPX firmware (v1.03) has, so the first launch after flashing is quiet too.
    const string XrVpxKnownId="SDLJoy_03004637be320000a020000000000000_1";
    static string QuietCabinetPrompt(string text){
        if(GenericMode)return text;
        var ids=Regex.Matches(text,@"SDLJoy_[0-9a-f]{32}_[1-9]\d*").Cast<Match>().Select(m=>m.Value)
            .Where(id=>XR.Matches(id.Substring(7,24)) || XR.SecondaryPorts.Contains(id.Substring(7,24)))
            .Concat(new[]{XrVpxKnownId}).Distinct().ToArray();
        foreach(string id in ids)
            if(Read(text,"Input","Device."+id+".NoAutoLayout")!="1")text=Put(text,"Input","Device."+id+".NoAutoLayout","1");
        return text;
    }
    static string NormalText(string old,bool newer,string marker) {
        string bom=Bytes.GetString(Encoding.UTF8.GetPreamble());
        bool marked=old.StartsWith(bom,StringComparison.Ordinal);
        string text=marked?old.Substring(bom.Length):old;
        if(marker!=null) text=MergeCabinet(text,File.ReadAllText(Path.Combine(Data,"VPinballX.ini"),Bytes),
            Path.GetFileNameWithoutExtension(marker),File.ReadAllText(marker).Trim());
        // Keep normal VR detection, graphics, audio and table paths.
        string action=Read(text,"Input","Mapping.VRControllerCalibration");
        if(newer){CheckAlignmentBinding(text);text=QuietCabinetPrompt(text);}
        if(!action.Split('|').Any(x=>x.Trim()=="OpenXR;12"))
            text=Put(text,"Input","Mapping.VRControllerCalibration","OpenXR;12"+(action.Length==0?"":" | "+action));
        text=AlignmentSettings(text,newer);
        // Direct launches calculate width at alignment. Never impose a shared cabinet width.
        return (marked?bom:"")+Put(text,"Plugin.DockAlign","Enable","1");
    }
    static string CommitNormal(string file,string old,string next) {
        if(next==old)return "Settings already match.";
        string family=Path.GetFileName(Path.GetDirectoryName(file));
        string backup=Path.Combine(Data,"before-normal-"+family+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff",Inv)+".ini");
        if(File.ReadAllText(file,Bytes)!=old)throw new Exception("VPX settings changed. Retry with VPX closed.");
        File.Copy(file,backup);
        Write(file,next,Bytes);
        return "Backup saved to "+backup;
    }
    static string InstallNormal(bool enable,string folder) {
        RequireClosed();
        bool newer=Is109(folder);
        string file=GlobalProfile(newer);
        if(Compatibility(Path.Combine(folder,"VPinballX_BGFX64.exe"),0)==0)
            throw new IOException("Choose a recognized VPX build before changing its profile.");
        if(!File.Exists(file))throw new IOException("Run VPX once to create "+file);
        string old=File.ReadAllText(file,Bytes);
        if(!enable)return CommitNormal(file,old,Put(old,"Plugin.DockAlign","Enable","0"));
        RequireBuild(Path.Combine(folder,"VPinballX_BGFX64.exe"));
        // Preserve native 10.9 tuning on install and refresh. Controls are applied explicitly.
        string marker=newer?null:Directory.GetFiles(Data,"*.preset").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        string next=NormalText(old,newer,marker);
        if(!File.Exists(Profile))throw new IOException("Save your cabinet measurements first.");
        string target=Path.Combine(folder,"plugins","DockAlign");
        if(Directory.Exists(target) && !File.Exists(Path.Combine(target,"home.bin")))
            throw new Exception("An unrelated DockAlign plugin folder already exists.");
        Directory.CreateDirectory(target);
        File.WriteAllBytes(Path.Combine(target,"home.bin"),Encoding.Unicode.GetBytes(Home));
        foreach(string name in new[]{"DockAlignPlugin.dll","plugin.cfg"})
            File.Copy(Path.Combine(Home,"plugin",name),Path.Combine(target,name),true);
        string result=CommitNormal(file,old,next);
        RememberPlayer(folder);
        Write(AutoFile,folder);
        return result;
    }
    void Automatic(){Automatic(this);}
    void Automatic(IWin32Window owner) {
        using(var dialog=new Form {Text=Brand+"   /   Automatic alignment",Font=Font,
            ClientSize=new System.Drawing.Size(640,344),StartPosition=FormStartPosition.CenterParent,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}) {
            string folder=Root;
            var title=new Label{Text="Checking VPX...",Left=20,Top=18,Width=600,Height=30};
            var path=new TextBox{ReadOnly=true,Left=20,Top=54,Width=487,Text=Path.Combine(folder,"VPinballX_BGFX64.exe")};
            var choose=new Button{Text="Browse...",Left=516,Top=51,Width=104,Height=33};
            var info=new Label{Left=20,Top=101,Width=600,Height=42};
            var cabinet=new CheckBox{Name="AutoWheelCabinet",Text="Show my cabinet in the VR games list (VPX 10.9 XR preview)",
                Left=20,Top=146,Width=600,Height=28,Checked=ReadWheelCabinet(folder)};
            var explanation=new Label{Left=20,Top=182,Width=600,Height=90,Text=
                "Install or refresh lets you align tables opened from VPX or a frontend. It also selects this VPX folder for DockAlign. Close VPX before making changes.\n\nDisable turns off automatic alignment across the shared VPX profile."};
            var install=new Button{Text="Install or refresh",Left=20,Top=286,Width=180,Height=38,DialogResult=DialogResult.Yes};
            var disable=new Button{Text="Disable",Left=213,Top=286,Width=115,Height=38,Enabled=false,DialogResult=DialogResult.No};
            var cancel=new Button{Text="Cancel",Left=505,Top=286,Width=115,Height=38,DialogResult=DialogResult.Cancel};
            var review=new Button{Text="Compatibility settings",Left=341,Top=286,Width=151,Height=38};
            string instructions=explanation.Text;
            Action describe=()=> {
                int state=Compatibility(path.Text,0);
                string version="";
                if(File.Exists(path.Text)){
                    var v=FileVersionInfo.GetVersionInfo(path.Text);
                    version=String.Format("{0}.{1}.{2}.{3}",v.FileMajorPart,v.FileMinorPart,v.FileBuildPart,v.FilePrivatePart);
                }
                bool newer=Is109(folder);
                if(newer && version=="0.0.0.0")version="10.9.0.7267";
                cabinet.Enabled=newer && !GenericMode && Compatibility(path.Text,QueryGamesList)==1;
                cabinet.Checked=cabinet.Enabled && ReadWheelCabinet(folder);
                disable.Enabled=state!=0 && EnabledForNormal(GlobalProfile(newer));
                title.Text="VPX BGFX  "+version+"     /     "+BuildLabel(state)+"     /     "+PermissionLabel(state);
                review.Visible=state>=2 && state<=4;
                install.Enabled=state==1 || state==3;
                Style(dialog,install.Enabled?install:state==0?choose:review);
                explanation.Text=state==0
                    ? (File.Exists(path.Text)?"DockAlign could not verify this file as a supported Windows x64 VPX BGFX executable.":"DockAlign could not find the file shown above.")+
                      " Click Browse to choose another copy. You can still play directly in VPX without alignment."
                    : newer?"Uses the 10.9 profile. Install sets controller width and depth offsets to zero for alignment. Existing sensor tuning stays in VPX. Use Controls to apply cabinet mappings. Close VPX before saving.":instructions;
                info.Text=PluginStatus(folder,state);
                info.ForeColor=state==0 || info.Text==PluginUpdate?WarningAmber:info.Text==PluginReady?Teal:Light;
            };
            review.Click+=(s,e)=>Try(()=>{Compatibility(path.Text,2);describe();});
            choose.Click+=(s,e)=>{using(var pick=new OpenFileDialog{InitialDirectory=folder,Filter="VPX BGFX|VPinballX_BGFX64.exe"}){
                if(pick.ShowDialog(dialog)==DialogResult.OK){folder=Path.GetDirectoryName(pick.FileName);path.Text=pick.FileName;describe();}
            }};
            dialog.Controls.AddRange(new Control[]{title,path,choose,info,cabinet,explanation,review,install,disable,cancel});
            dialog.CancelButton=cancel;describe();
            var answer=dialog.ShowDialog(owner);
            if(answer!=DialogResult.Yes && answer!=DialogResult.No)return;
            bool on=answer==DialogResult.Yes;
            if(on){
                SaveProfile();
            }
            string result=InstallNormal(on,folder);
            if(on && cabinet.Enabled)SetWheelCabinet(cabinet.Checked,folder);
            Say(on?"Automatic alignment enabled in "+folder:"Automatic alignment disabled. Cabinet bindings retained.");
            MessageBox.Show(owner,result,Brand);
        }
    }
}

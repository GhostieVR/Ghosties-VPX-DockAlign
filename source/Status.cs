using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed partial class DockAlign {
    [DataContract]
    sealed class CabinetBackup {
        [DataMember(IsRequired=true)] public int DockAlignFormat=1;
        [DataMember(IsRequired=true)] public decimal[] Position;
        [DataMember(IsRequired=true)] public decimal Scale;
        [DataMember(IsRequired=true)] public bool AutoSave;
        [DataMember(EmitDefaultValue=false)] public bool TableSave;
        // Automatic. Written together with TableSave, which is what older versions restore.
        [DataMember(EmitDefaultValue=false)] public bool AutoFirst;
        [DataMember(EmitDefaultValue=false)] public Dictionary<string,string> Tables;
        [DataMember(IsRequired=true)] public string[] Sounds;
        [DataMember(IsRequired=true)] public Dictionary<string,string> Inputs;
        [DataMember] public Dictionary<string,string> DirectInputs;
        [DataMember] public string Filters;
        [DataMember] public string CabinetMode;
        [DataMember(IsRequired=true)] public Dictionary<string,string> Presets;
    }

    static readonly Regex PresetName=new Regex(@"\A(?:SDLJoy_[a-f0-9]{32}_\d+\.preset|(?:arcade2tv-xr-purple-v1|generic)-SDLJoy_[a-f0-9]{32}_\d+\.inputs)\z",RegexOptions.IgnoreCase);
    static readonly Regex InputName=new Regex(@"\A(?:Mapping\.[a-z0-9_.-]+|Devices|PlungerSensorCount|NudgeSensorCount|Device\.[a-z0-9_.-]+\.(?:Type|NoAutoLayout))\z",RegexOptions.IgnoreCase);
    static readonly string[] PlayerControls={"PlungerRetract","SimulatedPlumb","PlumbThresholdAngle"};
    static string PrivateIni {get{return Path.Combine(InputData,"VPinballX.ini");}}

    static Dictionary<string,string> ControlValues(string ini){
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        bool input=false;
        foreach(string raw in ini.TrimStart('\ufeff').Replace(Bytes.GetString(Encoding.UTF8.GetPreamble()),"").Split('\n')){
            string line=raw.Trim();
            if(line.StartsWith("["))input=line.Equals("[Input]",StringComparison.OrdinalIgnoreCase);
            int at=line.IndexOf('=');
            if(!input || at<1)continue;
            string key=line.Substring(0,at).Trim();
            if(InputName.IsMatch(key))result[key]=line.Substring(at+1).Trim();
        }
        foreach(string key in PlayerControls){
            string value=Read(ini,"Player",key);
            if(value!="")result[key]=value;
        }
        return result;
    }
    static readonly Regex TableSettingName=new Regex(@"\Atable-[0-9A-F]{32}\.(position|pull|nudge)\z");
    static void ValidateTableSetting(string name,string text){
        if(!TableSettingName.IsMatch(name) || text==null || text.Length>256 || text.Any(c=>c>127 || c==0))
            throw new InvalidDataException("Invalid table setting.");
        if(name.EndsWith(".pull",StringComparison.Ordinal))
            ParseTuning(name,text,new[]{1,0,0},new[]{200,100,500});
        else if(name.EndsWith(".nudge",StringComparison.Ordinal))
            ParseTuning(name,text,new[]{0,0,0,0},new[]{200,100,100,1000});
        else{
            var parts=text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length!=4 || parts.Any(v=>!Regex.IsMatch(v,@"\A-?[0-9]+(?:\.[0-9]+)?\z")) ||
               Num(parts[0])<.1m || Num(parts[0])>1.5m || parts.Skip(1).Any(v=>Math.Abs(Num(v))>1))
                throw new InvalidDataException("Invalid table position.");
        }
    }
    static CabinetBackup Snapshot(string directPath){
        var b=new CabinetBackup{
            Position=SavedOrDefaultPosition(),
            Scale=ScalePercent(Data),AutoSave=AutoMode()==2,TableSave=AutoMode()==1 || AutoMode()==3,AutoFirst=AutoMode()==3,Tables=new Dictionary<string,string>(),
            Sounds=ReadCues(SoundSettings).Select(i=>CueKeys[i]).ToArray(),
            Filters=FilterValues(),CabinetMode=GenericMode?"generic":"xr",
            Inputs=ControlValues(InitialSettings(PrivateIni)),
            DirectInputs=directPath==null?null:ControlValues(InitialSettings(directPath)),
            Presets=new Dictionary<string,string>()
        };
        if(Directory.Exists(Data))foreach(string path in Directory.GetFiles(Data)){
            string name=Path.GetFileName(path);
            if(TableSettingName.IsMatch(name))b.Tables.Add(name,File.ReadAllText(path));
        }
        if(Directory.Exists(InputData))foreach(string path in Directory.GetFiles(InputData)){
            string name=Path.GetFileName(path);
            if(PresetName.IsMatch(name))b.Presets.Add(name,File.ReadAllText(path));
        }
        ValidateBackup(b);
        return b;
    }
    static void ValidateBackup(CabinetBackup b){
        const string error="Invalid or unsupported DockAlign settings file.";
        if(b==null || b.DockAlignFormat!=1 || b.Position==null || b.Position.Length!=4 ||
           b.Position[0]<10 || b.Position[0]>150 || b.Position.Skip(1).Any(v=>v< -100 || v>100) ||
           b.Scale<10 || b.Scale>200 || b.Sounds==null || b.Sounds.Length!=4 ||
           b.Sounds.Any(v=>!CueKeys.Contains(v)) || b.Sounds.Take(2).Contains("voice") ||
           b.Inputs==null || b.Presets==null)throw new InvalidDataException(error);
        if(b.Tables!=null)foreach(var item in b.Tables)ValidateTableSetting(item.Key,item.Value);
        if(b.Filters!=null)MotionSettings.Parse(b.Filters);
        if(b.CabinetMode!=null && b.CabinetMode!="generic" && b.CabinetMode!="xr")throw new InvalidDataException(error);
        ValidateInputs(b.Inputs);
        if(b.DirectInputs!=null)ValidateInputs(b.DirectInputs);
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in b.Presets){
            if(!names.Add(item.Key) || !PresetName.IsMatch(item.Key) || item.Value==null || item.Value.Length>32768)
                throw new InvalidDataException(error);
            if(item.Key.EndsWith(".preset",StringComparison.OrdinalIgnoreCase)){
                if(!Regex.IsMatch(item.Value.Trim(),@"\ASDLJoy_[0-9a-f]{32}_[1-9]\d*\z"))
                    throw new InvalidDataException(error);
                continue;
            }
            var ids=new HashSet<string>();
            foreach(string line in item.Value.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                if(!Regex.IsMatch(line,@"\A[a-zA-Z0-9_]+=(?:@?\d{1,5}(?:;[ox];-?\d+(?:\.\d+)?)?)?\z") ||
                   !ids.Add(line.Split('=')[0]))throw new InvalidDataException(error);
            }
        }
    }
    static void ValidateInputs(Dictionary<string,string> inputs){
        const string error="Invalid VPX input settings.";
        var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in inputs){
            string value=item.Value;
            if(!keys.Add(item.Key) || (!InputName.IsMatch(item.Key) && !PlayerControls.Contains(item.Key)) ||
               value==null || value.Length>16384 || value.Any(char.IsControl) || value.Any(c=>c>255))
                throw new InvalidDataException(error);
            int count;
            if(item.Key.EndsWith("SensorCount",StringComparison.OrdinalIgnoreCase) && value!="" &&
               (!int.TryParse(value,out count) || count<0 || count>100))throw new InvalidDataException(error);
            decimal angle;
            if(item.Key=="PlumbThresholdAngle"){
                if(!NudgeTune.ValidAngle(value,out angle))throw new InvalidDataException(error);
            }else if(PlayerControls.Contains(item.Key) && value!="0" && value!="1")throw new InvalidDataException(error);
        }
    }
    static void ExportBackup(string path,CabinetBackup b){
        ValidateBackup(b);
        using(var stream=new MemoryStream()){
            new DataContractJsonSerializer(typeof(CabinetBackup)).WriteObject(stream,b);
            if(stream.Length>2097152)throw new InvalidDataException("Settings exceed the 2 MB transfer limit.");
            Write(path,Utf8.GetString(stream.ToArray()));
        }
    }
    static CabinetBackup ReadBackup(string path){
        using(var stream=File.OpenRead(path)){
            if(stream.Length>2097152)throw new InvalidDataException("Settings exceed the 2 MB transfer limit.");
            var b=(CabinetBackup)new DataContractJsonSerializer(typeof(CabinetBackup)).ReadObject(stream);
            ValidateBackup(b);
            return b;
        }
    }
    static string ApplyInputs(string ini,Dictionary<string,string> inputs){
        string bom=Bytes.GetString(Encoding.UTF8.GetPreamble());
        bool marked=ini.StartsWith(bom,StringComparison.Ordinal);
        if(marked)ini=ini.Substring(bom.Length);
        foreach(var item in inputs)
            ini=Put(ini,PlayerControls.Contains(item.Key)?"Player":"Input",item.Key,item.Value);
        return (marked?bom:"")+ini;
    }
    static void ReplaceBytes(string path,byte[] content){
        if(content==null){File.Delete(path);return;}
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(temp,content);
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static byte[] Existing(string path){return File.Exists(path)?File.ReadAllBytes(path):null;}
    static string RestoreBackup(CabinetBackup b,bool controls,string directPath,bool tables=false){
        ValidateBackup(b);
        if(controls)RequireInputTarget();
        RequireClosed();
        using(Guard()){
            string folder=Path.Combine(Data,"import-backups",DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff",Inv)+"-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            ExportBackup(Path.Combine(folder,"previous.json"),Snapshot(directPath));
            var pending=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
            pending[Profile]=Utf8.GetBytes(String.Join(" ",b.Position.Select((v,i)=>(v/DisplayCentimetresPerMetre(i)).ToString(Inv))));
            pending[Path.Combine(Data,"scale-percent.txt")]=Utf8.GetBytes(b.Scale.ToString(Inv));
            pending[SoundSettings]=Utf8.GetBytes(String.Join(" ",b.Sounds));
            pending[AutoPath]=(b.AutoSave || b.TableSave)?Utf8.GetBytes(AutoText(b.AutoFirst && b.TableSave?3:b.TableSave?1:2)):null;
            // The restored cabinet position is the calibration.
            if(b.AutoFirst && b.TableSave)pending[CalibratedPath]=Utf8.GetBytes("1\r\n");
            if(tables && b.Tables!=null)foreach(var item in b.Tables)
                pending[Path.Combine(Data,item.Key)]=Utf8.GetBytes(item.Value);
            // A previous table's pending offsets belong to the old calibration.
            if(File.Exists(LockPath)){
                pending[Path.Combine(Data,"last-lock-time.txt")]=Utf8.GetBytes(Alignment.Load().Token.ToString(Inv));
                pending[LockPath]=null;
            }
            if(controls){
                if(b.Filters!=null)pending[FilterFile]=Utf8.GetBytes(b.Filters);
                if(b.CabinetMode!=null)pending[SetupFile]=Utf8.GetBytes(b.CabinetMode);
                Directory.CreateDirectory(InputData);
                foreach(var item in b.Presets)pending[Path.Combine(InputData,item.Key)]=Utf8.GetBytes(item.Value);
                pending[PrivateIni]=Existing(PrivateIni);
                if(directPath!=null)pending[directPath]=Existing(directPath);
            }
            var before=pending.Keys.ToDictionary(p=>p,Existing);
            foreach(var item in before){
                if(item.Value!=null)File.WriteAllBytes(Path.Combine(folder,item.Key==directPath?"direct.ini":Path.GetFileName(item.Key)),item.Value);
                if(item.Key==PrivateIni || item.Key==directPath){
                    string ini=item.Value==null?InitialSettings(item.Key):Bytes.GetString(item.Value);
                    pending[item.Key]=Bytes.GetBytes(ApplyInputs(ini,item.Key==directPath && b.DirectInputs!=null?b.DirectInputs:b.Inputs));
                }
            }
            RequireClosed();
            var done=new Stack<string>();
            try{
                foreach(var item in pending){
                    if(!System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(before[item.Key],Existing(item.Key)))
                        throw new IOException("Settings changed during import. Please try again.");
                    ReplaceBytes(item.Key,item.Value);
                    done.Push(item.Key);
                }
            }catch{
                bool failed=false;
                foreach(string path in done)try{ReplaceBytes(path,before[path]);}catch{failed=true;}
                if(failed)throw new IOException("Recovery was incomplete. Restore the original files from "+folder);
                throw;
            }
            return folder;
        }
    }

    static string LastLock(){
        string previous=Path.Combine(Data,"last-lock-time.txt");
        if(!File.Exists(LockPath) && !File.Exists(previous))return "No saved alignment yet";
        long token=File.Exists(LockPath)?Alignment.Load().Token:long.Parse(File.ReadAllText(previous),Inv);
        return DateTime.FromFileTimeUtc(token).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz",Inv);
    }
    static string PullStatus(string ini,List<Pad> pads){
        int count;
        int.TryParse(Read(ini,"Input","PlungerSensorCount"),out count);
        var mapped=new List<string>();
        for(int i=0;i<Math.Min(count,100);i++){
            string[] fields=Read(ini,"Input","Mapping.Plunger"+i+".Position").Split(';');
            if(fields.Length<2 || !fields[0].StartsWith("SDLJoy_"))continue;
            int axis;
            if(!int.TryParse(fields[1],out axis) || axis<512)continue;
            var pad=pads.FirstOrDefault(p=>p.Id==fields[0]);
            if(pad==null)continue;
            IntPtr handle=SDL.SDL_OpenJoystick(pad.Number);
            try{
                bool available=handle!=IntPtr.Zero && axis-512<SDL.SDL_GetNumJoystickAxes(handle);
                mapped.Add((pad.Model==null?"Controller":pad.Model.Name)+" axis "+(axis-511)+(available?" mapped":" unavailable"));
            }finally{if(handle!=IntPtr.Zero)SDL.SDL_CloseJoystick(handle);}
        }
        return mapped.Count==0?"No connected joystick with a mapped pull axis":String.Join(", ",mapped);
    }
    // VPX's own VR switch (PlayerVR.AskToTurnOn: 0 on, 1 autodetect, 2 off) in the
    // normal profile. VPX 10.9 on a PC defaults to off, and its setup wizard writes
    // off for every display mode except VR. Off is a valid choice for someone who
    // uses DockAlign for the cabinet controls only, so this is a note, not a fault.
    const string VrOff="Off. Tables started from VPX itself open on the desktop. Fine for controls only. To play in VR, turn VR on in the VPX settings or choose VR in its setup wizard.";
    static string VrStatus(string ini,bool newer){
        string value=Read(ini,"PlayerVR","AskToTurnOn");
        if(value=="")return newer?VrOff:"VPX default";
        return value=="0"?"On":value=="1"?"Autodetect":value=="2"?VrOff:"Unrecognized setting ("+value+")";
    }
    static List<KeyValuePair<string,string>> Diagnostics(){
        var rows=new List<KeyValuePair<string,string>>();
        Action<string,string> add=(key,value)=>rows.Add(new KeyValuePair<string,string>(key,value));
        add("DockAlign",AppVersion.ToString());
        string exe=Path.Combine(Root,"VPinballX_BGFX64.exe");
        try{
            int state=Compatibility(exe,0);
            string version=File.Exists(exe)?FileVersionInfo.GetVersionInfo(exe).FileVersion:"Executable missing";
            if(Is109(Root) && String.IsNullOrEmpty(version))version="10.9.0.7267";
            add("VPX BGFX",version);
            add("VPX profile",Normal);
            if(File.Exists(Normal))add("VR in VPX",VrStatus(Bytes.GetString(File.ReadAllBytes(Normal)),Is109(Root)));
            add("Compatibility",BuildLabel(state)+"   /   "+PermissionLabel(state));
            if(version=="10.8.1.5436")add("Plunger update","Build 6935 includes the weak analog launch fix.");
            add("Auto-save position",Modes[AutoMode()]);
            if(!File.Exists(Profile))add("Setup","Save cabinet alignment before playing.");
            if(!File.Exists(Path.Combine(Home,"layer","DockAlign.dll")) || !File.Exists(Path.Combine(Home,"layer","DockAlign.json")))
                add("Alignment layer","Missing files. Reinstall the release package.");
            add("Automatic plugin",PluginStatus(Root,state));
            if(!String.Equals(Root,AutoRoot,StringComparison.OrdinalIgnoreCase))
                add("Last plugin install",AutoRoot);
        }catch{add("Installation","Check the selected folder under Automatic alignment.");}
        try{
            SDL.Start();
            try{
                var pads=SDL.Devices();
                var names=pads.Where(p=>p.Model!=null).Select(p=>p.Model.Name).ToArray();
                add("Cabinet",GenericMode?"Generic mode, "+pads.Count+" SDL device(s) connected":names.Length==0?"No recognized main port":String.Join(", ",names));
                add("Launcher plunger",PullStatus(InitialSettings(PrivateIni),pads));
                if(OwnsNormal())add("Direct VPX plunger",PullStatus(InitialSettings(Normal),pads));
            }finally{SDL.Stop();}
        }catch{add("Controllers","Check VPX and SDL364.dll, then refresh.");}
        try{add("Last alignment",LastLock());}catch{add("Last alignment","Unreadable record. Align again.");}
        try{add("Saved scale",ScalePercent(Data).ToString(Inv)+"%");}catch{add("Saved scale","Check the saved scale file.");}
        return rows;
    }
    void Transfer(bool import){
        using(FileDialog picker=import?(FileDialog)new OpenFileDialog():new SaveFileDialog{FileName="DockAlign-settings.json"}){
            picker.Filter="DockAlign settings (*.json)|*.json";
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            if(!import){
                if(!picker.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Choose a file ending in .json.");
                using(Guard())ExportBackup(picker.FileName,Snapshot(OwnsNormal()?Normal:null));
                Say("Saved settings exported to "+picker.FileName);
                return;
            }
            var b=ReadBackup(picker.FileName);
            bool direct=OwnsNormal();
            bool includeControls,includeTables;
            using(var confirm=new Form{Text="Import DockAlign settings",Font=new Font("Segoe UI",10),
                StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(500,323),
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
                var summary=new Label{Bounds=new Rectangle(20,20,460,82),Text=
                    "Restore "+b.Scale+"% scale, cabinet offsets, sounds and auto-save ("+Modes[b.AutoFirst && b.TableSave?3:b.TableSave?1:b.AutoSave?2:0]+")? DockAlign backs up the current settings first. Import clears pending position changes and replaces unsaved edits."};
                var include=new CheckBox{Bounds=new Rectangle(20,109,460,29),Text="Include controller mappings, nudge and plunger settings"};
                var detail=new Label{Bounds=new Rectangle(20,141,460,65),ForeColor=Muted,Text=
                    "Matching input entries for all devices will be replaced in "+(direct?"DockAlign and direct VPX launches.":"DockAlign.")+" For another cabinet, leave this unchecked unless device IDs match."};
                var tables=new CheckBox{Bounds=new Rectangle(20,209,465,40),Enabled=b.Tables!=null && b.Tables.Count>0,
                    Text="Restore table overrides for matching paths. Other tables stay unchanged."};
                confirm.Controls.Add(tables);
                var cancel=new Button{Text="Cancel",Bounds=new Rectangle(242,265,106,36),DialogResult=DialogResult.Cancel};
                var apply=new Button{Text="Import",Bounds=new Rectangle(360,265,120,36),DialogResult=DialogResult.OK};
                confirm.Controls.AddRange(new Control[]{summary,include,detail,cancel,apply});
                confirm.CancelButton=cancel;
                Style(confirm,apply);
                if(confirm.ShowDialog(this)!=DialogResult.OK)return;
                includeControls=include.Checked;includeTables=tables.Checked;
            }
            string folder=RestoreBackup(b,includeControls,direct?Normal:null,includeTables);
            displayed=Values(Profile);
            for(int i=0;i<4;i++)measures[i].Value=displayed[i];
            scalePercent.Value=b.Scale;
            autoSave.SelectedIndex=AutoMode();
            ReviewPosition();
            Say("Settings imported. Align again. Backup saved under settings\\import-backups.");
            MessageBox.Show(this,"Import complete. Align again in VPX.\n\nPrevious settings and original files are in "+folder,Brand);
        }
    }
    void StatusPanel(){
        using(var f=new Form{Text=Brand+"   /   Status and backups",Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(600,590),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,AutoScroll=true}){
            Banner(f,"Status and backups","VPX compatibility and cabinet settings",76);
            var report=new Panel{AutoScroll=true,BackColor=Field};
            report.SetBounds(22,94,556,260);
            report.AccessibleName="Diagnostics";
            f.Controls.Add(report);
            var hint=new Label{ForeColor=Muted,Text="A mapped axis can be shared with a stick. Test the physical release in a table."};
            hint.SetBounds(22,362,556,25);f.Controls.Add(hint);
            Func<string,int,int,int,Button> button=(title,x,y,width)=>{
                var btn=new Button{Text=title};btn.SetBounds(x,y,width,37);f.Controls.Add(btn);return btn;
            };
            var refresh=button("Refresh",22,395,112);
            var copy=button("Copy diagnostics",144,395,177);
            Action populate=()=>{
                var rows=Diagnostics();
                report.Tag=String.Join(Environment.NewLine,rows.Select(row=>row.Key+"  "+row.Value));
                while(report.Controls.Count>0)report.Controls[0].Dispose();
                int y=6;
                foreach(var row in rows){
                    int height=Math.Max(27,TextRenderer.MeasureText(row.Value,f.Font,new Size(350,0),TextFormatFlags.WordBreak).Height+8);
                    report.Controls.Add(new Label{Text=row.Key,ForeColor=Muted,Bounds=new Rectangle(14,y,156,height),TextAlign=ContentAlignment.MiddleLeft});
                    report.Controls.Add(new Label{Text=row.Value,UseMnemonic=false,ForeColor=row.Value==PluginUpdate?WarningAmber:Light,Bounds=new Rectangle(172,y,350,height),TextAlign=ContentAlignment.MiddleLeft});
                    y+=height;
                }
                copy.Text="Copy diagnostics";
            };
            refresh.Click+=(s,e)=>Try(populate);
            copy.Click+=(s,e)=>Try(()=>{Clipboard.SetText((string)report.Tag);copy.Text="Copied";});
            var note=new Label{Text="Export alignment, table overrides, sounds and controls. Favorites and recent tables stay local. Close VPX before importing."};
            note.SetBounds(22,459,556,50);f.Controls.Add(note);
            button("Export settings...",22,522,165).Click+=(s,e)=>Try(()=>Transfer(false));
            button("Import settings...",197,522,165).Click+=(s,e)=>Try(()=>{Transfer(true);refresh.PerformClick();});
            f.CancelButton=button("Close",466,522,112);
            ((Button)f.CancelButton).DialogResult=DialogResult.Cancel;
            Style(f,copy);
            populate();
            f.ShowDialog(this);
        }
    }
}

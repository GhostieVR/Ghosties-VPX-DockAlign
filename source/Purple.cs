using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed partial class DockAlign {
    static void SelectPlayerFolder(string folder){
        string path=Path.GetFullPath(folder);
        if(Compatibility(Path.Combine(path,"VPinballX_BGFX64.exe"),0)==0)
            throw new IOException("Choose the folder containing a supported VPinballX_BGFX64.exe (10.8.1 build 5436 or later).");
        Directory.CreateDirectory(Data);
        RememberPlayer(path);
    }
    bool BrowsePlayer(IWin32Window owner){
        using(var picker=new FolderBrowserDialog{Description="Select the folder containing VPinballX_BGFX64.exe",
            SelectedPath=Directory.Exists(Root)?Root:"",ShowNewFolderButton=false}){
            if(picker.ShowDialog(owner)!=DialogResult.OK)return false;
            SelectPlayerFolder(picker.SelectedPath);
            return true;
        }
    }
    bool FindPlayer(){
        return File.Exists(Path.Combine(Root,"VPinballX_BGFX64.exe")) || BrowsePlayer(this);
    }

    static string InitialSettings(string ini) {
        string roaming = Normal;
        string path = new[] { ini, roaming, Path.Combine(Root, "VPinballX.ini") }.FirstOrDefault(File.Exists);
        return path == null ? "" : Bytes.GetString(File.ReadAllBytes(path));
    }

    // The numbers below are raw SDL joystick elements, as consumed by VPX 5436.
    // Windows game controller button labels are one-based. SDL buttons start at zero.
    static readonly Dictionary<string, int> keys =
        new Dictionary<string, int> { { "LeftFlipper", 225 },
                                      { "LeftStagedFlipper", 225 },
                                      { "UILeft", 225 },
                                      { "RightFlipper", 229 },
                                      { "RightStagedFlipper", 229 },
                                      { "UIRight", 229 },
                                      { "LeftMagna", 224 },
                                      { "UIUp", 224 },
                                      { "RightMagna", 228 },
                                      { "UIDown", 228 },
                                      { "Start", 30 },
                                      { "Credit1", 34 },
                                      { "Credit2", 33 }, { "Credit4", 35 },
                                      { "ExtraBall", 31 }, { "Lockbar", 226 }, { "Pause", 19 },
                                      { "PerfOverlay", 68 }, { "ToggleStereo", 67 },
                                      { "LeftNudge", 29 }, { "RightNudge", 56 }, { "CenterNudge", 44 },
                                      { "Tilt", 23 }, { "SlamTilt", 74 }, { "Reset", 60 },
                                      { "Service1", 36 }, { "Service2", 37 }, { "Service3", 38 },
                                      { "Service4", 39 }, { "Service5", 35 }, { "Service6", 75 },
                                      { "Service7", 45 }, { "DebugBalls", 18 }, { "Debugger", 7 },
                                      { "Credit3", 32 },
                                      { "VRUp", 96 },
                                      { "VRDown", 90 },
                                      { "VRCenter", 93 },
                                      { "InGameUI", 69 },
                                      { "ExitGame", 41 },
                                      { "CoinDoor", 77 },
                                      { "LaunchBall", 40 },
                                      { "VolumeUp", 46 },
                                      { "VolumeDown", 45 } };
    static string Axis(int index, bool negative) {
        return (512 + index).ToString(Inv) + (negative ? ";x;-0.500000" : ";o;0.500000");
    }
    static bool Uses(string alternative, string id) {
        return alternative.Split('&').Any(
            x => x.Trim().StartsWith(id + ";", StringComparison.OrdinalIgnoreCase));
    }
    static readonly string[] NudgeFields = {"Type","Strength","CabWeight","X","Y","AccX","AccY","VelX","VelY"};
    // Native VPX 5436 sensor values. Scale is signed m/s² at full input.
    sealed class NudgeTune {
        public int Mode=1;
        // X-Arcade Sensor mode: 0 to 100 while on, -1 while off. VPX itself runs in direct mode (2).
        public int Settle=-1;
        // A null angle leaves both VPX profiles untouched on an ordinary nudge save.
        public decimal? PlumbAngle;
        public static bool ValidAngle(string value,out decimal angle){
            return decimal.TryParse(value,NumberStyles.Float,Inv,out angle) && angle>=.15m && angle<=15m;
        }
        public decimal Strength=60,Weight=113;
        public decimal[] Dead={15,15},Scale={9.80665m,-9.80665m},Limit={.85m,.85m};
        public static NudgeTune Load(string text,string id){
            var t=new NudgeTune();
            decimal angle;
            if(ValidAngle(Read(text,"Player","PlumbThresholdAngle"),out angle))t.PlumbAngle=angle;
            int count;
            int.TryParse(Read(text,"Input","NudgeSensorCount"),out count);
            for(int i=0;i<count && i<100;i++){
                string k="Mapping.Nudge"+i+".";
                Func<string,string> get=f=>Read(text,"Input",k+f);
                if(!Uses(get("AccX"),id) || !Uses(get("AccY"),id))continue;
                t.Mode=get("Type")=="2"?2:1;
                decimal v;
                if(decimal.TryParse(get("Strength"),NumberStyles.Float,Inv,out v))t.Strength=100*v;
                if(decimal.TryParse(get("CabWeight"),NumberStyles.Float,Inv,out v))t.Weight=v;
                for(int j=0;j<2;j++){
                    var f=get(j==0?"AccX":"AccY").Split(';');
                    if(f.Length!=6 || f[1]!=(512+j).ToString(Inv) || f[2]!="A")
                        throw new Exception("Custom sensor axes detected. Edit these bindings in VPX.");
                    t.Dead[j]=100*decimal.Parse(f[3],Inv);
                    t.Scale[j]=decimal.Parse(f[4],Inv);
                    t.Limit[j]=decimal.Parse(f[5],Inv);
                }
                break;
            }
            return t;
        }
        public string WriteSlot(string text,string id){
            if(Settle>=0){Mode=2;Weight=113;}
            if(Mode<1 || Mode>2 || Settle>100 || Strength<0 || Strength>200 || Weight<0 || Weight>200)
                throw new ArgumentException("Invalid VPX sensor settings.");
            Action<string,string> set=(field,value)=>{
                string key="Mapping.Nudge0."+field;
                if(Read(text,"Input",key)!=value)text=Put(text,"Input",key,value);
            };
            set("Type",Mode.ToString(Inv));set("Strength",(Strength/100).ToString("0.######",Inv));
            if(Mode==2 || Read(text,"Input","Mapping.Nudge0.CabWeight")=="")set("CabWeight",Weight.ToString(Inv));
            foreach(string field in new[]{"X","Y","VelX","VelY"})set(field,"");
            for(int j=0;j<2;j++){
                if(Dead[j]<0 || Dead[j]>=100 || Limit[j]<0 || Limit[j]>1)throw new ArgumentException("Invalid axis range.");
                set(j==0?"AccX":"AccY",String.Format(Inv,"{0};{1};A;{2:F6};{3:F6};{4:F6}",id,512+j,Dead[j]/100,Scale[j],Limit[j]));
            }
            return text;
        }
        public string Apply(string text,string id){
            string bom=Bytes.GetString(System.Text.Encoding.UTF8.GetPreamble());
            bool marked=text.StartsWith(bom,StringComparison.Ordinal);
            if(marked)text=text.Substring(bom.Length);
            text=Sensor(text,id,true,0,false);
            if(PlumbAngle.HasValue){
                decimal angle=PlumbAngle.Value;
                if(angle<.15m || angle>15m)throw new ArgumentException("Invalid plumb threshold.");
                text=Put(text,"Player","SimulatedPlumb","1");
                text=Put(text,"Player","PlumbThresholdAngle",angle.ToString("0.######",Inv));
            }
            return (marked?bom:"")+WriteSlot(text,id);
        }
    }
    // Other VPX settings files.
    // A VPX copy started with its own settings folder (-PrefPath or -Ini) never reads the profile
    // DockAlign writes, so a changed layout did nothing there (the owner's streaming copy, 31 Dec 2026).
    // Each file listed in settings\other-vpx-settings.txt gets the same controls after every save:
    // the Mapping.*, Device.* and Devices lines of [Input]. Everything else in the file is left alone.
    static string OtherProfilesFile {get{return Path.Combine(Data,"other-vpx-settings.txt");}}
    static string[] OtherProfiles(){
        return File.Exists(OtherProfilesFile)?File.ReadAllLines(OtherProfilesFile).Select(l=>l.Trim()).Where(l=>l.Length>0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray():new string[0];
    }
    static string InputKeyOf(string line){
        int eq=line.IndexOf('=');
        if(eq<=0)return null;
        string key=line.Substring(0,eq).Trim();
        return key.StartsWith("Mapping.",StringComparison.OrdinalIgnoreCase) || key.StartsWith("Device.",StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Devices",StringComparison.OrdinalIgnoreCase)?key:null;
    }
    static int[] InputSection(string[] lines){
        int start=Array.FindIndex(lines,l=>l.Trim().Equals("[Input]",StringComparison.OrdinalIgnoreCase));
        if(start<0)return null;
        int end=Array.FindIndex(lines,start+1,l=>l.TrimStart().StartsWith("["));
        return new[]{start,end<0?lines.Length:end};
    }
    // The target's text with the source's controls in place of its own.
    static string MirrorInput(string source,string target){
        string[] from=source.Replace("\r\n","\n").Split('\n');
        int[] span=InputSection(from);
        if(span==null)throw new InvalidDataException("The controls to copy have no [Input] section.");
        var controls=from.Skip(span[0]+1).Take(span[1]-span[0]-1).Where(l=>InputKeyOf(l)!=null).Select(l=>l.Trim()).ToList();
        string newline=target.Contains("\r\n") || target.Length==0?"\r\n":"\n";
        var to=target.Replace("\r\n","\n").Split('\n').ToList();
        int[] there=InputSection(to.ToArray());
        if(there==null){
            while(to.Count>0 && to[to.Count-1].Trim().Length==0)to.RemoveAt(to.Count-1);
            to.Add("[Input]");to.AddRange(controls);to.Add("");
            return String.Join(newline,to);
        }
        int at=-1;
        for(int i=there[1]-1;i>there[0];i--)if(InputKeyOf(to[i])!=null){to.RemoveAt(i);at=i;there[1]--;}
        if(at<0){
            // No controls there yet: after the section's last line that has text.
            at=there[1];
            while(at>there[0]+1 && to[at-1].Trim().Length==0)at--;
        }
        to.InsertRange(at,controls);
        return String.Join(newline,to);
    }
    // Copies the controls to every listed file. Returns what happened, one line per file; failed is set if any could not be written.
    static string MirrorOthers(string source,out bool failed){
        failed=false;
        var notes=new List<string>();
        string stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff",Inv);
        int n=0;
        foreach(string path in OtherProfiles()){
            n++;
            try{
                if(!File.Exists(path))throw new FileNotFoundException("File not found.");
                string old=File.ReadAllText(path,Bytes),next=MirrorInput(source,old);
                if(next==old){notes.Add("Already matches: "+path);continue;}
                Write(Path.Combine(Data,"before-other-"+stamp+"-"+n+".ini"),old,Bytes);
                Write(path,next,Bytes);
                notes.Add("Updated: "+path);
            }catch(Exception error){failed=true;notes.Add("Not updated: "+path+" ("+error.Message+")");}
        }
        return String.Join("\n",notes);
    }
    static void OtherProfilesDialog(Form owner){
        using(var f=new Form{Text=Brand+"   /   Other VPX settings",Font=owner.Font,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(600,330)}){
            var note=new Label{Text="Do you start a copy of VPX with its own settings folder, such as a streaming or test copy? It does not read the controls DockAlign saves. Add its VPinballX.ini here and DockAlign copies your buttons, plunger and nudge mappings to it every time you save them. A backup is kept in DockAlign's settings folder.",Bounds=new Rectangle(18,14,564,84)};
            var list=new ListBox{Name="OtherList",Bounds=new Rectangle(18,102,564,130),HorizontalScrollbar=true};
            var result=new Label{Name="OtherResult",Bounds=new Rectangle(18,238,564,40),ForeColor=Muted,AutoEllipsis=true};
            var add=new Button{Text="Add...",Bounds=new Rectangle(18,284,96,34)};
            var remove=new Button{Text="Remove",Bounds=new Rectangle(122,284,96,34)};
            var copy=new Button{Text="Copy controls now",Bounds=new Rectangle(226,284,170,34)};
            var close=new Button{Text="Close",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(486,284,96,34)};
            Action reload=()=>{list.Items.Clear();foreach(string p in OtherProfiles())list.Items.Add(p);remove.Enabled=copy.Enabled=list.Items.Count>0;};
            Action<IEnumerable<string>> store=paths=>{Directory.CreateDirectory(Data);Write(OtherProfilesFile,String.Join("\r\n",paths),Bytes);reload();};
            add.Click+=(s,e)=>{
                using(var pick=new OpenFileDialog{Title="Choose the other copy's VPinballX.ini",Filter="VPX settings (VPinballX.ini)|VPinballX.ini|Settings files (*.ini)|*.ini",CheckFileExists=true}){
                    if(pick.ShowDialog(f)!=DialogResult.OK)return;
                    string path=Path.GetFullPath(pick.FileName);
                    bool own=new[]{PrivateIni,GlobalProfile(true),GlobalProfile(false)}.Any(p=>String.Equals(Path.GetFullPath(p),path,StringComparison.OrdinalIgnoreCase)) ||
                        path.StartsWith(Path.GetFullPath(Data)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
                    if(own){result.Text="DockAlign already saves to that file.";return;}
                    store(OtherProfiles().Concat(new[]{path}));
                    result.Text="Added. Click Copy controls now to bring it up to date.";
                }
            };
            remove.Click+=(s,e)=>{
                if(list.SelectedItem==null){result.Text="Select a file to remove from the list. The file itself is not touched.";return;}
                string gone=(string)list.SelectedItem;
                store(OtherProfiles().Where(p=>!String.Equals(p,gone,StringComparison.OrdinalIgnoreCase)));
                result.Text="Removed from the list. The file itself was not changed.";
            };
            copy.Click+=(s,e)=>{
                try{
                    RequireClosed();
                    bool failed;
                    result.Text=MirrorOthers(InitialSettings(ControlSource),out failed);
                }catch(Exception error){result.Text=error.Message;}
            };
            f.Controls.AddRange(new Control[]{note,list,result,add,remove,copy,close});
            f.CancelButton=close;Style(f,copy);reload();
            f.ShowDialog(owner);
        }
    }
    static void SaveControlFiles(Dictionary<string,string> changes,Dictionary<string,string> originals){
        var done=new Stack<string>();
        try{
            foreach(var entry in changes){
                if((File.Exists(entry.Key)?File.ReadAllText(entry.Key,Bytes):null)!=originals[entry.Key])
                    throw new IOException("Settings changed while saving. Reopen controls and try again.");
                if(entry.Value==originals[entry.Key])continue;
                Write(entry.Key,entry.Value,Bytes);
                done.Push(entry.Key);
            }
        }catch(Exception error){
            var failures=new List<string>();
            foreach(string path in done)try{
                if(File.ReadAllText(path,Bytes)!=changes[path]){failures.Add(path);continue;}
                if(originals[path]==null)File.Delete(path);
                else Write(path,originals[path],Bytes);
            }catch{failures.Add(path);}
            if(failures.Count>0)throw new IOException(error.Message+" Check backups for "+String.Join(", ",failures));
            throw;
        }
        // The save itself is done. Other VPX copies follow; one that cannot be written is reported, not fatal.
        if(OtherProfiles().Length>0){
            string direct=changes.Keys.FirstOrDefault(k=>k.EndsWith("VPinballX.ini",StringComparison.OrdinalIgnoreCase) && k!=PrivateIni);
            string source=direct!=null?changes[direct]:changes.ContainsKey(PrivateIni)?changes[PrivateIni]:null;
            bool failed=false;
            string note=source==null?"":MirrorOthers(source,out failed);
            if(failed)MessageBox.Show("Your controls are saved, but another VPX settings file could not be updated.\n\n"+note,Brand,MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
    static void SaveTune(string id,NudgeTune tune,string expected,MotionSettings motion){
        RequireInputTarget();
        RequireClosed();
        string ini=PrivateIni,old=InitialSettings(ini);

        bool sync=OwnsNormal();
        string normal=sync?File.ReadAllText(Normal,Bytes):null;
        if((sync && Is109(Root)?normal:old)!=expected)throw new IOException("Settings changed. Reopen Tune nudge.");
        Directory.CreateDirectory(InputData);
        string next=tune.Apply(old,id),direct=sync?tune.Apply(normal,id):null;
        string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff",Inv);
        Directory.CreateDirectory(Data);
        Write(Path.Combine(Data,"before-nudge-private-"+stamp+".ini"),old,Bytes);
        if(sync)Write(Path.Combine(Data,"before-nudge-normal-"+stamp+".ini"),normal,Bytes);
        RequireClosed();
        if(InitialSettings(ini)!=old || (sync && File.ReadAllText(Normal,Bytes)!=normal))
            throw new IOException("Settings changed during save. Try again.");
        var changes=new Dictionary<string,string>{{ini,next},{FilterFile,motion.Encode()}};
        if(tune.Settle>=0 || File.Exists(XArcadeNudgeFile))changes[XArcadeNudgeFile]=tune.Settle>=0?tune.Settle.ToString(Inv):"off";
        if(sync)changes[Normal]=direct;
        var originals=changes.Keys.ToDictionary(path=>path,path=>File.Exists(path)?File.ReadAllText(path,Bytes):null);
        SaveControlFiles(changes,originals);
    }
    // The setup wizard's three tilt levels, for VPX 10.9. Medium is the preset's angle (PresetTilt). Tight was tuned with
    // the X-Arcade Sensor nudge type. Loose is where VPX 10.9 starts with no saved angle.
    static readonly decimal[] TiltLevels={2.85m,3.4m,4m};
    const int PresetTilt=1;
    static decimal? SavedTilt(){
        decimal angle;
        return NudgeTune.ValidAngle(Read(InitialSettings(ControlSource),"Player","PlumbThresholdAngle"),out angle)?angle:(decimal?)null;
    }
    static string WithTilt(string text,decimal angle){
        if(angle<.15m || angle>15m)throw new ArgumentException("Invalid plumb threshold.");
        string bom=Bytes.GetString(System.Text.Encoding.UTF8.GetPreamble());
        bool marked=text.StartsWith(bom,StringComparison.Ordinal);
        if(marked)text=text.Substring(bom.Length);
        text=Put(text,"Player","SimulatedPlumb","1");
        return (marked?bom:"")+Put(text,"Player","PlumbThresholdAngle",angle.ToString("0.######",Inv));
    }
    // Tilt alone: nudge sensors, filters and buttons stay as saved.
    static void SaveTilt(decimal angle){
        RequireInputTarget();
        RequireClosed();
        string ini=PrivateIni,old=InitialSettings(ini);
        bool sync=OwnsNormal();
        string normal=sync?File.ReadAllText(Normal,Bytes):null;
        Directory.CreateDirectory(InputData);
        Directory.CreateDirectory(Data);
        string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff",Inv);
        Write(Path.Combine(Data,"before-tilt-private-"+stamp+".ini"),old,Bytes);
        if(sync)Write(Path.Combine(Data,"before-tilt-normal-"+stamp+".ini"),normal,Bytes);
        var changes=new Dictionary<string,string>{{ini,WithTilt(old,angle)}};
        if(sync)changes[Normal]=WithTilt(normal,angle);
        var originals=changes.Keys.ToDictionary(path=>path,path=>File.Exists(path)?File.ReadAllText(path,Bytes):null);
        SaveControlFiles(changes,originals);
    }
    static string Sensor(string text, string id, bool nudge, int pullAxis, bool reverse, PlungerTune? plungerTune=null) {
        string kind = nudge ? "Nudge" : "Plunger", countKey = kind + "SensorCount";
        string[] fields = nudge ? new[] { "X", "Y", "AccX", "AccY", "VelX", "VelY" } : new[] { "Position", "Velocity" };
        int count;
        string raw = Read(text, "Input", countKey);
        if (raw.Length == 0)
            raw = "0";
        if (!int.TryParse(raw, out count) || count < 0 || count > 100)
            throw new Exception("Invalid " + countKey);
        int slot = -1, empty = -1;
        for (int i = 0; i < count; i++) {
            string prefix = "Mapping." + kind + i + ".";
            var values = fields.Select(k => Read(text, "Input", prefix + k)).ToArray();
            if (values.All(String.IsNullOrEmpty) && empty < 0)
                empty = i;
            if (!values.Any(v => Uses(v, id)))
                continue;
            if (values.Any(v => v.Length > 0 && !Uses(v, id)))
                throw new Exception(
                    "The " + kind +
                    " sensor combines two devices. Separate them in VPX before applying this preset.");
            if (slot < 0)
                slot = i;
            else
                foreach (string field in fields)
                    text = Put(text, "Input", prefix + field, "");
        }
        if (slot < 0)
            slot = empty >= 0 ? empty : count;
        if (slot >= 100)
            throw new Exception("No available " + kind + " sensor slot.");
        text = Put(text, "Input", countKey, Math.Max(count, slot + 1).ToString(Inv));
        string key = "Mapping." + kind + slot + ".";
        if (nudge) {
            // VPX uses the first active sensor. Keep the old sensor intact in the vacated slot.
            const string first="Mapping.Nudge0.";
            if(slot!=0) foreach(string field in NudgeFields) {
                string original=Read(text,"Input",first+field), incoming=Read(text,"Input",key+field);
                text=Put(text,"Input",key+field,original);
                text=Put(text,"Input",first+field,incoming);
            }
            // Preserve hand-tuned acceleration mappings on repeat setup.
            if(!Uses(Read(text,"Input",first+"AccX"),id) || !Uses(Read(text,"Input",first+"AccY"),id)) {
                text=new NudgeTune().WriteSlot(text,id);
            }
        } else {
            string position=Read(text,"Input",key+"Position");
            bool sameInput=PlungerTune.Matches(position,id,pullAxis);
            PlungerTune tune=plungerTune??(sameInput?PlungerTune.FromMapping(position):PlungerTune.Default);
            string velocity=sameInput?Read(text,"Input",key+"Velocity"):"";
            // VPX uses the first active plunger. Give the cabinet priority over a drifting gamepad.
            if (slot != 0)
                foreach (string field in fields)
                    text = Put(text, "Input", key + field, Read(text, "Input", "Mapping.Plunger0." + field));
            key = "Mapping.Plunger0.";
            text = Put(text, "Input", key + "Position",tune.Mapping(id,pullAxis,reverse));
            text = Put(text, "Input", key + "Velocity",velocity);
        }
        return text;
    }

    static string MapCabinet(string text,string id,Binding[] rows,string[] before,bool analog,string pullDevice,int pullAxis,bool reverse,string modelName,PlungerTune? tune=null) {
        text=MapButtons(text,id,rows,before,modelName);
        string bom=Bytes.GetString(System.Text.Encoding.UTF8.GetPreamble());
        bool marked=text.StartsWith(bom,StringComparison.Ordinal);
        if(marked)text=text.Substring(bom.Length);
        var devices=Read(text,"Input","Devices").Split(';').Where(s=>s.Length>0).ToList();
        if(!devices.Contains(pullDevice)){devices.Add(pullDevice);text=Put(text,"Input","Devices",String.Join(";",devices));}
        text = Sensor(text, pullDevice, false, pullAxis, reverse,tune);
        text = Put(text, "Player", "PlungerRetract", "0");
        if (analog) {
            text = Sensor(text, id, true, pullAxis, reverse);
            text = Put(text, "Player", "SimulatedPlumb", "1");
        }
        return (marked ? bom : "") + text;
    }
}

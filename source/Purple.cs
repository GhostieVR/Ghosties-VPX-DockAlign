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

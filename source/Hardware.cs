using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

sealed partial class DockAlign {
    // A position keeps its identity when the user changes the VPX action or learns another signal.
    sealed class Binding {
        public readonly string Id,Place;
        public readonly int X,Y;
        public readonly string Shape;
        public string Signal, Shared="", Group="";
        public bool Unknown {get{return Signal=="" && Shared=="";}}
        static readonly int[] Colors={0x83C8FF,0xFF9ECD,0xFFC247,0xC0A6FF,0xFFF1BC,0xABDF79,
            0xFFAB94,0xAFBBFF,0xE4ABEB,0x84E5FF,0xE9C29D};
        public System.Drawing.Color LinkColor {get{
            return Group==""?System.Drawing.Color.Empty:System.Drawing.Color.FromArgb(
                unchecked((int)0xff000000)|Colors[Group[Group.Length-1]-'A']);
        }}
        public string Code {get{return Place.Split(' ')[0];}}
        public string[] Actions;
        public readonly string[] Defaults;
        public string Label {get{return ShortAction(Actions);}}
        public Binding(string id,string place,int x,int y,string shape,string signal,params string[] actions){
            Id=id;Place=place;X=x;Y=y;Shape=shape;Signal=signal;Defaults=actions;Actions=actions;
        }
    }
    sealed class Hardware {
        public string Id,Name,Mode;
        public string[] MainPorts,SecondaryPorts;
        public int MinAxes,MinButtons,MinHats,PullAxis;
        public Func<short[],bool> SplitTriggers;
        public Func<bool,Binding[]> Layout;
        public string SignalFile(string device){return Path.Combine(InputData,Id+"-"+device+".inputs");}
    }
    // Add another verified model here with its own identity, input capabilities and positions.
    // Similar Xbox controller names alone cannot identify an edition.
    static readonly Hardware XR=new Hardware {
        Id="arcade2tv-xr-purple-v1",Name="Arcade2TV-XR",Mode="Purple mode",
        MainPorts=new[]{"0300fa665e0400008e020000","0300fa675e0400008e020000"},
        SecondaryPorts=new[]{"0300ba675e0400008e020000","0300ba665e0400008e020000"},
        MinAxes=5,MinButtons=8,MinHats=1,PullAxis=4,Layout=PurpleLayout,
        SplitTriggers=rest=>rest.Length>=6&&(rest[2]<-16000||rest[5]<-16000)
    };
    static readonly Hardware Generic=new Hardware {
        Id="generic",Name="Generic cabinet",Mode="Learn inputs",PullAxis=-1,
        SplitTriggers=rest=>false,Layout=split=>Enumerable.Range(1,40)
            .Select(i=>new Binding("input"+i,"Input "+i,0,0,"","")).ToArray()
    };
    static readonly Hardware[] Models={XR};
    static Hardware Identify(string family){
        var matches=Models.Where(m=>m.MainPorts.Contains(family)).ToArray();
        return matches.Length==1?matches[0]:null;
    }
    static Binding[] PurpleLayout(bool split){
        var rows=new[]{
            new Binding("lf","SL · Left side wall",114,145,"left","4","LeftFlipper","LeftStagedFlipper","UILeft"),
            new Binding("rf","SR · Right side wall",1306,145,"right","5","RightFlipper","RightStagedFlipper","UIRight"),
            new Binding("coin","TL · Menu (top left)",511,136,"button","10","Credit1"),
            new Binding("start","TR · Top panel, right button",909,136,"button","7","Start"),
            new Binding("l11","L1 · Left bank, top left",295,250,"button","2","LeftMagna","UIUp"),
            new Binding("l12","L2 · Left bank, top center",413,250,"button",""),
            new Binding("l13","L3 · Left bank, top right",531,250,"button",""),
            new Binding("l21","L4 · Left bank, middle left",295,368,"button","0","VRUp"),
            new Binding("l22","L5 · Left bank, middle center",413,368,"button","1","VRControllerCalibration"),
            new Binding("l23","L6 · Left bank, middle right",531,368,"button",""),
            new Binding("l31","L7 · Left bank, bottom left",236,486,"button",Axis(2,false),"VRDown"),
            new Binding("l32","L8 · Left bank, bottom right",354,486,"button",Axis(split?5:2,!split),"InGameUI"),
            new Binding("r11","R1 · Right bank, top left",1068,250,"button","6","RightMagna","UIDown"),
            new Binding("r12","R2 · Right bank, top center",1186,250,"button","258","LaunchBall"),
            new Binding("r13","R3 · Right bank, top right",1304,250,"button",""),
            new Binding("r21","R4 · Right bank, middle left",1068,368,"button",""),
            new Binding("r22","R5 · Right bank, middle center",1186,368,"button","259"),
            new Binding("r23","R6 · Right bank, middle right",1304,368,"button","9"),
            new Binding("r31","R7 · Right bank, bottom left",1009,486,"button","256","Service2"),
            new Binding("r32","R8 · Right bank, bottom right",1127,486,"button","257","Service3"),
            new Binding("stickL","← · Right stick, push left",851,378,"west",Axis(3,true),"ExitGame"),
            new Binding("stickR","→ · Right stick, push right",969,378,"east",Axis(3,false),"CoinDoor")
        };
        FillPurpleInputs(rows);
        return rows;
    }
    // X-Arcade wired Solo chart. Panel numbers start at 1, SDL buttons at 0.
    // Menu is SDL index 10. R6 is panel button 10 (SDL index 9).
    static void FillPurpleInputs(Binding[] rows){
        foreach(var pair in new Dictionary<string,string>{
            {"l12","3"},{"l13","4"},{"l23","5"},{"r13","8"},{"r21","0"},{"r23","9"}
        }){
            var row=rows.Single(r=>r.Id==pair.Key);
            if(!row.Unknown)continue;
            if(rows.Any(r=>r.Signal==pair.Value))row.Shared=pair.Value;
            else row.Signal=pair.Value;
        }
        AssignGroups(rows);
    }
    static void AssignGroups(Binding[] rows){
        int links=0;
        foreach(var row in rows)row.Group="";
        foreach(var row in rows.Where(r=>r.Shared!="")){
            var owner=rows.FirstOrDefault(r=>r.Signal==row.Shared);
            if(owner==null){row.Shared="";continue;}
            if(owner.Group=="")owner.Group="Link "+(char)('A'+links++);
            row.Group=owner.Group;
        }
    }
    static string SignalText(Binding[] rows){
        return String.Join("\r\n",rows.Select(r=>r.Id+"="+(r.Shared==""?r.Signal:"@"+r.Shared)))+"\r\n";
    }
    static void ReadSignals(string file,Binding[] rows){
        var saved=File.ReadAllLines(file).Where(s=>s.Length>0).Select(s=>s.Split('=')).ToDictionary(s=>s[0],s=>s[1]);
        foreach(var r in rows){
            string signal;
            if(!saved.TryGetValue(r.Id,out signal))continue;
            bool shared=signal.StartsWith("@");
            if(shared)signal=signal.Substring(1);
            if(signal!=""&&!Regex.IsMatch(signal,@"^\d{1,5}(;[ox];-?\d+(\.\d+)?)?$"))
                throw new InvalidDataException("Invalid saved input for "+r.Place);
            r.Shared=shared?signal:"";r.Signal=shared?"":signal;
        }
    }
    // Import earlier DockAlign profiles once. They stored signals under the original VPX action.
    static void ImportLegacy(string text,string id,Binding[] rows){
        Func<string,string[]> signals=a=>Read(text,"Input","Mapping."+a).Split('|').Select(s=>s.Trim())
            .Where(s=>s.StartsWith(id+";")&&!s.Contains("&")).Select(s=>s.Substring(id.Length+1)).ToArray();
        foreach(var r in rows){
            // Earlier profiles had volume up on R5, down on R8 and nothing on R7.
            string old=r.Id=="r22"?"Service3":r.Id=="r32"?"Service2":r.Id=="r31"?null:r.Defaults.FirstOrDefault();
            if(old==null)continue;
            var list=signals(old);
            string value=list.FirstOrDefault();
            if(r.Id=="r22")value=signals("VolumeUp").FirstOrDefault()??value;
            if(r.Id=="r32")value=signals("VolumeDown").FirstOrDefault()??value;
            if(r.Id=="l22" && value==null)value=signals("VRCenter").FirstOrDefault();
            if(r.Id=="coin")value=list.Contains("10")?"10":signals("Credit3").FirstOrDefault();
            if(value!=null)r.Signal=value;
        }
    }
    static void RestoreRows(Hardware model,string text,string id,Binding[] rows,bool legacy){
        string file=model.SignalFile(id);
        bool splitMenu=false;
        if(File.Exists(file)){
            ReadSignals(file,rows);
            if(model==XR){
                var menu=rows.Single(r=>r.Id=="coin");
                var r6=rows.Single(r=>r.Id=="r23");
                if(menu.Signal=="9" && (r6.Shared=="9" || r6.Unknown) && !rows.Any(r=>r.Signal=="10")){
                    menu.Signal="10";r6.Shared="";r6.Signal="9";splitMenu=true;
                }
            }
        }
        else if(legacy){
            // Resolve legacy owners before adding newly documented panel inputs.
            if(model==XR)foreach(var r in rows.Where(r=>r.Defaults.Length==0 && r.Id!="r22"))r.Signal=r.Shared="";
            ImportLegacy(text,id,rows);
        }
        else return;
        if(model==XR){
            FillPurpleInputs(rows);
            if(!File.Exists(file))splitMenu=true;
        }
        // The INI remains authoritative for actions, including edits made in VPX.
        var mapped=Actions.Keys.ToDictionary(a=>a,a=>Read(text,"Input","Mapping."+a).Split('|').Select(s=>s.Trim()).ToArray());
        foreach(var r in rows)r.Actions=Actions.Keys.Where(a=>r.Signal!=""&&mapped[a].Contains(id+";"+r.Signal)).ToArray();
        if(splitMenu){
            var menu=rows.Single(r=>r.Id=="coin");
            var r6=rows.Single(r=>r.Id=="r23");
            if(menu.Actions.Length==0 && r6.Actions.Contains("Credit1")){
                menu.Actions=new[]{"Credit1"};
                r6.Actions=r6.Actions.Where(a=>a!="Credit1").ToArray();
            }
        }
    }
    static string WheelActionName(string action){
        switch(action){
            case "LeftFlipper":case "UILeft":case "UIUp":case "UIPrev":return "Prev";
            case "RightFlipper":case "UIRight":case "UIDown":case "UINext":return "Next";
            case "LeftMagna":return "Letter -";
            case "RightMagna":return "Letter +";
            case "Start":return "Actions";
            case "LaunchBall":return "Play";
            case "InGameUI":return "Settings";
            case "ExitGame":return "Back / Quit";
            case "VRControllerCalibration":return "DockAlign";
            case "VRUp":return "Height +";
            case "VRDown":return "Height -";
            case "VRCenter":return "VR View";
            default:return null;
        }
    }
    static string WheelActionLabel(string[] actions){
        var labels=actions.Select(WheelActionName).Where(s=>s!=null).Distinct().ToArray();
        return String.Join(" / ",labels);
    }
    static string ActiveXrDeviceId(){
        if(!Directory.Exists(InputData))return "";
        // Preset contents identify the plunger, which can use a separate port.
        string inputs=Directory.GetFiles(InputData,XR.Id+"-*.inputs").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if(inputs==null)return "";
        string name=Path.GetFileNameWithoutExtension(inputs);
        return name.Length>XR.Id.Length+1?name.Substring(XR.Id.Length+1):"";
    }
    static void ExportWheelLabels(string iniText=null,string deviceId=null){
        if(GenericMode)return;
        string text=iniText??InitialSettings(ControlSource);
        string id=String.IsNullOrEmpty(deviceId)?ActiveXrDeviceId():deviceId;
        var rows=XR.Layout(false);
        if(!String.IsNullOrEmpty(id) && !String.IsNullOrEmpty(text))
            RestoreRows(XR,text,id,rows,false);
        Directory.CreateDirectory(Data);
        var lines=new List<string>{"# v1 "+XR.Id};
        foreach(var r in rows){
            string label=WheelActionLabel(r.Actions);
            if(label==""){
                var shared=r.Shared!=""?Array.Find(rows,x=>x.Signal==r.Shared):null;
                if(shared!=null)label=WheelActionLabel(shared.Actions);
            }
            lines.Add(r.Id+"="+label);
        }
        Write(Path.Combine(Data,"wheel-labels.txt"),String.Join("\r\n",lines)+"\r\n");
    }
}

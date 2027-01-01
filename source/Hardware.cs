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
        // Alt layer: one position is the Alt button. Held with another, it fires that one's AltActions.
        // VPX stores each as a two-button combination ("dev;alt & dev;button").
        public string[] AltActions=new string[0];
        public bool Alt,WasAlt;
        public string Label {get{return Alt && Actions.Length==0?"Alt (hold)":ShortAction(Actions);}}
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
        // Identity beyond a fixed list of ports: a device known by its USB ids, whatever its name.
        public Func<string,bool> Match;
        public bool Matches(string family){return Match!=null?Match(family):MainPorts.Contains(family);}
        public string SignalFile(string device){return Path.Combine(InputData,Id+"-"+device+".inputs");}
    }
    // Add another verified model here with its own identity, input capabilities and positions.
    // Similar Xbox controller names alone cannot identify an edition.
    static readonly string[] PurplePorts={"0300fa665e0400008e020000","0300fa675e0400008e020000"};
    // The same cabinet on X-Arcade's dedicated VPX firmware (v1.03, measured 31 Dec 2026): one
    // DirectInput device, USB 32BE:20A0, named "Arcade VPX Wired Ctrl-KMD", with 6 axes, 24 buttons
    // and 1 hat. Every panel button has its own number and the plunger has its own axis.
    // The four characters after the bus are a checksum of the name, so only the USB ids are compared.
    static bool XrVpxFamily(string family){
        return family!=null && family.Length>=24 && family.StartsWith("0300",StringComparison.Ordinal) &&
            family.Substring(8,16)=="be320000a0200000";
    }
    static bool XrVpxDevice(string id){
        return id!=null && id.StartsWith("SDLJoy_",StringComparison.Ordinal) && XrVpxFamily(id.Substring(7));
    }
    // The positions are the cabinet's. The signals and the plunger axis depend on its firmware.
    static Binding[] LayoutOf(Hardware model,string id,bool split){
        return model==XR && XrVpxDevice(id)?XrVpxLayout():model.Layout(split);
    }
    static int PullAxisOf(Hardware model,string id){return model==XR && XrVpxDevice(id)?5:model.PullAxis;}
    static readonly Hardware XR=new Hardware {
        Id="arcade2tv-xr-purple-v1",Name="Arcade2TV-XR",Mode="Purple mode",
        MainPorts=PurplePorts,
        SecondaryPorts=new[]{"0300ba675e0400008e020000","0300ba665e0400008e020000"},
        Match=family=>PurplePorts.Contains(family) || XrVpxFamily(family),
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
        var matches=Models.Where(m=>m.Matches(family)).ToArray();
        return matches.Length==1?matches[0]:null;
    }
    // Button numbers on the VPX firmware, from VPX's own table for this device
    // (src/input/SDLInputHandler.h, case ARCADE2TV_XR_PINBALL) and the diagram shipped with v1.03.
    static readonly Dictionary<string,string> XrVpxSignals=new Dictionary<string,string>{
        {"lf","6"},{"rf","16"},{"coin","7"},{"start","17"},
        {"l11","2"},{"l12","3"},{"l13","5"},{"l21","0"},{"l22","1"},{"l23","8"},{"l31","4"},{"l32","9"},
        {"r11","12"},{"r12","13"},{"r13","15"},{"r21","10"},{"r22","11"},{"r23","18"},{"r31","14"},{"r32","19"},
        {"stickL",Axis(3,true)},{"stickR",Axis(3,false)},{"stickU",Axis(4,true)},{"stickD",Axis(4,false)}
    };
    // Layouts offered by Restore default actions on the VPX firmware. The first is DockAlign's own:
    // the actions of the purple-mode layout, with the buttons under the palms left free.
    // The second is VPX's own layout for this firmware, Alt layer (L4 held) included.
    static readonly string[] XrVpxLayouts={"DockAlign","VPX default"};
    // VPX's Alt layer: L4 held with another button.
    const string XrVpxAltRow="l21";
    static readonly Dictionary<string,string[]> XrVpxOwnAlt=new Dictionary<string,string[]>{
        {"l13",new[]{"PerfOverlay"}},{"l23",new[]{"SlamTilt"}},{"l32",new[]{"Reset"}},
        {"r11",new[]{"CoinDoor"}},{"r12",new[]{"Service3"}},{"r13",new[]{"Service4"}},{"r22",new[]{"Service2"}},{"r23",new[]{"Service1"}},
        {"r31",new[]{"Credit2"}},{"r32",new[]{"ShowRules"}},
        {"stickU",new[]{"VRFront"}},{"stickD",new[]{"VRBack"}},{"stickL",new[]{"VRRight"}},{"stickR",new[]{"VRLeft"}}
    };
    static string[] XrVpxAltActions(int layout,Binding row){
        string[] actions;
        return (layout==1?XrVpxOwnAlt:XrDockAlt).TryGetValue(row.Id,out actions)?actions:new string[0];
    }
    static bool XrVpxIsAlt(int layout,Binding row){return row.Id==(layout==1?XrVpxAltRow:XrDockAltRow);}
    static readonly Dictionary<string,string[]> XrVpxOwnActions=new Dictionary<string,string[]>{
        {"lf",new[]{"LeftFlipper","LeftStagedFlipper"}},{"rf",new[]{"RightFlipper","RightStagedFlipper"}},
        {"l11",new[]{"Pause"}},{"l12",new[]{"VolumeUp"}},{"l13",new[]{"ExtraBall"}},
        {"l22",new[]{"VolumeDown"}},{"l23",new[]{"Tilt"}},{"l31",new[]{"LeftMagna"}},{"l32",new[]{"Start"}},
        {"r11",new[]{"VRCenter"}},{"r12",new[]{"VRUp"}},{"r13",new[]{"RightMagna"}},
        {"r21",new[]{"ExitGame"}},{"r22",new[]{"VRDown"}},{"r23",new[]{"LaunchBall"}},
        {"r31",new[]{"Credit1"}},{"r32",new[]{"InGameUI"}},
        {"coin",new[]{"MouseLeft"}},{"start",new[]{"MouseRight"}},
        {"stickL",new[]{"UILeft"}},{"stickR",new[]{"UIRight"}},
        {"stickU",new[]{"UIUp"}},{"stickD",new[]{"UIDown"}}
    };
    static string[] XrVpxActions(int layout,Binding row){
        string[] actions;
        if(layout==0)return row.Defaults;
        return XrVpxOwnActions.TryGetValue(row.Id,out actions)?actions:new string[0];
    }
    // DockAlign's own layout on the VPX firmware (the owner's, 31 Dec 2026). What was in use in purple
    // mode stays where it was. Exit moves to R4 as in VPX's layout, the right stick moves through menus,
    // L6 is the Alt button, and R3 and R6, under the right palm, stay empty.
    static readonly Dictionary<string,string[]> XrDockActions=new Dictionary<string,string[]>{
        {"lf",new[]{"LeftFlipper","LeftStagedFlipper","UILeft"}},{"rf",new[]{"RightFlipper","RightStagedFlipper","UIRight"}},
        {"coin",new[]{"Credit1"}},{"start",new[]{"Start"}},
        {"l11",new[]{"LeftMagna","UIUp"}},{"l13",new[]{"Pause"}},{"l21",new[]{"VRUp"}},{"l22",new[]{"VRControllerCalibration"}},
        {"l31",new[]{"VRDown"}},{"l32",new[]{"InGameUI"}},
        {"r11",new[]{"RightMagna","UIDown"}},{"r12",new[]{"LaunchBall"}},{"r21",new[]{"ExitGame"}},{"r22",new[]{"ExtraBall"}},
        {"r31",new[]{"Service2"}},{"r32",new[]{"Service3"}},
        // VPX 10.9 moves through its menus with UIPrev/UINext and changes a value with UIDecrease/UIIncrease.
        // The earlier names ride along for builds that still have them.
        {"stickU",new[]{"UIUp","UIPrev"}},{"stickD",new[]{"UIDown","UINext"}},{"stickL",new[]{"UILeft","UIDecrease"}},{"stickR",new[]{"UIRight","UIIncrease"}}
    };
    const string XrDockAltRow="l23";
    static readonly Dictionary<string,string[]> XrDockAlt=new Dictionary<string,string[]>{
        {"coin",new[]{"Credit2"}},{"start",new[]{"Reset"}},{"l13",new[]{"PerfOverlay"}},{"l32",new[]{"ShowRules"}},
        {"r11",new[]{"CoinDoor"}},{"r31",new[]{"Service1"}},{"r32",new[]{"Service4"}},
        {"stickU",new[]{"VolumeUp"}},{"stickD",new[]{"VolumeDown"}}
    };
    static Binding[] XrVpxLayout(){
        // The right stick's up and down are free here: in purple mode that axis is the plunger's.
        // Up is the negative direction, as VPX has it.
        var places=PurpleLayout(false).Select(p=>new{p.Id,p.Place,p.X,p.Y,p.Shape}).Concat(new[]{
            new{Id="stickU",Place="↑ · Right stick, push up",X=851,Y=410,Shape="north"},
            new{Id="stickD",Place="↓ · Right stick, push down",X=969,Y=410,Shape="south"}});
        return places.Select(p=>{
            string[] actions,alt;
            var row=new Binding(p.Id,p.Place,p.X,p.Y,p.Shape,XrVpxSignals[p.Id],XrDockActions.TryGetValue(p.Id,out actions)?actions:new string[0]);
            row.AltActions=XrDockAlt.TryGetValue(p.Id,out alt)?alt:new string[0];
            row.Alt=p.Id==XrDockAltRow;
            return row;
        }).ToArray();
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
        var alt=rows.FirstOrDefault(r=>r.Alt);
        return String.Join("\r\n",rows.Select(r=>r.Id+"="+(r.Shared==""?r.Signal:"@"+r.Shared)))+"\r\n"+(alt==null?"":"alt="+alt.Id+"\r\n");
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
        // A saved file is the whole truth: without an "alt" line there is no Alt button.
        string altId;
        saved.TryGetValue("alt",out altId);
        foreach(var r in rows)r.Alt=r.Id==altId;
    }
    // Two-button combinations on the cabinet, as (action, first input, second input).
    static List<string[]> PadCombos(string text,string id){
        var found=new List<string[]>();
        foreach(var line in MappingLines(text).Where(m=>!m.Groups[1].Value.Contains(".")))
            foreach(string token in line.Groups[2].Value.Split('|').Where(s=>s.Contains("&"))){
                var part=token.Split('&').Select(s=>s.Trim()).ToArray();
                if(part.Length==2 && part.All(p=>p.StartsWith(id+";",StringComparison.OrdinalIgnoreCase)))
                    found.Add(new[]{line.Groups[1].Value,InputOf(part[0].Substring(id.Length+1)),InputOf(part[1].Substring(id.Length+1))});
            }
        return found;
    }
    // Read the Alt layer back from the VPX settings. Without a saved Alt button (VPX's own layout,
    // never saved here), it is the input every combination shares, which VPX writes first.
    static void LoadAlt(string text,string id,Binding[] rows){
        foreach(var r in rows)r.AltActions=new string[0];
        var combos=PadCombos(text,id);
        var alt=rows.FirstOrDefault(r=>r.Alt && r.Signal!="");
        if(alt==null && combos.Count>0){
            string common=combos.SelectMany(c=>new[]{c[1],c[2]}.Distinct()).GroupBy(s=>s).OrderByDescending(g=>g.Count())
                .ThenBy(g=>g.Key==combos[0][1]?0:1).First().Key;
            alt=rows.FirstOrDefault(r=>r.Signal!="" && InputOf(r.Signal)==common);
            if(alt!=null)alt.Alt=true;
        }
        foreach(var r in rows)r.WasAlt=r.Alt;
        if(alt==null)return;
        string altInput=InputOf(alt.Signal);
        foreach(var c in combos){
            if(c[1]!=altInput && c[2]!=altInput)continue;
            string other=c[1]==altInput?c[2]:c[1];
            var row=rows.FirstOrDefault(r=>r!=alt && r.Signal!="" && InputOf(r.Signal)==other);
            if(row!=null && Actions.ContainsKey(c[0]) && !row.AltActions.Contains(c[0]))row.AltActions=row.AltActions.Concat(new[]{c[0]}).ToArray();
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
        // The shared-input repairs below belong to purple mode, where panel buttons double up.
        bool purple=model==XR && !XrVpxDevice(id);
        if(File.Exists(file)){
            ReadSignals(file,rows);
            if(purple){
                var menu=rows.Single(r=>r.Id=="coin");
                var r6=rows.Single(r=>r.Id=="r23");
                if(menu.Signal=="9" && (r6.Shared=="9" || r6.Unknown) && !rows.Any(r=>r.Signal=="10")){
                    menu.Signal="10";r6.Shared="";r6.Signal="9";splitMenu=true;
                }
            }
        }
        else if(model==XR && !purple){
            // Never saved here. Show what VPX holds for the cabinet, if anything, instead of the defaults.
            if(!MappingLines(text).Any(m=>!m.Groups[1].Value.Contains(".") && UsesAny(m.Groups[2].Value,id)))return;
            foreach(var r in rows)r.Alt=false;
        }
        else if(legacy && (purple || model!=XR)){
            // Resolve legacy owners before adding newly documented panel inputs.
            if(purple)foreach(var r in rows.Where(r=>r.Defaults.Length==0 && r.Id!="r22"))r.Signal=r.Shared="";
            ImportLegacy(text,id,rows);
        }
        else return;
        if(purple){
            FillPurpleInputs(rows);
            if(!File.Exists(file))splitMenu=true;
        }
        // The INI remains authoritative for actions, including edits made in VPX.
        var mapped=Actions.Keys.ToDictionary(a=>a,a=>Read(text,"Input","Mapping."+a).Split('|').Select(s=>s.Trim()).ToArray());
        foreach(var r in rows)r.Actions=Actions.Keys.Where(a=>r.Signal!=""&&mapped[a].Contains(id+";"+r.Signal)).ToArray();
        if(model==XR && !purple){
            // VPX's own layout uses other thresholds on the sticks: match the input, not the exact text.
            foreach(var r in rows.Where(r=>r.Signal!=""))r.Actions=Actions.Keys.Where(a=>mapped[a].Any(s=>!s.Contains("&") &&
                s.StartsWith(id+";",StringComparison.OrdinalIgnoreCase) && InputOf(s.Substring(id.Length+1))==InputOf(r.Signal))).ToArray();
            LoadAlt(text,id,rows);
        }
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
        var rows=LayoutOf(XR,id,false);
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

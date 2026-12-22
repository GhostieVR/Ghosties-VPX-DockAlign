using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed partial class DockAlign {
    // VPX build 5436 digital actions. Analog sensors have their own calibration and save path.
    static readonly Dictionary<string,string> Actions=new Dictionary<string,string>{
        {"LeftFlipper","Left flipper"},{"RightFlipper","Right flipper"},{"LeftMagna","L MagnaSave"},{"RightMagna","R MagnaSave"},
        {"LaunchBall","Launch ball"},{"Start","Start game"},{"Credit1","Coin 1"},{"Credit2","Coin 2"},{"Credit3","Coin 3"},{"Credit4","Coin 4"},
        {"ExtraBall","Extra ball"},{"Lockbar","Lockbar"},{"Pause","Pause"},{"ExitGame","Exit game"},{"InGameUI","Tweak menu"},
        {"VRControllerCalibration","DockAlign"},{"VRCenter","Align VR view"},{"VRUp","Table up"},{"VRDown","Table down"},{"VRFront","VR front"},{"VRBack","VR back"},
        {"VolumeUp","VPX volume +"},{"VolumeDown","VPX volume −"},{"ShowRules","Show rules"},{"PerfOverlay","Performance"},{"ToggleStereo","Stereo mode"},
        {"LeftNudge","Nudge left"},{"RightNudge","Nudge right"},{"CenterNudge","Nudge front"},{"Tilt","Tilt"},{"SlamTilt","Slam tilt"},
        {"CoinDoor","Coin door"},{"Reset","Reset"},{"Service1","Service 1"},{"Service2","Coin door down (ROM volume −)"},{"Service3","Coin door up (ROM volume +)"},{"Service4","Service 4"},
        {"Service5","Service 5"},{"Service6","Service 6"},{"Service7","Service 7"},{"Service8","Service 8"},
        {"Custom1","Custom 1"},{"Custom2","Custom 2"},{"Custom3","Custom 3"},{"Custom4","Custom 4"},
        {"LeftStagedFlipper","L staged flip"},{"RightStagedFlipper","R staged flip"},{"UILeft","Menu left"},{"UIRight","Menu right"},{"UIUp","Menu up"},{"UIDown","Menu down"},
        {"GenTournament","Tournament"},{"DebugBalls","Debug balls"},{"Debugger","Debugger"},
        // VPX 10.9 (7267, 7328, 7447) has these four in place of UILeft, UIRight, UIUp and UIDown.
        // They move through the games list and menus, so a button sharing one acts twice.
        {"UIPrev","List / menu previous"},{"UINext","List / menu next"},{"UIDecrease","Menu decrease"},{"UIIncrease","Menu increase"}
    };
    static readonly string[] Only109={"UIPrev","UINext","UIDecrease","UIIncrease"};
    // Actions the editor offers. The 10.8 names stay listed on 10.9 because row defaults still carry them.
    static string[] OfferedActions(bool newer){
        return Actions.Keys.Where(a=>newer || !Only109.Contains(a)).ToArray();
    }
    static string[] Standard(string primary){
        switch(primary){
            case "LeftFlipper":return new[]{primary,"LeftStagedFlipper","UILeft"};
            case "RightFlipper":return new[]{primary,"RightStagedFlipper","UIRight"};
            case "LeftMagna":return new[]{primary,"UIUp"};
            case "RightMagna":return new[]{primary,"UIDown"};
            default:return new[]{primary};
        }
    }
    static string ShortAction(string[] actions){
        if(actions.Length==0)return "Unassigned";
        string primary=actions[0];
        string label=primary=="Service2"?"Door vol −":primary=="Service3"?"Door vol +":Actions[primary];
        return label+(new HashSet<string>(actions).SetEquals(Standard(primary))?"":" +");
    }
    sealed class ActionEditor:Form {
        readonly CheckedListBox list=new CheckedListBox{CheckOnClick=true,IntegralHeight=false};
        readonly ComboBox quick=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        readonly Label summary=new Label();
        readonly Binding row;
        readonly string[] ids;
        public string[] Result {get{return list.CheckedIndices.Cast<int>().Select(i=>ids[i]).ToArray();}}
        T Add<T>(T c,string text,int x,int y,int w,int h) where T:Control{
            c.Text=text;c.SetBounds(x,y,w,h);Controls.Add(c);return c;
        }
        public void Choose(string[] selected){
            for(int i=0;i<ids.Length;i++)list.SetItemChecked(i,selected.Contains(ids[i]));
            if(selected.Length>0)list.TopIndex=Math.Max(0,Array.IndexOf(ids,selected[0]));
            UpdateSummary();
        }
        void UpdateSummary(){
            summary.Text=Result.Length==0?"Unassigned":String.Join("  +  ",Result.Select(a=>Actions[a]));
        }
        public ActionEditor(Binding b){
            // Keep anything the row already holds visible, so opening the editor never drops it.
            ids=OfferedActions(Is109(Root)).Union(b.Actions.Where(Actions.ContainsKey)).ToArray();
            row=b;Text=Brand+"   /   VPX actions";Font=new Font("Segoe UI",10);BackColor=Color.White;
            ClientSize=new Size(498,594);MinimumSize=new Size(450,440);StartPosition=FormStartPosition.CenterParent;
            Banner(this,row.Place,"VPX actions",52);
            Add(new Label(),row.Group==""?"Choose a standard action, or check any combination below.":"Shared input. Changes apply to every position marked "+row.Group+".",20,57,460,24);
            Add(quick,"",20,83,458,32);
            quick.Items.Add("Choose an action…");
            foreach(string id in ids)quick.Items.Add(Actions[id]+(Standard(id).Length>1?"   +   companion controls":""));
            quick.SelectedIndex=0;
            Add(list,"",20,123,458,302);
            list.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
            foreach(string id in ids)list.Items.Add(Actions[id]+"     ("+id+")");
            Add(summary,"",20,438,458,56);
            summary.AutoEllipsis=true;
            var reset=Add(new Button(),"Row default",20,500,124,34);
            var clear=Add(new Button(),"Clear actions",153,500,124,34);
            var cancel=Add(new Button{DialogResult=DialogResult.Cancel},"Cancel",250,548,100,34);
            var ok=Add(new Button{DialogResult=DialogResult.OK,BackColor=Color.FromArgb(94,55,165),ForeColor=Color.White,FlatStyle=FlatStyle.Flat},"Use actions",358,548,120,34);
            foreach(Control c in new Control[]{summary,reset,clear})c.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
            cancel.Anchor=ok.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
            AcceptButton=ok;CancelButton=cancel;Style(this,ok);
            Choose(row.Actions);
            quick.AutoCompleteSource=AutoCompleteSource.ListItems;
            quick.AutoCompleteMode=AutoCompleteMode.SuggestAppend;
            quick.SelectionChangeCommitted+=(s,e)=>{if(quick.SelectedIndex>0)Choose(Standard(ids[quick.SelectedIndex-1]));};
            list.ItemCheck+=(s,e)=>{if(IsHandleCreated)BeginInvoke((MethodInvoker)(()=>{if(!IsDisposed)UpdateSummary();}));};
            clear.Click+=(s,e)=>{quick.SelectedIndex=0;Choose(new string[0]);};
            reset.Click+=(s,e)=>{quick.SelectedIndex=0;Choose(row.Defaults);};
        }
    }

    // Edit only simple signals owned by these positions. Keep chords, other devices,
    // unmanaged signals, keyboard shortcuts and analog calibration intact.
    // "258" is a button. "514;o;0.500000" is an axis past a threshold; "x" is the other direction.
    static string InputOf(string signal){
        var part=signal.Split(';');
        return part[0].Trim()+(part.Length>1?";"+part[1].Trim().ToLowerInvariant():"");
    }
    // VPX 10.9 sees each X-Arcade port as an Xbox 360 controller and offers its pad layout for both.
    // Accepting it maps the port DockAlign leaves unused and adds pad defaults to the main one.
    // Two ports of one cabinet differ only in the checksum field of the SDL device ID.
    static bool SamePad(string a,string b){
        const string shape=@"^SDLJoy_[0-9a-f]{8}([0-9a-f]{24})_\d+$";
        Match m=Regex.Match(a,shape),n=Regex.Match(b,shape);
        return m.Success && n.Success && !a.Equals(b,StringComparison.OrdinalIgnoreCase) && m.Groups[1].Value==n.Groups[1].Value;
    }
    static IEnumerable<Match> MappingLines(string text){
        return Regex.Matches(text,@"(?im)^[ \t]*Mapping\.([\w.]+)[ \t]*=[ \t]*(.*?)[ \t]*\r?$").Cast<Match>();
    }
    // Other ports of the cabinet that hold any mapping. The plunger's port is DockAlign's own.
    static string[] OtherPorts(string text,string id,string rod){
        return Read(text,"Input","Devices").Split(';').Select(s=>s.Trim())
            .Where(d=>SamePad(id,d) && !d.Equals(rod,StringComparison.OrdinalIgnoreCase) && MappingLines(text).Any(m=>UsesAny(m.Groups[2].Value,d)))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    // A pad default on the main port that the positions cannot show: an owned axis at another threshold.
    static bool StrayThresholds(string text,string id,Binding[] rows){
        var signals=rows.Select(r=>r.Signal).Where(s=>s.Contains(";")).ToList();
        var inputs=new HashSet<string>(signals.Select(InputOf));
        return MappingLines(text).Where(m=>!m.Groups[1].Value.Contains(".")).SelectMany(m=>m.Groups[2].Value.Split('|')).Select(s=>s.Trim())
            .Any(s=>s.StartsWith(id+";",StringComparison.OrdinalIgnoreCase) && !s.Contains("&") && inputs.Contains(InputOf(s.Substring(id.Length+1)))
                && !signals.Contains(s.Substring(id.Length+1),StringComparer.OrdinalIgnoreCase));
    }
    // Remove everything VPX mapped to an unused port and stop it offering the layout again.
    static string ClearPad(string text,string pad){
        if(!Regex.IsMatch(pad,@"^SDLJoy_[0-9a-f]{32}_[1-9]\d*$"))throw new Exception("Invalid VPX device ID.");
        string bom=Bytes.GetString(System.Text.Encoding.UTF8.GetPreamble());
        bool marked=text.StartsWith(bom,StringComparison.Ordinal);
        if(marked)text=text.Substring(bom.Length);
        foreach(var line in MappingLines(text).ToList()){
            string key="Mapping."+line.Groups[1].Value,old=Read(text,"Input",key);
            if(!UsesAny(old,pad))continue;
            text=Put(text,"Input",key,String.Join(" | ",old.Split('|').Select(s=>s.Trim()).Where(s=>s!="" && !Uses(s,pad))));
        }
        text=Put(text,"Input","Device."+pad+".NoAutoLayout","1");
        return (marked?bom:"")+text;
    }
    static string MapButtons(string text,string id,Binding[] rows,string[] before,string modelName){
        if(!Regex.IsMatch(id,@"^SDLJoy_[0-9a-f]{32}_[1-9]\d*$"))throw new Exception("Invalid VPX device ID.");
        var missing=rows.FirstOrDefault(r=>r.Signal=="" && r.Actions.Length>0);
        if(missing!=null)throw new Exception("Learn an input for "+missing.Place+" or clear its actions before saving.");
        var duplicate=rows.Where(r=>r.Signal!="").GroupBy(r=>r.Signal).FirstOrDefault(g=>g.Count()>1);
        if(duplicate!=null)throw new Exception("These positions share an input. Keep one row and learn a distinct signal for the other: "+String.Join(", ",duplicate.Select(r=>r.Place)));
        string bom=Bytes.GetString(System.Text.Encoding.UTF8.GetPreamble());
        bool marked=text.StartsWith(bom,StringComparison.Ordinal);
        if(marked)text=text.Substring(bom.Length);
        // A position owns its button, or its axis in one direction, whatever threshold
        // another writer chose. VPX's own defaults for a pad use other thresholds.
        var ownedInputs=new HashSet<string>(before.Concat(rows.Select(r=>r.Signal)).Where(s=>s!="").Select(InputOf));
        Func<string,bool> owned=s=>s.StartsWith(id+";",StringComparison.OrdinalIgnoreCase) && !s.Contains("&") &&
            ownedInputs.Contains(InputOf(s.Substring(id.Length+1)));
        // Also visit digital actions this list does not know, such as those a later VPX adds.
        // Sensor slots (Mapping.Plunger0.Position) have a dotted name and are left alone.
        var others=Regex.Matches(text,@"(?im)^[ \t]*Mapping\.(\w+)[ \t]*=").Cast<Match>().Select(m=>m.Groups[1].Value)
            .Where(a=>!Actions.ContainsKey(a)).Distinct().ToList();
        foreach(string action in Actions.Keys.Concat(others)){
            string key="Mapping."+action,old=Read(text,"Input",key);
            var keep=old.Split('|').Select(s=>s.Trim()).Where(s=>s!=""&&!owned(s)).ToList();
            var add=rows.Where(r=>r.Actions.Contains(action)).Select(r=>id+";"+r.Signal).ToList();
            if(add.Count==0&&!old.Split('|').Any(s=>owned(s.Trim())))continue;
            bool absent=old.Length==0&&!Regex.IsMatch(text,@"(?im)^\s*"+Regex.Escape(key)+@"\s*=");
            if(absent&&keys.ContainsKey(action))keep.Add("Key;"+keys[action]);
            if(absent&&action=="GenTournament")keep.Add("Key;226 & Key;30");
            if(action=="VRControllerCalibration"&&!keep.Contains("OpenXR;12"))keep.Insert(0,"OpenXR;12");
            keep.AddRange(add);
            string next=String.Join(" | ",keep.Distinct());
            if(next!=old)text=Put(text,"Input",key,next);
        }
        var devices=Read(text,"Input","Devices").Split(';').Where(s=>s.Length>0).ToList();
        if(!devices.Contains(id)){devices.Add(id);text=Put(text,"Input","Devices",String.Join(";",devices));}
        string prefix="Device."+id+".";
        if(Read(text,"Input",prefix+"Name")=="")text=Put(text,"Input",prefix+"Name",modelName);
        if(Read(text,"Input",prefix+"Type")=="")text=Put(text,"Input",prefix+"Type","2");
        text=Put(text,"Input",prefix+"NoAutoLayout","1");
        return (marked?bom:"")+text;
    }
}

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
        {"VRControllerCalibration","DockAlign"},{"VRCenter","Align VR view"},{"VRUp","Table up"},{"VRDown","Table down"},{"VRFront","VR front"},{"VRBack","VR back"},{"VRLeft","VR left"},{"VRRight","VR right"},{"MouseLeft","Mouse left click"},{"MouseRight","Mouse right click"},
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
            // A menu direction, under both the names VPX has used for it.
            case "UIUp":return new[]{primary,"UIPrev"};
            case "UIDown":return new[]{primary,"UINext"};
            case "UILeft":return new[]{primary,"UIDecrease"};
            case "UIRight":return new[]{primary,"UIIncrease"};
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
        // Alt layer (offered where the cabinet supports it): the list edits one layer at a time.
        readonly ComboBox layer;
        readonly CheckBox altKey;
        string[] main,alt;
        int shownLayer;
        string[] Checked {get{return list.CheckedIndices.Cast<int>().Select(i=>ids[i]).ToArray();}}
        public string[] Result {get{return shownLayer==0?Checked:main;}}
        public string[] AltResult {get{return IsAlt?new string[0]:shownLayer==1?Checked:alt;}}
        public bool IsAlt {get{return altKey!=null && altKey.Checked;}}
        T Add<T>(T c,string text,int x,int y,int w,int h) where T:Control{
            c.Text=text;c.SetBounds(x,y,w,h);Controls.Add(c);return c;
        }
        public void Choose(string[] selected){
            for(int i=0;i<ids.Length;i++)list.SetItemChecked(i,selected.Contains(ids[i]));
            if(selected.Length>0)list.TopIndex=Math.Max(0,Array.IndexOf(ids,selected[0]));
            UpdateSummary();
        }
        void UpdateSummary(){
            Func<string[],string> names=a=>a.Length==0?"Unassigned":String.Join("  +  ",a.Select(x=>Actions[x]));
            summary.Text=layer==null?names(Result):"When pressed: "+names(Result)+"\r\nWith Alt held: "+(IsAlt?"(this is the Alt button)":names(AltResult));
        }
        public ActionEditor(Binding b):this(b,false){}
        public ActionEditor(Binding b,bool altLayer){
            // Keep anything the row already holds visible, so opening the editor never drops it.
            ids=OfferedActions(Is109(Root)).Union(b.Actions.Where(Actions.ContainsKey)).Union(b.AltActions.Where(Actions.ContainsKey)).ToArray();
            main=b.Actions.ToArray();alt=b.AltActions.ToArray();
            row=b;Text=Brand+"   /   VPX actions";Font=new Font("Segoe UI",10);BackColor=Color.White;
            ClientSize=new Size(498,594);MinimumSize=new Size(450,440);StartPosition=FormStartPosition.CenterParent;
            Banner(this,row.Place,"VPX actions",52);
            Add(new Label(),row.Group==""?"Choose a standard action, or check any combination below.":"Shared input. Changes apply to every position marked "+row.Group+".",20,57,460,24);
            if(altLayer){
                layer=Add(new ComboBox{Name="Layer",DropDownStyle=ComboBoxStyle.DropDownList},"",20,83,170,32);
                layer.Items.AddRange(new object[]{"When pressed","With Alt held"});layer.SelectedIndex=0;
                Add(quick,"",198,83,280,32);
            }
            else Add(quick,"",20,83,458,32);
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
            if(altLayer){
                altKey=Add(new CheckBox{Name="AltKey",Checked=b.Alt,Anchor=AnchorStyles.Bottom|AnchorStyles.Left},"This is the Alt button",292,504,190,28);
                new ToolTip().SetToolTip(altKey,"One button can be Alt. Held with another button, it fires that button's \"With Alt held\" actions.\nChoosing this one moves Alt here from any other button.");
                layer.SelectedIndexChanged+=(s,e)=>{
                    if(layer.SelectedIndex==shownLayer)return;
                    if(shownLayer==0)main=Checked;else alt=Checked;
                    shownLayer=layer.SelectedIndex;quick.SelectedIndex=0;
                    Choose(shownLayer==0?main:alt);
                };
                EventHandler altChanged=(s,e)=>{
                    // The Alt button has no Alt actions of its own.
                    if(altKey.Checked && shownLayer==1)layer.SelectedIndex=0;
                    layer.Enabled=!altKey.Checked;
                    UpdateSummary();
                };
                altKey.CheckedChanged+=altChanged;altChanged(null,null);
            }
            cancel.Anchor=ok.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
            AcceptButton=ok;CancelButton=cancel;Style(this,ok);
            Choose(row.Actions);
            quick.AutoCompleteSource=AutoCompleteSource.ListItems;
            quick.AutoCompleteMode=AutoCompleteMode.SuggestAppend;
            quick.SelectionChangeCommitted+=(s,e)=>{if(quick.SelectedIndex>0)Choose(Standard(ids[quick.SelectedIndex-1]));};
            list.ItemCheck+=(s,e)=>{if(IsHandleCreated)BeginInvoke((MethodInvoker)(()=>{if(!IsDisposed)UpdateSummary();}));};
            clear.Click+=(s,e)=>{quick.SelectedIndex=0;Choose(new string[0]);};
            reset.Click+=(s,e)=>{quick.SelectedIndex=0;Choose(shownLayer==0?row.Defaults:new string[0]);};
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
    // Remove every digital action VPX mapped to the cabinet itself, chords included, so a layout
    // chosen here replaces VPX's own instead of sitting beside it. Sensor slots (dotted names) stay.
    static string ClearPadActions(string text,string pad){
        if(!Regex.IsMatch(pad,@"^SDLJoy_[0-9a-f]{32}_[1-9]\d*$"))throw new Exception("Invalid VPX device ID.");
        string bom=Bytes.GetString(System.Text.Encoding.UTF8.GetPreamble());
        bool marked=text.StartsWith(bom,StringComparison.Ordinal);
        if(marked)text=text.Substring(bom.Length);
        foreach(var line in MappingLines(text).Where(m=>!m.Groups[1].Value.Contains(".")).ToList()){
            string key="Mapping."+line.Groups[1].Value,old=Read(text,"Input",key);
            if(!UsesAny(old,pad))continue;
            text=Put(text,"Input",key,String.Join(" | ",old.Split('|').Select(s=>s.Trim()).Where(s=>s!="" && !Uses(s,pad))));
        }
        return (marked?bom:"")+text;
    }
    // Whether any two-button combination uses the cabinet: VPX's own layout has them (its Alt layer).
    static bool PadChords(string text,string pad){
        return MappingLines(text).Where(m=>!m.Groups[1].Value.Contains(".")).SelectMany(m=>m.Groups[2].Value.Split('|'))
            .Any(s=>s.Contains("&") && Uses(s,pad));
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
        Func<string,bool> single=s=>s.StartsWith(id+";",StringComparison.OrdinalIgnoreCase) && !s.Contains("&") &&
            ownedInputs.Contains(InputOf(s.Substring(id.Length+1)));
        // Alt layer: a combination of the Alt button (now, or when loaded) and another owned input.
        // Any other combination, on this device or not, is the user's own and is kept.
        var altRow=rows.FirstOrDefault(r=>r.Alt);
        if(altRow!=null && altRow.Signal=="")throw new Exception("Learn an input for the Alt button ("+altRow.Place+") or choose another before saving.");
        var lost=rows.FirstOrDefault(r=>r.AltActions.Length>0 && !r.Alt && (altRow==null || r.Signal==""));
        if(lost!=null)throw new Exception(altRow==null?"Choose an Alt button, or clear the Alt actions of "+lost.Place+", before saving."
            :"Learn an input for "+lost.Place+" or clear its Alt actions before saving.");
        var altInputs=new HashSet<string>(rows.Where(r=>(r.Alt || r.WasAlt) && r.Signal!="").Select(r=>InputOf(r.Signal)));
        Func<string,bool> combo=s=>{
            if(!s.Contains("&") || altInputs.Count==0)return false;
            var part=s.Split('&').Select(p=>p.Trim()).ToArray();
            if(part.Length!=2 || !part.All(p=>p.StartsWith(id+";",StringComparison.OrdinalIgnoreCase)))return false;
            var inputs=part.Select(p=>InputOf(p.Substring(id.Length+1))).ToArray();
            return inputs.All(ownedInputs.Contains) && inputs.Any(altInputs.Contains);
        };
        Func<string,bool> owned=s=>single(s) || combo(s);
        // Also visit digital actions this list does not know, such as those a later VPX adds.
        // Sensor slots (Mapping.Plunger0.Position) have a dotted name and are left alone.
        var others=Regex.Matches(text,@"(?im)^[ \t]*Mapping\.(\w+)[ \t]*=").Cast<Match>().Select(m=>m.Groups[1].Value)
            .Where(a=>!Actions.ContainsKey(a)).Distinct().ToList();
        foreach(string action in Actions.Keys.Concat(others)){
            string key="Mapping."+action,old=Read(text,"Input",key);
            var keep=old.Split('|').Select(s=>s.Trim()).Where(s=>s!=""&&!owned(s)).ToList();
            var add=rows.Where(r=>r.Actions.Contains(action)).Select(r=>id+";"+r.Signal).ToList();
            if(altRow!=null)add.AddRange(rows.Where(r=>r!=altRow && r.AltActions.Contains(action)).Select(r=>id+";"+altRow.Signal+" & "+id+";"+r.Signal));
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

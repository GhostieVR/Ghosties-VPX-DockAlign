using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

sealed partial class DockAlign {
    static readonly Random Shuffle=new Random();
    static string SetupFile {get{return Path.Combine(Data,"cabinet-mode.txt");}}
    static string FilterFile {get{return Path.Combine(Data,"input-filters.txt");}}
    // Holds the cabinet settle percentage while X-Arcade Sensor mode is on, otherwise "off".
    static string XArcadeNudgeFile {get{return Path.Combine(Data,"x-arcade-nudge.txt");}}
    static int XArcadeSettle(){
        int settle;
        return File.Exists(XArcadeNudgeFile) && Int32.TryParse(File.ReadAllText(XArcadeNudgeFile).Trim(),System.Globalization.NumberStyles.None,Inv,out settle) && settle<=100?settle:-1;
    }
    static bool GenericMode {get{return File.Exists(SetupFile) && File.ReadAllText(SetupFile).Trim()=="generic";}}

    static string NextTable(string current){
        if(String.IsNullOrEmpty(current))return null;
        string full=Path.GetFullPath(current);
        var choices=Directory.EnumerateFiles(Path.GetDirectoryName(full))
            .Where(p=>String.Equals(Path.GetExtension(p),".vpx",StringComparison.OrdinalIgnoreCase)
                && !String.Equals(p,full,StringComparison.OrdinalIgnoreCase)).ToArray();
        return choices.Length==0?null:choices[Shuffle.Next(choices.Length)];
    }
    void RandomTable(){
        if(String.IsNullOrEmpty(selected)){
            Say("Choose or drop a table first to set the folder for Random table.");
            return;
        }
        string next=NextTable(selected);
        if(next==null){Say("There are no other VPX tables in this folder.");return;}
        SelectTable(next);
        Say(Path.GetFileName(next)+" selected. Choose Save and play in VR when ready.");
    }
    static Form SetupDialog(string title,string detail,int height){
        var f=new Form{Text=Brand+"   /   "+title,Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(540,height),
            AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
        Banner(f,title,detail,72);
        return f;
    }
    static T PlaceSetup<T>(Form f,T control,string text,int x,int y,int width,int height) where T:Control{
        if(!(control is NumericUpDown))control.Text=text;
        control.SetBounds(x,y,width,height);
        f.Controls.Add(control);
        return control;
    }
    static readonly Color WizardAccent=Color.FromArgb(204,182,255);
    void PlayerStep(Form f){
        PlaceSetup(f,new Label{ForeColor=Muted},"Selected VPX folder",22,90,202,22);
        var folder=PlaceSetup(f,new TextBox{ReadOnly=true,AccessibleName="Selected VPX folder"},"",22,116,382,30);
        var locate=PlaceSetup(f,new Button(),"Browse...",414,112,104,33);
        var heading=new Font(f.Font,FontStyle.Bold);
        f.Disposed+=(s,e)=>heading.Dispose();
        PlaceSetup(f,new Label{Font=heading},"I launch tables from DockAlign",22,165,496,24);
        PlaceSetup(f,new Label(),"If the folder above is correct, click Next.",22,193,496,30);
        PlaceSetup(f,new Label{Font=heading,ForeColor=WizardAccent},
            "I launch tables directly through VPX or another frontend",22,239,496,27);
        var instructions=PlaceSetup(f,new Label{ForeColor=WizardAccent},"",22,269,496,68);
        var automatic=PlaceSetup(f,new Button(),"Automatic alignment...",22,341,223,38);
        var status=PlaceSetup(f,new Label(),"",22,394,496,64);
        Action refresh=()=>{
            folder.Text=Root;
            int state=Compatibility(Path.Combine(Root,"VPinballX_BGFX64.exe"),0);
            string plugin=PluginStatus(Root,state);
            status.Text=plugin;
            status.ForeColor=plugin==PluginUpdate?WarningAmber:plugin==PluginReady?Teal:Muted;
            if(state==0)
                instructions.Text="Click Browse and select the folder containing VPinballX_BGFX64.exe.";
            else if(plugin==PluginReady)
                instructions.Text="DockAlign is already set up for this folder. Click Next.";
            else if(state==4 || state==2)
                instructions.Text="Open Automatic alignment and select Compatibility settings to allow alignment. Then close VPX, select Install or refresh and click Next.";
            else
                instructions.Text="To align tables you open outside DockAlign, close VPX. Click Automatic alignment below and select Install or refresh. Then return here and click Next.";
        };
        locate.Click+=(s,e)=>Try(()=>{if(BrowsePlayer(f))refresh();});
        automatic.Click+=(s,e)=>Try(()=>{Automatic(f);refresh();});
        refresh();
        Style(f,automatic);
    }
    static RadioButton[] PositionSaveStep(Form f,WrapTip tips){
        PlaceSetup(f,new Label(),"After you align a table and adjust its position, should DockAlign save those changes automatically?",22,90,496,48);
        var choices=new[]{"Off","Current table only","All tables (cabinet defaults)","Automatic"};
        var details=new[]{"Review changes and decide whether to keep them yourself.",
            "Each table you adjust keeps its own position. Other tables do not move.",
            "Every adjustment moves all tables, such as after moving your chair.",
            "Recommended. Your first adjustment sets every table. After that, an adjustment is saved only for the table you are playing."};
        var examples=new[]{
            "Good for experimenting. Review the adjustment before starting another game.\nTurning auto-save off keeps positions you already saved.",
            "Choose this if one table sits too high or too far away. Align, adjust it and exit without aligning again.\nThe next time you align that table, DockAlign uses its saved position.",
            "Choose this if you moved your chair or cabinet. Adjust one table to update the shared position.\nTables with individual positions keep them. To include one, reset its position in Table profile.",
            "Align your first table, adjust it until it feels right and quit the table. Every table then lands there.\nIf one table still sits wrong, adjust it. Only that table changes."};
        var buttons=new RadioButton[4];
        int current=AutoUnset()?3:AutoMode();
        // Shown with the recommended choice first. The array stays in mode order.
        int[] order={3,1,2,0};
        for(int i=0;i<4;i++){
            int row=Array.IndexOf(order,i);
            // The recommended choice has two lines of text, the others one. A label drops
            // a line that does not fit whole, so leave more height than the text needs.
            int y=row==0?139:163+54*row;
            buttons[i]=PlaceSetup(f,new RadioButton{Checked=current==i,ForeColor=WizardAccent,
                AccessibleDescription=details[i],Font=new Font(f.Font,FontStyle.Bold),TabIndex=10+row},choices[i],22,y,496,26);
            var detail=PlaceSetup(f,new Label{Cursor=Cursors.Hand},details[i],43,y+25,466,row==0?46:26);
            var button=buttons[i];
            tips.SetToolTip(button,examples[i]);tips.SetToolTip(detail,examples[i]);
            button.AccessibleDescription=details[i]+" "+examples[i];
            detail.Click+=(s,e)=>{button.Checked=true;button.Focus();};
        }
        PlaceSetup(f,new Label{ForeColor=Muted},"Standalone 10.9 saves when you quit the table. Other supported builds save when you exit VPX. This leaves games list height unchanged.",22,388,496,44);
        PlaceSetup(f,new Label{ForeColor=Teal},"Next saves your choice. Change it later under Auto-save position. If your first adjustment was off, click Recalibrate there and adjust again.",22,436,496,40);
        return buttons;
    }
    void ApplyPositionSaveStep(RadioButton[] buttons){
        int selected=Array.FindIndex(buttons,b=>b.Checked);
        if(selected<0)throw new InvalidOperationException("Choose a position saving option.");
        if(selected!=AutoMode() || AutoUnset())SetMode(selected);
        autoSave.SelectedIndex=AutoMode();
        ReviewPosition();
    }
    sealed class WizardController {
        public string Id,Label;
        public override string ToString(){return Label;}
    }
    static string[] WizardXrDevices(){
        if(!Directory.Exists(InputData))return new string[0];
        return Directory.GetFiles(InputData,XR.Id+"-*.inputs")
            .Select(path=>Path.GetFileNameWithoutExtension(path).Substring(XR.Id.Length+1))
            .Where(id=>System.Text.RegularExpressions.Regex.IsMatch(id,@"^SDLJoy_[0-9a-f]{32}_[1-9]\d*$"))
            .OrderByDescending(id=>File.GetLastWriteTimeUtc(XR.SignalFile(id))).ThenBy(id=>id).ToArray();
    }
    // True when the preset would change nothing for this controller.
    // Null when the saved sensor cannot be read, such as hand-edited axes: never preselect an overwrite.
    static bool? WizardNudgeApplied(string id){
        try{
            var now=NudgeTune.Load(InitialSettings(ControlSource),id);
            var want=GhostieAxes();
            // Tilt is left out: it has its own wizard page, and a level chosen there is not a reason to offer the preset again.
            return now.Mode==2 && XArcadeSettle()==want.Settle && now.Strength==want.Strength &&
                now.Dead.SequenceEqual(want.Dead) && now.Scale.SequenceEqual(want.Scale) && now.Limit.SequenceEqual(want.Limit) &&
                MotionSettings.Load().Encode()==GhostieFilters(MotionSettings.Load()).Encode();
        }catch{return null;}
    }
    static void ApplyWizardNudge(string id){
        if(id==null || !WizardXrDevices().Contains(id))
            throw new IOException("Save your X-Arcade buttons in Open controls, then select the main controller here.");
        using(Guard()){
            string current=InitialSettings(ControlSource);
            NudgeTune.Load(current,id); // Respect the editor's custom-axis checks.
            var motion=GhostieFilters(MotionSettings.Load());
            if(File.Exists(FilterFile))File.Copy(FilterFile,FilterFile+"."+DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff",Inv)+".bak");
            SaveTune(id,GhostieAxes(),current,motion);
        }
    }
    // Three levels, plus the saved angle when it is none of them. Nothing is preselected that
    // would change VPX: Next saves only when the choice differs from the one shown on arrival.
    // The angles were measured on VPX 10.9. Any other release gets an explanation and no choices.
    static RadioButton[] TiltStep(Form f,WrapTip tips,bool generic,out int initial){
        if(!Is109(Root)){
            initial=-1;
            PlaceSetup(f,new Label{ForeColor=WizardAccent,Font=new Font(f.Font,FontStyle.Bold)},"These tilt levels are for VPX 10.9.",22,95,496,26);
            PlaceSetup(f,new Label{Name="WizardTiltUnavailable"},"DockAlign offers a tight, medium and loose tilt angle that were measured on VPX 10.9. The selected VPX folder runs another version, where the same angles are not recommended. Next leaves its tilt setting as it is.",22,128,496,88);
            PlaceSetup(f,new Label{ForeColor=Muted},"To set an angle by hand, open Controls and nudge, choose Tune nudge and check Change tilt threshold.",22,222,496,46);
            return new RadioButton[0];
        }
        decimal? saved=SavedTilt();
        bool sensor=!generic && XArcadeSettle()>=0;
        PlaceSetup(f,new Label(),"VPX hangs a simulated plumb bob inside the cabinet. Every nudge swings it. When it swings past the angle below, the game gives a tilt warning. A smaller angle tilts sooner.",22,90,496,64);
        string[] names={"Tight","Medium","Loose"};
        string[] details={
            "Competitive, like a strictly set up machine. Hard shoves earn warnings.",
            "In between. Room for firm nudges, and rough play still tilts. Ghostie's nudge defaults set this level.",
            "Where VPX 10.9 starts when no angle is saved, and the most forgiving of the three."};
        const string help="Each table decides how many warnings end the ball, so try a few games before changing again.\n"+
            "For any other angle from 0.15 to 15 degrees, open Controls and nudge, choose Tune nudge\n"+
            "and check Change tilt threshold. Changing tilt keeps your nudge strength, filters and buttons.";
        int custom=saved.HasValue && !TiltLevels.Contains(saved.Value)?1:0;
        initial=!saved.HasValue?(sensor?PresetTilt:2):custom==1?3:Array.IndexOf(TiltLevels,saved.Value);
        var buttons=new RadioButton[3+custom];
        var bold=new Font(f.Font,FontStyle.Bold);
        f.Disposed+=(s,e)=>bold.Dispose();
        for(int i=0;i<buttons.Length;i++){
            int y=162+70*i;
            string title=i==3?"Keep my setting: "+saved.Value.ToString("0.00",Inv)+" degrees":
                names[i]+": "+TiltLevels[i].ToString("0.00",Inv)+" degrees"+(i==PresetTilt && sensor?" (recommended with X-Arcade Sensor)":i==2?" (VPX default)":"");
            string detail=i==3?"Set in Tune nudge or in VPX. Next leaves it as it is.":details[i];
            var button=buttons[i]=PlaceSetup(f,new RadioButton{Name="WizardTilt"+i,Checked=i==initial,ForeColor=WizardAccent,Font=bold,
                AccessibleDescription=detail+" "+help},title,22,y,496,26);
            var label=PlaceSetup(f,new Label{Cursor=Cursors.Hand},detail,43,y+27,466,42);
            tips.SetToolTip(button,help);tips.SetToolTip(label,help);
            label.Click+=(s,e)=>{button.Checked=true;button.Focus();};
        }
        int below=162+70*buttons.Length+6;
        PlaceSetup(f,new Label{Name="WizardTiltAdvice",ForeColor=Teal},sensor?
            "You use the X-Arcade Sensor nudge type, so Medium is the recommended level. Tight is competitive and Loose is the most forgiving.":
            "Medium is what Ghostie's defaults set for the X-Arcade Sensor nudge type. With any other nudge setup, start with Loose and tighten it if the game never tilts.",22,below,496,46);
        PlaceSetup(f,new Label{ForeColor=Muted},"Next saves a change. Close VPX first. Your current level stays selected until you pick another. Hover for other angles.",22,below+50,496,46);
        return buttons;
    }
    void SetupWizard(){
        int step=0;
        bool generic=GenericMode;
        string[] titles={"Choose your cabinet","How do you start your tables?","Cabinet buttons and plunger","How easily should the game tilt?","Auto-save table position?","Setup complete"};
        while(true){
            bool xrSetup=step==2 && !generic;
            // The tilt page grows by one row when the saved angle is none of the three levels.
            int height=step==1?524:xrSetup?768:step==3 && Is109(Root)?(SavedTilt().HasValue && !TiltLevels.Contains(SavedTilt().Value)?615:545):step==4?535:step==5?550:375;
            using(var tips=new WrapTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=24000,ShowAlways=true})
            using(var f=SetupDialog(xrSetup?"Set up your X-Arcade2TV-XR":titles[step],"Setup wizard    /    "+(step+1)+" of "+titles.Length+(step==2 && generic?"    /    Optional":""),height)){
                var back=PlaceSetup(f,new Button{DialogResult=DialogResult.Retry},"Back",22,height-59,100,36);
                back.Enabled=step>0;
                f.CancelButton=PlaceSetup(f,new Button{DialogResult=DialogResult.Cancel},"Close",276,height-59,110,36);
                var next=PlaceSetup(f,new Button(),step==5?"Finish":"Next",398,height-59,120,36);
                Button primary=next;
                RadioButton[] saveChoices=null,tiltChoices=null;
                int tiltShown=-1;
                CheckBox preset=null,soft=null;
                bool fresh=false;
                ComboBox device=null;
                Action refreshDevices=null;
                switch(step){
                    case 0:
                        PlaceSetup(f,new Label(),"Choose Arcade2TV-XR for its button layout, in purple mode or on X-Arcade's VPX firmware. Choose Generic cabinet to assign your own controller buttons.",22,96,496,60);
                        var mode=PlaceSetup(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},"",22,164,496,32);
                        mode.Items.AddRange(new[]{"Arcade2TV-XR","Generic cabinet (learn inputs)"});
                        mode.SelectedIndex=generic?1:0;
                        mode.SelectedIndexChanged+=(s,e)=>generic=mode.SelectedIndex==1;
                        PlaceSetup(f,new Label{ForeColor=Muted},"Click Next to save your choice. You can change it later in Setup wizard.",22,221,496,54);
                        break;
                    case 1:
                        PlayerStep(f);
                        break;
                    case 2:
                        if(xrSetup){
                            // A cabinet with no saved profile gets one click. Once a profile exists the page says so.
                            var profiles=WizardXrDevices();
                            fresh=profiles.Length==0;
                            PlaceSetup(f,new Label{Name="WizardButtonsIntro"},fresh?
                                "Connect the X-Arcade, in purple mode or on its VPX firmware, and click Use default buttons. It saves the standard buttons, plunger and nudge. Use Open controls to change what a button does.":
                                "Your X-Arcade buttons are saved (last saved "+File.GetLastWriteTime(XR.SignalFile(profiles[0])).ToString("d MMM yyyy",Inv)+"). Use Open controls to check or change them, or continue below.",22,92,496,58);
                            preset=PlaceSetup(f,new CheckBox{Name="WizardGhostieNudge",ForeColor=WizardAccent},
                                "Apply Ghostie's nudge defaults (recommended for X-Arcade users)",22,215,496,30);
                            var summary=PlaceSetup(f,new Label(),GhostieSummary(),43,253,472,65);
                            string presetHelp="Next applies the full preset once, including linked VPX settings. Close VPX first.\n"+
                                (Is109(Root)?"It enables simulated tilt at 3.40 degrees. Lower angles make it easier to tilt.\n"+
                                "Standalone 7267 starts at 4 degrees. ":"Tilt stays as saved: the preset's 3.40 degrees is for VPX 10.9. ")+
                                "Your buttons, plunger and table overrides stay as saved.\n\n"+
                                "Already happy with your nudges? Clear this box. To change tilt alone, use the\n"+
                                "next page, which offers 2.85 (tight), 3.40 (medium) and 4.00 (loose) on VPX 10.9.";
                            tips.SetToolTip(preset,presetHelp);tips.SetToolTip(summary,presetHelp);
                            preset.AccessibleDescription=presetHelp;
                            var deviceLabel=PlaceSetup(f,new Label(),"Main X-Arcade controller",43,328,472,23);
                            device=PlaceSetup(f,new ComboBox{Name="WizardNudgeDevice",DropDownStyle=ComboBoxStyle.DropDownList,
                                AccessibleName="Main X-Arcade controller"},"",43,354,472,31);
                            const string portHelp="Choose the port that handles your cabinet buttons and nudging.\nIf the plunger has its own port, keep that one for the plunger.\nMissing a controller? Open controls, save its buttons and return here.\nWith several saved profiles the newest is selected. Older ones are usually ports VPX no longer sees.";
                            tips.SetToolTip(device,portHelp);tips.SetToolTip(deviceLabel,portHelp);
                            device.AccessibleDescription=portHelp;
                            var note=PlaceSetup(f,new Label{ForeColor=Muted},"",43,400,472,66);
                            var typesTitle=PlaceSetup(f,new Label(),"Nudge sensor types",22,468,496,24);
                            typesTitle.Font=new Font(f.Font,FontStyle.Bold);
                            string[] types={
                                "X-Arcade Sensor (DockAlign): built for this cabinet. One slap gives one push and one return, with no wobble afterwards. The preset uses this.",
                                "Intent Sensor (VPX): VPX finds each push and rocks a simulated cabinet. Works with any sensor, but the ball sways for a second after a hard slap.",
                                "Cabinet Sensor (direct, VPX): the ball follows the sensor exactly. Best with a calibrated sensor. On an X-Arcade its ringing shows as jiggle."};
                            for(int i=0;i<types.Length;i++){
                                var type=PlaceSetup(f,new Label{ForeColor=i==0?WizardAccent:Muted},types[i],22,494+i*46,496,44);
                                tips.SetToolTip(type,"Change the sensor type any time: open Controls and nudge, choose Tune nudge,\nand hover over Nudge sensor type for the full description of each.");
                            }
                            soft=PlaceSetup(f,new CheckBox{Name="WizardSoftPlunger",ForeColor=WizardAccent,Checked=SoftPlunger && Is109(Root),Enabled=Is109(Root)},
                                Is109(Root)?"X-Arcade plunger filter (recommended)":"X-Arcade plunger filter (needs VPX 10.9)",22,634,496,28);
                            var softNote=PlaceSetup(f,new Label{ForeColor=Muted},Is109(Root)?
                                "Guiding the plunger home pushes the ball softly. Letting go launches as usual. Close VPX and save your plunger in Open controls first.":
                                "Not available for this VPX version. It needs VPX 10.9.",43,662,472,42);
                            tips.SetToolTip(soft,SoftPlungerHelp);tips.SetToolTip(softNote,SoftPlungerHelp);
                            soft.AccessibleDescription=SoftPlungerHelp;
                            Action updatePreset=()=>{
                                // A disabled Label draws in the system's dark grey, unreadable on this background.
                                // Set the lit colour by name: the theme has not been applied to the label yet.
                                device.Enabled=preset.Checked;
                                deviceLabel.ForeColor=preset.Checked?Light:Muted;
                                next.Enabled=!preset.Checked || device.SelectedIndex>=0;
                                var chosen=device.SelectedItem as WizardController;
                                bool applied=chosen!=null && WizardNudgeApplied(chosen.Id)==true;
                                // An unticked "recommended" box reads as not done, so say it is done.
                                preset.Text=!applied?"Apply Ghostie's nudge defaults (recommended for X-Arcade users)":
                                    preset.Checked?"Apply Ghostie's nudge defaults again":"Ghostie's nudge defaults are already applied";
                                note.Text=!preset.Checked?(applied?
                                        "Nothing to do here. Check the box only to apply them again"+(Is109(Root)?", which also sets tilt back to 3.40 degrees.":"."):
                                        device.Items.Count==0?"Save your buttons above first. This preset is offered once they are saved.":
                                        "Leave unchecked to keep your nudge tuning. You can try this preset later in Tune nudge."):
                                    device.Items.Count==0?"Use Open controls and save your buttons first. Then return here to apply the preset.":
                                    device.SelectedIndex<0?"Choose the main X-Arcade controller above before continuing.":
                                    "Close VPX first. Next replaces cabinet nudge tuning and shared filters, including linked VPX settings. Buttons, plunger and table overrides stay unchanged.";
                            };
                            // Recommended, so start checked whenever it would change something. Once the
                            // user clicks the box, the choice is theirs for the rest of this page.
                            bool touched=false;
                            Action suggest=()=>{
                                var item=device.SelectedItem as WizardController;
                                if(!touched)preset.Checked=item!=null && WizardNudgeApplied(item.Id)==false;
                            };
                            preset.Click+=(s,e)=>touched=true;
                            device.SelectedIndexChanged+=(s,e)=>{suggest();updatePreset();};
                            refreshDevices=()=>{
                                var previous=device.SelectedItem as WizardController;
                                var ids=WizardXrDevices();
                                string ini=ids.Length>1?InitialSettings(ControlSource):"";
                                device.Items.Clear();
                                // Newest saved profile first. An older profile is usually a controller id
                                // that VPX no longer reports, and tuning it leaves the live cabinet unchanged.
                                int selected=ids.Length>0?0:-1;
                                for(int i=0;i<ids.Length;i++){
                                    string label="X-Arcade2TV-XR";
                                    if(ids.Length>1){
                                        string name=Read(ini,"Input","Device."+ids[i]+".Name");
                                        label+="  /  Profile "+(i+1)+(i==0?" (newest, saved ":" (older, saved ")+
                                            File.GetLastWriteTime(XR.SignalFile(ids[i])).ToString("d MMM yyyy",Inv)+")";
                                        if(name.Length>0 && !name.StartsWith("SDLJoy_",StringComparison.OrdinalIgnoreCase))
                                            label+="  /  "+name;
                                    }
                                    device.Items.Add(new WizardController{Id=ids[i],Label=label});
                                    if(previous!=null && previous.Id==ids[i])selected=i;
                                }
                                device.SelectedIndex=selected;
                                suggest();
                                updatePreset();
                            };
                            preset.CheckedChanged+=(s,e)=>updatePreset();
                            refreshDevices();
                        }else{
                            PlaceSetup(f,new Label{ForeColor=Teal},"If your controls already work in VPX, click Next to keep them.",22,95,496,46);
                            PlaceSetup(f,new Label(),"To assign buttons, click Open controls and select your controller. Select a row, click Learn selected input and press a cabinet button. Use Change actions to choose what it does in VPX.",22,140,496,78);
                            PlaceSetup(f,new Label(),"You can also set up a physical plunger and adjust nudging. Save any changes in the controls window before clicking Next.",22,218,496,45);
                        }
                        var controlsButton=PlaceSetup(f,new Button{Name="WizardOpenControls"},"Open controls...",xrSetup && fresh?270:22,xrSetup?155:265,192,34);
                        if(xrSetup)primary=controlsButton;
                        controlsButton.Click+=(s,e)=>Try(()=>{
                            if(FindPlayer())using(var editor=new ControlSetup())editor.ShowDialog(f);
                            if(refreshDevices!=null)refreshDevices();
                            // The first saved profile changes what this page offers: draw it again.
                            if(xrSetup && fresh && WizardXrDevices().Length>0)f.DialogResult=DialogResult.Ignore;
                        });
                        if(xrSetup && fresh){
                            var quick=PlaceSetup(f,new Button{Name="WizardDefaultButtons"},"Use default buttons",22,155,236,34);
                            primary=quick;
                            tips.SetToolTip(quick,"Finds the X-Arcade's main port and saves the standard buttons, the plunger on its usual axis and the nudge sensor. "+
                                "It is the same as Open controls followed by Save all, with a backup. Close VPX first.\n"+
                                "If VPX applied its own Xbox 360 layout to the cabinet, that is removed.");
                            quick.Click+=(s,e)=>Try(()=>{
                                if(!FindPlayer())return;
                                string saved;bool undid;
                                string why=ControlSetup.SaveDefaults(out saved,out undid);
                                if(why!=null){MessageBox.Show(f,why,Brand,MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
                                MessageBox.Show(f,"Saved the default X-Arcade buttons, plunger and nudge sensor."+
                                    (undid?"\n\nVPX's own Xbox 360 layout was on the cabinet and has been removed.":"")+
                                    "\n\nNext applies Ghostie's nudge defaults if the box below is checked.",Brand);
                                f.DialogResult=DialogResult.Ignore;
                            });
                        }
                        break;
                    case 3:
                        tiltChoices=TiltStep(f,tips,generic,out tiltShown);
                        break;
                    case 4:
                        saveChoices=PositionSaveStep(f,tips);
                        break;
                    case 5:
                        PlaceSetup(f,new Label(),"Click Finish to return to DockAlign.",22,95,496,30);
                        PlaceSetup(f,new Label(),"1.  Launch a table as usual and wait until you can see it in VR.",22,141,496,44);
                        PlaceSetup(f,new Label(),"2.  Wake both controllers and place them in their holders.",22,188,496,44);
                        PlaceSetup(f,new Label(),"3.  With both controllers docked, immediately press your alignment button or click the left thumbstick. Keep both controllers in their holders until alignment finishes.",22,235,496,75);
                        PlaceSetup(f,new Label{ForeColor=WizardAccent},"Quest 3 controllers can fall asleep within seconds of docking.",22,319,496,44);
                        PlaceSetup(f,new Label{ForeColor=WizardAccent},"Quest with Virtual Desktop (recommended)",22,365,496,24);
                        PlaceSetup(f,new Label{Name="WizardStageTracking"},"Use a room-scale boundary if space allows. In the headset, open Virtual Desktop > Streaming > Advanced Options and enable Center to play space (Stage tracking). This helps keep the games list aligned when you move.",22,393,496,94);
                        break;
                }
                next.Click+=(s,e)=>Try(()=>{
                    if(step==0){
                        Directory.CreateDirectory(Data);
                        Write(SetupFile,generic?"generic":"xr");
                    }
                    if(step==2 && xrSetup && preset.Checked){
                        var selected=device.SelectedItem as WizardController;
                        ApplyWizardNudge(selected==null?null:selected.Id);
                    }
                    if(step==2 && xrSetup && soft.Checked!=(SoftPlunger && Is109(Root)))
                        using(Guard())ApplySoftPlunger(soft.Checked);
                    if(step==3 && tiltChoices.Length>0){
                        int level=Array.FindIndex(tiltChoices,b=>b.Checked);
                        if(level<0)throw new InvalidOperationException("Choose a tilt level.");
                        if(level!=tiltShown)using(Guard())SaveTilt(TiltLevels[level]);
                    }
                    if(step==4)ApplyPositionSaveStep(saveChoices);
                    if(step==1 && Compatibility(Path.Combine(Root,"VPinballX_BGFX64.exe"),0)==0)
                        throw new IOException("Click Browse to choose a supported VPX BGFX folder.");
                    f.DialogResult=DialogResult.OK;
                });
                f.AcceptButton=next;
                if(step!=1)Style(f,primary);
                var result=f.ShowDialog(this);
                if(result==DialogResult.Ignore)continue;
                if(result==DialogResult.Retry)step--;
                else if(result!=DialogResult.OK || ++step==titles.Length)return;
            }
        }
    }

}

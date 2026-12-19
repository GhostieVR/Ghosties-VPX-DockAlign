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
    static RadioButton[] PositionSaveStep(Form f,ToolTip tips){
        PlaceSetup(f,new Label(),"After you align a table and adjust its position, should DockAlign save those changes automatically?",22,90,496,48);
        var choices=new[]{"Off","Current table only","All tables (cabinet defaults)"};
        var details=new[]{"Review changes and decide whether to keep them yourself.",
            "Save a separate position for each table you adjust.",
            "Update the shared position. Tables with their own saved positions keep them."};
        var examples=new[]{
            "Good for experimenting. Review the adjustment before starting another game.\nTurning auto-save off keeps positions you already saved.",
            "Choose this if one table sits too high or too far away. Align, adjust it and exit without aligning again.\nThe next time you align that table, DockAlign uses its saved position.",
            "Choose this if you moved your chair or cabinet. Adjust one table to update the shared position.\nTables with individual positions keep them. To include one, reset its position in Table profile."};
        var buttons=new RadioButton[3];
        int current=AutoMode();
        for(int i=0;i<3;i++){
            int y=147+67*i;
            buttons[i]=PlaceSetup(f,new RadioButton{Checked=current==i,ForeColor=WizardAccent,
                AccessibleDescription=details[i],Font=new Font(f.Font,FontStyle.Bold)},choices[i],22,y,496,26);
            var detail=PlaceSetup(f,new Label{Cursor=Cursors.Hand},details[i],43,y+27,466,40);
            var button=buttons[i];
            tips.SetToolTip(button,examples[i]);tips.SetToolTip(detail,examples[i]);
            button.AccessibleDescription=details[i]+" "+examples[i];
            detail.Click+=(s,e)=>{button.Checked=true;button.Focus();};
        }
        PlaceSetup(f,new Label{ForeColor=Muted},"Standalone 10.9 saves when you quit the table. Other supported builds save when you exit VPX. This leaves games list height unchanged.",22,361,496,64);
        PlaceSetup(f,new Label{ForeColor=Teal},"Next saves your choice. Change it later under Auto-save position.",22,432,496,44);
        return buttons;
    }
    void ApplyPositionSaveStep(RadioButton[] buttons){
        int selected=Array.FindIndex(buttons,b=>b.Checked);
        if(selected<0)throw new InvalidOperationException("Choose a position saving option.");
        if(selected!=AutoMode())SetMode(selected);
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
            return now.Mode==2 && XArcadeSettle()==want.Settle && now.Strength==want.Strength && now.PlumbAngle==want.PlumbAngle &&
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
    void SetupWizard(){
        int step=0;
        bool generic=GenericMode;
        string[] titles={"Choose your cabinet","How do you start your tables?","Cabinet buttons and plunger","Auto-save table position?","Setup complete"};
        while(true){
            bool xrSetup=step==2 && !generic;
            int height=step==1?524:xrSetup?768:step==3?535:step==4?550:375;
            using(var tips=new ToolTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=24000,ShowAlways=true})
            using(var f=SetupDialog(xrSetup?"Set up your X-Arcade2TV-XR":titles[step],"Setup wizard    /    "+(step+1)+" of "+titles.Length+(step==2 && generic?"    /    Optional":""),height)){
                var back=PlaceSetup(f,new Button{DialogResult=DialogResult.Retry},"Back",22,height-59,100,36);
                back.Enabled=step>0;
                f.CancelButton=PlaceSetup(f,new Button{DialogResult=DialogResult.Cancel},"Close",276,height-59,110,36);
                var next=PlaceSetup(f,new Button(),step==4?"Finish":"Next",398,height-59,120,36);
                Button primary=next;
                RadioButton[] saveChoices=null;
                CheckBox preset=null,soft=null;
                ComboBox device=null;
                Action refreshDevices=null;
                switch(step){
                    case 0:
                        PlaceSetup(f,new Label(),"Choose Arcade2TV-XR for the purple-mode button layout. Choose Generic cabinet to assign your own controller buttons.",22,96,496,60);
                        var mode=PlaceSetup(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},"",22,164,496,32);
                        mode.Items.AddRange(new[]{"Arcade2TV-XR (purple mode)","Generic cabinet (learn inputs)"});
                        mode.SelectedIndex=generic?1:0;
                        mode.SelectedIndexChanged+=(s,e)=>generic=mode.SelectedIndex==1;
                        PlaceSetup(f,new Label{ForeColor=Muted},"Click Next to save your choice. You can change it later in Setup wizard.",22,221,496,54);
                        break;
                    case 1:
                        PlayerStep(f);
                        break;
                    case 2:
                        if(xrSetup){
                            PlaceSetup(f,new Label(),"Open controls to choose your main controller and save its buttons. If your controls already work, keep them and continue below.",22,92,496,56);
                            preset=PlaceSetup(f,new CheckBox{Name="WizardGhostieNudge",ForeColor=WizardAccent},
                                "Apply Ghostie's nudge defaults (recommended for X-Arcade users)",22,215,496,30);
                            var summary=PlaceSetup(f,new Label(),GhostieSummary(),43,253,472,65);
                            const string presetHelp="Next applies the full preset once, including linked VPX settings. Close VPX first.\n"+
                                "It enables simulated tilt at 2.75 degrees. Lower angles make it easier to tilt.\n"+
                                "Standalone 7267 starts at 4 degrees. Your buttons, plunger and table overrides stay as saved.\n\n"+
                                "Already happy with your nudges? Clear this box. To change tilt alone, open\n"+
                                "Controls and nudge, choose Tune nudge and check Set tilt threshold.";
                            tips.SetToolTip(preset,presetHelp);tips.SetToolTip(summary,presetHelp);
                            preset.AccessibleDescription=presetHelp;
                            var deviceLabel=PlaceSetup(f,new Label(),"Main X-Arcade controller",43,328,472,23);
                            device=PlaceSetup(f,new ComboBox{Name="WizardNudgeDevice",DropDownStyle=ComboBoxStyle.DropDownList,
                                AccessibleName="Main X-Arcade controller"},"",43,354,472,31);
                            const string portHelp="Choose the port that handles your cabinet buttons and nudging.\nIf the plunger has its own port, keep that one for the plunger.\nMissing a controller? Open controls, save its buttons and return here.\nWith several saved profiles the newest is selected. Older ones are usually ids VPX no longer uses.";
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
                                note.Text=!preset.Checked?(chosen!=null && WizardNudgeApplied(chosen.Id)==true?
                                        "These defaults are already in use on this controller. Check to apply them again.":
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
                        var controlsButton=PlaceSetup(f,new Button(),"Open controls...",22,xrSetup?155:265,192,34);
                        if(xrSetup)primary=controlsButton;
                        controlsButton.Click+=(s,e)=>Try(()=>{
                            if(FindPlayer())using(var editor=new ControlSetup())editor.ShowDialog(f);
                            if(refreshDevices!=null)refreshDevices();
                        });
                        break;
                    case 3:
                        saveChoices=PositionSaveStep(f,tips);
                        break;
                    case 4:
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
                    if(step==3)ApplyPositionSaveStep(saveChoices);
                    if(step==1 && Compatibility(Path.Combine(Root,"VPinballX_BGFX64.exe"),0)==0)
                        throw new IOException("Click Browse to choose a supported VPX BGFX folder.");
                    f.DialogResult=DialogResult.OK;
                });
                f.AcceptButton=next;
                if(step!=1)Style(f,primary);
                var result=f.ShowDialog(this);
                if(result==DialogResult.Retry)step--;
                else if(result!=DialogResult.OK || ++step==titles.Length)return;
            }
        }
    }

}

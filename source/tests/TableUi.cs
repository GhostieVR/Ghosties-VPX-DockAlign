using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

class TableUi {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static Form home;
    static Type app;
    static Button Button(Form f,string text){return f.Controls.OfType<Button>().Single(b=>b.Text==text);}
    static void Check(bool ok,string what){if(!ok)throw new Exception(what);Console.WriteLine("PASS "+what);}
    static void Snap(Form f,string name){
        Application.DoEvents();
        using(var b=new Bitmap(f.Width,f.Height)){
            f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(name+".png");
        }
    }
    static void Dialog(string button,Action<Form> action){
        Exception error=null;bool seen=false;
        using(var timer=new Timer{Interval=140}){
            timer.Tick+=(s,e)=>{
                var d=Application.OpenForms.Cast<Form>().Last();
                if(d==home)return;
                timer.Stop();seen=true;
                try{action(d);}catch(Exception ex){error=ex;}
                finally{if(d.Visible)d.Close();}
            };
            timer.Start();Button(home,button).PerformClick();
        }
        if(error!=null)throw error;
        if(!seen)throw new Exception("Dialog did not open "+button);
    }
    static void WizardSave(int expected,int choice,bool cancel,bool preset=false,bool generic=false,int tilt=-1,bool other=false,int modeKept=-1){
        Exception error=null;int page=0;
        using(var timer=new Timer{Interval=90}){
            timer.Tick+=(s,e)=>{
                var d=Application.OpenForms.Cast<Form>().Last();
                if(d==home)return;
                timer.Stop();
                try{
                    page++;
                    if(page==1)d.Controls.OfType<ComboBox>().Single().SelectedIndex=generic?1:0;
                    if(page==3){
                        var box=d.Controls["WizardGhostieNudge"] as CheckBox;
                        var saved=generic?null:(ComboBox)d.Controls["WizardNudgeDevice"];
                        Check(generic?box==null:box!=null && box.Checked==(saved.Items.Count>0) && (saved.Items.Count==0 || saved.SelectedIndex==0),
                            "XR only; preset starts checked on the newest saved controller, clear with none saved");
                        if(!generic)Check(box.AccessibleDescription.Contains("3.40 degrees") && box.AccessibleDescription.Contains("tilt alone"),"preset help");
                        if(!generic){
                            // One click for a cabinet with no saved profile. Once one exists the page says so and offers the editor alone.
                            bool none=saved.Items.Count==0;
                            var quick=d.Controls["WizardDefaultButtons"] as Button;
                            var open=d.Controls["WizardOpenControls"] as Button;
                            var intro=d.Controls["WizardButtonsIntro"] as Label;
                            Check((quick!=null)==none && open!=null && (none?quick.Right<open.Left && intro.Text.Contains("Use default buttons"):open.Left==22 && intro.Text.StartsWith("Your X-Arcade buttons are saved")) &&
                                TextRenderer.MeasureText(intro.Text,intro.Font,new Size(intro.Width,0),TextFormatFlags.WordBreak).Height<=intro.Height && intro.Bottom<=open.Top,
                                "buttons step offers one-click defaults only with no saved profile");
                            if(none)Snap(d,"wizard-default-buttons");
                        }
                        if(!generic && !preset){
                            var list=(ComboBox)d.Controls["WizardNudgeDevice"];
                            if(list.Items.Count==0){
                                box.Checked=true;
                                Check(list.SelectedIndex==-1 && !Button(d,"Next").Enabled,"preset needs a saved controller");
                            }
                            if(list.Items.Count>1){
                                Check(list.Items.Cast<object>().Select(x=>x.ToString()).Distinct().Count()==list.Items.Count &&
                                    list.Items.Cast<object>().All(x=>x.ToString().StartsWith("X-Arcade2TV-XR") && !x.ToString().Contains("SDLJoy_")),"distinct readable controller names");
                                Check(list.Items[0].ToString().Contains("newest") && list.Items[1].ToString().Contains("older") && Button(d,"Next").Enabled,
                                    "newest profile listed first and preselected");
                                list.SelectedIndex=1;
                                Check(!box.Checked && Button(d,"Next").Enabled,"controller already on the preset starts clear");
                                Check(box.Text=="Ghostie's nudge defaults are already applied" && d.Controls.OfType<Label>().Any(l=>l.Text.StartsWith("Nothing to do here.")),"applied preset says so");
                                box.Checked=true;
                                Check(box.Text=="Apply Ghostie's nudge defaults again","applied preset can be applied again");
                                box.Checked=false;
                                Snap(d,"wizard-ghostie-applied");
                            }
                            box.Checked=false;
                        }
                        if(preset){
                            Check(box.Checked,"preset preselected for a controller on other tuning");
                            var device=(ComboBox)d.Controls["WizardNudgeDevice"];
                            Check(device.Enabled && device.SelectedIndex==0,"single saved XR device selected");
                            Check(device.Text=="X-Arcade2TV-XR","friendly controller name");
                            Snap(d,"wizard-ghostie");
                        }
                    }
                    if(page==4){
                        var levels=d.Controls.OfType<RadioButton>().Where(r=>r.Name.StartsWith("WizardTilt")).OrderBy(r=>r.Name).ToArray();
                        var advice=d.Controls["WizardTiltAdvice"] as Label;
                        if(other){
                            var none=d.Controls["WizardTiltUnavailable"] as Label;
                            Check(levels.Length==0 && advice==null && none!=null && none.Text.Contains("10.9") &&
                                d.Controls.OfType<Label>().All(l=>l.GetPreferredSize(new Size(l.Width,0)).Height<=l.Height),
                                "tilt levels are withheld outside VPX 10.9");
                            Snap(d,"wizard-tilt-other");
                        }else{
                        Check((levels.Length==3 || levels.Length==4) && levels.Count(r=>r.Checked)==1 && levels[0].Text.Contains("2.85") &&
                            levels[1].Text.Contains("3.40") && levels[2].Text.Contains("4.00") && levels[2].Text.Contains("VPX default"),
                            "tilt page offers tight, medium and loose with one selected");
                        Check(d.Controls.OfType<Label>().All(l=>l.GetPreferredSize(new Size(l.Width,0)).Height<=l.Height) &&
                            advice.Bottom<Button(d,"Next").Top,"tilt page text fits");
                        if(preset){
                            Check(levels[1].Checked && levels[1].Text.Contains("recommended") && !levels[0].Text.Contains("recommended") && advice.Text.Contains("Medium is the recommended"),
                                "medium is selected and recommended after the X-Arcade preset");
                            Snap(d,"wizard-tilt");
                        }
                        if(generic)Check(!levels[1].Text.Contains("recommended") && advice.Text.Contains("start with Loose"),
                            "generic cabinets are pointed at the loose default");
                        if(tilt>=0)levels[tilt].Checked=true;
                        }
                    }
                    if(page==5){
                        var options=d.Controls.OfType<RadioButton>().ToArray();
                        Check(options.Length==4 && options[expected].Checked,"wizard remembers position scope");
                        options[choice].Checked=true;
                        Check(options.All(o=>o.AccessibleDescription.Length>100),"position choice guidance");
                        // Measure the way the app draws. A label drops a line that does not fit whole.
                        Check(d.Controls.OfType<Label>().Where(l=>l.Text.Length>0).All(l=>TextRenderer.MeasureText(l.Text,l.Font,new Size(l.Width,0),TextFormatFlags.WordBreak).Height<=l.Height),"position page text fits");
                        if(choice==2)Snap(d,"wizard-position");
                    }
                    if(page==6){
                        var hint=d.Controls["WizardStageTracking"] as Label;
                        Check(hint!=null && hint.Text.Contains("room-scale") && hint.Text.Contains("Center to play space (Stage tracking)") &&
                            hint.Bottom<=Button(d,"Finish").Top && hint.GetPreferredSize(new Size(hint.Width,0)).Height<=hint.Height,
                            "room-scale guidance fits above Finish");
                        if(preset)Snap(d,"wizard-stage");
                    }
                    var next=Button(d,page==6?"Finish":page==5 && cancel?"Close":"Next");
                    next.PerformClick();
                    timer.Start();
                }catch(Exception ex){error=ex;d.Close();}
            };
            timer.Start();Button(home,"Setup wizard...").PerformClick();timer.Stop();
        }
        if(error!=null)throw error;
        int actual=cancel?(modeKept<0?expected:modeKept):choice;
        string file="settings/auto-save.txt";
        Check(page==(cancel?5:6) && ((ComboBox)app.GetField("autoSave",Private).GetValue(home)).SelectedIndex==actual &&
            (actual==0?!File.Exists(file):File.ReadAllText(file).EndsWith(" table")== (actual==1)),"wizard navigation, saved scope and home sync");
    }
    static void Select(string path){app.GetMethod("SelectTable",Private).Invoke(home,new object[]{path});}
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        app=Assembly.LoadFrom("DockAlign.exe").GetType("DockAlign");
        if(Directory.Exists("settings"))throw new Exception("Requires a fresh disposable app directory.");
        Directory.CreateDirectory("settings");
        File.WriteAllText("settings/cabinet.txt","0.65 0 -0.25 0.088");
        File.WriteAllText("settings/input-filters.txt","30 80 0 100 0 180");
        string[] players=Environment.GetCommandLineArgs().Skip(1).ToArray();
        if(players.Length==2){
            File.WriteAllText("settings/launch-folder.txt",players[0]);
            File.WriteAllLines("settings/players.txt",players);
        }
        string a=Path.GetFullPath("Corvette (Midway 1994).vpx"),b=Path.GetFullPath("Twilight Zone (Bally 1993).vpx");
        foreach(string path in new[]{a,b}){
            File.WriteAllText(path,"");
            var key=app.GetMethod("TableKey",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{path});
            File.WriteAllText("settings/"+key+".recent",path);
        }
        using(home=(Form)Activator.CreateInstance(app,Private,null,new object[]{null},null)){
            home.StartPosition=FormStartPosition.Manual;home.Location=new Point(-18000,-18000);home.ShowInTaskbar=false;home.Show();
            {
                var toggle=(Button)home.Controls["LaunchToggle"];
                var play=Button(home,"Save and play in VR");var wheel=Button(home,"VR wheel...");
                var message=(Label)app.GetField("status",Private).GetValue(home);
                int closed=home.ClientSize.Height,closedTop=message.Top;
                Snap(home,"main-closed");
                Check(!play.Visible && !Button(home,"Choose table").Visible && wheel.Visible && wheel.Top<toggle.Top && message.Top<toggle.Bottom+20,
                    "launch area starts closed, VR wheel stays above it, status sits under the heading");
                toggle.PerformClick();
                Check(play.Visible && Button(home,"Choose table").Visible && message.Top>play.Bottom && home.ClientSize.Height>=closed,"launch area opens");
                toggle.PerformClick();
                Check(!play.Visible && message.Top==closedTop && home.ClientSize.Height==closed,"launch area closes again to the same layout");
                toggle.PerformClick();
            }
            if(players.Length==2){
                var picker=(ComboBox)home.Controls["PlayerPicker"];
                Check(Button(home,"Launch VPX").Enabled && Button(home,"Launch VPX").BackColor!=Button(home,"Add VPX...").BackColor,"accented native launch without a table");
                var flags=BindingFlags.Static|BindingFlags.NonPublic;
                foreach(string folder in players.Reverse()){
                    picker.SelectedIndex=picker.Items.IndexOf(app.GetMethod("PlayerLabel",flags).Invoke(null,new object[]{folder}));
                    Check(File.ReadAllText("settings/launch-folder.txt")==folder && File.ReadAllLines("settings/players.txt").Contains(players[0]) &&
                        File.ReadAllLines("settings/players.txt").Contains(players[1]),"switch and retain both installations");
                    var start=(System.Diagnostics.ProcessStartInfo)app.GetMethod("NativeStart",flags).Invoke(null,new object[]{folder});
                    Check(start.FileName==Path.Combine(folder,"VPinballX_BGFX64.exe") && start.WorkingDirectory==folder && start.Arguments=="","native startup with normal settings");
                    Check(((string)app.GetProperty("Normal",flags).GetValue(null,null)).Contains(folder==players[0]?"10.9":"10.8"),"selected settings family");
                }
            }
            if(players.Length==2){
                // A fresh install opens on Automatic. Closing saves nothing, and a chosen Off is remembered.
                WizardSave(3,2,true,modeKept:0);
                WizardSave(3,0,false);
                Check(!File.Exists("settings/auto-save.txt") && File.Exists("settings/auto-save-chosen.txt"),"Off chosen in the wizard is recorded");
                WizardSave(0,1,false);
                string stamp=File.ReadAllText("settings/auto-save.txt");
                WizardSave(1,1,false);
                Check(File.ReadAllText("settings/auto-save.txt")==stamp,"unchanged scope preserves activation time");
                WizardSave(1,2,false);
                WizardSave(2,0,false);
                // Automatic from Off waits for its first adjustment. From a saving mode the cabinet is already set.
                WizardSave(0,3,false);
                Check(File.ReadAllText("settings/auto-save.txt").EndsWith(" auto") && !File.Exists("settings/auto-calibrated.txt"),"Automatic from Off is not calibrated yet");
                WizardSave(3,1,false);
                WizardSave(1,3,false);
                Check(File.Exists("settings/auto-calibrated.txt"),"Automatic after a saving mode keeps the cabinet as calibrated");
                var again=Button(home,"Recalibrate...");
                Check(again.Visible,"Recalibrate shows once Automatic is calibrated");
                Dialog("Recalibrate...",d=>Button(d,"Recalibrate").PerformClick());
                Check(!File.Exists("settings/auto-calibrated.txt") && !again.Visible,"Recalibrate forgets the first adjustment and hides");
                WizardSave(3,0,false);
            }
            var wheelName=app.GetMethod("WheelActionName",BindingFlags.Static|BindingFlags.NonPublic);
            Check((string)wheelName.Invoke(null,new object[]{"VRUp"})=="Height +" &&
                (string)wheelName.Invoke(null,new object[]{"VRDown"})=="Height -","exported height labels");
            var shouldReturn=app.GetMethod("ShouldReturnToFrontend",BindingFlags.Static|BindingFlags.NonPublic);
            Check((bool)shouldReturn.Invoke(null,new object[]{true,0,true,true,false}),"clean standalone VR quit returns");
            foreach(var args in new[]{new object[]{false,0,true,true,false},new object[]{true,1,true,true,false},
                new object[]{true,0,false,true,false},new object[]{true,0,true,false,false},new object[]{true,0,true,true,true}})
                Check(!(bool)shouldReturn.Invoke(null,args),"unsupported host, crash, probe, opt-out or CLI cannot reopen");
            var blocker=app.GetMethod("ReturnBlocker",BindingFlags.Static|BindingFlags.NonPublic);
            Check(blocker.Invoke(null,null)==null,"no capture permits return");
            File.WriteAllText("settings/height-lock.txt","incomplete");
            Check(blocker.Invoke(null,null)!=null,"unreadable capture blocks return");
            File.Delete("settings/height-lock.txt");
            using(File.Open("settings/alignment-write.lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None))
                Check(blocker.Invoke(null,null)!=null,"active save blocks return");
            Dialog("VR wheel...",d=>{
                var cm=d.Controls.OfType<NumericUpDown>().Single(x=>x.Name!="WheelSize");
                var size=(NumericUpDown)d.Controls["WheelSize"];
                var enabled=(CheckBox)d.Controls["WheelOnePress"];
                var cabinet=(CheckBox)d.Controls["WheelCabinet"];
                var ret=(CheckBox)d.Controls["WheelReturnToFrontend"];
                Check(enabled.Checked && cm.Value==40 && size.Value==160 && cabinet.Checked && cabinet.Enabled && ret.Checked,"wheel starts at 40 cm and 160 percent with cabinet and return on");
                Snap(d,"wheel");cm.Value=42;size.Value=117;cabinet.Checked=false;ret.Checked=false;Button(d,"Save").PerformClick();
            });
            Check(File.ReadAllText("settings/wheel-lift.txt")=="42 117","wheel height and size saved");
            Check(File.ReadAllText("settings/wheel-cabinet.txt")=="0","wheel cabinet opt-out saved");
            Check(File.ReadAllText("settings/wheel-return.txt")=="0","wheel frontend return opt-out saved");
            Dialog("VR wheel...",d=>{
                var cabinet=(CheckBox)d.Controls["WheelCabinet"];
                var ret=(CheckBox)d.Controls["WheelReturnToFrontend"];
                Check(!cabinet.Checked && !ret.Checked,"wheel cabinet and return opt-out restored");
                cabinet.Checked=true;ret.Checked=true;Button(d,"Save").PerformClick();
            });
            Check(File.ReadAllText("settings/wheel-cabinet.txt")=="1","wheel cabinet re-enabled");
            Check(File.ReadAllText("settings/wheel-return.txt")=="1","wheel frontend return re-enabled");
            Check(File.ReadAllText("settings/wheel-labels.txt").Contains("start=Actions") && !File.ReadAllText("settings/wheel-labels.txt").Contains("Coin 1"),"wheel labels exported without Coin 1");
            Dialog("VR wheel...",d=>{
                var enabled=(CheckBox)d.Controls["WheelOnePress"];
                var cabinet=(CheckBox)d.Controls["WheelCabinet"];
                Check(d.Controls.OfType<NumericUpDown>().Single(x=>x.Name!="WheelSize").Value==42 && ((NumericUpDown)d.Controls["WheelSize"]).Value==117 && cabinet.Checked,"wheel lift and cabinet restored");
                enabled.Checked=false;
                Check(cabinet.Enabled && cabinet.Checked,"X-Arcade visibility is independent of one-press wheel sync");
                Button(d,"Save").PerformClick();
            });
            Check(File.ReadAllText("settings/wheel-lift.txt")=="native","native wheel option");
            Check(File.ReadAllText("settings/wheel-cabinet.txt")=="1","native wheel keeps X-Arcade enabled");
            File.WriteAllText("settings/cabinet-mode.txt","generic");
            File.WriteAllText("settings/wheel-cabinet.txt","1 0.01 0.02 0.03 4");
            Dialog("VR wheel...",d=>{
                ((CheckBox)d.Controls["WheelOnePress"]).Checked=true;
                var cabinet=(CheckBox)d.Controls["WheelCabinet"];
                Check(!cabinet.Enabled && !cabinet.Checked,"generic mode cannot enable the XR model");
                Button(d,"Save").PerformClick();
            });
            Check(File.ReadAllText("settings/wheel-cabinet.txt")=="1 0.01 0.02 0.03 4","generic wheel edits preserve XR visibility and trim");
            File.Delete("settings/cabinet-mode.txt");
            Select(a);Button(home,"Add favorite").PerformClick();
            var mode=(ComboBox)app.GetField("autoSave",Private).GetValue(home);
            var caption=home.Controls.OfType<Label>().Single(l=>l.Text=="Auto-save position");
            Check(mode.AccessibleName=="Auto-save position" &&
                mode.Items.Cast<string>().SequenceEqual(new[]{"Off","Current table only","Cabinet defaults","Automatic"}),"position auto-save label and choices");
            Check(caption.AccessibleDescription==mode.AccessibleDescription &&
                mode.Items.Cast<string>().All(choice=>caption.AccessibleDescription.Contains(choice)) &&
                caption.AccessibleDescription.Contains("quit the table") && caption.AccessibleDescription.Contains("exit VPX"),
                "position save help covers each mode and both save times");
            Check(!Button(home,"Reset all table positions...").Enabled,"reset is disabled when all tables inherit");
            mode.SelectedIndex=1;
            typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",Private).Invoke(mode,new object[]{EventArgs.Empty});
            Check(File.ReadAllText("settings/auto-save.txt").EndsWith(" table"),"exit mode persisted");
            Dialog("Table profile...",d=>{
                for(int i=0;i<3;i++){
                    d.Controls.OfType<Button>().Single(btn=>btn.AccessibleName==new[]{"Position","Plunger","Nudge"}[i]).PerformClick();
                    var panel=d.Controls.OfType<Panel>().Single(p=>p.Visible && p.Controls.OfType<CheckBox>().Any());
                    var box=panel.Controls.OfType<CheckBox>().Single();
                    Check(!box.Checked,"starts inherited "+i);
                    box.Checked=true;
                    var fields=panel.Controls.OfType<NumericUpDown>().ToArray();
                    fields[i==0?2:0].Value=new decimal[]{-12.7m,75,85}[i];
                    if(i==2)fields[2].Value=60;
                    Snap(d,"profile"+i);
                }
                Button(d,"Save profile").PerformClick();
            });
            Check(Directory.GetFiles("settings","*.position").Length==1 && Directory.GetFiles("settings","*.pull").Length==1 &&
                Directory.GetFiles("settings","*.nudge").Length==1,"all groups saved");
            Snap(home,"alignment");
            Select(b);
            Dialog("Recent and favorites...",d=>{
                var tabs=d.Controls.OfType<ComboBox>().Single();
                Check(d.Controls.OfType<ListBox>().Single().Items.Count==2,"recent list");
                tabs.SelectedIndex=1;
                Check(d.Controls.OfType<ListBox>().Single().Items.Count==1,"favorite list");
                Button(d,"Random favorite").PerformClick();
            });
            Check((string)app.GetField("selected",Private).GetValue(home)==a,"random favorite selects without launch");
            Dialog("Table profile...",d=>{Button(d,"Use all cabinet defaults").PerformClick();Button(d,"Cancel").PerformClick();});
            Check(Directory.GetFiles("settings","*.position").Length==1,"cancel discards draft reset");
            Dialog("Table profile...",d=>{d.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Button>()).Single(btn=>btn.Text=="Reset to global alignment").PerformClick();Button(d,"Save profile").PerformClick();});
            Check(Directory.GetFiles("settings","*.position").Length==0 && Directory.GetFiles("settings","*.pull").Length==1,"position reset preserves tuning");
            var keyMethod=app.GetMethod("TableKey",BindingFlags.Static|BindingFlags.NonPublic);
            var seeded=new[]{a,b,Path.GetFullPath("Unavailable.vpx")}.Select((path,i)=>new{
                File=Path.Combine("settings",keyMethod.Invoke(null,new object[]{path})+".position"),
                Value="0.65 0.0 -0.2"+i+" 0.088"
            }).OrderBy(item=>item.File,StringComparer.OrdinalIgnoreCase).ToArray();
            foreach(var item in seeded)File.WriteAllText(item.File,item.Value);
            File.WriteAllText("settings/table-example.position","unrelated");
            File.WriteAllText("settings/height-lock.txt","pending");
            mode.SelectedIndex=2;
            typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",Private).Invoke(mode,new object[]{EventArgs.Empty});
            string autoSave=File.ReadAllText("settings/auto-save.txt");
            Dialog("Reset all table positions...",d=>{
                Check(d.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Label>()).Any(l=>l.Text=="3 saved table positions"),
                    "confirmation counts all saved positions");
                Check(d.Controls.OfType<Label>().Any(l=>l.Text.Contains("Table away "+(-25m).ToString("+0.0;-0.0;0.0")+" cm")),
                    "confirmation shows the saved cabinet position");
                Snap(d,"position-reset");
                Button(d,"Cancel").PerformClick();
            });
            Check(seeded.All(item=>File.ReadAllText(item.File)==item.Value) && File.Exists("settings/height-lock.txt")
                && !Directory.Exists("settings/position-backups"),"cancel keeps positions and pending adjustment");
            var archive=app.GetMethod("ArchiveTablePositions",BindingFlags.Static|BindingFlags.NonPublic);
            var savedCabinetPosition=new decimal[]{65,0,-25,-8.8m};
            var files=seeded.Select(item=>Path.GetFullPath(item.File)).ToArray();
            try{
                archive.Invoke(null,new object[]{files,new decimal[]{65,0,-20,-8.8m}});
                throw new Exception("Reset should fail when the cabinet position changed during confirmation.");
            }catch(TargetInvocationException ex){Check(ex.InnerException.Message.Contains("cabinet defaults changed"),"stale cabinet preview blocks the reset");}
            using(File.Open(seeded.Last().File,FileMode.Open,FileAccess.Read,FileShare.Read)){
                try{
                    archive.Invoke(null,new object[]{files,savedCabinetPosition});
                    throw new Exception("Reset should fail while a position file is locked.");
                }catch(TargetInvocationException ex){Check(ex.InnerException is IOException,"locked position aborts the reset");}
            }
            Check(seeded.All(item=>File.ReadAllText(item.File)==item.Value) && File.Exists("settings/height-lock.txt"),
                "failed reset restores positions already moved");
            Dialog("Reset all table positions...",d=>Button(d,"Reset positions").PerformClick());
            var backup=Directory.GetDirectories("settings/position-backups").Single(dir=>Directory.GetFiles(dir).Any());
            Check(seeded.All(item=>!File.Exists(item.File) && File.ReadAllText(Path.Combine(backup,Path.GetFileName(item.File)))==item.Value),
                "reset archives every saved position, including unavailable tables");
            Check(!File.Exists("settings/height-lock.txt") && File.ReadAllText("settings/auto-save.txt")==autoSave &&
                File.ReadAllText("settings/table-example.position")=="unrelated" && Directory.GetFiles("settings","*.pull").Length==1 &&
                Directory.GetFiles("settings","*.nudge").Length==1 && !Button(home,"Reset all table positions...").Enabled,
                "bulk reset clears pending adjustments and preserves other settings");
            Dialog("Table profile...",d=>{Button(d,"Use all cabinet defaults").PerformClick();Button(d,"Save profile").PerformClick();});
            Check(Directory.GetFiles("settings","*.pull").Length==0 && Directory.GetFiles("settings","*.nudge").Length==0,"reset all groups");
            Button(home,"Remove favorite").PerformClick();
            Check(!Directory.GetFiles("settings","*.favorite").Any(),"remove favorite");
            Check(File.ReadAllText("settings/cabinet.txt")=="0.65 0 -0.25 0.088" &&
                File.ReadAllText("settings/input-filters.txt")=="30 80 0 100 0 180","cabinet files unchanged");
            if(players.Length==2){
                var flags=BindingFlags.Static|BindingFlags.NonPublic;
                Check(!(bool)app.GetMethod("OwnsNormal",flags).Invoke(null,null),"isolated wizard profile");
                string input=(string)app.GetProperty("InputData",flags).GetValue(null,null);
                Directory.CreateDirectory(input);
                string id="SDLJoy_0300fa675e0400008e0200003e037801_1";
                File.WriteAllText(Path.Combine(input,"arcade2tv-xr-purple-v1-"+id+".inputs"),"");
                string ini=Path.Combine(input,"VPinballX.ini");
                File.WriteAllText(ini,"[Input]\nMapping.Credit1 = Key;34\nMapping.Plunger0.Position = existing\n");
                int current=mode.SelectedIndex;
                WizardSave(current,current,false,true);
                string saved=File.ReadAllText(ini);
                Check(saved.Contains("PlumbThresholdAngle = 3.4") && saved.Contains("SimulatedPlumb = 1"),"wizard sets simulated tilt at 3.40 degrees");
                Check(saved.Contains("Mapping.Nudge0.Type = 2") && saved.Contains("Mapping.Nudge0.Strength = 0.8") && saved.Contains("Mapping.Nudge0.CabWeight = 113") &&
                      File.ReadAllText("settings/x-arcade-nudge.txt").Trim()=="50","wizard preset selects X-Arcade Sensor at 80% strength and 50% settle");
                Check(saved.Contains(id+";512;A;0.180000") && saved.Contains("Key;34") && saved.Contains("existing") &&
                      File.ReadAllText("settings/input-filters.txt").Trim()=="60 80 0 100 60 200","wizard preset preserves buttons and plunger");
                File.WriteAllText(Path.Combine(input,"arcade2tv-xr-purple-v1-"+id.Replace("_1","_2")+".inputs"),"");
                WizardSave(current,current,false);
                Check(File.ReadAllText(ini)==saved,"unchecked preset leaves existing tuning alone");
                // The preset sets Medium, so pick another level: the page saves only a change.
                WizardSave(current,current,false,false,false,0);
                string medium=File.ReadAllText(ini); // Named for the level it used to hold. It is the Tight file now.
                Check(medium.Contains("PlumbThresholdAngle = 2.85") && medium.Contains("SimulatedPlumb = 1") &&
                    medium.Replace("PlumbThresholdAngle = 2.85","PlumbThresholdAngle = 3.4")==saved &&
                    Directory.GetFiles("settings","before-tilt-private-*.ini").Length==1,"tilt page saves the angle alone, with a backup");
                WizardSave(current,current,false);
                Check(File.ReadAllText(ini)==medium,"a chosen tilt level stays and does not bring the preset back");
                WizardSave(current,current,false,false,true);
                Check(File.ReadAllText(ini)==medium,"generic pass keeps the saved tilt");
                var versions=(ComboBox)home.Controls["PlayerPicker"];
                Func<string,int> pick=folder=>versions.Items.IndexOf(app.GetMethod("PlayerLabel",flags).Invoke(null,new object[]{folder}));
                versions.SelectedIndex=pick(players[1]);
                string oldInput=(string)app.GetProperty("InputData",flags).GetValue(null,null);
                Check(Path.GetFullPath(oldInput)!=Path.GetFullPath(input),"10.8 keeps its own input profile");
                string oldIni=Path.Combine(oldInput,"VPinballX.ini");
                File.WriteAllText(Path.Combine(oldInput,"arcade2tv-xr-purple-v1-"+id+".inputs"),"");
                File.WriteAllText(oldIni,"[Input]\nMapping.Credit1 = Key;34\n");
                WizardSave(current,current,false,true,false,-1,true);
                string old=File.ReadAllText(oldIni);
                Check(old.Contains("Mapping.Nudge0.Type = 2") && old.Contains(id+";512;A;0.180000") && !old.Contains("PlumbThresholdAngle"),
                    "on 10.8 the preset applies the nudge tuning and leaves tilt alone");
                versions.SelectedIndex=pick(players[0]);
                Check(File.ReadAllText(ini)==medium,"the 10.8 pass leaves the 10.9 tilt alone");
            }
        }
    }
}

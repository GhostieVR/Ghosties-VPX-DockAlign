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
                Check(enabled.Checked && cm.Value==36 && size.Value==140 && cabinet.Checked && cabinet.Enabled && ret.Checked,"wheel starts at 36 cm and 140 percent with cabinet and return on");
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
                mode.Items.Cast<string>().SequenceEqual(new[]{"Off","Current table only","Cabinet defaults"}),"position auto-save label and choices");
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
        }
    }
}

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
            Dialog("VR wheel...",d=>{
                var cm=d.Controls.OfType<NumericUpDown>().Single(x=>x.Name!="WheelSize");
                var size=(NumericUpDown)d.Controls["WheelSize"];
                var enabled=d.Controls.OfType<CheckBox>().Single();
                Check(enabled.Checked && cm.Value==36 && size.Value==140,"wheel starts at 36 cm and 140 percent");
                Snap(d,"wheel");cm.Value=42;size.Value=117;Button(d,"Save").PerformClick();
            });
            Check(File.ReadAllText("settings/wheel-lift.txt")=="42 117","wheel height and size saved");
            Dialog("VR wheel...",d=>{
                Check(d.Controls.OfType<NumericUpDown>().Single(x=>x.Name!="WheelSize").Value==42 && ((NumericUpDown)d.Controls["WheelSize"]).Value==117,"wheel lift restored");
                d.Controls.OfType<CheckBox>().Single().Checked=false;
                Button(d,"Save").PerformClick();
            });
            Check(File.ReadAllText("settings/wheel-lift.txt")=="native","native wheel option");
            Select(a);Button(home,"Add favorite").PerformClick();
            var mode=(ComboBox)app.GetField("autoSave",Private).GetValue(home);
            Check(mode.AccessibleName=="Auto-save position on VPX exit" &&
                home.Controls.OfType<Label>().Any(l=>l.Text==mode.AccessibleName) &&
                mode.Items.Cast<string>().SequenceEqual(new[]{"Off","Current table only","All tables"}),"position auto-save label and choices");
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
            Dialog("Table profile...",d=>{Button(d,"Use all cabinet defaults").PerformClick();Button(d,"Save profile").PerformClick();});
            Check(Directory.GetFiles("settings","*.pull").Length==0 && Directory.GetFiles("settings","*.nudge").Length==0,"reset all groups");
            Button(home,"Remove favorite").PerformClick();
            Check(!Directory.GetFiles("settings","*.favorite").Any(),"remove favorite");
            Check(File.ReadAllText("settings/cabinet.txt")=="0.65 0 -0.25 0.088" &&
                File.ReadAllText("settings/input-filters.txt")=="30 80 0 100 0 180","cabinet files unchanged");
        }
    }
}

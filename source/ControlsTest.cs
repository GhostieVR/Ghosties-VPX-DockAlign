using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ControlsTest {
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    static Type app;
    static Color PressedRow {get{return (Color)app.GetField("PressedRow",Static).GetValue(null);}}
    static Form setup;
    static T Field<T>(string name) { return (T)setup.GetType().GetField(name, Private).GetValue(setup); }
    static void Call(string name) { setup.GetType().GetMethod(name, Private).Invoke(setup, null); }
    static void Check(bool ok, string why) {
        if (!ok)
            throw new Exception(why);
    }
    static string Read(string text, string key) {
        return (string)app.GetMethod("Read", Static).Invoke(null, new object[] { text, "Input", key });
    }
    [DllImport("SDL364.dll")]
    static extern uint SDL_AttachVirtualJoystick(IntPtr desc);
    [DllImport("SDL364.dll")]
    static extern IntPtr SDL_OpenJoystick(uint id);
    [DllImport("SDL364.dll")]
    static extern byte SDL_SetJoystickVirtualAxis(IntPtr h, int i, short value);
    [DllImport("SDL364.dll")]
    static extern byte SDL_SetJoystickVirtualButton(IntPtr h, int i, byte value);
    [DllImport("SDL364.dll")]
    static extern byte SDL_SetJoystickVirtualHat(IntPtr h, int i, byte value);
    [DllImport("SDL364.dll")]
    static extern void SDL_CloseJoystick(IntPtr h);
    [DllImport("SDL364.dll")]
    static extern byte SDL_DetachVirtualJoystick(uint id);
    static uint Attach(int axes) {
        byte[] bytes = new byte[136];
        bytes[0] = 136;
        bytes[12] = (byte)axes;
        bytes[14] = 11;
        bytes[18] = 1;
        IntPtr desc = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, desc, bytes.Length);
        uint id = SDL_AttachVirtualJoystick(desc);
        Marshal.FreeHGlobal(desc);
        Check(id != 0, "attach virtual device");
        return id;
    }
    static void Render(Form f, string file) {
        f.ShowInTaskbar = false;
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new Point(-20000, -20000);
        f.Opacity = 0;
        f.Show();
        Application.DoEvents();
        using (var b = new Bitmap(f.Width, f.Height)) {
            f.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
            b.Save(file);
        }
    }
    static void CheckBanner(Form form) {
        var banner = form.Controls.OfType<Panel>().Single(p => p.Controls.OfType<Label>().Count() == 2);
        var labels = banner.Controls.OfType<Label>().OrderBy(label => label.Top).ToArray();
        Check(labels[0].Bottom < labels[1].Top, "banner title and subtitle overlap");
        foreach (var label in labels) {
            Check(banner.ClientRectangle.Contains(label.Bounds), "banner text falls outside the header");
            int preferredHeight = label.GetPreferredSize(Size.Empty).Height;
            Check(preferredHeight <= label.Height, String.Format("banner row '{0}' is {1}px with {2}px needed",
                label.Text, label.Height, preferredHeight));
        }
    }
    static void PreviewDialog(Form owner,string method,string file) {
        using(var timer=new System.Windows.Forms.Timer{Interval=120}){
            timer.Tick+=(sender,tick)=>{
                var dialog=owner.OwnedForms.FirstOrDefault(f=>f.Visible);
                if(dialog==null)return;
                timer.Stop();
                try{
                    using(var image=new Bitmap(dialog.Width,dialog.Height)){
                        dialog.DrawToBitmap(image,new Rectangle(0,0,image.Width,image.Height));
                        image.Save(file);
                    }
                    if(method=="Automatic")
                        foreach(Label label in dialog.Controls.OfType<Label>())Console.WriteLine(label.Text);
                }finally{dialog.Close();}
            };
            timer.Start();
            app.GetMethod(method,Private).Invoke(owner,null);
        }
    }
    static void TestCapture(string dir,string table){
        string data=Path.Combine(dir,"settings");
        Check(!Directory.Exists(data),"isolated capture folder required");
        Directory.CreateDirectory(data);
        string profile=Path.Combine(data,"cabinet.txt"),marker=Path.Combine(data,"height-lock.txt");
        string ini=Path.Combine(data,"VPinballX.ini"),flag=Path.Combine(data,"auto-save.txt");
        decimal width=(decimal)app.GetMethod("TableWidth",Static).Invoke(null,new object[]{table});
        Check(width>10 && width<250,"read real VPX bounds");
        string original="0.65 0.005 -0.25 0.03\r\n";
        File.WriteAllText(profile,original);
        long token=DateTime.UtcNow.AddMinutes(-1).ToFileTimeUtc();
        Action mark=()=>File.WriteAllText(marker,"v2 "+token+" 2147483647 private 0.03 10.5 1.25 12.5 0.65 0.005 -0.25\n"+table+"\n");
        decimal y=12.5m+5m*65m/width;
        Action<decimal,decimal,decimal> pose=(x,dy,z)=>File.WriteAllText(ini,String.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[PlayerVR]\r\nOrientation = 10.50001\r\nTableX = {0}\r\nTableY = {1}\r\nTableZ = {2}\r\n",x,y+dy,z));
        Func<int> finish=()=>{
            using(var p=System.Diagnostics.Process.Start(app.Assembly.Location,"--finish-alignment "+token)){
                Check(p.WaitForExit(8000),"silent helper timed out");return p.ExitCode;
            }
        };
        Func<bool> canReturn=()=>app.GetMethod("ReturnBlocker",Static).Invoke(null,null)==null;
        mark();pose(1.25m,0,0);
        Check(canReturn(),"unchanged capture permits frontend return");
        using(var home=(Form)Activator.CreateInstance(app,Private,null,new object[]{null},null)){
            Action review=()=>app.GetMethod("ReviewPosition",Private).Invoke(home,null);
            var keep=(Button)app.GetField("keepPosition",Private).GetValue(home);
            var fields=(NumericUpDown[])app.GetField("measures",Private).GetValue(home);
            var auto=(ComboBox)app.GetField("autoSave",Private).GetValue(home);
            Render(home,Path.Combine(dir,"home.png"));
            Check(auto.SelectedIndex==0 && !keep.Visible,"default review and zero drift");
            pose(-.75m,3,-5);review();
            Check(keep.Visible,"combined offer");
            Check(!canReturn(),"pending manual adjustment keeps the frontend closed");
            Render(home,Path.Combine(dir,"capture.png"));
            Check(finish()==0 && File.ReadAllText(profile)==original,"default never saves");
            File.SetLastWriteTimeUtc(ini,DateTime.FromFileTimeUtc(token-1));review();
            Check(!keep.Visible,"stale file");
            pose(-.75m,3,-5);
            File.WriteAllText(ini,File.ReadAllText(ini).Replace("10.50001","22"));review();
            Check(!keep.Visible,"rotation rejected");
            pose(-.75m,3,-5);review();pose(2.25m,-2,1);keep.PerformClick();
            Check(File.ReadAllText(profile)==original,"stale preview");
            pose(-.75m,3,-5);review();keep.PerformClick();
            Check(canReturn(),"completed receipt permits frontend return");
            Check(fields.Select(f=>f.Value).SequenceEqual(new decimal[]{65,2.5m,-22,2}),"three displayed axes and preserved legacy width");
            var percent=(NumericUpDown)app.GetField("scalePercent",Private).GetValue(home);
            Check(percent.Value==100,"legacy 65 cm profile starts at 100 percent");
            Check(File.ReadAllText(Path.Combine(data,"before-alignment-"+token+".txt"))==original,"exact backup");
            Render(home,Path.Combine(dir,"saved.png"));
            Check(!keep.Visible,"one use");
            File.WriteAllText(profile,original);token++;mark();review();
            app.GetMethod("SetMode",Private).Invoke(home,new object[]{2});
            Check(finish()==0 && File.ReadAllText(profile)==original,"no retroactive auto-save");
            File.WriteAllText(flag,"1");
            pose(2.25m,-2,1);Check(finish()==0,"helper save");review();
            Check(fields.Select(f=>f.Value).SequenceEqual(new decimal[]{65,-.5m,-27,-4}),"reverse directions and open window sync");
            Check(finish()==0,"repeat ignored");
            File.WriteAllText(profile,original);token++;mark();pose(1.25m,0,0);
            Check(finish()==0 && File.ReadAllText(profile)==original,"zero movement leaves profile alone");
            pose(-.75m,3,-5);
            File.WriteAllText(marker,File.ReadAllText(marker).Replace(table,table+".missing"));
            Check(finish()==0 && File.ReadAllText(profile)==original,"no unattended partial save");
            mark();File.WriteAllText(profile,original.Replace("0.65","0.61"));
            Check(finish()!=0 && File.ReadAllText(profile).StartsWith("0.61 "),"changed baseline");
            File.WriteAllText(profile,original);pose(1.25m,0,99);
            Check(finish()!=0 && File.ReadAllText(profile)==original,"range");
            app.GetMethod("SetMode",Private).Invoke(home,new object[]{0});
            Check(!File.Exists(flag),"disable");
            review();
            Exception failure=null;
            using(var timer=new System.Windows.Forms.Timer{Interval=100}){
                timer.Tick+=(s,e)=>{
                    var f=home.OwnedForms.FirstOrDefault(w=>w.Visible);
                    if(f==null)return;
                    timer.Stop();
                    try{
                        var inputs=f.Controls.OfType<TextBox>().OrderBy(b=>b.Top).ToArray();
                        inputs[2].Text="-5";
                        var ok=f.Controls.OfType<Button>().Single(b=>b.Text=="Keep position");
                        Check(ok.Enabled,"live Z alone");
                        using(var image=new Bitmap(f.Width,f.Height)){
                            f.DrawToBitmap(image,new Rectangle(0,0,image.Width,image.Height));
                            image.Save(Path.Combine(dir,"manual.png"));
                        }
                        ok.PerformClick();
                    }catch(Exception ex){failure=ex;}finally{f.Close();}
                };
                timer.Start();app.GetMethod("CaptureCalibration",Private).Invoke(home,null);
            }
            if(failure!=null)throw failure;
            Check(File.ReadAllText(profile).Trim()=="0.65 0.005 -0.25 -0.02","height alone preserves X and Y");
            // Cabinet defaults mode on a table with its own position: both move by the adjustment alone.
            string own=(string)app.GetMethod("TableFile",Static).Invoke(null,new object[]{table,".position"});
            File.WriteAllText(profile,original);File.WriteAllText(own,"0.65 0.005 -0.25 0.1\r\n");File.WriteAllText(flag,"1");
            token++;File.WriteAllText(marker,"v2 "+token+" 2147483647 private 0.1 10.5 1.25 12.5 0.65 0.005 -0.25\n"+table+"\n");
            pose(1.25m,0,1);
            Check(finish()==0 && File.ReadAllText(profile).Trim()=="0.65 0.005 -0.25 0.04" && File.ReadAllText(own).Trim()=="0.65 0.005 -0.25 0.11",
                "a table with its own position moves the shared position by the adjustment and keeps it too");
            Check(File.ReadAllText(Path.Combine(data,"before-alignment-"+token+".txt.table")).Trim()=="0.65 0.005 -0.25 0.1","the table position is backed up");
            File.Delete(own);
            // Migrated VPX profiles can keep the old angle indefinitely.
            File.WriteAllText(profile,original);
            File.WriteAllText(flag,"1");
            token++;
            string room="[PlayerVR]\nOrientation = 1.15215\nTableZ = 99\nRoomYaw = -4.743554\n"+
                "RoomOffsetX = -1.062673\nRoomOffsetY = 17.794859\nRoomOffsetZ = 15.393324\n";
            string capture="v4 "+token+" 2147483647 private 0.03 -4.74355389 -1.06267327 12.79485951 0.65 0.005 -0.25 1 100.393324 57.1 57.1\n"+
                table+"\n\nOverrideLockbarWidth=\nOverrideLockbarHeight=\nLockbarHeight=\nControllerCabWidthOffset=\n"+
                "ControllerCabYOffset=\nControllerCabZOffset=\nTableOffsetZ=\n";
            File.WriteAllText(marker,capture);
            File.WriteAllText(ini,room);
            Check(finish()==0 && File.ReadAllText(profile)==original,"room coordinates with zero adjustment");
            File.WriteAllText(ini,room.Replace("-4.743554","1.15215"));
            Check(finish()!=0 && File.ReadAllText(profile)==original,"actual room angle mismatch rejected");
            File.WriteAllText(ini,room.Replace("15.393324","17.393324"));
            Check(finish()==0 && File.ReadAllText(profile).Trim()=="0.65 0.005 -0.25 0.05","room height delta only");
            // The selected player can change after the original alignment.
            File.WriteAllText(profile,original);
            token++;
            string newer=Path.Combine(data,"10.9");
            Directory.CreateDirectory(newer);
            File.WriteAllText(marker,capture.Replace("v4 "+(token-1)+" ","v4 "+token+" ").Replace(" private "," private109 "));
            File.WriteAllText(Path.Combine(newer,"VPinballX.ini"),room.Replace("15.393324","16.393324"));
            Check(finish()==0 && File.ReadAllText(profile).Trim()=="0.65 0.005 -0.25 0.04","10.9 capture uses originating private profile");
            token++;
            mark();
            File.WriteAllText(profile,original);
            Check(finish()!=0 && File.ReadAllText(profile)==original,"old lock cannot supply room height");
            Console.WriteLine("PASS room capture, stale legacy angle, true mismatch, height only and old lock rejection.");
        }
        Console.WriteLine("PASS real table dimensions, zero drift, both signs on three axes, review, stale input, backup, opt-in, silent save, open window sync, bounds and live height.");
    }
    [STAThread]
    static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        app = Assembly.LoadFrom(Path.GetFullPath(args[0])).GetType("DockAlign");
        if(args[1]=="--capture"){TestCapture(Path.GetDirectoryName(app.Assembly.Location),args[2]);return;}
        if(args[1]=="--preview"){
            using(var home=(Form)Activator.CreateInstance(app,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{null},null)){
                Render(home,Path.Combine(args[2],"Ghosties-DockAlign.png"));
                PreviewDialog(home,"Automatic",Path.Combine(args[2],"DockAlign-Compatibility.png"));
                PreviewDialog(home,"StatusPanel",Path.Combine(args[2],"DockAlign-Status.png"));
                PreviewDialog(home,"EditSounds",Path.Combine(args[2],"DockAlign-Alignment-Sounds.png"));
            }
            return;
        }
        setup = (Form)Activator.CreateInstance(app.GetNestedType("ControlSetup", BindingFlags.NonPublic));
        if (args[1] == "--live") {
            Render(setup, Path.GetFullPath(args[2]));
            Console.WriteLine(Field<ComboBox>("devices").Text + " / " + Field<ComboBox>("pull").Text);
            Console.WriteLine(Field<Label>("feedback").Text);
            var sdlType=app.GetNestedType("SDL",BindingFlags.NonPublic);
            Console.WriteLine("Reported buttons: "+sdlType.GetMethod("SDL_GetNumJoystickButtons",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{Field<IntPtr>("handle")}));
            Check(Field<Button>("apply").Enabled, "physical main port selection");
            foreach(ListViewItem item in Field<ListView>("grid").Items)
                Console.WriteLine(item.Text+" / "+item.SubItems[1].Text+" / "+item.SubItems[2].Text);
            using(var map=(Form)Activator.CreateInstance(app.GetNestedType("Cabinet",BindingFlags.NonPublic),
                Field<ListView>("grid"),Field<object>("model"),Field<ProgressBar>("travel"))){
                map.ClientSize=new Size(1420,728);
                map.GetType().GetField("NudgePeaks").SetValue(map,Field<int[]>("peak"));
                Render(map,Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[2])),"live-map.png"));
            }
            if(args.Length==4){
                var model=Field<object>("model");
                var livePad=Field<ComboBox>("devices").SelectedItem;
                string deviceId=(string)livePad.GetType().GetField("Id").GetValue(livePad);
                string modelName=(string)model.GetType().GetField("Name").GetValue(model);
                foreach(string profile in new[]{Field<string>("ini"),args[3]}){
                    string original=File.ReadAllText(profile);
                    string preview=(string)app.GetMethod("MapButtons",Static).Invoke(null,new object[]{
                        original,deviceId,Field<Array>("rows"),Field<string[]>("before"),modelName});
                    foreach(var line in original.Split('\n').Where(x=>x.StartsWith("Mapping."))){
                        string key=line.Split('=')[0].Trim();
                        var prior=Read(original,key).Split('|').Select(x=>x.Trim()).OrderBy(x=>x);
                        var after=Read(preview,key).Split('|').Select(x=>x.Trim()).OrderBy(x=>x);
                        Check(prior.SequenceEqual(after),"unexpected migration change "+key);
                    }
                }
                Console.WriteLine("PASS existing private and direct mapping readback, no writes");
            }
            Console.WriteLine("Bottom pair: " + Field<ListView>("grid").Items[10].SubItems[2].Text + " / " +
                              Field<ListView>("grid").Items[11].SubItems[2].Text);
            setup.Dispose();
            return;
        }
        string dir = Path.GetDirectoryName(app.Assembly.Location);
        Check(!Directory.Exists(Path.Combine(dir, "settings")), "Run against a fresh scratch copy only.");
        var playerFolder=app.GetMethod("PlayerFolder",Static);
        string autoPath=Path.Combine(dir,"auto-test.txt"),manualPath=Path.Combine(dir,"manual-test.txt");
        File.WriteAllText(manualPath,@"C:\Legacy");
        Check((string)playerFolder.Invoke(null,new object[]{autoPath,manualPath})==@"C:\Legacy","manual launch folder");
        File.WriteAllText(autoPath,"C:\\VPX BGFX\r\n");
        Check((string)playerFolder.Invoke(null,new object[]{autoPath,manualPath})==@"C:\VPX BGFX","launch uses selected BGFX script folder");
        string soundTestFile=Path.Combine(dir,"sound-check.txt");
        var readCues=app.GetMethod("ReadCues",Static);
        Check(((int[])readCues.Invoke(null,new object[]{soundTestFile})).SequenceEqual(new[]{1,2,6,6}),"default sound choices");
        File.WriteAllText(soundTestFile,"off chime\r\n");
        Check(((int[])readCues.Invoke(null,new object[]{soundTestFile})).SequenceEqual(new[]{0,2,6,6}),"saved sound choices");
        File.WriteAllText(soundTestFile,"off off");
        Check(((int[])readCues.Invoke(null,new object[]{soundTestFile})).SequenceEqual(new[]{0,0,0,0}),"legacy mute");
        File.WriteAllText(soundTestFile,"tap chime off voice");
        Check(((int[])readCues.Invoke(null,new object[]{soundTestFile})).SequenceEqual(new[]{1,2,0,6}),"independent warning choices");
        var sdl = app.GetNestedType("SDL", BindingFlags.NonPublic);
        sdl.GetMethod("Start").Invoke(null, null);
        uint main = Attach(6), extra = Attach(1);
        IntPtr pad = SDL_OpenJoystick(main), rod = SDL_OpenJoystick(extra);
        SDL_SetJoystickVirtualAxis(pad, 2, -32768);
        SDL_SetJoystickVirtualAxis(pad, 5, -32768);
        Render(setup, Path.Combine(dir, "setup.png"));
        CheckBanner(setup);
        var help=Field<ToolTip>("help");
        foreach(Control c in setup.Controls.Cast<Control>().Concat(setup.Controls.Find("LiveMap",true)))
            if(c is Button || c is CheckBox || c is ComboBox || c is ProgressBar)
                Check(help.GetToolTip(c).Length>12,"cabinet hover help "+c.Text);
        var include=Field<CheckBox>("analog");
        Check(include.PreferredSize.Width<=include.Width,"nudge checkbox fits");
        var saveAll=Field<Button>("apply");
        Check(help.GetToolTip(saveAll).Contains("cabinet nudge"),"checked save help");
        include.Checked=false;
        Check(help.GetToolTip(saveAll).Contains("Keep current nudge"),"unchecked save help");
        include.Checked=true;
        var axisFilter = Field<CheckBox>("showAxes");
        Check(setup.Controls.Cast<Control>().All(control =>
            control == axisFilter || !control.Bounds.IntersectsWith(axisFilter.Bounds)), "axes checkbox overlap");
        Check(axisFilter.PreferredSize.Width <= axisFilter.Width, "axes checkbox caption fits");
        var tuneButton = setup.Controls.OfType<Button>().Single(button => button.Text == "Tune nudge...");
        Check(tuneButton.BackColor == Field<Button>("apply").BackColor, "Tune nudge uses the accent color");
        var devices = Field<ComboBox>("devices");
        foreach (object item in devices.Items) {
            if ((uint)item.GetType().GetField("Number").GetValue(item) == main) {
                devices.SelectedItem = item;
                break;
            }
        }
        Call("UpdateInputs");
        Render(setup, Path.Combine(dir,"controls-ready.png"));
        foreach(Control c in setup.Controls)
            if(c.Top>=492)Check(c.Bottom<=setup.DisplayRectangle.Height &&
                setup.Controls.Cast<Control>().All(other=>other==c || !other.Bounds.IntersectsWith(c.Bounds)),
                "sensor layout fits "+c.Text);
        string id = (string)devices.SelectedItem.GetType().GetField("Id").GetValue(devices.SelectedItem);
        var layout = app.GetMethod("PurpleLayout", Static).Invoke(null, new object[] { false });
        string fresh = (string)app.GetMethod("MapCabinet", Static)
                           .Invoke(null, new object[] { "", id, layout, new string[0], false, id, 4, false, "Arcade2TV-XR", null });
        Check(Read(fresh, "Mapping.InGameUI") == "Key;69 | " + id + ";514;x;-0.500000",
              "shared trigger and keyboard fallback");
        Check(Read(fresh, "Mapping.Plunger0.Position").Contains(";516;P;") &&
                  Read(fresh, "NudgeSensorCount") == "",
              "physical pull independent of nudge");
        // X-Arcade plunger filter: the speed rides on the other axis of the plunger's stick.
        Func<string,bool,string> soft=(softText,on)=>{
            try{return (string)app.GetMethod("SoftPlungerMapping",Static).Invoke(null,new object[]{softText,on,false});}
            catch(TargetInvocationException e){return "error: "+e.InnerException.Message;}
        };
        string speed=id+";515;V;0.000000;20.000000;0.450000";
        string gentle=soft(fresh,true);
        Check(Read(gentle,"Mapping.Plunger0.Velocity")==speed,"plunger filter maps the speed axis beside the plunger: "+gentle.Substring(0,Math.Min(80,gentle.Length)));
        Check(Read(gentle,"Mapping.Plunger0.Position")==Read(fresh,"Mapping.Plunger0.Position") && soft(gentle,true)==gentle,"plunger filter keeps the position and repeats cleanly");
        string cleared=soft(gentle,false);
        Check(Read(cleared,"Mapping.Plunger0.Velocity")=="" && Read(cleared,"Mapping.Plunger0.Position")==Read(fresh,"Mapping.Plunger0.Position") &&
            soft(fresh,false)==fresh,"plunger filter off clears the speed axis and nothing else");
        Func<string,string,string,string> withInput=(softText,key,value)=>(string)app.GetMethod("Put",Static).Invoke(null,new object[]{softText,"Input",key,value});
        string hardware=withInput(fresh,"Mapping.Plunger0.Velocity",id+";515;V;0.000000;1.000000;1.000000");
        Check(soft(hardware,true).StartsWith("error: This plunger already reports its own speed") && soft(hardware,false)==hardware,
            "a plunger with its own speed sensor is refused and never cleared");
        Check(soft(withInput(fresh,"Mapping.Plunger0.Position",id+";514;P;0.000000;1.000000;1.000000"),true).StartsWith("error: The X-Arcade plunger filter needs the plunger on a stick axis"),
            "plunger filter refuses a trigger axis");
        string nudged=soft(withInput(fresh,"Mapping.Nudge0.AccX",id+";515;A;0.000000;9.806650;1.000000"),true);
        Check(nudged.StartsWith("error: The other axis"),"plunger filter refuses an axis used by nudge: "+nudged.Substring(0,Math.Min(300,nudged.Length)));
        Check(soft(withInput(fresh,"Mapping.Test",id+";515;x;-0.300000"),true).StartsWith("error: A button on the other axis"),
            "plunger filter refuses a button that triggers below 45%");
        Check(soft("",true).StartsWith("error: Save a plunger axis"),"plunger filter needs a saved plunger");
        // The same cabinet on X-Arcade's dedicated VPX firmware: one DirectInput device with its own
        // button numbers and plunger axis. The purple-mode profile must stay exactly as it was.
        {
            string vpxId="SDLJoy_03004637be320000a020000000000000_1";
            Func<string,object[],object> run=(method,values)=>app.GetMethod(method,Static).Invoke(null,values);
            Func<object,string,object> field=(o,f)=>o.GetType().GetField(f).GetValue(o);
            object xr=app.GetField("XR",Static).GetValue(null);
            Check((bool)run("XrVpxDevice",new object[]{vpxId}) && !(bool)run("XrVpxDevice",new object[]{id}) &&
                !(bool)run("XrVpxDevice",new object[]{null}),"VPX firmware device recognised by its USB ids");
            Check(run("Identify",new object[]{"03004637be320000a0200000"})==xr && run("Identify",new object[]{"0300ffffbe320000a0200000"})==xr &&
                run("Identify",new object[]{"0300fa675e0400008e020000"})==xr && run("Identify",new object[]{"0300fa665e0400008e020000"})==xr &&
                run("Identify",new object[]{"03004637be320000a1200000"})==null,"both firmwares identify as the Arcade2TV-XR, whatever the name checksum");
            var purple=((Array)run("PurpleLayout",new object[]{true})).Cast<object>().ToArray();
            var same=((Array)run("LayoutOf",new object[]{xr,id,true})).Cast<object>().ToArray();
            Check(purple.Select(r=>field(r,"Id")+"="+field(r,"Signal")+"@"+field(r,"Shared")).SequenceEqual(
                same.Select(r=>field(r,"Id")+"="+field(r,"Signal")+"@"+field(r,"Shared"))) && (int)run("PullAxisOf",new object[]{xr,id})==4,
                "purple-mode layout and plunger axis unchanged");
            var vpxRows=(Array)run("LayoutOf",new object[]{xr,vpxId,true});
            var vpx=vpxRows.Cast<object>().ToArray();
            var vpxSignals=vpx.Select(r=>(string)field(r,"Signal")).ToArray();
            Check(vpx.Length==purple.Length+2 && vpx.Take(purple.Length).Select(r=>field(r,"Id")).SequenceEqual(purple.Select(r=>field(r,"Id"))) &&
                (string)field(vpx[purple.Length],"Signal")=="516;x;-0.500000" && (string)field(vpx[purple.Length+1],"Signal")=="516;o;0.500000" &&
                ((string[])run("XrVpxActions",new object[]{0,vpx[purple.Length]})).SequenceEqual(new[]{"UIUp","UIPrev"}) && ((string[])run("XrVpxAltActions",new object[]{0,vpx[purple.Length]})).SequenceEqual(new[]{"VolumeUp"}) &&
                ((string[])run("XrVpxActions",new object[]{1,vpx[purple.Length]})).SequenceEqual(new[]{"UIUp"}) &&
                vpxSignals.All(s=>s!="") && vpxSignals.Distinct().Count()==vpxSignals.Length && vpx.All(r=>(string)field(r,"Shared")==""),
                "VPX firmware keeps the positions and gives each its own input");
            Func<string,object> at=rowId=>vpx.Single(r=>(string)field(r,"Id")==rowId);
            Check((string)field(at("lf"),"Signal")=="6" && (string)field(at("rf"),"Signal")=="16" && (string)field(at("l31"),"Signal")=="4" &&
                (string)field(at("r32"),"Signal")=="19" && (string)field(at("coin"),"Signal")=="7" && (string)field(at("start"),"Signal")=="17" &&
                (int)run("PullAxisOf",new object[]{xr,vpxId})==5,"VPX firmware button numbers and plunger axis");
            Check(((string[])run("XrVpxActions",new object[]{0,at("l11")})).SequenceEqual(new[]{"LeftMagna","UIUp"}) &&
                ((string[])run("XrVpxActions",new object[]{0,at("r21")})).SequenceEqual(new[]{"ExitGame"}) &&
                ((string[])run("XrVpxActions",new object[]{0,at("r13")})).Length==0 && ((string[])run("XrVpxActions",new object[]{0,at("r23")})).Length==0 &&
                ((string[])run("XrVpxActions",new object[]{0,at("l23")})).Length==0 && (bool)run("XrVpxIsAlt",new object[]{0,at("l23")}) && !(bool)run("XrVpxIsAlt",new object[]{1,at("l23")}) &&
                ((string[])run("XrVpxAltActions",new object[]{0,at("start")})).SequenceEqual(new[]{"Reset"}) && ((string[])run("XrVpxActions",new object[]{1,at("r13")})).SequenceEqual(new[]{"RightMagna"}) &&
                ((string[])run("XrVpxActions",new object[]{1,at("l31")})).SequenceEqual(new[]{"LeftMagna"}) &&
                ((string[])run("XrVpxActions",new object[]{1,at("r21")})).SequenceEqual(new[]{"ExitGame"}) &&
                ((string[])run("XrVpxActions",new object[]{1,at("l21")})).Length==0,"two layouts: DockAlign's leaves the palm buttons empty and has Alt on L6, VPX's fills them and has Alt on L4");
            Check(vpx.All(r=>(string)field(r,"Group")=="") && purple.Any(r=>(string)field(r,"Group")!=""),"VPX firmware layout has no linked buttons");
            using(var list=new ListView())using(var bar=new ProgressBar())
            using(var map=(Form)Activator.CreateInstance(app.GetNestedType("Cabinet",BindingFlags.NonPublic),
                BindingFlags.Public|BindingFlags.Instance,null,new object[]{list,xr,bar,vpxRows},null)){
                Check((bool)field(map,"OwnRodAxis"),"live map knows the VPX firmware");
                Render(map,Path.Combine(dir,"map-vpx-firmware.png"));
            }
            string vpxFresh=(string)run("MapCabinet",new object[]{"",vpxId,vpxRows,new string[0],false,vpxId,5,false,"Arcade2TV-XR",null});
            Check(Read(vpxFresh,"Mapping.LeftMagna").EndsWith(vpxId+";2") && Read(vpxFresh,"Mapping.Plunger0.Position").Contains(";517;P;") &&
                Read(vpxFresh,"Device."+vpxId+".NoAutoLayout")=="1" && Read(vpxFresh,"Mapping.ExitGame").EndsWith(vpxId+";10") &&
                Read(vpxFresh,"Mapping.Reset").EndsWith(vpxId+";8 & "+vpxId+";17") && Read(vpxFresh,"Mapping.VolumeUp").EndsWith(vpxId+";8 & "+vpxId+";516;x;-0.500000") &&
                Read(vpxFresh,"Mapping.UIUp").Contains(vpxId+";516;x;-0.500000") && !Read(vpxFresh,"Mapping.RightMagna").Contains(vpxId+";15"),
                "VPX firmware saves DockAlign's layout and stops VPX offering its own");
            string taken=vpxFresh;
            foreach(var pair in new[]{new[]{"Mapping.Reset",vpxId+";0 & "+vpxId+";9 | Key;60"},new[]{"Mapping.UIUp","Key;224 | "+vpxId+";516;x;-0.900000"},
                new[]{"Mapping.Tilt",vpxId+";8"},new[]{"Mapping.Custom1",id+";3 | "+id+";0 & "+id+";1"}})
                taken=(string)run("Put",new object[]{taken,"Input",pair[0],pair[1]});
            Check((bool)run("PadChords",new object[]{taken,vpxId}) && !(bool)run("PadChords",new object[]{vpxFresh,id}),"VPX's own layout is detected by its chords");
            string cleared2=(string)run("ClearPadActions",new object[]{taken,vpxId});
            Check(Read(cleared2,"Mapping.Reset")=="Key;60" && Read(cleared2,"Mapping.UIUp")=="Key;224" && Read(cleared2,"Mapping.Tilt")=="" &&
                Read(cleared2,"Mapping.Custom1")==id+";3 | "+id+";0 & "+id+";1" && Read(cleared2,"Mapping.LeftMagna")=="Key;224" &&
                Read(cleared2,"Mapping.Plunger0.Position")==Read(taken,"Mapping.Plunger0.Position") && !(bool)run("PadChords",new object[]{cleared2,vpxId}),
                "replacing VPX's layout clears the cabinet's actions and chords, and nothing else: "+Read(cleared2,"Mapping.LeftMagna"));
            string again2=(string)run("MapCabinet",new object[]{cleared2,vpxId,vpxRows,new string[0],false,vpxId,5,false,"Arcade2TV-XR",null});
            Check(Read(again2,"Mapping.LeftMagna")=="Key;224 | "+vpxId+";2" && Read(again2,"Mapping.Tilt")=="","DockAlign's layout is written back after the clear");
            Check(Read(soft(vpxFresh,true),"Mapping.Plunger0.Velocity")==vpxId+";514;V;0.000000;20.000000;0.450000",
                "plunger filter uses the free Axis 3 beside the VPX firmware's own plunger axis: "+soft(vpxFresh,true).Substring(0,Math.Min(120,soft(vpxFresh,true).Length)));
            // Alt layer: one button is Alt; held with another it fires that one's Alt actions.
            {
                Action<object,string,object> set=(o,f,v)=>o.GetType().GetField(f).SetValue(o,v);
                Func<Array> freshRows=()=>(Array)run("LayoutOf",new object[]{xr,vpxId,true});
                Func<Array,string,object> rowOf=(rs,rowId)=>rs.Cast<object>().Single(r=>(string)field(r,"Id")==rowId);
                Func<string,Array,string> save=(iniText,rs)=>{
                    try{return (string)run("MapCabinet",new object[]{iniText,vpxId,rs,new string[0],false,vpxId,5,false,"Arcade2TV-XR",null});}
                    catch(TargetInvocationException e){return "error: "+e.InnerException.Message;}
                };
                var altRows=freshRows();
                set(rowOf(altRows,"l23"),"Alt",true);
                set(rowOf(altRows,"l23"),"Actions",new string[0]);
                set(rowOf(altRows,"start"),"AltActions",new[]{"Reset"});
                set(rowOf(altRows,"stickU"),"AltActions",new[]{"VRFront"});
                string withAlt=save("",altRows);
                Check(Read(withAlt,"Mapping.Reset").EndsWith(vpxId+";8 & "+vpxId+";17") && Read(withAlt,"Mapping.VRFront")==vpxId+";8 & "+vpxId+";516;x;-0.500000" &&
                    Read(withAlt,"Mapping.Start").EndsWith(vpxId+";17") && !Read(withAlt,"Mapping.Start").Contains("&"),
                    "Alt actions are saved as Alt-and-button combinations: "+Read(withAlt,"Mapping.Reset"));
                Check(((string)run("SignalText",new object[]{altRows})).Contains("\r\nalt=l23\r\n") && !((string)run("SignalText",new object[]{run("PurpleLayout",new object[]{false})})).Contains("alt="),
                    "the Alt button is remembered with the saved inputs");
                var back=freshRows();set(rowOf(back,"l23"),"Alt",true);
                run("LoadAlt",new object[]{withAlt,vpxId,back});
                Check(((string[])field(rowOf(back,"start"),"AltActions")).SequenceEqual(new[]{"Reset"}) && ((string[])field(rowOf(back,"stickU"),"AltActions")).SequenceEqual(new[]{"VRFront"}) &&
                    ((string[])field(rowOf(back,"coin"),"AltActions")).SequenceEqual(new[]{"Credit2"}) && ((string[])field(rowOf(back,"r13"),"AltActions")).Length==0,"Alt actions load back from the VPX settings");
                var guess=freshRows();
                run("LoadAlt",new object[]{withAlt,vpxId,guess});
                Check((bool)field(rowOf(guess,"l23"),"Alt") && guess.Cast<object>().Count(r=>(bool)field(r,"Alt"))==1 &&
                    ((string[])field(rowOf(guess,"start"),"AltActions")).SequenceEqual(new[]{"Reset"}),"without a saved Alt button it is the input every combination shares");
                // The user's own combinations stay: one without the Alt button, one on the keyboard.
                string own=(string)run("Put",new object[]{withAlt,"Input","Mapping.Custom1",vpxId+";2 & "+vpxId+";3 | Key;1 & Key;2"});
                set(rowOf(back,"start"),"AltActions",new string[0]);
                string dropped=save(own,back);
                Check(!Read(dropped,"Mapping.Reset").Contains("&") && Read(dropped,"Mapping.VRFront")==vpxId+";8 & "+vpxId+";516;x;-0.500000" &&
                    Read(dropped,"Mapping.Custom1")==vpxId+";2 & "+vpxId+";3 | Key;1 & Key;2","clearing an Alt action removes its combination and no other: "+Read(dropped,"Mapping.Reset")+" / "+Read(dropped,"Mapping.Custom1"));
                // Moving Alt to another button rewrites the old combinations.
                set(rowOf(back,"l23"),"Alt",false);set(rowOf(back,"l13"),"Alt",true);set(rowOf(back,"l13"),"Actions",new string[0]);
                string moved=save(dropped,back);
                Check(Read(moved,"Mapping.VRFront")==vpxId+";5 & "+vpxId+";516;x;-0.500000","moving the Alt button rewrites its combinations: "+Read(moved,"Mapping.VRFront"));
                var noAlt=freshRows();set(rowOf(noAlt,"l23"),"Alt",false);
                Check(save("",noAlt).StartsWith("error: Choose an Alt button"),"Alt actions need an Alt button: "+save("",noAlt).Substring(0,Math.Min(60,save("",noAlt).Length)));
                // VPX's own layout, Alt layer included.
                var vpxOwn=freshRows();
                foreach(object r in vpxOwn){
                    set(r,"Actions",run("XrVpxActions",new object[]{1,r}));set(r,"AltActions",run("XrVpxAltActions",new object[]{1,r}));set(r,"Alt",run("XrVpxIsAlt",new object[]{1,r}));
                }
                string vpxSaved=save("",vpxOwn);
                Check(Read(vpxSaved,"Mapping.Reset").EndsWith(vpxId+";0 & "+vpxId+";9") && Read(vpxSaved,"Mapping.ShowRules").EndsWith(vpxId+";0 & "+vpxId+";19") &&
                    Read(vpxSaved,"Mapping.Pause").EndsWith(vpxId+";2") && Read(vpxSaved,"Mapping.VRRight")==vpxId+";0 & "+vpxId+";515;x;-0.500000" &&
                    Read(vpxSaved,"Mapping.MouseLeft")==vpxId+";7" && Read(vpxSaved,"Mapping.Service1").EndsWith(vpxId+";0 & "+vpxId+";18") &&
                    ((string)run("SignalText",new object[]{vpxOwn})).Contains("alt=l21"),"VPX's own layout with its Alt layer on L4: "+Read(vpxSaved,"Mapping.Reset"));
                // Restore default actions, back and forth: DockAlign's, VPX's, DockAlign's again. Each save
                // must leave exactly what that layout gives on a clean profile, with nothing of the other left.
                Func<int,Array> layoutRows=which=>{
                    var rs=freshRows();
                    foreach(object r in rs){
                        set(r,"Actions",run("XrVpxActions",new object[]{which,r}));set(r,"AltActions",run("XrVpxAltActions",new object[]{which,r}));set(r,"Alt",run("XrVpxIsAlt",new object[]{which,r}));
                    }
                    return rs;
                };
                Func<string,string> cabinetLines=iniText=>String.Join("\n",iniText.Replace("\r","").Split('\n')
                    .Where(l=>l.StartsWith("Mapping.") && l.Contains(vpxId)).Select(l=>{
                        int eq=l.IndexOf('=');
                        return l.Substring(0,eq).Trim()+"="+String.Join("|",l.Substring(eq+1).Split('|').Select(p=>p.Trim()).Where(p=>p.Contains(vpxId)).OrderBy(p=>p,StringComparer.Ordinal));
                    }).OrderBy(l=>l,StringComparer.Ordinal));
                Func<string,int,string> restore=(iniText,which)=>save((string)run("ClearPadActions",new object[]{iniText,vpxId}),layoutRows(which));
                string dockOnce=restore("",0),toVpx=restore(dockOnce,1),dockAgain=restore(toVpx,0),vpxAgain=restore(dockAgain,1);
                Check(!dockOnce.StartsWith("error") && cabinetLines(dockOnce).Length>0 && cabinetLines(toVpx)==cabinetLines(vpxSaved) && cabinetLines(toVpx)!=cabinetLines(dockOnce),
                    "DockAlign's layout then VPX's leaves only VPX's");
                Check(cabinetLines(dockAgain)==cabinetLines(dockOnce) && cabinetLines(vpxAgain)==cabinetLines(toVpx),
                    "swapping the default layouts back and forth leaves nothing behind");
                Check(!cabinetLines(dockAgain).Contains("MouseLeft") && !cabinetLines(dockAgain).Contains(vpxId+";0 & ") && !cabinetLines(toVpx).Contains(vpxId+";8 & "),
                    "no Alt combination or action of the other layout survives a swap");
                // Other VPX settings files: the controls are copied, everything else in the file stays.
                Func<string,string,string,string> rd=(iniText,sec,key)=>(string)run("Read",new object[]{iniText,sec,key});
                string otherFile="[Player]\r\nSound = 1\r\n[Input]\r\nMapping.LeftFlipper = Key;1\r\nKeep = yes\r\nDevice.Old.Name = gone\r\nDevices = Key\r\n\r\n[PlayerVR]\r\nScale = 2\r\n";
                string mirrored=(string)run("MirrorInput",new object[]{dockOnce,otherFile});
                Check(cabinetLines(mirrored)==cabinetLines(dockOnce) && rd(mirrored,"Input","Keep")=="yes" && rd(mirrored,"Player","Sound")=="1" &&
                    rd(mirrored,"PlayerVR","Scale")=="2" && rd(mirrored,"Input","Device.Old.Name")=="" && !mirrored.Contains("Key;1\r\n") &&
                    rd(mirrored,"Input","Device."+vpxId+".NoAutoLayout")=="1" && mirrored.Contains("\r\n") && !mirrored.Replace("\r\n","").Contains("\n"),
                    "another VPX settings file gets the controls and keeps the rest");
                Check((string)run("MirrorInput",new object[]{dockOnce,mirrored})==mirrored,"copying the controls twice changes nothing");
                string created=(string)run("MirrorInput",new object[]{dockOnce,"[Player]\nSound = 1\n"});
                Check(cabinetLines(created)==cabinetLines(dockOnce) && rd(created,"Player","Sound")=="1" && !created.Contains("\r"),"a file with no [Input] section gets one, in its own line endings");
                string quiet=(string)run("QuietCabinetPrompt",new object[]{"[Input]\r\nDevices = Key;SDLJoy_0300fa675e0400008e0200003e037801_1;SDLJoy_050057564c050000e60c000000006800_1\r\n"});
                Check(rd(quiet,"Input","Device.SDLJoy_0300fa675e0400008e0200003e037801_1.NoAutoLayout")=="1" && rd(quiet,"Input","Device."+vpxId+".NoAutoLayout")=="1" &&
                    rd(quiet,"Input","Device.SDLJoy_050057564c050000e60c000000006800_1.NoAutoLayout")=="","VPX's default-layout offer is switched off for the cabinet only");
                // Pictures of VPX's layout on the live map and in the editor.
                using(var list=new ListView())using(var bar=new ProgressBar())
                using(var map=(Form)Activator.CreateInstance(app.GetNestedType("Cabinet",BindingFlags.NonPublic),
                    BindingFlags.Public|BindingFlags.Instance,null,new object[]{list,xr,bar,vpxOwn},null)){
                    string mark=(string)app.GetNestedType("ControlSetup",BindingFlags.NonPublic).GetField("AltMark",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                    foreach(object r in vpxOwn){
                        var altActs=(string[])field(r,"AltActions");
                        string label=(string)r.GetType().GetProperty("Label").GetValue(r,null);
                        var item=new ListViewItem(new[]{(string)field(r,"Place"),label+(altActs.Length==0?"":mark+(string)run("ShortAction",new object[]{altActs})),(string)field(r,"Signal")});
                        item.Tag=r;list.Items.Add(item);
                    }
                    Render(map,Path.Combine(dir,"map-vpx-alt.png"));
                }
                using(var list=new ListView())using(var bar=new ProgressBar()){
                    var dock=freshRows();
                    using(var map=(Form)Activator.CreateInstance(app.GetNestedType("Cabinet",BindingFlags.NonPublic),
                        BindingFlags.Public|BindingFlags.Instance,null,new object[]{list,xr,bar,dock},null)){
                        string mark=(string)app.GetNestedType("ControlSetup",BindingFlags.NonPublic).GetField("AltMark",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                        foreach(object r in dock){
                            var altActs=(string[])field(r,"AltActions");
                            string label=(string)r.GetType().GetProperty("Label").GetValue(r,null);
                            var item=new ListViewItem(new[]{(string)field(r,"Place"),label+(altActs.Length==0?"":mark+(string)run("ShortAction",new object[]{altActs})),(string)field(r,"Signal")});
                            item.Tag=r;list.Items.Add(item);
                        }
                        Render(map,Path.Combine(dir,"map-dockalign-layout.png"));
                    }
                }
                using(var editor=(Form)Activator.CreateInstance(app.GetNestedType("ActionEditor",BindingFlags.NonPublic),
                    BindingFlags.Public|BindingFlags.Instance,null,new object[]{rowOf(vpxOwn,"l32"),true},null)){
                    var layerBox=(ComboBox)editor.Controls.Find("Layer",true)[0];
                    Check(((string[])editor.GetType().GetProperty("Result").GetValue(editor,null)).SequenceEqual(new[]{"Start"}) &&
                        ((string[])editor.GetType().GetProperty("AltResult").GetValue(editor,null)).SequenceEqual(new[]{"Reset"}),"editor opens with both layers");
                    layerBox.SelectedIndex=1;
                    Check(((string[])editor.GetType().GetProperty("Result").GetValue(editor,null)).SequenceEqual(new[]{"Start"}) &&
                        ((string[])editor.GetType().GetProperty("AltResult").GetValue(editor,null)).SequenceEqual(new[]{"Reset"}),"switching layers keeps both");
                    Render(editor,Path.Combine(dir,"editor-alt.png"));
                    ((CheckBox)editor.Controls.Find("AltKey",true)[0]).Checked=true;
                    Check((bool)editor.GetType().GetProperty("IsAlt").GetValue(editor,null) && layerBox.SelectedIndex==0 && !layerBox.Enabled &&
                        ((string[])editor.GetType().GetProperty("AltResult").GetValue(editor,null)).Length==0,"the Alt button has no Alt actions of its own");
                }
                // Purple mode: no Alt button, so combinations on the cabinet are never touched.
                var purpleRows=(Array)run("PurpleLayout",new object[]{false});
                string kept=(string)run("MapCabinet",new object[]{(string)run("Put",new object[]{"","Input","Mapping.Custom1",id+";0 & "+id+";1"}),id,purpleRows,new string[0],false,id,4,false,"Arcade2TV-XR",null});
                Check(Read(kept,"Mapping.Custom1")==id+";0 & "+id+";1","purple mode keeps every combination");
            }
            Check(soft(withInput(fresh,"Mapping.Plunger0.Position",id+";517;P;0.000000;1.000000;1.000000"),true).StartsWith("error: The X-Arcade plunger filter needs the plunger on a stick axis"),
                "purple mode still refuses a trigger axis for the plunger filter");
        }
        using(var home=(Form)Activator.CreateInstance(app,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{null},null)){
            var defaults=(NumericUpDown[])app.GetField("measures",Private).GetValue(home);
            var startingPosition=new decimal[]{65,0,-30,-1};
            Check(defaults.Select(f=>f.Value).SequenceEqual(startingPosition),"fresh cabinet defaults");
            var snapshot=app.GetMethod("Snapshot",Static).Invoke(null,new object[]{null});
            Check(((decimal[])snapshot.GetType().GetField("Position").GetValue(snapshot)).SequenceEqual(startingPosition),
                "first-run settings export uses the same cabinet defaults");
            app.GetMethod("SaveProfile",Private).Invoke(home,null);
            var initial=File.ReadAllText((string)app.GetField("Profile",Static).GetValue(null)).Trim().Split(' ');
            Check(initial.Select(v=>decimal.Parse(v,System.Globalization.CultureInfo.InvariantCulture)).SequenceEqual(new decimal[]{.65m,0,-.30m,.01m}),"fresh native offsets");
            Check(home.Text=="Ghostie's DockAlign","branded main window");
            Render(home,Path.Combine(dir,"home.png"));
            CheckBanner(home);
            var scale=(NumericUpDown)app.GetField("scalePercent",Private).GetValue(home);
            Check(scale.Value==100,"fresh native size");
            scale.Value=97.5m;
            app.GetMethod("SaveProfile",Private).Invoke(home,null);
        }
        string heightProfile=(string)app.GetField("Profile",Static).GetValue(null);
        Directory.CreateDirectory(Path.GetDirectoryName(heightProfile));
        File.WriteAllText(heightProfile,"0.64 0 -0.25 -1");
        using(var home=(Form)Activator.CreateInstance(app,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{null},null)){
            var fields=(NumericUpDown[])app.GetField("measures",Private).GetValue(home);
            Check(((NumericUpDown)app.GetField("scalePercent",Private).GetValue(home)).Value==97.5m,"custom scale survives reopen independently of legacy width");
            Check(fields.Select(f=>f.Value).SequenceEqual(new decimal[]{64,0,-25,100}),"old negative table offset raises player");
            foreach(decimal height in new decimal[]{100,0,-3.5m,2.5m}){
                fields[3].Value=height;
                app.GetMethod("SaveProfile",Private).Invoke(home,null);
                var savedOffsets=File.ReadAllText(heightProfile).Trim().Split(' ').Select(v=>decimal.Parse(v,System.Globalization.CultureInfo.InvariantCulture));
                Check(savedOffsets.SequenceEqual(new decimal[]{.64m,0,-.25m,-height/100m}),"player height sign and unchanged horizontal offsets");
            }
        }
        Console.WriteLine("PASS player height conversion and legacy alignment preservation.");
        var grid = Field<ListView>("grid");
        Check(grid.Items.Count == 22, "all positions");
        var pairs=new[]{new[]{0,6,5},new[]{1,9,6},new[]{7,15,1}};
        foreach(var pair in pairs){
            var a=grid.Items[pair[0]];var b=grid.Items[pair[1]];
            Check(a.SubItems[2].Text==b.SubItems[2].Text && a.SubItems[2].Text.EndsWith("Button "+pair[2]) &&
                a.SubItems[1].Text==b.SubItems[1].Text && a.ForeColor==b.ForeColor,"factory pair "+pair[2]);
            SDL_SetJoystickVirtualButton(pad,pair[2]-1,1);Call("UpdateInputs");
            Check(a.BackColor==PressedRow && b.BackColor==PressedRow,"factory highlights");
            SDL_SetJoystickVirtualButton(pad,pair[2]-1,0);Call("UpdateInputs");
        }
        Check(pairs.Select(x=>grid.Items[x[0]].ForeColor).Distinct().Count()==3,"three factory colors");
        Check(grid.Items[17].SubItems[1].Text=="Unassigned" && grid.Items[17].SubItems[2].Text=="Button 10","R6 available by default");
        Check(grid.Items[2].SubItems[1].Text=="Coin 1" && grid.Items[18].SubItems[1].Text=="Door vol \u2212" && grid.Items[16].SubItems[1].Text=="Unassigned","TL adds credit, R7 lowers door volume and R5 is free");
        foreach(int button in new[]{9,10}){
            SDL_SetJoystickVirtualButton(pad,button,1);Call("UpdateInputs");
            Check((grid.Items[2].BackColor==PressedRow)==(button==10) &&
                (grid.Items[17].BackColor==PressedRow)==(button==9),"independent Menu and R6");
            SDL_SetJoystickVirtualButton(pad,button,0);Call("UpdateInputs");
        }
        Check(grid.Items[5].SubItems[2].Text=="Button 4" && grid.Items[14].SubItems[2].Text=="Button 9","independent spares");
        using(var map=(Form)Activator.CreateInstance(app.GetNestedType("Cabinet",BindingFlags.NonPublic),
            grid,Field<object>("model"),Field<ProgressBar>("travel"))) {
            map.ClientSize=new Size(1420,728);
            Render(map,Path.Combine(dir,"cabinet.png"));
            var hits=(Rectangle[])map.GetType().GetField("hits",Private).GetValue(map);
            for(int i=0;i<hits.Length;i++){
                Check(!hits[i].IsEmpty,"missing cabinet target");
                for(int j=0;j<i;j++)Check(!hits[i].IntersectsWith(hits[j]),"overlapping cabinet targets");
                map.GetType().GetMethod("OnMouseClick",Private).Invoke(map,new object[]{
                    new MouseEventArgs(MouseButtons.Left,1,hits[i].Left+hits[i].Width/2,hits[i].Top+hits[i].Height/2,0)});
                Check(grid.Items[i].Selected,"cabinet target "+i);
            }
            map.GetType().GetMethod("OnMouseClick",Private).Invoke(map,new object[]{new MouseEventArgs(MouseButtons.Left,1,1199,250,0)});
            Check(grid.Items[13].Selected,"map launch selection");
            grid.SelectedIndices.Clear();
        }
        SDL_SetJoystickVirtualButton(pad, 6, 1);
        Call("UpdateInputs");
        Check(grid.Items[12].BackColor == PressedRow, "right Magna");
        SDL_SetJoystickVirtualButton(pad, 6, 0);
        SDL_SetJoystickVirtualHat(pad, 0, 1);
        Call("UpdateInputs");
        Check(grid.Items[13].BackColor == PressedRow, "launch hat");
        SDL_SetJoystickVirtualHat(pad, 0, 0);
        SDL_SetJoystickVirtualAxis(pad, 4, 24576);
        Call("UpdateInputs");
        Check(Field<ProgressBar>("travel").Value == 75, "analog pull");
        SDL_SetJoystickVirtualAxis(pad, 4, 0);
        Call("UpdateInputs");
        Check(Field<ProgressBar>("travel").Value == 0, "release");
        string ini = Path.Combine(dir, @"settings\VPinballX.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(ini));
        string old = "[Input]\r\nMapping.Credit3 = Key;32 | " + id + ";9\r\nDevices = Key;OpenXR\r\nMapping.LeftFlipper = Key;225 | " +
                     "OpenXR;16;o;0.3\r\nMapping.LaunchBall = Key;40 | " +
                     id +
                     (";9\r\nPlungerSensorCount = 1\r\nMapping.Plunger0.Position = " +
                      "OpenXR;23;P;0;-1;1\r\nMapping.Service1 = ") +
                     id + ";256 | Key;36\r\n" +
                     // What VPX 10.9 writes when its default pad layout is accepted for the cabinet,
                     // then an unmanaged button, the other direction of an owned axis and a chord.
                     "Mapping.UIPrev = OpenXR;20;x;-0.900000 | " + id + ";258\r\nMapping.UIIncrease = " + id + ";257\r\n" +
                     "Mapping.LeftStagedFlipper = Key;225 | " + id + ";514;o;0.300000\r\nMapping.RightFlipper = Key;229 | " + id + ";517;o;-0.300000\r\n" +
                     "Mapping.Custom1 = " + id + ";11\r\nMapping.Custom2 = " + id + ";514;x;-0.500000\r\nMapping.Custom3 = " + id + ";4 & Key;3\r\n";
        File.WriteAllText(ini, old);
        // The wizard's one-click defaults: a second, never shown editor saves a cabinet that has no profile,
        // removes VPX's own pad layout, and refuses once a profile exists. Everything it wrote is put back.
        {
            string settings=Path.Combine(dir,"settings");
            var kept=Directory.GetFiles(settings,"*",SearchOption.AllDirectories).ToDictionary(p=>p,p=>File.ReadAllBytes(p));
            var hidden=(Form)Activator.CreateInstance(setup.GetType());
            var ports=(ComboBox)setup.GetType().GetField("devices",Private).GetValue(hidden);
            foreach(object item in devices.Items)ports.Items.Add(item);
            ports.SelectedItem=devices.SelectedItem;
            var save=setup.GetType().GetMethod("SaveSelectedDefaults",Private);
            var first=new object[]{null,false};
            string refused=(string)save.Invoke(hidden,first);
            string written=File.ReadAllText(ini);
            Check(refused==null && (string)first[0]==id && (bool)first[1],"one-click defaults save and report VPX's pad layout");
            Check(Read(written,"Mapping.LeftFlipper").Contains(id+";") && Read(written,"Mapping.Plunger0.Position").StartsWith(id+";516;") &&
                Read(written,"Mapping.Nudge0.AccX").StartsWith(id+";512;") && !Read(written,"Mapping.UIIncrease").Contains(id) &&
                File.Exists(Path.Combine(settings,id+".preset")) && Directory.GetFiles(settings,"*-"+id+".inputs").Length==1 &&
                Directory.GetFiles(settings,"before-controls-*.ini").Length==1,"one-click defaults write buttons, plunger, nudge and a backup");
            var second=new object[]{null,false};
            Check(((string)save.Invoke(hidden,second)).Contains("already has saved buttons") && File.ReadAllText(ini)==written,"one-click defaults leave a saved cabinet alone");
            hidden.Dispose();
            // The whole path, scan included. The virtual pads are not an X-Arcade, so it declines, unless a real
            // cabinet is plugged into this PC: then it must pick that port and save it here, in the test folder.
            var none=new object[]{null,false};
            string answer=(string)setup.GetType().GetMethod("SaveDefaults").Invoke(null,none);
            string real=(string)none[0];
            Check(answer==null?real!=null && real!=id && Directory.GetFiles(settings,"*-"+real+".inputs").Length==1 && Read(File.ReadAllText(ini),"Mapping.LeftFlipper").Contains(real+";")
                :answer.Contains("could not tell") || answer.Contains("No controller"),"one-click defaults need an identified X-Arcade port");
            foreach(string path in Directory.GetFiles(settings,"*",SearchOption.AllDirectories))if(!kept.ContainsKey(path))File.Delete(path);
            foreach(var pair in kept)File.WriteAllBytes(pair.Key,pair.Value);
            Console.WriteLine("PASS one-click X-Arcade defaults"+(answer==null?", including the real cabinet connected to this PC.":". No real cabinet was connected for the scan."));
        }
        using (var b = new Bitmap(setup.Width, setup.Height)) {
            setup.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
            b.Save(Path.Combine(dir, "mapped.png"));
        }
        Call("Apply");
        string text = File.ReadAllText(ini);
        string[] actions = { "LeftFlipper", "RightFlipper", "Credit1",    "Start",
                             "LeftMagna",   "VRUp",         "VRControllerCalibration",   "VRDown",
                             "InGameUI",    "RightMagna",   "LaunchBall", "Service3",
                             "Service2",     "ExitGame",   "CoinDoor" };
        string[] signals = { "4",
                             "5",
                             "10",
                             "7",
                             "2",
                             "0",
                             "1",
                             "514;o;0.500000",
                             "517;o;0.500000",
                             "6",
                             "258",
                             "257",
                             "256",
                             "515;x;-0.500000",
                             "515;o;0.500000" };
        for (int i = 0; i < actions.Length; i++)
            Check(Read(text, "Mapping." + actions[i]).Split('|').Any(x => x.Trim() == id + ";" + signals[i]), actions[i]);
        Check(!Read(text,"Mapping.VolumeUp").Contains(id+";259") && !Read(text,"Mapping.VolumeDown").Contains(id+";257"),"door buttons leave VPX master volume alone");
        Check(Read(text, "Mapping.Credit3") == "Key;32", "retain keyboard Coin 3 only");
        Check(Read(text, "Mapping.Plunger0.Position").StartsWith(id + ";516;P;"), "physical priority");
        Check(Read(text, "Mapping.Plunger1.Position").StartsWith("OpenXR;"), "previous sensor");
        Check(Read(text, "Mapping.LeftFlipper").Contains("OpenXR;16"), "other bindings");
        Check(Read(text, "Mapping.Service1") == "Key;36", "stale conflict");
        Check(Read(text,"Mapping.UIPrev")=="OpenXR;20;x;-0.900000" && Read(text,"Mapping.UIIncrease")=="","VPX default pad buttons on actions outside the list");
        Check(Read(text,"Mapping.LeftStagedFlipper")=="Key;225 | "+id+";4" && Read(text,"Mapping.RightFlipper")=="Key;229 | "+id+";5","VPX default thresholds on owned axes");
        Check(Read(text,"Mapping.Custom1")==id+";11" && Read(text,"Mapping.Custom2")==id+";514;x;-0.500000" && Read(text,"Mapping.Custom3")==id+";4 & Key;3",
            "unmanaged button, other axis direction and chord kept");
        Check(Read(text,"Mapping.Nudge0.Type")=="1" && Read(text,"Mapping.Nudge0.Strength")=="0.6" && Read(text,"Mapping.Nudge0.AccX")==id+";512;A;0.150000;9.806650;0.850000"
            && Read(text,"Mapping.Nudge0.AccY")==id+";513;A;0.150000;-9.806650;0.850000","intent defaults");
        var tune=app.GetNestedType("NudgeTune",BindingFlags.NonPublic);
        var applyTune=tune.GetMethod("Apply");
        // An older saved profile still needs to round-trip through Cabinet Sensor mode.
        var put=app.GetMethod("Put",Static);
        string direct=(string)put.Invoke(null,new object[]{text,"Input","Mapping.Nudge0.Type","2"});
        direct=(string)put.Invoke(null,new object[]{direct,"Input","Mapping.Nudge0.AccX",id+";512;A;0.280000;7.772400;0.347222"});
        direct=(string)put.Invoke(null,new object[]{direct,"Input","Mapping.Nudge0.AccY",id+";513;A;0.280000;-7.772400;0.416667"});
        var editorType=setup.GetType().GetNestedType("NudgeEditor",BindingFlags.NonPublic);
        var initialTune=tune.GetMethod("Load").Invoke(null,new object[]{direct,id});
        using(var genericEditor=(Form)Activator.CreateInstance(editorType,new object[]{initialTune,false})){
            Check(!genericEditor.Controls.OfType<Button>().Any(x=>x.Text=="Ghostie's defaults"),"generic profile omits XR preset");
            var apply=editorType.GetMethod("ApplyMotion");
            var neutralType=apply.GetParameters()[0].ParameterType;
            var settings=neutralType.GetMethod("Parse").Invoke(null,new object[]{"60 83 25 90 60 200"});
            editorType.GetMethod("SetMotion").Invoke(genericEditor,new[]{settings});
            Render(genericEditor,Path.Combine(dir,"generic-before.png"));
            genericEditor.Controls.OfType<Button>().Single(x=>x.Text=="Filter defaults").PerformClick();
            apply.Invoke(genericEditor,new[]{settings});
            Check((string)neutralType.GetMethod("Encode").Invoke(settings,null)=="0 83 25 90 0 0","neutral nudge preserves plunger");
            var unchanged=editorType.GetMethod("Result").Invoke(genericEditor,null);
            Check((string)applyTune.Invoke(unchanged,new object[]{direct,id})==(string)applyTune.Invoke(initialTune,new object[]{direct,id}),"neutral nudge preserves sensor calibration");
            Render(genericEditor,Path.Combine(dir,"generic-neutral.png"));
        }
        // A saved angle is named under the box, which still opens clear with the number greyed.
        var angledTune=tune.GetMethod("Load").Invoke(null,new object[]{app.GetMethod("Put",Static).Invoke(null,new object[]{direct,"Player","PlumbThresholdAngle","2.9"}),id});
        using(var angled=(Form)Activator.CreateInstance(editorType,new object[]{angledTune,true})){
            var box=(CheckBox)editorType.GetField("setPlumb",Private).GetValue(angled);
            var number=(NumericUpDown)editorType.GetField("plumb",Private).GetValue(angled);
            Check(angled.Controls["SavedTilt"].Text=="Saved now: 2.90 degrees. Check the box to change it." && !box.Checked && !number.Enabled && number.Value==2.9m &&
                tune.GetField("PlumbAngle").GetValue(editorType.GetMethod("Result").Invoke(angled,null))==null,"saved tilt angle is named and left alone");
            Render(angled,Path.Combine(dir,"nudge-saved.png"));
        }
        using(var dialog=(Form)Activator.CreateInstance(editorType,new object[]{initialTune,true})){
            Render(dialog,Path.Combine(dir,"nudge-direct.png"));
            CheckBanner(dialog);
            var directResult=editorType.GetMethod("Result").Invoke(dialog,null);
            string directSaved=(string)applyTune.Invoke(directResult,new object[]{direct,id});
            foreach(string key in new[]{"Mapping.Nudge0.Type","Mapping.Nudge0.AccX","Mapping.Nudge0.AccY"})
                Check(Read(directSaved,key)==Read(direct,key),"existing Cabinet Sensor settings "+key);
            Check(!dialog.Controls.OfType<Button>().Any(x=>x.Text=="Previous direct preset"),"retired preset button");
            Check(dialog.Controls.OfType<Button>().Any(x=>x.Text=="Filter defaults"),"XR also offers neutral filters");
            dialog.Controls.OfType<Button>().Single(x=>x.Text=="Ghostie's defaults").PerformClick();
            ((Label)editorType.GetField("peaks").GetValue(dialog)).Text="Now 0/0%    Peak 0/0% (X/Y)";
            editorType.GetMethod("StartPreview").Invoke(dialog,null);
            var sample=editorType.GetMethod("Sample");
            for(int t=0;t<=3000;t+=10){
                for(int axis=0;axis<2;axis++){
                    double dt=t-800-axis*550;
                    int raw=dt<0?0:(int)(30000*Math.Exp(-dt/240)*Math.Sin(dt/42));
                    sample.Invoke(dialog,new object[]{axis,raw,(double)t});
                }
            }
            Render(dialog,Path.Combine(dir,"nudge.png"));
            var tips=(ToolTip)editorType.GetField("tips",Private).GetValue(dialog);
            foreach(Control c in dialog.Controls){
                if(c is NumericUpDown || c is ComboBox || c is CheckBox || c is Button || c.Text.StartsWith("Unit scale") || c.Text.StartsWith("Limit ("))
                    Check(tips.GetToolTip(c).Length>10,"hover help "+c.Text);
                if(c is NumericUpDown)foreach(Control child in c.Controls)
                    Check(tips.GetToolTip(child)==tips.GetToolTip(c),"spinner help");
            }
            var angleField=(NumericUpDown)editorType.GetField("plumb",Private).GetValue(dialog);
            // Reference angles appear on VPX 10.9 only. Elsewhere the help stays short.
            bool angles=(bool)app.GetMethod("Is109",Static).Invoke(null,new object[]{app.GetField("Root",Static).GetValue(null)});
            string tiltTip=tips.GetToolTip(angleField);
            Check(tiltTip.Contains("0.25") && tiltTip.Contains("2.85")==angles && tiltTip.Contains("3.40")==angles &&
                (angles || (tiltTip.Contains("adjust by feel") && tiltTip.Split('\n').Length<=5)),"tilt tuning guidance");
            Check(tips.GetToolTip((Control)editorType.GetField("setPlumb",Private).GetValue(dialog)).Contains("Leave clear"),"tilt save scope");
            // The box opens clear on every visit, so the saved angle is spelled out under it and after a save.
            var savedLine=dialog.Controls["SavedTilt"] as Label;
            var changeBox=(CheckBox)editorType.GetField("setPlumb",Private).GetValue(dialog);
            decimal? loadedAngle=(decimal?)tune.GetField("PlumbAngle").GetValue(initialTune);
            Check(savedLine!=null && savedLine.Text==(loadedAngle.HasValue?"Saved now: "+loadedAngle.Value.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" degrees. Check the box to change it.":"No tilt angle saved yet. Check the box to set one.") && tips.GetToolTip(savedLine).Contains("opens clear"),"saved tilt line");
            Check(changeBox.Text=="Change tilt threshold (degrees)" && changeBox.Right<=angleField.Left && angleField.Right<=savedLine.Right+4 &&
                TextRenderer.MeasureText(changeBox.Text,changeBox.Font).Width+22<=changeBox.Width &&
                TextRenderer.MeasureText(savedLine.Text,savedLine.Font).Width<=savedLine.Width &&
                savedLine.Top>=changeBox.Bottom-2 && savedLine.Bottom<=((Control)dialog.AcceptButton).Top,"tilt row fits");
            var receipt=editorType.GetMethod("TiltReceipt");
            Check((string)receipt.Invoke(null,new object[]{(decimal?)3.5m,(decimal?)2.85m})=="Tilt threshold saved at 3.50 degrees." &&
                (string)receipt.Invoke(null,new object[]{null,(decimal?)2.9m})=="Tilt threshold left at 2.90 degrees." &&
                (string)receipt.Invoke(null,new object[]{null,null})=="Tilt left as VPX has it.","tilt receipt after Save nudge");
            foreach(string pair in new[]{"smoothing|vibration","suppression|10 points","recovery|150 ms"}){
                string[] parts=pair.Split('|');
                var field=(NumericUpDown)editorType.GetField(parts[0],Private).GetValue(dialog);
                var caption=dialog.Controls.Cast<Control>().Single(c=>c.Text==field.AccessibleName);
                Check(tips.GetToolTip(field).Contains(parts[1]) && tips.GetToolTip(field)==tips.GetToolTip(caption),"tuning hint "+parts[0]);
            }
            var limits=(NumericUpDown[])editorType.GetField("limit",Private).GetValue(dialog);
            limits[0].Value=.5m;
            Check(tips.GetToolTip(limits[0]).Contains("59%") &&
                tips.GetToolTip(limits[1]).Contains("100%"),"live per-axis example");
            limits[0].Value=1m;
            Console.WriteLine("PASS nudge help, spinner coverage and per-axis calculations.");
            var result=editorType.GetMethod("Result").Invoke(dialog,null);
            string restored=(string)applyTune.Invoke(result,new object[]{direct,id});
            // The preset's tilt angle is for VPX 10.9. On any other release it leaves tilt as saved.
            Func<string,string> savedAngle=settings=>(string)app.GetMethod("Read",Static).Invoke(null,new object[]{settings,"Player","PlumbThresholdAngle"});
            bool newer=(bool)app.GetMethod("Is109",Static).Invoke(null,new object[]{app.GetField("Root",Static).GetValue(null)});
            var tiltBox=(CheckBox)editorType.GetField("setPlumb",Private).GetValue(dialog);
            Check(newer?tiltBox.Checked && restored.Contains("PlumbThresholdAngle = 3.4") && restored.Contains("SimulatedPlumb = 1")
                :!tiltBox.Checked && savedAngle(restored)==savedAngle(direct),newer?"preset tilt":"preset leaves tilt alone outside VPX 10.9");
            tiltBox.Checked=false;
            var unchanged=editorType.GetMethod("Result").Invoke(dialog,null);
            string customTilt=(string)app.GetMethod("Put",Static).Invoke(null,new object[]{restored,"Player","PlumbThresholdAngle","3.35"});
            Check(((string)applyTune.Invoke(unchanged,new object[]{customTilt,id})).Contains("PlumbThresholdAngle = 3.35"),"preserve existing tilt");
            var preset=tune.GetMethod("Load").Invoke(null,new object[]{restored,id});
            Check(((decimal[])tune.GetField("Dead").GetValue(preset)).SequenceEqual(new decimal[]{18,18}) &&
                ((decimal[])tune.GetField("Scale").GetValue(preset)).SequenceEqual(new decimal[]{9.80665m,-9.80665m}) &&
                ((decimal[])tune.GetField("Limit").GetValue(preset)).SequenceEqual(new decimal[]{1,1}),"playtested nudge axes");
            var applyMotion=editorType.GetMethod("ApplyMotion");
            var motionType=applyMotion.GetParameters()[0].ParameterType;
            var presetFilters=Activator.CreateInstance(motionType,true);
            motionType.GetField("Release").SetValue(presetFilters,83);
            applyMotion.Invoke(dialog,new[]{presetFilters});
            Check(new[]{"Smooth","Suppression","Recovery","Release"}.Select(k=>(int)motionType.GetField(k).GetValue(presetFilters))
                .SequenceEqual(new[]{60,60,200,83}),"playtested filters preserve plunger release");
            foreach(string key in new[]{"Mapping.Plunger0.Position","Mapping.Credit1"})
                Check(Read(restored,key)==Read(text,key),"preset editor "+key);
            // Ghostie's preset now selects X-Arcade Sensor mode: VPX direct mode at the model cabinet weight.
            Check(Read(restored,"Mapping.Nudge0.Type")=="2" && Read(restored,"Mapping.Nudge0.Strength")=="0.8" && Read(restored,"Mapping.Nudge0.CabWeight")=="113" &&
                (int)tune.GetField("Settle").GetValue(result)==50,"preset selects X-Arcade Sensor at 80% strength and 50% settle");
            var sensorType=dialog.Controls.OfType<ComboBox>().Single(c=>c.Items.Contains("Intent Sensor"));
            Check(sensorType.Items.Count==3 && sensorType.SelectedIndex==2 && tips.GetToolTip(sensorType).Contains("X-Arcade tilt sensor"),"X-Arcade Sensor choice and help");
            var settleField=(NumericUpDown)editorType.GetField("settle",Private).GetValue(dialog);
            Check(settleField.Visible && tips.GetToolTip(settleField).Contains("50%"),"cabinet settle help");
            foreach(string pair in new[]{"0|simulated","1|calibrated"}){
                sensorType.SelectedIndex=pair[0]-'0';
                Check(tips.GetToolTip(sensorType).Contains(pair.Substring(2)) && !settleField.Visible &&
                    (int)tune.GetField("Settle").GetValue(editorType.GetMethod("Result").Invoke(dialog,null))==-1,"sensor type help "+pair);
            }
            sensorType.SelectedIndex=2;
            tune.GetField("Strength").SetValue(result,85m);
            ((decimal[])tune.GetField("Dead").GetValue(result))[1]=7m;
            string custom=(string)applyTune.Invoke(result,new object[]{restored,id});
            var reload=tune.GetMethod("Load").Invoke(null,new object[]{custom,id});
            Check((decimal)tune.GetField("Strength").GetValue(reload)==85m && ((decimal[])tune.GetField("Dead").GetValue(reload))[1]==7m,"custom tuning reload");
        }
        Console.WriteLine("PASS banner layout, native intent, Cabinet Sensor settings, editor, independent axes and reload.");
        int samplesSeen=0;
        Action<int,int,double> observe=(axis,raw,time)=>{if(axis==0 && raw==-8192)samplesSeen++;};
        setup.GetType().GetField("preview",Private).SetValue(setup,observe);
        SDL_SetJoystickVirtualAxis(pad,0,-8192);
        SDL_SetJoystickVirtualAxis(pad,1,16384);
        Call("UpdateInputs");
        setup.GetType().GetField("preview",Private).SetValue(setup,null);
        Check(samplesSeen>=2,"preview receives queued SDL axis event and current reading");
        Check(Field<Label>("nudgeReadout").Text.Contains("Now -25/50%    Peak -25/50%"),"raw nudge peaks");
        using(var map=(Form)Activator.CreateInstance(app.GetNestedType("Cabinet",BindingFlags.NonPublic),
            grid,Field<object>("model"),Field<ProgressBar>("travel"))){
            map.GetType().GetField("NudgePeaks").SetValue(map,Field<int[]>("peak"));
            Check((string)map.GetType().GetProperty("NudgeText").GetValue(map,null)=="X -25%    Y 50%","shared map peaks");
        }
        SDL_SetJoystickVirtualAxis(pad,0,0);
        SDL_SetJoystickVirtualAxis(pad,1,0);
        Check(File.ReadAllText(Directory.GetFiles(Path.GetDirectoryName(ini), "before-*.ini").Single()) ==
                  old,
              "backup");
        grid.Items[2].Selected = true;
        Call("Learn");
        Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad, 8, 1);
        Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad, 8, 0);
        Call("UpdateInputs");
        Check(grid.Items[2].SubItems[2].Text.EndsWith("Button 9"), "learn replacement");
        var axes=Field<ComboBox>("pull");
        var show=Field<CheckBox>("showAxes");
        var mainRod=axes.SelectedItem;
        Check(axes.Items.Count==1 && mainRod!=null,"default rod only");
        show.Checked=true;
        Check(axes.Items.Count>1 && axes.SelectedItem==mainRod,"expanded list preserves rod");
        show.Checked=false;
        Call("BeginDetect");
        SDL_SetJoystickVirtualAxis(rod, 0, -30000);
        Call("UpdateInputs");
        SDL_SetJoystickVirtualAxis(rod, 0, 0);
        Call("UpdateInputs");
        Check(Field<CheckBox>("reverse").Checked, "learn negative separate pull");

        var separate=axes.SelectedItem;
        show.Checked=true;show.Checked=false;
        Check(axes.Items.Count==2 && separate!=null && axes.SelectedItem==separate && Field<CheckBox>("reverse").Checked,"keep detected external rod");
        SDL_SetJoystickVirtualAxis(rod,0,-28000);
        Call("UpdateInputs");
        Exception tuningError=null;
        using(var timer=new System.Windows.Forms.Timer{Interval=80}){
            timer.Tick+=(sender,tick)=>{
                var dialog=setup.OwnedForms.FirstOrDefault(f=>f.Visible);
                if(dialog==null)return;
                timer.Stop();
                try{
                    var sliders=dialog.Controls.OfType<NumericUpDown>().ToDictionary(c=>c.AccessibleName);
                    var tips=(ToolTip)dialog.GetType().GetField("tips",Private).GetValue(dialog);
                    foreach(var field in sliders.Values){
                        var label=dialog.Controls.OfType<Label>().Single(c=>c.Text==field.AccessibleName);
                        string fieldHelp=tips.GetToolTip(field);
                        Check(fieldHelp.Length>20 && tips.GetToolTip(label)==fieldHelp && field.Controls.Cast<Control>().All(c=>tips.GetToolTip(c)==fieldHelp),"plunger hover coverage");
                    }
                    sliders["Dead zone (%)"].Value=10;
                    sliders["Travel scale (×)"].Value=1.25m;
                    sliders["Travel limit (%)"].Value=60;
                    Func<string,int> meter=name=>{
                        var bar=dialog.Controls.Cast<Control>().Single(c=>c.AccessibleName==name);
                        return (int)bar.GetType().GetProperty("Value").GetValue(bar,null);
                    };
                    Check(meter("Raw pull")==85 && meter("Mapped travel")==75,"raw and scaled plunger preview");
                    CheckBanner(dialog);
                    using(var image=new Bitmap(dialog.Width,dialog.Height)){
                        dialog.DrawToBitmap(image,new Rectangle(0,0,image.Width,image.Height));
                        image.Save(Path.Combine(dir,"plunger.png"));
                    }
                }catch(Exception ex){tuningError=ex;}
                finally{dialog.DialogResult=DialogResult.OK;}
            };
            timer.Start();
            Call("TunePlunger");
        }
        if(tuningError!=null)throw tuningError;
        string filters=Path.Combine(Path.GetDirectoryName(ini),"input-filters.txt");
        File.WriteAllText(filters,"30 0 0 100 60 180");
        Check(File.ReadAllText(ini)==text,"plunger changes wait for Save all");
        Check(Field<ProgressBar>("travel").Value==75,"cabinet meter uses the draft");
        SDL_SetJoystickVirtualAxis(rod,0,-2000);
        Call("UpdateInputs");
        Check(Field<ProgressBar>("travel").Value==0,"idle movement falls inside the plunger dead zone");
        SDL_SetJoystickVirtualAxis(rod,0,0);
        Call("UpdateInputs");
        Call("Apply");
        Call("Apply");
        text = File.ReadAllText(ini);
        Check(Read(text, "Mapping.Plunger0.Position").EndsWith(";512;P;0.100000;-1.250000;0.600000"),
              "reversed external plunger tuning survives repeated saves");
        Check(File.ReadAllText(filters).Trim()=="30 0 0 100 60 180","plunger draft preserves newer nudge settings");
        Check(Read(text, "PlungerSensorCount") == "2" && Read(text, "NudgeSensorCount") == "1",
              "repeat setup");
        Check(Read(text, "Mapping.VRControllerCalibration").Contains("OpenXR;12 | " + id + ";1"),
              "dock shortcut");
        Check(!Read(text, "Mapping.VRCenter").Contains(id), "no duplicate recenter");
        Check(Read(text, "Mapping.Credit1") == "Key;34 | " + id + ";8", "primary Coin 1 input");
        var merge=app.GetMethod("MergeCabinet",Static);
        string device=Read(text,"Mapping.Plunger0.Position").Split(';')[0];
        string normal="[PlayerVR]\r\nAskToTurnOn = 1\r\n[Input]\r\nMapping.Credit1 = Key;34 | OpenXR;11\r\n";
        string merged=(string)merge.Invoke(null,new object[]{normal,text,id,device});
        Check(Read(merged,"Mapping.Credit1")=="Key;34 | OpenXR;11 | "+id+";8","normal credits");
        Check(Read(merged,"Mapping.Plunger0.Position")==Read(text,"Mapping.Plunger0.Position"),"normal rod");
        var sensor=app.GetMethod("Sensor",Static);
        var putSetting=app.GetMethod("Put",Static);
        string velocity=device+";513;V;0.000000;1.000000;1.000000";
        string withVelocity=(string)putSetting.Invoke(null,new object[]{text,"Input","Mapping.Plunger0.Velocity",velocity});
        string keptVelocity=(string)sensor.Invoke(null,new object[]{withVelocity,device,false,0,true,null});
        Check(Read(keptVelocity,"Mapping.Plunger0.Velocity")==velocity,"existing plunger velocity binding is preserved");
        Check(Read(merged,"Mapping.Nudge0.AccY")==Read(text,"Mapping.Nudge0.AccY"),"normal physical nudge");
        Check(merged.Contains("AskToTurnOn = 1"),"preserve VR detection");
        string again=(string)merge.Invoke(null,new object[]{merged,text,id,device});
        Check(Read(again,"Mapping.Credit1")==Read(merged,"Mapping.Credit1") && Read(again,"PlungerSensorCount")=="1","repeat normal merge");
        string lower = grid.Items[18].SubItems[2].Text;
        Call("Connect");
        SDL_SetJoystickVirtualAxis(rod,0,-28000);
        Call("UpdateInputs");
        Check(Field<ProgressBar>("travel").Value==75,"saved plunger tuning reloads");
        SDL_SetJoystickVirtualAxis(rod,0,0);
        Call("UpdateInputs");
        Check(grid.Items[17].SubItems[1].Text=="Unassigned","R6 still free after save and reload");
        Check(grid.Items[2].SubItems[2].Text.EndsWith("Button 9") && grid.Items[18].SubItems[2].Text == lower,
              "reload separate upper and lower Coin 1 inputs");
        var type=setup.GetType();
        Array rows=Field<Array>("rows");
        var edit=type.GetMethod("SetActions",Private);
        var swap=type.GetMethod("Exchange",Private);
        using(var editor=(Form)Activator.CreateInstance(app.GetNestedType("ActionEditor",BindingFlags.NonPublic),new object[]{rows.GetValue(0)})){
            Render(editor,Path.Combine(dir,"actions.png"));
            editor.GetType().GetMethod("Choose").Invoke(editor,new object[]{new[]{"Pause","Custom1"}});
            string[] picked=(string[])editor.GetType().GetProperty("Result").GetValue(editor,null);
            Check(picked.SequenceEqual(new[]{"Pause","Custom1"}),"multi-action editor");
            var offered=app.GetMethod("OfferedActions",Static);
            string[] newer=(string[])offered.Invoke(null,new object[]{true}),older=(string[])offered.Invoke(null,new object[]{false});
            Check(new[]{"UIPrev","UINext","UIDecrease","UIIncrease"}.All(a=>newer.Contains(a) && !older.Contains(a)) && older.Contains("UILeft"),
                "10.9 list and menu actions offered on 10.9 only");
            // VPX's Xbox 360 layout accepted for both ports of the cabinet.
            string sister=id.Substring(0,11)+(id.Substring(11,4)=="0000"?"ffff":"0000")+id.Substring(15);
            const string stranger="SDLJoy_03007ba65e040000130b000009057801_1";
            string pads="[Input]\r\nDevices = Key;"+id+";"+sister+";"+stranger+"\r\nMapping.UIPrev = OpenXR;20 | "+sister+";258 | "+id+";258\r\n"+
                "Mapping.LeftMagna = Key;224 | "+sister+";4 & Key;3 | "+stranger+";4\r\nPlungerSensorCount = 2\r\nMapping.Plunger1.Position = "+sister+";516;P;0;1;1\r\n"+
                "Mapping.Nudge1.X = "+sister+";512;P;0;1;1\r\nMapping.Nudge1.Strength = 1.0\r\nDevice."+sister+".NoAutoLayout = \r\n";
            var ports=app.GetMethod("OtherPorts",Static);
            Check(((string[])ports.Invoke(null,new object[]{pads,id,id})).SequenceEqual(new[]{sister}),"other cabinet port found, unrelated pad ignored");
            Check(((string[])ports.Invoke(null,new object[]{pads,id,sister})).Length==0,"plunger port is never cleared");
            string padCleared=(string)app.GetMethod("ClearPad",Static).Invoke(null,new object[]{pads,sister});
            Check(Read(padCleared,"Mapping.UIPrev")=="OpenXR;20 | "+id+";258" && Read(padCleared,"Mapping.LeftMagna")=="Key;224 | "+stranger+";4" &&
                Read(padCleared,"Mapping.Plunger1.Position")=="" && Read(padCleared,"Mapping.Nudge1.X")=="" && Read(padCleared,"Mapping.Nudge1.Strength")=="1.0" &&
                Read(padCleared,"Device."+sister+".NoAutoLayout")=="1" && ((string[])ports.Invoke(null,new object[]{padCleared,id,id})).Length==0,
                "other port cleared of buttons, chords and sensors, and VPX told not to offer its layout");
            var stray=app.GetMethod("StrayThresholds",Static);
            Check((bool)stray.Invoke(null,new object[]{"[Input]\r\nMapping.LeftFlipper = "+id+";514;o;-0.300000\r\n",id,rows}) &&
                !(bool)stray.Invoke(null,new object[]{"[Input]\r\nMapping.VRDown = "+id+";514;o;0.500000\r\nMapping.Custom2 = "+id+";514;x;-0.500000\r\n",id,rows}),
                "VPX trigger defaults on the main port detected");
            edit.Invoke(setup,new object[]{2,picked.Concat(new[]{"UIPrev"}).ToArray()});
        }
        edit.Invoke(setup,new object[]{3,new string[0]});
        swap.Invoke(setup,new object[]{12,13});
        string withChord=text.Replace("Mapping.LeftFlipper = ","Mapping.LeftFlipper = "+id+";4 & Key;44 | ");
        File.WriteAllText(ini,withChord);
        Field<ComboBox>("pull").SelectedIndex=-1;
        Call("SaveButtons");
        string changed=File.ReadAllText(ini);
        Check(!Read(changed,"Mapping.Credit1").Contains(id+";256")&&!Read(changed,"Mapping.Credit1").Contains(id+";8"),"R7 stays unassigned");
        Check(Read(changed,"Mapping.Pause").Contains(id+";8")&&Read(changed,"Mapping.Custom1").Contains(id+";8"),"multiple actions");
        Check(Read(changed,"Mapping.UIPrev")=="OpenXR;20;x;-0.900000 | "+id+";8","10.9 list action saved beside another device's");
        Check(!Read(changed,"Mapping.Start").Contains(id),"unassign");
        Check(Read(changed,"Mapping.LaunchBall").Contains(id+";6")&&Read(changed,"Mapping.RightMagna").Contains(id+";258")&&Read(changed,"Mapping.UIDown").Contains(id+";258"),"swap with companions");
        Check(Read(changed,"Mapping.LeftFlipper").Contains(id+";4 & Key;44"),"chord retained");
        foreach(string key in new[]{"Mapping.Plunger0.Position","Mapping.Nudge0.AccX","Mapping.Nudge0.AccY","Mapping.VRControllerCalibration"})
            Check(Read(changed,key)==Read(text,key),"buttons-only preserved "+key);
        Call("Connect");
        Check(grid.Items[2].SubItems[1].Text=="Pause +" && grid.Items[3].SubItems[1].Text=="Unassigned" &&
            grid.Items[12].SubItems[1].Text=="Launch ball","reopen custom actions");
        grid.SelectedIndices.Clear();grid.Items[5].Selected=true;
        Call("Learn");Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad,3,1);Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad,3,0);Call("UpdateInputs");
        edit.Invoke(setup,new object[]{5,new[]{"ExtraBall"}});
        Call("SaveButtons");Call("Connect");
        Check(grid.Items[5].SubItems[1].Text=="Extra ball" && grid.Items[5].SubItems[2].Text=="Button 4","extra position learned and retained");
        // VPX 10.9.0 RC2 moved this action's default key from B (5) to 2 (31).
        Check(Read(File.ReadAllText(ini),"Mapping.ExtraBall").StartsWith("Key;31 | "),"extra ball keeps the VPX default key 2");
        // Simulate an unidentified position to exercise the fallback learning shortcut.
        var spare=grid.Items[6].Tag;
        spare.GetType().GetField("Shared").SetValue(spare,"");
        Call("RefreshLabels");
        using(var timer=new System.Windows.Forms.Timer{Interval=80}){
            timer.Tick+=(sender,tick)=>{
                var map=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.GetType().Name=="Cabinet");
                if(map==null)return;
                timer.Stop();
                map.Opacity=0;map.ClientSize=new Size(1420,728);map.Refresh();
                map.GetType().GetMethod("OnMouseClick",Private).Invoke(map,new object[]{
                    new MouseEventArgs(MouseButtons.Left,1,531,250,0)});
                if(map.Visible)map.Close();
            };
            timer.Start();
            var button=(Button)setup.Controls.Find("LiveMap",true).Single();
            typeof(Control).GetMethod("OnClick",Private).Invoke(button,new object[]{EventArgs.Empty});
        }
        Check(Field<int>("learning")==6,"orange map click starts learning L3");
        Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad,3,1);Call("UpdateInputs");
        Call("UpdateInputs");
        Check(grid.Items[5].BackColor==PressedRow && grid.Items[6].BackColor==PressedRow,"linked lights");
        SDL_SetJoystickVirtualButton(pad,3,0);Call("UpdateInputs");
        Call("SaveButtons");Call("Connect");
        Check(grid.Items[6].SubItems[2].Text.StartsWith("Link A") && grid.Items[6].SubItems[1].Text=="Extra ball","shared persists");
        edit.Invoke(setup,new object[]{6,new[]{"Pause"}});
        Check(grid.Items[5].SubItems[1].Text==grid.Items[6].SubItems[1].Text && grid.Items[5].SubItems[1].Text!="Extra ball","linked edit");
        grid.SelectedIndices.Clear();grid.Items[9].Selected=true;
        Call("Learn");Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad,4,1);Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad,4,0);Call("UpdateInputs");
        Check(grid.Items[9].SubItems[2].Text.StartsWith("Link ") &&
            grid.Items[9].ForeColor==grid.Items[0].ForeColor &&
            grid.Items[5].ForeColor==grid.Items[6].ForeColor &&
            grid.Items[5].ForeColor!=grid.Items[9].ForeColor,"two distinct link colors");
        using(var map=(Form)Activator.CreateInstance(app.GetNestedType("Cabinet",BindingFlags.NonPublic),
            grid,Field<object>("model"),Field<ProgressBar>("travel"))){
            map.ClientSize=new Size(1420,728);
            Render(map,Path.Combine(dir,"linked-example.png"));
        }
        string saved=File.ReadAllText(ini);
        var inputFile=Directory.GetFiles(Path.GetDirectoryName(ini),"*.inputs").Single();
        grid.SelectedIndices.Clear();grid.Items[5].Selected=true;
        Call("Learn");Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad,10,1);Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(pad,10,0);Call("UpdateInputs");
        bool blocked=false;
        using(var hold=File.Open(inputFile,FileMode.Open,FileAccess.Read,FileShare.Read)){
            try{Call("SaveButtons");}catch(TargetInvocationException){blocked=true;}
        }
        Check(blocked&&File.ReadAllText(ini)==saved,"rollback on locked signals file");
        Console.WriteLine("PASS extra learned position and rollback after a blocked profile write.");
        Console.WriteLine("PASS multi-action editor, swap, clear, chord retention, buttons-only save without rod and reopen.");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(ini),"cabinet-mode.txt"),"generic");
        devices.SelectedItem=devices.Items.Cast<object>().Single(item=>(uint)item.GetType().GetField("Number").GetValue(item)==extra);
        Call("Connect");
        Check(grid.Items.Count==40 && !Field<CheckBox>("analog").Enabled,"generic single-axis controller");
        grid.Items[0].Selected=true;
        Call("Learn");Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(rod,0,1);Call("UpdateInputs");
        SDL_SetJoystickVirtualButton(rod,0,0);Call("UpdateInputs");
        edit.Invoke(setup,new object[]{0,new[]{"LeftFlipper"}});
        Call("SaveButtons");Call("Connect");
        Check(grid.Items[0].SubItems[2].Text=="Button 1" && grid.Items[0].SubItems[1].Text.Contains("Left"),"generic reload");
        Console.WriteLine("PASS generic learning, buttons-only save and reload on a single-axis device.");
        setup.Dispose();
        SDL_CloseJoystick(pad);
        SDL_CloseJoystick(rod);
        SDL_DetachVirtualJoystick(main);
        SDL_DetachVirtualJoystick(extra);
        sdl.GetMethod("Stop").Invoke(null, null);
        Console.WriteLine("PASS purple assignments, live buttons, physical travel, independent reversed " +
                          "plunger, nudge, backup, remap, repeat and DockAlign shortcut.");
    }
}



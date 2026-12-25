using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Windows.Forms;

sealed partial class DockAlign : Form {
    const string Layer = "XR_APILAYER_LOCAL_dock_align";
    static readonly string Home = Path.GetDirectoryName(typeof(DockAlign).Assembly.Location);
    static readonly string Data = Path.Combine(Home, "settings");
    static readonly string FolderFile = Path.Combine(Data, "vpx-folder.txt");
    // Existing profiles prefer the last plugin installation over the old manual path.
    static string LaunchFile {get{return Path.Combine(Data,"launch-folder.txt");}}
    static string PlayerFolder(string automatic,string manual) {
        foreach(string file in new[]{LaunchFile,automatic,manual}){
            if(!File.Exists(file))continue;
            string folder=File.ReadAllText(file).Trim();
            if(folder.Length!=0)return folder;
        }
        return @"C:\vPinball\VisualPinball";
    }
    static string Root = PlayerFolder(AutoFile,FolderFile);
    const string PlayerExe="VPinballX_BGFX64.exe";
    static string PlayersFile {get{return Path.Combine(Data,"players.txt");}}
    static string[] KnownPlayers(){
        var folders=new System.Collections.Generic.List<string>{Root};
        foreach(string file in new[]{PlayersFile,AutoFile,FolderFile})
            if(File.Exists(file))folders.AddRange(File.ReadAllLines(file));
        // Recover existing links beside a portable DockAlign installation.
        // Only offer executables whose plugin already points to this copy.
        var parent=Directory.GetParent(Home);
        if(parent!=null && parent.Parent!=null){
            try{
                foreach(string dir in Directory.EnumerateDirectories(parent.FullName)){
                    if(!File.Exists(Path.Combine(dir,PlayerExe)))continue;
                    string link=Path.Combine(dir,"plugins","DockAlign","home.bin");
                    try{
                        if(File.Exists(link) && String.Equals(Encoding.Unicode.GetString(File.ReadAllBytes(link)),Home,StringComparison.OrdinalIgnoreCase))
                            folders.Add(dir);
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return folders.Select(x=>x.Trim()).Where(x=>x.Length>0 && Path.IsPathRooted(x))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    static event Action PlayerChanged;
    static void RememberPlayer(string folder){
        Directory.CreateDirectory(Data);
        var paths=new[]{folder}.Concat(KnownPlayers()).Distinct(StringComparer.OrdinalIgnoreCase);
        Write(PlayersFile,String.Join(Environment.NewLine,paths));
        Write(LaunchFile,folder);
        Root=folder;
        if(PlayerChanged!=null)PlayerChanged();
    }
    static string PlayerLabel(string folder){
        string exe=Path.Combine(folder,PlayerExe);
        if(!File.Exists(exe))return "Missing   /   "+folder;
        var v=FileVersionInfo.GetVersionInfo(exe);
        string version=v.FileMajorPart==0?(Is109(folder)?"10.9 standalone":"BGFX"):v.FileVersion;
        return "VPX "+version+"   /   "+Path.GetFileName(folder);
    }
    static ProcessStartInfo NativeStart(string folder){
        string exe=Path.Combine(folder,PlayerExe);
        if(Compatibility(exe,0)==0)throw new IOException("Choose a supported VPX BGFX executable with Add VPX.");
        // No table, private INI, forced VR mode or injected layer. VPX owns startup.
        return new ProcessStartInfo(exe){WorkingDirectory=folder,UseShellExecute=false};
    }
    Button AddPlayerPicker(WrapTip tips,Action showState){
        var picker=new ComboBox{Name="PlayerPicker",AccessibleName="VPX installation",
            DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=540};
        picker.SetBounds(24,104,301,30);
        Controls.Add(picker);
        var add=new Button();
        Add(add,"Add VPX...",335,98,99,38);
        var launch=new Button{Font=new Font(Font,FontStyle.Bold)};
        Add(launch,"Launch VPX",444,98,120,38);
        tips.SetToolTip(add,"Remember another VPX installation. Use Automatic alignment to link its plugin.");
        tips.SetToolTip(launch,"Open the selected VPX with its normal settings. VPX 10.9 standalone opens its games list.");
        string[] paths=null;
        bool updating=false;
        Action refresh=()=>{
            updating=true;
            try{
                var next=KnownPlayers().Where(x=>x==Root || File.Exists(Path.Combine(x,PlayerExe)))
                    .OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
                if(paths==null || !paths.SequenceEqual(next)){
                    paths=next;
                    picker.Items.Clear();
                    foreach(string dir in paths){
                        bool duplicate=paths.Count(x=>String.Equals(Path.GetFileName(x),Path.GetFileName(dir),StringComparison.OrdinalIgnoreCase))>1;
                        picker.Items.Add(PlayerLabel(dir)+(duplicate?"   /   "+dir:""));
                    }
                }
                picker.SelectedIndex=Array.IndexOf(paths,Root);
                tips.SetToolTip(picker,Root);
                showState();
            }finally{updating=false;}
        };
        Action changed=()=>{
            Say(SelectedLinked()?"Selected "+Root:"Selected "+Root+". Open Automatic alignment to link this installation.");
        };
        picker.SelectedIndexChanged+=(s,e)=>{
            if(updating || picker.SelectedIndex<0)return;
            Try(()=>{SelectPlayerFolder(paths[picker.SelectedIndex]);changed();});
            if(picker.SelectedIndex!=Array.IndexOf(paths,Root))refresh();
        };
        add.Click+=(s,e)=>Try(()=>{
            using(var dialog=new OpenFileDialog{Title="Choose VPX",Filter="VPX BGFX|"+PlayerExe,
                InitialDirectory=Directory.Exists(Root)?Root:Home}){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(!String.Equals(Path.GetFileName(dialog.FileName),PlayerExe,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Choose "+PlayerExe+".");
                SelectPlayerFolder(Path.GetDirectoryName(dialog.FileName));
                changed();
            }
        });
        launch.Click+=(s,e)=>Try(()=>{
            CheckLaunch();
            using(var player=Process.Start(NativeStart(Root)))Say("Opened "+PlayerLabel(Root)+" with its normal VPX settings.");
        });
        browse.EnabledChanged+=(s,e)=>picker.Enabled=add.Enabled=launch.Enabled=browse.Enabled;
        PlayerChanged+=refresh;
        Disposed+=(s,e)=>PlayerChanged-=refresh;
        refresh();
        return launch;
    }
    static readonly string Profile = Path.Combine(Data, "cabinet.txt");
    static readonly string Log = Path.Combine(Data, "alignment.log");
    static readonly string Last = Path.Combine(Data, "last-table.txt");
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    // VPX settings may mix legacy Windows bytes and UTF-8. Only edit ASCII keys.
    static readonly Encoding Bytes = Encoding.GetEncoding(28591);
    readonly NumericUpDown scalePercent=new NumericUpDown { Minimum=10, Maximum=200, DecimalPlaces=1,
        Increment=1, TextAlign=HorizontalAlignment.Right, AccessibleName="Table scale percent" };
    static decimal ScalePercent(string data) {
        string file=Path.Combine(data,"scale-percent.txt");
        if(!File.Exists(file))return 100m;
        decimal value;
        if(!decimal.TryParse(File.ReadAllText(file).Trim(),NumberStyles.AllowDecimalPoint,Inv,out value) || value<10 || value>200)
            throw new InvalidDataException("Table scale must be between 10 and 200 percent. Remove scale-percent.txt to restore 100%.");
        return value;
    }
    readonly NumericUpDown[] measures = new NumericUpDown[4];
    readonly Label status = new Label();
    readonly Label table = new Label();
    readonly Button play = new Button();
    readonly Button browse = new Button();
    readonly Button controls = new Button();
    readonly Timer timer = new Timer();
    Process game;
    string selected, lastMessage;

    static string Hash(byte[] bytes) {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes))
            .Replace("-", "");
    }

    static string Read(string text, string section, string key) {
        string bom=Bytes.GetString(Encoding.UTF8.GetPreamble());
        if(text.StartsWith(bom,StringComparison.Ordinal))text=text.Substring(bom.Length);
        bool inside = false;
        foreach (string raw in text.Split('\n')) {
            string line = raw.Trim();
            if (line.StartsWith("["))
                inside = line.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase);
            if (inside && line.StartsWith(key, StringComparison.OrdinalIgnoreCase) &&
                line.Substring(key.Length).TrimStart().StartsWith("="))
                return line.Substring(line.IndexOf('=') + 1).Trim();
        }
        return "";
    }

    static string Put(string text, string section, string key, string value) {
        var lines = Regex.Split(text.TrimEnd(), "\r?\n").ToList();
        int at =
            lines.FindIndex(s => s.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase));
        if (at < 0) {
            lines.Add("[" + section + "]");
            at = lines.Count - 1;
        }
        int end = at + 1;
        while (end < lines.Count && !lines[end].TrimStart().StartsWith("[")) {
            if (Regex.IsMatch(lines[end], @"^\s*" + Regex.Escape(key) + @"\s*=", RegexOptions.IgnoreCase))
                lines.RemoveAt(end);
            else
                end++;
        }
        lines.Insert(end, key + " = " + value);
        return String.Join("\r\n", lines) + "\r\n";
    }

    static void Write(string path, string text, Encoding encoding = null) {
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tmp, text, encoding ?? Utf8);
        if (File.Exists(path))
            File.Replace(tmp, path, null);
        else
            File.Move(tmp, path);
    }

    static string Prepare(string text, string width, bool global) {
        string bom = Bytes.GetString(Encoding.UTF8.GetPreamble());
        bool marked = text.StartsWith(bom, StringComparison.Ordinal);
        if (marked)
            text = text.Substring(bom.Length);
        if(!global)text = Put(text, "Player", "LockbarWidth", width);
        text = Put(text, "PlayerVR", "AskToTurnOn", "0");
        text=AlignmentSettings(text,Is109(Root));
        const string key = "Mapping.VRControllerCalibration";
        string binding = Read(text, "Input", key);
        if (global || binding.Length > 0) {
            if (!binding.Split('|').Any(x => x.Trim() == "OpenXR;12"))
                binding = "OpenXR;12" + (binding.Length == 0 ? "" : " | " + binding);
            text = Put(text, "Input", key, binding);
        }
        CheckAlignmentBinding(text);
        return marked ? bom + text : text;
    }

    static void CheckAlignmentBinding(string text) {
        foreach (string line in text.Split('\n')) {
            if (Regex.IsMatch(line, @"^\s*Mapping\.", RegexOptions.IgnoreCase) &&
                !line.Split('=')[0].Trim().Equals("Mapping.VRControllerCalibration", StringComparison.OrdinalIgnoreCase) &&
                Regex.IsMatch(line, @"OpenXR;12(?!\d)", RegexOptions.IgnoreCase))
                throw new Exception(
                    "The left stick click is also assigned to " + line.Split('=')[0] +
                    ". Reserve it for controller alignment in VPX.");
        }
    }

    static ProcessStartInfo Configure(string path, string data, string width) {
        string exe = Path.Combine(Root, "VPinballX_BGFX64.exe");
        int build=RequireBuild(exe);
        if (!File.Exists(path) || !Path.GetExtension(path).Equals(".vpx", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Choose an existing VPX table.");
        string layers = Path.Combine(Home, "layer");
        foreach (string file in new[] { "DockAlign.json", "DockAlign.dll" })
            if (!File.Exists(Path.Combine(layers, file)))
                throw new Exception("Missing layer file " + file + ". Keep the DockAlign folder together.");
        string playerData=PlayerData(data,Is109(Root));
        Directory.CreateDirectory(playerData);
        string ini = Path.Combine(playerData, "VPinballX.ini");
        string local = Path.Combine(
            playerData, Hash(Encoding.UTF8.GetBytes(path.ToUpperInvariant())).Substring(0, 20) + ".ini");
        string side = Path.ChangeExtension(path, ".ini");
        var folder = new DirectoryInfo(Path.GetDirectoryName(path));
        if (!File.Exists(side))
            side = Path.Combine(folder.FullName, folder.Name + ".ini");
        string normal = new[] { Normal, Path.Combine(Root, "VPinballX.ini") }.FirstOrDefault(File.Exists);
        width=(TableWidth(path)*ScalePercent(data)/100m).ToString("0.######",Inv);
        var shared = new LaunchProfile(ini, normal, width, true);
        var tableProfile = new LaunchProfile(local, File.Exists(side) ? side : null, width, false);
        shared.Check();
        tableProfile.Check();
        shared.Save();
        tableProfile.Save();
        var start = new ProcessStartInfo(exe, "-Ini \"" + ini + "\" -TableIni \"" + local + "\" -Play \"" +
                                                  path + "\"");
        start.UseShellExecute = false;
        start.WorkingDirectory = Root;
        var env = start.EnvironmentVariables;
        if(build==3)env["DOCKALIGN_TRIAL"]="1";else env.Remove("DOCKALIGN_TRIAL");
        // A separate B2S window can own keyboard focus during VR play.
        env["SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS"] = "1";
        env["XR_API_LAYER_PATH"] = layers + (env.ContainsKey("XR_API_LAYER_PATH") ? ";" + env["XR_API_LAYER_PATH"] : "");
        env["XR_ENABLE_API_LAYERS"] = Layer + (env.ContainsKey("XR_ENABLE_API_LAYERS") ? ";" + env["XR_ENABLE_API_LAYERS"] : "");
        if(Is109(Root))env["DOCKALIGN_VPX109"]="1";else env.Remove("DOCKALIGN_VPX109");
        env["DOCKALIGN_INPUT_INI"]=ini;
        env["DOCKALIGN_PRIVATE_CAPTURE"]="1";
        env["DOCKALIGN_TABLE"]=Path.GetFullPath(path);
        env["DOCKALIGN_PROFILE"] = Path.Combine(data, "cabinet.txt");
        env["DOCKALIGN_LOG"] = Path.Combine(data, "alignment.log");
        env["DISABLE_XR_APILAYER_VIRTUALDESKTOP_OCULUS_COMPATIBILITY"] = "1";
        return start;
    }

    void Add(Control c, string title, int x, int y, int w, int h) {
        c.Text = title;
        c.SetBounds(x, y, w, h);
        Controls.Add(c);
    }
    void Say(string text) { status.Text = text; }
    // The native profile stores table elevation in metres. Raising the player
    // lowers the table by the same distance. Keep existing profiles compatible.
    static decimal DisplayCentimetresPerMetre(int index){return index==3?-100m:100m;}
    void SaveProfile(){SaveFields();}
    void Pick() {
        using (var dialog = new OpenFileDialog()) {
            dialog.Filter = "Visual Pinball tables (*.vpx)|*.vpx";
            dialog.InitialDirectory =
                File.Exists(selected) ? Path.GetDirectoryName(selected) : Path.Combine(Root, "VR Tables");
            if (dialog.ShowDialog(this) == DialogResult.OK)
                SelectTable(dialog.FileName);
        }
    }
    void SelectTable(string path) {
        selected = path;
        table.Text = Path.GetFileName(path);
        RefreshTable();
    }
    static bool ReadWheelReturn(){
        string file=Path.Combine(Data,"wheel-return.txt");
        if(!File.Exists(file))return true;
        return File.ReadAllText(file).Trim()!="0";
    }
    static void SetWheelReturn(bool on){
        Directory.CreateDirectory(Data);
        Write(Path.Combine(Data,"wheel-return.txt"),on?"1":"0");
    }
    static bool ShouldReturnToFrontend(bool standalone,int exitCode,bool sessionStarted,bool returnEnabled,bool cliLaunch){
        return standalone && returnEnabled && !cliLaunch && exitCode==0 && sessionStarted;
    }
    static bool ReadWheelCabinet(string folder=null){
        if(GenericMode)return false;
        string target=folder??Root;
        if(Is109(target) && LinkedTo(target)){
            string ini=GlobalProfile(true);
            if(File.Exists(ini)){
                string v=Read(File.ReadAllText(ini,Bytes),"Plugin.DockAlign","ShowCabinetInWheel");
                if(v!="")return v=="1" || v.Equals("true",StringComparison.OrdinalIgnoreCase);
            }
        }
        string cabFile=Path.Combine(Data,"wheel-cabinet.txt");
        if(File.Exists(cabFile)){
            string[] tokens=File.ReadAllText(cabFile).Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            if(tokens.Length>0)return tokens[0]=="1";
        }
        return true;
    }
    static void SetWheelCabinet(bool on,string folder=null){
        Directory.CreateDirectory(Data);
        string cabFile=Path.Combine(Data,"wheel-cabinet.txt");
        string[] cabTokens=File.Exists(cabFile)?File.ReadAllText(cabFile).Split((char[])null,StringSplitOptions.RemoveEmptyEntries):new string[0];
        string cabTail=cabTokens.Length>=2?" "+String.Join(" ",cabTokens.Skip(1)):"";
        bool effective=on && !GenericMode;
        Write(cabFile,(effective?"1":"0")+cabTail);
        if(effective && (Is109(Root) || !File.Exists(Path.Combine(Data,"wheel-labels.txt"))))ExportWheelLabels();
        string target=folder??Root;
        if(Is109(target) && LinkedTo(target)){
            string ini=GlobalProfile(true);
            if(File.Exists(ini) && !Process.GetProcesses().Any(p=>p.ProcessName.StartsWith("VPinballX",StringComparison.OrdinalIgnoreCase)&&!SeparateLegacyLauncher(p))){
                string old=File.ReadAllText(ini,Bytes);
                bool hasKey=Read(old,"Plugin.DockAlign","ShowCabinetInWheel")!="";
                if(!GenericMode || hasKey){
                    string next=Put(old,"Plugin.DockAlign","ShowCabinetInWheel",effective?"1":"0");
                    CommitNormal(ini,old,next);
                }
            }
        }
    }
    static decimal[] ReadCabinetTrim(){
        string cabFile=Path.Combine(Data,"wheel-cabinet.txt");
        var trim=new decimal[]{0m,0m,0m,0m};
        if(!File.Exists(cabFile))return trim;
        string[] tokens=File.ReadAllText(cabFile).Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        if(tokens.Length>=5){
            for(int i=0;i<4;i++){
                decimal v;
                if(decimal.TryParse(tokens[i+1],NumberStyles.Float,Inv,out v))
                    trim[i]=i<3?Math.Max(-50m,Math.Min(50m,v*100m)):Math.Max(-45m,Math.Min(45m,v));
            }
        }
        return trim;
    }
    static int ReadCabinetOpacity(){
        string cabFile=Path.Combine(Data,"wheel-cabinet.txt");
        if(!File.Exists(cabFile))return 100;
        string[] tokens=File.ReadAllText(cabFile).Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        decimal op;
        if(tokens.Length>=6 && decimal.TryParse(tokens[5],NumberStyles.Float,Inv,out op)){
            int pct=(int)Math.Round(op*100m);
            return Math.Max(15,Math.Min(100,pct));
        }
        return 100;
    }
    static bool ReadCabinetStand(){
        string cabFile=Path.Combine(Data,"wheel-cabinet.txt");
        if(!File.Exists(cabFile))return false;
        string[] tokens=File.ReadAllText(cabFile).Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        return tokens.Length>=7 && tokens[6]=="1";
    }
    static void SaveCabinetTrim(bool enabled,decimal[] trim,int opacityPct=100,bool showStand=false){
        Directory.CreateDirectory(Data);
        string cabFile=Path.Combine(Data,"wheel-cabinet.txt");
        decimal op=Math.Max(15,Math.Min(100,opacityPct))/100m;
        string tail=String.Format(Inv," {0:F4} {1:F4} {2:F4} {3:F2} {4:F2} {5}",
            trim[0]/100m,trim[1]/100m,trim[2]/100m,trim[3],op,showStand?"1":"0");
        Write(cabFile,(enabled && !GenericMode?"1":"0")+tail);
    }
    bool EditCabinetTrim(IWin32Window owner,decimal[] trim,ref int opacityPct,ref bool showStand){
        using(var f=new Form{Text=Brand+"   /   Cabinet trim & display",Font=Font,ClientSize=new Size(460,410),
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false,MaximizeBox=false,AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96)}){
            string[] labels={"Right (cm)","Forward (cm)","Height (cm)","Yaw (deg)"};
            var boxes=new NumericUpDown[4];
            for(int i=0;i<4;i++){
                f.Controls.Add(new Label{Text=labels[i],Bounds=new Rectangle(22,22+i*42,190,28)});
                var n=new NumericUpDown{Minimum=i<3?-50: -45,Maximum=i<3?50:45,DecimalPlaces=1,Increment=0.5m,
                    Value=trim[i],TextAlign=HorizontalAlignment.Right,Bounds=new Rectangle(285,18+i*42,145,30)};
                f.Controls.Add(n);
                boxes[i]=n;
            }
            f.Controls.Add(new Label{Text="Cabinet opacity (%)",Bounds=new Rectangle(22,194,210,28)});
            var opBox=new NumericUpDown{Name="CabinetOpacity",Minimum=15,Maximum=100,Increment=5,
                Value=Math.Max(15,Math.Min(100,opacityPct)),TextAlign=HorizontalAlignment.Right,Bounds=new Rectangle(285,190,145,30)};
            f.Controls.Add(opBox);
            var standBox=new CheckBox{Name="CabinetShowStand",Text="Show pedestal stand in VR (console-only by default)",
                Checked=showStand,Bounds=new Rectangle(22,236,412,32)};
            f.Controls.Add(standBox);
            f.Controls.Add(new Label{ForeColor=Muted,Text="Negative Forward moves the virtual cabinet closer to you. Lower opacity lets more passthrough show through.",Bounds=new Rectangle(22,278,414,48)});
            var reset=new Button{Text="Reset",Bounds=new Rectangle(22,352,100,36)};
            var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(206,352,106,36)};
            var save=new Button{Text="Save",DialogResult=DialogResult.OK,Bounds=new Rectangle(322,352,108,36)};
            reset.Click+=(s,e)=>{foreach(var b in boxes)b.Value=0m;opBox.Value=100m;standBox.Checked=false;};
            f.Controls.AddRange(new Control[]{reset,cancel,save});
            f.AcceptButton=save;f.CancelButton=cancel;
            Style(f,save);
            if(f.ShowDialog(owner)!=DialogResult.OK)return false;
            for(int i=0;i<4;i++)trim[i]=boxes[i].Value;
            opacityPct=(int)opBox.Value;
            showStand=standBox.Checked;
            return true;
        }
    }
    void WheelOptions(){
        string file=Path.Combine(Data,"wheel-lift.txt");
        // A file from before the size setting holds a height alone and keeps the 140% it had.
        string[] values=(File.Exists(file)?File.ReadAllText(file):"40 160").Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        int cm=40,percent=140;
        bool enabled=values.Length>0 && int.TryParse(values[0],out cm) && cm>=-100 && cm<=150 &&
            (values.Length==1 || int.TryParse(values[1],out percent)) && percent>=50 && percent<=200;
        bool cabChecked=ReadWheelCabinet();
        decimal[] draftTrim=null;
        int draftOpacity=ReadCabinetOpacity();
        bool draftStand=ReadCabinetStand();
        bool draftDisplayEdited=false;
        bool retChecked=ReadWheelReturn();
        using(var f=new Form{Text=Brand+"   /   VPX 10.9 VR wheel",Font=Font,ClientSize=new Size(510,450),
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false,MaximizeBox=false,AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96)}){
            var single=new CheckBox{Name="WheelOnePress",Text="Lock the games list after one alignment press",Checked=enabled,Bounds=new Rectangle(20,16,470,32)};
            var height=new NumericUpDown{Minimum=-100,Maximum=150,Value=enabled?cm:40,Enabled=enabled,
                AccessibleName="Extra wheel height in centimetres",Bounds=new Rectangle(336,62,145,30)};
            var size=new NumericUpDown{Name="WheelSize",Minimum=50,Maximum=200,Value=enabled?percent:160,Enabled=enabled,
                AccessibleName="Wheel size in percent",Bounds=new Rectangle(336,106,145,30)};
            var cabinet=new CheckBox{Name="WheelCabinet",Text="Always show X-Arcade in the VR games list",
                Checked=cabChecked,Enabled=!GenericMode,Bounds=new Rectangle(20,150,340,32)};
            var trimBtn=new Button{Name="WheelCabinetTrim",Text="Cabinet trim...",Enabled=!GenericMode && cabChecked,
                Bounds=new Rectangle(366,148,116,32)};
            var returnFrontend=new CheckBox{Name="WheelReturnToFrontend",Text="Reopen the games list after Save and play in VR",
                Checked=retChecked,Bounds=new Rectangle(20,190,470,32)};
            single.CheckedChanged+=(s,e)=>{
                height.Enabled=size.Enabled=single.Checked;
            };
            cabinet.CheckedChanged+=(s,e)=>trimBtn.Enabled=!GenericMode && cabinet.Checked;
            trimBtn.Click+=(s,e)=>Try(()=>{if(draftTrim==null)draftTrim=ReadCabinetTrim();if(EditCabinetTrim(f,draftTrim,ref draftOpacity,ref draftStand))draftDisplayEdited=true;});
            var save=new Button{Text="Save",DialogResult=DialogResult.OK,Bounds=new Rectangle(362,396,120,36)};
            var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(230,396,120,36)};
            f.Controls.AddRange(new Control[]{single,height,size,cabinet,trimBtn,returnFrontend,save,cancel,
                new Label{Text="Raise wheel center (cm)",Bounds=new Rectangle(22,65,290,28)},
                new Label{Text="Wheel size (%)",Bounds=new Rectangle(22,109,290,28)},
                new Label{Text="Start with 40 cm and 160%. Use 0 cm and 100% for VPX’s usual size and height. Dock both controllers and align the list once. Keep VPX open between games. Align again if the room moves.\n\nOn the X-Arcade, L2 shows in-game controls. Press again for menu labels. R7 selects a random table. Leave L2 unassigned in VPX to use its shortcut. R8 shows favorites only. Hold it to add or remove a table.",Bounds=new Rectangle(22,232,462,152)}});
            f.AcceptButton=save;f.CancelButton=cancel;
            Style(f,save);
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            if(!GenericMode && Is109(Root) && LinkedTo(Root) && AnyPlayerRunning() && cabChecked!=cabinet.Checked)
                throw new IOException("Close VPX before changing cabinet visibility here, or use the DockAlign setting inside VPX.");
            Directory.CreateDirectory(Data);
            Write(file,single.Checked?height.Value.ToString("0",Inv)+" "+size.Value.ToString("0",Inv):"native");
            if(!GenericMode){
                if(draftTrim!=null || draftDisplayEdited)SaveCabinetTrim(cabinet.Checked,draftTrim??ReadCabinetTrim(),draftOpacity,draftStand);
                SetWheelCabinet(cabinet.Checked);
            }
            SetWheelReturn(returnFrontend.Checked);
            Say("VR wheel settings saved. Reopen the VPX 10.9 wheel to apply.");
        }
    }
    static bool AnyPlayerRunning(){
        var running=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(PlayerExe));
        foreach(var process in running)process.Dispose();
        return running.Length!=0;
    }
    static void CheckLaunch(){
        if(AnyPlayerRunning())
            throw new IOException("VPX is already open. Exit it before starting another session so it can save the current position.");
    }
    bool launchedViaCli;
    bool returningToFrontend;
    string launchedFolder;
    int launchedPid;
    int returnDeadline;
    void Launch() {
        CheckLaunch();
        if (!FindPlayer()) return;
        if (!File.Exists(selected))
            Pick();
        if (!File.Exists(selected))
            return;
        SaveProfile();
        ProcessStartInfo start;
        try { start = Configure(selected, Data, measures[0].Value.ToString(Inv)); }
        catch (OperationCanceledException) { return; }
        Write(Last, selected);
        Write(Log, "");
        lastMessage = "";
        returningToFrontend = false;
        launchedFolder=Root;
        game = Process.Start(start);
        launchedPid=game.Id;
        play.Enabled = browse.Enabled = controls.Enabled = false;
        Say("Wait until the table is visible in VR. Then wake and dock both controllers and immediately press alignment.");
        timer.Start();
    }
    // Starting a fresh VPX process may clear height-lock.txt. Only return
    // automatically after a completed save or a verified unchanged result.
    static string ReturnBlocker(){
        try{
            using(Guard()){
                if(!File.Exists(LockPath))return null;
                var h=Alignment.Load();
                if(File.Exists(h.Backup+".receipt"))return null;
                h.ReadResult();
                if(h.Complete && h.Next.SequenceEqual(h.Start))return null;
                return h.AutoAllowed()?"Position save is still unresolved.":"Review your position change before reopening VPX.";
            }
        }catch(Exception e){return "Check the last position before reopening VPX. "+e.Message;}
    }
    void CompleteExit(string message){
        timer.Stop();
        returningToFrontend=false;
        launchedViaCli=false;
        play.Enabled=browse.Enabled=controls.Enabled=true;
        ReviewPosition();
        Say(message);
    }
    void Poll(){
        try{
            if(game!=null){
                string line=File.Exists(Log)?File.ReadLines(Log).LastOrDefault():null;
                if(!String.IsNullOrEmpty(line) && line!=lastMessage){lastMessage=line;Say(line);}
                if(!game.HasExited)return;
                int exitCode=game.ExitCode;
                game.Dispose();game=null;
                // Re-read after exit so even a short session has its final marker.
                bool started=File.Exists(Log) && File.ReadLines(Log).Contains("OpenXR session started in VPX "+launchedPid.ToString(Inv)+".");
                bool standalone=started && Is109(launchedFolder) && Compatibility(Path.Combine(launchedFolder,PlayerExe),QueryGamesList)==1;
                if(!ShouldReturnToFrontend(standalone,exitCode,started,ReadWheelReturn(),launchedViaCli)){
                    CompleteExit("VPX closed. "+(lastMessage??""));return;
                }
                returningToFrontend=true;
                returnDeadline=unchecked(Environment.TickCount+5000);
            }
            if(!returningToFrontend)return;
            string blocker=ReturnBlocker();
            if(blocker!=null){
                if(unchecked(Environment.TickCount-returnDeadline)<0){Say("Checking the final VPX position...");return;}
                CompleteExit("Games list stayed closed. "+blocker);return;
            }
            if(AnyPlayerRunning()){CompleteExit("VPX is already open.");return;}
            using(var player=Process.Start(NativeStart(launchedFolder))){}
            CompleteExit("Reopened "+PlayerLabel(launchedFolder)+" games list.");
        }catch(Exception e){
            if(game!=null && !game.HasExited)return;
            if(game!=null){game.Dispose();game=null;}
            CompleteExit("Could not finish the VPX launch. "+e.Message);
        }
    }
    void Try(Action action) {
        try {
            action();
        } catch (Exception e) {
            MessageBox.Show(this, e.Message, Brand, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
    DockAlign(string path) {
        Text=Brand;
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(590,Math.Min(918,Screen.FromControl(this).WorkingArea.Height-70));
        AutoScroll=true;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        AddUpdateButton(Banner(this,Brand,"v"+AppVersion+"    /    VPX BGFX",84,178));
        var heading=new Font("Segoe UI",13,FontStyle.Bold);
        var wizard=new Button();
        Add(wizard,"Setup wizard...",24,99,264,34);

        var indicator=new Label{TextAlign=ContentAlignment.MiddleCenter};
        Add(indicator,"",300,102,264,28);
        bool alignmentReady=false;
        indicator.Paint+=(s,e)=>{
            if(!alignmentReady)return;
            using(var outline=new Pen(Teal))
                e.Graphics.DrawRectangle(outline,0,0,indicator.Width-1,indicator.Height-1);
        };
        Action showState=()=>{
            bool on=SelectedLinked();
            int build=on?Compatibility(Path.Combine(Root,"VPinballX_BGFX64.exe"),0):0;
            bool current=on && PluginCurrent(Root);
            indicator.Text=!on?"Automatic alignment off":!current?"Refresh automatic alignment":
                build==1 || build==3?"Automatic alignment on":PermissionLabel(build);
            on=current && (build==1 || build==3);
            alignmentReady=on;
            indicator.ForeColor=on?Teal:!current && build!=0?WarningAmber:Muted;
            indicator.BackColor=on?Tint:Field;
            indicator.Invalidate();
        };
        showState();
        wizard.Click+=(s,e)=>{Try(SetupWizard);showState();};
        wizard.Name="SetupWizard";
        Add(controls,"Controls and nudge",24,144,264,40);
        var automatic=new Button();
        Add(automatic,"Automatic alignment",300,144,264,40);
        automatic.Click+=(s,e)=>{Try(Automatic);showState();};
        Add(new Label{BackColor=Line},"",24,204,540,1);
        Add(new Label{Font=heading},"Cabinet defaults",24,220,176,32);
        var sounds=new Button();
        Add(sounds,"Alignment sounds...",390,220,174,32);
        sounds.Click+=(s,e)=>Try(EditSounds);
        Add(new Label{ForeColor=Muted},"Saved table positions take priority over cabinet defaults.",24,256,540,24);
        string[] names={"Table scale (%)","Table right (cm)","Table away (cm)","Raise player (cm)"};
        string[] help={
            "100% uses the size saved in each table. Try 105% for 5% larger or 95% for 5% smaller. Save cabinet defaults and align again to apply.",
            "Increase to move the table right. Decrease to move it left.",
            "Increase to move the table farther away. Decrease to bring it closer.",
            "Increase to raise your viewpoint (the table sits lower). Zero uses the dock height."
        };
        var tips=new WrapTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=20000};
        Disposed+=(s,e)=>tips.Dispose();
        decimal[] values = SavedOrDefaultPosition();
        for (int i = 0; i < 4; i++) {
            int x=24+(i%2)*278,y=286+(i/2)*42;
            var label=new Label();
            Add(label, names[i], x, y + 2, 149, 28);
            var field = new NumericUpDown { Minimum = i == 0 ? 10 : -100, Maximum = i == 0 ? 150 : 100,
                                            DecimalPlaces = 1, Increment = i == 0 ? .1m : .5m,
                                            TextAlign = HorizontalAlignment.Right };
            field.SetBounds(x+151,y,111,30);
            field.Value = values[i];
            field.AccessibleName=names[i];field.AccessibleDescription=help[i];
            tips.SetToolTip(label,help[i]);tips.SetToolTip(field,help[i]);
            foreach(Control child in field.Controls)tips.SetToolTip(child,help[i]);
            if(i==0){
                // Retain the legacy profile slot for rollback and pending v2 captures.
                field.Visible=false;
                scalePercent.Value=ScalePercent(Data);
                scalePercent.SetBounds(x+151,y,111,30);
                scalePercent.AccessibleDescription=help[i];
                tips.SetToolTip(scalePercent,help[i]);
                foreach(Control child in scalePercent.Controls)tips.SetToolTip(child,help[i]);
                Controls.Add(scalePercent);
            }
            Controls.Add(field);
            measures[i] = field;

        }
        var save = new Button();
        Add(save,"Save cabinet defaults",390,370,174,38);
        save.Click += (s, e) => Try(() => {
            SaveProfile();
            ReviewPosition();
            Say("Cabinet defaults saved. Align again in VPX to apply them.");
        });
        var manual=new Button();
        Add(manual,"Enter VPX offsets...",24,370,174,38);
        tips.SetToolTip(manual,"Type in the offsets VPX shows in Virtual Reality Settings while you play.\nYou rarely need this: after you exit VPX, DockAlign reads them for you.");
        manual.Click+=(s,e)=>Try(()=>{CaptureCalibration();ReviewPosition();});
        var support=new Button();
        Add(support,"Status and backups",207,370,174,38);
        support.Click+=(s,e)=>{Try(StatusPanel);showState();};
        Add(positionCount,"",24,414,306,34);
        Add(resetTablePositions,"Reset all table positions...",346,414,218,34);
        tips.SetToolTip(resetTablePositions,"Back up and clear every saved table position so all tables use the cabinet position.");
        resetTablePositions.Click+=(s,e)=>Try(ResetTablePositions);
        SetupCapture(tips);
        Add(new Label{BackColor=Line},"",24,586,540,1);
        // Closed at start: most tables are launched from VPX's own games list.
        var launchToggle=new Button{Name="LaunchToggle",Font=heading,TextAlign=ContentAlignment.MiddleLeft,
            AccessibleName="Launch a table",AccessibleDescription="Show or hide the buttons that launch one table from DockAlign."};
        Add(launchToggle,"",24,598,540,36);
        var wheelOptions=new Button();
        Add(wheelOptions,"VR wheel...",207,220,174,32);
        wheelOptions.Click+=(s,e)=>Try(WheelOptions);
        tips.SetToolTip(wheelOptions,"Set the VPX 10.9 games list height, size and one-press controller lock.");
        var random=new Button();
        Add(random,"Random table",390,636,174,34);
        random.Click+=(s,e)=>Try(RandomTable);
        browse.EnabledChanged+=(s,e)=>random.Enabled=wizard.Enabled=browse.Enabled;
        Add(browse,"Choose table",24,636,174,34);
        browse.Click+=(s,e)=>Try(Pick);
        table.AutoEllipsis=true;table.UseMnemonic=false;
        table.MouseEnter+=(s,e)=>tips.SetToolTip(table,selected);
        Add(table,"Choose or drop a .vpx file here.",24,681,540,24);
        table.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        controls.Click += (s,e) => Try(() => {
            if (!FindPlayer()) return;
            using (var setup = new ControlSetup())
                if (setup.ShowDialog(this)==DialogResult.OK)
                    Say("Cabinet controls saved. Reopen your table to use the new assignments.");
        });
        Add(play,"Save and play in VR",390,752,174,36);
        play.Click+=(s,e)=>Try(Launch);
        var library=new Button();
        Add(library,"Recent and favorites...",207,636,174,34);
        Add(favorite,"Add favorite",24,752,174,36);
        Add(editTable,"Table profile...",207,752,174,36);
        Add(profileSummary,"",24,705,540,41);
        tips.SetToolTip(editTable,"Override position, plunger response or nudging for the selected table. Clear a group to use cabinet defaults.");
        tips.SetToolTip(library,"Select a recent VR table, manage favorites or pick a random favorite.");
        tips.SetToolTip(save,"Save the shared cabinet position and scale. Use Table profile for individual position changes.");
        library.Click+=(s,e)=>Try(Library);
        favorite.Click+=(s,e)=>Try(()=>{Favorite(selected,!File.Exists(TableFile(selected,".favorite")));RefreshTable();});
        editTable.Click+=(s,e)=>Try(EditProfile);
        browse.EnabledChanged+=(s,e)=>{library.Enabled=browse.Enabled;RefreshTable();};
        status.Font=new Font(Font.FontFamily,11,FontStyle.Regular);
        status.ForeColor=Color.FromArgb(255,202,112);status.BackColor=Color.FromArgb(57,44,30);
        status.Padding=new Padding(12,8,12,5);status.AutoEllipsis=true;
        Add(status,SelectedLinked()?"You can launch tables directly in VPX BGFX, even with DockAlign closed."
            :"To align tables launched outside DockAlign, open Automatic alignment.",24,800,540,64);
        // Reserve one row under the banner, including on short scrollable windows.
        foreach(Control item in Controls)if(item.Top>=84)item.Top+=50;
        var launchPlayer=AddPlayerPicker(tips,showState);
        Style(this,controls,save,keepPosition,launchPlayer,play);
        launchToggle.FlatAppearance.BorderSize=0;launchToggle.BackColor=BackColor;
        Control[] launchArea={browse,library,random,table,profileSummary,favorite,editTable,play};
        int statusOpen=status.Top,statusClosed=browse.Top,heightOpen=918;
        bool launchOpen=true;
        Action<bool> showLaunch=open=>{
            launchOpen=open;
            AutoScrollPosition=Point.Empty;
            foreach(var item in launchArea)item.Visible=open;
            status.Top=open?statusOpen:statusClosed;
            ClientSize=new Size(590,Math.Min(heightOpen-(open?0:statusOpen-statusClosed),Screen.FromControl(this).WorkingArea.Height-70));
            launchToggle.Text=(open?"\u25BE":"\u25B8")+"  Launch a table";
        };
        launchToggle.Click+=(s,e)=>showLaunch(!launchOpen);
        tips.SetToolTip(launchToggle,"Show or hide launching a single table from DockAlign. You can always launch tables from VPX itself.");
        // A table handed over on the command line or dropped on the window is about to be used.
        showLaunch(File.Exists(path));
        ReviewPosition();
        if (File.Exists(path))
            SelectTable(Path.GetFullPath(path));
        else if (File.Exists(Last))
            SelectTable(File.ReadAllText(Last));
        AllowDrop = true;
        DragEnter += (s, e) => {
            if (game == null && !returningToFrontend && e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
        };
        DragDrop += (s, e) => Try(()=>{SelectTable(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);showLaunch(true);});
        timer.Interval = 180;
        timer.Tick += (s, e) => Poll();
        FormClosing += (s, e) => {
            if (game != null && !game.HasExited) {
                e.Cancel = true;
                Say("Close the running table first, or minimize this window.");
            }
        };
        if (File.Exists(path)){
            launchedViaCli=true;
            Shown += (s, e) => {Try(Launch);if(game==null)launchedViaCli=false;};
        }
    }

    [STAThread]
    static int Main(string[] args) {
        if(args.Length==3 && args[0]=="--finish-table")return FinishTable(args[1],args[2]);
        if(args.Length==2 && args[0]=="--finish-alignment")return FinishAlignment(args[1]);
        // Update now starts the new copy with --updated while the old one is still closing.
        bool updated=args.Length==1 && args[0]=="--updated";
        using (var gate = new System.Threading.Mutex(false, @"Local\VPXDockAlign5436")) {
            bool free;
            try{free=gate.WaitOne(updated?15000:0);}catch(System.Threading.AbandonedMutexException){free=true;}
            if (!free) {
                MessageBox.Show(Brand+" is already open.");
                return 1;
            }
            try {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                CleanOldFiles(Home);
                var window=new DockAlign(args.Length == 1 && !updated ? args[0] : null);
                if(File.Exists(UpdateNotesFile))window.Shown+=(s,e)=>window.Try(window.FinishUpdate);
                else if(args.Length==0 && !File.Exists(Profile) && !File.Exists(SetupFile))
                    window.Shown+=(s,e)=>((Button)window.Controls["SetupWizard"]).PerformClick();
                Application.Run(window);
            } catch (Exception e) {
                MessageBox.Show(e.Message, Brand);
                return 1;
            } finally {
                gate.ReleaseMutex();
            }
        }
        return 0;
    }
}

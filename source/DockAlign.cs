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
        text = Put(text, "PlayerVR", "ControllerLockbarScale", "1");
        text = Put(text, "PlayerVR", "ControllerCabYOffset", "0");
        const string key = "Mapping.VRControllerCalibration";
        string binding = Read(text, "Input", key);
        if (global || binding.Length > 0) {
            if (!binding.Split('|').Any(x => x.Trim() == "OpenXR;12"))
                binding = "OpenXR;12" + (binding.Length == 0 ? "" : " | " + binding);
            text = Put(text, "Input", key, binding);
        }
        foreach (string line in text.Split('\n')) {
            if (Regex.IsMatch(line, @"^\s*Mapping\.", RegexOptions.IgnoreCase) &&
                !line.TrimStart().StartsWith(key + " ", StringComparison.OrdinalIgnoreCase) &&
                Regex.IsMatch(line, @"OpenXR;12(?!\d)", RegexOptions.IgnoreCase))
                throw new Exception(
                    "The left stick click is also assigned to " + line.Split('=')[0] +
                    ". Reserve it for controller alignment in the DockAlign settings copy.");
        }
        return marked ? bom + text : text;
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
        Directory.CreateDirectory(data);
        string ini = Path.Combine(data, "VPinballX.ini");
        string local = Path.Combine(
            data, Hash(Encoding.UTF8.GetBytes(path.ToUpperInvariant())).Substring(0, 20) + ".ini");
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
    void Launch() {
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
        game = Process.Start(start);
        play.Enabled = browse.Enabled = controls.Enabled = false;
        Say("Wait until the table is visible in VR. Then wake and dock both controllers and immediately press alignment.");
        timer.Start();
    }
    void Poll() {
        try {
            string line = File.ReadLines(Log).LastOrDefault();
            if (!String.IsNullOrEmpty(line) && line != lastMessage) {
                lastMessage = line;
                Say(line);

            }
        } catch (IOException) {
        }
        if (game.HasExited) {
            timer.Stop();
            play.Enabled = browse.Enabled = controls.Enabled = true;
            ReviewPosition();
            string message=lastMessage;
            if(String.IsNullOrEmpty(message))
                message="No OpenXR connection was recorded. Check your headset and run normally without elevation.";
            else if(message=="Auto-save skipped. "+positionNote.Text)
                message="Auto-save skipped. See the position message above.";
            Say("VPX closed. "+message);
            game.Dispose();
            game = null;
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
        ClientSize=new Size(590,Math.Min(850,Screen.FromControl(this).WorkingArea.Height-70));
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
        Add(new Label{Font=heading},"Cabinet defaults",24,220,300,32);
        var sounds=new Button();
        Add(sounds,"Alignment sounds...",390,220,174,32);
        sounds.Click+=(s,e)=>Try(EditSounds);
        Add(new Label{ForeColor=Muted},"Once the table is visible in VR, wake and dock both controllers. Immediately press your alignment button or click the left thumbstick. Keep both docked.",24,256,540,46);
        string[] names={"Table scale (%)","Table right (cm)","Table away (cm)","Raise player (cm)"};
        string[] help={
            "100% uses the size saved in each table. Try 105% for 5% larger or 95% for 5% smaller. Save alignment and recenter to apply.",
            "Increase to move the table right. Decrease to move it left.",
            "Increase to move the table farther away. Decrease to bring it closer.",
            "Positive makes you feel taller by lowering the table. Negative makes you feel shorter. Zero uses the dock height."
        };
        var tips=new ToolTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=20000};
        Disposed+=(s,e)=>tips.Dispose();
        string[] values = File.Exists(Profile) ? File.ReadAllText(Profile).Trim().Split(' ')
                                               : new[] { "0.65", "0", "-0.25", "0.03" };
        for (int i = 0; i < 4; i++) {
            int x=24+(i%2)*278,y=310+(i/2)*42;
            var label=new Label();
            Add(label, names[i], x, y + 2, 149, 28);
            var field = new NumericUpDown { Minimum = i == 0 ? 10 : -100, Maximum = i == 0 ? 150 : 100,
                                            DecimalPlaces = 1, Increment = i == 0 ? .1m : .5m,
                                            TextAlign = HorizontalAlignment.Right };
            field.SetBounds(x+151,y,111,30);
            field.Value = decimal.Parse(values[i], Inv) * DisplayCentimetresPerMetre(i);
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
        Add(save,"Save alignment",390,394,174,38);
        save.Click += (s, e) => Try(() => {
            SaveProfile();
            ReviewPosition();
            Say("Cabinet defaults saved. Table position overrides still apply. Align again in VPX.");
        });
        var manual=new Button();
        Add(manual,"Enter VPX offsets...",24,394,174,38);
        tips.SetToolTip(manual,"Optional while playing. After exiting VPX, DockAlign checks the last table for you.");
        manual.Click+=(s,e)=>Try(()=>{CaptureCalibration();ReviewPosition();});
        var support=new Button();
        Add(support,"Status and backups",207,394,174,38);
        support.Click+=(s,e)=>{Try(StatusPanel);showState();};
        SetupCapture(tips);
        Add(new Label{BackColor=Line},"",24,572,540,1);
        Add(new Label{Font=heading},"Launch a table",24,588,320,32);
        var random=new Button();
        Add(random,"Random table",416,584,148,36);
        random.Click+=(s,e)=>Try(RandomTable);
        browse.EnabledChanged+=(s,e)=>random.Enabled=wizard.Enabled=browse.Enabled;
        Add(browse,"Choose table",24,631,138,36);
        browse.Click+=(s,e)=>Try(Pick);
        table.AutoEllipsis=true;table.UseMnemonic=false;
        table.MouseEnter+=(s,e)=>tips.SetToolTip(table,selected);
        Add(table,"Choose or drop a .vpx file here.",174,638,235,28);
        controls.Click += (s,e) => Try(() => {
            if (!FindPlayer()) return;
            using (var setup = new ControlSetup())
                if (setup.ShowDialog(this)==DialogResult.OK)
                    Say("Cabinet controls saved. Reopen your table to use the new assignments.");
        });
        Add(play,"Save and play in VR",416,631,148,36);
        play.Click+=(s,e)=>Try(Launch);
        var library=new Button();
        Add(library,"Recent and favorites...",24,678,195,36);
        Add(favorite,"Add favorite",229,678,161,36);
        Add(editTable,"Table profile...",400,678,164,36);
        Add(profileSummary,"",24,723,540,41);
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
            :"To align tables launched outside DockAlign, open Automatic alignment.",24,766,540,64);
        Style(this,controls,save,keepPosition);
        ReviewPosition();
        if (File.Exists(path))
            SelectTable(Path.GetFullPath(path));
        else if (File.Exists(Last))
            SelectTable(File.ReadAllText(Last));
        AllowDrop = true;
        DragEnter += (s, e) => {
            if (game == null && e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
        };
        DragDrop += (s, e) => Try(()=>SelectTable(((string[])e.Data.GetData(DataFormats.FileDrop))[0]));
        timer.Interval = 180;
        timer.Tick += (s, e) => Poll();
        FormClosing += (s, e) => {
            if (game != null && !game.HasExited) {
                e.Cancel = true;
                Say("Close the running table first, or minimize this window.");
            }
        };
        if (File.Exists(path))
            Shown += (s, e) => Try(Launch);
    }

    [STAThread]
    static int Main(string[] args) {
        if(args.Length==2 && args[0]=="--finish-alignment")return FinishAlignment(args[1]);
        using (var gate = new System.Threading.Mutex(false, @"Local\VPXDockAlign5436")) {
            if (!gate.WaitOne(0)) {
                MessageBox.Show(Brand+" is already open.");
                return 1;
            }
            try {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var window=new DockAlign(args.Length == 1 ? args[0] : null);
                if(args.Length==0 && !File.Exists(Profile) && !File.Exists(SetupFile))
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

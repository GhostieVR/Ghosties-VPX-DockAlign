using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class DockAlign {
    sealed class Pad {
        public uint Number;
        public string Id, Name;
        public Hardware Model;
        public override string ToString() { return Name; }
    }
    static class SDL {
        const string Lib = "SDL364.dll";
        const uint Flags = 0x2200;
        [StructLayout(LayoutKind.Sequential)]
        struct GuidBytes {
            public ulong A, B;
        }
        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        static extern IntPtr LoadLibrary(string path);
        [DllImport(Lib)]
        static extern byte SDL_InitSubSystem(uint flags);
        [DllImport(Lib)]
        static extern void SDL_QuitSubSystem(uint flags);
        [DllImport(Lib)]
        static extern IntPtr SDL_GetJoysticks(out int count);
        [DllImport(Lib)]
        static extern GuidBytes SDL_GetJoystickGUIDForID(uint id);
        [DllImport(Lib)]
        static extern IntPtr SDL_GetJoystickNameForID(uint id);
        [DllImport(Lib)]
        static extern void SDL_free(IntPtr pointer);
        [DllImport(Lib)]
        public static extern IntPtr SDL_OpenJoystick(uint id);
        [DllImport(Lib)]
        public static extern void SDL_CloseJoystick(IntPtr handle);
        [DllImport(Lib)]
        public static extern byte SDL_JoystickConnected(IntPtr handle);
        [DllImport(Lib)]
        public static extern void SDL_UpdateJoysticks();
        [DllImport(Lib)]
        public static extern int SDL_GetNumJoystickAxes(IntPtr handle);
        [DllImport(Lib)]
        public static extern int SDL_GetNumJoystickButtons(IntPtr handle);
        [DllImport(Lib)]
        public static extern int SDL_GetNumJoystickHats(IntPtr handle);
        [DllImport(Lib)]
        public static extern short SDL_GetJoystickAxis(IntPtr handle, int index);
        [DllImport(Lib)]
        static extern byte SDL_GetJoystickButton(IntPtr handle, int index);
        [DllImport(Lib)]
        static extern byte SDL_GetJoystickHat(IntPtr handle, int index);
        [DllImport(Lib)]
        static extern void SDL_PumpEvents();
        [DllImport(Lib)]
        static extern void SDL_FlushEvents(uint min, uint max);
        static IntPtr library;
        public static void Start() {
            if (library == IntPtr.Zero)
                library = LoadLibrary(Path.Combine(Root, Lib));
            if (library == IntPtr.Zero || SDL_InitSubSystem(Flags) == 0)
                throw new Exception("Could not start joystick input using VPX's SDL364.dll.");
        }
        public static void Stop() { SDL_QuitSubSystem(Flags); }
        public static List<Pad> Devices() {
            SDL_PumpEvents();
            int count;
            IntPtr list = SDL_GetJoysticks(out count);
            var pads = new List<Pad>();
            try {
                for (int i = 0; i < count; i++) {
                    uint number = unchecked((uint)Marshal.ReadInt32(list, i * 4));
                    GuidBytes g = SDL_GetJoystickGUIDForID(number);
                    string guid =
                        BitConverter
                            .ToString(BitConverter.GetBytes(g.A).Concat(BitConverter.GetBytes(g.B)).ToArray())
                            .Replace("-", "")
                            .ToLowerInvariant();
                    string prefix = "SDLJoy_" + guid + "_";
                    int index = 1 + pads.Count(p => p.Id.StartsWith(prefix, StringComparison.Ordinal));
                    string name =
                        Marshal.PtrToStringAnsi(SDL_GetJoystickNameForID(number)) ?? "Game controller";
                    // The wired firmware revision varies, including 033e on the user's unit.
                    string family = guid.Substring(0, 24);
                    Hardware identified=Identify(family);
                    if (identified!=null)
                        name = identified.Name+"  /  " + name;
                    if (Models.Any(m=>m.SecondaryPorts.Contains(family)))
                        name = "Secondary port (choose main port)  /  " + name;
                    pads.Add(new Pad { Number = number, Model=identified, Id = prefix + index,
                                       Name = name + "  #" + index + "  [" + guid.Substring(4, 4) + "]" });
                }
            } finally {
                SDL_free(list);
            }
            return pads;
        }
        [StructLayout(LayoutKind.Explicit,Size=128)]
        struct AxisEvent {
            [FieldOffset(8)] public ulong Time;
            [FieldOffset(16)] public uint Device;
            [FieldOffset(20)] public byte Axis;
            [FieldOffset(24)] public short Value;
        }
        [DllImport(Lib)]
        static extern int SDL_PeepEvents([Out] AxisEvent[] events,int count,int action,uint first,uint last);
        [DllImport(Lib)]
        public static extern ulong SDL_GetTicksNS();
        static readonly AxisEvent[] samples=new AxisEvent[128];
        public static HashSet<string> Pressed(IntPtr h, short[] rest,uint device,Action<int,int,double> preview) {
            SDL_PumpEvents();
            SDL_UpdateJoysticks();
            if(preview!=null){
                // Keep short taps between UI polls. SDL_GETEVENT removes only axis events.
                int count;
                while((count=SDL_PeepEvents(samples,samples.Length,2,0x600,0x600))>0){
                    for(int i=0;i<count;i++){
                        var sample=samples[i];
                        if(sample.Device==device && sample.Axis<2)
                            preview(sample.Axis,sample.Value,sample.Time/1e6);
                    }
                }
            }
            SDL_FlushEvents(preview==null?0x600u:0x601u, 0x6ff);
            var signals = new HashSet<string>();
            for (int i = 0; i < SDL_GetNumJoystickButtons(h); i++)
                if (SDL_GetJoystickButton(h, i) != 0)
                    signals.Add(i.ToString(Inv));
            int[] bits = { 8, 2, 1, 4 };
            for (int i = 0; i < SDL_GetNumJoystickHats(h); i++) {
                int hat = SDL_GetJoystickHat(h, i);
                for (int j = 0; j < 4; j++)
                    if ((hat & bits[j]) != 0)
                        signals.Add((256 + 4 * i + j).ToString(Inv));
            }
            for (int i = 0; i < rest.Length; i++) {
                int value = SDL_GetJoystickAxis(h, i);
                if (value > 16384 && value - rest[i] > 12000)
                    signals.Add(Axis(i, false));
                if (value < -16384 && rest[i] - value > 12000)
                    signals.Add(Axis(i, true));
            }
            return signals;
        }
    }

    sealed class ControlSetup : Form {
        readonly ComboBox devices = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ListView grid =
            new ListView { View = View.Details, FullRowSelect = true, MultiSelect = false,
                           HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable };
        Hardware model=GenericMode?Generic:XR;
        Button cabinetMap, nudgeButton;
        string[] before=new string[0];
        readonly WrapTip help=new WrapTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=20000,ShowAlways=true};
        readonly Button buttonsOnly=new Button();
        readonly CheckBox analog = new CheckBox { Checked = true };
        readonly Label nudgeReadout=new Label();
        readonly int[] peak=new int[2],currentAxes=new int[2];
        readonly DateTime[] until=new DateTime[2];
        readonly Button apply = new Button(), learn = new Button();
        readonly ComboBox pull = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly Button detect = new Button();
        readonly Button tunePlunger=new Button{Enabled=false};
        sealed class PullInput {
            public Pad Device;
            public IntPtr Handle;
            public bool Standard;
            public int Index, Start, Peak;
            public PlungerTune Tune=PlungerTune.Default;
            public bool TuningEdited;
            public int Value {
                get { return SDL.SDL_GetJoystickAxis(Handle, Index); }
            }
            public override string ToString() { return "Axis " + (Index + 1) + (Standard ? "  /  Main port (default plunger)" : "  /  " + Device.Name); }
        }
        readonly List<PullInput> allAxes=new List<PullInput>();
        readonly CheckBox showAxes=new CheckBox();
        void ShowAxes(PullInput selected){
            pull.BeginUpdate();
            try {
                pull.Items.Clear();
                foreach(var axis in allAxes)
                    if(showAxes.Checked || axis.Standard || axis==selected)pull.Items.Add(axis);
                pull.SelectedItem=selected;
            } finally {pull.EndUpdate();}
        }
        readonly List<IntPtr> opened = new List<IntPtr>();
        PullInput Pull {
            get { return pull.SelectedItem as PullInput; }
        }
        DateTime detectUntil;
        bool detecting;
        readonly CheckBox reverse = new CheckBox();
        readonly ProgressBar travel = new ProgressBar();
        readonly Label percent = new Label();
        readonly Label feedback = new Label();
        readonly Timer poll = new Timer { Interval = 28 };
        readonly string ini = PrivateIni;
        string loadedControls;
        // Unused cabinet ports that VPX mapped, and whether the next save clears them.
        string[] otherPorts=new string[0];
        bool clearOthers;
        string PortNames(){
            return String.Join(", ",otherPorts.Select(p=>{
                var pad=devices.Items.Cast<Pad>().FirstOrDefault(d=>d.Id==p);
                string name=pad!=null?pad.Name:Read(loadedControls??"","Input","Device."+p+".Name");
                return name==""?p:name;
            }));
        }
        // On the VPX firmware the cabinet's own mappings are replaced as a whole, VPX's Alt layer included.
        bool clearMain;
        Label modeNote;
        bool VpxFirmware {get{return model==XR && Selected!=null && XrVpxDevice(Selected.Id);}}
        void RestoreDefaults(int layout=0){
            bool vpx=VpxFirmware;
            for(int i=0;i<rows.Length;i++)if(Source(i)==i){
                if(vpx){rows[i].AltActions=XrVpxAltActions(layout,rows[i]);rows[i].Alt=XrVpxIsAlt(layout,rows[i]);}
                SetActions(i,vpx?XrVpxActions(layout,rows[i]):rows[i].Defaults);
            }
            clearOthers=otherPorts.Length>0;
            clearMain=vpx;
        }
        // Which layout Restore default actions applies on the VPX firmware. -1 when cancelled.
        int ChooseLayout(){
            using(var f=new Form{Text=Brand+"   /   Restore actions",Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(470,236)}){
                var note=new Label{Text="Choose the layout to restore. It replaces every action on the cabinet's buttons, including VPX's own layout and its Alt layer. Learned inputs, plunger and nudge stay in place. Save to apply.",Bounds=new Rectangle(18,14,434,82)};
                var pick=new ComboBox{Name="LayoutPick",DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(18,102,434,30)};
                pick.Items.AddRange(XrVpxLayouts);pick.SelectedIndex=0;
                var detail=new Label{Bounds=new Rectangle(18,138,434,44),ForeColor=Muted};
                EventHandler describe=delegate{detail.Text=pick.SelectedIndex==0
                    ?"DockAlign's layout: Alt on L6, menus on the right stick, and R3 and R6 under the right palm left empty."
                    :"VPX's own layout for this firmware, with its Alt layer on L4.";};
                pick.SelectedIndexChanged+=describe;describe(null,null);
                var ok=new Button{Text="Restore",DialogResult=DialogResult.OK,Bounds=new Rectangle(244,188,100,34)};
                var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(352,188,100,34)};
                f.Controls.AddRange(new Control[]{note,pick,detail,ok,cancel});
                f.AcceptButton=ok;f.CancelButton=cancel;Style(f,ok);
                return f.ShowDialog(this)==DialogResult.OK?pick.SelectedIndex:-1;
            }
        }
        // Shown on load when VPX's Xbox 360 layout is found on the cabinet. People may not know they applied it.
        void OfferUndo(){
            if(IsDisposed || grid.Items.Count==0 || learning>=0 || detecting)return;
            if(VpxFirmware){
                if(MessageBox.Show(this,"VPX has applied its own Arcade2TV-XR layout to the cabinet. It gives every button an action, including the ones under your palms, and adds an Alt layer on L4."+
                    "\n\nReplace it with DockAlign's layout now? This saves. Learned inputs, plunger and nudge stay as they are. A backup is kept."+
                    "\n\nChoose No to keep VPX's layout. Restore default actions offers both layouts later.",
                    "Replace VPX's layout",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                RestoreDefaults();
                SaveChanges(false);
                return;
            }
            string other=otherPorts.Length==0?"":"\n\nIt also mapped the cabinet's other port, which DockAlign leaves unused: "+PortNames()+". Those mappings will be removed.";
            if(MessageBox.Show(this,"VPX has applied its Xbox 360 controller defaults to the X-Arcade. They make some buttons do two things, such as Play also moving to the previous game."+other+
                "\n\nUndo them now? This restores this model's default actions and saves. Learned inputs, plunger and nudge stay as they are. A backup is kept.",
                "Undo VPX controller defaults",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            RestoreDefaults();
            SaveChanges(false);
        }
        // The setup wizard's one-click path for an X-Arcade with no saved profile: the same save as
        // opening this window on a factory cabinet and choosing Save all. The window is never shown.
        // Returns null once saved, or why Open controls is needed instead.
        public static string SaveDefaults(out string savedId,out bool undid){
            savedId=null;undid=false;
            if(GenericMode)return "Default buttons are for the Arcade2TV-XR. Use Open controls to learn your buttons.";
            using(var editor=new ControlSetup()){
                SDL.Start();
                editor.started=true;
                editor.Scan();
                if(editor.devices.Items.Count==0)
                    return "No controller detected. Connect the X-Arcade, switch it to purple mode (or use its VPX firmware) and try again.";
                if(editor.Selected==null || editor.Selected.Model!=XR)
                    return "DockAlign could not tell which controller is the X-Arcade's main port. Check that it is in purple mode or on its VPX firmware, or choose the port in Open controls.";
                return editor.SaveSelectedDefaults(out savedId,out undid);
            }
        }
        // The selected port, once it is known to be the cabinet's.
        string SaveSelectedDefaults(out string savedId,out bool undid){
            savedId=null;undid=false;
            poll.Stop();
            var pad=Selected;
            if(pad==null || model!=XR || handle==IntPtr.Zero || grid.Items.Count==0)
                return feedback.Text+" Use Open controls to check the cabinet.";
            if(File.Exists(XR.SignalFile(pad.Id)) || File.Exists(Path.Combine(InputData,pad.Id+".preset")))
                return "This cabinet already has saved buttons. Use Open controls to change them.";
            if(Pull==null || !Pull.Standard)
                return "The plunger was not found on the main port. Use Open controls and Detect plunger.";
            // VPX's own Xbox 360 layout, if it was accepted for the cabinet, goes the way Open controls offers.
            undid=vpxDefaults;
            RestoreDefaults();
            Apply();
            savedId=pad.Id;
            return null;
        }
        bool vpxDefaults;
        IntPtr handle;
        bool started;
        short[] rest;
        Binding[] rows;
        int learning = -1;
        bool released;
        Pad Selected {
            get { return devices.SelectedItem as Pad; }
        }
        void Place(Control c, string text, int x, int y, int w, int h) {
            c.Text = text;
            c.SetBounds(x, y, w, h);
            Controls.Add(c);
        }
        public ControlSetup() {
            Text = Brand+"   /   Cabinet controls";
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(626, Math.Min(828, Screen.FromControl(this).WorkingArea.Height - 70));
            AutoScroll = true;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            var header=Banner(this,"Cabinet controls",model.Name+"    /    "+model.Mode,57,216);
            modeNote=header.Controls.OfType<Label>().LastOrDefault();
            var map = new Button { BackColor=Color.FromArgb(94,55,165), ForeColor=Color.White, FlatStyle=FlatStyle.Flat };
            Place(map, "View live cabinet map", 419, 9, 188, 38);map.BringToFront();cabinetMap=map;
            map.Click += (s,e) => {
                bool identify=false;
                using(var picture=new Cabinet(grid,model,travel,VpxFirmware?LayoutOf(model,Selected.Id,true):null)){
                    picture.NudgePeaks=peak;picture.CurrentAxes=currentAxes;
                    picture.FactoryRod=Pull!=null && Pull.Standard;
                    picture.Edit=i=>{
                        if(!Editable(i))return;
                        if(rows[i].Unknown){identify=true;picture.Close();}
                        else EditActions(i,picture);
                    };
                    picture.ShowDialog(this);
                }
                if(identify)Learn();
                grid.Focus();
            };
            Place(devices, "", 18, 65, 470, 30);
            var refresh = new Button();
            Place(refresh, "Refresh", 497, 63, 110, 32);
            Place(grid, "", 18, 107, 589, 272);
            grid.ShowItemToolTips=true;
            grid.Columns.Add("Location on cabinet map", 237);
            grid.Columns.Add("VPX action", 155);
            grid.Columns.Add("Input", 164);
            var edit=new Button{BackColor=Color.FromArgb(94,55,165),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
            Place(edit,"Change actions",18,389,176,37);
            edit.Click+=(s,e)=>EditActions(SelectedRow(),this);
            var swap=new Button();
            Place(swap,"Swap actions...",204,389,159,37);
            swap.Click+=(s,e)=>SwapActions();
            var reset=new Button();
            Place(reset,"Restore default actions",375,389,232,37);
            reset.Click+=(s,e)=>{
                if(grid.Items.Count==0 || learning>=0 || detecting)return;
                if(VpxFirmware){
                    int layout=ChooseLayout();
                    if(layout>=0)RestoreDefaults(layout);
                    return;
                }
                string other=otherPorts.Length==0?"":" This also removes what VPX mapped to the cabinet's unused port ("+PortNames()+").";
                if(MessageBox.Show(this,"Restore this model's default actions?"+other+" Learned inputs stay in place. Save to apply.","Restore actions",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                RestoreDefaults();
            };
            Place(learn, "Learn selected input", 18, 441, 176, 34);
            Place(feedback, "", 204, 441, 402, 48);
            var section=new Font(Font.FontFamily,13,FontStyle.Bold);
            Place(new Label{BackColor=Line},"",18,492,589,1);
            Place(new Label{Font=section},"Plunger",18,505,120,29);
            Place(new Label(),"Detect at rest. Pull to check travel.",151,509,314,24);
            Place(detect, "Detect plunger", 18, 544, 176, 34);
            Place(pull, "", 206, 548, 401, 30);
            pull.DropDownWidth = 535;
            Place(reverse, "Reverse pull", 18, 586, 153, 26);
            detect.Click += (s, e) => BeginDetect();
            detect.Enabled = false;
            Place(travel, "", 18, 623, 521, 14);
            Place(percent, "", 547, 619, 60, 25);
            percent.ForeColor=Teal;
            percent.TextAlign=ContentAlignment.TopRight;
            Place(tunePlunger,"Tune plunger...",467,500,140,34);
            tunePlunger.Click+=(s,e)=>TunePlunger();
            pull.SelectedIndexChanged+=(s,e)=>tunePlunger.Enabled=Pull!=null && !detecting;
            Place(showAxes, "Show all devices and axes", 206, 586, 250, 26);
            showAxes.CheckedChanged+=(s,e)=>ShowAxes(Pull);
            var scope=new Label();
            Place(new Label{BackColor=Line},"",18,656,589,1);
            Place(new Label{Font=section},"Nudge",18,669,130,29);
            Place(scope,"",206,708,401,26);
            Place(analog, "Include nudge in Save all", 18, 705, 188, 26);
            var tune=new Button();nudgeButton=tune;
            Place(tune,"Tune nudge...",467,664,140,34);
            tune.Click+=(s,e)=>TryTune();
            Place(nudgeReadout,"Tap cabinet or move left stick",151,673,310,27);
            nudgeReadout.ForeColor=Teal;
            Place(new Label{BackColor=Line},"",18,739,589,1);
            Place(new Label(),OwnsNormal()
                ? (Is109(Root) ? "VPX 10.9" : "VPX")+"    /    Close VPX before saving."
                : "Changes apply to tables launched through DockAlign.",18,750,410,24);
            var others=new Button{Name="OtherVpx"};
            Place(others,"Other VPX settings...",437,744,170,28);
            others.Click+=(s,e)=>OtherProfilesDialog(this);
            help.SetToolTip(others,"For a copy of VPX started with its own settings folder. DockAlign copies your saved controls to the files listed here.");
            var cancel = new Button { DialogResult = DialogResult.Cancel };
            Place(cancel, "Cancel", 333, 776, 108, 36);
            CancelButton = cancel;
            Place(buttonsOnly,"Save buttons only",18,776,176,36);
            buttonsOnly.Click+=(s,e)=>SaveChanges(false);
            Place(apply,"Save all",451,776,156,36);
            Style(this,map,edit,tunePlunger,tune,apply);map.Name="LiveMap";header.Controls.Add(map);map.Visible=model==XR;
            help.SetToolTip(map,"Test live inputs on the cabinet map. Click a position to edit its actions.");
            help.SetToolTip(devices,"Choose the main cabinet port: purple mode, or the single device of the VPX firmware. Save before switching ports.");
            help.SetToolTip(refresh,"Scan for controllers again. Save first because this reloads your mappings.");
            help.SetToolTip(edit,"Choose one or more VPX actions for this input. Linked positions change together.");
            help.SetToolTip(swap,"Exchange the actions of two inputs. Their physical positions stay the same.");
            help.SetToolTip(reset,"Restore the default actions while keeping learned inputs. Save to keep the changes.");
            help.SetToolTip(learn,"Select a row, click here, then press the physical control to identify its signal. Click again to cancel.");
            help.SetToolTip(detect,"Start with the plunger at rest. Pull fully, hold briefly and release within 12 seconds. Keep both sticks still.");
            help.SetToolTip(pull,"Choose the axis that moves when you pull. In purple mode the XR shares Axis 5 with the right stick. On its VPX firmware the plunger is Axis 6.\nFor a separate port, select Show all devices and axes. Save all and reopen VPX.\nThe VR games list uses this mapping to move the plunger on the cabinet.");
            help.SetToolTip(reverse,"Check this if the meter falls as you pull. A released plunger should read near zero.");
            help.SetToolTip(showAxes,"Show axes from every controller, including separate plungers. This only expands the list.");
            help.SetToolTip(travel,"Pull slowly and watch the percentage rise. Release and check that it returns to zero.\nIf it runs backward, try Reverse pull. If it stays still, try Detect plunger.\nSave all and reopen VPX to check the plunger in the VR games list.");
            help.SetToolTip(percent,help.GetToolTip(travel));
            help.SetToolTip(tunePlunger,"Adjust dead zone, travel scale and limit. Choose Save all here to keep plunger edits.");
            help.SetToolTip(analog,"Check to set up cabinet and left stick nudging with Save all.\nClear to preserve existing nudge settings. This does not turn nudging off.");
            help.SetToolTip(tune,"Adjust strength, dead zones and direction. Save nudge saves separately, whether or not Include nudge in Save all is checked.");
            help.SetToolTip(nudgeReadout,"Raw side (X) and front (Y) input. Peak holds a tap for 0.85 seconds. Release the plunger and center the left stick first.");
            help.SetToolTip(buttonsOnly,"Save actions and learned inputs without needing a plunger. Pending plunger edits are discarded. Nudge stays unchanged.");
            help.SetToolTip(cancel,"Discard pending button and plunger edits. Changes already saved in Tune nudge stay in effect.");
            EventHandler describeSave=delegate{
                scope.Text=analog.Checked
                    ?"Save all updates buttons, plunger and nudge."
                    :"Save all keeps your existing nudge settings.";
                help.SetToolTip(apply,analog.Checked
                    ?"Save buttons, plunger and cabinet nudge setup. A connected plunger axis is required."
                    :"Save buttons and plunger. Keep current nudge settings. A connected plunger axis is required.");
            };
            analog.CheckedChanged+=describeSave;
            describeSave(null,EventArgs.Empty);
            devices.SelectedIndexChanged += (s, e) => Safe(Connect);
            refresh.Click += (s, e) => Safe(Scan);
            learn.Click += (s, e) => Learn();
            grid.DoubleClick+=(s,e)=>EditActions(SelectedRow(),this);
            grid.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;EditActions(SelectedRow(),this);}};
            apply.Click+=(s,e)=>SaveChanges(true);
            poll.Tick += (s, e) => Safe(UpdateInputs);
            Shown += (s, e) => Safe(() => {
                SDL.Start();
                started = true;
                Scan();
            });
            apply.Enabled = learn.Enabled = false;
        }
        protected override void Dispose(bool disposing) {
            if (disposing) {
                help.Dispose();poll.Dispose();
                ClosePad();
                if (started) {
                    SDL.Stop();
                    started = false;
                }
            }
            base.Dispose(disposing);
        }
        void ClosePad() {
            detecting = false;
            detect.Enabled = false;
            detect.Text = "Detect plunger";
            showAxes.Enabled = pull.Enabled = reverse.Enabled = true;
            allAxes.Clear();pull.Items.Clear();
            tunePlunger.Enabled=false;
            travel.Value = 0;
            percent.Text = "";
            foreach (var extra in opened)
                SDL.SDL_CloseJoystick(extra);
            opened.Clear();
            if (handle != IntPtr.Zero) {
                SDL.SDL_CloseJoystick(handle);
                handle = IntPtr.Zero;
            }
        }
        void Safe(Action action) {
            try {
                action();
            } catch (Exception e) {
                poll.Stop();
                ClosePad();
                apply.Enabled = learn.Enabled = false;
                feedback.Text = e.Message;
            }
        }
        void Scan() {
            if (!started)
                return;
            poll.Stop();
            ClosePad();
            devices.Items.Clear();
            grid.Items.Clear();
            apply.Enabled = learn.Enabled = false;
            var pads = SDL.Devices();
            foreach (var pad in pads)
                devices.Items.Add(pad);
            var known = pads.Where(p => p.Model!=null).ToList();
            if (known.Count == 1)
                devices.SelectedItem = known[0];
            else if (pads.Count == 1)
                devices.SelectedIndex = 0;
            else
                feedback.Text = pads.Count == 0 ? "No controller detected. Connect it and click Refresh."
                                                : "Select the cabinet from the list.";
        }
        void Connect() {
            poll.Stop();
            ClosePad();
            grid.Items.Clear();
            learning = -1;
            learn.Text = "Learn selected input";
            apply.Enabled = learn.Enabled = false;
            if (Selected == null)
                return;
            model=GenericMode?Generic:XR;
            cabinetMap.Visible=model==XR;
            grid.Columns[0].Text=model==XR?"Location on cabinet map":"Learned control";
            Text=Brand+"   /   Cabinet controls";
            handle = SDL.SDL_OpenJoystick(Selected.Number);
            if (handle == IntPtr.Zero)
                throw new Exception("Could not open the controller. Try Refresh.");
            SDL.SDL_UpdateJoysticks();
            rest = Enumerable.Range(0, SDL.SDL_GetNumJoystickAxes(handle))
                       .Select(i => SDL.SDL_GetJoystickAxis(handle, i))
                       .ToArray();
            if (rest.Length < model.MinAxes || SDL.SDL_GetNumJoystickHats(handle) < model.MinHats ||
                SDL.SDL_GetNumJoystickButtons(handle) < model.MinButtons)
                throw new Exception("Expected the X-Arcade's main port, in purple mode or on its VPX firmware. Check the mode and refresh.");
            nudgeButton.Enabled=analog.Enabled=rest.Length>=2;
            if(model==Generic || !analog.Enabled)analog.Checked=false;
            if(model==Generic)showAxes.Checked=true;
            bool split = model.SplitTriggers(rest);
            rows = LayoutOf(model,Selected.Id,split);
            int pullAxis=PullAxisOf(model,Selected.Id);
            string current = InitialSettings(ControlSource);
            loadedControls=current;
            bool saved = File.Exists(Path.Combine(InputData, Selected.Id + ".preset"));
            foreach (Pad device in devices.Items) {
                IntPtr h = device == Selected ? handle : SDL.SDL_OpenJoystick(device.Number);
                if (h == IntPtr.Zero)
                    continue;
                if (device != Selected)
                    opened.Add(h);
                for (int i = 0; i < SDL.SDL_GetNumJoystickAxes(h); i++)
                    allAxes.Add(new PullInput { Standard=device==Selected && i==pullAxis, Device = device, Handle = h, Index = i });
            }
            var preferred = allAxes.FirstOrDefault(p => p.Device == Selected && p.Index == pullAxis);
            int sensorCount;
            int.TryParse(Read(current,"Input","PlungerSensorCount"),out sensorCount);
            for(int i=Math.Min(100,sensorCount)-1;i>=0;i--){
                string position=Read(current,"Input","Mapping.Plunger"+i+".Position");
                if(position.Length==0)continue;
                var axis=allAxes.FirstOrDefault(p=>PlungerTune.Matches(position,p.Device.Id,p.Index));
                if(axis!=null)axis.Tune=PlungerTune.FromMapping(position);
            }
            reverse.Checked = false;
            if (saved) {
                string previous = File.ReadAllText(Path.Combine(InputData, Selected.Id + ".preset")).Trim();
                for (int i = 0; i < 100; i++) {
                    string value = Read(current, "Input", "Mapping.Plunger" + i + ".Position");
                    if (!Uses(value, previous))
                        continue;
                    string[] parts = value.Split(';');
                    int axis;
                    if (parts.Length >= 5 && int.TryParse(parts[1], out axis)) {
                        preferred = allAxes.FirstOrDefault(
                            p => p.Device.Id == previous && p.Index == axis - 512);
                        reverse.Checked = parts[4].StartsWith("-");
                    }
                    break;
                }
            }
            ShowAxes(preferred);
            RestoreRows(model,current,Selected.Id,rows,saved);
            before=rows.Select(r=>r.Signal).ToArray();
            foreach(var row in rows){
                var item=new ListViewItem(new[]{row.Place,row.Label,Describe(row.Signal)});
                item.Tag=row;item.ToolTipText=ActionDetail(row);
                grid.Items.Add(item);
            }
            RefreshLabels();
            feedback.Text = "Press a cabinet button to highlight its row.";
            if(model==Generic)feedback.Text="Select a row, click Learn selected input and press a button. Use Change actions to assign it.";
            else if (Pull == null)
                feedback.Text =
                    "Saved plunger disconnected. Reconnect and refresh, or detect the plunger again.";
            apply.Enabled = learn.Enabled = true;
            detect.Enabled=allAxes.Count>0;
            poll.Start();
            clearOthers=false;
            otherPorts=new string[0];
            vpxDefaults=false;
            clearMain=false;
            if(modeNote!=null)modeNote.Text=model.Name+"    /    "+(VpxFirmware?"VPX firmware":model.Mode);
            if(VpxFirmware){
                // A chord on the cabinet is VPX's own layout: DockAlign never writes one.
                if(vpxDefaults=PadChords(current,Selected.Id) && !File.Exists(model.SignalFile(Selected.Id))){
                    feedback.Text="VPX's own layout is on the X-Arcade. Restore default actions and save to replace it.";
                    if(IsHandleCreated)BeginInvoke((MethodInvoker)OfferUndo);
                }
            }
            else if(model==XR){
                string rod=saved?File.ReadAllText(Path.Combine(InputData,Selected.Id+".preset")).Trim():Selected.Id;
                otherPorts=OtherPorts(current,Selected.Id,rod);
                if(vpxDefaults=otherPorts.Length>0 || StrayThresholds(current,Selected.Id,rows)){
                    feedback.Text="VPX's Xbox 360 defaults are on the X-Arcade. Restore default actions and save to undo them.";
                    if(IsHandleCreated)BeginInvoke((MethodInvoker)OfferUndo);
                }
            }
        }
        void BeginDetect() {
            if (detecting) {
                EndDetect("Detection cancelled.");
                return;
            }
            foreach (PullInput p in allAxes) {
                p.Start = p.Value;
                p.Peak = 0;
            }
            detecting = true;
            detectUntil = DateTime.UtcNow.AddSeconds(12);
            detect.Text = "Cancel detection";
            apply.Enabled = learn.Enabled = showAxes.Enabled = pull.Enabled = reverse.Enabled = tunePlunger.Enabled = false;
            feedback.Text = "Pull the physical plunger fully, hold briefly, then release. Keep the sticks " +
                            "and other controls still.";
        }
        void EndDetect(string message) {
            detecting = false;
            detect.Text = "Detect plunger";
            apply.Enabled = learn.Enabled = showAxes.Enabled = pull.Enabled = reverse.Enabled = true;
            tunePlunger.Enabled=Pull!=null;
            feedback.Text = message;
        }
        void WatchPull() {
            foreach (PullInput p in allAxes) {
                int delta = p.Value - p.Start;
                if (Math.Abs(delta) > Math.Abs(p.Peak))
                    p.Peak = delta;
            }
            var ranked = allAxes.OrderByDescending(p => Math.Abs(p.Peak)).ToArray();
            if(ranked.Length==0){EndDetect("Connect a plunger and refresh.");return;}
            var best = ranked[0];
            if (Math.Abs(best.Peak) > 9000 && Math.Abs(best.Value - best.Start) < 3000) {
                if (ranked.Length>1 && Math.Abs(ranked[1].Peak) > Math.Abs(best.Peak) * 0.8) {
                    EndDetect("Two axes moved together. Repeat slowly or select the plunger axis manually.");
                    return;
                }
                if (Math.Abs(best.Start) > 4000) {
                    EndDetect(
                        "This axis was off center at rest. Release the plunger before starting detection.");
                    return;
                }
                ShowAxes(best);
                reverse.Checked = best.Peak < 0;
                EndDetect("Found the physical plunger on " + best + ". Pull again to check travel.");
            } else if (DateTime.UtcNow >= detectUntil)
                EndDetect("No clear pull and release. Try again with the plunger at rest.");
        }
        static string Describe(string signal) {
            if(String.IsNullOrEmpty(signal))return "Learn input";
            int n = int.Parse(signal.Split(';')[0], Inv);
            if (n >= 512)
                return "Axis " + (n - 511) + (signal.Contains(";x;") ? " negative" : " positive");
            if (n >= 256)
                return "Hat " + ((n - 256) / 4 + 1) + " " + new[] { "left", "right", "up", "down" }[n % 4];
            return "Button " + (n + 1);
        }
        void Learn() {
            if (detecting || handle == IntPtr.Zero)
                return;
            if (learning >= 0) {
                EndLearn("Learning cancelled.");
                return;
            }
            if (grid.SelectedIndices.Count == 0) {
                feedback.Text = "Select the row you want to correct first.";
                return;
            }
            learning = grid.SelectedIndices[0];
            released = false;
            apply.Enabled = detect.Enabled = false;
            learn.Text = "Cancel learning";
            feedback.Text = "Release all controls, then press the physical button at " + rows[learning].Place + ".";
        }
        void EndLearn(string message) {
            learning = -1;
            apply.Enabled = detect.Enabled = true;
            learn.Text = "Learn selected input";
            feedback.Text = message;
        }
        Action<int,int,double> preview;
        readonly PullPreview pullPreview=new PullPreview();
        readonly MotionSettings plungerMotion=MotionSettings.Load();
        bool motionEdited;
        bool softPlunger=SoftPlunger && Is109(Root);
        int guidedReturn=GuidedReturn;
        void UpdateInputs() {
            var pressed = SDL.Pressed(handle, rest,Selected.Number,preview);
            for(int axis=0;axis<2;axis++){
                int raw=axis>=rest.Length?0:SDL.SDL_GetJoystickAxis(handle,axis);
                if(preview!=null)preview(axis,raw,SDL.SDL_GetTicksNS()/1e6);
                int rawAxis=(int)Math.Round(raw*100.0/32768);
                currentAxes[axis]=rawAxis;
                if(DateTime.UtcNow>=until[axis] || Math.Abs(rawAxis)>Math.Abs(peak[axis])){
                    peak[axis]=rawAxis;
                    until[axis]=DateTime.UtcNow.AddMilliseconds(850);
                }
            }
            nudgeReadout.Text="Now "+currentAxes[0]+"/"+currentAxes[1]+"%    Peak "+peak[0]+"/"+peak[1]+"% (X/Y)";
            if (SDL.SDL_JoystickConnected(handle) == 0)
                throw new Exception("Disconnected. Reconnect and click Refresh.");
            if (detecting) {
                WatchPull();
                return;
            }
            UpdatePlungerMeter();
            if (Pull != null && Pull.Handle == handle)
                pressed.Remove(Axis(Pull.Index, true));
            if (Pull != null && Pull.Handle == handle)
                pressed.Remove(Axis(Pull.Index, false));
            if (learning >= 0) {
                if (pressed.Count == 0)
                    released = true;
                else if (released && pressed.Count == 1) {
                    string signal = pressed.First();
                    int other = Array.FindIndex(rows, r => r.Signal == signal);
                    if(other>=0 && other!=learning && rows[learning].Signal==""){
                        if(rows[learning].Actions.Length>0){
                            EndLearn("This shares "+rows[other].Place+". Clear this row's draft actions and learn again to link them.");
                            return;
                        }
                        rows[learning].Shared=signal;
                        RefreshLabels();
                        EndLearn("Shared with "+rows[other].Place+". Edit either position for both. Save to remember.");
                        return;
                    }
                    // Keep linked positions together when their primary input is reassigned.
                    string oldSignal=rows[learning].Signal;
                    if(oldSignal!="" && oldSignal!=signal){
                        foreach(var r in rows){
                            if(r.Shared==oldSignal)r.Shared=signal;
                            else if(other>=0 && r.Shared==signal)r.Shared=oldSignal;
                        }
                    }
                    if (other >= 0 && other != learning) {
                        rows[other].Signal = rows[learning].Signal;
                        grid.Items[other].SubItems[2].Text = Describe(rows[other].Signal);
                    }
                    if(model==Generic && oldSignal=="" && rows[learning].Actions.Length==0){
                        string current=InitialSettings(ControlSource);
                        string binding=Selected.Id+";"+signal;
                        rows[learning].Actions=Actions.Keys.Where(a=>Read(current,"Input","Mapping."+a)
                            .Split('|').Any(part=>part.Trim()==binding)).ToArray();
                    }
                    rows[learning].Shared="";rows[learning].Signal = signal;RefreshLabels();
                    grid.Items[learning].SubItems[2].Text = Describe(signal);
                    EndLearn(other >= 0 && other != learning
                                 ? "Swapped with " + rows[other].Label + ". Test both buttons."
                                 : "Learned " + Describe(signal) + ".");
                }
            } else if (pressed.Count > 0)
                feedback.Text = "Detected " + String.Join(", ", pressed.Select(Describe)) + ".";
            for (int i = 0; i < rows.Length; i++) {
                Color color = pressed.Contains(rows[Source(i)].Signal) ? PressedRow : Field;
                if (grid.Items[i].BackColor != color)
                    grid.Items[i].BackColor = color;
            }
        }
        double RawPull(PullInput input){
            return input.Value*(reverse.Checked?-1:1)/32768.0;
        }
        void UpdatePlungerMeter(){
            var input=Pull;
            travel.Value=input==null?0:(int)Math.Round(input.Tune.MappedPull(pullPreview.Read(plungerMotion,RawPull(input)))*100);
            percent.Text=input==null?"":travel.Value+"%";
        }
        void TunePlunger(){
            var input=Pull;
            if(input==null || SDL.SDL_JoystickConnected(input.Handle)==0){
                feedback.Text="Select a connected plunger axis first.";
                return;
            }
            if(detecting || learning>=0){
                feedback.Text="Finish input detection or learning first.";
                return;
            }
            using(var editor=new PlungerEditor(input.ToString(),input.Tune,plungerMotion,
                ()=>SDL.SDL_JoystickConnected(input.Handle)==0?(double?)null:RawPull(input),softPlunger,Is109(Root),guidedReturn)){
                if(editor.ShowDialog(this)!=DialogResult.OK || SDL.SDL_JoystickConnected(input.Handle)==0)return;
                plungerMotion.CopyPlunger(editor.Motion);
                motionEdited=true;
                softPlunger=editor.Soft;
                guidedReturn=editor.Guided;
                input.Tune=editor.Result();
                input.TuningEdited=true;
            }
            UpdatePlungerMeter();
            feedback.Text="Plunger tuning ready. Use Save all to apply it in VPX.";
        }

        sealed class NudgeEditor : Form {
            readonly ComboBox mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
            readonly NumericUpDown strength,weight,plumb,settle;
            XArcadeSample xArcadeFilter;
            bool XArcadeMode{get{return mode.SelectedIndex==2;}}
            const string IntentHelp="Intent Sensor (VPX)\n"+
                "VPX looks for the strongest moment of a push, then rocks its own simulated\n"+
                "full-size cabinet from it. The ball follows that cabinet.\n"+
                "Good: forgiving with any sensor, and smaller rebounds are ignored.\n"+
                "Watch for: the simulated cabinet keeps rocking for over a second, so the\n"+
                "ball jiggles after a hard slap. Quick repeat taps can be missed.\n"+
                "Anti-Jiggy below cleans the signal before VPX sees it.";
            const string DirectHelp="Cabinet Sensor (direct, VPX)\n"+
                "VPX moves the ball by exactly what the sensor reports, scaled by strength\n"+
                "and cabinet weight. Nothing is added and nothing is removed.\n"+
                "Good: a real cabinet with a calibrated, low-noise motion sensor.\n"+
                "Watch for: any ringing in the sensor reaches the ball. The X-Arcade tilt\n"+
                "sensor swings many times after one slap, so expect jiggle on that hardware.\n"+
                "Anti-Jiggy below cleans the signal before VPX sees it.";
            const string XArcadeHelp="X-Arcade Sensor (DockAlign)\n"+
                "Built for the X-Arcade tilt sensor. DockAlign removes the sensor's own\n"+
                "ringing so one slap is one push, then plays that push through a copy of\n"+
                "VPX's simulated cabinet with a settle time you choose.\n"+
                "Good: one push and one return per slap. Deliberate side-to-side shaking\n"+
                "still gets through for outlane saves.\n"+
                "Watch for: front taps closer together than half a second count as one.\n"+
                "VPX runs in its direct mode with cabinet weight fixed at 113 kg.\n"+
                "Anti-Jiggy is not used. Other cabinets may ring differently.";
            const string SettleHelp="How quickly the simulated cabinet stops moving after a push.\n"+
                "0% is VPX's own cabinet: it rocks for over a second, as in Intent mode.\n"+
                "50% gives one clear return and stops in about a fifth of a second. Start here.\n"+
                "100% stops almost at once, with a short, firm return.\n"+
                "Lower it for more cabinet sway. Raise it if the ball wobbles after a slap.";
            readonly CheckBox setPlumb;
            readonly NumericUpDown[] dead=new NumericUpDown[2],scale=new NumericUpDown[2],limit=new NumericUpDown[2];
            readonly CheckBox[] reverse=new CheckBox[2];
            public readonly Label peaks=new Label();
            T Add<T>(T c,string text,int x,int y,int w,int h) where T:Control{
                if(!(c is NumericUpDown))c.Text=text;
                c.SetBounds(x,y,w,h);Controls.Add(c);return c;
            }
            NumericUpDown Number(int x,int y,decimal max,int digits,decimal step){
                return Add(new NumericUpDown{Maximum=max,DecimalPlaces=digits,Increment=step},"",x,y,151,29);
            }
            readonly WrapTip tips=new WrapTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=24000,ShowAlways=true};
            protected override void Dispose(bool disposing){
                if(disposing){tips.Dispose();if(layer!=IntPtr.Zero){FreeLibrary(layer);layer=IntPtr.Zero;}}
                base.Dispose(disposing);
            }
            void Help(string message,params Control[] targets){
                foreach(var target in targets){
                    tips.SetToolTip(target,message);
                    // The number field and spinner arrows have their own window handles.
                    foreach(Control child in target.Controls)Help(message,child);
                }
            }
            void AxisHelp(int j){
                decimal cap=limit[j].Value,unit=scale[j].Value;
                decimal raw=dead[j].Value+(100-dead[j].Value)*cap;
                string axis=j==0?"Side (X)":"Front (Y)";
                Help(axis+"\n"+scaleHelp+"\nThe maximum before filtering and strength is "+
                    (unit*cap).ToString("0.###",Inv)+" m/s².",scale[j]);
                Help(axis+"\n"+limitHelp+"\nWith these settings the cap starts at "+raw.ToString("0.##",Inv)+
                    "% raw travel.",limit[j]);
            }
            const string scaleHelp="Sets how strongly VPX reads this axis across its whole range.\nAt 9.81, full input with Limit 1 represents about 1 g.\nDouble the scale and the same tap sends twice the acceleration.\nUse Nudge strength first if both directions feel too strong.";
            const string limitHelp="Caps strong hits while leaving smaller inputs below the cap unchanged.\n1 allows the full range. At 0.5 the signal stops growing halfway through it.\nThis cannot shorten rocking already in progress.";
            const string deadHelp="Ignores small movements around center. At 15%, readings from −15% to +15% give zero.\nVPX stretches the remaining range to full travel. Raise this just above idle noise.\nLower it if gentle taps disappear.";
            const string reverseHelp="Flips direction on this axis without changing sensitivity.\nIf side nudges go the wrong way, reverse X. If front taps fail, try reversing Y.\nIn Intent mode front taps register in one direction only, so try Reverse if they do nothing.";
            readonly NumericUpDown smoothing,suppression,recovery;
            // Shown in place of the three filter fields while X-Arcade Sensor is chosen. A greyed number reads as a locked setting.
            readonly System.Collections.Generic.List<Label> unusedFilters=new System.Collections.Generic.List<Label>();
            readonly TraceGraph[] graphs={new TraceGraph(),new TraceGraph()};
            readonly Label[] output={new Label(),new Label()};
            readonly NudgeState[] states=new NudgeState[2];
            readonly double[] previousTime=new double[2];
            IntPtr layer;
            FilterSample filter;

            public void StartPreview(){
                layer=LoadLibraryW(Path.Combine(Home,"layer","DockAlign.dll"));
                IntPtr proc=layer==IntPtr.Zero?IntPtr.Zero:GetProcAddress(layer,"DockAlignNudge");
                IntPtr ring=layer==IntPtr.Zero?IntPtr.Zero:GetProcAddress(layer,"DockAlignXArcadeNudge");
                if(proc==IntPtr.Zero || ring==IntPtr.Zero)throw new IOException("Update layer/DockAlign.dll alongside DockAlign.exe to preview nudges.");
                filter=(FilterSample)Marshal.GetDelegateForFunctionPointer(proc,typeof(FilterSample));
                xArcadeFilter=(XArcadeSample)Marshal.GetDelegateForFunctionPointer(ring,typeof(XArcadeSample));
            }
            public void Sample(int axis,int raw,double now){
                now=Math.Max(now,previousTime[axis]);
                double elapsed=now-previousTime[axis];
                previousTime[axis]=now;
                double value=raw/32768.0;
                double threshold=(double)dead[axis].Value/100;
                double input=Math.Sign(value)*Math.Max(0,Math.Abs(value)-threshold)/(1-threshold);
                double filtered=XArcadeMode?xArcadeFilter(axis,(int)settle.Value,value,elapsed,threshold)
                    :filter(ref states[axis],input,elapsed,(int)smoothing.Value,(int)suppression.Value,(int)recovery.Value);
                double capped=Math.Sign(filtered)*Math.Min(Math.Abs(filtered),(double)limit[axis].Value);
                double mapped=capped*(double)scale[axis].Value*(reverse[axis].Checked?-1:1)*(double)strength.Value/100;
                output[axis].Text=String.Format(Inv,"Mapped estimate   {0:+0.00;-0.00;0.00} m/s²",mapped);
                graphs[axis].Push(now,value,filtered);
            }
            public void SetMotion(MotionSettings settings){
                smoothing.Value=settings.Smooth;
                suppression.Value=settings.Suppression;
                recovery.Value=settings.Recovery;
            }
            public void ApplyMotion(MotionSettings settings){
                settings.Smooth=(int)smoothing.Value;
                settings.Suppression=(int)suppression.Value;
                settings.Recovery=(int)recovery.Value;
            }
            NumericUpDown FilterField(string name,int y,int min,int max,int step,string message){
                var label=Add(new Label(),name,20,y+3,258,27);
                var field=Number(286,y,max,0,step);
                field.Minimum=min;
                field.AccessibleName=name;
                Help(message,label,field);
                var unused=Add(new Label{BackColor=Field,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft,BorderStyle=BorderStyle.FixedSingle,Visible=false},
                    "Not used",286,y,151,25);
                Help("X-Arcade Sensor does not use this filter. Your value is kept for the other sensor types.",unused);
                unusedFilters.Add(unused);
                return field;
            }
            public NudgeEditor(NudgeTune current,bool xArcade){
                Text=Brand+"   /   Nudge tuning";Font=new Font("Segoe UI",10);BackColor=Color.White;
                AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);AutoScroll=true;
                ClientSize=new Size(Math.Min(960,Screen.PrimaryScreen.WorkingArea.Width-40),Math.Min(674,Screen.PrimaryScreen.WorkingArea.Height-70));StartPosition=FormStartPosition.CenterParent;
                FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
                Banner(this,"Nudge tuning","Cabinet defaults    /    Preview excludes table overrides    /    Hover for help",72);
                var modeLabel=Add(new Label(),"Nudge sensor type",20,98,200,25);
                mode.Items.AddRange(new object[]{"Intent Sensor","Cabinet Sensor (direct)"});
                if(xArcade)mode.Items.Add("X-Arcade Sensor (DockAlign)");
                Add(mode,"",234,94,315,30);
                var hint=Add(new Label{ForeColor=Color.FromArgb(203,188,255)},"",20,133,529,44);
                var strengthLabel=Add(new Label(),"Nudge strength (%)",20,185,205,25);strength=Number(234,181,200,1,5);
                var weightLabel=Add(new Label(),"Cabinet weight (kg)",20,221,205,25);weight=Number(234,217,200,2,1);
                var inactiveWeight=Add(new Label{BackColor=Field,ForeColor=Muted,
                    TextAlign=ContentAlignment.MiddleLeft,BorderStyle=BorderStyle.FixedSingle},"Unused in Intent",234,217,151,25);
                var settleLabel=Add(new Label(),"Cabinet settle (%)",20,221,205,25);settle=Number(234,217,100,0,5);
                settle.Value=50;settle.AccessibleName="Cabinet settle in percent";
                Help(SettleHelp,settleLabel,settle);
                Help("Chooses how a slap on the cabinet becomes a push on the ball.\n\n"+
                    "Intent Sensor: VPX finds each push and rocks a simulated cabinet. Works with any sensor.\n"+
                    "Cabinet Sensor (direct): the ball follows the sensor exactly. For a calibrated sensor.\n"+
                    (xArcade?"X-Arcade Sensor: built for the X-Arcade. One slap gives one push and one return.\n":"")+
                    "\nPick a type and hover over the list for detail.",modeLabel);
                Help("Adjusts both directions together. Start at 60%, or 80% with X-Arcade Sensor. Try changes of 5 or 10 percentage points.\nIn Intent mode a lower value can also make gentle taps harder to trigger.",strengthLabel,strength);
                Help("Only direct Cabinet Sensor mode uses this weight to calculate force.\nChanging it has no effect in Intent mode.",weightLabel,weight,inactiveWeight);
                mode.SelectedIndexChanged+=(s,e)=>{
                    weight.Enabled=weight.Visible=mode.SelectedIndex==1;inactiveWeight.Visible=mode.SelectedIndex==0;
                    weightLabel.Visible=!XArcadeMode;settleLabel.Visible=settle.Visible=settle.Enabled=XArcadeMode;
                    hint.Text=XArcadeMode?"Built for the X-Arcade tilt sensor. One slap gives one push and one return. Start with 50% settle. Anti-Jiggy is not used."
                        :weight.Enabled?"Direct mode uses measured motion and cabinet weight. Use it with a calibrated sensor."
                        :"Intent mode looks for a push and lets VPX's simulated cabinet rock from it. Adjust strength in small steps. Cabinet weight is unused.";
                    Help(XArcadeMode?XArcadeHelp:weight.Enabled?DirectHelp:IntentHelp,mode,hint);
                    if(smoothing!=null)foreach(var field in new[]{smoothing,suppression,recovery})field.Enabled=field.Visible=!XArcadeMode;
                    foreach(var unused in unusedFilters)unused.Visible=XArcadeMode;
                    // With no saved angle, suggest the tight one only alongside the X-Arcade Sensor it was tuned with.
                    if(plumb!=null && !current.PlumbAngle.HasValue && !setPlumb.Checked)plumb.Value=TiltLevels[XArcadeMode && Is109(Root)?PresetTilt:2];
                    for(int j=0;j<2;j++){states[j]=new NudgeState();}
                };
                string[] names={"Dead zone (%)","Unit scale (m/s²)","Limit (0 to 1)","Reversed axis"};
                string[] explanations={deadHelp,scaleHelp,limitHelp,reverseHelp};
                for(int i=0;i<4;i++)Help(explanations[i],Add(new Label(),names[i],20,293+i*35,201,26));
                for(int j=0;j<2;j++){
                    int x=234+164*j;
                    Help(j==0?"Left and right cabinet motion, shared with the horizontal stick axis.":"Front and back cabinet motion, shared with the vertical stick axis.",Add(new Label{Font=new Font(Font,FontStyle.Bold)},j==0?"Side (X)":"Front (Y)",x,259,150,25));
                    dead[j]=Number(x,289,30,2,1);scale[j]=Number(x,324,10000,6,.5m);
                    limit[j]=Number(x,359,1,6,.05m);reverse[j]=Add(new CheckBox(),"Reverse",x,393,150,25);
                    Help(deadHelp,dead[j]);Help(reverseHelp,reverse[j]);
                    int axis=j;
                    foreach(var number in new[]{dead[j],scale[j],limit[j]})
                        number.ValueChanged+=(s,e)=>AxisHelp(axis);
                    AxisHelp(axis);
                }
                Help("X is side motion. Y is front motion. Both readings include the left stick.\nNow is the current raw input. Peak briefly holds the strongest recent reading.\nBoth are measured before the dead zone, scale, limit and VPX filtering.",peaks);
                Add(peaks,"Waiting for cabinet input",20,425,528,28).ForeColor=Teal;
                peaks.BackColor=Tint;peaks.TextAlign=ContentAlignment.MiddleCenter;
                smoothing=FilterField("Anti-Jiggy smoothing (ms)",473,0,100,5,
                    SmoothHelp);
                suppression=FilterField("Rebound suppression (%)",511,0,100,5,
                    SuppressHelp);
                recovery=FilterField("Recovery time (ms)",549,0,1000,10,
                    RecoveryHelp);
                Add(new Label{Font=new Font(Font,FontStyle.Bold)},"Live cabinet motion",583,96,350,26);
                Add(new Label{ForeColor=WizardAccent},"Raw input",583,131,112,24);
                Add(new Label{ForeColor=Teal},"After dead zone and filters",705,131,234,24);
                for(int j=0;j<2;j++){
                    int y=171+j*167;
                    Add(new Label(),j==0?"Side (X)":"Front (Y)",583,y,100,24);
                    Add(output[j],"Waiting for input",688,y,254,24);
                    Add(graphs[j],"",583,y+30,354,116);
                    graphs[j].AccessibleName=j==0?"Side motion history":"Front motion history";
                    Help("Last three seconds. Center is zero. The edges are full travel.\nPurple shows the sensor. Green shows the filtered signal before VPX physics.\nIf both directions hit the edges on one slap, repeat more gently to check for clipping.",graphs[j]);
                    Help("Estimate using the axis limit, scale, direction and strength. VPX then applies its own sensor mode and table physics.",output[j]);
                }
                Add(new Label{ForeColor=Muted},"Watch for a second kick after one slap. Then try two deliberate taps. Hover over each filter for tips.",583,514,354,48);
                setPlumb=Add(new CheckBox(),"Change tilt threshold (degrees)",583,563,240,29);
                plumb=Number(827,563,15,2,.05m);plumb.Width=110;
                // The box always opens clear, so say what is saved: a greyed number alone reads as unsaved.
                var savedTilt=Add(new Label{Name="SavedTilt",ForeColor=Teal},TiltSaved(current.PlumbAngle),583,591,354,21);
                plumb.Minimum=.15m;plumb.AccessibleName="Plumb threshold in degrees";
                plumb.Value=current.PlumbAngle ?? TiltLevels[2];
                plumb.Enabled=false;
                setPlumb.CheckedChanged+=(s,e)=>plumb.Enabled=setPlumb.Checked;
                // The reference angles were measured on VPX 10.9, so only 10.9 sees them.
                bool measured=Is109(Root);
                string tiltHelp="VPX tilts when the simulated plumb bob swings past this angle. Smaller angles tilt sooner.\n"+
                    "Change it 0.25 degrees at a time on one table, since tables count warnings differently.\n"+
                    "Your nudge strength and filters stay as they are.\n\n"+
                    (measured?"4.00 is where VPX 10.9 starts, and is loose.\n"+
                        "3.40 sits in between. Ghostie's nudge defaults set it.\n"+
                        "2.85 is tight and competitive.":
                        "DockAlign's suggested angles are for VPX 10.9. On this version, adjust by feel.");
                Help("Check to turn simulated tilt on and save this angle with Save nudge.\n"+
                    "The box opens clear every time. The line below shows the angle that is saved.\n"+
                    "Leave clear to keep the tilt settings VPX already has. Clearing it does not turn tilt off.\n\n"+tiltHelp,setPlumb);
                Help(tiltHelp,plumb);
                Help("The tilt angle saved for VPX right now. The box beside it opens clear every time, even after a save.\n"+
                    "Save nudge with the box clear leaves this angle as it is.",savedTilt);
                var neutral=Add(new Button(),"Filter defaults",20,617,145,34);
                neutral.Click+=(s,e)=>SetMotion(new MotionSettings());
                Help("Sets smoothing, rebound suppression and recovery to zero. Keeps sensor calibration, strength and plunger settings. Choose Save nudge to apply.",neutral);
                Button start=null;
                if(xArcade){
                    start=Add(new Button(),"Ghostie's defaults",175,617,175,34);
                    start.Click+=(s,e)=>{
                        var preset=GhostieAxes();
                        ShowTune(preset);
                        if(preset.PlumbAngle.HasValue){plumb.Value=preset.PlumbAngle.Value;setPlumb.Checked=true;}
                        SetMotion(GhostieFilters(new MotionSettings()));
                    };
                    Help(GhostieSummary()+"\n\nSave nudge applies the full preset, including linked VPX settings.\n"+
                        "To change tilt alone, skip this button and check Change tilt threshold instead.",start);
                }
                var closeNote=Add(new Label(),"Close VPX before saving.",xArcade?372:187,623,270,27);
                // Filter defaults zeroes the three filters X-Arcade Sensor does not use, so it is offered with the other sensor types only.
                mode.SelectedIndexChanged+=(s,e)=>{
                    neutral.Visible=!XArcadeMode;
                    if(start!=null)start.Left=XArcadeMode?20:175;
                    closeNote.Left=XArcadeMode?217:xArcade?372:187;
                };
                CancelButton=Add(new Button{DialogResult=DialogResult.Cancel},"Cancel",695,617,100,34);
                AcceptButton=Add(new Button{DialogResult=DialogResult.OK},"Save nudge",808,617,129,34);
                Help("Discard all changes in this window, including any preset you selected.",(Control)CancelButton);
                Help("Close VPX first. Saves your nudge settings and keeps a backup.\nIf automatic alignment is on, tables you launch from VPX itself get them too.\nReopen your table to test.",(Control)AcceptButton);
                Style(this,(Button)AcceptButton);
                ShowTune(current);
                SetMotion(MotionSettings.Load());
            }
            public static string TiltSaved(decimal? angle){
                return angle.HasValue?"Saved now: "+angle.Value.ToString("0.00",Inv)+" degrees. Check the box to change it.":"No tilt angle saved yet. Check the box to set one.";
            }
            // Shown after Save nudge, so a save says what happened to tilt either way.
            public static string TiltReceipt(decimal? written,decimal? before){
                return written.HasValue?"Tilt threshold saved at "+written.Value.ToString("0.00",Inv)+" degrees.":
                    before.HasValue?"Tilt threshold left at "+before.Value.ToString("0.00",Inv)+" degrees.":"Tilt left as VPX has it.";
            }
            void ShowTune(NudgeTune t){
                mode.SelectedIndex=-1;
                mode.SelectedIndex=t.Settle>=0 && mode.Items.Count>2?2:t.Mode-1;
                if(t.Settle>=0)settle.Value=t.Settle;
                strength.Value=t.Strength;weight.Value=t.Weight;
                for(int j=0;j<2;j++){
                    dead[j].Value=t.Dead[j];scale[j].DecimalPlaces=Math.Abs(t.Scale[j])*100000%1==0?5:6;
                    scale[j].Value=Math.Abs(t.Scale[j]);
                    limit[j].DecimalPlaces=t.Limit[j]*100%1==0?2:6;
                    reverse[j].Checked=t.Scale[j]<0;limit[j].Value=t.Limit[j];
                }
            }
            public NudgeTune Result(){
                var t=new NudgeTune{Mode=XArcadeMode?2:mode.SelectedIndex+1,Settle=XArcadeMode?(int)settle.Value:-1,
                    Strength=strength.Value,Weight=XArcadeMode?113:weight.Value,
                    PlumbAngle=setPlumb.Checked?(decimal?)plumb.Value:null};
                for(int j=0;j<2;j++){
                    t.Dead[j]=dead[j].Value;t.Scale[j]=scale[j].Value*(reverse[j].Checked?-1:1);t.Limit[j]=limit[j].Value;
                }
                return t;
            }
        }
        void TryTune(){
            try{
                if(Selected==null || handle==IntPtr.Zero)throw new Exception("Select the main cabinet port first.");
                string id=Selected.Id,current=InitialSettings(ControlSource);
                var loaded=NudgeTune.Load(current,id);
                if(loaded.Mode==2)loaded.Settle=XArcadeSettle();
                using(var f=new NudgeEditor(loaded,model==XR)){
                    EventHandler live=(s,e)=>f.peaks.Text=nudgeReadout.Text;
                    f.peaks.Text=nudgeReadout.Text;nudgeReadout.TextChanged+=live;
                    try{
                        f.StartPreview();
                        preview=f.Sample;
                        if(f.ShowDialog(this)!=DialogResult.OK)return;
                    }finally{preview=null;nudgeReadout.TextChanged-=live;}
                    using(Guard()){
                        var motion=MotionSettings.Load();
                        f.ApplyMotion(motion);
                        CheckControlSnapshot(current);
                        SaveTune(id,f.Result(),current,motion);
                        loadedControls=InitialSettings(ControlSource);
                    }
                    MessageBox.Show(this,(OwnsNormal()?"Saved to DockAlign and direct VPX launches. Reopen your table.":"Saved to the DockAlign profile. Reopen your table.")+"\n\n"+NudgeEditor.TiltReceipt(f.Result().PlumbAngle,loaded.PlumbAngle),"Nudge settings");
                }
            }catch(Exception e){MessageBox.Show(this,e.Message,"Nudge settings");}
        }
        int SelectedRow(){return grid.SelectedIndices.Count==0?-1:grid.SelectedIndices[0];}
        static string ActionDetail(Binding r){
            return (r.Alt?"Alt button. ":"")+String.Join(" + ",r.Actions.Select(a=>Actions[a]))+
                (r.AltActions.Length==0?"":"\nWith Alt held: "+String.Join(" + ",r.AltActions.Select(a=>Actions[a])));
        }
        // Shown after a row's action when it has an Alt action. The live map cuts the text here.
        internal const string AltMark="   ·   Alt: ";
        int Source(int i){
            if(rows[i].Shared=="")return i;
            int owner=Array.FindIndex(rows,r=>r.Signal==rows[i].Shared);
            return owner<0?i:owner;
        }
        void RefreshLabels(){
            AssignGroups(rows);
            for(int i=0;i<rows.Length;i++){
                var src=rows[Source(i)];
                var item=grid.Items[i];
                item.ForeColor=src.Group==""?Light:src.LinkColor;
                item.SubItems[1].Text=src.Label+(src.AltActions.Length==0?"":AltMark+ShortAction(src.AltActions));
                item.SubItems[2].Text=(src.Group==""?"":src.Group+"  ")+Describe(src.Signal);
                item.ToolTipText=rows[i].Place+"\n"+(src.Actions.Length==0 && src.AltActions.Length==0 && !src.Alt?"Unassigned":ActionDetail(src))+"\n"+
                    (src.Group==""?"Double-click to edit actions.":"Changes also apply to "+String.Join(", ",rows.Where(x=>x!=rows[i] && x.Group==src.Group).Select(x=>x.Place))+".");
            }
        }
        void SetActions(int i,string[] actions){
            i=Source(i);
            rows[i].Actions=actions.ToArray();
            RefreshLabels();
            feedback.Text=rows[i].Signal=="" && actions.Length>0?"Use Learn selected input for this position before saving.":"Changed "+rows[i].Place+". Save to apply.";
        }
        bool Editable(int i){
            if(learning>=0 || detecting || i<0 || i>=grid.Items.Count){feedback.Text="Select a position after finishing input detection.";return false;}
            return true;
        }
        void EditActions(int i,IWin32Window owner){
            if(!Editable(i))return;
            i=Source(i);
            using(var f=new ActionEditor(rows[i],VpxFirmware))if(f.ShowDialog(owner)==DialogResult.OK){
                if(VpxFirmware){
                    if(f.IsAlt)foreach(var r in rows)r.Alt=false;
                    rows[i].Alt=f.IsAlt;rows[i].AltActions=f.AltResult;
                }
                SetActions(i,f.Result);
            }
        }
        void Exchange(int i,int j){
            i=Source(i);j=Source(j);if(i==j)return;
            var oldAlt=rows[i].AltActions;rows[i].AltActions=rows[j].AltActions;rows[j].AltActions=oldAlt;
            var old=rows[i].Actions;SetActions(i,rows[j].Actions);SetActions(j,old);
        }
        void SwapActions(){
            int i=SelectedRow();if(!Editable(i))return;
            using(var f=new Form{Text=Brand+"   /   Swap actions",Font=Font,StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(462,158),MaximizeBox=false}){
                var pick=new ComboBox{Left=18,Top=52,Width=422,DropDownStyle=ComboBoxStyle.DropDownList};
                for(int j=0;j<rows.Length;j++)pick.Items.Add(rows[j].Place+"   /   "+rows[Source(j)].Label);
                pick.SelectedIndex=i;
                var ok=new Button{Text="Swap",Left=325,Top=101,Width=115,Height=35,DialogResult=DialogResult.OK};
                f.Controls.AddRange(new Control[]{new Label{Left=18,Top=18,Width=423,Text="Swap "+rows[i].Place+" with"},pick,ok});
                Style(f,ok);
                if(f.ShowDialog(this)==DialogResult.OK && pick.SelectedIndex!=i)Exchange(i,pick.SelectedIndex);
            }
        }
        void SaveChanges(bool all){
            try{if(all)Apply();else SaveButtons();}
            catch(Exception e){MessageBox.Show(this,e.Message,"Save controls");}
        }
        void CheckReady(){
            if(learning>=0 || detecting)throw new Exception("Finish input detection first.");
            if(Selected==null || handle==IntPtr.Zero || SDL.SDL_JoystickConnected(handle)==0 || grid.Items.Count==0)
                throw new Exception("Reconnect the cabinet and refresh.");
        }
        void SaveButtons(){SaveProfileChanges(false);}
        void Apply(){SaveProfileChanges(true);}
        void SaveProfileChanges(bool all){
            using(Guard())WriteProfileChanges(all);
        }
        void CheckControlSnapshot(string current){
            if(Is109(Root) && loadedControls!=current)
                throw new IOException("VPX settings changed. Reopen Controls to load the latest calibration.");
        }
        void WriteProfileChanges(bool all){
            RequireInputTarget();
            CheckReady();
            string id=Selected.Id;
            if(all && (Pull==null || SDL.SDL_JoystickConnected(Pull.Handle)==0))
                throw new Exception("Select a connected plunger axis, or use Save buttons only to leave analog controls alone.");
            bool sync=OwnsNormal();
            if(sync || Is109(Root))RequireClosed();
            Directory.CreateDirectory(InputData);
            string marker=Path.Combine(InputData,id+".preset");
            string previous=File.Exists(marker)?File.ReadAllText(marker).Trim():id;
            string rodAfter=all?Pull.Device.Id:previous;
            Func<string,string> clear=text=>{
                if(clearOthers)foreach(string port in otherPorts.Where(p=>p!=rodAfter))text=ClearPad(text,port);
                return text;
            };
            Func<string,string> update=text=>{
                if(clearMain)text=ClearPadActions(text,id);
                if(!all)return clear(MapButtons(text,id,rows,before,model.Name));
                if(previous!=Pull.Device.Id && Uses(Read(text,"Input","Mapping.Plunger0.Position"),previous)){
                    text=Put(text,"Input","Mapping.Plunger0.Position","");
                    text=Put(text,"Input","Mapping.Plunger0.Velocity","");
                }
                // The speed axis follows the plunger to whichever stick it is saved on.
                return clear(SoftPlungerMapping(MapCabinet(text,id,rows,before,analog.Checked,Pull.Device.Id,Pull.Index,reverse.Checked,model.Name,
                    Pull.TuningEdited?Pull.Tune:(PlungerTune?)null),softPlunger));
            };
            string stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff",Inv);
            string old=InitialSettings(ini),next=update(old);
            string normal=sync?File.ReadAllText(Normal,Bytes):null;
            CheckControlSnapshot(sync?normal:old);
            string merged=sync?update(normal):null;
            var changes=new Dictionary<string,string>();
            if(all && motionEdited){
                var motion=MotionSettings.Load();
                motion.CopyPlunger(plungerMotion);
                changes[FilterFile]=motion.Encode();
            }
            if(all && softPlunger!=SoftPlunger)changes[PlungerSpeedFile]=softPlunger?"on":"off";
            if(all && guidedReturn!=GuidedReturn)changes[GuidedReturnFile]=guidedReturn.ToString(Inv);
            changes[ini]=next;
            changes[model.SignalFile(id)]=SignalText(rows);
            changes[marker]=all?Pull.Device.Id:previous;
            if(sync)changes[Normal]=merged;
            // Stage every value before writing. Restore completed writes if another profile is locked.
            var originals=changes.Keys.ToDictionary(path=>path,path=>File.Exists(path)?File.ReadAllText(path,Bytes):null);
            if((originals[ini]!=null&&originals[ini]!=old)||(sync&&originals[Normal]!=normal))
                throw new IOException("Settings changed during setup. Reopen controls and try again.");
            Write(Path.Combine(Data,(all?"before-controls-":"before-buttons-")+stamp+".ini"),old,Bytes);
            if(sync)Write(Path.Combine(Data,"before-normal-"+stamp+".ini"),normal,Bytes);
            foreach(string path in new[]{marker,model.SignalFile(id)})
                if(originals[path]!=null)File.Copy(path,path+"."+stamp+".bak");
            SaveControlFiles(changes,originals);
            if(model==XR)ExportWheelLabels(sync?merged:next,id);
            before=rows.Select(r=>r.Signal).ToArray();
            foreach(var r in rows)r.WasAlt=r.Alt;
            clearMain=false;
            DialogResult=DialogResult.OK;
        }
    }
}

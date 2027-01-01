using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

sealed partial class DockAlign {
    // X-Arcade plunger filter. DockAlign drives a speed axis for the plunger so VPX
    // stops reading a hand-guided return as a release: see "Plunger speed" in Motion.h.
    // The layer acts on it only while settings/plunger-speed.txt holds "on", so a
    // speed axis mapped by the plunger's own hardware is never taken over.
    static string PlungerSpeedFile {get{return Path.Combine(Data,"plunger-speed.txt");}}
    static bool SoftPlunger {get{return File.Exists(PlungerSpeedFile) && File.ReadAllText(PlungerSpeedFile).Trim()=="on";}}
    // Guided return strength, 10 to 100%: how hard a plunger guided home by hand pushes the ball.
    // 100, or no file, leaves the push as it is. See "Guided return strength" in Motion.h.
    static string GuidedReturnFile {get{return Path.Combine(Data,"guided-return.txt");}}
    static int GuidedReturn {get{
        int value;
        return File.Exists(GuidedReturnFile) && int.TryParse(File.ReadAllText(GuidedReturnFile).Trim(),NumberStyles.None,Inv,out value) &&
            value>=10 && value<=100?value:100;
    }}
    const string GuidedReturnHelp=
        "Softens the push the ball gets when you guide the plunger home by hand.\n"+
        "At 60% the plunger meets the ball at about 60% of your hand's speed. Try 70% first if a guided plunger knocks the ball too far.\n"+
        "100% changes nothing. A plunger you let go launches as usual.\n"+
        "Needs the X-Arcade plunger filter. The plunger in the game comes to rest a moment after your hand.";
    // Full input is 20 strokes a second. VPX's full launch is 7.7, so DockAlign
    // sends at most 38% and VPX reads at most 45%: clear of buttons at 50%.
    const string SpeedTail="V;0.000000;20.000000;0.450000";
    const string SoftPlungerHelp=
        "Stops VPX 10.9 launching the ball when you guide the plunger home by hand.\n"+
        "A plunger you let go still launches as usual.\n"+
        "Works in VR. In desktop play with this on, a released plunger launches more softly.";
    static bool OwnSpeed(string mapping){
        string[] parts=mapping.Split(';');
        return parts.Length==6 && String.Join(";",parts.Skip(2))==SpeedTail;
    }
    // Returns the settings with the speed axis mapped or cleared for the cabinet plunger.
    // Lenient leaves settings without a usable plunger unchanged instead of failing.
    static string SoftPlungerMapping(string text,bool on,bool lenient=false){
        const string key="Mapping.Plunger0.Velocity";
        string speed=Read(text,"Input",key);
        if(!on)return OwnSpeed(speed)?Put(text,"Input",key,""):text;
        string[] position=Read(text,"Input","Mapping.Plunger0.Position").Split(';');
        int axis;
        try{
            if(position.Length!=6 || position[2]!="P" || !position[0].StartsWith("SDLJoy_",StringComparison.OrdinalIgnoreCase) ||
               !int.TryParse(position[1],NumberStyles.None,Inv,out axis))
                throw new Exception("Save a plunger axis in controls first, then turn on the X-Arcade plunger filter.");
            // Sticks rest at zero. Triggers rest at one end and would read as a constant speed.
            int partner=axis==512?513:axis==513?512:axis==515?516:axis==516?515:0;
            // On the VPX firmware the plunger has Axis 6 to itself. Axis 3 is unused there and rests at zero.
            if(axis==517 && XrVpxDevice(position[0]))partner=514;
            if(partner==0)
                throw new Exception("The X-Arcade plunger filter needs the plunger on a stick axis (Axis 1, 2, 4 or 5).");
            if(speed.Length>0 && !OwnSpeed(speed))
                throw new Exception("This plunger already reports its own speed to VPX. Leave the X-Arcade plunger filter off.");
            string own=position[0]+";"+partner.ToString(Inv)+";";
            foreach(System.Text.RegularExpressions.Match line in System.Text.RegularExpressions.Regex.Matches(text,
                @"(?im)^[ \t]*Mapping\.(Nudge|Plunger)\d+\.\w+[ \t]*=[ \t]*([^\r\n]*)")){
                if(line.Value.TrimStart().StartsWith(key,StringComparison.OrdinalIgnoreCase))continue;
                if(line.Groups[2].Value.StartsWith(own,StringComparison.OrdinalIgnoreCase))
                    throw new Exception("The other axis of the plunger's stick is already a nudge or plunger sensor. The X-Arcade plunger filter needs it free.");
            }
            foreach(System.Text.RegularExpressions.Match button in System.Text.RegularExpressions.Regex.Matches(text,
                System.Text.RegularExpressions.Regex.Escape(own)+@"[ox];(-?[0-9.]+)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)){
                decimal threshold;
                if(decimal.TryParse(button.Groups[1].Value,NumberStyles.Float,Inv,out threshold) && Math.Abs(threshold)<0.45m)
                    throw new Exception("A button on the other axis of the plunger's stick triggers below 45%. Raise its threshold in VPX or leave the X-Arcade plunger filter off.");
            }
            return Put(text,"Input",key,own+SpeedTail);
        }catch(Exception){
            if(lenient)return text;
            throw;
        }
    }
    static void ApplySoftPlunger(bool on){
        if(on && !Is109(Root))throw new Exception("The X-Arcade plunger filter needs VPX 10.9.");
        RequireInputTarget();
        RequireClosed();
        string ini=PrivateIni,old=InitialSettings(ini);
        bool sync=OwnsNormal();
        string normal=sync?File.ReadAllText(Normal,Bytes):null;
        // VPX 10.9 reads the linked profile. The private copy follows when it has the plunger.
        bool direct=sync && Is109(Root);
        string next=SoftPlungerMapping(old,on,direct),merged=sync?SoftPlungerMapping(normal,on,!direct):null;
        string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff",Inv);
        Directory.CreateDirectory(Data);
        Write(Path.Combine(Data,"before-plunger-private-"+stamp+".ini"),old,Bytes);
        if(sync)Write(Path.Combine(Data,"before-plunger-normal-"+stamp+".ini"),normal,Bytes);
        RequireClosed();
        if(InitialSettings(ini)!=old || (sync && File.ReadAllText(Normal,Bytes)!=normal))
            throw new IOException("Settings changed during save. Try again.");
        var changes=new System.Collections.Generic.Dictionary<string,string>{{ini,next},{PlungerSpeedFile,on?"on":"off"}};
        if(sync)changes[Normal]=merged;
        var originals=changes.Keys.ToDictionary(path=>path,path=>File.Exists(path)?File.ReadAllText(path,Bytes):null);
        SaveControlFiles(changes,originals);
    }

    struct PlungerTune {
        public static readonly PlungerTune Default=new PlungerTune(0,1,1);
        public readonly decimal DeadZone,Scale,Limit;

        public PlungerTune(decimal deadZone,decimal scale,decimal limit){
            DeadZone=deadZone;Scale=scale;Limit=limit;
        }

        public static bool Matches(string mapping,string device,int axis){
            string[] parts=mapping.Split(';');
            int entry;
            return parts.Length==6 && String.Equals(parts[0],device,StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(parts[1],NumberStyles.Integer,Inv,out entry) && entry==512+axis && parts[2]=="P";
        }

        public static PlungerTune FromMapping(string mapping){
            string[] parts=mapping.Split(';');
            decimal dead,scale,limit;
            if(parts.Length==6 && decimal.TryParse(parts[3],NumberStyles.Float,Inv,out dead) &&
                decimal.TryParse(parts[4],NumberStyles.Float,Inv,out scale) &&
                decimal.TryParse(parts[5],NumberStyles.Float,Inv,out limit) &&
                dead>=0 && dead<1 && limit>=0 && limit<=1)
                return new PlungerTune(dead,Math.Abs(scale),limit);
            return Default;
        }

        public string Mapping(string device,int axis,bool reverse){
            return String.Format(Inv,"{0};{1};P;{2:F6};{3}{4:F6};{5:F6}",
                device,512+axis,DeadZone,reverse?"-":"",Scale,Limit);
        }

        public double MappedPull(double raw){
            double dead=(double)DeadZone;
            double adjusted=Math.Max(0,raw-dead)/(1-dead);
            return Math.Min(1,Math.Min((double)Limit,adjusted)*(double)Scale);
        }
    }

    sealed class TravelMeter : Control {
        int value;
        public int Value {
            get{return value;}
            set{if(this.value==value)return;this.value=value;Invalidate();}
        }
        public TravelMeter(Color fill,string name){
            ForeColor=fill;AccessibleName=name;AccessibleRole=AccessibleRole.ProgressBar;
            DoubleBuffered=true;
        }
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Field);
            using(var fill=new SolidBrush(ForeColor))
                e.Graphics.FillRectangle(fill,0,0,Width*value/100,Height);
            using(var border=new Pen(Line))
                e.Graphics.DrawRectangle(border,0,0,Width-1,Height-1);
        }
    }

    sealed class PullPreview {
        readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        double position;
        public double Read(MotionSettings motion,double raw){
            double elapsed=clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            double target=motion.Shape(raw);
            return position=motion.Release==0?target:Math.Max(target,position-elapsed/motion.Release);
        }
    }
    sealed class PlungerEditor : Form {
        readonly NumericUpDown dead,scale,limit,curve,release,legacy,guided;
        readonly TravelMeter rawBar=new TravelMeter(Teal,"Raw pull"),mappedBar=new TravelMeter(WizardAccent,"Mapped travel");
        readonly Label rawReadout=new Label(),mappedReadout=new Label();
        readonly WrapTip tips=new WrapTip{InitialDelay=300,ReshowDelay=100,AutoPopDelay=24000,ShowAlways=true};
        readonly Timer poll=new Timer{Interval=20};
        readonly Func<double?> readInput;
        readonly Button save;
        readonly ResponseGraph graph=new ResponseGraph();
        readonly PullPreview preview=new PullPreview();
        public readonly MotionSettings Motion;
        readonly CheckBox soft=new CheckBox{Name="SoftPlunger"};
        public bool Soft {get{return soft.Checked;}}
        public int Guided {get{return (int)guided.Value;}}

        public PlungerEditor(string axis,PlungerTune current,MotionSettings motion,Func<double?> readInput,bool softOn=false,bool softAvailable=false,int guidedReturn=100){
            this.readInput=readInput;
            Motion=MotionSettings.Parse(motion.Encode());
            Text=Brand+"   /   Plunger tuning";Font=new Font("Segoe UI",10);
            AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
            ClientSize=new Size(820,555);StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;AutoScroll=true;
            Banner(this,"Plunger tuning",axis+"    /    Cabinet preview excludes table overrides",64);
            Add(new Label{Font=new Font(Font,FontStyle.Bold)},"Physical plunger",22,87,330,26);
            Add(new Label{ForeColor=Muted},"Hover over a setting for an example.",22,115,345,27);
            dead=Number("Dead zone (%)",158,Math.Max(30,100*current.DeadZone),100*current.DeadZone,0.5m,
                "Raise this if the plunger moves while resting. At 5%, the first 5% of a pull is ignored. Lower it if gentle pulls disappear.");
            scale=Number("Travel scale (×)",200,Math.Max(10,current.Scale),current.Scale,0.05m,
                "Lower this if every pull is too strong. With other settings at defaults, 0.75× turns a half pull into 37.5% travel and a full pull into 75%. Raise it if full pulls fall short.");
            limit=Number("Travel limit (%)",242,100,100*current.Limit,1,
                "Lower this to cap deep pulls. At 75% with other settings at defaults, a half pull stays at 50%. Pulling past 75% adds no travel. Travel scale applies after this cap.");
            curve=Number("Sensitivity curve (%)",284,100,Motion.Curve,5,
                "Raise this for finer skill shots. At 100%, a half pull gives 25% travel and a full pull still gives 100%, with other settings at defaults. Zero gives a straight response.");
            release=Number("Full release time (ms)",326,500,Motion.Release,5,
                "Increase this to slow fast releases. At 100 ms a full return takes at least a tenth of a second. Slow releases may feel unchanged. Zero turns the speed limit off. Watch the live dot as you release.");
            if(Motion.LegacyPull<100){
                legacy=Number("Previous maximum pull (%)",368,100,Motion.LegacyPull,1,
                    "Your earlier Maximum virtual pull setting scales input before the dead zone, limit and travel scale. At 75%, half a pull sends 37.5% with a straight curve. Set it to 100% and save to remove this old setting.");
                legacy.Minimum=1;
            }
            Add(new Label{Font=new Font(Font,FontStyle.Bold)},"Virtual travel",390,87,200,27);
            Add(new Label{ForeColor=Teal},"●  Live position",665,87,140,26);
            Add(graph,"",390,118,405,217);
            Add(new Label(),"Physical pull",390,350,107,24);
            Add(rawBar,"",500,352,228,17);
            Add(rawReadout,"",740,347,63,25);
            Add(new Label(),"Virtual travel",390,383,107,24);
            Add(mappedBar,"",500,385,228,17);
            Add(mappedReadout,"",740,380,63,25);
            Add(new Label{ForeColor=Muted},"The dashed line shows equal physical and virtual travel.",390,410,405,43);
            Add(soft,softAvailable?"X-Arcade plunger filter":"X-Arcade plunger filter (VPX 10.9)",22,Motion.LegacyPull<100?399:370,334,26);
            soft.Checked=softOn && softAvailable;soft.Enabled=softAvailable;
            tips.SetToolTip(soft,SoftPlungerHelp);soft.AccessibleDescription=SoftPlungerHelp;
            guided=Number("Guided return strength (%)",Motion.LegacyPull<100?433:404,100,Math.Max(10,Math.Min(100,guidedReturn)),5,GuidedReturnHelp);
            guided.Minimum=10;guided.Name="GuidedReturn";guided.Enabled=soft.Checked;
            soft.CheckedChanged+=(s,e)=>guided.Enabled=soft.Checked;
            Add(new Label{ForeColor=Muted},"Choose Use settings, then Save all in cabinet controls.",22,Motion.LegacyPull<100?468:446,334,34);
            var reset=Add(new Button(),"Restore defaults",22,506,157,34);
            reset.Click+=(s,e)=>{dead.Value=0;scale.Value=1;limit.Value=100;curve.Value=release.Value=0;if(legacy!=null)legacy.Value=100;soft.Checked=false;guided.Value=100;};
            var cancel=Add(new Button{DialogResult=DialogResult.Cancel},"Cancel",548,506,108,34);
            save=Add(new Button{DialogResult=DialogResult.OK},"Use settings",669,506,126,34);
            tips.SetToolTip(reset,"Reset this draft to straight, full travel with no dead zone or release delay. Choose Use settings and Save all to keep it.");
            tips.SetToolTip(graph,"Read physical pull along the bottom and virtual travel up the side. The dot follows release timing and can sit above the line during a fast release.");
            tips.SetToolTip(save,"Return to cabinet controls with this draft. Choose Save all there to apply it.");
            tips.SetToolTip(cancel,"Discard changes made in this window.");
            CancelButton=cancel;AcceptButton=save;
            Style(this,save);
            poll.Tick+=(s,e)=>RefreshTravel();
            Shown+=(s,e)=>{RefreshTravel();poll.Start();};
            foreach(var control in new[]{dead,scale,limit,curve,release,legacy})
                if(control!=null)control.ValueChanged+=(s,e)=>UpdateCurve();
            UpdateCurve();
        }

        void UpdateCurve(){
            Motion.Curve=(int)curve.Value;
            Motion.Release=(int)release.Value;
            Motion.LegacyPull=legacy==null?100:(int)legacy.Value;
            var tune=Result();
            graph.Curve=x=>tune.MappedPull(Motion.Shape(x));
            RefreshTravel();
        }
        void RefreshTravel(){
            double? raw=readInput();
            save.Enabled=raw.HasValue;
            graph.Pull=Math.Max(0,Math.Min(1,raw??0));
            graph.Travel=Result().MappedPull(preview.Read(Motion,graph.Pull));
            rawBar.Value=(int)Math.Round(graph.Pull*100);
            mappedBar.Value=(int)Math.Round(graph.Travel*100);
            rawReadout.Text=raw.HasValue?rawBar.Value+"%":"Offline";
            mappedReadout.Text=raw.HasValue?mappedBar.Value+"%":"";
            graph.Invalidate();
        }
        protected override void Dispose(bool disposing){
            if(disposing){poll.Dispose();tips.Dispose();}
            base.Dispose(disposing);
        }

        T Add<T>(T control,string text,int x,int y,int width,int height) where T:Control{
            if(!(control is NumericUpDown))control.Text=text;
            control.SetBounds(x,y,width,height);Controls.Add(control);return control;
        }

        NumericUpDown Number(string caption,int y,decimal max,decimal value,decimal step,string help){
            var label=Add(new Label(),caption,20,y+3,218,25);
            var field=Add(new NumericUpDown{Maximum=max,Increment=step,DecimalPlaces=Math.Max(step<1?2:0,Math.Min(6,(Decimal.GetBits(value)[3]>>16)&255)),
                AccessibleName=caption},"",243,y,115,28);
            field.Value=value;
            tips.SetToolTip(label,help);
            tips.SetToolTip(field,help);
            foreach(Control child in field.Controls)tips.SetToolTip(child,help);
            return field;
        }

        public PlungerTune Result(){
            return new PlungerTune(dead.Value/100,scale.Value,limit.Value/100);
        }

    }
}

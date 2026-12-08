using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

sealed partial class DockAlign {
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
        readonly NumericUpDown dead,scale,limit,curve,release,legacy;
        readonly TravelMeter rawBar=new TravelMeter(Teal,"Raw pull"),mappedBar=new TravelMeter(WizardAccent,"Mapped travel");
        readonly Label rawReadout=new Label(),mappedReadout=new Label();
        readonly ToolTip tips=new ToolTip{InitialDelay=300,ReshowDelay=100,AutoPopDelay=24000,ShowAlways=true};
        readonly Timer poll=new Timer{Interval=20};
        readonly Func<double?> readInput;
        readonly Button save;
        readonly ResponseGraph graph=new ResponseGraph();
        readonly PullPreview preview=new PullPreview();
        public readonly MotionSettings Motion;

        public PlungerEditor(string axis,PlungerTune current,MotionSettings motion,Func<double?> readInput){
            this.readInput=readInput;
            Motion=MotionSettings.Parse(motion.Encode());
            Text=Brand+"   /   Plunger tuning";Font=new Font("Segoe UI",10);
            AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
            ClientSize=new Size(820,510);StartPosition=FormStartPosition.CenterParent;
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
                    "Your earlier Maximum virtual pull setting scales input before the dead zone, limit and travel scale. At 75%, half a pull sends 37.5% with a straight curve. Set 100% to retire this adjustment after saving.");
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
            Add(new Label{ForeColor=Muted},"Choose Use settings, then Save all in cabinet controls.",22,415,334,42);
            var reset=Add(new Button(),"Restore defaults",22,461,157,34);
            reset.Click+=(s,e)=>{dead.Value=0;scale.Value=1;limit.Value=100;curve.Value=release.Value=0;if(legacy!=null)legacy.Value=100;};
            var cancel=Add(new Button{DialogResult=DialogResult.Cancel},"Cancel",548,461,108,34);
            save=Add(new Button{DialogResult=DialogResult.OK},"Use settings",669,461,126,34);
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

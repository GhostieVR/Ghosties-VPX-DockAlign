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

    sealed class PlungerEditor : Form {
        readonly NumericUpDown dead,scale,limit;
        readonly TravelMeter rawBar=new TravelMeter(Teal,"Raw pull"),mappedBar=new TravelMeter(Color.FromArgb(173,143,255),"Mapped travel");
        readonly Label rawReadout=new Label(),mappedReadout=new Label();
        readonly ToolTip tips=new ToolTip{InitialDelay=350,AutoPopDelay=15000,ShowAlways=true};
        readonly Timer poll=new Timer{Interval=30};
        readonly Func<double?> readInput;
        readonly Button save;

        public PlungerEditor(string axis,PlungerTune current,Func<double?> readInput){
            this.readInput=readInput;
            Text=Brand+"   /   Plunger tuning";Font=new Font("Segoe UI",10);
            AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
            ClientSize=new Size(510,392);StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
            Banner(this,"Plunger tuning",axis,64);
            Add(new Label{ForeColor=Muted},"Pull and release the rod to compare the sensor reading with the travel VPX receives.",20,78,468,42);
            Add(new Label(),"Raw pull",20,131,110,23);
            Add(rawBar,"",132,131,282,18);
            Add(rawReadout,"",426,127,63,25);
            Add(new Label(),"Mapped travel",20,162,110,23);
            Add(mappedBar,"",132,162,282,18);
            Add(mappedReadout,"",426,158,63,25);
            dead=Number("Dead zone (%)",196,Math.Max(30,100*current.DeadZone),100*current.DeadZone,0.5m,
                "Ignores small movements around rest. Raise it slightly if the rod jitters when released.");
            scale=Number("Travel scale (×)",230,Math.Max(10,current.Scale),current.Scale,0.05m,
                "Multiplies travel after the dead zone and limit. 1.00× leaves the scale alone. Try a higher value if a full pull falls short.");
            limit=Number("Travel limit (%)",264,100,100*current.Limit,1,
                "Caps the input after the dead zone and before travel scale. Lower it to cap deep pulls without changing the earlier part of the stroke.");
            Add(new Label{ForeColor=Muted},"These settings tune rod travel. On position-only hardware, VPX uses pull distance to estimate release speed.",20,299,468,42);
            var reset=Add(new Button(),"Restore defaults",20,349,143,31);
            reset.Click+=(s,e)=>{dead.Value=0;scale.Value=1;limit.Value=100;};
            var cancel=Add(new Button{DialogResult=DialogResult.Cancel},"Cancel",285,349,89,31);
            save=Add(new Button{DialogResult=DialogResult.OK},"Use settings",382,349,107,31);
            CancelButton=cancel;AcceptButton=save;
            Style(this,save);
            poll.Tick+=(s,e)=>RefreshTravel();
            Shown+=(s,e)=>{RefreshTravel();poll.Start();};
            foreach(var control in new[]{dead,scale,limit})control.ValueChanged+=(s,e)=>RefreshTravel();
        }

        protected override void Dispose(bool disposing){
            if(disposing){poll.Dispose();tips.Dispose();}
            base.Dispose(disposing);
        }

        T Add<T>(T control,string text,int x,int y,int width,int height) where T:Control{
            control.Text=text;control.SetBounds(x,y,width,height);Controls.Add(control);return control;
        }

        NumericUpDown Number(string caption,int y,decimal max,decimal value,decimal step,string help){
            var label=Add(new Label(),caption,20,y+3,215,25);
            var field=Add(new NumericUpDown{Maximum=max,Increment=step,DecimalPlaces=2,
                AccessibleName=caption},"",249,y,165,28);
            field.Value=value;
            tips.SetToolTip(label,help);
            tips.SetToolTip(field,help);
            foreach(Control child in field.Controls)tips.SetToolTip(child,help);
            return field;
        }

        public PlungerTune Result(){
            return new PlungerTune(dead.Value/100,scale.Value,limit.Value/100);
        }

        void RefreshTravel(){
            double? raw=readInput();
            save.Enabled=raw.HasValue;
            int reading=raw.HasValue?(int)Math.Round(raw.Value*100):0;
            int mapped=raw.HasValue?(int)Math.Round(Result().MappedPull(raw.Value)*100):0;
            rawBar.Value=Math.Max(0,Math.Min(100,reading));
            mappedBar.Value=mapped;
            rawReadout.Text=raw.HasValue?reading+"%":"Offline";
            mappedReadout.Text=raw.HasValue?mapped+"%":"";
        }
    }
}

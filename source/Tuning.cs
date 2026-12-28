using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class DockAlign {
    // Shared by cabinet tuning and per-table overrides.
    const string SmoothHelp =
        "For fast vibration or a fuzzy green trace near center.\n"+
        "Raise by 5 to 10 ms at a time. Lower it if light taps feel late.\n"+
        "Zero turns smoothing off. For a distinct kick in the opposite\n"+
        "direction after a slap, try rebound suppression first.";
    const string SuppressHelp =
        "For a second kick in the opposite direction after one slap.\n"+
        "Raise it 10 points at a time until Side (X) shows one clear hit and a smaller return.\n"+
        "Lower it if a deliberate counter-nudge feels weak.\n"+
        "Needs Recovery time above zero. Zero here turns it off.";
    const string RecoveryHelp =
        "For rocking that continues after the first rebound settles.\n"+
        "Suppression fades from the strong push. At 300 ms it is half\n"+
        "as strong after 150 ms and gone after 300 ms.\n"+
        "Try 50 ms longer if later swings get through. Shorten it if a\n"+
        "quick second tap feels weak. Zero here or in suppression disables both.";
    // One preset for the wizard and Tune nudge. Keep plunger fields intact.
    // 80% strength, the author's choice on December 28: at 60% the ball moved too little. Replayed at 80%
    // with Medium tilt, the worst shake in the December 11 recording reaches the limit and tilts once in
    // 770 pushes. At 70% it reached 90 to 95% of the limit.
    // The tilt angle was measured on VPX 10.9, so on any other release the preset leaves tilt as saved.
    static NudgeTune GhostieAxes(){
        return new NudgeTune{Settle=50,Mode=2,Strength=80,PlumbAngle=Is109(Root)?TiltLevels[PresetTilt]:(decimal?)null,Dead=new decimal[]{18,18},Limit=new decimal[]{1,1}};
    }
    static MotionSettings GhostieFilters(MotionSettings motion){
        motion.Smooth=60;motion.Suppression=60;motion.Recovery=200;
        return motion;
    }
    static string GhostieSummary(){
        var n=GhostieAxes();
        return "X-Arcade Sensor mode, "+n.Settle+"% cabinet settle, "+n.Strength+"% strength, "+n.Dead[0]+"% dead zones, 1 g scale, full limits and reversed Y. "+
            (n.PlumbAngle.HasValue?"Simulated tilt at "+n.PlumbAngle.Value.ToString("0.00",Inv)+" degrees.":"Tilt stays as saved: the preset's angle is for VPX 10.9.");
    }
    static string FilterValues(){return File.Exists(FilterFile)?File.ReadAllText(FilterFile).Trim():"0 0 0 100";}

    sealed class MotionSettings {
        public int Smooth,Release,Curve,LegacyPull=100,Suppression,Recovery;
        public static MotionSettings Load(){return Parse(FilterValues());}
        public static MotionSettings Parse(string text){
            string[] parts=text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            int[] values={0,0,0,100,0,0},limits={100,500,100,100,100,1000};
            if(parts.Length!=4 && parts.Length!=6)throw new InvalidDataException("Invalid input filter settings.");
            for(int i=0;i<parts.Length;i++){
                if(!Int32.TryParse(parts[i],System.Globalization.NumberStyles.None,Inv,out values[i]) ||
                   values[i]>limits[i] || (i==3 && values[i]==0))
                    throw new InvalidDataException("Invalid input filter settings.");
            }
            return new MotionSettings{Smooth=values[0],Release=values[1],Curve=values[2],
                LegacyPull=values[3],Suppression=values[4],Recovery=values[5]};
        }
        public string Encode(){
            return String.Join(" ",new[]{Smooth,Release,Curve,LegacyPull,Suppression,Recovery}.Select(v=>v.ToString(Inv)));
        }
        public double Shape(double pull){
            pull=Math.Max(0,Math.Min(1,pull));
            return pull*(1-Curve*.01*(1-pull))*LegacyPull*.01;
        }
        public void CopyPlunger(MotionSettings from){
            Release=from.Release;Curve=from.Curve;LegacyPull=from.LegacyPull;
        }
    }

    // Mirrors NudgeState in Motion.h. Preview and gameplay run the same filter.
    [StructLayout(LayoutKind.Sequential)]
    struct NudgeState {
        public double Input,Output,Peak,Age;
        public int Returning;
        public float QuietMs;
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate double XArcadeSample(int axis,int settle,double raw,double elapsed,double dead);
    delegate double FilterSample(ref NudgeState state,double input,double elapsed,int smoothing,int suppression,int recovery);

    sealed class ResponseGraph : Control {
        public Func<double,double> Curve;
        public double Pull,Travel;
        public ResponseGraph(){DoubleBuffered=true;AccessibleName="Physical pull versus virtual travel";}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.Clear(Field);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int left=52,top=18,right=Width-22,bottom=Height-49;
            Func<double,double,PointF> point=(x,y)=>new PointF((float)(left+x*(right-left)),(float)(bottom-y*(bottom-top)));
            using(var grid=new Pen(Line))
            using(var ideal=new Pen(Muted){DashStyle=DashStyle.Dash})
            using(var curve=new Pen(WizardAccent,3))
            using(var marker=new SolidBrush(Teal)){
                for(int i=0;i<=4;i++){
                    double t=i/4.0;
                    g.DrawLine(grid,point(t,0),point(t,1));
                    g.DrawLine(grid,point(0,t),point(1,t));
                    string label=(25*i)+"%";
                    var size=g.MeasureString(label,Font);
                    g.DrawString(label,Font,Brushes.White,point(t,0).X-size.Width/2,bottom+4);
                    g.DrawString(label,Font,Brushes.White,left-size.Width-5,point(0,t).Y-size.Height/2);
                }
                g.DrawLine(ideal,point(0,0),point(1,1));
                if(Curve==null)return;
                g.DrawLines(curve,Enumerable.Range(0,201).Select(i=>point(i/200.0,Curve(i/200.0))).ToArray());
                var p=point(Pull,Travel);
                g.FillEllipse(marker,p.X-5,p.Y-5,10,10);
                TextRenderer.DrawText(g,"Physical pull",Font,new Rectangle(left,bottom+25,right-left,22),Muted,TextFormatFlags.HorizontalCenter);
            }
        }
    }

    sealed class TraceGraph : Control {
        struct Sample {public double Time,Raw,Filtered;}
        readonly System.Collections.Generic.Queue<Sample> history=new System.Collections.Generic.Queue<Sample>();
        const double WindowMs=3000;
        public TraceGraph(){DoubleBuffered=true;}
        public void Push(double now,double raw,double filtered){
            history.Enqueue(new Sample{Time=now,Raw=raw,Filtered=filtered});
            while(history.Peek().Time<now-WindowMs)history.Dequeue();
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.Clear(Field);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var samples=history.ToArray();
            int mid=Height/2;
            using(var grid=new Pen(Line)){
                for(int i=1;i<3;i++)g.DrawLine(grid,Width*i/3,0,Width*i/3,Height);
                g.DrawLine(grid,0,mid,Width,mid);
            }
            if(samples.Length<2)return;
            double now=samples[samples.Length-1].Time;
            Func<Sample,double,PointF> point=(s,v)=>new PointF((float)((Width-2)*(1+(s.Time-now)/WindowMs)),(float)(mid-v*(mid-5)));
            using(var raw=new Pen(WizardAccent,2))
            using(var filtered=new Pen(Teal,2)){
                g.DrawLines(raw,samples.Select(s=>point(s,s.Raw)).ToArray());
                g.DrawLines(filtered,samples.Select(s=>point(s,s.Filtered)).ToArray());
            }
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class DockAlign {
    static string FilterValues(){return File.Exists(FilterFile)?File.ReadAllText(FilterFile).Trim():"0 0 0 100";}

    sealed class MotionSettings {
        public int Smooth,Release,Curve,LegacyPull=100,Suppression,Recovery=180;
        public static MotionSettings Load(){return Parse(FilterValues());}
        public static MotionSettings Parse(string text){
            string[] parts=text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            int[] values={0,0,0,100,0,180},limits={100,500,100,100,100,1000};
            if(parts.Length!=4 && parts.Length!=6)throw new InvalidDataException("Invalid input filter settings.");
            for(int i=0;i<parts.Length;i++){
                if(!Int32.TryParse(parts[i],System.Globalization.NumberStyles.None,Inv,out values[i]) ||
                   values[i]>limits[i] || ((i==3 || i==5) && values[i]==0))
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
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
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

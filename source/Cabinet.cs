using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

sealed partial class DockAlign {
    sealed class Cabinet : Form {
        readonly ListView grid;
        readonly Hardware model;
        readonly Binding[] positions;
        public Action<int> Edit;
        public bool FactoryRod=true;
        // The VPX firmware gives the rod its own axis and each button its own input.
        public bool OwnRodAxis;
        public int[] NudgePeaks=new int[2],CurrentAxes=new int[2];
        public string CurrentText {get{return "X "+CurrentAxes[0]+"%    Y "+CurrentAxes[1]+"%";}}
        public string NudgeText {get{return "X "+NudgePeaks[0]+"%    Y "+NudgePeaks[1]+"%";}}
        readonly ProgressBar travel;
        readonly Timer refresh = new Timer { Interval = 40 };
        readonly Rectangle[] hits;
        int chosen = -1;
        string state;
        const int W=1420,H=728;
        static Color Ink=Color.FromArgb(22,32,51), Paper=Color.FromArgb(242,245,251),
                     Mint=Color.FromArgb(24,176,126), Purple=Color.FromArgb(113,68,196);
        // ownInputs: the X-Arcade on its VPX firmware, where no two buttons share an input.
        public Cabinet(ListView list, Hardware hardware, ProgressBar rod):this(list,hardware,rod,null){}
        public Cabinet(ListView list, Hardware hardware, ProgressBar rod, Binding[] ownInputs) {
            grid=list;model=hardware;travel=rod;positions=ownInputs??model.Layout(true);OwnRodAxis=ownInputs!=null;hits=new Rectangle[positions.Length];
            DarkCaption(this);Icon=AppIcon;Text=Brand+"   /   Live cabinet map";
            DoubleBuffered=true; BackColor=Ink; KeyPreview=true;
            StartPosition=FormStartPosition.CenterParent;
            var screen=Screen.FromControl(list).WorkingArea;
            ClientSize=new Size(Math.Min(W,screen.Width-70),Math.Min(H,screen.Height-100));
            MinimumSize=new Size(730,410);
            ResizeRedraw=true;
            refresh.Tick+=(s,e)=>{
                string now=""+travel.Value+"/"+grid.Items.Count+"/"+NudgeText+"/"+CurrentText;
                foreach(ListViewItem row in grid.Items) now+=" "+row.BackColor.ToArgb()+row.SubItems[1].Text+row.SubItems[2].Text;
                if(state!=now){state=now;Invalidate();}
            };
            refresh.Start();
            KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape || e.KeyCode==Keys.Enter) Close();};
        }
        protected override void Dispose(bool disposing){if(disposing)refresh.Dispose();base.Dispose(disposing);}
        float ScaleFactor {get{return Math.Min(ClientSize.Width/(float)W,ClientSize.Height/(float)H);}}
        protected override void OnMouseClick(MouseEventArgs e){
            float k=ScaleFactor;
            int x=(int)((e.X-ClientSize.Width/2f)/k+W/2),y=(int)((e.Y-ClientSize.Height/2f)/k+H/2);
            if(y>=650 && x>=1160){Close();return;}
            for(int i=0;i<hits.Length;i++) if(hits[i].Contains(x,y) && i<grid.Items.Count){
                chosen=i; grid.SelectedIndices.Clear();grid.Items[i].Selected=true;
                grid.Items[i].Focused=true;grid.Items[i].EnsureVisible();Invalidate();if(Edit!=null)Edit(i);Invalidate();break;
            }
        }
        static void Box(Graphics g,Color c,int x,int y,int w,int h,int r){
            using(var p=new GraphicsPath())using(var b=new SolidBrush(c)){
                int d=r*2;
                p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
                p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
                p.CloseFigure();g.FillPath(b,p);
            }
        }
        static void Label(Graphics g,string t,float size,Color c,int x,int y,int w,int h,bool left=false){
            using(var f=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(c))
            using(var fmt=new StringFormat{Alignment=left?StringAlignment.Near:StringAlignment.Center,
                LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
                g.DrawString(t,f,b,new RectangleF(x,y,w,h),fmt);
        }
        static void Disc(Graphics g,int x,int y,int r,Color a,Color b){
            var rect=new Rectangle(x-r,y-r,2*r,2*r);
            using(var brush=new LinearGradientBrush(rect,a,b,80f))g.FillEllipse(brush,rect);
        }
        bool Active(int i){return i>=0 && i<grid.Items.Count && grid.Items[i].BackColor==PressedRow;}
        void ActionTag(Graphics g,int i,string title,int x,int y,int w,bool small=false){
            Color c=Active(i)?Mint:chosen==i?Purple:Ink;
            bool lit=Active(i)||chosen==i;
            if(lit)Box(g,c,x-w/2,y,w,28,7);
            Label(g,title,small||(title.Length>13&&w<130)?13:16,Active(i)?Ink:!lit && title=="Assign"?Muted:Paper,x-w/2,y,w,28);
            hits[i]=new Rectangle(x-w/2,y,w,28);
        }
        void ButtonAt(Graphics g,int i,string title,int x,int y){
            bool on=Active(i);
            Disc(g,x,y+3,35,Color.Gray,Color.Silver);
            Disc(g,x,y,35,on?Mint:Ink,Ink);
            Disc(g,x,y,31,on?Color.Aquamarine:Color.Salmon,on?Mint:Color.DarkRed);
            Disc(g,x,y,26,on?Mint:Color.FromArgb(247,50,54),on?Color.SeaGreen:Color.FromArgb(173,10,23));
            if(i<0)return;
            int width=116;
            ActionTag(g,i,title,x,y+41,width);
            hits[i]=new Rectangle(x-48,y-35,96,104);
        }
        static void Stick(Graphics g,int x,int y,string side,string function,Color accent){
            // Anchor both lines to the stick so the caption cannot be mistaken
            // for a separate button or the action of the control above it.
            Label(g,side,14,accent,x-96,y-108,192,19);
            Label(g,function,17,Paper,x-96,y-90,192,23);
            using(var pen=new Pen(accent,3)){
                g.DrawLine(pen,x,y-65,x,y-56);
                // Reserve complete rings for linked buttons. Open corners
                // identify the sticks even when the map is viewed in grayscale.
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,x-12,y-56,x+12,y-56);
                foreach(int dx in new[]{-1,1})foreach(int dy in new[]{-1,1}){
                    int cx=x+dx*54,cy=y+dy*54;
                    g.DrawLines(pen,new[]{new Point(cx-dx*19,cy),new Point(cx,cy),new Point(cx,cy-dy*19)});
                }
            }
            Disc(g,x,y,53,Color.SlateGray,Ink);Disc(g,x,y,45,Ink,Color.Black);
            Disc(g,x,y-9,36,Color.Salmon,Color.DarkRed);
            Disc(g,x-10,y-22,9,Color.MistyRose,Color.IndianRed);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;float k=ScaleFactor;
            g.TranslateTransform((ClientSize.Width-W*k)/2,(ClientSize.Height-H*k)/2);
            g.ScaleTransform(k,k);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            GhostArt.Draw(g,24,13,50);Label(g,model.Name,25,Color.White,85,12,208,52,true);
            Box(g,Purple,294,23,149,31,15);Label(g,OwnRodAxis?"VPX FIRMWARE":model.Mode.ToUpperInvariant(),16,Color.White,294,23,149,31);
            Label(g,grid.Items.Count==positions.Length?"Press a button to test it. Click a mapped button to change its actions.":"Reference layout   /   Connect the cabinet for live input.",18,Paper,476,17,912,44);
            Box(g,Color.FromArgb(7,13,25),22,87,1376,498,74);
            Box(g,Field,27,76,1366,500,70);
            Box(g,Ink,586,113,248,44,12);Label(g,"X - A R C A D E",20,Paper,586,113,248,44);
            Stick(g,134,318,"LEFT STICK","Cabinet nudge",Teal);
            Stick(g,910,318,"RIGHT STICK",OwnRodAxis?"Four directions":"Plunger (up/down)",Color.FromArgb(193,170,255));
            Label(g,"Shared X/Y input",16,Paper,34,380,200,25);
            Label(g,"Now",15,Teal,34,405,200,22);
            Label(g,grid.Items.Count==0?"Connect to test":CurrentText,16,Paper,34,427,200,22);
            Label(g,"Peak (0.85 s)",15,Teal,34,451,200,22);
            Label(g,grid.Items.Count==0?"":NudgeText,16,Paper,34,473,200,22);
            for(int i=0;i<positions.Length;i++){
                var pos=positions[i];
                string title=i<grid.Items.Count?grid.Items[i].SubItems[1].Text:pos.Label;
                var row=i<grid.Items.Count?(Binding)grid.Items[i].Tag:pos;
                if(grid.Items.Count==0 && row.Shared!=""){
                    var source=Array.Find(positions,r=>r.Signal==row.Shared);
                    if(source!=null)title=source.Label;
                }
                bool unknown=row.Unknown;
                // The grid text carries the Alt action after its mark. The map draws it on its own line.
                int altAt=title.IndexOf(ControlSetup.AltMark,StringComparison.Ordinal);
                string altTitle=altAt<0?"":title.Substring(altAt+ControlSetup.AltMark.Length);
                if(altAt>=0)title=title.Substring(0,altAt);
                if(title=="Unassigned")title=unknown?"Identify":altTitle!=""?"—":"Assign";
                if(altTitle!="" && pos.Shape!="button")title+=" ✱";
                if(pos.Shape=="left" || pos.Shape=="right")title=row.Code+"  "+title;

                switch(pos.Shape){
                    case "button":
                        ButtonAt(g,i,title,pos.X,pos.Y);
                        // The two top buttons have the stick captions below them: their Alt action goes beside the tag.
                        if(altTitle!="" && (pos.Id=="coin" || pos.Id=="start"))Label(g,"Alt: "+altTitle,13,Teal,pos.X+62,pos.Y+41,120,28,true);
                        else if(altTitle!="")Label(g,"Alt: "+altTitle,13,Teal,pos.X-62,pos.Y+66,124,16);
                        if(row.Alt)using(var pen=new Pen(Teal,4))g.DrawEllipse(pen,pos.X-37,pos.Y-37,74,74);
                        if(unknown || row.Group!=""){
                            Color edgeColor=unknown?Color.DarkOrange:row.LinkColor;
                            using(var pen=new Pen(edgeColor,5))g.DrawEllipse(pen,pos.X-36,pos.Y-36,72,72);
                            if(!Active(i))Disc(g,pos.X,pos.Y,30,unknown?Color.SlateGray:row.LinkColor,Ink);
                        }
                        if(pos.Id=="coin")Label(g,"MENU",13,Paper,pos.X-108,pos.Y-13,65,26);
                        Box(g,Ink,pos.X-21,pos.Y-13,42,26,10);
                        Label(g,row.Code,17,Color.White,pos.X-21,pos.Y-13,42,26);
                        if(row.Group!=""){
                            Box(g,row.LinkColor,pos.X+9,pos.Y-43,58,23,8);
                            Label(g,row.Group,14,Ink,pos.X+9,pos.Y-43,58,23);
                        }
                        break;
                    case "left":case "right":
                        ActionTag(g,i,title,pos.X,pos.Y,140);
                        int edge=pos.Shape=="left"?12:1386;
                        Box(g,Active(i)?Mint:row.Group!=""?row.LinkColor:Color.Firebrick,edge,122,22,74,10);
                        hits[i]=Rectangle.Union(hits[i],new Rectangle(edge,122,22,74));break;
                    // Long titles (an Alt mark, "Menu right") drop to the small size so they are not cut off.
                    case "west":ActionTag(g,i,"← "+title,pos.X,pos.Y+9,114,OwnRodAxis || title.Length>9);break;
                    case "east":ActionTag(g,i,title+" →",pos.X-4,pos.Y+9,110,OwnRodAxis || title.Length>9);break;
                    case "north":ActionTag(g,i,"↑ "+title,pos.X,pos.Y+9,114,OwnRodAxis || title.Length>9);break;
                    case "south":ActionTag(g,i,title+" ↓",pos.X-4,pos.Y+9,110,OwnRodAxis || title.Length>9);break;
                }
                if(row.Group!="" && pos.Shape!="button"){
                    Box(g,row.LinkColor,pos.X-30,pos.Y+31,60,23,8);
                    Label(g,row.Group,14,Ink,pos.X-30,pos.Y+31,60,23);
                }
            }
            Disc(g,710,333,84,Ink,Color.Gray);Disc(g,710,333,74,Color.White,Color.LightSteelBlue);
            Label(g,"TRACKBALL",14,Muted,618,429,184,28);
            Label(g,FactoryRod?(OwnRodAxis?"Plunger":"Plunger / YR"):"Selected plunger",21,Paper,38,585,227,40,true);
            Box(g,Color.FromArgb(64,77,101),267,596,961,18,9);
            int fill=961*travel.Value/100;
            if(fill>0)Box(g,Mint,267,596,fill,18,Math.Min(9,fill/2));
            Label(g,travel.Value+"%",23,Paper,1240,581,132,48);
            Label(g,OwnRodAxis?"Every button has its own input. Teal ring: the Alt button. Teal text: the action with Alt held (✱ on a stick direction)."
                :"Matching link colors and labels identify buttons that share one input. Editing either button changes both.",17,Paper,38,626,1110,27,true);

            Label(g,"Moving the left stick and nudging the cabinet send the same X/Y inputs (APAD). VPX applies the same nudge settings to both.",17,Color.PaleTurquoise,38,654,1110,26,true);
            if(OwnRodAxis)Label(g,FactoryRod?"The rod has Axis 6 to itself. The right stick no longer moves the plunger."
                :"The right stick no longer moves the plunger. The meter follows your selected plunger input.",
                17,Color.LightSkyBlue,38,682,1110,26,true);
            else Label(g,FactoryRod?"The right stick and rod share Axis 5. Stick down pulls the plunger. Cabinet nudging pauses until the rod is released."
                :"The cabinet rod and vertical right stick share Axis 5. The meter follows your selected plunger input.",
                17,Color.LightSkyBlue,38,682,1110,26,true);
            Box(g,Purple,1160,650,224,48,12);Label(g,"Back to setup",19,Color.White,1160,650,224,48);
        }
    }
}

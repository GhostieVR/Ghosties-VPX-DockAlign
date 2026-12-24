using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("Ghostie's DockAlign")]
[assembly:System.Reflection.AssemblyProduct("Ghostie's DockAlign")]

// Windows draws a tooltip line at any width. Break long lines so hover help stays a readable block.
sealed class WrapTip : ToolTip {
    const int Width=108;
    public static string Wrap(string text){
        if(String.IsNullOrEmpty(text))return text;
        var lines=new System.Collections.Generic.List<string>();
        foreach(string line in text.Split('\n')){
            string rest=line;
            // File paths have no spaces worth breaking at: leave them whole.
            while(rest.Length>Width){
                int at=rest.LastIndexOf(' ',Width);
                if(at<=0)break;
                lines.Add(rest.Substring(0,at));
                rest=rest.Substring(at+1);
            }
            lines.Add(rest);
        }
        return String.Join("\n",lines);
    }
    public new void SetToolTip(Control control,string caption){base.SetToolTip(control,Wrap(caption));}
}

// Draw the supplied PNG unchanged inside a white rounded app tile.
static class GhostArt {
    static readonly Stream Source=typeof(GhostArt).Assembly.GetManifestResourceStream("Ghost.png");
    static readonly Image Art=Image.FromStream(Source);
    public static void Draw(Graphics g,float x,float y,float size){
        var state=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(size/100f,size/100f);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        using(var tile=new GraphicsPath()){
            tile.AddArc(0,0,32,32,180,90);tile.AddArc(68,0,32,32,270,90);
            tile.AddArc(68,68,32,32,0,90);tile.AddArc(0,68,32,32,90,90);tile.CloseFigure();
            g.FillPath(Brushes.White,tile);g.SetClip(tile);
            g.DrawImage(Art,new Rectangle(0,0,100,100),new Rectangle(119,74,1100,1100),GraphicsUnit.Pixel);
        }
        g.Restore(state);
    }
#if MAKE_ICON
    public static void Main(string[] args){
        int[] sizes={16,20,24,32,40,48,64,128,256};
        using(var output=new BinaryWriter(File.Create(args[0])))
        using(var data=new MemoryStream()){
            output.Write((short)0);output.Write((short)1);output.Write((short)sizes.Length);
            foreach(int size in sizes){
                int start=(int)data.Position;
                using(var bmp=new Bitmap(size,size)){
                    using(var g=Graphics.FromImage(bmp))Draw(g,0,0,size);
                    bmp.Save(data,ImageFormat.Png);
                }
                output.Write((byte)size);output.Write((byte)size);output.Write((short)0);
                output.Write((short)1);output.Write((short)32);
                output.Write((int)data.Position-start);output.Write(6+16*sizes.Length+start);
            }
            output.Write(data.ToArray());
        }
    }
#endif
}

sealed partial class DockAlign {
    const string Brand="Ghostie's DockAlign";
    static readonly Color Navy=Color.FromArgb(17,20,33),Violet=Color.FromArgb(103,68,191),
        Teal=Color.FromArgb(104,228,201),Muted=Color.FromArgb(189,198,218),Line=Color.FromArgb(81,91,116),
        Surface=Color.FromArgb(28,32,46),Field=Color.FromArgb(40,46,64),Light=Color.FromArgb(242,244,252),
        Tint=Color.FromArgb(22,56,57),PressedRow=Color.FromArgb(9,76,60);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    static void DarkCaption(Form f){
        EventHandler apply=delegate{
            int enabled=1;
            if(DwmSetWindowAttribute(f.Handle,20,ref enabled,4)!=0)
                DwmSetWindowAttribute(f.Handle,19,ref enabled,4);
        };
        f.HandleCreated+=apply;
        if(f.IsHandleCreated)apply(f,EventArgs.Empty);
    }
    static readonly Icon AppIcon=Icon.ExtractAssociatedIcon(typeof(DockAlign).Assembly.Location);
    static void Style(Form f,params Button[] primary){
        DarkCaption(f);f.Icon=AppIcon;f.BackColor=Surface;f.ForeColor=Light;
        foreach(Control c in f.Controls){
            var combo=c as ComboBox;
            if(combo!=null){
                combo.FlatStyle=FlatStyle.Flat;
                combo.DrawMode=DrawMode.OwnerDrawFixed;
                combo.ItemHeight=combo.Font.Height+2;
                combo.DrawItem+=(sender,e)=>{
                    bool selected=(e.State&DrawItemState.Selected)!=0;
                    Color bg=selected?Violet:Field,fg=combo.Enabled?Light:Muted;
                    using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,e.Bounds);
                    if(e.Index>=0 && e.Index<combo.Items.Count)
                        TextRenderer.DrawText(e.Graphics,combo.GetItemText(combo.Items[e.Index]),combo.Font,e.Bounds,fg,
                            TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                    e.DrawFocusRectangle();
                };
            }
            var list=c as ListView;
            if(list!=null){
                list.OwnerDraw=true;
                list.DrawColumnHeader+=(sender,e)=>{
                    using(var brush=new SolidBrush(Navy))e.Graphics.FillRectangle(brush,e.Bounds);
                    TextRenderer.DrawText(e.Graphics,e.Header.Text,list.Font,e.Bounds,Muted,
                        TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                };
                list.DrawItem+=(sender,e)=>e.DrawDefault=true;
                list.DrawSubItem+=(sender,e)=>e.DrawDefault=true;
            }
            if(combo!=null || c is TextBoxBase || c is UpDownBase || c is ListBox || c is ListView){
                c.BackColor=Field;c.ForeColor=Light;
            }
            var b=c as Button;if(b==null)continue;
            bool accent=Array.IndexOf(primary,b)>=0;
            b.FlatStyle=FlatStyle.Flat;b.UseVisualStyleBackColor=false;
            b.BackColor=accent?Violet:Field;b.ForeColor=Color.White;
            b.FlatAppearance.BorderColor=accent?Color.FromArgb(154,122,244):Line;
            b.FlatAppearance.MouseOverBackColor=accent?Color.FromArgb(120,82,209):Color.FromArgb(58,64,87);
            b.FlatAppearance.MouseDownBackColor=accent?Navy:Color.FromArgb(50,43,78);
            b.Cursor=Cursors.Hand;
        }
    }
    static Panel Banner(Form f,string title,string detail,int height,int reserve=0){
        var p=new Panel{BackColor=Navy,Bounds=new Rectangle(0,0,f.ClientSize.Width,height)};
        p.Paint+=(s,e)=>{float k=p.Height/(float)height;GhostArt.Draw(e.Graphics,18*k,10*k,(height-20)*k);};
        bool large=height>80;
        const int detailHeight=20, gap=3;
        int titleHeight=large?36:26;
        int x=height+13, width=p.Width-x-10-reserve;
        int top=(height-titleHeight-gap-detailHeight)/2;
        p.Controls.Add(new Label{Text=title,Font=new Font("Segoe UI",large?19:14,FontStyle.Bold),
            ForeColor=Color.White,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,
            Bounds=new Rectangle(x,top,width,titleHeight)});
        p.Controls.Add(new Label{Text=detail,ForeColor=Color.FromArgb(192,225,232),
            TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,
            Bounds=new Rectangle(x,top+titleHeight+gap,width,detailHeight)});
        f.Controls.Add(p);p.BringToFront();return p;
    }
}

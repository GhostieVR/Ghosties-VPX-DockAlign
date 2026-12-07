using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class DockAlign {
    static readonly string SoundSettings=Path.Combine(Data,"alignment-sounds.txt");
    static readonly string[] CueKeys={"off","tap","chime","default","information","warning","voice"};
    static readonly string[] CueNames={"Off","Soft tap","Rising chime","Windows default","Windows information","Windows warning"};
    const int DefaultStartCue=1,DefaultLockCue=2;

    [DllImport("winmm.dll",CharSet=CharSet.Unicode)]
    static extern bool PlaySound(string file,IntPtr module,uint flags);
    [DllImport("user32.dll")]
    static extern bool MessageBeep(uint type);

    static int[] ReadCues(string path){
        var settings=new[]{DefaultStartCue,DefaultLockCue,6,6};
        try {
            var tokens=File.ReadAllText(path).Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            for(int i=0;i<settings.Length;i++){
                if(i>=2 && settings[0]==0 && settings[1]==0)settings[i]=0;
                if(i>=tokens.Length)continue;
                int cue=Array.IndexOf(CueKeys,tokens[i]);
                if(cue>=0 && (i>=2 || cue!=6))settings[i]=cue;
            }
        } catch(FileNotFoundException) {
        } catch(DirectoryNotFoundException) {
        }
        return settings;
    }

    static void PreviewCue(int cue,int stage){
        switch(cue){
            case 1:
            case 2:
            case 6:
                string wave=Path.Combine(Home,"layer",cue==6?(stage==2?"Check controllers.wav":"Alignment timeout.wav"):cue==1?"Soft tap.wav":"Rising chime.wav");
                const uint fileAsyncNoFallback=0x20003;
                if(!PlaySound(wave,IntPtr.Zero,fileAsyncNoFallback))
                    throw new IOException("Windows could not play the selected cue.");
                break;
            case 3: MessageBeep(0x00);break;
            case 4: MessageBeep(0x40);break;
            case 5: MessageBeep(0x30);break;
        }
    }

    void EditSounds(){
        int[] current=ReadCues(SoundSettings);
        using(var dialog=new Form{
            Text=Brand+"   /   Alignment sounds",Font=Font,ClientSize=new Size(460,348),
            FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
            MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96)
        }){
            Banner(dialog,"Alignment sounds","Choose a cue for each stage",60);
            var choices=new ComboBox[4];
            string[] captions={"Sampling starts","When aligned","Tracking missing","Request timed out"};
            for(int i=0;i<choices.Length;i++){
                int y=76+42*i;
                var caption=new Label{Text=captions[i],Bounds=new Rectangle(18,y+4,146,26)};
                var choice=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(165,y,182,28),
                    AccessibleName=captions[i]};
                int stage=i;
                choice.Items.AddRange(CueNames);
                if(i>=2)choice.Items.Add("Spoken reminder");
                choice.SelectedIndex=current[i];
                choices[i]=choice;
                var preview=new Button{Text="Preview",Bounds=new Rectangle(355,y,86,28),Enabled=choice.SelectedIndex!=0};
                preview.Click+=(s,e)=>{
                    try { PreviewCue(choice.SelectedIndex,stage); }
                    catch(IOException error){ MessageBox.Show(dialog,error.Message,Brand); }
                };
                choice.SelectedIndexChanged+=(s,e)=>preview.Enabled=choice.SelectedIndex!=0;
                dialog.Controls.AddRange(new Control[]{caption,choice,preview});
            }
            dialog.Controls.Add(new Label{Text="Losing tracking cancels alignment and keeps the previous position. Wake both controllers, put them back in the holders and press recenter again.",
                Bounds=new Rectangle(18,250,422,58),ForeColor=Muted});
            var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(250,305,89,31)};
            var save=new Button{Text="Save sounds",DialogResult=DialogResult.OK,Bounds=new Rectangle(347,305,94,31)};
            dialog.Controls.AddRange(new Control[]{cancel,save});
            dialog.CancelButton=cancel;dialog.AcceptButton=save;
            Style(dialog,save);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            Directory.CreateDirectory(Data);
            Write(SoundSettings,String.Join(" ",choices.Select(choice=>CueKeys[choice.SelectedIndex]))+"\r\n");
        }
    }
}

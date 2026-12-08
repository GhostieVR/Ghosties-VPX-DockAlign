using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

sealed partial class DockAlign {
    static readonly Random Shuffle=new Random();
    static string SetupFile {get{return Path.Combine(Data,"cabinet-mode.txt");}}
    static string FilterFile {get{return Path.Combine(Data,"input-filters.txt");}}
    static bool GenericMode {get{return File.Exists(SetupFile) && File.ReadAllText(SetupFile).Trim()=="generic";}}

    static string NextTable(string current){
        if(String.IsNullOrEmpty(current))return null;
        string full=Path.GetFullPath(current);
        var choices=Directory.EnumerateFiles(Path.GetDirectoryName(full))
            .Where(p=>String.Equals(Path.GetExtension(p),".vpx",StringComparison.OrdinalIgnoreCase)
                && !String.Equals(p,full,StringComparison.OrdinalIgnoreCase)).ToArray();
        return choices.Length==0?null:choices[Shuffle.Next(choices.Length)];
    }
    void RandomTable(){
        if(String.IsNullOrEmpty(selected)){
            Say("Choose or drop a table first to set the folder for Random table.");
            return;
        }
        string next=NextTable(selected);
        if(next==null){Say("There are no other VPX tables in this folder.");return;}
        SelectTable(next);
        Say(Path.GetFileName(next)+" selected. Choose Save and play in VR when ready.");
    }
    static Form SetupDialog(string title,string detail,int height){
        var f=new Form{Text=Brand+"   /   "+title,Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(540,height),
            AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
        Banner(f,title,detail,72);
        return f;
    }
    static T PlaceSetup<T>(Form f,T control,string text,int x,int y,int width,int height) where T:Control{
        if(!(control is NumericUpDown))control.Text=text;
        control.SetBounds(x,y,width,height);
        f.Controls.Add(control);
        return control;
    }
    static readonly Color WizardAccent=Color.FromArgb(204,182,255);
    void PlayerStep(Form f){
        PlaceSetup(f,new Label{ForeColor=Muted},"Selected VPX folder",22,90,202,22);
        var folder=PlaceSetup(f,new TextBox{ReadOnly=true,AccessibleName="Selected VPX folder"},"",22,116,382,30);
        var locate=PlaceSetup(f,new Button(),"Browse...",414,112,104,33);
        var heading=new Font(f.Font,FontStyle.Bold);
        f.Disposed+=(s,e)=>heading.Dispose();
        PlaceSetup(f,new Label{Font=heading},"I launch tables from DockAlign",22,165,496,24);
        PlaceSetup(f,new Label(),"If the folder above is correct, click Next.",22,193,496,30);
        PlaceSetup(f,new Label{Font=heading,ForeColor=WizardAccent},
            "I launch tables directly through VPX or another frontend",22,239,496,27);
        var instructions=PlaceSetup(f,new Label{ForeColor=WizardAccent},"",22,269,496,68);
        var automatic=PlaceSetup(f,new Button(),"Automatic alignment...",22,341,223,38);
        var status=PlaceSetup(f,new Label(),"",22,394,496,64);
        Action refresh=()=>{
            folder.Text=Root;
            int state=Compatibility(Path.Combine(Root,"VPinballX_BGFX64.exe"),0);
            string plugin=PluginStatus(Root,state);
            status.Text=plugin;
            status.ForeColor=plugin==PluginUpdate?WarningAmber:plugin==PluginReady?Teal:Muted;
            if(state==0)
                instructions.Text="Click Browse and select the folder containing VPinballX_BGFX64.exe.";
            else if(plugin==PluginReady)
                instructions.Text="DockAlign is already set up for this folder. Click Next.";
            else if(state==4 || state==2)
                instructions.Text="Open Automatic alignment and select Compatibility settings to allow alignment. Then close VPX, select Install or refresh and click Next.";
            else
                instructions.Text="To align tables you open outside DockAlign, close VPX. Click Automatic alignment below and select Install or refresh. Then return here and click Next.";
        };
        locate.Click+=(s,e)=>Try(()=>{if(BrowsePlayer(f))refresh();});
        automatic.Click+=(s,e)=>Try(()=>{Automatic(f);refresh();});
        refresh();
        Style(f,automatic);
    }
    void SetupWizard(){
        int step=0;
        bool generic=GenericMode;
        string[] titles={"Choose your cabinet","How do you start your tables?","Cabinet buttons and plunger","Setup complete"};
        while(true){
            bool xrSetup=step==2 && !generic;
            int height=step==1?524:xrSetup?460:step==3?430:375;
            using(var f=SetupDialog(xrSetup?"Set up your Arcade2TV-XR":titles[step],"Setup wizard    /    "+(step+1)+" of 4"+(step==2 && generic?"    /    Optional":""),height)){
                var back=PlaceSetup(f,new Button{DialogResult=DialogResult.Retry},"Back",22,height-59,100,36);
                back.Enabled=step>0;
                f.CancelButton=PlaceSetup(f,new Button{DialogResult=DialogResult.Cancel},"Close",276,height-59,110,36);
                var next=PlaceSetup(f,new Button(),step==3?"Finish":"Next",398,height-59,120,36);
                Button primary=next;
                switch(step){
                    case 0:
                        PlaceSetup(f,new Label(),"Choose Arcade2TV-XR for the purple-mode button layout. Choose Generic cabinet to assign your own controller buttons.",22,96,496,60);
                        var mode=PlaceSetup(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},"",22,164,496,32);
                        mode.Items.AddRange(new[]{"Arcade2TV-XR (purple mode)","Generic cabinet (learn inputs)"});
                        mode.SelectedIndex=generic?1:0;
                        mode.SelectedIndexChanged+=(s,e)=>generic=mode.SelectedIndex==1;
                        PlaceSetup(f,new Label{ForeColor=Muted},"Click Next to save your choice. You can change it later in Setup wizard.",22,221,496,54);
                        break;
                    case 1:
                        PlayerStep(f);
                        break;
                    case 2:
                        if(xrSetup){
                            PlaceSetup(f,new Label{Font=new Font(f.Font,FontStyle.Bold)},"First time using DockAlign?",22,92,496,26);
                            PlaceSetup(f,new Label(),"Click Open controls and select your main cabinet controller. DockAlign fills in the default button assignments. Save them to apply the preset.",22,125,496,64);
                            PlaceSetup(f,new Label(),"Choose “Save all” for buttons and plunger. To set up nudging too, leave “Include nudge in Save all” checked.",22,192,496,45);
                            PlaceSetup(f,new Label(),"Choose “Save buttons only” to keep your existing plunger and nudge settings. After saving, return here and click Next.",22,247,496,47);
                            PlaceSetup(f,new Label{ForeColor=Teal},"Already set up your controls? Click Next to keep them.",22,359,496,34);
                        }else{
                            PlaceSetup(f,new Label{ForeColor=Teal},"If your controls already work in VPX, click Next to keep them.",22,95,496,46);
                            PlaceSetup(f,new Label(),"To assign buttons, click Open controls and select your controller. Select a row, click Learn selected input and press a cabinet button. Use Change actions to choose what it does in VPX.",22,140,496,78);
                            PlaceSetup(f,new Label(),"You can also set up a physical plunger and adjust nudging. Save any changes in the controls window before clicking Next.",22,218,496,45);
                        }
                        var controlsButton=PlaceSetup(f,new Button(),"Open controls...",22,xrSetup?304:265,192,34);
                        if(xrSetup)primary=controlsButton;
                        controlsButton.Click+=(s,e)=>Try(()=>{
                            if(FindPlayer())using(var editor=new ControlSetup())editor.ShowDialog(f);
                        });
                        break;
                    case 3:
                        PlaceSetup(f,new Label(),"Click Finish to return to DockAlign.",22,95,496,30);
                        PlaceSetup(f,new Label(),"1.  Launch a table as usual and wait until you can see it in VR.",22,141,496,44);
                        PlaceSetup(f,new Label(),"2.  Wake both controllers and place them in their holders.",22,188,496,44);
                        PlaceSetup(f,new Label(),"3.  With both controllers docked, immediately press your alignment button or click the left thumbstick. Keep both controllers in their holders until alignment finishes.",22,235,496,75);
                        PlaceSetup(f,new Label{ForeColor=WizardAccent},"Quest 3 controllers can fall asleep within seconds of docking.",22,319,496,44);
                        break;
                }
                next.Click+=(s,e)=>Try(()=>{
                    if(step==0){
                        Directory.CreateDirectory(Data);
                        Write(SetupFile,generic?"generic":"xr");
                    }
                    if(step==1 && Compatibility(Path.Combine(Root,"VPinballX_BGFX64.exe"),0)==0)
                        throw new IOException("Click Browse to choose a supported VPX BGFX folder.");
                    f.DialogResult=DialogResult.OK;
                });
                f.AcceptButton=next;
                if(step!=1)Style(f,primary);
                var result=f.ShowDialog(this);
                if(result==DialogResult.Retry)step--;
                else if(result!=DialogResult.OK || ++step==4)return;
            }
        }
    }

}

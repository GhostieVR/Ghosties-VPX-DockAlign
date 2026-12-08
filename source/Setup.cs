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
        var folder=PlaceSetup(f,new TextBox{ReadOnly=true},"",22,116,496,30);
        var locate=PlaceSetup(f,new Button(),"Choose VPX...",371,79,147,32);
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
            locate.Visible=!File.Exists(AutoFile);
            int state=Compatibility(Path.Combine(Root,"VPinballX_BGFX64.exe"),0);
            string plugin=PluginStatus(Root,state);
            status.Text=plugin;
            status.ForeColor=plugin==PluginUpdate?WarningAmber:plugin==PluginReady?Teal:Muted;
            if(state==0)
                instructions.Text="Select your VPX BGFX executable. For direct launches, open Automatic alignment and browse to that executable.";
            else if(plugin==PluginReady)
                instructions.Text="DockAlign is already set up for this folder. Click Next.";
            else if(state==4 || state==5 || state==2)
                instructions.Text="Open Automatic alignment and select Review build choice to allow alignment. Then close VPX, select Install or refresh and click Next.";
            else
                instructions.Text="To align tables you open outside DockAlign, close VPX. Click Automatic alignment below and select Install or refresh. Then return here and click Next.";
        };
        locate.Click+=(s,e)=>Try(()=>{FindPlayer(true);refresh();});
        automatic.Click+=(s,e)=>Try(()=>{Automatic(f);refresh();});
        refresh();
        Style(f,automatic);
    }
    void SetupWizard(){
        int step=0;
        bool generic=GenericMode;
        string[] titles={"Choose your cabinet","How do you start your tables?","Cabinet buttons and plunger","Setup complete"};
        while(true){
            int height=step==1?524:step==3?430:375;
            using(var f=SetupDialog(titles[step],"Setup wizard    /    "+(step+1)+" of 4"+(step==2?"    /    Optional":""),height)){
                var back=PlaceSetup(f,new Button{DialogResult=DialogResult.Retry},"Back",22,height-59,100,36);
                back.Enabled=step>0;
                f.CancelButton=PlaceSetup(f,new Button{DialogResult=DialogResult.Cancel},"Close",276,height-59,110,36);
                var next=PlaceSetup(f,new Button(),step==3?"Finish":"Next",398,height-59,120,36);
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
                        PlaceSetup(f,new Label{ForeColor=Teal},"If your controls already work in VPX, click Next to keep them.",22,95,496,46);
                        PlaceSetup(f,new Label(),generic?
                            "To assign buttons, click Open controls and select your controller. Select a row, click Learn selected input and press a cabinet button. Use Change actions to choose what it does in VPX.":
                            "To check or change the Arcade2TV-XR layout, click Open controls and select the main cabinet controller. Open the live cabinet map and press the buttons to test them.",22,140,496,78);
                        PlaceSetup(f,new Label(),"You can also set up a physical plunger and adjust nudging. Save any changes in the controls window before clicking Next.",22,218,496,45);
                        var controlsButton=PlaceSetup(f,new Button(),"Open controls...",22,265,192,34);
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
                    if(step==1 && !FindPlayer())return;
                    f.DialogResult=DialogResult.OK;
                });
                f.AcceptButton=next;
                if(step!=1)Style(f,next);
                var result=f.ShowDialog(this);
                if(result==DialogResult.Retry)step--;
                else if(result!=DialogResult.OK || ++step==4)return;
            }
        }
    }

    static string FilterValues(){return File.Exists(FilterFile)?File.ReadAllText(FilterFile).Trim():"0 0 0 100";}
    static int[] ParseFilters(string text){
        var parts=text.Split(' ');
        int[] values=new int[4],limits={100,500,100,100};
        if(parts.Length!=4)throw new InvalidDataException("Invalid input filter settings.");
        for(int i=0;i<4;i++)
            if(!Int32.TryParse(parts[i],System.Globalization.NumberStyles.None,Inv,out values[i]) ||
                values[i]>limits[i] || (i==3 && values[i]<1))throw new InvalidDataException("Invalid input filter settings.");
        return values;
    }
    void InputFilters(){
        using(var f=SetupDialog("Input filters","VR play    /    Reopen the table after saving",592)){
            int[] values=ParseFilters(FilterValues()),limits={100,500,100,100};
            string[] labels={"Anti-Jiggy smoothing (ms)","Minimum full release time (ms)","Plunger curve (%)","Maximum virtual pull (%)"};
            string[] hints={
                "Smooth rapid reversals on both nudge axes. Try 15 ms. Higher values soften short taps and add lag. Your existing dead zone still applies.",
                "Slow the virtual rod on release while keeping full pull travel. Try 80 ms and increase for softer launches. Table physics still determine ball speed.",
                "Give partial pulls finer control. At 100%, half a pull sends a quarter of the travel. Start at 25% for skill shots.",
                "For launches that are still too strong, try 85%. The whole physical stroke maps into a shorter virtual pull. Leave at 100% for full travel."
            };
            var fields=new NumericUpDown[4];
            for(int i=0;i<4;i++){
                int y=94+i*102;
                PlaceSetup(f,new Label(),labels[i],22,y,350,28);
                var field=new NumericUpDown{Minimum=i==3?1:0,Maximum=limits[i],Increment=5,AccessibleName=labels[i]};
                fields[i]=PlaceSetup(f,field,"",403,y-4,112,30);
                field.Value=values[i];
                PlaceSetup(f,new Label(),hints[i],22,y+33,493,60);
            }
            PlaceSetup(f,new Label(),"Uses the first mapped SDL nudge and position axes. Shared sticks are affected too.",22,493,496,42);
            var reset=PlaceSetup(f,new Button(),"Turn all off",22,539,130,36);
            reset.Click+=(s,e)=>{for(int i=0;i<fields.Length;i++)fields[i].Value=i==3?100:0;};
            f.CancelButton=PlaceSetup(f,new Button{DialogResult=DialogResult.Cancel},"Cancel",279,539,110,36);
            var save=PlaceSetup(f,new Button{DialogResult=DialogResult.OK},"Save filters",399,539,118,36);
            Style(f,save);
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            Directory.CreateDirectory(Data);
            Write(FilterFile,String.Join(" ",fields.Select(field=>field.Value.ToString(Inv))));
            Say("Input filters saved. Reopen your VR table to apply them.");
        }
    }
}

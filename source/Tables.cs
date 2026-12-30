using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

sealed partial class DockAlign {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int LCMapStringEx(string locale,uint flags,string input,int length,StringBuilder output,int capacity,IntPtr version,IntPtr reserved,IntPtr sort);
    static bool TablePath(string path){
        return !String.IsNullOrWhiteSpace(path) && Path.IsPathRooted(path) &&
            Path.GetPathRoot(path).Length>1 && path.EndsWith(".vpx",StringComparison.OrdinalIgnoreCase);
    }
    static string TableKey(string path){
        if(!TablePath(path))throw new InvalidOperationException("Choose a VPX table first.");
        var upper=new StringBuilder(32768);
        if(LCMapStringEx("",0x200,Path.GetFullPath(path),-1,upper,upper.Capacity,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0)
            throw new IOException("Cannot identify this table.");
        return "table-"+Hash(Utf8.GetBytes(upper.ToString())).Substring(0,32);
    }
    static string TableFile(string path,string extension){return Path.Combine(Data,TableKey(path)+extension);}
    static string PositionFile(string path){
        if(TablePath(path)){
            string local=TableFile(path,".position");
            if(File.Exists(local))return local;
        }
        return Profile;
    }
    static string PositionText(decimal[] values){
        return String.Join(" ",values.Select((v,i)=>(v/DisplayCentimetresPerMetre(i)).ToString("0.########",Inv)))+"\r\n";
    }
    static string[] TablePositionOverrides(){
        if(!Directory.Exists(Data))return new string[0];
        return Directory.GetFiles(Data,"table-*.position")
            .Where(path=>TableSettingName.IsMatch(Path.GetFileName(path)) && Path.GetExtension(path)==".position")
            .OrderBy(path=>path,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    static string ArchiveTablePositions(string[] positions,decimal[] cabinetPosition){
        using(Guard()){
            if(AnyPlayerRunning())throw new IOException("Close VPX before resetting table positions so the current game can finish saving.");
            if(!positions.SequenceEqual(TablePositionOverrides(),StringComparer.OrdinalIgnoreCase))
                throw new IOException("The saved table positions changed. Open the reset again to confirm the new list.");
            if(!File.Exists(Profile) || !cabinetPosition.SequenceEqual(Values(Profile)))
                throw new IOException("The cabinet defaults changed. Open the reset again to confirm the new position.");
            string backup=Path.Combine(Data,"position-backups",
                DateTime.Now.ToString("yyyyMMdd-HHmmss",Inv)+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
            Directory.CreateDirectory(backup);
            var archived=new Stack<string>();
            try{
                foreach(string path in positions){
                    File.Move(path,Path.Combine(backup,Path.GetFileName(path)));
                    archived.Push(path);
                }
                // A pending adjustment was measured against the old table position.
                File.Delete(LockPath);
            }catch{
                bool recoveryFailed=false;
                foreach(string path in archived){
                    try{File.Move(Path.Combine(backup,Path.GetFileName(path)),path);}
                    catch(IOException){recoveryFailed=true;}
                    catch(UnauthorizedAccessException){recoveryFailed=true;}
                }
                if(recoveryFailed)throw new IOException("Some positions could not be restored. The originals are in "+backup);
                throw;
            }
            return backup;
        }
    }
    void ResetTablePositions(){
        string[] positions=TablePositionOverrides();
        if(positions.Length==0){RefreshPositionCount();return;}
        if(!File.Exists(Profile))throw new IOException("Save cabinet defaults before resetting table positions.");
        decimal[] cabinetPosition=Values(Profile);
        string count=positions.Length==1?"1 saved table position":positions.Length+" saved table positions";
        using(var confirm=SetupDialog("Reset all table positions",count,284)){
            PlaceSetup(confirm,new Label(),
                "These tables will use the saved cabinet position the next time you align.",
                22,91,496,24);
            PlaceSetup(confirm,new Label{ForeColor=Teal},
                String.Join("     ",Enumerable.Range(1,3).Select(i=>PositionNames[i]+" "+Cm(cabinetPosition[i]))),
                22,123,496,26);
            PlaceSetup(confirm,new Label(),
                "DockAlign backs up the saved table positions and clears any pending position adjustment.",
                22,162,496,46);
            var cancel=PlaceSetup(confirm,new Button{DialogResult=DialogResult.Cancel},"Cancel",234,228,106,36);
            var reset=PlaceSetup(confirm,new Button{DialogResult=DialogResult.OK},"Reset positions",354,228,164,36);
            Style(confirm,reset);
            confirm.CancelButton=cancel;
            confirm.ActiveControl=cancel;
            if(confirm.ShowDialog(this)!=DialogResult.OK)return;
        }
        string backup=ArchiveTablePositions(positions,cabinetPosition);
        ReviewPosition();
        Say("Reset "+count+". Align again in VPX.\r\nBackup in settings\\position-backups\\"+Path.GetFileName(backup)+".");
    }
    // The layer evens out the glass height each author chose, so one Raise player fits
    // every table: a table lands as if its glass were VPX's default 210 units.
    // settings\standard-height.txt is a support override holding "off" or another
    // distance in cm. Must agree with standardHeight in align.c.
    const decimal DefaultGlassCm=210m*2.54m*1.0625m/50m;
    static string StandardPath {get{return Path.Combine(Data,"standard-height.txt");}}
    static bool StandardWanted(decimal scale,out decimal cm){
        cm=DefaultGlassCm*scale;
        try{
            if(!File.Exists(StandardPath))return true;
            string word=File.ReadAllText(StandardPath).Split((char[])null,StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            return word!=null && decimal.TryParse(word,System.Globalization.NumberStyles.Float,Inv,out cm) && cm>=0 && cm<=40;
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    // Raise player (cm) the layer adds for a table that has no position of its own.
    static decimal StandardRaise(string table){
        decimal want,glass,scale;
        try{scale=Math.Max(.1m,Math.Min(2m,ScalePercent(Data)/100m));}catch(InvalidDataException){return 0;}
        if(!TablePath(table) || !File.Exists(table) || !StandardWanted(scale,out want) || !TableGlass(table,out glass))return 0;
        return Math.Round(want-glass*scale,1);
    }
    readonly Button resetTablePositions=new Button();
    readonly Label positionCount=new Label{ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft};
    void RefreshPositionCount(){
        int count=TablePositionOverrides().Length;
        resetTablePositions.Enabled=count>0;
        positionCount.Text=count==0?"All tables use the cabinet position.":
            count==1?"1 table has a saved position.":count+" tables have saved positions.";
    }
    static string[] SavedTables(string extension){
        if(!Directory.Exists(Data))return new string[0];
        var paths=new List<string>();
        foreach(string file in Directory.GetFiles(Data,"table-*"+extension).OrderByDescending(File.GetLastWriteTimeUtc)){
            try{
                string path=File.ReadAllText(file).TrimEnd('\r','\n');
                if(TablePath(path) && String.Equals(file,TableFile(path,extension),StringComparison.OrdinalIgnoreCase))paths.Add(path);
            }catch(IOException){}catch(ArgumentException){}catch(UnauthorizedAccessException){}
        }
        return paths.ToArray();
    }
    static void Favorite(string path,bool enabled){
        string file=TableFile(path,".favorite");
        using(Guard()){
            if(enabled){
                if(!File.Exists(path))throw new IOException("Choose an existing table to add a favorite.");
                Write(file,Path.GetFullPath(path));
            }else File.Delete(file);
        }
    }
    static string RandomFavorite(string current){
        var available=SavedTables(".favorite").Where(File.Exists).ToArray();
        if(available.Length==0)throw new IOException("Add a favorite that is available on this computer first.");
        var others=available.Where(p=>!String.Equals(p,current,StringComparison.OrdinalIgnoreCase)).ToArray();
        return others.Length==0?available[0]:others[Shuffle.Next(others.Length)];
    }
    readonly Button favorite=new Button(),editTable=new Button();
    readonly Label profileSummary=new Label{AutoEllipsis=true,UseMnemonic=false,ForeColor=Teal};
    void RefreshTable(){
        bool known=TablePath(selected),exists=known && File.Exists(selected);
        bool liked=known && File.Exists(TableFile(selected,".favorite"));
        favorite.Enabled=browse.Enabled && (exists || liked);
        favorite.Text=liked?"Remove favorite":"Add favorite";
        editTable.Enabled=exists;
        if(!exists){profileSummary.Text=known?"Table unavailable. Choose its current location.":"Choose a table to customize its position, plunger or nudge.";return;}
        var names=new List<string>();
        if(PositionFile(selected)!=Profile)names.Add("position");
        if(File.Exists(TableFile(selected,".pull")))names.Add("plunger");
        if(File.Exists(TableFile(selected,".nudge")))names.Add("nudge");
        profileSummary.Text=names.Count==0?"Using cabinet defaults.":"Table overrides for "+String.Join(", ",names)+".";
        if(PositionFile(selected)!=Profile){
            var v=Values(PositionFile(selected));
            profileSummary.Text+="\nRight "+Cm(v[1])+"     Away "+Cm(v[2])+"     Raise player "+Cm(v[3]);
        }else{
            // Only worth a line when this author's glass differs from the usual one.
            decimal raise=StandardRaise(selected);
            if(raise!=0)profileSummary.Text+="\nHeight evened out with other tables: Raise player "+Cm(SavedOrDefaultPosition()[3]+raise);
        }
    }
    void Library(){
        using(var f=SetupDialog("Recent tables and favorites","Select a table, then launch it from the main window.",480)){
            var tabs=PlaceSetup(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},"",22,92,238,30);
            tabs.Items.AddRange(new[]{"Recently played","Favorites"});
            var list=PlaceSetup(f,new ListBox{HorizontalScrollbar=true,IntegralHeight=false},"",22,137,496,184);
            var detail=PlaceSetup(f,new TextBox{ReadOnly=true,Multiline=true},"",22,332,496,65);
            var toggle=PlaceSetup(f,new Button(),"Add favorite",22,420,150,36);
            var shuffle=PlaceSetup(f,new Button(),"Random favorite",350,88,168,36);
            var cancel=PlaceSetup(f,new Button{DialogResult=DialogResult.Cancel},"Cancel",277,420,105,36);
            var use=PlaceSetup(f,new Button(),"Select table",394,420,124,36);
            string chosen=null;
            string[] paths=new string[0];
            Action show=()=>{
                string path=list.SelectedIndex<0?null:paths[list.SelectedIndex];
                bool liked=path!=null && File.Exists(TableFile(path,".favorite"));
                toggle.Text=liked?"Remove favorite":"Add favorite";
                use.Enabled=File.Exists(path);
                toggle.Enabled=liked || use.Enabled;
                detail.Text=path==null?(tabs.SelectedIndex==0?"Recent tables appear after a VR launch.":"Choose a table on the main window and click Add favorite."):path;
            };
            Action reload=()=>{
                list.Items.Clear();
                paths=tabs.SelectedIndex==0?SavedTables(".recent").Take(20).ToArray():
                    SavedTables(".favorite").OrderBy(p=>Path.GetFileName(p),StringComparer.CurrentCultureIgnoreCase).ToArray();
                foreach(string p in paths)list.Items.Add((File.Exists(p)?"":"[Missing] ")+Path.GetFileName(p));
                if(paths.Length>0)list.SelectedIndex=0;
                show();
            };
            list.SelectedIndexChanged+=(s,e)=>show();
            tabs.SelectedIndexChanged+=(s,e)=>reload();
            toggle.Click+=(s,e)=>Try(()=>{
                int index=list.SelectedIndex;
                string path=paths[index];
                Favorite(path,!File.Exists(TableFile(path,".favorite")));
                reload();list.SelectedIndex=Math.Min(index,paths.Length-1);RefreshTable();
            });
            use.Click+=(s,e)=>{chosen=paths[list.SelectedIndex];f.DialogResult=DialogResult.OK;};
            list.DoubleClick+=(s,e)=>{if(use.Enabled)use.PerformClick();};
            shuffle.Click+=(s,e)=>Try(()=>{chosen=RandomFavorite(selected);f.DialogResult=DialogResult.OK;});
            tabs.SelectedIndex=SavedTables(".recent").Length>0?0:1;
            f.AcceptButton=use;f.CancelButton=cancel;Style(f,use);
            if(f.ShowDialog(this)==DialogResult.OK)SelectTable(chosen);
        }
    }
    static int[] TuningValues(string file,int[] defaults,int[] min,int[] max){
        if(!File.Exists(file))return defaults;
        return ParseTuning(file,File.ReadAllText(file),min,max);
    }
    static int[] ParseTuning(string file,string text,int[] min,int[] max){
        var parts=text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        var values=new int[min.Length];
        if(parts.Length!=values.Length)throw new InvalidDataException("Invalid table tuning file. "+file);
        for(int i=0;i<parts.Length;i++)
            if(!Int32.TryParse(parts[i],System.Globalization.NumberStyles.None,Inv,out values[i]) || values[i]<min[i] || values[i]>max[i])
                throw new InvalidDataException("Invalid table tuning value. "+file);
        return values;
    }
    static void SaveOverrides(string[] files,string[] before,string[] after){
        using(Guard()){
            for(int i=0;i<files.Length;i++)
                if((File.Exists(files[i])?File.ReadAllText(files[i]):null)!=before[i])
                    throw new IOException("The profile changed. Reopen Table profile before saving.");
            var done=new Stack<int>();
            try{
                for(int i=0;i<files.Length;i++){
                    if(before[i]==after[i])continue;
                    if(after[i]==null)File.Delete(files[i]);else Write(files[i],after[i]);
                    done.Push(i);
                }
            }catch{
                foreach(int i in done)if(before[i]==null)File.Delete(files[i]);else Write(files[i],before[i]);
                throw;
            }
        }
    }
    void EditProfile(){
        string path=selected;
        if(!File.Exists(path))throw new IOException("Choose an existing VPX table first.");
        Sync();
        if(!Fields().SequenceEqual(displayed))throw new IOException("Save or undo your cabinet position edits first.");
        var files=new[]{".position",".pull",".nudge"}.Select(ext=>TableFile(path,ext)).ToArray();
        var before=files.Select(file=>File.Exists(file)?File.ReadAllText(file):null).ToArray();
        var defaults=Fields();
        // A table whose height the layer evened out starts its own position from where it sits now.
        defaults[3]=Math.Max(-100,Math.Min(100,defaults[3]+StandardRaise(path)));
        var position=before[0]==null?defaults:Values(files[0]);
        var motion=MotionSettings.Load();
        int[] pull=TuningValues(files[1],new[]{motion.LegacyPull,motion.Curve,motion.Release},new[]{1,0,0},new[]{200,100,500});
        int[] nudge=TuningValues(files[2],new[]{100,motion.Smooth,motion.Suppression,motion.Recovery},new[]{0,0,0,0},new[]{200,100,100,1000});
        using(var f=SetupDialog("Table profile","Changes apply only to the selected table.",635))
        using(var tips=new WrapTip{InitialDelay=300,AutoPopDelay=18000,ShowAlways=true}){
            f.AutoScroll=true;
            f.Height=Math.Min(f.Height,Screen.FromControl(this).WorkingArea.Height-36);
            var name=PlaceSetup(f,new Label{UseMnemonic=false,AutoEllipsis=true,ForeColor=Teal},Path.GetFileName(path),22,86,495,25);
            tips.SetToolTip(name,path);
            PlaceSetup(f,new Label(),"A dot marks a custom group. Clear its checkbox and save to use cabinet defaults. Table scale and button assignments stay shared.",22,118,495,46);
            string[] groups={"Position","Plunger","Nudge"};
            var tabs=new Button[3];
            var panels=new Panel[3];var enabled=new CheckBox[3];
            var fields=new List<NumericUpDown>[3];
            string[] descriptions={
                "These offsets replace the cabinet position when you align this table. Clear the checkbox and save to reset to global alignment.",
                "These values replace the cabinet curve, release time and previous maximum pull. VPX then applies its usual dead zone, travel limit and scale.",
                "Strength scales the filtered motion before VPX applies its axis limits and sensor settings. The cabinet dead zones still apply."};
            decimal[][] inherited={
                defaults.Skip(1).ToArray(),new decimal[]{motion.LegacyPull,motion.Curve,motion.Release},
                new decimal[]{100,motion.Smooth,motion.Suppression,motion.Recovery}};
            var drafts=new decimal[3][];
            for(int i=0;i<3;i++){
                int j=i;
                tabs[i]=PlaceSetup(f,new Button{AccessibleName=groups[i]},groups[i],22+i*168,166,160,37);
                var panel=panels[i]=PlaceSetup(f,new Panel(),"",22,216,496,299);
                fields[i]=new List<NumericUpDown>();
                enabled[i]=new CheckBox{Text="Use custom "+groups[i].ToLowerInvariant()+" settings for this table",
                    Bounds=new Rectangle(0,0,490,30),Checked=before[i]!=null,ForeColor=WizardAccent};
                panel.Controls.Add(enabled[i]);
                panel.Controls.Add(new Label{Text=descriptions[i],Bounds=new Rectangle(0,232,490,65)});
                enabled[i].CheckedChanged+=(s,e)=>{
                    bool custom=enabled[j].Checked;
                    if(!custom)drafts[j]=fields[j].Select(n=>n.Value).ToArray();
                    for(int k=0;k<fields[j].Count;k++){
                        var field=fields[j][k];
                        field.Enabled=custom;
                        field.Value=custom && drafts[j]!=null?drafts[j][k]:inherited[j][k];
                    }
                };
            }
            Action<int,string,decimal,int,int,string> number=(group,label,value,min,max,tip)=>{
                int y=42+fields[group].Count*45;
                var caption=new Label{Text=label,Bounds=new Rectangle(0,y+3,280,28)};
                var field=new NumericUpDown{AccessibleName=label,Minimum=min,Maximum=max,DecimalPlaces=group==0?1:0,
                    BackColor=Field,ForeColor=Light,Increment=group==0?.5m:1m,Value=value,Enabled=enabled[group].Checked,Bounds=new Rectangle(304,y,160,29)};
                panels[group].Controls.AddRange(new Control[]{caption,field});fields[group].Add(field);
                tips.SetToolTip(caption,tip);tips.SetToolTip(field,tip);
                foreach(Control child in field.Controls)tips.SetToolTip(child,tip);
            };
            for(int i=1;i<4;i++)number(0,PositionNames[i]+" (cm)",position[i],-100,100,
                new[]{"","Increase to move right.","Increase to move away.","Increase to raise your viewpoint (the table sits lower)."}[i]+(i==3 && StandardRaise(path)!=0?" Evened out with other tables, this one sits at ":" Cabinet default is ")+Cm(defaults[i])+".");
            number(1,"Pull strength (%)",pull[0],1,200,"Lower for weaker launches across the stroke. At 80%, a straight half pull sends 40%. Above 100%, deep pulls can reach full travel early.");
            number(1,"Sensitivity curve (%)",pull[1],0,100,"Raise for finer partial pulls. At 100%, half a pull gives quarter travel.");
            number(1,"Full release time (ms)",pull[2],0,500,"Increase to slow fast releases. Try 80 ms. Zero removes the speed limit.");
            number(2,"Nudge strength multiplier (%)",nudge[0],0,200,"100% preserves normal strength. Try 80% for a sensitive table. Zero turns nudging off for this table.");
            number(2,"Anti-Jiggy smoothing (ms)",nudge[1],0,100,SmoothHelp);
            number(2,"Rebound suppression (%)",nudge[2],0,100,SuppressHelp);
            number(2,"Recovery time (ms)",nudge[3],0,1000,RecoveryHelp);
            var inherit=new Button{Text="Reset to global alignment",Bounds=new Rectangle(0,184,228,35),
                FlatStyle=FlatStyle.Flat,BackColor=Field,ForeColor=Color.White,Cursor=Cursors.Hand};
            inherit.FlatAppearance.BorderColor=Line;
            panels[0].Controls.Add(inherit);
            inherit.Click+=(s,e)=>{enabled[0].Checked=false;};
            PlaceSetup(f,new Label{ForeColor=Muted},"Align again for position changes. Reopen the VR table for input changes.",22,518,496,44);
            var reset=PlaceSetup(f,new Button(),"Use all cabinet defaults",22,576,194,36);
            var cancel=PlaceSetup(f,new Button{DialogResult=DialogResult.Cancel},"Cancel",275,576,105,36);
            var save=PlaceSetup(f,new Button(),"Save profile",394,576,124,36);
            int active=0;
            Action show=()=>{
                for(int i=0;i<3;i++){
                    panels[i].Visible=i==active;
                    tabs[i].Text=groups[i]+(enabled[i].Checked?"  •":"");
                    tabs[i].BackColor=i==active?Violet:Field;
                    tabs[i].FlatAppearance.BorderColor=i==active?WizardAccent:Line;
                }
            };
            for(int i=0;i<3;i++){
                int j=i;
                tabs[i].Click+=(s,e)=>{active=j;show();};
                enabled[i].CheckedChanged+=(s,e)=>show();
                tips.SetToolTip(tabs[i],"A dot means this group has a table override. Save profile applies all three groups.");
            }
            reset.Click+=(s,e)=>{foreach(var box in enabled)box.Checked=false;active=0;show();};
            tips.SetToolTip(reset,"Clear all three overrides for this table. Click Save profile to apply.");
            tips.SetToolTip(inherit,"Clear only the position override. Click Save profile to apply.");
            save.Click+=(s,e)=>Try(()=>{
                var after=new string[3];
                if(!File.Exists(path))throw new IOException("The selected table is no longer available.");
                if(enabled[0].Checked)after[0]=PositionText(new[]{defaults[0]}.Concat(fields[0].Select(n=>n.Value)).ToArray());
                for(int i=1;i<3;i++)if(enabled[i].Checked)after[i]=String.Join(" ",fields[i].Select(n=>n.Value.ToString("0",Inv)));
                SaveOverrides(files,before,after);
                f.DialogResult=DialogResult.OK;
            });
            f.CancelButton=cancel;f.AcceptButton=save;Style(f,save);show();
            if(f.ShowDialog(this)==DialogResult.OK){RefreshTable();ReviewPosition();Say("Table profile saved. Align again for position changes. Reopen the table for input changes.");}
        }
    }
}

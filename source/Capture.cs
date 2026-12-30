using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class DockAlign {
    static string LockPath {get{return Path.Combine(Data,"height-lock.txt");}}
    static string AutoPath {get{return Path.Combine(Data,"auto-save.txt");}}
    static string Receipt {get{return Path.Combine(Data,"last-save.txt");}}
    static readonly string[] PositionNames={"Width","Table right","Table away","Raise player"};
    static decimal Num(string text){return decimal.Parse(text,NumberStyles.Float,Inv);}
    static decimal Round(decimal n){return decimal.Round(n,1,MidpointRounding.AwayFromZero);}
    static string Cm(decimal n){return n.ToString("+0.0;-0.0;0.0")+" cm";}
    static decimal[] Values(string file){
        return File.ReadAllText(file).Split((char[])null,StringSplitOptions.RemoveEmptyEntries)
            .Select((s,i)=>Num(s)*DisplayCentimetresPerMetre(i)).ToArray();
    }
    static decimal[] SavedOrDefaultPosition(){
        return File.Exists(Profile)?Values(Profile):new decimal[]{65,0,-30,-2};
    }
    static string Summary(decimal[] from,decimal[] to){
        return String.Join("\n",Enumerable.Range(1,3).Where(i=>from[i]!=to[i])
            .Select(i=>PositionNames[i]+"     "+Cm(from[i])+"   →   "+Cm(to[i])));
    }
    // Read just the leading BIFF bounds from GameStg/GameData. VPX's GetTableInfo
    // reports the right edge, which need not be the width. Never run table scripts.
    [ComImport,Guid("0000000B-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Storage {
        void CreateStream();
        void OpenStream([MarshalAs(UnmanagedType.LPWStr)]string name,IntPtr reserved,int mode,int zero,out System.Runtime.InteropServices.ComTypes.IStream stream);
        void CreateStorage();
        void OpenStorage([MarshalAs(UnmanagedType.LPWStr)]string name,IntPtr priority,int mode,IntPtr exclude,int zero,out Storage storage);
    }
    [DllImport("ole32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void StgOpenStorage(string file,IntPtr priority,int mode,IntPtr exclude,int zero,out Storage storage);
    static decimal TableWidth(string file){return TableDimension(file,false);}
    static decimal TableDimension(string file,bool height){
        if(!File.Exists(file) || !String.Equals(Path.GetExtension(file),".vpx",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Table file unavailable. Refresh the automatic plugin if launching directly.");
        Storage root=null,game=null;System.Runtime.InteropServices.ComTypes.IStream stream=null;
        try{
            StgOpenStorage(file,IntPtr.Zero,32,IntPtr.Zero,0,out root);
            root.OpenStorage("GameStg",IntPtr.Zero,16,IntPtr.Zero,0,out game);
            game.OpenStream("GameData",IntPtr.Zero,16,0,out stream);
            if(height)return NativeHeight(stream);
            byte[] b=new byte[36];stream.Read(b,b.Length,IntPtr.Zero);
            for(int i=0;i<3;i++)if(BitConverter.ToInt32(b,12*i)!=8 ||
                System.Text.Encoding.ASCII.GetString(b,12*i+4,4)!=new[]{"LEFT","TOPX","RGHT"}[i])
                throw new InvalidDataException("Unknown table dimensions.");
            decimal width=(decimal)(BitConverter.ToSingle(b,32)-BitConverter.ToSingle(b,8));
            if(width<=0)throw new InvalidDataException("Invalid playfield width.");
            return width*2.54m*1.0625m/50m+2.25m*2.54m;
        }finally{
            if(stream!=null)Marshal.ReleaseComObject(stream);
            if(game!=null)Marshal.ReleaseComObject(game);
            if(root!=null)Marshal.ReleaseComObject(root);
        }
    }
    // Glass height above the playfield at the lockbar end, in cm, as VPX loads it.
    // Must agree with nativeGlassBottom in NativeScale.h.
    static bool TableGlass(string file,out decimal cm){
        cm=0;
        Storage root=null,game=null;System.Runtime.InteropServices.ComTypes.IStream stream=null;
        try{
            StgOpenStorage(file,IntPtr.Zero,32,IntPtr.Zero,0,out root);
            root.OpenStorage("GameStg",IntPtr.Zero,16,IntPtr.Zero,0,out game);
            game.OpenStream("Version",IntPtr.Zero,16,0,out stream);
            byte[] header=new byte[8],value=new byte[4];
            stream.Read(header,4,IntPtr.Zero);
            int version=BitConverter.ToInt32(header,0);
            Marshal.ReleaseComObject(stream);stream=null;
            game.OpenStream("GameData",IntPtr.Zero,16,0,out stream);
            float top=210,bottom=210;
            bool haveBottom=false;
            for(int i=0;i<100000;i++){
                Array.Clear(header,0,8);
                stream.Read(header,8,IntPtr.Zero);
                int size=BitConverter.ToInt32(header,0);
                string tag=System.Text.Encoding.ASCII.GetString(header,4,4);
                if(size<4)return false;
                if(tag=="CODE" || tag=="ENDB")break;
                if((tag=="GLAS" || tag=="GLAB") && size==8){
                    Array.Clear(value,0,4);
                    stream.Read(value,4,IntPtr.Zero);
                    if(tag=="GLAS")top=BitConverter.ToSingle(value,0);
                    else{bottom=BitConverter.ToSingle(value,0);haveBottom=true;}
                    continue;
                }
                stream.Seek(size-4,1,IntPtr.Zero);
            }
            if(version<1080 || !haveBottom)bottom=top;
            cm=(decimal)bottom*2.54m*1.0625m/50m;
            return cm>0 && cm<=100;
        }catch(Exception){cm=0;return false;}
        finally{
            if(stream!=null)Marshal.ReleaseComObject(stream);
            if(game!=null)Marshal.ReleaseComObject(game);
            if(root!=null)Marshal.ReleaseComObject(root);
        }
    }
    static decimal NativeHeight(System.Runtime.InteropServices.ComTypes.IStream stream){
        // Older tables without CLBH use VPX's 91 cm default. Stop before script data.
        byte[] header=new byte[8];
        for(int i=0;i<100000;i++){
            Array.Clear(header,0,8);
            stream.Read(header,8,IntPtr.Zero);
            int size=BitConverter.ToInt32(header,0);
            string tag=System.Text.Encoding.ASCII.GetString(header,4,4);
            if(size<4)break;
            if(tag=="CODE" || tag=="ENDB")return 91m;
            if(tag=="CLBH" && size==8){
                byte[] value=new byte[4];
                stream.Read(value,4,IntPtr.Zero);
                decimal height=(decimal)BitConverter.ToSingle(value,0)*2.54m*1.0625m/50m;
                if(height>0 && height<=250)return height;
                break;
            }
            stream.Seek(size-4,1,IntPtr.Zero);
        }
        throw new InvalidDataException("Cannot determine this table's lockbar height.");
    }
    sealed class Alignment {
        public long Token;
        public int Pid;
        public string Source,Table;
        public decimal Yaw,X,Y;
        public decimal[] Start,Next;
        public bool Complete;
        public decimal CapturedScale;
        decimal gripHeight,span,width;
        string host,roomSettings;
        public string Detail="";
        public DateTime Time {get{return DateTime.FromFileTimeUtc(Token);}}
        public string Backup {get{return Path.Combine(Data,"before-alignment-"+Token.ToString(Inv)+".txt");}}
        public bool Running{
            get{try{using(var p=Process.GetProcessById(Pid))return !p.HasExited && p.StartTime.ToUniversalTime()<=Time;}
                catch(ArgumentException){return false;}}
        }
        public static Alignment Load(){
            string[] lines=File.ReadAllLines(LockPath,Utf8);
            string[] v=lines[0].Split(' ');
            bool modern=v.Length==15 && v[0]=="v4" && lines.Length>=10;
            if(!((v.Length==11 && v[0]=="v2") || (v.Length==12 && v[0]=="v3") || modern) || lines.Length<2)
                throw new InvalidDataException("Start a fresh table and align once with the updated DockAlign.");
            return new Alignment{
                gripHeight=modern?Num(v[12]):0,span=modern?Num(v[13]):0,width=modern?Num(v[14]):0,
                host=modern?lines[2]:null,roomSettings=modern?"[Room]\n"+String.Join("\n",lines.Skip(3)):null,
                CapturedScale=v.Length>=12?Num(v[11]):0m,Token=long.Parse(v[1]),Pid=int.Parse(v[2]),newer=v[3]=="private109" || v[3]=="normal109" || v[3]=="custom109",
                Source=v[3]=="private109"?"private":v[3]=="normal109"?"normal":v[3]=="custom109"?"custom":v[3],Table=lines[1],
                Yaw=Num(v[5]),X=Num(v[6]),Y=Num(v[7]),
                Start=new[]{100*Num(v[8]),100*Num(v[9]),100*Num(v[10]),-100*Num(v[4])}};
        }
        bool newer;
        public string ResultIni {get{return Source=="private"?Path.Combine(PlayerData(Data,newer),"VPinballX.ini"):GlobalProfile(newer);}}
        string LocalIni(){
            if(Source=="private")return Path.Combine(PlayerData(Data,newer),Hash(System.Text.Encoding.UTF8.GetBytes(Table.ToUpperInvariant())).Substring(0,20)+".ini");
            string side=Path.ChangeExtension(Table,".ini");
            if(File.Exists(side))return side;
            var dir=new DirectoryInfo(Path.GetDirectoryName(Table));
            return Path.Combine(dir.FullName,dir.Name+".ini");
        }
        // Match VPX controller centering. The 5 cm lockbar gap scales with the playfield.
        public decimal OriginY(string global){

            string side=LocalIni(),local=File.Exists(side)?File.ReadAllText(side,Bytes):"";
            Func<string,decimal,decimal> setting=(key,def)=>{
                string s=Read(local,"PlayerVR",key);
                if(s.Length==0)s=Read(global,"PlayerVR",key);
                return s.Length==0?def:Num(s);
            };
            // v2 captures used the saved cabinet width. v3 records the exact scale at alignment, even if the user changes it later.
            decimal scale=CapturedScale>0?CapturedScale:Start[0]*setting("ControllerLockbarScale",1)/TableWidth(Table);
            return Y+setting("ControllerCabYOffset",0)+5*Math.Max(.1m,Math.Min(2m,scale));
        }
        // Raise player (cm) the layer added for this table from standard-height.txt.
        // Zero for a table with its own position and for locks from older layers.
        public decimal StandardRaise{
            get{return roomSettings==null?0m:Round(-100m*Setting("StandardHeight",0));}
        }
        public bool UsesRoom(string global){
            if(newer)return true;
            // Upgrades and downgrades can leave both generations of settings in the INI.
            if(!String.IsNullOrEmpty(host) && File.Exists(host)){
                var v=FileVersionInfo.GetVersionInfo(host);
                if(v.FileMajorPart==10 && v.FileMinorPart==8 && v.FileBuildPart==1){
                    if(v.FilePrivatePart==5436)return false;
                    if(v.FilePrivatePart>=6935)return true;
                }
            }
            return new[]{"RoomYaw","RoomOffsetX","RoomOffsetY","RoomOffsetZ"}
                .Any(key=>Read(global,"PlayerVR",key)!="");
        }
        decimal Setting(string key,decimal fallback){
            string value=Read(roomSettings,"Room",key);
            if(value=="")return fallback;
            if(value.Equals("true",StringComparison.OrdinalIgnoreCase))return 1;
            if(value.Equals("false",StringComparison.OrdinalIgnoreCase))return 0;
            return Num(value);
        }
        public decimal[] RoomOrigin(){
            if(roomSettings==null || width<=0)
                throw new InvalidDataException("This alignment predates room height capture. Start the table and align once more before adjusting height.");
            // Match VPX 6935 VRDevice controller centering. Room Z includes the
            // tracked floor, lockbar height and table offset before any button presses.
            decimal scale=Setting("OverrideLockbarWidth",1)==0?1:
                Math.Max(.1m,Math.Min(2m,(span+Setting("ControllerCabWidthOffset",0))/width));
            decimal height=Setting("OverrideLockbarHeight",1)!=0?Setting("LockbarHeight",85):scale*TableDimension(Table,true);
            return new[]{X,Y+Setting("ControllerCabYOffset",0)+5*scale,
                gripHeight-height-Setting("TableOffsetZ",0)+Setting("ControllerCabZOffset",0)};
        }
        public void Check(){
            if(File.Exists(Backup))throw new InvalidOperationException("Already saved. Recenter before making more adjustments.");
            if(!Values(PositionFile(Table)).SequenceEqual(Start))throw new InvalidOperationException("Measurements changed since alignment. Recenter to start again.");
        }
        // A matching game-end snapshot remains authoritative after VPX exits.
        // The wheel or a later game can change the process-wide room INI.
        public string FinalRoom(){
            string path=Path.Combine(Data,"wheel-room.bin");
            if(!newer || !File.Exists(path))return null;
            using(var r=new BinaryReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))){
                if(r.ReadInt64()!=Token || r.ReadInt32()!=Pid)return null;
                if(r.BaseStream.Length!=28)throw new InvalidDataException("Incomplete game-end room.");
                string text="[PlayerVR]\n";
                foreach(string key in new[]{"RoomYaw","RoomOffsetX","RoomOffsetY","RoomOffsetZ"})
                    text+=key+"="+r.ReadSingle().ToString("R",Inv)+"\n";
                return text;
            }
        }
        public void ReadResult(){
            Check();
            if(Source!="private" && Source!="normal")throw new InvalidOperationException("Custom VPX settings require manual entry.");
            string text=FinalRoom();
            if(text==null){
                if(Running)throw new InvalidOperationException("Exit VPX to read the final position.");
                string ini=ResultIni;
                if(!File.Exists(ini)||File.GetLastWriteTimeUtc(ini)<=Time)throw new IOException("No newer VPX position was saved.");
                text=File.ReadAllText(ini,Bytes);
            }
            bool room=UsesRoom(text);
            Func<string,decimal> get=k=>{
                string value=Read(text,"PlayerVR",k);
                if(value=="")throw new InvalidDataException("VPX did not save "+k+". Align again and exit VPX before saving.");
                return Num(value);
            };
            decimal rotation=Math.Abs((get(room?"RoomYaw":"Orientation")-Yaw)%360m);
            if(rotation>.05m && rotation<359.95m)
                throw new InvalidDataException("The saved VPX angle differs from the alignment. Position was not saved. Align again before adjusting height.");
            string prefix=room?"RoomOffset":"Table";
            decimal x=get(prefix+"X"),y=get(prefix+"Y"),z=get(prefix+"Z");
            decimal[] origin=room?RoomOrigin():new[]{X,0m,0m};
            Next=(decimal[])Start.Clone();
            // A positive physical right shift reduces TableX. Moving away increases TableY.
            Next[1]-=Round(x-origin[0]);
            Next[3]-=Round(z-origin[2]);
            Complete=false;Detail="";
            try{Next[2]+=Round(y-(room?origin[1]:OriginY(text)));Complete=true;}
            catch(Exception){Detail="Depth unavailable. Refresh the plugin or check the table file. Review other axes manually.";}
            Validate();
        }
        public void Validate(){
            if(Next.Skip(1).Any(n=>Math.Abs(n)>100))throw new InvalidOperationException("Result outside ±100 cm. Check your position and align again.");
        }
        public bool AutoAllowed(){
            long enabled;
            return AutoMode(out enabled)!=0 && enabled<Token;
        }
    }
    static FileStream Guard(){
        Directory.CreateDirectory(Data);
        return new FileStream(Path.Combine(Data,"alignment-write.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
    }
    static void Commit(Alignment expected,bool automatic,bool manual,bool local=false){
        using(Guard()){
            var h=Alignment.Load();
            if(h.Token!=expected.Token || h.Table!=expected.Table)throw new InvalidOperationException("Alignment changed. Review the new position.");
            h.Check();
            if(manual)h.Next=expected.Next;
            else h.ReadResult();
            if(!h.Next.SequenceEqual(expected.Next))throw new InvalidOperationException("The position changed. Review it again.");
            if(automatic && (!h.Complete || !h.AutoAllowed()))return;
            h.Validate();
            if(h.Start.SequenceEqual(h.Next))return;
            if(automatic)local=AutoLocal();
            if(local && (!TablePath(h.Table) || !File.Exists(h.Table)))
                throw new IOException("Table-only save skipped. The running table could not be identified. Cabinet defaults are unchanged.");
            string target=local?TableFile(h.Table,".position"):Profile;
            string source=File.Exists(target)?target:Profile;
            var values=Values(source);
            var previous=(decimal[])values.Clone();
            // Apply the movement, not the result. A table with its own position starts from
            // different values than the shared one, and it must keep the adjustment too.
            string own=local?null:PositionFile(h.Table);
            if(own==Profile)own=null;
            for(int i=1;i<4;i++)values[i]+=h.Next[i]-h.Start[i];
            // A table given its height by the standard had no position of its own.
            // Its first table-only save must hold that height too, or it would be lost.
            if(local && !File.Exists(target))values[3]+=h.StandardRaise;
            if(values.Skip(1).Any(n=>Math.Abs(n)>100))
                throw new InvalidOperationException("The shared position would leave the 100 cm range. Save this adjustment for the current table only.");
            string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            string ownTmp=own==null?null:own+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(tmp,PositionText(values),Utf8);
                if(own!=null){
                    var mine=Values(own);
                    for(int i=1;i<4;i++)mine[i]=h.Next[i];
                    File.WriteAllText(ownTmp,PositionText(mine),Utf8);
                }
                var current=Alignment.Load();
                if(current.Token!=h.Token || current.Table!=h.Table)throw new IOException("Alignment changed.");
                current.Check();
                if(File.Exists(target))File.Replace(tmp,target,h.Backup);
                else{
                    File.Copy(source,h.Backup);
                    try{File.Move(tmp,target);}catch{File.Delete(h.Backup);throw;}
                }
                if(own!=null)File.Replace(ownTmp,own,h.Backup+".table");
                string destination=local?Path.GetFileName(h.Table):"cabinet defaults";
                string note=own!=null?" and "+Path.GetFileName(h.Table):"";
                Write(Receipt,(automatic?"Automatically saved":"Saved")+" for "+destination+note+"\n"+Summary(previous,values));
                Write(h.Backup+".receipt",File.ReadAllText(Receipt));
                // In Automatic the first save to cabinet defaults is the calibration.
                if(!local && AutoMode()==3 && !File.Exists(CalibratedPath))Write(CalibratedPath,"1\r\n");
            }finally{
                if(File.Exists(tmp))File.Delete(tmp);
                if(ownTmp!=null && File.Exists(ownTmp))File.Delete(ownTmp);
            }
        }
    }
    static int FinishTable(string token,string pid){
        try{
            var h=Alignment.Load();
            if(h.Token.ToString(Inv)!=token || h.Pid.ToString(Inv)!=pid || h.FinalRoom()==null)
                throw new InvalidOperationException("Game-end snapshot does not match the active alignment.");
            if(!h.AutoAllowed() || File.Exists(h.Backup))return 0;
            h.ReadResult();
            if(!h.Complete)throw new InvalidOperationException(h.Detail);
            if(h.Next.SequenceEqual(h.Start))return 0;
            Commit(h,true,false);
            if(!File.Exists(h.Backup+".receipt"))throw new IOException("No completed save receipt.");
            File.AppendAllText(Log,"Game-end position saved for "+Path.GetFileName(h.Table)+Environment.NewLine);
            return 0;
        }catch(Exception e){
            try{File.AppendAllText(Log,"Game-end save skipped. "+e.Message+Environment.NewLine);}catch{}
            return 1;
        }
    }
    // The OpenXR layer starts this short-lived, windowless mode only on opt-in.
    // Wait for the actual process to exit so its final INI write has completed.
    static int FinishAlignment(string token){
        try{
            var h=Alignment.Load();
            if(h.Token.ToString(Inv)!=token || !h.AutoAllowed() || File.Exists(h.Backup))return 0;
            try{using(var p=Process.GetProcessById(h.Pid)){
                if(p.StartTime.ToUniversalTime()>h.Time)return 1;
                IntPtr handle=p.Handle; // Retain the OS handle to read the exit code of a process we did not launch.
                p.WaitForExit();if(p.ExitCode!=0)return 1;
            }}catch(ArgumentException){}
            if(Alignment.Load().Token!=h.Token || !h.AutoAllowed() || File.Exists(h.Backup))return 0;
            h.ReadResult();
            if(h.Complete && !h.Next.SequenceEqual(h.Start))Commit(h,true,false);
            return 0;
        }catch(Exception e){
            try{File.AppendAllText(Log,"Auto-save skipped. "+e.Message+Environment.NewLine);}catch{}
            return 1;
        }
    }

    readonly Label positionNote=new Label{TextAlign=ContentAlignment.MiddleLeft};
    readonly Button keepPosition=new Button();
    readonly ComboBox autoSave=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
    readonly ComboBox keepScope=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
    long offeredToken;
    int offeredMode=-1;
    // Automatic: the first adjustment sets cabinet defaults for every table, and each one
    // after it is saved for the table being played. auto-calibrated.txt marks the switch.
    static readonly string[] Modes={"Off","Current table only","Cabinet defaults","Automatic"};
    static string CalibratedPath {get{return Path.Combine(Data,"auto-calibrated.txt");}}
    static bool AutoLocal(){
        int mode=AutoMode();
        return mode==1 || (mode==3 && File.Exists(CalibratedPath));
    }
    static int AutoMode(out long enabled){
        enabled=0;
        if(!File.Exists(AutoPath))return 0;
        var parts=File.ReadAllText(AutoPath).Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length<1 || !long.TryParse(parts[0],out enabled))return 0;
        if(parts.Length==1)return 2; // Existing enabled profiles saved globally.
        // Older versions read anything but "table" here as Off.
        return parts.Length!=2?0:parts[1]=="table"?1:parts[1]=="auto"?3:0;
    }
    static int AutoMode(){long stamp;return AutoMode(out stamp);}
    // Off deletes auto-save.txt, so a chosen Off needs its own record. An alignment log means
    // this copy was already in use before that record existed, and its Off is kept.
    static string AutoChosenPath {get{return Path.Combine(Data,"auto-save-chosen.txt");}}
    static bool AutoUnset(){return !File.Exists(AutoPath) && !File.Exists(AutoChosenPath) && !File.Exists(Log);}
    static string AutoText(int mode){
        return DateTime.UtcNow.ToFileTimeUtc().ToString(Inv)+(mode==1?" table":mode==3?" auto":"");
    }
    static bool PreferLocal(Alignment h){return AutoLocal() || (AutoMode()==0 && PositionFile(h.Table)!=Profile);}
    readonly Timer waitForExit=new Timer{Interval=900};
    Alignment offered;
    decimal[] displayed;
    decimal[] Fields(){return measures.Select(m=>m.Value).ToArray();}
    void Sync(){
        if(!File.Exists(Profile))return;
        var saved=Values(Profile);
        if(saved.SequenceEqual(displayed))return;
        if(!Fields().SequenceEqual(displayed) && !Fields().SequenceEqual(saved))
            throw new InvalidOperationException("Saved alignment changed while you were editing. Reopen DockAlign to see it before making more changes.");
        displayed=saved;
        for(int i=0;i<4;i++)measures[i].Value=saved[i];
    }
    void SaveFields(){
        using(Guard()){
            Sync();
            Write(Profile,String.Join(" ",Fields().Select((v,i)=>(v/DisplayCentimetresPerMetre(i)).ToString(Inv)))+"\r\n");
            Write(Path.Combine(Data,"scale-percent.txt"),scalePercent.Value.ToString("0.0",Inv)+"\r\n");
            displayed=Fields();
        }
    }
    void SetMode(int mode){
        using(Guard()){
            if(mode==3){
                // Coming from a saving mode the cabinet is already set up. Otherwise the
                // next adjustment is the calibration.
                int before=AutoMode();
                if(before==1 || before==2)Write(CalibratedPath,"1\r\n");
                else if(before!=3)File.Delete(CalibratedPath);
            }
            if(mode!=0)Write(AutoPath,AutoText(mode));
            else if(File.Exists(AutoPath))File.Delete(AutoPath);
            Write(AutoChosenPath,"1\r\n");
        }
    }
    void SetupCapture(WrapTip tips){
        displayed=Fields();
        positionNote.UseMnemonic=false;positionNote.AutoEllipsis=true;
        const string autoSaveHelp="Choose a mode before aligning. Make your final adjustments in VPX after the last DockAlign lock.\n\n"+
            "Off lets you review and save the changes yourself.\n"+
            "Current table only saves a position for the table you are playing.\n"+
            "Cabinet defaults updates the shared position. Saved table positions still take priority.\n"+
            "Automatic uses your first adjustment for every table, then saves each later one for the table you are playing.\n\n"+
            "VPX 10.9 standalone saves when you quit the table.\n"+
            "Other supported builds save when you exit VPX.";
        var autoSaveLabel=new Label{AccessibleDescription=autoSaveHelp};
        Add(autoSaveLabel,"Auto-save position",24,459,178,26);
        autoSave.SetBounds(207,455,174,30);
        // Automatic only: forget the first adjustment so the next one sets every table again.
        const string recalibrateHelp="Start over if your first adjustment was off. Your next adjustment then sets the position for every table again.\nTables with their own saved position keep it.";
        Add(recalibrate,"Recalibrate...",390,453,174,34);
        recalibrate.Name="Recalibrate";recalibrate.AccessibleDescription=recalibrateHelp;
        tips.SetToolTip(recalibrate,recalibrateHelp);
        recalibrate.Click+=(s,e)=>Try(Recalibrate);
        autoSave.AccessibleName="Auto-save position";
        autoSave.AccessibleDescription=autoSaveHelp;
        autoSave.Items.AddRange(Modes);autoSave.SelectedIndex=AutoMode();Controls.Add(autoSave);
        tips.SetToolTip(autoSaveLabel,autoSaveHelp);
        tips.SetToolTip(autoSave,autoSaveHelp);
        autoSave.SelectionChangeCommitted+=(s,e)=>{
            Try(()=>{SetMode(autoSave.SelectedIndex);
                Say(new[]{"Review changes here after closing the table. Other builds require exiting VPX.","After your next alignment, changes save only for the table running in VPX.","Changes update cabinet defaults. Existing table overrides still take priority.",
                    File.Exists(CalibratedPath)?"After your next alignment, changes save only for the table running in VPX.":"Your next adjustment sets the position for every table. After that, changes save only for the table you are playing."}[autoSave.SelectedIndex]);});
            autoSave.SelectedIndex=AutoMode();
            ReviewPosition();
        };
        keepScope.SetBounds(390,493,174,28);keepScope.AccessibleName="Keep position for";
        keepScope.Items.AddRange(new[]{"Cabinet defaults","Current table only"});Controls.Add(keepScope);
        tips.SetToolTip(keepScope,"Current table means the table named beside the captured changes. Cabinet defaults affect tables without a position override.");
        Add(positionNote,"",24,488,540,82);
        positionNote.Padding=new Padding(10,0,10,0);
        positionNote.BackColor=Tint; positionNote.ForeColor=Teal;
        Add(keepPosition,"Keep position",390,528,174,36);
        keepPosition.Click+=(s,e)=>Try(KeepPosition);
        Activated+=(s,e)=>ReviewPosition();
        // Watch only the small receipt and lock timestamps. Do not reopen the table on each tick.
        string last="";
        waitForExit.Tick+=(s,e)=>{
            string state=File.GetLastWriteTimeUtc(LockPath).Ticks+"/"+File.GetLastWriteTimeUtc(Profile).Ticks+"/"+File.GetLastWriteTimeUtc(Receipt).Ticks;
            if(state!=last || waiting){last=state;ReviewPosition();}
        };
        waitForExit.Start();
        Disposed+=(s,e)=>waitForExit.Dispose();
    }
    readonly Button recalibrate=new Button();
    void Recalibrate(){
        using(var confirm=SetupDialog("Recalibrate","Set the position for every table again.",262)){
            PlaceSetup(confirm,new Label(),
                "Your next adjustment will set the position for every table, the way your first one did. Align a table, adjust it until it feels right and quit the table.",
                22,91,496,48);
            PlaceSetup(confirm,new Label{ForeColor=Muted},
                "Tables with their own saved position keep it. To include them, use Reset all table positions.",
                22,146,496,44);
            var cancel=PlaceSetup(confirm,new Button{DialogResult=DialogResult.Cancel},"Cancel",260,206,106,36);
            var go=PlaceSetup(confirm,new Button{DialogResult=DialogResult.OK},"Recalibrate",378,206,140,36);
            Style(confirm,go);
            confirm.CancelButton=cancel;confirm.AcceptButton=go;
            if(confirm.ShowDialog(this)!=DialogResult.OK)return;
        }
        using(Guard())File.Delete(CalibratedPath);
        ReviewPosition();
        Say("Your next adjustment sets the position for every table.");
    }
    bool waiting;
    void ReviewPosition(){
        waiting=false;offered=null;keepPosition.Visible=keepScope.Visible=false;
        recalibrate.Visible=AutoMode()==3 && File.Exists(CalibratedPath);
        positionNote.Width=keepPosition.Right-positionNote.Left;
        string guide="Align once and adjust X, Y or Z. Close the table without recentering. Standalone 10.9 can save between games. Otherwise exit VPX.";
        try{
            RefreshPositionCount();Sync();RefreshTable();
            if(!File.Exists(LockPath)){positionNote.Text=guide;return;}
            var h=Alignment.Load();
            if(File.Exists(h.Backup)){
                positionNote.Text=File.Exists(h.Backup+".receipt")?File.ReadAllText(h.Backup+".receipt"):
                    "Position already saved. Align again before adjusting.";
                return;
            }
            if(h.Running && h.FinalRoom()==null){
                waiting=true;
                positionNote.Text=Path.GetFileName(h.Table)+"   /   "+(PositionFile(h.Table)==Profile?"Cabinet position":"Table position")+"\n"+
                    (h.AutoAllowed()?"Auto-save   /   "+(AutoMode()!=3?Modes[AutoMode()]:AutoLocal()?"Automatic, this table":"Automatic, sets every table"):"Review here before starting another game.")+
                    "\nAdjust without aligning again. Close the table or exit VPX.";
                return;
            }
            h.ReadResult();
            string pendingChanges=Summary(h.Start,h.Next);
            if(pendingChanges==""){positionNote.Text=h.Complete?"No change since the last alignment.\n"+guide:h.Detail;return;}
            offered=h;
            positionNote.Width=keepPosition.Left-positionNote.Left-positionNote.Padding.Left;
            if(offeredToken!=h.Token || offeredMode!=AutoMode()){keepScope.SelectedIndex=PreferLocal(h)?1:0;offeredToken=h.Token;offeredMode=AutoMode();}
            keepScope.Visible=true;
            positionNote.Text=(TablePath(h.Table)?Path.GetFileName(h.Table):"Table unknown")+(h.Complete?"":" (depth unavailable)")+"\n"+pendingChanges;
            keepPosition.Text="Keep position";
            keepPosition.Visible=true;
        }catch(Exception e){positionNote.Text=e.Message;}
    }
    void KeepPosition(){
        var expected=offered;
        ReviewPosition();
        if(expected==null || offered==null || expected.Token!=offered.Token || !expected.Next.SequenceEqual(offered.Next)){
            Say("The position changed. Review it again.");return;
        }
        if(!Fields().SequenceEqual(displayed))throw new InvalidOperationException("Finish your edits before keeping a position.");
        Commit(expected,false,false,keepScope.SelectedIndex==1);ReviewPosition();
        Say("Position saved. Align again to apply it.");
    }
    void CaptureCalibration(){
        if(!File.Exists(LockPath))throw new InvalidOperationException("Align once before entering offsets.");
        var h=Alignment.Load();h.Check();
        if(!Fields().SequenceEqual(displayed))throw new InvalidOperationException("Finish your edits before entering offsets.");
        decimal? y=null;
        decimal z=0;
        string global=File.Exists(h.ResultIni)?Raw(h.ResultIni):"";
        bool room=h.UsesRoom(global);
        if(room){
            var baseline=h.RoomOrigin();
            y=baseline[1];z=baseline[2];
        }else if(h.Source!="custom"){
            try{y=h.OriginY(global);}catch{ }
        }
        string offset=room?"Room Offset":"View Offset";
        using(var f=new Form{Text=Brand+"   /   Live position",Font=Font,ClientSize=new Size(506,452),
            AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),StartPosition=FormStartPosition.CenterParent,
            FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false}){
            Banner(f,"Enter VPX offsets","Optional while playing",66);
            f.Controls.Add(new Label{Bounds=new Rectangle(20,79,465,54),Text="Copy the signed "+offset+" values from Virtual Reality Settings. Leave unchanged axes blank. Saving here finishes this alignment."});
            var inputs=new TextBox[3];
            for(int i=0;i<3;i++){
                string name=offset+" "+"XYZ"[i]+" (cm)";
                f.Controls.Add(new Label{Text=name,Bounds=new Rectangle(20,139+i*37,185,29)});
                inputs[i]=new TextBox{AccessibleName=name,Bounds=new Rectangle(210,135+i*37,110,28),Enabled=i!=1||y.HasValue};
                f.Controls.Add(inputs[i]);
                f.Controls.Add(new Label{Text=i==1&&!y.HasValue?"Unavailable":PositionNames[i+1],Bounds=new Rectangle(340,139+i*37,140,28)});
            }
            var preview=new Label{Bounds=new Rectangle(20,250,465,82),BackColor=Tint,ForeColor=Teal,TextAlign=ContentAlignment.MiddleCenter};
            var scope=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(20,345,182,30)};
            scope.Items.AddRange(new[]{"Cabinet defaults","Current table only"});scope.SelectedIndex=PreferLocal(h)?1:0;
            f.Controls.Add(scope);
            f.Controls.Add(new Label{UseMnemonic=false,AutoEllipsis=true,Text=Path.GetFileName(h.Table),Bounds=new Rectangle(212,349,273,26)});
            var cancel=new Button{Text="Cancel",Bounds=new Rectangle(177,397,118,36),DialogResult=DialogResult.Cancel};
            var save=new Button{Text="Keep position",Bounds=new Rectangle(307,397,178,36)};
            f.Controls.AddRange(new Control[]{preview,cancel,save});Style(f,save);f.CancelButton=cancel;
            Action update=()=>{
                save.Enabled=false;
                try{
                    h.Next=(decimal[])h.Start.Clone();
                    decimal[] origin={Round(h.X),Round(y??0),Round(z)};
                    for(int i=0;i<3;i++)if(inputs[i].Text.Trim()!=""){
                        decimal v=Num(inputs[i].Text.Trim().Replace(',','.'));
                        if(Math.Abs(v)>(room?1000:100) || Round(v)!=v)throw new FormatException();
                        h.Next[i+1]+=(i==1?1:-1)*(v-origin[i]);
                    }
                    h.Validate();preview.Text=Summary(h.Start,h.Next);
                    save.Enabled=preview.Text.Length>0;
                    if(!save.Enabled)preview.Text="Enter a changed value to preview the new position.";
                }catch(Exception){preview.Text="Use one decimal place. The resulting position must be within ±100 cm.";}
            };
            foreach(var input in inputs)input.TextChanged+=(s,e)=>update();
            save.Click+=(s,e)=>Try(()=>{Commit(h,false,true,scope.SelectedIndex==1);f.DialogResult=DialogResult.OK;});
            update();f.ShowDialog(this);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

// Compiled only by Test-Preferences.ps1. Tests never access live settings.
sealed partial class DockAlign {
    static int checks;
    static void Expect(bool ok,string label) {
        if(!ok)throw new Exception(label);
        Console.WriteLine("PASS "+label); checks++;
    }
    static void Unexpected(string name,List<Difference> rows) {throw new Exception("Unexpected review "+name);}
    static void SyncTest(string dst,string src) {
        var p=new LaunchProfile(dst,src,"70",false);p.Check();p.Save();
    }
    static void TestTables(string dir){
        string a=Path.Combine(dir,"A","Café.vpx"),b=Path.Combine(dir,"B","Café.vpx");
        foreach(string path in new[]{a,b}){Directory.CreateDirectory(Path.GetDirectoryName(path));Write(path,"");}
        Expect(TableKey(a)==TableKey(a.ToUpperInvariant()) && TableKey(a)!=TableKey(b),"case-insensitive full paths distinguish same names");
        Favorite(a,true);Favorite(b,true);
        Expect(RandomFavorite(a)==b && RandomFavorite(b)==a,"random favorites avoid repeats");
        File.Delete(b);
        Expect(RandomFavorite(b)==a && SavedTables(".favorite").Length==2,"missing favorite skipped and removable");
        Favorite(b,false);Write(b,"");
        Write(TableFile(a,".recent"),a);Write(TableFile(b,".recent"),b);
        File.SetLastWriteTimeUtc(TableFile(a,".recent"),DateTime.UtcNow.AddMinutes(-2));
        Expect(SavedTables(".recent").SequenceEqual(new[]{b,a}),"most recent first");
        string global="0.65 0 -0.25 0.088",local=TableFile(a,".position");
        Write(Profile,global);Write(AutoPath,"1 table");
        long token=DateTime.UtcNow.AddMinutes(-1).ToFileTimeUtc();
        Action<string,string,string> capture=(table,start,z)=>{
            token++;
            Write(LockPath,"v4 "+token+" 2147483647 private "+start+" 0 0 0 0.65 0 -0.25 1 100 57 57\n"+table+
                "\n\nOverrideLockbarWidth=\nOverrideLockbarHeight=\nLockbarHeight=\nControllerCabWidthOffset=\nControllerCabYOffset=\nControllerCabZOffset=\nTableOffsetZ=\n");
            Write(PrivateIni,"[PlayerVR]\nRoomYaw = 0\nRoomOffsetX = 0\nRoomOffsetY = 5\nRoomOffsetZ = "+z+"\n");
        };
        Func<int> finish=()=>FinishAlignment(token.ToString(Inv));
        capture(a,"0.088","18.9");
        Expect(finish()==0 && Values(local)[3]==-12.7m && File.ReadAllText(Profile)==global && PositionFile(b)==Profile,"table-only exit leaves other table at -8.8");
        capture(a,"0.127","16");
        Expect(finish()==0 && Values(local)[3]==-13.7m && File.ReadAllText(Profile)==global,"repeat capture starts at table override");
        capture("","0.088","19");
        Expect(finish()!=0 && File.ReadAllText(Profile)==global,"unknown table cannot fall back to global");
        capture(b,"0.088","18");
        File.Delete(b);
        Expect(finish()!=0 && !File.Exists(TableFile(b,".position")) && File.ReadAllText(Profile)==global,"missing table fails closed");
        Write(b,"");Write(AutoPath,"1");
        capture(b,"0.088","16");
        Expect(finish()==0 && Values(Profile)[3]==-9.8m && Values(local)[3]==-13.7m,"legacy global mode preserves table override");
        Write(AutoPath,"1 table");
        string pull=TableFile(a,".pull"),nudge=TableFile(a,".nudge");
        Write(pull,"75 25 80");Write(nudge,"80 30 60 180");
        string transfer=Path.Combine(dir,"tables.json");
        ExportBackup(transfer,Snapshot(null));
        var backup=ReadBackup(transfer);
        Expect(backup.TableSave && !backup.AutoSave && !File.ReadAllText(transfer).Contains("Café"),"table-only mode safe for older readers and no history paths");
        var files=new[]{local,pull,nudge};
        SaveOverrides(files,files.Select(File.ReadAllText).ToArray(),new string[3]);
        Expect(PositionFile(a)==Profile && !File.Exists(pull) && !File.Exists(nudge),"reset inherits latest defaults");
        RestoreBackup(backup,false,null);
        Expect(!File.Exists(local) && AutoMode()==1,"optional table restore skipped, mode restored");
        RestoreBackup(backup,false,null,true);
        Expect(Values(local)[3]==-13.7m && File.ReadAllText(pull)=="75 25 80" && File.ReadAllText(nudge)=="80 30 60 180","profile backup round trip");
        backup.Tables.Add("../cabinet.txt","0.65 0 0 0");
        bool rejected=false;try{ValidateBackup(backup);}catch(InvalidDataException){rejected=true;}
        Expect(rejected,"reject table backup path traversal");
        bool stale=false;try{SaveOverrides(files,new string[3],new string[3]);}catch(IOException){stale=true;}
        Expect(stale && File.Exists(local),"reject stale table editor");
    }
    static void TestTransfer(string dir){
        Directory.CreateDirectory(Data);
        string direct=Path.Combine(dir,"direct.ini");
        string id="SDLJoy_0300fa675e0400008e0200003e037801_1";
        string marker=Path.Combine(Data,id+".preset");
        string signals=XR.SignalFile(id);
        string scale=Path.Combine(Data,"scale-percent.txt");
        string path=Path.Combine(dir,"transfer.json");
        string privateText=Mark+"[Input]\r\nMapping.Plunger0.Position = "+id+";516;P;0;1;1\r\nPlungerSensorCount = 1\r\nMapping.LeftFlipper = Key;225\r\n[Player]\r\nPlungerRetract = 0\r\nSecret = private-value\r\n";
        Write(Profile,"0.65 0.012 -0.25 0.118");
        Write(scale,"104.5");
        Write(AutoPath,"1");
        Write(SoundSettings,"off tap voice warning");
        Write(marker,id);
        Write(signals,"lf=4\r\nrf=5\r\n");
        Write(PrivateIni,privateText,Bytes);
        Write(direct,"[Input]\r\nMapping.LeftFlipper = Key;50\r\n",Bytes);
        Write(SetupFile,"generic");
        Write(FilterFile,"15 80 25 85");
        Write(Generic.SignalFile(id),"input1=4");
        ExportBackup(path,Snapshot(direct));
        Write(SetupFile,"xr");
        Write(FilterFile,"0 0 0 100");
        Expect(!File.ReadAllText(path).Contains("private-value"),"export excludes unrelated settings");
        var b=ReadBackup(path);
        Write(Profile,"0.65 0 0 0");
        Write(scale,"90");
        File.Delete(AutoPath);
        File.Delete(marker);
        File.Delete(signals);
        Write(SoundSettings,"off off");
        Write(PrivateIni,Mark+"[Input]\r\nMapping.LeftFlipper = Key;40\r\n[Player]\r\nAudio = local\r\n",Bytes);
        Write(direct,"[Input]\r\nMapping.LeftFlipper = Key;41\r\n",Bytes);
        Write(LockPath,"v3 134411541231743700 1 private 0 0 0 0 0.65 0 0 1\r\nexample.vpx\r\n");
        string previous=RestoreBackup(b,false,direct);
        Expect(ScalePercent(Data)==104.5m && Values(Profile)[3]==-11.8m && File.Exists(AutoPath),"position, sign, scale and auto-save restored");
        Expect(!File.Exists(LockPath) && LastLock().Contains("2026"),"pending position cleared and alignment time retained");
        Expect(ReadCues(SoundSettings).SequenceEqual(new[]{0,1,6,5}),"sound choices restored");
        Expect(Raw(PrivateIni).Contains("Key;40") && Raw(direct).Contains("Key;41") && !File.Exists(marker),"optional controls skipped");
        Expect(ReadBackup(Path.Combine(previous,"previous.json")).Scale==90 && File.Exists(Path.Combine(previous,"direct.ini"))==false,"alignment-only backup");
        string saved=Raw(PrivateIni);
        using(File.Open(direct,FileMode.Open,FileAccess.Read,FileShare.Read)){
            bool failed=false;
            try{RestoreBackup(b,true,direct);}catch(IOException){failed=true;}
            Expect(failed && Raw(PrivateIni)==saved && !File.Exists(marker),"failed direct write rolls back private settings and newly created files");
        }
        Expect(!GenericMode && FilterValues()=="0 0 0 100","optional filter and mode import skipped");
        string backup=RestoreBackup(b,true,direct);
        Expect(GenericMode && FilterValues()=="15 80 25 85","filter and cabinet mode transfer");
        Expect(Raw(PrivateIni).StartsWith(Mark) && Raw(PrivateIni).Contains("Audio = local") && Raw(PrivateIni).Contains("Key;225") && Raw(direct).Contains("Key;50"),"independent direct and private bindings, BOM and unrelated preferences");
        Expect(Raw(Path.Combine(backup,"VPinballX.ini"))==saved && File.ReadAllText(marker)==id && File.Exists(signals),"original bytes and controller presets");
        RestoreBackup(b,true,direct);
        Expect(Read(Raw(PrivateIni),"Input","Mapping.Plunger0.Position").StartsWith(id),"repeat restore retains plunger axis");
        Expect(MotionSettings.Parse("0 0 0 100").Encode()=="0 0 0 100 0 0","fresh and legacy filters start neutral");
        Expect(MotionSettings.Parse("0 83 25 90 0 0").Encode()=="0 83 25 90 0 0","zero recovery survives reload");
        ValidateTableSetting("table-0123456789ABCDEF0123456789ABCDEF.nudge","100 0 0 0");
        Write(FilterFile,"30 80 25 85 60 180");
        ExportBackup(path+".six",Snapshot(direct));
        Write(FilterFile,"0 0 0 100");
        RestoreBackup(ReadBackup(path+".six"),true,direct);
        Expect(MotionSettings.Load().Encode()=="30 80 25 85 60 180","rebound and legacy pull round trip");
        b.Presets.Add("../bad.preset",id);
        bool rejected=false;
        try{RestoreBackup(b,true,direct);}catch(InvalidDataException){rejected=true;}
        Expect(rejected,"reject paths outside cabinet settings");
        b=ReadBackup(path);
        b.Inputs["Mapping.LeftFlipper"]="bad\n[Plugin.Test]";
        rejected=false;
        try{ValidateBackup(b);}catch(InvalidDataException){rejected=true;}
        Expect(rejected,"reject injected INI sections");
        b=ReadBackup(path);
        b.Scale=0;
        rejected=false;
        try{ValidateBackup(b);}catch(InvalidDataException){rejected=true;}
        Expect(rejected,"reject invalid scale");
    }
    public static class PreferenceTests {
        public static void Main(string[] args) {
            const string sensor="[Input]\r\nMapping.Nudge0.Strength = 0.6\r\n";
            string tuned=sensor.Replace("0.6","0.8");
            string installed=NormalText(tuned+"[Frontend]\r\nTableFolders = C:\\VR Tables\r\n",true,null);
            Expect(Read(installed,"Input","Mapping.Nudge0.Strength")=="0.8" &&
                Read(installed,"Frontend","TableFolders")==@"C:\VR Tables" &&
                Read(installed,"PlayerVR","OverrideLockbarWidth")=="1","10.9 install retains native tuning and library");
            Expect(NormalText(installed,true,null)==installed,"repeat 10.9 refresh is stable");
            bool bindingBlocked=false;
            try{NormalText(sensor+"Mapping.Start = OpenXR;12\r\n",true,null);}
            catch(Exception e){bindingBlocked=e.Message.Contains("Mapping.Start");}
            Expect(bindingBlocked,"10.9 detects a competing alignment button");
            Expect(MergePreferences("",sensor,sensor,tuned,Unexpected,true).Contains("0.8"),"linked native tuning reaches private launch");
            Expect(MergePreferences("",sensor,sensor,tuned,Unexpected)==sensor,"legacy inputs remain private");
            string custom=sensor.Replace("0.6","0.4");
            Expect(MergePreferences("",sensor,custom,tuned,(n,r)=>r.Clear(),true)==custom,"review can retain divergent private tuning");
            Expect(PlayerData("settings",false)=="settings" && PlayerData("settings",true)==Path.Combine("settings","10.9"),"separate private profiles");
            const string flex="[Plugin.FlexDMD]\r\nEnable = 1\r\n";
            const string off="[Plugin.FlexDMD]\r\nEnable = 0\r\n";
            const string pup="[Plugin.PUP]\r\nEnable = 1\r\nPUPFolder = C:\\Pin Up\\System\r\n";
            string dir=args[0],src=Path.Combine(dir,"table.ini"),dst=Path.Combine(dir,"private.ini");
            string original=Mark+"; legacy "+(char)233+"\r\n[PlayerVR]\r\nTableX = 9\r\n[Input]\r\nMapping.LeftFlipper = MyButton\r\n";
            Write(dst,original,Bytes);
            Write(src,flex+"[PlayerVR]\r\nTableX = 1\r\n[Input]\r\nMapping.LeftFlipper = Other\r\n",Bytes);
            string normal=Raw(src);
            SyncTest(dst,src);
            Expect(Raw(dst).Contains(flex),"existing private table inherits newly added FlexDMD");
            Expect(Raw(dst).StartsWith(Mark+"; legacy "+(char)233) && Raw(dst).Contains("TableX = 9") && Raw(dst).Contains("MyButton"),"BOM, legacy byte, position and input retained");
            Expect(Raw(src)==normal,"upstream untouched");
            Expect(Raw(Directory.GetFiles(Path.Combine(dir,"profile-backups")).Single())==original,"exact pre-migration backup");
            string first=Raw(dst);SyncTest(dst,src);Expect(Raw(dst)==first,"repeat launch stable");
            Write(src,off+pup,Bytes);SyncTest(dst,src);
            Expect(Raw(dst).Contains(off) && Raw(dst).Contains("C:\\Pin Up\\System"),"later disable and PuP path propagate");
            Write(src,pup,Bytes);SyncTest(dst,src);
            Expect(Val(PreferenceValues(Raw(dst)),"Plugin.FlexDMD"+Sep+"Enable")=="","removed key inherits again");
            string saved=Raw(dst);SyncTest(dst,null);Expect(Raw(dst)==saved,"missing file preserves private settings");
            Expect(MergePreferences("",flex,off,flex,Unexpected)==off,"private-only edit persists");
            bool asked=false;
            string keep=MergePreferences("",null,off,flex,(n,r)=>{asked=r.Count==1;r.Clear();});
            Expect(asked && keep==off,"legacy conflict can keep private");
            Expect(MergePreferences("",null,off,flex,(n,r)=>{})==flex,"legacy conflict can take normal");
            Expect(MergePreferences("",flex,off,"",(n,r)=>r.Clear())==off,"concurrent removal can keep private");
            Expect(MergePreferences("",null,flex,"",(n,r)=>r.Clear())==flex,"private-only plugin survives migration");
            Expect(MergePreferences("",null,off+pup,flex,(n,r)=>r.RemoveAll(x=>x.Key.StartsWith("Plugin.PUP"))).Contains(flex),"mixed choices");
            bool cancelled=false;
            try {MergePreferences("",null,off,flex,(n,r)=>{throw new OperationCanceledException();});}
            catch(OperationCanceledException){cancelled=true;}
            Expect(cancelled,"review cancellation propagates before save");
            var pending=new LaunchProfile(dst,src,"70",false);
            Write(src,flex,Bytes);bool blocked=false;
            try{pending.Check();}catch(IOException){blocked=true;}
            Expect(blocked && Raw(dst)==saved,"concurrent upstream edit blocks stale write");
            string fresh=Path.Combine(dir,"fresh.ini");SyncTest(fresh,null);SyncTest(fresh,src);
            Expect(Raw(fresh).Contains(flex),"sidecar created after first launch");
            Func<string,Version> parse=json=>ParseRelease(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json))).Number;
            string sample="{\"tag_name\":\"v1.10.0\",\"draft\":false,\"prerelease\":false}";
            Expect(parse(sample)>parse(sample.Replace("1.10.0","1.9.9")),"numeric ordering for multi-digit releases");
            var future=new Version(AppVersion.Major,AppVersion.Minor+1,0);
            Expect(parse(sample.Replace("1.10.0",future.ToString()))>AppVersion,"newer published release");
            Expect(parse(sample.Replace("1.10.0",AppVersion.ToString()))==AppVersion,"equal release");
            Expect(parse(sample.Replace("v1.10.0","1.1.0"))<AppVersion,"older published release without prefix");
            foreach(string bad in new[]{sample.Replace("false","true"),sample.Replace("v1.10.0","v1.2.0-beta"),sample.Replace("v1.10.0","../bad"),"{}"}) {
                bool rejected=false;try{parse(bad);}catch(Exception){rejected=true;}
                Expect(rejected,"reject invalid or unpublished release");
            }
            string firstTable=Path.Combine(dir,"firstTable.vpx"),second=Path.Combine(dir,"second.VPX");
            Write(firstTable,"");Write(firstTable+".bak","");
            Expect(NextTable(firstTable)==null,"single table and unrelated files");
            Write(second,"");
            Expect(NextTable(firstTable)==second && NextTable(second)==firstTable,"random selection excludes current table");
            Expect(VrStatus("[PlayerVR]\r\nAskToTurnOn = 0\r\n",true)=="On" && VrStatus("[PlayerVR]\nAskToTurnOn=1\n",true)=="Autodetect" &&
                   VrStatus("[PlayerVR]\r\nAskToTurnOn = 2\r\n",true)==VrOff && VrStatus("[PlayerVR]\r\nAskToTurnOn = 2\r\n",false)==VrOff,"VR switch read from the VPX profile");
            Expect(VrStatus("[Player]\r\nAskToTurnOn = 0\r\n",true)==VrOff && VrStatus("",true)==VrOff && VrStatus("",false)=="VPX default" &&
                   VrStatus("[PlayerVR]\r\nAskToTurnOn = 7\r\n",true).StartsWith("Unrecognized"),"unset VR switch is off on 10.9 only, odd values are reported");
            TestTransfer(dir);
            TestTables(dir);
            if(args.Length>1 && args[1]=="live")Console.WriteLine("GitHub latest "+LatestRelease().Tag);
            Console.WriteLine(checks+" preference checks passed");
        }
    }
}

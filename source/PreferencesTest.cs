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
    public static class PreferenceTests {
        public static void Main(string[] args) {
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
            Expect(parse(sample)>AppVersion,"numeric ordering for multi-digit releases");
            Expect(parse(sample.Replace("1.10.0",AppVersion.ToString()))==AppVersion,"equal release");
            Expect(parse(sample.Replace("v1.10.0","1.1.0"))<AppVersion,"older published release without prefix");
            foreach(string bad in new[]{sample.Replace("false","true"),sample.Replace("v1.10.0","v1.2.0-beta"),sample.Replace("v1.10.0","../bad"),"{}"}) {
                bool rejected=false;try{parse(bad);}catch(Exception){rejected=true;}
                Expect(rejected,"reject invalid or unpublished release");
            }
            if(args.Length>1 && args[1]=="live")Console.WriteLine("GitHub latest "+LatestRelease().Tag);
            Console.WriteLine(checks+" preference checks passed");
        }
    }
}

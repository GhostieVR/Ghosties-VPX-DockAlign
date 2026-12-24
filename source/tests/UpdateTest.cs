using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

// Checks for Update now (Updates.cs). Run from a folder holding a copy of DockAlign.exe, layer and plugin.
// Arguments: the release notes file to show, then "live" to download the real latest release from GitHub.
class UpdateTest {
    const BindingFlags Any=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    static Type app;
    static Form home;
    static void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);Console.WriteLine("PASS "+what);}
    static object Call(object target,string name,params object[] args){
        try{return app.GetMethod(name,Any).Invoke(target,args);}
        catch(TargetInvocationException e){throw e.InnerException;}
    }
    static string Fails(Action action){
        try{action();}catch(Exception e){return e.Message;}
        return null;
    }
    static object Release(string json){return Call(null,"ParseRelease",new MemoryStream(Encoding.UTF8.GetBytes(json)));}
    static string Json(string version,string assets,string body="notes"){
        return "{\"tag_name\":\"v"+version+"\",\"draft\":false,\"prerelease\":false,\"body\":\""+body+"\",\"assets\":["+assets+"]}";
    }
    static string Asset(string name,string url,long size,string digest){
        return "{\"name\":\""+name+"\",\"browser_download_url\":\""+url+"\",\"size\":"+size+(digest==null?"":",\"digest\":\""+digest+"\"")+"}";
    }
    static void Zip(string file,params KeyValuePair<string,byte[]>[] entries){
        if(File.Exists(file))File.Delete(file);
        using(var z=ZipFile.Open(file,ZipArchiveMode.Create))
            foreach(var e in entries)using(var s=z.CreateEntry(e.Key).Open())s.Write(e.Value,0,e.Value.Length);
    }
    static KeyValuePair<string,byte[]> E(string name,string text){return new KeyValuePair<string,byte[]>(name,Encoding.UTF8.GetBytes(text));}
    static KeyValuePair<string,byte[]> E(string name,byte[] data){return new KeyValuePair<string,byte[]>(name,data);}
    static void Fill(string folder,string tag){
        foreach(string rel in new[]{"DockAlign.exe",@"layer\DockAlign.dll",@"layer\DockAlign.json",@"plugin\DockAlignPlugin.dll",@"plugin\plugin.cfg",@"docs\guide.md"}){
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder,rel)));
            File.WriteAllText(Path.Combine(folder,rel),tag+" "+rel);
        }
    }
    static void Snap(Form f,string name){
        Application.DoEvents();
        using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(name+".png");}
    }
    static void Dialog(Action open,Action<Form> action){
        Exception error=null;bool seen=false;
        using(var timer=new Timer{Interval=200}){
            timer.Tick+=(s,e)=>{
                var d=Application.OpenForms.Cast<Form>().Last();
                if(d==home)return;
                timer.Stop();seen=true;
                try{action(d);}catch(Exception ex){error=ex;}
                finally{if(d.Visible)d.Close();}
            };
            timer.Start();open();
        }
        if(error!=null)throw error;
        if(!seen)throw new Exception("FAIL dialog did not open");
    }
    [STAThread] static int Main(string[] args){
        try{Run(args);Console.WriteLine("Update checks passed.");return 0;}
        catch(Exception e){Console.WriteLine(e.Message);Console.WriteLine(e.StackTrace);return 1;}
    }
    static void Run(string[] args){
        string here=Directory.GetCurrentDirectory();
        app=Assembly.LoadFrom(Path.Combine(here,"DockAlign.exe")).GetType("DockAlign");
        string version=((Version)app.GetField("AppVersion",Any).GetValue(null)).ToString();
        string name="Ghosties-DockAlign-v"+version+".zip";
        string url="https://github.com/GhostieVR/Ghosties-VPX-DockAlign/releases/download/v"+version+"/"+name;
        string digest="sha256:"+new string('a',64);

        // Choosing the package.
        object good=Release(Json(version,Asset("Ghosties-DockAlign-v"+version+"-source.zip",url.Replace(".zip","-source.zip"),5,digest)+","+Asset(name,url,100,digest)));
        object asset=Call(null,"UpdatePackage",good);
        Check((string)asset.GetType().GetProperty("Name").GetValue(asset,null)==name,"the release ZIP is chosen, not the source ZIP");
        Check(Fails(()=>Call(null,"UpdatePackage",Release(Json(version,Asset(name,url,100,null)))))!=null,"a package without a published SHA-256 is refused");
        Check(Fails(()=>Call(null,"UpdatePackage",Release(Json(version,Asset(name,"https://example.com/"+name,100,digest)))))!=null,"a package from another site is refused");
        Check(Fails(()=>Call(null,"UpdatePackage",Release(Json(version,Asset(name,url.Replace("/v"+version+"/","/v0.0.1/"),100,digest)))))!=null,"a package from another release is refused");
        Check(Fails(()=>Call(null,"UpdatePackage",Release(Json(version,Asset(name,url,300L*1024*1024,digest)))))!=null,"an oversized package is refused");
        Check(Fails(()=>Call(null,"UpdatePackage",Release(Json(version,""))))!=null,"a release with no assets is refused");
        Check(Fails(()=>Call(null,"UpdatePackage",Release("{\"tag_name\":\"v"+version+"\",\"draft\":false,\"prerelease\":false}")))!=null,"a release without an asset list is refused");

        // The download check.
        string work=Path.Combine(here,"work");
        Directory.CreateDirectory(work);
        byte[] exe=File.ReadAllBytes(Path.Combine(here,"DockAlign.exe"));
        string zip=Path.Combine(work,"package.zip");
        Zip(zip,E("DockAlign/DockAlign.exe",exe),E("DockAlign/layer/DockAlign.dll","new layer"),E("DockAlign/layer/DockAlign.json","{}"),
            E("DockAlign/plugin/DockAlignPlugin.dll","new plugin"),E("DockAlign/plugin/plugin.cfg","cfg"),E("DockAlign/docs/guide.md","new guide"),
            E("DockAlign/docs/images/new.png","png"),E("DockAlign/settings/cabinet.txt","MUST NOT BE USED"));
        string sha=(string)Call(null,"Sha256",zip);
        object real=Call(null,"UpdatePackage",Release(Json(version,Asset(name,url,new FileInfo(zip).Length,"sha256:"+sha))));
        Check(Fails(()=>Call(null,"CheckDownload",zip,real))==null,"a download matching GitHub's size and SHA-256 is accepted");
        Check(Fails(()=>Call(null,"CheckDownload",zip,Call(null,"UpdatePackage",Release(Json(version,Asset(name,url,new FileInfo(zip).Length,digest))))))!=null,"a download with another SHA-256 is refused");
        Check(Fails(()=>Call(null,"CheckDownload",zip,Call(null,"UpdatePackage",Release(Json(version,Asset(name,url,new FileInfo(zip).Length+1,"sha256:"+sha))))))!=null,"a download with another size is refused");

        // Unpacking.
        string staged=(string)Call(null,"ExtractPackage",zip,Path.Combine(work,"stage"));
        Check(File.Exists(Path.Combine(staged,"DockAlign.exe")) && File.ReadAllText(Path.Combine(staged,@"docs\images\new.png"))=="png","the package unpacks with its folders");
        Check(!Directory.Exists(Path.Combine(staged,"settings")),"a settings folder in the package is ignored");
        Check(Fails(()=>Call(null,"CheckPackage",staged,new Version(version)))==null,"a package holding the announced version is accepted");
        Check(Fails(()=>Call(null,"CheckPackage",staged,new Version(9,9,9)))!=null,"a package holding another version is refused");
        string bad=Path.Combine(work,"bad.zip");
        Zip(bad,E("DockAlign/../escape.txt","x"));
        Check(Fails(()=>Call(null,"ExtractPackage",bad,Path.Combine(work,"bad1")))!=null && !File.Exists(Path.Combine(work,"escape.txt")),"a file name that climbs out of the folder is refused");
        Zip(bad,E("Other/DockAlign.exe","x"));
        Check(Fails(()=>Call(null,"ExtractPackage",bad,Path.Combine(work,"bad2")))!=null,"a package with another top folder is refused");
        Zip(bad,E("DockAlign/docs/guide.md","only docs"));
        string partial=(string)Call(null,"ExtractPackage",bad,Path.Combine(work,"bad3"));
        Check(Fails(()=>Call(null,"CheckPackage",partial,new Version(version)))!=null,"a package without the program is refused");

        // Replacing the files.
        string fake=Path.Combine(work,"home"),backup=Path.Combine(work,"backup"),stage2=Path.Combine(work,"stage2");
        Fill(fake,"old");Fill(stage2,"new");
        File.WriteAllText(Path.Combine(stage2,@"docs\added.md"),"new added");
        Directory.CreateDirectory(Path.Combine(fake,"settings"));
        File.WriteAllText(Path.Combine(fake,@"settings\cabinet.txt"),"my cabinet");
        File.WriteAllText(Path.Combine(fake,"notes of mine.txt"),"mine");
        Call(null,"ApplyUpdate",stage2,fake,backup);
        Check(File.ReadAllText(Path.Combine(fake,"DockAlign.exe"))=="new DockAlign.exe" && File.ReadAllText(Path.Combine(fake,@"plugin\plugin.cfg"))==@"new plugin\plugin.cfg" &&
              File.ReadAllText(Path.Combine(fake,@"docs\added.md"))=="new added","every packaged file is replaced or added");
        Check(File.ReadAllText(Path.Combine(fake,@"settings\cabinet.txt"))=="my cabinet" && File.ReadAllText(Path.Combine(fake,"notes of mine.txt"))=="mine","settings and unrelated files are untouched");
        Check(File.ReadAllText(Path.Combine(backup,"DockAlign.exe"))=="old DockAlign.exe" && File.ReadAllText(Path.Combine(backup,@"layer\DockAlign.dll"))==@"old layer\DockAlign.dll" &&
              !File.Exists(Path.Combine(backup,@"docs\added.md")) && !Directory.Exists(Path.Combine(backup,"settings")),"the replaced files are backed up, and only those");
        Check(Directory.GetFiles(fake,"*.old-update",SearchOption.AllDirectories).Length==6,"the old files wait beside the new ones");
        Call(null,"CleanOldFiles",fake);
        Check(Directory.GetFiles(fake,"*.old-update",SearchOption.AllDirectories).Length==0,"the old files are removed at the next start");

        // A file that cannot be replaced puts everything back.
        Fill(stage2,"newer");
        string blocked=Path.Combine(fake,@"plugin\plugin.cfg");
        string refused;
        using(new FileStream(blocked,FileMode.Open,FileAccess.Read,FileShare.None))
            refused=Fails(()=>Call(null,"ApplyUpdate",stage2,fake,Path.Combine(work,"backup2")));
        Check(refused!=null && refused.Contains("could not back up") && refused.Contains("nothing was changed"),"a file that cannot be read stops the update before any change");
        // Readable but not renamable: the backup succeeds and the replacement fails part way.
        using(new FileStream(blocked,FileMode.Open,FileAccess.Read,FileShare.Read))
            refused=Fails(()=>Call(null,"ApplyUpdate",stage2,fake,Path.Combine(work,"backup2")));
        Check(refused!=null && refused.Contains("could not replace") && refused.Contains("nothing was changed"),"a file that cannot be replaced stops the update part way");
        Check(File.ReadAllText(Path.Combine(fake,"DockAlign.exe"))=="new DockAlign.exe" && File.ReadAllText(blocked)==@"new plugin\plugin.cfg" &&
              File.ReadAllText(Path.Combine(fake,@"docs\added.md"))=="new added" && Directory.GetFiles(fake,"*.old-update",SearchOption.AllDirectories).Length==0,
              "after a stopped update every file is as it was");
        string settingsStage=Path.Combine(work,"stage3");
        Fill(settingsStage,"x");Directory.CreateDirectory(Path.Combine(settingsStage,"settings"));File.WriteAllText(Path.Combine(settingsStage,@"settings\cabinet.txt"),"x");
        Check(Fails(()=>Call(null,"ApplyUpdate",settingsStage,fake,Path.Combine(work,"backup3")))!=null && File.ReadAllText(Path.Combine(fake,@"settings\cabinet.txt"))=="my cabinet",
              "files staged for the settings folder are refused");

        // A program that is running can still be replaced.
        string live=Path.Combine(work,"running");
        Directory.CreateDirectory(live);
        foreach(string part in new[]{"layer","plugin"}){
            Directory.CreateDirectory(Path.Combine(live,part));
            foreach(string f in Directory.GetFiles(Path.Combine(here,part)))File.Copy(f,Path.Combine(live,part,Path.GetFileName(f)));
        }
        File.Copy(Path.Combine(here,"DockAlign.exe"),Path.Combine(live,"DockAlign.exe"));
        using(var running=Process.Start(new ProcessStartInfo(Path.Combine(live,"DockAlign.exe")){UseShellExecute=false,WorkingDirectory=live})){
            try{
                System.Threading.Thread.Sleep(2500);
                Check(!running.HasExited,"the copy to be replaced is running");
                string stage4=Path.Combine(work,"stage4");
                Fill(stage4,"replacement");
                Call(null,"ApplyUpdate",stage4,live,Path.Combine(work,"backup4"));
                Check(File.ReadAllText(Path.Combine(live,"DockAlign.exe"))=="replacement DockAlign.exe" && !running.HasExited,"a running DockAlign.exe is replaced while it runs");
                Check(new FileInfo(Path.Combine(work,"backup4","DockAlign.exe")).Length==exe.Length,"the running program is backed up first");
            }finally{
                try{running.Kill();running.WaitForExit(5000);}catch{}
            }
        }
        Call(null,"CleanOldFiles",live);
        Check(Directory.GetFiles(live,"*.old-update",SearchOption.AllDirectories).Length==0,"its old file is removed once it has closed");

        // Old backups.
        string backups=Path.Combine(work,"backups");
        for(int i=0;i<5;i++){Directory.CreateDirectory(Path.Combine(backups,"b"+i));Directory.SetCreationTimeUtc(Path.Combine(backups,"b"+i),DateTime.UtcNow.AddDays(i-10));}
        Call(null,"PruneBackups",backups,3);
        Check(String.Join(",",Directory.GetDirectories(backups).Select(Path.GetFileName).OrderBy(x=>x))=="b2,b3,b4","the three newest backups are kept");

        // Release notes.
        string notes=args.Length>0 && File.Exists(args[0])?File.ReadAllText(args[0]):
            "# Title\n\nIntro **bold** and `code`.\n\n## Changes\n\n- **One:** first\n- Two [link](https://example.com)\n\n## Install or update\n\n1. Download.\n\nSHA-256 of the ZIP: `abc`\n";
        string shown=(string)Call(null,"NotesText",notes);
        Check(shown.Length>20 && !shown.Contains("**") && !shown.Contains("`") && !shown.Contains("#") && !shown.Contains("]("),"release notes are shown without Markdown marks");
        Check(!shown.Contains("Install or update") && !shown.Contains("SHA-256") && !shown.Contains("Download"),"the manual install steps are left out of the notes");
        Check(shown.Contains("•  "),"list items keep a bullet");
        Check((string)Call(null,"NotesText",(object)null)=="","missing notes give empty text");

        // The windows.
        Application.EnableVisualStyles();
        string data=Path.Combine(here,"settings"),marker=Path.Combine(data,"update-notes.txt");
        Directory.CreateDirectory(data);
        using(home=(Form)Activator.CreateInstance(app,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{null},null)){
            home.Show();
            int answer=-1;
            Dialog(()=>answer=(int)Call(home,"AskUpdate",Release(Json("9.9.9",""))),d=>{
                Check(d.Controls.OfType<Button>().Any(b=>b.Name=="UpdateNow") && d.Controls.OfType<Button>().Any(b=>b.Name=="UpdatePage"),"the update question offers Update now and the release page");
                Check(d.Controls.OfType<Label>().Single().Text.Contains("9.9.9") && d.Controls.OfType<Label>().Single().Text.Contains("settings folder is kept"),"it names the new version and says settings are kept");
                Snap(d,"update-ask");
            });
            Check(answer==0,"closing the question does nothing");
            Dialog(()=>answer=(int)Call(home,"AskUpdate",Release(Json("9.9.9",""))),d=>d.Controls.OfType<Button>().Single(b=>b.Name=="UpdateNow").PerformClick());
            Check(answer==1,"Update now is reported");

            File.WriteAllText(marker,version+"\nv"+version+"\n"+notes);
            Dialog(()=>Call(home,"FinishUpdate"),d=>{
                string result=d.Controls.OfType<Label>().Single(l=>l.Name=="UpdateResult").Text;
                string body=d.Controls.OfType<TextBox>().Single(t=>t.Name=="UpdateNotes").Text;
                Check(result.Contains(version+" is installed") && result.Contains("no VPX plugin needed a refresh"),"after the restart the result is reported: "+result.Replace("\r\n"," / "));
                Check(body==shown,"the release notes appear after the restart");
                Snap(d,"update-notes");
            });
            Check(!File.Exists(marker),"the notes appear once");
            File.WriteAllText(marker,"0.0.1\nv0.0.1\nold notes");
            Call(home,"FinishUpdate");
            Check(!File.Exists(marker) && Application.OpenForms.Count==1,"notes left by another version are discarded without a window");
        }

        if(args.Length>1 && args[1]=="live"){
            object latest=Call(null,"LatestRelease");
            Version number=(Version)latest.GetType().GetField("Number",Any).GetValue(latest);
            object package=Call(null,"UpdatePackage",latest);
            int last=-1;
            string file=(string)Call(null,"DownloadPackage",package,Path.Combine(work,"live"),(Action<int>)(p=>last=p));
            Check(last==100 && new FileInfo(file).Length>1000000,"the latest release "+number+" downloads from GitHub and matches its published SHA-256");
            string unpacked=(string)Call(null,"ExtractPackage",file,Path.Combine(work,"live"));
            Check(Fails(()=>Call(null,"CheckPackage",unpacked,number))==null,"the downloaded release unpacks and holds version "+number);
            string body=(string)latest.GetType().GetProperty("Notes").GetValue(latest,null);
            Check(((string)Call(null,"NotesText",body)).Length>100,"the latest release has notes to show");
        }
    }
}

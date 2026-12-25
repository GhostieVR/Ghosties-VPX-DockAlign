using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyVersion("1.13.13.0")]
[assembly: AssemblyFileVersion("1.13.13.0")]
sealed partial class DockAlign {
    const string Repository = "GhostieVR/Ghosties-VPX-DockAlign";
    const string Releases = "https://github.com/"+Repository+"/releases";
    static readonly Version AppVersion = new Version(typeof(DockAlign).Assembly.GetName().Version.ToString(3));

    [DataContract]
    sealed class ReleaseInfo {
        [DataMember(Name="tag_name",IsRequired=true)] public string Tag {get;set;}
        [DataMember(Name="draft",IsRequired=true)] public bool Draft {get;set;}
        [DataMember(Name="prerelease",IsRequired=true)] public bool Preview {get;set;}
        [DataMember(Name="body")] public string Notes {get;set;}
        [DataMember(Name="assets")] public ReleaseAsset[] Assets {get;set;}
        public Version Number;
    }
    [DataContract]
    sealed class ReleaseAsset {
        [DataMember(Name="name")] public string Name {get;set;}
        [DataMember(Name="browser_download_url")] public string Url {get;set;}
        [DataMember(Name="size")] public long Size {get;set;}
        [DataMember(Name="digest")] public string Digest {get;set;}
    }
    static ReleaseInfo ParseRelease(Stream stream) {
        var reader=new DataContractJsonSerializer(typeof(ReleaseInfo));
        var r=(ReleaseInfo)reader.ReadObject(stream);
        if(r==null || r.Draft || r.Preview || !Regex.IsMatch(r.Tag??"", @"\A[vV]?[0-9]+\.[0-9]+\.[0-9]+\z") ||
            !Version.TryParse(r.Tag.TrimStart('v','V'),out r.Number))
            throw new InvalidDataException("GitHub did not return a recognized stable release.");
        return r;
    }
    static ReleaseInfo LatestRelease() {
        // Legacy Framework applications can default to TLS 1.0. Keep certificate validation enabled.
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var request=(HttpWebRequest)WebRequest.Create("https://api.github.com/repos/"+Repository+"/releases/latest");
        request.UserAgent="DockAlign/"+AppVersion;
        request.Accept="application/vnd.github+json";
        request.Timeout=10000;
        request.ReadWriteTimeout=10000;
        using(var response=request.GetResponse())
        using(var stream=response.GetResponseStream())return ParseRelease(stream);
    }

    // Update now. Everything happens after a click: nothing is checked or downloaded in the background.
    // The package is the release ZIP, taken only from this repository's release downloads and only when
    // it matches the SHA-256 GitHub publishes for the asset. The settings folder is never written.
    // A running program cannot overwrite its own files but Windows lets them be renamed, so each old file
    // is moved aside, the new one written, and the old ones deleted when the new copy starts.
    const string OldSuffix=".old-update";
    const long PackageLimit=200L*1024*1024;
    static string UpdateNotesFile {get{return Path.Combine(Data,"update-notes.txt");}}
    static ReleaseAsset UpdatePackage(ReleaseInfo r){
        string name="Ghosties-DockAlign-v"+r.Number+".zip";
        var a=(r.Assets??new ReleaseAsset[0]).FirstOrDefault(x=>x!=null && x.Name==name);
        if(a==null || a.Url!=Releases+"/download/"+r.Tag+"/"+name || a.Size<=0 || a.Size>PackageLimit ||
            !Regex.IsMatch(a.Digest??"",@"\Asha256:[0-9a-f]{64}\z"))
            throw new InvalidDataException("This release has no update package that DockAlign can verify.");
        return a;
    }
    static string Sha256(string file){
        using(var sha=SHA256.Create())
        using(var stream=File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    static void CheckDownload(string file,ReleaseAsset a){
        if(new FileInfo(file).Length!=a.Size || "sha256:"+Sha256(file)!=a.Digest)
            throw new InvalidDataException("The download does not match the file GitHub published. Nothing was changed.");
    }
    static string DownloadPackage(ReleaseAsset a,string folder,Action<int> progress){
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,"update.zip");
        var request=(HttpWebRequest)WebRequest.Create(a.Url);
        request.UserAgent="DockAlign/"+AppVersion;
        request.Timeout=20000;
        request.ReadWriteTimeout=20000;
        using(var response=request.GetResponse())
        using(var input=response.GetResponseStream())
        using(var output=File.Create(file)){
            var buffer=new byte[81920];
            long total=0;
            int n,shown=-1;
            while((n=input.Read(buffer,0,buffer.Length))>0){
                total+=n;
                if(total>a.Size)throw new InvalidDataException("The download is larger than the file GitHub published. Nothing was changed.");
                output.Write(buffer,0,n);
                int percent=(int)(100*total/a.Size);
                if(percent!=shown && progress!=null){shown=percent;progress(percent);}
            }
        }
        CheckDownload(file,a);
        return file;
    }
    // Unpacks the ZIP's DockAlign folder into folder\DockAlign. A settings folder in the package is ignored.
    static string ExtractPackage(string zip,string folder){
        string root=Path.Combine(Path.GetFullPath(folder),"DockAlign");
        if(Directory.Exists(root))Directory.Delete(root,true);
        Directory.CreateDirectory(root);
        using(var archive=ZipFile.OpenRead(zip)){
            if(archive.Entries.Count>5000)throw new InvalidDataException("The update package has too many files.");
            long total=0;
            foreach(var entry in archive.Entries){
                string name=entry.FullName.Replace('\\','/');
                if(!name.StartsWith("DockAlign/",StringComparison.Ordinal))throw new InvalidDataException("The update package has an unexpected layout.");
                string rel=name.Substring(10);
                if(rel.Length==0 || rel.EndsWith("/",StringComparison.Ordinal))continue;
                string[] parts=rel.Split('/');
                if(parts.Any(x=>x.Length==0 || x=="." || x==".." || x.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || x.EndsWith(OldSuffix,StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("The update package has an unsafe file name.");
                if(parts[0].Equals("settings",StringComparison.OrdinalIgnoreCase))continue;
                total+=entry.Length;
                if(total>3*PackageLimit)throw new InvalidDataException("The update package is too large.");
                string target=Path.GetFullPath(Path.Combine(root,Path.Combine(parts)));
                if(!target.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The update package has an unsafe file name.");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                entry.ExtractToFile(target,true);
            }
        }
        return root;
    }
    static void CheckPackage(string staged,Version expected){
        foreach(string need in new[]{"DockAlign.exe",@"layer\DockAlign.dll",@"layer\DockAlign.json",@"plugin\DockAlignPlugin.dll",@"plugin\plugin.cfg"})
            if(!File.Exists(Path.Combine(staged,need)))throw new InvalidDataException("The update package is missing "+need+".");
        var v=FileVersionInfo.GetVersionInfo(Path.Combine(staged,"DockAlign.exe"));
        if(new Version(v.FileMajorPart,v.FileMinorPart,v.FileBuildPart)!=expected)
            throw new InvalidDataException("The update package holds version "+v.FileMajorPart+"."+v.FileMinorPart+"."+v.FileBuildPart+", not "+expected+".");
    }
    static string[] PackageFiles(string staged){
        string root=staged.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        return Directory.GetFiles(staged,"*",SearchOption.AllDirectories).Select(x=>x.Substring(root.Length)).ToArray();
    }
    // Replaces the program files in home with those in staged. The files being replaced are copied to
    // backup first. If any file cannot be replaced, everything is put back as it was.
    static void ApplyUpdate(string staged,string home,string backup){
        string[] files=PackageFiles(staged);
        if(files.Any(x=>x.StartsWith("settings"+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The update package would change your settings folder.");
        string probe=Path.Combine(home,"update-"+Guid.NewGuid().ToString("N")+".tmp");
        try{File.WriteAllText(probe,"");File.Delete(probe);}
        catch(Exception e){throw new IOException("DockAlign cannot write to its own folder, so it cannot update itself. "+e.Message);}
        try{
            foreach(string rel in files){
                string from=Path.Combine(home,rel);
                if(!File.Exists(from))continue;
                string to=Path.Combine(backup,rel);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(from,to,true);
            }
        }catch(Exception e){throw new IOException("The update could not back up the current files, so nothing was changed. "+e.Message);}
        var moved=new List<string>();
        var written=new List<string>();
        string current="";
        try{
            foreach(string rel in files){
                current=rel;
                string target=Path.Combine(home,rel),old=target+OldSuffix;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if(File.Exists(target)){
                    if(File.Exists(old)){File.SetAttributes(old,FileAttributes.Normal);File.Delete(old);}
                    File.Move(target,old);
                    moved.Add(rel);
                }
                written.Add(rel);
                File.Copy(Path.Combine(staged,rel),target,false);
            }
        }catch(Exception e){
            foreach(string rel in written)try{File.Delete(Path.Combine(home,rel));}catch{}
            foreach(string rel in moved)try{File.Move(Path.Combine(home,rel)+OldSuffix,Path.Combine(home,rel));}catch{}
            throw new IOException("The update could not replace "+current+", so nothing was changed. "+e.Message);
        }
    }
    // Old files left by ApplyUpdate. The ones the previous copy still had open could not be deleted then.
    static void CleanOldFiles(string home){
        try{
            foreach(string file in Directory.GetFiles(home,"*"+OldSuffix,SearchOption.AllDirectories))
                try{File.SetAttributes(file,FileAttributes.Normal);File.Delete(file);}catch{}
        }catch{}
    }
    static void PruneBackups(string folder,int keep){
        try{
            foreach(string old in Directory.GetDirectories(folder).OrderByDescending(Directory.GetCreationTimeUtc).Skip(keep))
                try{Directory.Delete(old,true);}catch{}
        }catch{}
    }
    // GitHub release notes are Markdown. Show them as plain text, without the manual install steps.
    static string NotesText(string body){
        string text=(body??"").Replace("\r\n","\n").Replace('\r','\n');
        text=Regex.Replace(text,@"(?ms)^\#{1,6}[ \t]*Install or update\b.*?(?=^\#{1,6}[ \t]|\z)","");
        text=Regex.Replace(text,@"(?m)^SHA-256 of the ZIP.*$","");
        text=Regex.Replace(text,@"!?\[([^\]]*)\]\([^)]*\)","$1");
        text=Regex.Replace(text,@"(?m)^\#{1,6}[ \t]*","");
        text=Regex.Replace(text,@"(?m)^([ \t]*)[-*][ \t]+","$1•  ");
        text=text.Replace("**","").Replace("`","");
        text=Regex.Replace(text,@"\n{3,}","\n\n").Trim();
        return text.Replace("\n","\r\n");
    }
    static void WriteOrRemove(string file,string text){
        if(text==null){if(File.Exists(file))File.Delete(file);}
        else if(!File.Exists(file) || File.ReadAllText(file)!=text)Write(file,text);
    }
    // Same as Install or refresh for every VPX folder whose plugin points at this copy and is enabled.
    // The new copy runs this, so the profile changes are the new version's. The selected player is kept.
    static List<string> RefreshPlugins(){
        var results=new List<string>();
        string root=Root,launch=File.Exists(LaunchFile)?File.ReadAllText(LaunchFile):null,auto=File.Exists(AutoFile)?File.ReadAllText(AutoFile):null;
        bool changed=false;
        foreach(string folder in KnownPlayers()){
            try{
                if(!Directory.Exists(folder) || !LinkedTo(folder))continue;
                changed=true;
                InstallNormal(true,folder);
                results.Add("Plugin refreshed in "+folder);
            }catch(Exception e){
                results.Add("Plugin NOT refreshed in "+folder+". "+e.Message+" Use Automatic alignment → Install or refresh.");
            }
        }
        if(changed){
            try{WriteOrRemove(LaunchFile,launch);WriteOrRemove(AutoFile,auto);}catch{}
            Root=root;
            if(PlayerChanged!=null)PlayerChanged();
        }
        return results;
    }
    // First start of the new copy after Update now: refresh the plugins, then show what changed.
    void FinishUpdate(){
        string[] lines=File.ReadAllText(UpdateNotesFile).Replace("\r\n","\n").Split(new[]{'\n'},3);
        File.Delete(UpdateNotesFile);
        if(lines.Length<2 || lines[0]!=AppVersion.ToString())return;
        var results=RefreshPlugins();
        if(results.Count==0)results.Add("Automatic alignment is not installed from this copy, so no VPX plugin needed a refresh.");
        ShowNotes(lines[1],lines.Length>2?lines[2]:"",results);
    }
    void ShowNotes(string tag,string notes,List<string> results){
        using(var f=new Form{Text=Brand+"   /   Updated to "+AppVersion,Font=Font,ClientSize=new Size(760,600),
            AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),StartPosition=FormStartPosition.CenterParent,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var done=new Label{Name="UpdateResult",Left=20,Top=16,Width=720,Height=24+22*results.Count,
                Text="DockAlign "+AppVersion+" is installed. Your settings were kept.\r\n"+String.Join("\r\n",results)};
            string text=NotesText(notes);
            var body=new TextBox{Name="UpdateNotes",Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,WordWrap=true,TabStop=false,
                Left=20,Top=done.Bottom+10,Width=720,Height=600-done.Bottom-10-70,
                Text=text.Length>0?text:"This release has no notes on GitHub."};
            var page=new Button{Text="Open release page",Left=20,Top=546,Width=180,Height=38};
            var close=new Button{Text="Close",Left=625,Top=546,Width=115,Height=38,DialogResult=DialogResult.OK};
            page.Click+=(s,e)=>Try(()=>Process.Start(new ProcessStartInfo(Releases+"/tag/"+tag){UseShellExecute=true}));
            f.Controls.AddRange(new Control[]{done,body,page,close});
            f.AcceptButton=f.CancelButton=close;
            Style(f,close);
            body.Select(0,0);
            f.ShowDialog(this);
        }
    }
    // 1 update now, 2 open the release page, 0 neither.
    int AskUpdate(ReleaseInfo release){
        using(var f=new Form{Text="DockAlign update available",Font=Font,ClientSize=new Size(560,214),
            AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),StartPosition=FormStartPosition.CenterParent,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var text=new Label{Left=20,Top=16,Width=520,Height=130,Text="Installed  "+AppVersion+"\r\nLatest GitHub release  "+release.Number+"\r\n\r\n"+
                "Update now downloads the release from GitHub, checks it, replaces the program files and restarts DockAlign. "+
                "Your settings folder is kept. Close VPX and save any edits in this window first."};
            var now=new Button{Name="UpdateNow",Text="Update now",Left=20,Top=160,Width=150,Height=38,DialogResult=DialogResult.Yes};
            var page=new Button{Name="UpdatePage",Text="Open release page",Left=183,Top=160,Width=180,Height=38,DialogResult=DialogResult.No};
            var cancel=new Button{Text="Cancel",Left=425,Top=160,Width=115,Height=38,DialogResult=DialogResult.Cancel};
            f.Controls.AddRange(new Control[]{text,now,page,cancel});
            f.AcceptButton=now;f.CancelButton=cancel;
            Style(f,now);
            var answer=f.ShowDialog(this);
            return answer==DialogResult.Yes?1:answer==DialogResult.No?2:0;
        }
    }
    async Task UpdateNow(ReleaseInfo release,Button button){
        string work=Path.Combine(Path.GetTempPath(),"DockAlign-update-"+Guid.NewGuid().ToString("N"));
        try{
            try{RequireClosed();}catch(Exception){throw new IOException("Close VPX before updating DockAlign.");}
            ReleaseAsset asset=UpdatePackage(release);
            button.Text="Downloading...";
            string zip=await Task.Run(()=>DownloadPackage(asset,work,percent=>{
                try{BeginInvoke((MethodInvoker)(()=>{if(!button.IsDisposed)button.Text="Downloading "+percent+"%";}));}catch(InvalidOperationException){}
            }));
            if(IsDisposed || Disposing)return;
            button.Text="Installing...";
            string staged=await Task.Run(()=>{string s=ExtractPackage(zip,work);CheckPackage(s,release.Number);return s;});
            if(IsDisposed || Disposing)return;
            try{RequireClosed();}catch(Exception){throw new IOException("Close VPX before updating DockAlign.");}
            string backups=Path.Combine(Data,"update-backups");
            string backup=Path.Combine(backups,AppVersion+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",System.Globalization.CultureInfo.InvariantCulture));
            await Task.Run(()=>ApplyUpdate(staged,Home,backup));
            PruneBackups(backups,3);
            Write(UpdateNotesFile,release.Number+"\n"+release.Tag+"\n"+(release.Notes??""));
            Process.Start(new ProcessStartInfo(Path.Combine(Home,"DockAlign.exe"),"--updated"){UseShellExecute=false,WorkingDirectory=Home});
            Close();
        }finally{
            try{if(Directory.Exists(work))Directory.Delete(work,true);}catch{}
        }
    }
    void AddUpdateButton(Panel banner) {
        var button=new Button { Text="Check for updates", Bounds=new Rectangle(405,23,162,38) };
        banner.Controls.Add(button);
        button.Click+=async (s,e)=>{
            button.Enabled=false;button.Text="Checking...";
            try {
                ReleaseInfo release=await Task.Run(()=>LatestRelease());
                if(IsDisposed || Disposing)return;
                int cmp=release.Number.CompareTo(AppVersion);
                string message="Installed  "+AppVersion+"\r\nLatest GitHub release  "+release.Number+"\r\n\r\n";
                if(cmp>0) {
                    int choice=AskUpdate(release);
                    if(choice==2)Try(()=>Process.Start(new ProcessStartInfo(Releases+"/tag/"+release.Tag){UseShellExecute=true}));
                    if(choice==1){
                        try{await UpdateNow(release,button);}
                        catch(Exception error){
                            if(!IsDisposed && !Disposing && MessageBox.Show(this,"DockAlign was not updated. "+error.Message+
                                "\r\n\r\nOpen the release page to update by hand?","DockAlign updates",MessageBoxButtons.YesNo,
                                MessageBoxIcon.Warning)==DialogResult.Yes)
                                Try(()=>Process.Start(new ProcessStartInfo(Releases+"/tag/"+release.Tag){UseShellExecute=true}));
                        }
                    }
                } else MessageBox.Show(this,message+(cmp==0?"You have the latest release.":"Your installed version is newer than the published release."),
                    "DockAlign updates",MessageBoxButtons.OK,MessageBoxIcon.Information);
            } catch(Exception error) {
                if(!IsDisposed && !Disposing && MessageBox.Show(this,"Could not check GitHub. "+error.Message+
                    "\r\n\r\nOpen the releases page in your browser?", "DockAlign updates",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning)==DialogResult.Yes)
                    Try(()=>Process.Start(new ProcessStartInfo(Releases){UseShellExecute=true}));
            } finally {
                if(!button.IsDisposed){button.Enabled=true;button.Text="Check for updates";}
            }
        };
    }
}

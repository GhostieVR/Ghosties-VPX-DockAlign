using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyVersion("1.13.0.0")]
[assembly: AssemblyFileVersion("1.13.0.0")]
sealed partial class DockAlign {
    const string Repository = "GhostieVR/Ghosties-VPX-DockAlign";
    const string Releases = "https://github.com/"+Repository+"/releases";
    static readonly Version AppVersion = new Version(typeof(DockAlign).Assembly.GetName().Version.ToString(3));

    [DataContract]
    sealed class ReleaseInfo {
        [DataMember(Name="tag_name",IsRequired=true)] public string Tag {get;set;}
        [DataMember(Name="draft",IsRequired=true)] public bool Draft {get;set;}
        [DataMember(Name="prerelease",IsRequired=true)] public bool Preview {get;set;}
        public Version Number;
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
                    if(MessageBox.Show(this,message+"Open the release page to read the changes and download the update?",
                        "DockAlign update available",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)
                        Try(()=>Process.Start(new ProcessStartInfo(Releases+"/tag/"+release.Tag){UseShellExecute=true}));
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

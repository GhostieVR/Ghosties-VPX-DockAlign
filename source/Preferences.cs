using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

using System.Windows.Forms;
using System.Drawing;

sealed partial class DockAlign {
    // Keep the last upstream snapshot separate from the live, VPX-editable private INI.
    // Never infer ownership from timestamps. A missing baseline means a legacy profile.
    const char Sep = '\u001f';
    static readonly string Mark = Bytes.GetString(Encoding.UTF8.GetPreamble());
    static string Body(string s) { return s.StartsWith(Mark,StringComparison.Ordinal) ? s.Substring(Mark.Length) : s; }
    static string Raw(string path) { return Bytes.GetString(File.ReadAllBytes(path)); }
    static bool Managed(string section,string key) {
        string s=section.ToLowerInvariant(), k=key.ToLowerInvariant();
        return s=="input" || s=="plugin.dockalign" || s=="recentdir" || s=="version" ||
            s=="editor" || s=="cvedit" || s.StartsWith("defaultprops\\") ||
            (s=="player" && k=="lockbarwidth") ||
            (s=="playervr" && (k=="roomyaw" || k=="roomoffsetx" || k=="roomoffsety" || k=="roomoffsetz" ||
                k=="tablex" || k=="tabley" || k=="tablez" || k=="orientation" ||
                k=="scaletofixedwidth" || k=="scaleabsolute" || k=="scalerelative" || k=="asktoturnon" || k=="controllerlockbarscale" || k=="controllercabyoffset"));
    }
    static Dictionary<string,string> PreferenceValues(string text,bool syncInputs=false) {
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string section="";
        foreach(string raw in Body(text).Split('\n')) {
            string line=raw.Trim();
            if(line.StartsWith("[")) { int end=line.IndexOf(']'); section=end>1?line.Substring(1,end-1).Trim():""; continue; }
            int eq=line.IndexOf('=');
            if(section=="" || eq<=0 || line.StartsWith(";") || line.StartsWith("#"))continue;
            string key=line.Substring(0,eq).Trim(), value=line.Substring(eq+1).Trim();
            bool input=syncInputs && section.Equals("Input",StringComparison.OrdinalIgnoreCase) &&
                InputName.IsMatch(key) && !key.Equals("Mapping.VRControllerCalibration",StringComparison.OrdinalIgnoreCase);
            if(input || !Managed(section,key))result[section+Sep+key]=value;
        }
        return result;
    }
    static string Val(Dictionary<string,string> map,string key) {
        string value; return map.TryGetValue(key,out value)?value:"";
    }
    sealed class Difference {
        public string Key, Local, Source;
    }
    static void Review(string name,List<Difference> rows) {
        using(var dialog=new Form { Text="Review VPX settings — "+name, ClientSize=new Size(850,440),
            MinimumSize=new Size(640,360), StartPosition=FormStartPosition.CenterScreen, AutoScaleMode=AutoScaleMode.Dpi }) {
            var hint=new Label { Dock=DockStyle.Top, Height=64, Padding=new Padding(12),
                Text="Check the settings you want to take from normal VPX. Unchecked rows keep your DockAlign values.\r\nYour normal VPX files stay unchanged. An empty value inherits the parent or default." };
            var list=new ListView { Dock=DockStyle.Fill, View=View.Details, CheckBoxes=true, FullRowSelect=true, ShowItemToolTips=true };
            list.Columns.Add("Use VPX for this setting",310); list.Columns.Add("DockAlign",245); list.Columns.Add("Normal VPX",245);
            foreach(var r in rows) {
                string key=r.Key.Replace(Sep,'.');
                var item=new ListViewItem(new[]{key,r.Local,r.Source});
                item.ToolTipText=key+"\r\nDockAlign  "+r.Local+"\r\nNormal VPX  "+r.Source;
                list.Items.Add(item);
            }
            var bar=new FlowLayoutPanel { Dock=DockStyle.Bottom, Height=46, Padding=new Padding(6), FlowDirection=FlowDirection.RightToLeft };
            var ok=new Button { Text="Continue", AutoSize=true, DialogResult=DialogResult.OK };
            var cancel=new Button { Text="Cancel", AutoSize=true, DialogResult=DialogResult.Cancel };
            var all=new Button { Text="Select all", AutoSize=true };
            var none=new Button { Text="Clear all", AutoSize=true };
            all.Click+=(s,e)=>{foreach(ListViewItem i in list.Items)i.Checked=true;};
            none.Click+=(s,e)=>{foreach(ListViewItem i in list.Items)i.Checked=false;};
            bar.Controls.AddRange(new Control[]{ok,cancel,none,all});
            dialog.Controls.Add(list);dialog.Controls.Add(hint);dialog.Controls.Add(bar);
            dialog.AcceptButton=ok;dialog.CancelButton=cancel;
            if(dialog.ShowDialog()!=DialogResult.OK)throw new OperationCanceledException();
            for(int i=rows.Count-1;i>=0;i--)if(!list.Items[i].Checked)rows.RemoveAt(i);
        }
    }
    static string MergePreferences(string name,string previous,string local,string source,Action<string,List<Difference>> choose,bool syncInputs=false) {
        var old=PreferenceValues(previous??"",syncInputs);
        var mine=PreferenceValues(local,syncInputs);
        var incoming=PreferenceValues(source,syncInputs);
        var apply=new List<Difference>();
        var ask=new List<Difference>();
        foreach(string key in incoming.Keys.Union(old.Keys,StringComparer.OrdinalIgnoreCase).Union(mine.Keys,StringComparer.OrdinalIgnoreCase)) {
            string a=Val(old,key), b=Val(mine,key), c=Val(incoming,key);
            // A legacy private plugin override can mask an inherited normal value.
            bool legacyPlugin = previous==null && key.StartsWith("Plugin.",StringComparison.OrdinalIgnoreCase)
                && b!="" && c=="";
            if(b==c || (a==c && !legacyPlugin))continue;
            var row=new Difference {Key=key,Local=b,Source=c};
            if(b==a && !(previous==null && mine.ContainsKey(key)))apply.Add(row);
            else ask.Add(row);
        }
        if(ask.Count>0){ choose(name,ask); apply.AddRange(ask); }
        string text=Body(local);
        foreach(var row in apply) {
            var parts=row.Key.Split(Sep);
            // VPX treats an empty value as inherited. Clear removed upstream keys too.
            text=Put(text,parts[0],parts[1],row.Source);
        }
        return (local.StartsWith(Mark,StringComparison.Ordinal)?Mark:"")+text;
    }
    sealed class LaunchProfile {
        readonly string path,baseline,original,source,next,sourcePath,old;
        public LaunchProfile(string file,string upstream,string width,bool global) {
            sourcePath=upstream;path=file;baseline=file+".upstream";
            original=File.Exists(file)?Raw(file):null;
            source=upstream==null?null:Raw(upstream);
            old=File.Exists(baseline)?Raw(baseline):null;
            string text=original??source??"";
            if(original!=null && source!=null)
                text=MergePreferences(global?"Global settings":Path.GetFileName(upstream),old,original,source,
                    Review,global && Is109(Root) && OwnsNormal());
            next=Prepare(text,width,global);
        }
        public void Check() {
            if((File.Exists(path)?Raw(path):null)!=original || (File.Exists(baseline)?Raw(baseline):null)!=old ||
                (sourcePath!=null && (!File.Exists(sourcePath) || Raw(sourcePath)!=source)))throw new IOException("Settings changed during review. Close VPX and try again.");
        }
        public void Save() {
            if(original!=null && (old==null || (next!=original && source!=null && old!=source))) {
                string folder=Path.Combine(Path.GetDirectoryName(path),"profile-backups");
                Directory.CreateDirectory(folder);
                string backup=Path.Combine(folder,Path.GetFileName(path)+"."+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff",Inv)+"-"+Guid.NewGuid().ToString("N"));
                File.Copy(path,backup);
                if(File.Exists(baseline))File.Copy(baseline,backup+".upstream");
            }
            if(next!=original)Write(path,next,Bytes);
            // Missing source files may be temporarily unavailable. Keep the last known snapshot.
            if(source!=null && old!=source)Write(baseline,source,Bytes);
            else if(source==null && old==null)Write(baseline,"",Bytes);
        }
    }
}

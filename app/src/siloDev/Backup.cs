using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // One readable file with settings, server addresses and saved moments. Sign-ins,
    // downloads and anything tied to this PC stay out.
    internal sealed partial class Furrow {
        sealed class BackupFile {
            public string furrow {get;set;}
            public int version {get;set;}
            public DesktopPreferences settings {get;set;}
            public string[] appearance {get;set;}
            public string[] cinema {get;set;}
            public string server {get;set;}
            public string moments {get;set;}
        }
        async Task<string> CreateBackup(){
            // Copy, so removing the parts tied to this PC does not change the live settings.
            var settings=json.Deserialize<DesktopPreferences>(json.Serialize(desktopPrefs));
            settings.page=null;settings.window=null;settings.downloadFolder=null;settings.screen=null;
            settings.x=settings.y=settings.width=settings.height=0;
            string moments=null;
            if(WebAvailable && web.CoreWebView2!=null && homeServer==null && await SafeScope()!="")
                moments=json.Deserialize<string>(await web.ExecuteScriptAsync("window.frMoments?.backup()||''"));
            return json.Serialize(new BackupFile{furrow="backup",version=1,settings=settings,cinema=Routine(),
                appearance=OptionRows(),
                server=Home==null?null:Home.AbsoluteUri,moments=string.IsNullOrEmpty(moments)?null:moments});
        }
        // Returns what to tell the person. Nothing changes unless the whole file is readable.
        async Task<string> RestoreBackup(string text){
            BackupFile backup=null;
            try{backup=json.Deserialize<BackupFile>(text);}catch(ArgumentException){}catch(InvalidOperationException){}
            if(backup==null || backup.furrow!="backup" || backup.settings==null)throw new InvalidDataException("Choose a Furrow backup file.");
            if(backup.version!=1)throw new InvalidDataException("This backup needs a newer version of Furrow.");
            var next=backup.settings;
            Sanitise(next);
            // Keep what belongs to this PC.
            next.page=desktopPrefs.page;next.window=desktopPrefs.window;next.downloadFolder=desktopPrefs.downloadFolder;next.screen=desktopPrefs.screen;
            next.x=desktopPrefs.x;next.y=desktopPrefs.y;next.width=desktopPrefs.width;next.height=desktopPrefs.height;
            var servers=(next.servers??new List<string>()).Concat(desktopPrefs.servers??new List<string>());
            next.servers=servers.Distinct().Take(20).ToList();
            desktopPrefs=next;SaveDesktopPreferences();
            if(backup.appearance!=null && backup.appearance.Length<20){
                File.WriteAllLines(OptionsFile,backup.appearance);
                zoom=100;reduceMotion=highlight=false;themed=true;ReadOptions();
            }
            if(backup.cinema!=null && backup.cinema.Length==3 && backup.cinema.All(x=>x!=null) && (backup.cinema[2]=="" || LocalLamp(backup.cinema[2])))
                File.WriteAllLines(RoutineFile,backup.cinema);
            ForgetRoutes();ConfigureTray();if(!ApplyMediaKeys())desktopPrefs.globalKeys=false;
            UpdateKeyHints();SelectTheme();ApplyOptions(false);
            var result="Settings and server addresses restored.";
            if(!string.IsNullOrEmpty(backup.moments)){
                bool ready=WebAvailable && web.CoreWebView2!=null && homeServer==null && await SafeScope()!="";
                var done=ready?await web.ExecuteScriptAsync("(()=>{try{return frMoments.merge("+json.Serialize(backup.moments)+")?1:0}catch{return -1}})()"):"-1";
                result+=done=="1"?" Moments were added to the open profile.":done=="0"?" The open profile already has its moments.":" Open your Silo profile and restore again to add moments.";
            }
            if(server==null && backup.server!=null && ParseServer(backup.server)!=null)address.Text=backup.server;
            return result;
        }
        async void SaveBackup(){
            try{
                var text=await CreateBackup();
                if(IsDisposed)return;
                using(var picker=new SaveFileDialog{Title="Save a Furrow backup",Filter="Furrow backup|*.furrow.json",FileName="Furrow "+DateTime.Now.ToString("yyyy-MM-dd")+".furrow.json",OverwritePrompt=true}){
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    File.WriteAllText(picker.FileName,text,new UTF8Encoding(false));
                }
                DesktopPrompt(this,"Backup saved. It holds your settings, server addresses and the open profile's moments. Sign-ins and downloads are not included.",AppName);
            }catch(Exception e){DesktopPrompt(this,"Could not save the backup. "+e.Message,AppName);}
        }
        async void OpenBackup(){
            try{
                string text;
                using(var picker=new OpenFileDialog{Title="Restore a Furrow backup",Filter="Furrow backup|*.furrow.json;*.json"}){
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    if(new FileInfo(picker.FileName).Length>50*1024*1024)throw new InvalidDataException("This file is too large.");
                    text=File.ReadAllText(picker.FileName);
                }
                if(DesktopPrompt(this,"Replace the settings on this PC with this backup? Your saved servers and moments are kept and combined with it.",AppName,true)!=DialogResult.Yes)return;
                var result=await RestoreBackup(text);
                if(!IsDisposed)DesktopPrompt(this,result,AppName);
            }catch(Exception e){DesktopPrompt(this,"Could not restore the backup. "+e.Message,AppName);}
        }

        // Every address Furrow knows, so a report can name them without revealing them.
        internal static string HideAddresses(string text,IEnumerable<string> addresses){
            int number=0;
            // Longest first: one host name can be part of another.
            var names=addresses.Where(x=>!string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(x=>new {host=x,name="<address "+(++number)+">"}).OrderByDescending(x=>x.host.Length).ToList();
            foreach(var x in names)text=System.Text.RegularExpressions.Regex.Replace(text,System.Text.RegularExpressions.Regex.Escape(x.host),x.name,System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return text;
        }
        List<string> KnownHosts(){
            var list=new List<Uri>();
            if(Home!=null)list.Add(Home);
            if(server!=null)list.Add(server);
            foreach(var entry in (desktopPrefs.routes??new List<string>()).Concat(desktopPrefs.servers??new List<string>())){
                var uri=ParseServer(entry);if(uri!=null)list.Add(uri);
            }
            return list.SelectMany(x=>new[]{x.Host,x.IdnHost}).Concat(OmegaHosts).ToList();
        }
        string RouteReport(){
            var text=new StringBuilder();
            text.AppendLine("Fastest address: "+(desktopPrefs.fastRoute?"on":"off"));
            if(!desktopPrefs.fastRoute || Home==null)return text.ToString();
            text.AppendLine("  Playing away from the usual address: "+(homeServer!=null?"yes, "+server.Host:"no"));
            text.AppendLine("  Last measured: "+(measuredRoutes==DateTime.MinValue?"not yet":measuredRoutes.ToLocalTime().ToString("HH:mm")));
            text.AppendLine("  Chosen for the next title: "+(bestRoute==null?"usual address":bestRoute.Host));
            foreach(var uri in new[]{Home}.Concat(RouteAddresses())){
                RouteSpeed speed;
                routeSpeeds.TryGetValue(uri.AbsoluteUri,out speed);
                text.AppendLine("  "+uri.Host+": "+RouteStatus(uri)+(speed!=null && speed.error==null?" · "+speed.ms+" ms · enough at "+speed.target/1000+" Mbps":"")+
                    (RouteRule(uri)==null?"":" · rule "+RouteRule(uri))+" · recent "+RouteHistory(uri));
            }
            return text.ToString();
        }
        string DownloadReport(){
            var text=new StringBuilder();
            try{
                if(Directory.Exists(DownloadRoot))foreach(var folder in Directory.GetDirectories(DownloadRoot).Take(10)){
                    var rows=RecordsIn(folder).ToList();
                    if(rows.Count==0)continue;
                    text.AppendLine("  Profile shelf: "+rows.Count(x=>x.ready)+" saved, "+rows.Count(x=>!x.ready)+" unfinished, "+rows.Count(x=>x.updated!=null)+" waiting to sync, "+
                        rows.Count(x=>x.subtitles!=null && x.subtitles.Count>0)+" with subtitles, "+rows.Count(x=>x.markers!=null && x.markers.Length>0)+" with skip points, "+
                        rows.Count(x=>x.extras>0 && x.extras<ExtrasDone)+" with missing extras");
                }
            }catch(Exception e){text.AppendLine("  Could not read downloads: "+e.Message);}
            return "Downloads\r\n"+(text.Length==0?"  none\r\n":text.ToString());
        }
    }
}

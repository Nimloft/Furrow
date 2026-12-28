using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // Tell someone about new episodes of chosen shows, and optionally queue them.
    internal sealed partial class Furrow {
        sealed class ShowAlert {
            public string series {get;set;}
            public string title {get;set;}
            public string item {get;set;}
            public bool download {get;set;}
            public List<string> known {get;set;}
        }
        DateTime episodeCheck=DateTime.UtcNow.AddMinutes(1);
        bool checkingEpisodes;
        string alertItem;
        static string AlertsPath(string folder){return Path.Combine(folder,"alerts.settings");}
        List<ShowAlert> ReadAlerts(string folder){
            var path=AlertsPath(folder);
            if(!File.Exists(path))return new List<ShowAlert>();
            var list=json.Deserialize<List<ShowAlert>>(File.ReadAllText(path));
            if(list==null || list.Any(x=>x==null || x.series==null || x.item==null || x.known==null))throw new InvalidDataException("Cannot read episode alerts.");
            return list;
        }
        void EditAlerts(string folder,Action<List<ShowAlert>> change){
            var list=ReadAlerts(folder);change(list);SaveJson(AlertsPath(folder),list);
        }
        async Task AlertForShow(string item){
            var scope=ownerKey;var folder=shelf;
            var plan=await Ask(scope,"newest",new {item});
            if(scope=="" || scope!=ownerKey || folder!=shelf || IsDisposed)return;
            if(ReadAlerts(folder).Any(x=>x.series==plan.series)){Answer("Alerts are already on for "+plan.title+".");return;}
            EditAlerts(folder,list=>list.Add(new ShowAlert{series=plan.series,title=plan.title,item=item,known=plan.episodes.ToList()}));
            if(!desktopPrefs.alerts){desktopPrefs.alerts=true;SaveDesktopPreferences();ConfigureTray();}
            Answer("Furrow will tell you about new episodes of "+plan.title+" while it is open.");
        }
        void AlertButtons(){
            List<ShowAlert> list;
            try{list=ReadAlerts(shelf);}catch(Exception){Notice("Cannot read episode alerts.");return;}
            var folder=shelf;
            foreach(var show in list){
                var id=show.series;
                var bar=new FlowLayoutPanel{AutoSize=true};
                bar.Controls.Add(ShelfButton("Stop alerts   ·   "+show.title,()=>{EditAlerts(folder,x=>x.RemoveAll(s=>s.series==id));RenderLibrary();}));
                bar.Controls.Add(ShelfButton("Download new episodes   ·   "+(show.download?"On":"Off"),()=>{
                    EditAlerts(folder,x=>{foreach(var s in x.Where(s=>s.series==id))s.download=!s.download;});RenderLibrary();
                }));
                library.Controls.Add(bar);
            }
        }
        async void CheckEpisodes(){
            if(checkingEpisodes || DateTime.UtcNow<episodeCheck || relocating || homeServer!=null || watchPage!=null || localView!=null ||
                !WebAvailable || web.CoreWebView2==null)return;
            checkingEpisodes=true;
            try{
                var scope=await SafeScope();
                if(IsDisposed || scope=="")return;
                episodeCheck=DateTime.UtcNow.AddHours(1);
                var folder=Path.Combine(DownloadRoot,Hash(scope));
                foreach(var show in ReadAlerts(folder)){
                    try{await CheckShow(scope,folder,show);}
                    catch(Exception e){Log("Episode check: "+e.Message);}
                    if(IsDisposed || scope!=await SafeScope())return;
                }
            }catch(Exception e){if(!IsDisposed)Log("Episode alerts: "+e.Message);}
            finally{checkingEpisodes=false;}
        }
        async Task CheckShow(string scope,string folder,ShowAlert show){
            var plan=await Ask(scope,"newest",new {show.item});
            if(IsDisposed || relocating || plan.series!=show.series)return;
            var fresh=Enumerable.Range(0,plan.episodes.Length).Where(i=>!show.known.Contains(plan.episodes[i])).ToList();
            if(fresh.Count==0)return;
            // It can have been switched off while Silo answered.
            var current=ReadAlerts(folder).FirstOrDefault(x=>x.series==show.series);
            if(current==null)return;
            bool download=false;
            // Queue first. If that fails, the episodes stay new and the next check tries again.
            if(current.download){
                var path=Path.Combine(folder,"queue.settings");
                var queue=ReadQueue(path);
                var saved=RecordsIn(folder).Where(d=>d.ready && d.status!="unavailable" && File.Exists(Path.Combine(folder,Hash(d.id)+".mkv"))).Select(d=>d.item).ToList();
                foreach(int i in fresh)if(!saved.Contains(plan.episodes[i]) && !queue.files.Any(x=>x.item==plan.episodes[i])){
                    queue.files.Add(new PendingFile{item=plan.episodes[i],title=plan.labels[i],quality=Quality});download=true;
                }
                if(download)SaveJson(path,queue);
            }
            EditAlerts(folder,list=>{foreach(var x in list.Where(x=>x.series==show.series))x.known=x.known.Union(plan.episodes).ToList();});
            if(download && shelf==folder)RenderLibrary();
            Alert((fresh.Count==1?"New episode: "+plan.labels[fresh[0]]:fresh.Count+" new episodes of "+plan.title)+(download?". Added to the download queue.":""));
            alertItem=plan.episodes[fresh[0]];
        }
        void OpenAlert(){
            ReturnFromTray();
            var item=alertItem;alertItem=null;
            if(item==null || homeServer!=null || watchPage!=null || localView!=null || !WebAvailable || web.CoreWebView2==null || Home==null)return;
            CloseDownloads();
            web.CoreWebView2.Navigate(new Uri(Home,HomePrefix+"item/"+Uri.EscapeDataString(item).Replace("%3A",":")).AbsoluteUri);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    internal sealed partial class Furrow {
        sealed class PendingFile {
            public string item {get;set;}
            public string title {get;set;}
            public int failures {get;set;}
            public long retry {get;set;}
        }
        sealed class DownloadPlan {
            public List<PendingFile> files {get;set;}
            public bool paused {get;set;}
            public DownloadPlan(){files=new List<PendingFile>();}
        }
        bool queueChecking;
        string queuedItem;
        string QueuePath {get{return Path.Combine(shelf,"queue.settings");}}
        DownloadPlan ReadQueue(){
            if(!File.Exists(QueuePath))return new DownloadPlan();
            var plan=json.Deserialize<DownloadPlan>(File.ReadAllText(QueuePath));
            if(plan==null || plan.files==null || plan.files.Any(f=>f==null || string.IsNullOrEmpty(f.item)))
                throw new InvalidDataException("Cannot read download queue.");
            return plan;
        }
        void SaveQueue(DownloadPlan plan){SaveJson(QueuePath,plan);}
        static bool InWindow(int start,int end,int hour){
            return start==end || (start<end?hour>=start && hour<end:hour>=start || hour<end);
        }
        async Task PaceTransfer(long bytes,double seconds){
            var rate=desktopPrefs.limitKiB;
            if(rate<=0)return;
            var delay=bytes/(rate*1024.0)-seconds;
            while(delay>0 && !pausedTransfer && !IsDisposed && rate==desktopPrefs.limitKiB){
                int ms=Math.Max(1,(int)Math.Min(250,delay*1000));
                await Task.Delay(ms);delay-=ms/1000.0;
            }
            if(IsDisposed || pausedTransfer)throw new OperationCanceledException("Paused.");
        }
        async Task EnqueueTitles(string item,bool season){
            var scope=ownerKey;
            var detail=await Request(season?"season":"playbackTitle",new {item});
            var ids=season?detail.episodes:new[]{item};
            if(season && !ConfirmDownload("Add "+ids.Length+" episodes to the download queue?","Queue season"))return;
            if(scope=="" || scope!=await CurrentScope() || scope!=ownerKey)return;
            var plan=ReadQueue();
            var known=new HashSet<string>(plan.files.Select(x=>x.item));
            foreach(var d in Records())if(d.ready && File.Exists(MediaFile(d)))known.Add(d.item);
            int count=0;
            for(int i=0;i<ids.Length;i++){
                var id=ids[i];
                if(!known.Add(id))continue;
                string label=season && detail.labels!=null && detail.labels.Length>i?detail.labels[i]:detail.title;
                plan.files.Add(new PendingFile{item=id,title=label??id});count++;
            }
            SaveQueue(plan);
            Notice(count==0?"Already saved or queued.":count+" added to the download queue.");
        }
        void QueueControls(string item,int width){
            DownloadPlan plan;
            try{plan=ReadQueue();}catch(Exception){Notice("Cannot read download queue.");return;}
            if(!working && item!=null){
                var bar=new FlowLayoutPanel{AutoSize=true};
                bar.Controls.Add(ShelfButton("Add to queue",()=>Work(()=>EnqueueTitles(item,false))));
                if(Episode(item))bar.Controls.Add(ShelfButton("Queue season",()=>Work(()=>EnqueueTitles(item,true))));
                library.Controls.Add(bar);
            }
            if(plan.files.Count==0)return;
            if(!working){
                library.Controls.Add(ShelfButton(plan.paused?"Resume queue":"Pause queue",()=>Work(()=>{
                    plan.paused=!plan.paused;SaveQueue(plan);return Task.FromResult(true);
                })));
            }
            int position=0;
            foreach(var file in plan.files){
                var row=new FlowLayoutPanel{Width=width,AutoSize=true,BackColor=RGB(Palette.Panel)};
                int index=position++;
                string state=file.failures>=3?"Failed · retry manually":file.retry>DateTime.UtcNow.Ticks?"Retry pending":
                    plan.paused?"Paused":file.item==queuedItem?"Downloading":InWindow(desktopPrefs.startHour,desktopPrefs.endHour,DateTime.Now.Hour)?"Queued":"Scheduled for "+desktopPrefs.startHour.ToString("00")+":00";
                var label=(index+1)+". "+file.title;
                row.Tag=new {title=label,description=state,file.item};
                row.Controls.Add(new Label{Text=label+"   ·   "+state,AutoEllipsis=true,Width=Math.Max(240,width-335),Height=42,
                    TextAlign=System.Drawing.ContentAlignment.MiddleLeft,UseMnemonic=false});
                Action<Action> edit=change=>Work(()=>{
                    change();SaveQueue(plan);return Task.FromResult(true);
                });
                if(!working){
                    if(index>0)row.Controls.Add(ShelfButton("Move up",()=>edit(()=>{plan.files.RemoveAt(index);plan.files.Insert(index-1,file);})));
                    if(file.failures>0)row.Controls.Add(ShelfButton("Retry",()=>edit(()=>{file.failures=0;file.retry=0;})));
                    row.Controls.Add(ShelfButton("Unqueue",()=>edit(()=>plan.files.Remove(file))));
                }
                library.Controls.Add(row);
            }
        }
        async void RunDueQueue(){
            if(queueChecking || checkingSmart || working || localView!=null || !WebAvailable || web.CoreWebView2==null ||
                !InWindow(desktopPrefs.startHour,desktopPrefs.endHour,DateTime.Now.Hour))return;
            queueChecking=true;
            try{
                var scope=await CurrentScope();
                if(IsDisposed || scope=="" || working || localView!=null || !WebAvailable)return;
                var folder=Path.Combine(home,"Downloads",Hash(scope));
                if(!File.Exists(Path.Combine(folder,"queue.settings")) || (downloadPanel!=null && ownerKey!=scope))return;
                ownerKey=scope;shelf=folder;
                var plan=ReadQueue();
                if(plan.paused || plan.files.Count==0)return;
                var file=plan.files.FirstOrDefault(f=>f.failures<3 && f.retry<=DateTime.UtcNow.Ticks);
                if(file==null)return;
                bool guard=!ReadSmart().allowMetered;
                if(guard && restrictedNetwork()){Notice("Queue waiting for an unmetered connection.");return;}
                Work(()=>RunQueuedFile(plan,file,guard));
            }catch(Exception e){if(!IsDisposed)Log("Queue check: "+e.Message);}
            finally{queueChecking=false;}
        }
        async Task RunQueuedFile(DownloadPlan plan,PendingFile file,bool guard){
            queuedItem=file.item;
            bool restricted=false;
            var monitor=new Timer{Interval=1000};
            monitor.Tick+=delegate{
                if(!restrictedNetwork())return;
                monitor.Stop();restricted=true;PauseDownload();
            };
            if(guard)monitor.Start();
            try{
                await QueueMovie(file.item);
                plan.files.Remove(file);
            }catch(Exception){
                if(restricted){Notice("Queue waiting for an unmetered connection.");return;}
                if(cancelledTransfer!=null)plan.files.Remove(file);
                else if(pausedTransfer)plan.paused=true;
                else{
                    file.failures++;
                    file.retry=DateTime.UtcNow.AddSeconds(30*file.failures).Ticks;
                }
                throw;
            }finally{monitor.Dispose();queuedItem=null;SaveQueue(plan);}
        }
    }
}

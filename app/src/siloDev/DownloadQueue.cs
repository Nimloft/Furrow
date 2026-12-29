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
            public string file {get;set;}
            public string quality {get;set;}
            // Titles started together by hand. They ignore the schedule and metered setting.
            public string batch {get;set;}
            public int failures {get;set;}
            public long retry {get;set;}
        }
        sealed class DownloadPlan {
            public List<PendingFile> files {get;set;}
            public bool paused {get;set;}
            public DownloadPlan(){files=new List<PendingFile>();}
        }
        bool queueChecking;
        bool queueInterrupted;
        PendingFile queuedFile;
        bool Queued(PendingFile file){return queuedFile!=null && queuedFile.item==file.item && queuedFile.file==file.file;}
        string QueuePath {get{return Path.Combine(shelf,"queue.settings");}}
        DownloadPlan ReadQueue(){return ReadQueue(QueuePath);}
        DownloadPlan ReadQueue(string path){
            if(!File.Exists(path))return new DownloadPlan();
            var plan=json.Deserialize<DownloadPlan>(File.ReadAllText(path));
            if(plan==null || plan.files==null || plan.files.Any(f=>f==null || string.IsNullOrEmpty(f.item)))
                throw new InvalidDataException("Cannot read download queue.");
            return plan;
        }
        void SaveQueue(DownloadPlan plan){SaveJson(QueuePath,plan);}
        static bool InWindow(int start,int end,int hour){
            return start==end || (start<end?hour>=start && hour<end:hour>=start || hour<end);
        }
        // Where the current limit started. What came before it was allowed at the time.
        int paceRate;
        long paceFrom,pacedBytes;
        double paceStart,pacedSeconds;
        void StartPace(){paceRate=desktopPrefs.limitKiB;paceFrom=pacedBytes=0;paceStart=pacedSeconds=0;}
        async Task PaceTransfer(long bytes,double seconds){
            var rate=desktopPrefs.limitKiB;
            if(rate!=paceRate){paceRate=rate;paceFrom=pacedBytes;paceStart=pacedSeconds;}
            pacedBytes=bytes;pacedSeconds=seconds;
            if(rate<=0)return;
            var delay=(bytes-paceFrom)/(rate*1024.0)-(seconds-paceStart);
            while(delay>0 && !pausedTransfer && !IsDisposed && rate==desktopPrefs.limitKiB){
                int ms=Math.Max(1,(int)Math.Min(250,delay*1000));
                await Task.Delay(ms);delay-=ms/1000.0;
            }
            if(IsDisposed || pausedTransfer)throw new OperationCanceledException("Paused.");
        }
        void EditQueue(Action<DownloadPlan> change){
            var plan=ReadQueue();change(plan);SaveQueue(plan);
        }
        static PendingFile Entry(DownloadPlan plan,PendingFile file){
            return plan.files.FirstOrDefault(x=>x.item==file.item && x.file==file.file);
        }
        // now: put the titles first and start them whatever the schedule says.
        async Task<bool> EnqueueTitles(string item,bool season,DownloadVersion version=null,bool now=false){
            var scope=ownerKey;
            var detail=await Ask(scope,season?"season":"playbackTitle",new {item});
            var ids=season?detail.episodes:new[]{item};
            if(season && !(now?ConfirmDownload("Download "+ids.Length+" episodes in "+QualityName+"? Existing downloads will be kept.","Download season"):
                ConfirmDownload("Add "+ids.Length+" episodes to the download queue in "+QualityName+"?","Queue season")))return false;
            if(scope=="" || scope!=await CurrentScope() || scope!=ownerKey)return false;
            var file=version==null?null:version.file;
            var known=new HashSet<string>();
            if(version==null)foreach(var d in Records())if(d.ready && d.status!="unavailable" && File.Exists(MediaFile(d)))known.Add(d.item);
            var batch=now?Guid.NewGuid().ToString("N"):null;
            int count=0;
            EditQueue(plan=>{
                for(int i=0;i<ids.Length;i++){
                    var id=ids[i];
                    if(!known.Add(id))continue;
                    var queued=plan.files.FirstOrDefault(x=>x.item==id && x.file==file);
                    if(queued!=null && !now)continue;
                    string label=season && detail.labels!=null && detail.labels.Length>i?detail.labels[i]:
                        (string.IsNullOrEmpty(detail.series_title)?"":detail.series_title+" · S"+detail.season_number+" E"+detail.episode_number+" · ")+detail.title;
                    var entry=queued??new PendingFile{item=id,file=file,quality=season?Quality:null,title=(label??id)+(version==null?"":" · "+version.label)};
                    if(now){
                        plan.files.Remove(entry);
                        entry.batch=batch;entry.failures=0;entry.retry=0;
                        plan.files.Insert(count,entry);
                    }else plan.files.Add(entry);
                    count++;
                }
                if(now && count>0)plan.paused=false;
            });
            Answer(count==0?"Already saved or queued.":count+" added to the download queue.");
            return true;
        }
        void QueueControls(string item,int width){
            DownloadPlan plan;
            try{plan=ReadQueue();}catch(Exception){Notice("Cannot read download queue.");return;}
            bool editable=!working || (transfer!=null && travelProbe==null);
            Action<Action<DownloadPlan>> edit=change=>{
                try{EditQueue(change);}catch(Exception e){Answer("Could not change the queue. "+e.Message);}
                RenderLibrary();
            };
            if(editable && item!=null){
                var bar=new FlowLayoutPanel{AutoSize=true};
                bar.Controls.Add(ShelfButton("Add to queue",()=>Aside(()=>EnqueueTitles(item,false))));
                if(Episode(item))bar.Controls.Add(ShelfButton("Queue season",()=>Aside(()=>EnqueueTitles(item,true))));
                library.Controls.Add(bar);
            }
            if(plan.files.Count==0)return;
            if(!working){
                library.Controls.Add(ShelfButton(plan.paused?"Resume queue":"Pause queue",()=>edit(p=>p.paused=!plan.paused)));
            }
            int position=0;
            foreach(var file in plan.files){
                var row=new FlowLayoutPanel{Width=width,AutoSize=true,BackColor=RGB(Palette.Panel)};
                int index=position++;
                string state=file.failures>=3?"Failed · retry manually":file.retry>DateTime.UtcNow.Ticks?"Retry pending":
                    Queued(file)?"Downloading":plan.paused?"Paused":file.batch!=null?"Next":InWindow(desktopPrefs.startHour,desktopPrefs.endHour,DateTime.Now.Hour)?"Queued":"Scheduled for "+desktopPrefs.startHour.ToString("00")+":00";
                var label=(index+1)+". "+file.title;
                row.Tag=new {title=label,description=state,file.item};
                row.Controls.Add(new Label{Text=label+"   ·   "+state,AutoEllipsis=true,Width=Math.Max(240,width-335),Height=42,
                    TextAlign=System.Drawing.ContentAlignment.MiddleLeft,UseMnemonic=false});
                Action<Action<DownloadPlan,PendingFile>> change=run=>edit(p=>{var entry=Entry(p,file);if(entry!=null)run(p,entry);});
                if(editable && !Queued(file)){
                    if(index>0)row.Controls.Add(ShelfButton("Move up",()=>change((p,entry)=>{
                        int at=p.files.IndexOf(entry);
                        if(at>0){p.files.RemoveAt(at);p.files.Insert(at-1,entry);}
                    })));
                    if(file.failures>0)row.Controls.Add(ShelfButton("Retry",()=>change((p,entry)=>{entry.failures=0;entry.retry=0;})));
                    row.Controls.Add(ShelfButton("Unqueue",()=>change((p,entry)=>p.files.Remove(entry))));
                }
                library.Controls.Add(row);
            }
        }
        async void RunDueQueue(){
            if(queueChecking || checkingSmart || working || relocating || !WebAvailable || web.CoreWebView2==null)return;
            queueChecking=true;
            try{
                var scope=await CurrentScope();
                if(IsDisposed || scope=="" || working || !WebAvailable)return;
                var folder=Path.Combine(DownloadRoot,Hash(scope));
                // Watching a download keeps its own shelf. Never switch it to another profile.
                if(!File.Exists(Path.Combine(folder,"queue.settings")) || (downloadPanel!=null && ownerKey!=scope) ||
                    (localView!=null && shelf!=folder))return;
                ownerKey=scope;shelf=folder;
                var plan=ReadQueue();
                if(plan.paused || plan.files.Count==0)return;
                bool open=InWindow(desktopPrefs.startHour,desktopPrefs.endHour,DateTime.Now.Hour);
                bool guard=!ReadSmart().allowMetered,restricted=guard && restrictedNetwork();
                var due=plan.files.Where(f=>f.failures<3 && f.retry<=DateTime.UtcNow.Ticks && (f.batch!=null || open)).ToList();
                var file=due.FirstOrDefault(f=>f.batch!=null || !restricted);
                if(file==null){
                    if(due.Count>0)Notice("Queue waiting for an unmetered connection.");
                    return;
                }
                Work(()=>RunQueuedFile(file,guard && file.batch==null));
            }catch(Exception e){if(!IsDisposed)Log("Queue check: "+e.Message);}
            finally{queueChecking=false;}
        }
        async Task RunQueuedFile(PendingFile file,bool guard){
            queuedFile=file;queueInterrupted=false;
            bool restricted=false;
            Exception problem=null;
            var monitor=new Timer{Interval=1000};
            monitor.Tick+=delegate{
                if(!restrictedNetwork())return;
                monitor.Stop();restricted=true;PauseDownload();
            };
            if(guard)monitor.Start();
            try{await QueueMovie(file.item,null,file.file,file.quality);}
            catch(Exception e){problem=e;}
            finally{monitor.Dispose();queuedFile=null;}
            if(IsDisposed)return;
            // Leaving the page or profile is not a failed attempt.
            if(problem!=null && !pausedTransfer){
                try{queueInterrupted=ownerKey!=await CurrentScope();}catch(InvalidOperationException){queueInterrupted=true;}
            }
            // Titles may have been added or reordered during the transfer.
            EditQueue(plan=>{
                var entry=Entry(plan,file);
                if(problem==null){
                    plan.files.Remove(entry);
                    // Pause can arrive once the video is saved, while its subtitles are.
                    if(cancelledTransfer!=null)plan.files.RemoveAll(x=>file.batch!=null && x.batch==file.batch);
                    else if(pausedTransfer && !restricted)plan.paused=true;
                }
                else if(restricted || queueInterrupted)return;
                else if(cancelledTransfer!=null)plan.files.RemoveAll(x=>x==entry || (file.batch!=null && x.batch==file.batch));
                else if(pausedTransfer)plan.paused=true;
                else if(entry!=null){
                    entry.failures++;
                    entry.retry=DateTime.UtcNow.AddSeconds(30*entry.failures).Ticks;
                }
            });
            if(restricted){Notice("Queue waiting for an unmetered connection.");return;}
            if(problem!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(problem).Throw();
        }
    }
}

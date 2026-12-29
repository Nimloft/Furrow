using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Networking.Connectivity;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        sealed class Download
        {
            public string id {get;set;}
            public string item {get;set;}
            public string file {get;set;}
            public string title {get;set;}
            public string cover {get;set;}
            public string validator {get;set;}
            public string updated {get;set;}
            public double seconds {get;set;}
            public double duration {get;set;}
            public long size {get;set;}
            public int revision {get;set;}
            public string smart {get;set;}
            public string series {get;set;}
            public int? season {get;set;}
            public int? episode {get;set;}
            public bool createdHere {get;set;}
            public string version {get;set;}
            // Attempts to save subtitles and skip points, or ExtrasDone.
            public int extras {get;set;}
            public bool hdr {get;set;}
            public double subtitleDelay {get;set;}
            public Marker[] markers {get;set;}
            public List<SavedSubtitle> subtitles {get;set;}
            public bool ready {get;set;}
            public string status {get;set;}
        }
        sealed class Reply
        {
            public string error {get;set;}
            public string block {get;set;}
            public bool done {get;set;}
            public bool waiting {get;set;}
            public bool resume {get;set;}
            public string device {get;set;}
            public string cues {get;set;}
            public string cover {get;set;}
            public bool hdr {get;set;}
            public Marker[] markers {get;set;}
            public SavedSubtitle[] subtitles {get;set;}
            public string validator {get;set;}
            public long size {get;set;}
            public int revision {get;set;}
            public string series {get;set;}
            public string title {get;set;}
            public string series_title {get;set;}
            public int? season_number {get;set;}
            public int? episode_number {get;set;}
            public string[] watched {get;set;}
            public long[] sizes {get;set;}
            public string[] episodes {get;set;}
            public string[] labels {get;set;}
            public Download[] rows {get;set;}
            public DownloadVersion[] versions {get;set;}
        }
        sealed class DownloadVersion
        {
            public string file {get;set;}
            public string label {get;set;}
            public long size {get;set;}
        }
        Panel downloadPanel;
        FlowLayoutPanel library;
        Label transferStatus;
        Download transfer;
        Microsoft.Web.WebView2.WinForms.WebView2 localView;
        bool working,pausedTransfer;
        Download cancelledTransfer;
        string ownerKey="",shelf="";
        static string Hash(string value){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","");
        }
        string MediaFile(Download d){return Path.Combine(shelf,Hash(d.id)+".mkv");}
        string RecordFile(Download d){return Path.Combine(shelf,Hash(d.id)+".json");}
        // Publish a complete JSON file by renaming it within the same directory.
        // ReplaceFile can fail with ERROR_UNABLE_TO_REMOVE_REPLACED on rapid updates.
        [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
        static extern bool MoveFileEx(string source,string target,int flags);

        void SaveJson(string path,object data){
            const int replaceExisting=1;
            var staged=path+".new";
            File.WriteAllText(staged,json.Serialize(data));
            for(int attempt=0;!MoveFileEx(staged,path,replaceExisting);attempt++){
                int error=System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                if(attempt==4 || (error!=32 && error!=5))
                    throw new IOException("Could not save "+Path.GetFileName(path),new System.ComponentModel.Win32Exception(error));
                System.Threading.Thread.Sleep(10<<attempt);
            }
        }
        void SaveRecord(Download d){SaveJson(RecordFile(d),d);}
        // Playback, sync and transfers can hold different copies of a record.
        // Apply one change to the copy on disk, and never recreate a removed one.
        void UpdateRecord(Download d,Action<Download> change){
            change(d);
            var current=ReadRecord(RecordFile(d));
            if(current==null)return;
            change(current);SaveRecord(current);
        }
        Download ReadRecord(string path){
            try{
                if(!File.Exists(path))return null;
                var d=json.Deserialize<Download>(File.ReadAllText(path));
                return d!=null && !string.IsNullOrEmpty(d.id) && Path.GetFileName(path)==Hash(d.id)+".json"?d:null;
            }catch(Exception){return null;}
        }
        IEnumerable<Download> Records(){return RecordsIn(shelf);}
        IEnumerable<Download> RecordsIn(string folder){
            if(!Directory.Exists(folder))yield break;
            foreach(var path in Directory.GetFiles(folder,"*.json")){
                var d=ReadRecord(path);
                if(d!=null)yield return d;
            }
        }
        async Task<string> CurrentScope(){
            if(!WebAvailable || web.CoreWebView2==null || !SameOrigin(server,new Uri(web.CoreWebView2.Source)))return "";
            var raw=await web.ExecuteScriptAsync("window.frOffline?.scope()||''");
            return json.Deserialize<string>(raw)??"";
        }
        async Task<int> BeginRequest(string op,object args){
            if(ownerKey=="" || ownerKey!=await CurrentScope())throw new Exception("Select your Silo profile and reopen Downloads.");
            if(pausedTransfer)throw new OperationCanceledException("Paused.");
            var script="window.frOffline.start("+json.Serialize(op)+",Object.assign("+json.Serialize(args)+",{scope:"+json.Serialize(ownerKey)+"}))";
            int ticket;
            if(!int.TryParse(await web.ExecuteScriptAsync(script),out ticket))throw new Exception("Downloads are unavailable on this page.");
            return ticket;
        }
        Task<string> Receive(int ticket){return Receive(web,ticket);}
        async Task<string> Receive(Microsoft.Web.WebView2.WinForms.WebView2 source,int ticket){
            var end=DateTime.UtcNow.AddSeconds(60);
            while(!IsDisposed && !pausedTransfer && DateTime.UtcNow<end){
                var result=await source.ExecuteScriptAsync("window.frOffline?.read("+ticket+")");
                if(result=="null")throw new Exception("Page changed. Resume from Downloads.");
                if(result!="false"){
                    if(result.StartsWith("{\"error\""))throw new Exception(json.Deserialize<Reply>(result).error);
                    return result;
                }
                await Task.Delay(8);
            }
            throw new Exception(pausedTransfer?"Paused. Choose Resume to continue.":"Transfer timed out. Choose Resume to continue.");
        }
        // Blocks arrive as {"block":"<base64>","done":bool}. Slice the base64 directly
        // instead of passing multi-megabyte strings through JavaScriptSerializer.
        internal static Tuple<byte[],bool> DecodeBlock(string raw){
            const string head="{\"block\":\"";
            if(raw.StartsWith(head,StringComparison.Ordinal)){
                int end=raw.IndexOf('"',head.Length);
                if(end>0){
                    var rest=raw.Substring(end+1);
                    bool done=rest==",\"done\":true}";
                    if(done || rest==",\"done\":false}")
                        return Tuple.Create(Convert.FromBase64String(raw.Substring(head.Length,end-head.Length)),done);
                }
            }
            var data=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<Reply>(raw);
            if(data==null || data.block==null)throw new Exception("Transfer interrupted. Resume to retry.");
            return Tuple.Create(Convert.FromBase64String(data.block),data.done);
        }
        // Ask the page something without ending the transfer that owns the job slot.
        async Task<Reply> Ask(string scope,string op,object args){
            if(scope=="" || scope!=await CurrentScope())throw new Exception("Select your Silo profile and reopen Downloads.");
            var reply=json.Deserialize<Reply>(await AskPage(web,scope,op,args));
            if(reply.error!=null)throw new Exception(reply.error);
            return reply;
        }
        async Task<string> AskPage(Microsoft.Web.WebView2.WinForms.WebView2 view,string scope,string op,object args,Func<bool> stop=null,int seconds=60){
            var script="window.frOffline.ask("+json.Serialize(op)+",Object.assign("+json.Serialize(args)+",{scope:"+json.Serialize(scope)+"}))";
            int ticket;
            if(!int.TryParse(await view.ExecuteScriptAsync(script),out ticket))throw new Exception("Downloads are unavailable on this page.");
            var end=DateTime.UtcNow.AddSeconds(seconds);
            while(!IsDisposed && DateTime.UtcNow<end){
                if(stop!=null && stop())throw new TimeoutException("Not measured yet");
                var result=await view.ExecuteScriptAsync("window.frOffline?.answer("+ticket+")");
                if(result=="null")throw new Exception("Page changed. Try again.");
                if(result!="false")return result;
                await Task.Delay(40);
            }
            throw new Exception("Silo did not reply. Try again.");
        }
        async Task<Reply> Request(string op,object args){
            return json.Deserialize<Reply>(await Receive(await BeginRequest(op,args)));
        }
        void Notice(string message){
            if(downloadPanel!=null)transferStatus.Text=message;
        }
        // Keep a reply to a button readable while transfer progress updates.
        DateTime progressAfter;
        void Answer(string message){
            progressAfter=DateTime.UtcNow.AddSeconds(4);
            Notice(message);
        }
        long receivedBytes;
        Control activeMeter;
        async Task Transfer(Download d){
            var route=DownloadRoute();
            if(route!=null){
                bool failed=false;
                try{
                    await UseRoute(route,()=>pausedTransfer,async (view,scope)=>{
                        if(json.Deserialize<string[]>(scope)[2]!=json.Deserialize<string[]>(ownerKey)[2])throw new Exception("Another profile is selected there.");
                        await TransferFrom(d,view,scope);return true;});
                    return;
                }catch(Exception e){
                    if(pausedTransfer || IsDisposed || d.ready)throw;
                    // The partial file stays, so the usual address continues from there.
                    failed=true;Log("Download continues on the usual address: "+e.Message);
                }
                // Playback can still use that address.
                if(failed)downloadAvoid[route.AbsoluteUri]=DateTime.UtcNow.AddMinutes(30);
            }
            await TransferFrom(d,null,null);
        }
        async Task TransferFrom(Download d,Microsoft.Web.WebView2.WinForms.WebView2 elsewhere,string elsewhereScope){
            travelResults.Remove(d.id);
            transfer=d;
            var path=MediaFile(d);
            // Furrow can close, or be paused, after the last byte but before the record is saved.
            if(!File.Exists(path+".part") && File.Exists(path) && d.size>0 && new FileInfo(path).Length==d.size)File.Move(path,path+".part");
            long start=File.Exists(path+".part")?new FileInfo(path+".part").Length:0;
            if(d.size>0 && start==d.size){
                var row=(await Request("list",new {})).rows.FirstOrDefault(x=>x.id==d.id && x.file==d.file);
                if(row==null)throw new Exception("Download no longer available.");
                d.revision=row.revision;
                await FinishTransfer(d,path);return;
            }
            // Nothing can follow a file that is already too long. Start it again.
            if(d.size>0 && start>d.size)start=0;
            receivedBytes=start;Notice("Preparing  ·  "+d.title);
            RenderLibrary();
            int ticket;
            Reply meta;
            for(;;){
                ticket=await BeginRequest("begin",new {d.id,d.file,start,d.validator,limit=desktopPrefs.limitKiB,elsewhere=elsewhere!=null});
                meta=json.Deserialize<Reply>(await Receive(ticket));
                if(!meta.waiting)break;
                await Task.Delay(3000);
                if(pausedTransfer)throw new Exception("Paused.");
            }
            d.revision=meta.revision;
            var source=elsewhere??web;
            if(elsewhere!=null){
                var args=new {d.id,start,d.validator,limit=desktopPrefs.limitKiB,meta.device,scope=elsewhereScope};
                if(!int.TryParse(await elsewhere.ExecuteScriptAsync("window.frOffline.start('fetch',"+json.Serialize(args)+")"),out ticket))throw new Exception("The other address is unavailable.");
                meta=json.Deserialize<Reply>(await Receive(elsewhere,ticket));
                if(meta.size<=0)throw new Exception("The other address did not give a file size.");
            }
            d.size=meta.size;d.validator=meta.validator;
            if(!meta.resume)start=0;
            long allowance=d.smart==null?long.MaxValue:SmartFree(d.id);
            if(d.size>allowance || start>allowance)throw new Exception("Smart Downloads storage limit reached.");
            if(d.size-start>new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace)throw new Exception("Not enough free space on this drive.");
            using(var output=new FileStream(path+".part",start>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,65536,true)){
                if(output.Length!=start)throw new Exception("Partial file changed.");
                SaveRecord(d);
                StartPace();
                var clock=System.Diagnostics.Stopwatch.StartNew();
                for(;;){
                    var raw=await Receive(source,ticket);
                    // Decode off the UI thread while the page reads the next block.
                    var block=await Task.Run(()=>DecodeBlock(raw));
                    if(pausedTransfer)throw new OperationCanceledException("Paused.");
                    var bytes=block.Item1;
                    if(bytes.Length>allowance-output.Length)throw new Exception("Smart Downloads storage limit reached.");
                    await output.WriteAsync(bytes,0,bytes.Length);
                    receivedBytes=output.Length;
                    if(activeMeter!=null)activeMeter.Invalidate();
                    await PaceTransfer(output.Length-start,clock.Elapsed.TotalSeconds);
                    if(DateTime.UtcNow>=progressAfter)Notice(TransferProgress(output.Length,start,d.size,clock.Elapsed.TotalSeconds)+"   ·   "+d.title);
                    if(pausedTransfer)throw new OperationCanceledException("Paused.");
                    if(block.Item2)break;
                }
                if(output.Length==0 || d.size>0 && output.Length!=d.size)throw new Exception("Transfer incomplete. Choose Resume.");
                // Throughput for this session of the transfer, so block size and
                // polling changes can be judged on real files.
                var moved=output.Length-start;
                Log("Download finished: "+(moved/1048576)+" MB in "+clock.Elapsed.TotalSeconds.ToString("0.0")+" s ("+
                    (clock.Elapsed.TotalSeconds>0?(moved/1048576.0/clock.Elapsed.TotalSeconds).ToString("0.0"):"-")+" MB/s)"+(start>0?", resumed":""));
            }
            await FinishTransfer(d,path);
        }
        async Task FinishTransfer(Download d,string path){
            d.size=new FileInfo(path+".part").Length;
            File.Delete(path);
            File.Move(path+".part",path);
            d.ready=true;SaveRecord(d);
            // The title is saved now. If Silo misses this message, the next refresh sends it again.
            try{await Request("complete",new {d.id,d.revision});}
            catch(Exception e){if(IsDisposed)throw;Log("Silo was not told about a finished download: "+e.Message);}
            Notice("Available offline  ·  "+d.title);
            Alert("Download complete. Open Downloads to play it.");
        }
        bool ConfirmDownload(string prompt,string title){
#if SMOKE
            if(server==null || !server.IsLoopback || !testAnswers.Any())throw new InvalidOperationException("Unexpected confirmation: "+title);
            return testAnswers.Dequeue();
#else
            return DesktopPrompt(this,prompt,title,true)==DialogResult.Yes;
#endif
        }
        async Task QueueSeason(string item){
            if(!await EnqueueTitles(item,true,null,true))return;
            // The queue remembers what is left after a pause, an error or a restart.
            for(;;){
                var next=ReadQueue().files.FirstOrDefault(f=>f.batch!=null && f.failures<3 && f.retry<=DateTime.UtcNow.Ticks);
                if(next==null)break;
                try{await RunQueuedFile(next,false);}
                catch(Exception e){
                    if(pausedTransfer || queueInterrupted || IsDisposed)throw;
                    Log("Episode will be retried: "+e.Message);
                }
            }
            int left=ReadQueue().files.Count(f=>f.batch!=null);
            Notice(left==0?"Season available offline.":left+(left==1?" episode":" episodes")+" did not download. Furrow will try again.");
        }
        async Task QueueMovie(string item,string series=null,string file=null,string quality=null){
            var d=json.Deserialize<Download>(await Receive(await BeginRequest("add",new {item,file,quality})));
            if(string.IsNullOrEmpty(d.id)||string.IsNullOrEmpty(d.file))throw new Exception("Missing download receipt.");
            var existing=Records().FirstOrDefault(x=>x.id==d.id);
            d.smart=series;
            if(existing!=null){
                if(series!=null && existing.smart!=series)return;
                if(series==null && existing.smart!=null)UpdateRecord(existing,x=>x.smart=null);
                if(existing.ready && File.Exists(MediaFile(existing))){Notice("Already downloaded.");return;}
                existing.cover=d.cover??existing.cover;
                existing.version=d.version??existing.version;existing.hdr=d.hdr;
                existing.series=d.series;existing.season=d.season;existing.episode=d.episode;
                d=existing;d.ready=false;d.extras=0;
            }
            SaveRecord(d);
            await Transfer(d);
            await SaveExtras(d);
        }
        async Task Reconcile(){
            var rows=Records().ToList();
            if(ownerKey=="" || rows.Count==0)return;
            var registry=await Request("list",new {});
            foreach(var d in rows){
                var current=registry.rows.FirstOrDefault(x=>x.id==d.id && x.file==d.file);
                if(current==null || current.status=="revoked" || current.status=="cancelled" || current.status=="failed"){
                    UpdateRecord(d,x=>x.status="unavailable");continue;
                }
                UpdateRecord(d,x=>x.status=current.status);
                if(d.ready && current.status=="downloading")await Request("complete",new {d.id,current.revision});
            }
            int pending=await SyncProgress(ownerKey,shelf);
            if(pending>0)Notice("Watch progress for "+pending+(pending==1?" title":" titles")+" is waiting to sync. Furrow will try again.");
        }
        sealed class Follow {
            public string series {get;set;}
            public string title {get;set;}
            public string item {get;set;}
        }
        sealed class SmartSettings {
            public int limit {get;set;}
            public bool paused {get;set;}
            public bool allowMetered {get;set;}
            public List<Follow> shows {get;set;}
            public SmartSettings(){limit=20;shows=new List<Follow>();}
        }
        bool smartRunning,checkingSmart;
        const string MeteredNotice="Smart Downloads paused until an unmetered connection is available.";
        static bool NetworkRestricted(){
            try{
                var profile=NetworkInformation.GetInternetConnectionProfile();
                if(profile==null)return true;
                var cost=profile.GetConnectionCost();
                return cost.NetworkCostType!=NetworkCostType.Unrestricted || cost.Roaming ||
                    cost.OverDataLimit || cost.ApproachingDataLimit;
            }catch(System.Runtime.InteropServices.COMException){return true;}
            catch(UnauthorizedAccessException){return true;}
        }
#if SMOKE
        Func<bool> restrictedNetwork=()=>false;
#else
        readonly Func<bool> restrictedNetwork=NetworkRestricted;
#endif
        string SmartPath {get{return Path.Combine(shelf,"smart.settings");}}
        SmartSettings ReadSmart(){
            if(!File.Exists(SmartPath))return new SmartSettings();
            try{
                var value=json.Deserialize<SmartSettings>(File.ReadAllText(SmartPath));
                if(value!=null && value.shows!=null && value.limit>0 && value.limit<=500)return value;
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(IOException){}
            return new SmartSettings{paused=true};
        }
        void WriteSmart(SmartSettings settings){SaveJson(SmartPath,settings);}
        long SmartFree(string except){
            long free=ReadSmart().limit*1073741824L;
            foreach(var d in Records().Where(x=>x.smart!=null && x.id!=except)){
                foreach(var path in new[]{MediaFile(d),MediaFile(d)+".part"})
                    if(File.Exists(path))free-=new FileInfo(path).Length;
            }
            return Math.Max(0,free);
        }
        void InstallSmartDownloads(){
            var timer=new Timer{Interval=30000};
            timer.Tick+=async delegate{
                if(relocating || checkingSmart || queueChecking || downloadPanel!=null || working || !WebAvailable || watchPage!=null || localView!=null)return;
                checkingSmart=true;
                try{
                    string scope=await CurrentScope();
                    if(IsDisposed || scope=="" || downloadPanel!=null || working || watchPage!=null || !WebAvailable)return;
                    var path=Path.Combine(DownloadRoot,Hash(scope));
                    if(!File.Exists(Path.Combine(path,"smart.settings")))return;
                    shelf=path;ownerKey=scope;
                    var settings=ReadSmart();
                    if(!settings.paused && settings.shows.Count>0 && (settings.allowMetered || !restrictedNetwork()))Work(RefreshDownloads);
                }catch(InvalidOperationException){}
                finally{checkingSmart=false;timer.Interval=300000;}
            };
            FormClosed+=delegate{timer.Dispose();};
            timer.Start();
        }
        async Task RefreshDownloads(){
            await Reconcile();
            await SaveMissingExtras();
            if(ownerKey=="" || pausedTransfer)return;
            var config=ReadSmart();
            if(config.paused || config.shows.Count==0)return;
            if(!config.allowMetered && restrictedNetwork()){Notice(MeteredNotice);return;}
            using(var monitor=new Timer{Interval=1000}){
                bool restricted=false;
                monitor.Tick+=delegate{
                    if(!restrictedNetwork())return;
                    restricted=true;
                    monitor.Stop();
                    PauseDownload();
                };
                if(!config.allowMetered)monitor.Start();
                try{await RefreshShows(config);}
                catch(Exception){if(!restricted)throw;}
                finally{if(restricted)Notice(MeteredNotice);}
            }
        }
        async Task RefreshShows(SmartSettings config){
            smartRunning=true;
            try{
                RenderLibrary();
                bool full=false;string missed=null;
                foreach(var show in config.shows){
                    if(pausedTransfer)return;
                    Notice("Checking  ·  "+show.title);
                    Exception problem=null;
                    try{if(!await RefreshShow(show))full=true;}
                    catch(Exception e){problem=e;}
                    if(problem==null)continue;
                    // One show that Silo cannot open does not hold up the others.
                    if(pausedTransfer || IsDisposed || ownerKey!=await SafeScope())System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(problem).Throw();
                    missed=show.title;Log("Smart Downloads will retry a show: "+problem.Message);
                }
                if(pausedTransfer)return;
                Notice(full?"Smart Downloads storage limit reached. Increase the limit or remove a download.":
                    missed!=null?"Could not update "+missed+". Furrow will try again.":"Smart Downloads up to date.");
            }finally{smartRunning=false;}
        }
        // Returns false when the storage limit left no room for an episode.
        async Task<bool> RefreshShow(Follow show){
            var plan=await Request("smart",new {show.item,quality=Quality});
            if(plan.series!=show.series)return true;
            foreach(var d in Records().Where(x=>x.smart==show.series && x.updated==null && plan.watched.Contains(x.item) &&
                !(localView!=null && localItem==x.item)).ToList()){
                if(pausedTransfer || ownerKey!=await CurrentScope())return true;
                await DeleteDownload(d);
            }
            for(int i=0;i<plan.episodes.Length;i++){
                if(pausedTransfer)return true;
                var item=plan.episodes[i];
                var saved=Records().FirstOrDefault(x=>x.item==item);
                if(saved!=null && (saved.smart!=show.series || saved.ready || saved.status=="unavailable"))continue;
                if(plan.sizes[i]>SmartFree(saved==null?null:saved.id))return false;
                await QueueMovie(item,show.series,null,Quality);
            }
            return true;
        }
        async Task FollowShow(string item){
            var plan=await Request("smart",new {item});
            var settings=ReadSmart();
            if(settings.shows.Any(x=>x.series==plan.series)){Notice("Already following "+plan.title);return;}
            if(!ConfirmDownload("Keep the next three unwatched episodes of "+plan.title+" from this episode onward? Furrow downloads originals while open"+(settings.allowMetered?", including on metered connections":", only on unmetered connections")+", and removes watched Smart copies. Limit for all followed shows is "+settings.limit+" GiB.",
                "Smart Downloads"))return;
            settings.shows.Add(new Follow{series=plan.series,title=plan.title,item=item});
            WriteSmart(settings);
            await RefreshDownloads();
        }
        void SmartButtons(string item){
            var settings=ReadSmart();
            if(Episode(item))
                library.Controls.Add(ShelfButton("Smart Downloads   ·   Follow from this episode",()=>Work(()=>FollowShow(item))));
            var bar=new FlowLayoutPanel{AutoSize=true};
            bar.Controls.Add(ShelfButton("Smart limit   ·   "+settings.limit+" GiB",()=>{
                var limits=new[]{5,10,20,50,100,200};
                settings.limit=limits[(Array.IndexOf(limits,settings.limit)+1)%limits.Length];
                WriteSmart(settings);RenderLibrary();
                Notice("New Smart transfers will respect this limit. Existing files are kept.");
            }));
            if(settings.shows.Count>0){
                bar.Controls.Add(ShelfButton(settings.paused?"Resume Smart Downloads":"Pause Smart Downloads",()=>{
                    settings.paused=!settings.paused;WriteSmart(settings);
                    if(settings.paused)RenderLibrary();else Work(RefreshDownloads);
                }));
                if(!settings.paused)bar.Controls.Add(ShelfButton("Refresh now",()=>Work(RefreshDownloads)));
            }
            library.Controls.Add(bar);
            library.Controls.Add(ShelfButton("Metered networks   ·   "+(settings.allowMetered?"Allowed":"Paused"),()=>{
                settings.allowMetered=!settings.allowMetered;
                WriteSmart(settings);RenderLibrary();
                Notice(settings.allowMetered?"Smart Downloads can use metered data.":"Only manual downloads can use metered data.");
            }));
            foreach(var follow in settings.shows){
                bar=new FlowLayoutPanel{AutoSize=true};
                bar.Controls.Add(ShelfButton("Stop following   ·   "+follow.title,()=>{
                    settings.shows.Remove(follow);WriteSmart(settings);
                    foreach(var d in Records().Where(x=>x.smart==follow.series).ToList())UpdateRecord(d,x=>x.smart=null);
                    Notice("Stopped following. Existing copies are now manual downloads.");RenderLibrary();
                }));
                library.Controls.Add(bar);
            }
        }
        async void Work(Func<Task> job){
            if(working)return;
            working=true;pausedTransfer=false;
            try{RenderLibrary();await job();}
            catch(Exception e){
                Log("Download stopped: "+(pausedTransfer?e.Message:e.ToString()));
                Notice(e.Message);
                if(!pausedTransfer && transfer!=null)Alert("A download stopped. Open Downloads to retry.");
                if(!IsDisposed && web.CoreWebView2!=null)PauseDownload();
            }
            try{
                var cancelled=cancelledTransfer;
                cancelledTransfer=null;transfer=null;
                if(cancelled!=null&&!cancelled.ready&&!IsDisposed){
                    pausedTransfer=false;
                    try{
                        // The file stream has now unwound. Keep completed episodes
                        // and any existing Silo receipt that this PC did not create.
                        File.Delete(MediaFile(cancelled)+".part");
                        File.Delete(RecordFile(cancelled));
                        if(cancelled.createdHere)await Request("remove",new {cancelled.id});
                        Notice("Download cancelled. Completed titles were kept.");
                    }catch(Exception ex){Notice("Download stopped. Cleanup failed. "+ex.Message);}
                }
            }finally{
                pausedTransfer=false;working=false;if(!IsDisposed)RenderLibrary();
            }
        }
        // Run a quick job beside a transfer, or as ordinary work when idle.
        bool asking;
        async void Aside(Func<Task> job){
            if(!working){Work(job);return;}
            if(asking || relocating || travelProbe!=null)return;
            asking=true;
            try{await job();}
            catch(Exception e){Log("Request beside a transfer: "+e.Message);if(!IsDisposed)Answer(e.Message);}
            finally{asking=false;if(!IsDisposed)RenderLibrary();}
        }
        void PauseDownload(){
            pausedTransfer=true;
            if(web.CoreWebView2!=null)web.CoreWebView2.ExecuteScriptAsync("window.frOffline?.cancel()");
        }
        Button ShelfButton(string text,Action run,bool primary=false){
            var b=new ActionButton{Text=text,AutoSize=true,FlatStyle=FlatStyle.Flat,Padding=new Padding(9,5,9,5),
                BackColor=RGB(primary?Palette.Primary:Palette.Raised),ForeColor=RGB(primary?Palette.Ink:Palette.Text)};
            StyleAction(b,primary);b.Click+=delegate{run();};return b;
        }
        CanvasPanel shelfHead;
        Button shelfBack,shelfSettings;
        bool showSmart;
        int savedCount;
        long savedBytes;
        static string Storage(long bytes){
            return bytes>=1073741824?(bytes/1073741824.0).ToString("0.#")+" GiB":(bytes/1048576.0).ToString("0.#")+" MiB";
        }
        static string TransferProgress(long current,long start,long total,double seconds){
            var text=Storage(current);
            if(total>0)text+=" / "+Storage(total)+"   ·   "+(int)Math.Min(100,current*100.0/total)+"%";
            if(seconds<=0 || current<=start)return text;
            double rate=(current-start)/seconds;
            text+="   ·   "+(rate>=1048576?(rate/1048576).ToString("0.0")+" MiB/s":(rate/1024).ToString("0.#")+" KiB/s");
            if(total>current){
                var left=Math.Ceiling((total-current)/rate);
                text+="   ·   "+(left>=3600?Math.Floor(left/3600)+"h "+Math.Floor(left%3600/60)+"m":
                    left>=60?Math.Floor(left/60)+"m "+left%60+"s":left+"s")+" left";
            }
            return text;
        }
        string DiskUsage(IEnumerable<Download> records){
            long manual=0,smart=0,partial=0;
            foreach(var d in records){
                var file=new FileInfo(MediaFile(d)+(d.ready?"":".part"));
                if(!file.Exists)continue;
                if(!d.ready)partial+=file.Length;
                else if(d.smart==null)manual+=file.Length;
                else smart+=file.Length;
            }
            var summary="Manual "+Storage(manual)+"   ·   Smart "+Storage(smart)+"   ·   Partial "+Storage(partial);
            try{return summary+"   ·   "+Storage(new DriveInfo(Path.GetPathRoot(shelf)).AvailableFreeSpace)+" free";}
            catch(IOException){return summary;}
            catch(UnauthorizedAccessException){return summary;}
        }
        void RefreshShelfTheme(){
            downloadPanel.BackColor=BackColor;downloadPanel.ForeColor=ForeColor;
            transferStatus.ForeColor=RGB(Palette.Muted);RefreshScroll(library);
            transferStatus.BackColor=library.BackColor=shelfHead.BackColor=BackColor;
            shelfSettings.Text=showSmart?"Saved titles":"Smart Downloads";
            StyleAction(shelfBack,false);StyleAction(shelfSettings,showSmart);
            LayOutShelf();
            shelfHead.Invalidate();RenderLibrary();
        }
        void LayOutShelf(){
            if(downloadPanel==null)return;
            int w=downloadPanel.ClientSize.Width,h=downloadPanel.ClientSize.Height;
            int gutter=Math.Max(Math.Max(24,w/18),(w-1160)/2);
            shelfHead.Height=h<520?76:126;
            shelfSettings.AutoSize=false;shelfSettings.Size=new Size(188,38);
            shelfBack.Location=new Point(gutter,16);
            shelfSettings.Location=new Point(w-gutter-shelfSettings.Width,16);
            transferStatus.Padding=new Padding(gutter,0,gutter,0);
            transferStatus.Height=h<500?34:44;
            library.Padding=new Padding(gutter,0,gutter,28);
        }
        void DrawShelfHead(object sender,PaintEventArgs e){
            var g=e.Graphics;
            int h=shelfHead.Height,x=library.Padding.Left,w=shelfHead.Width;
            g.Clear(BackColor);
            using(var line=new Pen(RGB(Palette.Edge)))g.DrawLine(line,x,h-1,w-x,h-1);
            if(h>80){
                Ink(g,showSmart?"Smart Downloads":"Downloads",new Rectangle(x,h-61,w-2*x-205,46),DisplayFace,28,ForeColor,true);
                var summary=savedCount+" saved    ·    "+Storage(savedBytes);
                Ink(g,summary,new Rectangle(w-x-186,h-54,186,36),"Segoe UI",15,RGB(Palette.Muted));
            }
        }
        void DrawEmpty(object sender,PaintEventArgs e){
            var view=(Panel)sender;
            var g=e.Graphics;
            int x=Math.Min(36,view.Width/15),middle=view.Height/2;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using(var fill=new SolidBrush(view.BackColor))
            using(var border=new Pen(RGB(Palette.Edge)))
            using(var shape=Shape(new Rectangle(1,1,view.Width-3,view.Height-3),14)){g.FillPath(fill,shape);g.DrawPath(border,shape);}
            Ink(g,"Watch offline",new Rectangle(x,middle-82,view.Width-x*2,40),DisplayFace,24,ForeColor,true);
            if(view.Width<720)return;
            int cx=view.Width-148;
            for(int i=2;i>=0;i--){
                var rect=new Rectangle(cx-62+i*16,middle-36-i*10,124,82);
                using(var path=Shape(rect,9))
                using(var stroke=new Pen(i==0?RGB(Palette.Primary):RGB(Palette.Muted),1.5f))
                using(var fill=new SolidBrush(view.BackColor)){
                    g.FillPath(fill,path);g.DrawPath(stroke,path);
                }
            }
            Ink(g,"\uE896",new Rectangle(cx-15,middle-20,40,50),"Segoe MDL2 Assets",30,RGB(Palette.Primary));
        }
        void SmartSummary(int width){
            var settings=ReadSmart();
            long total=settings.limit*1073741824L,used=total-SmartFree(null);
            var info=new CanvasPanel{Width=width,Height=180,BackColor=RGB(Palette.Panel),Margin=new Padding(0,0,0,15)};
            info.Paint+=(sender,e)=>{
                var g=e.Graphics;int w=info.Width-52;
                Ink(g,"Storage    "+Storage(used)+" of "+settings.limit+" GiB",new Rectangle(26,18,w,36),DisplayFace,23,ForeColor,true);
                using(var track=new SolidBrush(RGB(Palette.Edge)))
                using(var fill=new SolidBrush(RGB(Palette.Primary))){
                    g.FillRectangle(track,26,69,w,8);g.FillRectangle(fill,26,69,(int)(w*(double)used/total),8);
                }
                Ink(g,settings.shows.Count+" followed   ·   "+(settings.paused?"Paused":"Up to three unwatched episodes per show"),new Rectangle(26,92,w,29),"Segoe UI",17,ForeColor);
                Ink(g,"Open an episode and press "+Hint(Keys.Control|Keys.D)+" to follow it.",new Rectangle(26,124,w,26),"Segoe UI",16,RGB(Palette.Muted));
            };
            info.Tag=new {title=settings.shows.Count+" shows followed",description=Storage(used)+" of "+settings.limit+" GiB   ·   Up to 3 unwatched episodes per show",fraction=(double)used/total};
            library.Controls.Add(info);
        }
        void CloseDownloads(){
            if(downloadPanel==null)return;
            if(travelProbe!=null)travelProbe.Dispose();
            if(offlineSleep)CancelEpisodeSleep();
            travelResults.Clear();
            if(localView!=null)CloseLocal(false);
            ClearSurface(downloadPanel);
            downloadPanel.Dispose();downloadPanel=null;
            miniButton.Visible=CanMini;
            if(setup.Visible){AcceptButton=connect;address.Focus();}else web.Focus();
        }
        async void ShowDownloads(){
            if(omegaPanel!=null || localView!=null || downloadPanel!=null)return;
            if(homeServer!=null){
                var watching=CurrentItem();
                downloadsAtHome=true;
                ReturnHome(new Uri(server,server.AbsolutePath.TrimEnd('/')+"/"+(watching==null?"":"item/"+Uri.EscapeDataString(watching))).AbsoluteUri);
                return;
            }
            keepWatching.Hide();
            ExitMini();
            miniButton.Visible=false;
            CloseKeyboard();
            AcceptButton=null;
            if(web.Visible)WebAction("pause");
            showSmart=false;savedCount=0;savedBytes=0;
            downloadPanel=new CanvasPanel{Dock=DockStyle.Fill,BackColor=BackColor};
            library=new BufferedFlow{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
            ThemeScroll(library);
            transferStatus=new Label{Dock=DockStyle.Top,ForeColor=RGB(Palette.Muted),Text="Checking downloads…",AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
            shelfHead=new CanvasPanel{Dock=DockStyle.Top};
            shelfBack=ShelfButton("←   Back",CloseDownloads);
            shelfSettings=ShelfButton("Smart Downloads",()=>{showSmart=!showSmart;RefreshShelfTheme();});
            shelfSettings.Visible=false;
            shelfHead.Controls.AddRange(new Control[]{shelfBack,shelfSettings});
            shelfHead.Paint+=DrawShelfHead;
            downloadPanel.Controls.AddRange(new Control[]{library,transferStatus,shelfHead});
            // Header geometry follows the window immediately. Reflow the list once
            // after a resize burst instead of reading every record on every pixel.
            var panel=downloadPanel;
            transferStatus.TextChanged+=delegate{
                if(surface==panel && !panel.IsDisposed && web.CoreWebView2!=null)
                    web.ExecuteScriptAsync("window.frPanelStatus?.("+json.Serialize(transferStatus.Text)+","+json.Serialize(transfer!=null && transfer.size>0?(double)receivedBytes/transfer.size:-1)+")");
            };
            var resize=new Timer{Interval=95};
            resize.Tick+=delegate{
                resize.Stop();
                if(downloadPanel==panel && library.Controls.Count>0)RenderLibrary();
            };
            panel.Disposed+=delegate{resize.Dispose();};
            panel.Resize+=delegate{
                LayOutShelf();
                resize.Stop();
                if(library.Controls.Count>0)resize.Start();
            };
            Controls.Add(downloadPanel);LayOutShelf();
            if(!web.Visible){downloadPanel.BringToFront();shelfBack.Focus();}
            if(working){RenderLibrary();return;}
            try{
                var scope=await CurrentScope();
                if(downloadPanel!=panel)return;
                var last=Path.Combine(home,"last-shelf.txt");
                ownerKey=scope;
                var key=scope!=""?Hash(scope):"";
                if(scope=="" && downloads.Visible && server!=null && File.Exists(last)){
                    var saved=File.ReadAllLines(last);
                    if(saved.Length==2 && saved[0]==Hash(server.AbsoluteUri))key=saved[1];
                }
                if(!System.Text.RegularExpressions.Regex.IsMatch(key,"^[0-9A-F]{64}$")){
                    downloadPanel.BringToFront();shelf="";Notice("Select a profile in Silo to use Downloads.");return;
                }
                shelf=Path.Combine(DownloadRoot,key);
                if(!Directory.Exists(Path.GetPathRoot(shelf))){
                    downloadPanel.BringToFront();shelf="";
                    Notice("The download folder is not connected. Reconnect the drive or choose another folder in Settings → Downloads.");return;
                }
                Directory.CreateDirectory(shelf);
                if(scope!=""){
                    File.WriteAllLines(last,new[]{Hash(server.AbsoluteUri),key});
                    // Offline there is no profile to ask. Titles saved here count for this one.
                    RememberShelf(key,json.Deserialize<string[]>(scope)[2]);
                }
                Notice(scope==""?"Offline  ·  Last active download profile":"Saved on this PC    ·    Original quality");
                Work(RefreshDownloads);
            }catch(Exception ex){if(!panel.IsDisposed)panel.BringToFront();Notice(ex.Message);}
        }
        void RenderLibrary(){
            if(downloadPanel==null)return;
            var scroll=library.AutoScrollPosition;
            library.SuspendLayout();
            try{PopulateLibrary();}
            finally{
                library.ResumeLayout();
                PaintShelf();
                if(scroll.Y<0)library.AutoScrollPosition=new Point(0,-scroll.Y);
            }
        }
        void PaintShelf(){
            if(ownerKey=="" || !web.Visible || downloadPanel==null || localView!=null)return;
            actions.Clear();
            var groups=new List<object>();
            foreach(Control c in library.Controls){
                var items=new List<object>();
                if(c is Button)items.Add(PanelAction((Button)c));
                foreach(var button in c.Controls.OfType<Button>())items.Add(PanelAction(button));
                if(c.Tag!=null || items.Count>0)groups.Add(new {info=c is Button?null:c.Tag,items});
            }
            PaintSurface(downloadPanel,new {scope=ownerKey,smart=showSmart,status=transferStatus.Text,
                summary=savedCount+" saved   ·   "+Storage(savedBytes),groups,
                buttons=new[]{PanelAction(shelfBack),PanelAction(shelfSettings)}});
        }
        static Bitmap Poster(string cover){
            if(String.IsNullOrEmpty(cover) || cover.Length>24000 || !cover.StartsWith("/9j/"))return null;
            try{
                using(var stream=new MemoryStream(Convert.FromBase64String(cover)))
                using(var image=Image.FromStream(stream,true,true))
                    return image.Width==80 && image.Height==120?new Bitmap(image):null;
            }catch(ArgumentException){}catch(FormatException){}catch(OutOfMemoryException){}
            return null;
        }
        void PopulateLibrary(){
            activeMeter=null;
            int artworkBudget=1024*1024;
            while(library.Controls.Count>0)library.Controls[library.Controls.Count-1].Dispose();
            var saved=Records().ToList();
            var shows=saved.Where(x=>x.series!=null).GroupBy(x=>x.series).Where(g=>g.Select(x=>x.item).Distinct().Count()>1).ToDictionary(g=>g.Key,g=>ShowName(g.First()));
            Func<Download,string> group=x=>x.series!=null && shows.ContainsKey(x.series)?x.series:null;
            var records=saved.OrderByDescending(x=>x.ready || group(x)!=null).ThenBy(x=>group(x)==null?x.title:shows[x.series],StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x=>group(x)??"").ThenBy(x=>x.season??0).ThenBy(x=>x.episode??0).ThenBy(x=>x.title).ToList();
            savedCount=records.Count(x=>x.ready);
            savedBytes=records.Where(x=>x.ready).Sum(x=>x.size);
            shelfSettings.Visible=ownerKey!="" && shelf!="";
            shelfSettings.Enabled=!working;
            shelfHead.Invalidate();
            int width=Math.Max(395,downloadPanel.ClientSize.Width-library.Padding.Horizontal-28);
            if(showSmart && shelfSettings.Visible && !working){
                SmartSummary(width);
                SmartButtons(CurrentItem());
                AlertButtons();
                return;
            }
            if(working && travelProbe!=null){
                library.Controls.Add(ShelfButton("Stop travel check",()=>{
                    if(travelProbe==null)return;
                    travelProbe.Dispose();
                    Notice("Travel check stopped. Completed results are shown below.");
                }));
            }
            if(working && transfer!=null && !transfer.ready && !pausedTransfer){
                var active=transfer;
                library.Controls.Add(ShelfButton("Cancel download",delegate{
                    if(active!=transfer || active.ready || pausedTransfer)return;
                    cancelledTransfer=active;
                    if(smartRunning){var settings=ReadSmart();settings.paused=true;WriteSmart(settings);}
                    PauseDownload();Notice("Cancelling download…");
                }));
            }
            if(working && (transfer!=null || smartRunning))library.Controls.Add(ShelfButton("Pause download",delegate{
                // Nothing has finished, so do not send the PC to sleep.
                bool stay=sleepAfterDownloads;SleepAfterDownloads(false);
                if(smartRunning){var settings=ReadSmart();settings.paused=true;WriteSmart(settings);}
                PauseDownload();
                if(stay)Answer("Download paused. The PC will stay on.");
            }));
            var item=ownerKey==""?null:CurrentItem();
            if(ownerKey!="" && shelf!="")QueueControls(item,width);
            if(!working && records.Count>0)
                library.Controls.Add(ShelfButton("Travel mode   ·   Check offline playback",()=>Work(CheckTravel)));
            if(!working && item!=null)library.Controls.Add(ShelfButton("Download current title   ·   Original quality",()=>Work(()=>QueueMovie(item)),true));
            bool transferring=working && transfer!=null && travelProbe==null;
            if(ownerKey!="" && item!=null && (!working || transferring))VersionControls(item,width);
            if(!working && Episode(item))library.Controls.Add(ShelfButton("Download whole season",()=>Work(()=>QueueSeason(item))));
            if(ownerKey!="" && Episode(item) && (!working || transferring))
                library.Controls.Add(ShelfButton("Tell me about new episodes",()=>Aside(()=>AlertForShow(item))));
            if(ownerKey!="" && shelf!="" && (transferring || QueueWaiting()))
                library.Controls.Add(ShelfButton("Sleep this PC when downloads finish   ·   "+(sleepAfterDownloads?"On":"Off"),()=>{SleepAfterDownloads(!sleepAfterDownloads);RenderLibrary();}));
            if(!working && Episode(item))
                library.Controls.Add(ShelfButton("Follow with Smart Downloads",()=>Work(()=>FollowShow(item))));
            if(!working && records.Count==0){
                var empty=new CanvasPanel{Width=width,Height=222,BackColor=RGB(Palette.Panel),Margin=new Padding(0,12,0,0)};
                int left=Math.Min(36,width/15);
                empty.Paint+=DrawEmpty;
                var prompt="Open a film or episode and press "+Hint(Keys.Control|Keys.D)+" to save it here.";
                empty.Controls.Add(new Label{Text=ownerKey==""?"Reconnect to Silo to save a title for offline playback.":prompt,
                    ForeColor=RGB(Palette.Muted),Left=left,Top=empty.Height/2-32,Width=width>720?width*2/3:width-left*2,Height=48});
                var browse=ShelfButton(setup.Visible?"Return to setup":"Return to library",CloseDownloads,true);
                browse.Location=new Point(left,empty.Height/2+32);
                empty.Controls.Add(browse);
                empty.Tag=new {title="Nothing saved yet",description=prompt,empty=true};
                library.Controls.Add(empty);
            }
            if(records.Count>0){
                var usage=DiskUsage(records);
                library.Controls.Add(new Label{Text=usage,Width=width,Height=50,ForeColor=RGB(Palette.Muted),
                    TextAlign=ContentAlignment.MiddleLeft,Tag=new {title="Storage on this PC",description=usage}});
                var watched=records.Where(Finished).ToList();
                if(!working && ownerKey!="" && watched.Count>0)
                    library.Controls.Add(ShelfButton("Remove watched   ·   "+watched.Count,()=>RemoveWatched(watched)));
            }
            string section=null;
            foreach(var d in records){
                if(group(d)!=section && group(d)!=null){
                    var members=records.Where(x=>x.series==d.series).ToList();
                    int seen=members.Count(Finished);
                    var count=members.Select(x=>x.item).Distinct().Count()+" episodes"+(seen>0?"   ·   "+seen+" watched":"")+"   ·   "+Storage(members.Where(x=>x.ready).Sum(x=>x.size));
                    library.Controls.Add(new Label{Text=shows[d.series]+"   ·   "+count,UseMnemonic=false,AutoEllipsis=true,Width=width,Height=40,
                        Font=new Font(Font.FontFamily,11,FontStyle.Bold),TextAlign=ContentAlignment.BottomLeft,
                        Tag=new {title=shows[d.series],description=count,heading=true}});
                }
                section=group(d);
                int gap=desktopPrefs.compact?5:15;
                var row=new FlowLayoutPanel{Width=width,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(width,0),
                    MaximumSize=new Size(width,0),WrapContents=true,BackColor=RGB(Palette.Panel),Padding=new Padding(16,gap,12,gap),Margin=new Padding(0,gap/2,0,3)};
                int space=width<950?width-55:width-555;
                var details=new CanvasPanel{Width=space,Height=72,AccessibleName=d.title};
                bool active=!d.ready && working && transfer!=null && transfer.id==d.id;
                if(active)activeMeter=details;
                var partial=new FileInfo(MediaFile(d)+".part");
                long bytes=!d.ready && !active && partial.Exists?partial.Length:0;
                Func<double> progress=()=>Math.Min(1,Math.Max(0,d.ready?(d.duration>0?d.seconds/d.duration:0):
                    active?(transfer!=null && transfer.size>0?(double)receivedBytes/transfer.size:0):d.size>0?(double)bytes/d.size:0));
                var poster=Poster(d.cover);
                if(poster!=null)details.Disposed+=delegate{poster.Dispose();};
                string cover=null;
                if(poster!=null && artworkBudget>=d.cover.Length){cover=d.cover;artworkBudget-=cover.Length;}
                var description=(d.smart==null?"":"Smart  ·  ")+(d.status=="unavailable"?"No longer available":d.ready?"Saved   ·   "+(string.IsNullOrEmpty(d.version)?Storage(d.size):d.version)+(Finished(d)?"   ·   Watched":"")+(d.seconds>0?"   ·   "+TimeSpan.FromSeconds(d.seconds).ToString(@"hh\:mm\:ss"):""):active?"Downloading…":"Incomplete   ·   "+Storage(bytes)+(d.size>0?"   ·   "+(int)(100*progress())+"%":""));
                string result;
                if(travelResults.TryGetValue(d.id,out result))description=result+"   ·   "+description;
                details.Controls.Add(new Label{Text=d.title,UseMnemonic=false,AutoEllipsis=true,Font=new Font(Font.FontFamily,11,FontStyle.Bold),Left=62,Width=space-62,Height=29});
                details.Controls.Add(new Label{Text=description,ForeColor=RGB(Palette.Muted),Left=62,Top=30,Width=space-62,Height=26,AutoEllipsis=true});
                details.Paint+=(sender,e)=>{
                    using(var track=new SolidBrush(RGB(Palette.Edge)))
                    using(var fill=new SolidBrush(RGB(Palette.Primary))){
                        if(poster!=null)e.Graphics.DrawImage(poster,0,0,48,72);
                        else{
                            e.Graphics.FillRectangle(track,0,0,48,72);
                            TurnMark(e.Graphics,new Rectangle(10,22,28,28),RGB(Palette.Primary));
                        }
                        if(!d.ready || d.duration>0){
                            e.Graphics.FillRectangle(track,62,63,space-62,4);
                            e.Graphics.FillRectangle(fill,62,63,(int)((space-62)*progress()),4);
                        }
                    }
                };
                row.Tag=new {title=d.title,d.item,d.series,cover,description,active,d.ready,known=d.size>0,fraction=progress()};
                row.Controls.Add(details);
                if((!working || transferring) && d.ready && File.Exists(MediaFile(d)) && d.status!="unavailable")
                    row.Controls.Add(ShelfButton(d.seconds>0 && (d.duration<=0 || d.seconds<d.duration-1)?"Resume":"Play",()=>PlayLocal(d),true));
                if(!working){
                    if(!d.ready && ownerKey!="" && d.status!="unavailable")row.Controls.Add(ShelfButton("Resume download",()=>Work(()=>Transfer(d))));
                    if(d.smart!=null)row.Controls.Add(ShelfButton("Keep",()=>{UpdateRecord(d,x=>x.smart=null);RenderLibrary();}));
                    row.Controls.Add(ShelfButton("Remove",()=>RemoveLocal(d)));
                }
                library.Controls.Add(row);
            }
        }
        static string ShowName(Download d){
            var match=System.Text.RegularExpressions.Regex.Match(d.title??"", @"^(.+?) · S\d+ E\d+(?: · |$)");
            return match.Success?match.Groups[1].Value:d.title??"Series";
        }
        // Credits are rarely watched to the last second.
        static bool Finished(Download d){return d.ready && d.duration>0 && d.seconds>=d.duration*.95;}
        void RemoveWatched(List<Download> watched){
            if(!ConfirmDownload("Remove "+watched.Count+" watched "+(watched.Count==1?"title":"titles")+" ("+Storage(watched.Sum(x=>x.size))+
                ") from this PC and "+(watched.Count==1?"its":"their")+" Silo download list?","Remove watched"))return;
            Work(async ()=>{
                // Do not lose a watch position that Silo has not received.
                await SyncProgress(ownerKey,shelf);
                int removed=0;
                foreach(var d in watched){
                    var current=ReadRecord(RecordFile(d));
                    if(current==null || current.updated!=null || !Finished(current))continue;
                    if(pausedTransfer)return;
                    await DeleteDownload(current);removed++;
                }
                Notice(removed+" removed."+(removed<watched.Count?" The rest are waiting to sync their progress.":""));
            });
        }
        string versionItem;
        DownloadVersion[] versionList;
        void VersionControls(string item,int width){
            if(versionItem!=item || versionList==null){
                library.Controls.Add(ShelfButton("Choose version",()=>Aside(async ()=>{
                    var found=(await Ask(ownerKey,"versions",new {item})).versions;
                    if(found==null || found.Length<2){Answer("Silo has one version of this title.");return;}
                    versionItem=item;versionList=found;
                    Answer("Choose which version to save.");
                })));
                return;
            }
            var row=new FlowLayoutPanel{Width=width,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(width,0),
                MaximumSize=new Size(width,0),WrapContents=true,BackColor=RGB(Palette.Panel),Padding=new Padding(16,12,12,12)};
            row.Tag=new {title="Choose a version",description=working?"Adds it to the queue.":"Saves the original file of the version you choose."};
            foreach(var version in versionList){
                var choice=version;
                row.Controls.Add(ShelfButton("Save  "+choice.label,()=>{
                    versionList=null;
                    if(working)Aside(()=>EnqueueTitles(item,false,choice));
                    else Work(()=>QueueMovie(item,null,choice.file));
                }));
            }
            row.Controls.Add(ShelfButton("Close versions",()=>{versionList=null;RenderLibrary();}));
            library.Controls.Add(row);
        }
        void RemoveLocal(Download d){
            if(!ConfirmDownload((ownerKey!=""?"Remove this download from this PC and its Silo download list?":"Remove this download from this PC?")+"\n"+d.title,"Furrow"))return;
            Work(()=>DeleteDownload(d));
        }
        async Task DeleteDownload(Download d){
            if(ownerKey!="" && d.status!="unavailable" && (d.smart==null || d.createdHere))await Request("remove",new {d.id});
            File.Delete(MediaFile(d));
            File.Delete(MediaFile(d)+".part");
            DeleteExtras(d);
            File.Delete(RecordFile(d));
            Notice("Download removed.");
        }
        // Downloads stay in a separate, local-only document. The signed-in Silo
        // webview never receives a mapping or a path to the download folder.
        readonly Dictionary<string,string> travelResults=new Dictionary<string,string>();
        Microsoft.Web.WebView2.WinForms.WebView2 travelProbe;
        string TravelProblem(Download d){
            if(d.status=="unavailable")return "Unavailable in Silo";
            if(!d.ready)return "Resume download";
            try{
                var file=new FileInfo(MediaFile(d));
                if(!file.Exists)return "File missing";
                if(file.Length==0 || (d.size>0 && file.Length!=d.size))return "File size changed";
            }catch(IOException){return "Cannot read file";}
            catch(UnauthorizedAccessException){return "Cannot read file";}
            return null;
        }
        async Task CheckTravel(){
            // Use an isolated local document. Never start the normal player, sync
            // progress or hand the connected server a path to the saved media.
            travelResults.Clear();
            var records=Records().ToList();
            int ready=0;
            using(var view=new Microsoft.Web.WebView2.WinForms.WebView2{Size=new Size(1,1),TabStop=false}){
                travelProbe=view;
                Controls.Add(view);view.SendToBack();
                try{
                    await view.EnsureCoreWebView2Async(web.CoreWebView2.Environment);
                    if(view.IsDisposed)return;
                    var core=view.CoreWebView2;
                    core.IsMuted=true;
                    core.Settings.AreHostObjectsAllowed=false;
                    RenderLibrary();
                    core.SetVirtualHostNameToFolderMapping("offline.furrow.invalid",shelf,Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.DenyCors);
                    TaskCompletionSource<string> pending=null;
                    view.Disposed+=delegate{if(pending!=null)pending.TrySetResult("Cancelled");};
                    core.WebMessageReceived+=(s,e)=>{
                        var message=e.TryGetWebMessageAsString();
                        if(message!=null && message.StartsWith(travelResults.Count+":"))
                            pending.TrySetResult(message.Substring(message.IndexOf(':')+1));
                    };
                    foreach(var d in records){
                        if(view.IsDisposed)return;
                        Notice("Travel mode   ·   "+(travelResults.Count+1)+" of "+records.Count+"   ·   "+d.title);
                        var result=TravelProblem(d);
                        if(result==null){
                            pending=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                            core.NavigateToString(@"<!doctype html><video muted preload=auto></video><script>
                                const v=document.querySelector('video'),send=x=>chrome.webview.postMessage('"+travelResults.Count+@":'+x);
                                v.onloadeddata=()=>send(v.videoWidth?'Video ready':'No video track');
                                v.onerror=()=>send('Cannot play locally');
                                v.src='https://offline.furrow.invalid/"+Hash(d.id)+@".mkv';
                            </script>");
                            var completed=await Task.WhenAny(pending.Task,Task.Delay(10000));
                            if(view.IsDisposed)return;
                            result=completed==pending.Task?await pending.Task:"Check timed out";
                        }
                        travelResults[d.id]=result;
                        if(result=="Video ready")ready++;
                    }
                    Notice("Travel mode   ·   "+ready+" of "+records.Count+" videos ready   ·   Checked file size and first frame");
                }finally{travelProbe=null;}
            }
        }
        Download NextLocal(Download current){
            if(!desktopPrefs.autoplay || !Episode(current.item))return null;
            var candidates=Records().Where(d=>d.ready && d.status!="unavailable" && Episode(d.item) &&
                d.id!=current.id && File.Exists(MediaFile(d)));
            if(current.series!=null && current.season.HasValue && current.episode.HasValue)
                return candidates.FirstOrDefault(d=>d.series==current.series && d.season==current.season && d.episode==current.episode+1);
            // Older downloads stored only the formatted show and episode title.
            var match=System.Text.RegularExpressions.Regex.Match(current.title??"", @"^(.+ · S\d+ E)(\d+) · ");
            int number;
            if(!match.Success || !int.TryParse(match.Groups[2].Value,out number))return null;
            var prefix=match.Groups[1].Value+(number+1)+" · ";
            var matches=candidates.Where(d=>d.title!=null && d.title.StartsWith(prefix,StringComparison.Ordinal)).Take(2).ToArray();
            return matches.Length==1?matches[0]:null;
        }
        async void PlayLocal(Download d){
            if(localView!=null || relocating || travelProbe!=null || (working && transfer==null))return;
            if(!offlineSleep || !Episode(d.item))CancelEpisodeSleep();
            localItem=d.item;
            miniButton.Visible=true;
            var view=localView=new Microsoft.Web.WebView2.WinForms.WebView2{Dock=DockStyle.Fill,DefaultBackgroundColor=BackColor};
            Controls.Add(view);view.BringToFront();
            try{
                await view.EnsureCoreWebView2Async(web.CoreWebView2.Environment);
                if(localView!=view)return;
                var core=view.CoreWebView2;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                core.NewWindowRequested+=(sender,e)=>e.Handled=true;
                bool loading=true;
                core.NavigationStarting+=(sender,e)=>{
                    e.Cancel=!loading || !(e.Uri=="about:blank"||e.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase));
                    loading=false;
                };
                // This page holds only Furrow's player. Night sound needs to read the audio.
                core.SetVirtualHostNameToFolderMapping("offline.furrow.invalid",shelf,Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
                var lastSave=DateTime.MinValue;
                core.WebMessageReceived+=(sender,e)=>{
                    if(view!=localView)return;
                    var message=e.TryGetWebMessageAsString();
                    if(message=="back"||message=="ended"){BeginInvoke(new Action(async ()=>{
                        if(view!=localView)return;
                        if(message=="back"){CloseLocal();return;}
                        EpisodeFinished(d.item,true);
                        if(IsDisposed || view!=localView)return;
                        // Keep the original video element and its audio settings and playback permission.
                        try{
                            var next=NextLocal(d);
                            if(next==null){CloseLocal();return;}
                            SaveLocal(d);
                            d=next;localItem=d.item;lastSave=DateTime.MinValue;
                            await view.ExecuteScriptAsync(LocalSource(d));
                        }catch(Exception ex){
                            if(view==localView){CloseLocal(false);RenderLibrary();Notice("Could not start the next download.");Log(ex.GetType().Name);}
                        }
                    }));return;}
                    if(message=="error"){CloseLocal(false);RenderLibrary();Notice("WebView2 cannot play this file. Use Silo online for server conversion.");return;}
                    if(LocalChoice(d,message))return;
                    var values=json.Deserialize<double[]>(message);
                    if(values==null||values.Length!=3||values[1]<=0)return;
                    d.seconds=values[0];d.duration=values[1];d.updated=DateTime.UtcNow.ToString("o");
                    if(offlineSleep && episodesLeft>0)Countdown((d.duration-d.seconds)/(desktopPrefs.offlineRate>0?desktopPrefs.offlineRate:1));
                    ShowProgress(d.seconds,d.duration,values[2]==1,false);
                    if((DateTime.UtcNow-lastSave).TotalSeconds>=5){SaveLocal(d);lastSave=DateTime.UtcNow;}
                };
                view.Disposed+=delegate{if(d.updated!=null)SaveLocal(d);};
                view.KeyDown+=(sender,e)=>{if(InputShortcut(e.KeyData))e.SuppressKeyPress=true;};
                if(watchPage==null)BeginCinema();
                if(d.hdr && EnableHdr()){await Task.Delay(1200);if(localView!=view)return;}
                core.NavigateToString(Resource("LocalPlayer",false).Replace("@BASE@",Palette.Base).Replace("@PANEL@",Palette.Panel)
                    .Replace("@TEXT@",Palette.Text).Replace("@KEY@",Palette.Primary).Replace("@NIGHT@",Resource("Night",false)).Replace("@LOAD@",LocalSource(d)));
                view.Focus();
            }catch(Exception ex){if(localView==view){CloseLocal(false);RenderLibrary();Notice("Could not open download.");Log("Offline player: "+ex);}}
        }
        void LocalAction(string action){
            var view=localView;
            if(view==null||view.CoreWebView2==null)return;
            var script=action=="accept"?"accept()":action=="subs"?"cycleSubs()":action=="toggle"?"v.paused?v.play():v.pause()":action=="rewind"||action=="left"?"v.currentTime-=10":
                action=="next"?"nextNow()":action=="forward"||action=="right"?"v.currentTime+=10":
                action=="louder"||action=="quieter"||action=="up"||action=="down"?"v.volume=Math.max(0,Math.min(1,v.volume"+(action=="louder"||action=="up"?"+":"-")+".05));v.muted=false":"";
            if(script!="")view.ExecuteScriptAsync(script);
        }
        void SaveLocal(Download d){
            try{UpdateRecord(d,x=>{x.seconds=d.seconds;x.duration=d.duration;x.updated=d.updated;});}catch(IOException){Notice("Could not save progress.");}
        }
        void CloseLocal(bool sync=true){
            var view=localView;if(view==null)return;
            keepWatching.Hide();
            ExitMini();
            localItem=null;
            localView=null;view.Dispose();
            miniButton.Visible=CanMini;
            if(watchPage==null)EndCinema();
            if(sync&&downloadPanel!=null){RenderLibrary();if(ownerKey!="")Work(RefreshDownloads);}
        }
    }
}

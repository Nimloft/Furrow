using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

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
            public string validator {get;set;}
            public string updated {get;set;}
            public double seconds {get;set;}
            public double duration {get;set;}
            public long size {get;set;}
            public int revision {get;set;}
            public string smart {get;set;}
            public bool createdHere {get;set;}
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
            public string validator {get;set;}
            public long size {get;set;}
            public int revision {get;set;}
            public string series {get;set;}
            public string title {get;set;}
            public string[] watched {get;set;}
            public long[] sizes {get;set;}
            public string[] episodes {get;set;}
            public Download[] rows {get;set;}
        }
        Panel downloadPanel;
        FlowLayoutPanel library;
        Label transferStatus;
        Download localMovie,transfer;
        bool working,pausedTransfer;
        string ownerKey="",shelf="";
        int checkpoint;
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
        IEnumerable<Download> Records(){
            if(!Directory.Exists(shelf))yield break;
            foreach(var path in Directory.GetFiles(shelf,"*.json")){
                Download d;
                try{d=json.Deserialize<Download>(File.ReadAllText(path));}
                catch(Exception){continue;}
                if(d!=null && !string.IsNullOrEmpty(d.id) && path==RecordFile(d))yield return d;
            }
        }
        async Task<string> CurrentScope(){
            if(!web.Visible || web.CoreWebView2==null || !SameOrigin(server,new Uri(web.CoreWebView2.Source)))return "";
            var raw=await web.ExecuteScriptAsync("window.frOffline?.scope()||''");
            return json.Deserialize<string>(raw)??"";
        }
        async Task<int> BeginRequest(string op,object args){
            if(ownerKey=="" || ownerKey!=await CurrentScope())throw new Exception("Select your Silo profile and reopen Downloads.");
            var script="window.frOffline.start("+json.Serialize(op)+",Object.assign("+json.Serialize(args)+",{scope:"+json.Serialize(ownerKey)+"}))";
            int ticket;
            if(!int.TryParse(await web.ExecuteScriptAsync(script),out ticket))throw new Exception("Downloads are unavailable on this page.");
            return ticket;
        }
        async Task<string> Receive(int ticket){
            var end=DateTime.UtcNow.AddSeconds(60);
            while(!IsDisposed && !pausedTransfer && DateTime.UtcNow<end){
                var result=await web.ExecuteScriptAsync("window.frOffline?.read("+ticket+")");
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
        async Task<Reply> Request(string op,object args){
            return json.Deserialize<Reply>(await Receive(await BeginRequest(op,args)));
        }
        void Notice(string message){
            if(downloadPanel!=null)transferStatus.Text=message;
        }
        async Task Transfer(Download d){
            transfer=d;
            var path=MediaFile(d);
            long start=File.Exists(path+".part")?new FileInfo(path+".part").Length:0;
            Notice("Preparing  ·  "+d.title);
            RenderLibrary();
            int ticket;
            Reply meta;
            for(;;){
                ticket=await BeginRequest("begin",new {d.id,d.file,start,d.validator});
                meta=json.Deserialize<Reply>(await Receive(ticket));
                if(!meta.waiting)break;
                await Task.Delay(3000);
                if(pausedTransfer)throw new Exception("Paused.");
            }
            d.size=meta.size;d.validator=meta.validator;d.revision=meta.revision;
            if(!meta.resume)start=0;
            long allowance=d.smart==null?long.MaxValue:SmartFree(d.id);
            if(d.size>allowance || start>allowance)throw new Exception("Smart Downloads storage limit reached.");
            if(d.size-start>new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace)throw new Exception("Not enough free space on this drive.");
            using(var output=new FileStream(path+".part",start>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,65536,true)){
                if(output.Length!=start)throw new Exception("Partial file changed.");
                SaveRecord(d);
                var clock=System.Diagnostics.Stopwatch.StartNew();
                for(;;){
                    var raw=await Receive(ticket);
                    // Decode off the UI thread while the page reads the next block.
                    var block=await Task.Run(()=>DecodeBlock(raw));
                    var bytes=block.Item1;
                    if(bytes.Length>allowance-output.Length)throw new Exception("Smart Downloads storage limit reached.");
                    await output.WriteAsync(bytes,0,bytes.Length);
                    Notice(d.title+"   ·   "+(output.Length/1048576)+" MB"+(d.size>0?"   ·   "+(output.Length*100/d.size)+"%":""));
                    if(block.Item2)break;
                }
                if(output.Length==0 || d.size>0 && output.Length!=d.size)throw new Exception("Transfer incomplete. Choose Resume.");
                // Throughput for this session of the transfer, so block size and
                // polling changes can be judged on real files.
                var moved=output.Length-start;
                Log("Download finished: "+(moved/1048576)+" MB in "+clock.Elapsed.TotalSeconds.ToString("0.0")+" s ("+
                    (clock.Elapsed.TotalSeconds>0?(moved/1048576.0/clock.Elapsed.TotalSeconds).ToString("0.0"):"-")+" MB/s)"+(start>0?", resumed":""));
            }
            d.size=new FileInfo(path+".part").Length;
            File.Move(path+".part",path);
            d.ready=true;SaveRecord(d);
            await Request("complete",new {d.id,d.revision});
            Notice("Available offline  ·  "+d.title);
        }
        bool ConfirmDownload(string prompt,string title){
#if SMOKE
            if(server==null || !server.IsLoopback || !testAnswers.Any())throw new InvalidOperationException("Unexpected confirmation: "+title);
            return testAnswers.Dequeue();
#else
            return MessageBox.Show(this,prompt,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
#endif
        }
        async Task QueueSeason(string item){
            var episodes=(await Request("season",new {item})).episodes;
            if(!ConfirmDownload("Download "+episodes.Length+" episodes in original quality? Existing downloads will be kept.","Download season"))return;
            foreach(var episodeId in episodes){
                if(pausedTransfer)return;
                await QueueMovie(episodeId);
            }
            Notice("Season available offline.");
        }
        async Task QueueMovie(string item,string series=null){
            var d=json.Deserialize<Download>(await Receive(await BeginRequest("add",new {item})));
            if(string.IsNullOrEmpty(d.id)||string.IsNullOrEmpty(d.file))throw new Exception("Missing download receipt.");
            var existing=Records().FirstOrDefault(x=>x.id==d.id);
            d.smart=series;
            if(existing!=null){
                if(series!=null && existing.smart!=series)return;
                if(series==null && existing.smart!=null){existing.smart=null;SaveRecord(existing);}
                if(existing.ready && File.Exists(MediaFile(existing))){Notice("Already downloaded.");return;}
                d=existing;d.ready=false;
            }
            SaveRecord(d);
            await Transfer(d);
        }
        async Task Reconcile(){
            var rows=Records().ToList();
            if(ownerKey=="" || rows.Count==0)return;
            var registry=await Request("list",new {});
            foreach(var d in rows){
                var current=registry.rows.FirstOrDefault(x=>x.id==d.id && x.file==d.file);
                if(current==null || current.status=="revoked" || current.status=="cancelled" || current.status=="failed"){
                    d.status="unavailable";SaveRecord(d);continue;
                }
                d.status=current.status;SaveRecord(d);
                if(d.ready && current.status=="downloading")await Request("complete",new {d.id,current.revision});
                if(d.updated!=null){
                    await Request("sync",new {progress=new {media_item_id=d.item,position_ms=(long)(d.seconds*1000),
                        duration_ms=(long)(d.duration*1000),updated_at=d.updated}});
                    d.updated=null;SaveRecord(d);
                }
            }
        }
        sealed class Follow {
            public string series {get;set;}
            public string title {get;set;}
            public string item {get;set;}
        }
        sealed class SmartSettings {
            public int limit {get;set;}
            public bool paused {get;set;}
            public List<Follow> shows {get;set;}
            public SmartSettings(){limit=20;shows=new List<Follow>();}
        }
        bool smartRunning,checkingSmart;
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
                if(checkingSmart || downloadPanel!=null || working || !web.Visible || watchPage!=null || surface!=null)return;
                checkingSmart=true;
                try{
                    string scope=await CurrentScope();
                    if(IsDisposed || scope=="" || downloadPanel!=null || working || watchPage!=null || !web.Visible)return;
                    var path=Path.Combine(home,"Downloads",Hash(scope));
                    if(!File.Exists(Path.Combine(path,"smart.settings")))return;
                    shelf=path;ownerKey=scope;
                    var settings=ReadSmart();
                    if(!settings.paused && settings.shows.Count>0)Work(RefreshDownloads);
                }catch(InvalidOperationException){}
                finally{checkingSmart=false;timer.Interval=300000;}
            };
            FormClosed+=delegate{timer.Dispose();};
            timer.Start();
        }
        async Task RefreshDownloads(){
            await Reconcile();
            if(ownerKey=="" || pausedTransfer)return;
            var config=ReadSmart();
            if(config.paused || config.shows.Count==0)return;
            smartRunning=true;
            try{
                RenderLibrary();
                foreach(var show in config.shows){
                    if(pausedTransfer)return;
                    Notice("Checking  ·  "+show.title);
                    var plan=await Request("smart",new {show.item});
                    if(plan.series!=show.series)continue;
                    foreach(var d in Records().Where(x=>x.smart==show.series && x.updated==null && plan.watched.Contains(x.item)).ToList()){
                        if(pausedTransfer || ownerKey!=await CurrentScope())return;
                        await DeleteDownload(d);
                    }
                    for(int i=0;i<plan.episodes.Length;i++){
                        if(pausedTransfer)return;
                        var item=plan.episodes[i];
                        var saved=Records().FirstOrDefault(x=>x.item==item);
                        if(saved!=null && (saved.smart!=show.series || saved.ready || saved.status=="unavailable"))continue;
                        if(plan.sizes[i]>SmartFree(saved==null?null:saved.id)){
                            Notice("Smart Downloads storage limit reached. Increase the limit or remove a download.");return;
                        }
                        await QueueMovie(item,show.series);
                    }
                }
                Notice("Smart Downloads up to date.");
            }finally{smartRunning=false;}
        }
        async Task FollowShow(string item){
            var plan=await Request("smart",new {item});
            var settings=ReadSmart();
            if(settings.shows.Any(x=>x.series==plan.series)){Notice("Already following "+plan.title);return;}
            if(!ConfirmDownload("Keep the next three unwatched episodes of "+plan.title+" from this episode onward? Furrow downloads originals while open, including on metered connections, and removes watched Smart copies. Limit for all followed shows is "+settings.limit+" GiB.",
                "Smart Downloads"))return;
            settings.shows.Add(new Follow{series=plan.series,title=plan.title,item=item});
            WriteSmart(settings);
            await RefreshDownloads();
        }
        void SmartButtons(string item){
            var settings=ReadSmart();
            if(item!=null && (item.StartsWith("episode:")||item.StartsWith("episode-")))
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
            foreach(var follow in settings.shows){
                bar=new FlowLayoutPanel{AutoSize=true};
                bar.Controls.Add(ShelfButton("Stop following   ·   "+follow.title,()=>{
                    settings.shows.Remove(follow);WriteSmart(settings);
                    foreach(var d in Records().Where(x=>x.smart==follow.series)){d.smart=null;SaveRecord(d);}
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
                if(!IsDisposed && web.CoreWebView2!=null)PauseDownload();
            }finally{working=false;transfer=null;if(!IsDisposed)RenderLibrary();}
        }
        void PauseDownload(){
            pausedTransfer=true;
            if(web.CoreWebView2!=null)web.CoreWebView2.ExecuteScriptAsync("window.frOffline?.cancel()");
        }
        Button ShelfButton(string text,Action run,bool primary=false){
            var b=new ActionButton{Text=text,AutoSize=true,FlatStyle=FlatStyle.Flat,Padding=new Padding(12,6,12,6),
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
        void RefreshShelfTheme(){
            downloadPanel.BackColor=BackColor;downloadPanel.ForeColor=ForeColor;
            transferStatus.ForeColor=RGB(Palette.Muted);
            transferStatus.BackColor=library.BackColor=shelfHead.BackColor=BackColor;
            shelfSettings.Text=showSmart?"Saved titles":"Smart Downloads";
            StyleAction(shelfBack,false);StyleAction(shelfSettings,showSmart);
            LayOutShelf();
            shelfHead.Invalidate();RenderLibrary();
        }
        void LayOutShelf(){
            if(downloadPanel==null)return;
            int w=downloadPanel.ClientSize.Width,h=downloadPanel.ClientSize.Height;
            int gutter=Math.Max(24,Math.Min(110,w/16));
            shelfHead.Height=Math.Max(128,Math.Min(380,h/3));
            shelfBack.Location=new Point(gutter,16);
            shelfSettings.Location=new Point(w-gutter-shelfSettings.Width,16);
            transferStatus.Padding=new Padding(gutter,0,gutter,0);
            transferStatus.Height=h<500?40:58;
            library.Padding=new Padding(gutter,0,gutter,28);
        }
        void DrawShelfHead(object sender,PaintEventArgs e){
            var g=e.Graphics;
            int h=shelfHead.Height,x=library.Padding.Left,w=shelfHead.Width;
            Landscape(g,shelfHead.ClientRectangle);
            int size=Math.Min(62,Math.Max(25,h/5));
            Ink(g,showSmart?"Smart Downloads":"Downloads",new Rectangle(x,h-size-46,w-x*2,size+20),DisplayFace,size,ForeColor,true);
            if(h>=150){
                string text=savedCount+" saved   ·   "+Storage(savedBytes)+" on this PC";
                Ink(g,text,new Rectangle(x,h-34,w-x*2,30),"Segoe UI",17,RGB(Palette.Primary),true);
            }
        }
        void DrawEmpty(object sender,PaintEventArgs e){
            var view=(Panel)sender;
            var g=e.Graphics;
            int x=Math.Min(52,view.Width/15),middle=view.Height/2;
            int size=Math.Min(38,view.Width/19);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using(var fill=new SolidBrush(view.BackColor))
            using(var border=new Pen(RGB(Palette.Edge),2))
            using(var shape=Shape(new Rectangle(1,1,view.Width-3,view.Height-3),Corner)){g.FillPath(fill,shape);g.DrawPath(border,shape);}
            Ink(g,"OFFLINE LIBRARY",new Rectangle(x,middle-92,view.Width-x*2,26),"Segoe UI",14,RGB(Palette.Primary),true);
            Ink(g,"Nothing saved yet",new Rectangle(x,middle-60,view.Width-x*2,54),DisplayFace,size,ForeColor,true);
            if(view.Width>780){
                int cx=view.Width*4/5;
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var pen=new Pen(RGB(Palette.Primary),6))
                using(var fill=new SolidBrush(RGB(Palette.Raised))){
                    g.FillEllipse(fill,cx-78,middle-78,156,156);
                    g.DrawLine(pen,cx,middle-38,cx,middle+14);
                    g.DrawLines(pen,new[]{new Point(cx-21,middle-6),new Point(cx,middle+15),new Point(cx+21,middle-6)});
                    g.DrawLine(pen,cx-32,middle+35,cx+32,middle+35);
                }
            }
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
                Ink(g,"Open an episode and press Ctrl+D to follow it.",new Rectangle(26,124,w,26),"Segoe UI",16,RGB(Palette.Muted));
            };
            library.Controls.Add(info);
        }
        void CloseDownloads(){
            if(downloadPanel==null)return;
            downloadPanel.Dispose();downloadPanel=null;
            if(setup.Visible){AcceptButton=connect;address.Focus();}else web.Focus();
        }
        async void ShowDownloads(){
            if(surface!=null || downloadPanel!=null)return;
            CloseKeyboard();
            AcceptButton=null;
            if(web.Visible)WebAction("pause");
            showSmart=false;savedCount=0;savedBytes=0;
            downloadPanel=new CanvasPanel{Dock=DockStyle.Fill,BackColor=BackColor};
            library=new BufferedFlow{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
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
            Controls.Add(downloadPanel);downloadPanel.BringToFront();LayOutShelf();shelfBack.Focus();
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
                    shelf="";Notice("Select a profile in Silo to use Downloads.");return;
                }
                shelf=Path.Combine(home,"Downloads",key);
                Directory.CreateDirectory(shelf);
                if(scope!="")File.WriteAllLines(last,new[]{Hash(server.AbsoluteUri),key});
                Notice(scope==""?"Offline  ·  Last active download profile":"Original quality    ·    Saved on this PC");
                Work(RefreshDownloads);
            }catch(Exception ex){Notice(ex.Message);}
        }
        void RenderLibrary(){
            if(downloadPanel==null)return;
            var scroll=library.AutoScrollPosition;
            library.SuspendLayout();
            try{PopulateLibrary();}
            finally{
                library.ResumeLayout();
                if(scroll.Y<0)library.AutoScrollPosition=new Point(0,-scroll.Y);
            }
        }
        void PopulateLibrary(){
            while(library.Controls.Count>0)library.Controls[library.Controls.Count-1].Dispose();
            var records=Records().OrderByDescending(x=>x.ready).ThenBy(x=>x.title).ToList();
            savedCount=records.Count(x=>x.ready);
            savedBytes=records.Where(x=>x.ready).Sum(x=>x.size);
            shelfSettings.Visible=ownerKey!="" && shelf!="";
            shelfSettings.Enabled=!working;
            shelfHead.Invalidate();
            int width=Math.Max(395,downloadPanel.ClientSize.Width-library.Padding.Horizontal-28);
            if(showSmart && shelfSettings.Visible && !working){
                SmartSummary(width);
                SmartButtons(CurrentItem());
                return;
            }
            if(working && (transfer!=null || smartRunning))library.Controls.Add(ShelfButton("Pause download",delegate{
                if(smartRunning){var settings=ReadSmart();settings.paused=true;WriteSmart(settings);}
                PauseDownload();
            }));
            var item=ownerKey==""?null:CurrentItem();
            if(!working && item!=null)library.Controls.Add(ShelfButton("Download current title   ·   Original quality",()=>Work(()=>QueueMovie(item)),true));
            if(!working && item!=null && (item.StartsWith("episode:") || item.StartsWith("episode-")))library.Controls.Add(ShelfButton("Download whole season",()=>Work(()=>QueueSeason(item))));
            if(!working && item!=null && (item.StartsWith("episode:") || item.StartsWith("episode-")))
                library.Controls.Add(ShelfButton("Follow with Smart Downloads",()=>Work(()=>FollowShow(item))));
            if(!working && records.Count==0){
                bool split=width>1330 && ownerKey!="" && item==null;
                int full=width;
                if(split)width=width*61/100;
                int actions=library.Controls.Cast<Control>().Sum(c=>c.GetPreferredSize(Size.Empty).Height+c.Margin.Vertical);
                var empty=new CanvasPanel{Width=width,Height=Math.Max(260,Math.Min(435,library.Height-actions-library.Padding.Vertical-30)),BackColor=RGB(Palette.Panel),Margin=new Padding(0,16,0,0)};
                int left=Math.Min(52,width/15);
                empty.Paint+=DrawEmpty;
                empty.Controls.Add(new Label{Text=ownerKey==""?"Reconnect to Silo to save a title for offline playback.":"Open a film or episode, then press Ctrl+D to save it here.",
                    ForeColor=RGB(Palette.Muted),Left=left,Top=empty.Height/2,Width=width>780?width*2/3:width-left*2,Height=48});
                var browse=ShelfButton(setup.Visible?"Return to setup":"Return to library",CloseDownloads,true);
                browse.Location=new Point(left,empty.Height/2+53);
                empty.Controls.Add(browse);
                if(split){
                    var pair=new FlowLayoutPanel{Width=full,Height=empty.Height+24,WrapContents=false,Margin=Padding.Empty};
                    library.Controls.Add(pair);
                    pair.Controls.Add(empty);
                    var smart=new CanvasPanel{Width=full-width-24,Height=empty.Height,Margin=new Padding(24,16,0,0),BackColor=RGB(Palette.Raised)};
                    var config=ReadSmart();
                    int middle=smart.Height/2;
                    smart.Paint+=(sender,e)=>{
                        var g=e.Graphics;
                        int w=smart.Width-left*2;
                        Ink(g,"SMART DOWNLOADS",new Rectangle(left,middle-92,w,26),"Segoe UI",14,RGB(Palette.Primary),true);
                        Ink(g,config.shows.Count+" shows followed",new Rectangle(left,middle-60,w,54),DisplayFace,Math.Min(36,w/14),ForeColor,true);
                        Ink(g,"Up to 3 episodes per show   ·   "+config.limit+" GiB limit",new Rectangle(left,middle,w,28),"Segoe UI",17,RGB(Palette.Muted));
                    };
                    var manage=ShelfButton("Manage downloads",()=>shelfSettings.PerformClick(),true);
                    manage.Location=new Point(left,middle+53);smart.Controls.Add(manage);
                    pair.Controls.Add(smart);
                }else library.Controls.Add(empty);
            }
            foreach(var d in records){
                var row=new FlowLayoutPanel{Width=width,Height=width<950?158:106,WrapContents=true,BackColor=RGB(Palette.Panel),Padding=new Padding(18,15,12,8),Margin=new Padding(0,8,0,4)};
                int space=width<950?width-55:width-555;
                var details=new CanvasPanel{Width=space,Height=70,AccessibleName=d.title};
                var description=(d.smart==null?"":"Smart  ·  ")+(d.status=="unavailable"?"No longer available":d.ready?"Saved   ·   "+Storage(d.size)+(d.seconds>0?"   ·   "+Stamp(d.seconds):""):"Incomplete");
                details.Controls.Add(new Label{Text=d.title,UseMnemonic=false,AutoEllipsis=true,Font=new Font(Font.FontFamily,13,FontStyle.Bold),Width=space,Height=29});
                details.Controls.Add(new Label{Text=description,ForeColor=RGB(Palette.Muted),Top=32,Width=space,Height=26,AutoEllipsis=true});
                if(d.duration>0)details.Paint+=(sender,e)=>{
                    using(var track=new SolidBrush(RGB(Palette.Edge)))
                    using(var fill=new SolidBrush(RGB(Palette.Primary))){
                        e.Graphics.FillRectangle(track,0,63,space,4);
                        e.Graphics.FillRectangle(fill,0,63,(int)(space*Math.Min(1,d.seconds/d.duration)),4);
                    }
                };
                row.Controls.Add(details);
                if(!working){
                    if(d.ready && File.Exists(MediaFile(d)) && d.status!="unavailable")row.Controls.Add(ShelfButton(d.seconds>0 && (d.duration<=0 || d.seconds<d.duration-1)?"Resume":"Play",()=>PlayLocal(d),true));
                    else if(!d.ready && ownerKey!="" && d.status!="unavailable")row.Controls.Add(ShelfButton("Resume download",()=>Work(()=>Transfer(d))));
                    if(d.smart!=null)row.Controls.Add(ShelfButton("Keep",()=>{d.smart=null;SaveRecord(d);RenderLibrary();}));
                    row.Controls.Add(ShelfButton("Remove",()=>RemoveLocal(d)));
                }
                library.Controls.Add(row);
            }
        }
        void RemoveLocal(Download d){
            if(!ConfirmDownload((ownerKey!=""?"Remove this download from this PC and its Silo download list?":"Remove this download from this PC?")+"\n"+d.title,"Furrow"))return;
            Work(()=>DeleteDownload(d));
        }
        async Task DeleteDownload(Download d){
            if(ownerKey!="" && d.status!="unavailable" && (d.smart==null || d.createdHere))await Request("remove",new {d.id});
            File.Delete(MediaFile(d));
            File.Delete(MediaFile(d)+".part");
            File.Delete(RecordFile(d));
            Notice("Download removed.");
        }
        void PlayLocal(Download d){
            localMovie=d;title=d.title;episode="";hasNext=false;introStart=introEnd=credits=offset=0;position=d.duration>0 && d.seconds>=d.duration-1?0:d.seconds;
            checkpoint=0;
            try{StartPlayer(MediaFile(d));}
            catch(Exception){StopPlayer(false);Notice("Could not play this download.");}
        }
        void SaveLocal(bool ended){
            if(localMovie==null || mpv==IntPtr.Zero || Number("duration")<=0)return;
            localMovie.duration=Number("duration");
            localMovie.seconds=ended?localMovie.duration:Math.Max(0,Number("time-pos"));
            localMovie.updated=DateTime.UtcNow.ToString("o");
            try{SaveRecord(localMovie);}catch(IOException){Notice("Could not save progress.");}
        }
    }
}

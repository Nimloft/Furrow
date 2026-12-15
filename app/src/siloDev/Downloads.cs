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
        void SaveRecord(Download d){
            var path=RecordFile(d);
            File.WriteAllText(path+".new",json.Serialize(d));
            if(File.Exists(path))File.Replace(path+".new",path,null);
            else File.Move(path+".new",path);
        }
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
                await Task.Delay(35);
            }
            throw new Exception(pausedTransfer?"Paused. Choose Resume to continue.":"Transfer timed out. Choose Resume to continue.");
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
            if(d.size-start>new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace)throw new Exception("Not enough free space on this drive.");
            using(var output=new FileStream(path+".part",start>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,65536,true)){
                if(output.Length!=start)throw new Exception("Partial file changed.");
                SaveRecord(d);
                for(;;){
                    var data=json.Deserialize<Reply>(await Receive(ticket));
                    var bytes=Convert.FromBase64String(data.block);
                    await output.WriteAsync(bytes,0,bytes.Length);
                    Notice(d.title+"   ·   "+(output.Length/1048576)+" MB"+(d.size>0?"   ·   "+(output.Length*100/d.size)+"%":""));
                    if(data.done)break;
                }
                if(output.Length==0 || d.size>0 && output.Length!=d.size)throw new Exception("Transfer incomplete. Choose Resume.");
            }
            File.Move(path+".part",path);
            d.ready=true;SaveRecord(d);
            await Request("complete",new {d.id,d.revision});
            Notice("Available offline  ·  "+d.title);
        }
        async Task QueueSeason(string item){
            var episodes=(await Request("season",new {item})).episodes;
            if(MessageBox.Show(this,"Download "+episodes.Length+" episodes in original quality? Existing downloads will be kept.","Download season",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            foreach(var episodeId in episodes){
                if(pausedTransfer)return;
                await QueueMovie(episodeId);
            }
            Notice("Season available offline.");
        }
        async Task QueueMovie(string item){
            var d=json.Deserialize<Download>(await Receive(await BeginRequest("add",new {item})));
            if(string.IsNullOrEmpty(d.id)||string.IsNullOrEmpty(d.file))throw new Exception("Missing download receipt.");
            var existing=Records().FirstOrDefault(x=>x.id==d.id);
            if(existing!=null){
                if(existing.ready && File.Exists(MediaFile(existing))){Notice("Already downloaded.");return;}
                d=existing;d.ready=false;
            }
            SaveRecord(d);
            await Transfer(d);
        }
        async Task Reconcile(){
            var rows=Records().ToList();
            if(rows.Count==0 || ownerKey=="")return;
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
        async void Work(Func<Task> job){
            if(working)return;
            working=true;pausedTransfer=false;
            try{RenderLibrary();await job();}
            catch(Exception e){
                Notice(e.Message);
                if(!IsDisposed && web.CoreWebView2!=null)PauseDownload();
            }finally{working=false;transfer=null;if(!IsDisposed)RenderLibrary();}
        }
        void PauseDownload(){
            pausedTransfer=true;
            if(web.CoreWebView2!=null)web.CoreWebView2.ExecuteScriptAsync("window.frOffline?.cancel()");
        }
        Button ShelfButton(string text,Action run,bool primary=false){
            var b=new Button{Text=text,AutoSize=true,FlatStyle=FlatStyle.Flat,Padding=new Padding(12,6,12,6),
                BackColor=RGB(primary?Palette.Primary:Palette.Raised),ForeColor=RGB(primary?Palette.Ink:Palette.Text)};
            b.FlatAppearance.BorderSize=0;b.Click+=delegate{run();};return b;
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
            downloadPanel=new Panel{Dock=DockStyle.Fill,BackColor=BackColor,Padding=new Padding(28)};
            library=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
            transferStatus=new Label{Dock=DockStyle.Top,Height=60,ForeColor=RGB(Palette.Muted),Text="Checking downloads…",AutoEllipsis=true};
            var head=new FlowLayoutPanel{Dock=DockStyle.Top,Height=76};
            head.Controls.Add(ShelfButton("←  Back",CloseDownloads));
            head.Controls.Add(new Label{Text="Downloads",AutoSize=true,Padding=new Padding(16,0,0,0),Font=new Font(Font.FontFamily,24,FontStyle.Bold)});
            downloadPanel.Controls.AddRange(new Control[]{library,transferStatus,head});
            Controls.Add(downloadPanel);downloadPanel.BringToFront();head.Controls[0].Focus();
            if(working){RenderLibrary();return;}
            try{
                var scope=await CurrentScope();
                if(downloadPanel==null)return;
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
                Notice(scope==""?"Offline  ·  Last active download profile":"Open a film or episode and press Ctrl+D to save it here.");
                Work(Reconcile);
            }catch(Exception ex){Notice(ex.Message);}
        }
        void RenderLibrary(){
            if(downloadPanel==null)return;
            library.SuspendLayout();
            while(library.Controls.Count>0)library.Controls[0].Dispose();
            if(transfer!=null)library.Controls.Add(ShelfButton("Pause download",PauseDownload));
            var item=ownerKey==""?null:CurrentItem();
            if(!working && item!=null)library.Controls.Add(ShelfButton("Download current title   ·   Original quality",()=>Work(()=>QueueMovie(item)),true));
            if(!working && item!=null && (item.StartsWith("episode:") || item.StartsWith("episode-")))library.Controls.Add(ShelfButton("Download whole season",()=>Work(()=>QueueSeason(item))));
            foreach(var d in Records()){
                var row=new FlowLayoutPanel{AutoSize=true,BackColor=RGB(Palette.Panel),Padding=new Padding(12),Margin=new Padding(3,12,3,0)};
                row.Controls.Add(new Label{Width=Math.Min(500,Math.Max(190,ClientSize.Width-470)),Height=58,AutoEllipsis=true,
                    Text=d.title+"\n"+(d.status=="unavailable"?"No longer available":d.ready?"Saved   ·   "+(d.size/1048576)+" MB"+(d.seconds>0?"   ·   "+Stamp(d.seconds):""):"Incomplete")});
                if(!working){
                    if(d.ready && File.Exists(MediaFile(d)) && d.status!="unavailable")row.Controls.Add(ShelfButton(d.seconds>0 && (d.duration<=0 || d.seconds<d.duration-1)?"Resume":"Play",()=>PlayLocal(d),true));
                    else if(!d.ready && ownerKey!="" && d.status!="unavailable")row.Controls.Add(ShelfButton("Resume download",()=>Work(()=>Transfer(d))));
                    row.Controls.Add(ShelfButton("Remove",()=>RemoveLocal(d)));
                }
                library.Controls.Add(row);
            }
            library.ResumeLayout();
        }
        void RemoveLocal(Download d){
            if(MessageBox.Show(this,(ownerKey!=""?"Remove this download from this PC and its Silo download list?":"Remove this download from this PC?")+"\n"+d.title,"Furrow",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            Work(()=>DeleteDownload(d));
        }
        async Task DeleteDownload(Download d){
            if(ownerKey!="" && d.status!="unavailable")await Request("remove",new {d.id});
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

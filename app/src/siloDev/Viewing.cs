using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // What is playing now, viewing history on this PC, and the taskbar jump list.
    internal sealed partial class Furrow {
        internal sealed class ViewedDay {
            public string day {get;set;}
            public string profile {get;set;}
            public string item {get;set;}
            public string title {get;set;}
            public string series {get;set;}
            public double seconds {get;set;}
        }
        sealed class ViewingFile {
            public List<ViewedDay> days {get;set;}
            // Offline playback knows only its folder. Remember whose it is.
            public Dictionary<string,string> shelves {get;set;}
            public string profile {get;set;}
            public string lastItem {get;set;}
            public string lastTitle {get;set;}
            public string lastServer {get;set;}
            public bool lastDone {get;set;}
        }
        string ViewingPath {get{return Path.Combine(home,"viewing.json");}}
        ViewingFile viewing;
        ViewingFile Viewing {get{
            if(viewing!=null)return viewing;
            try{if(File.Exists(ViewingPath))viewing=json.Deserialize<ViewingFile>(File.ReadAllText(ViewingPath));}
            catch(Exception e){Log("Viewing stats: "+e.Message);}
            viewing=viewing??new ViewingFile();
            viewing.days=(viewing.days??new List<ViewedDay>()).Where(x=>x!=null && x.day!=null && x.item!=null && x.seconds>0).ToList();
            viewing.shelves=viewing.shelves??new Dictionary<string,string>();
            return viewing;
        }}
        string nowItem,nowTitle,nowSeries,nowProfile;
        double nowSeconds,nowDuration;
        bool nowPaused,viewingChanged;
        DateTime viewedAt,describeAfter,viewingSaved=DateTime.UtcNow;

        void Watching(double seconds,double duration,bool paused){
            var item=duration>0?(localView!=null?localItem:CurrentItem()):null;
            if(item==null){nowDuration=nowSeconds=0;if(nowItem!=null){nowItem=null;nowTitle=null;SaveViewing();UpdateJumpList();}return;}
            var now=DateTime.UtcNow;
            if(item!=nowItem){
                nowItem=item;nowTitle=nowSeries=nowProfile=null;viewedAt=now;describeAfter=DateTime.MinValue;
            }
            // One lost request must not leave the whole title out of the stats and media controls.
            if(nowTitle==null && !describing && now>=describeAfter){describeAfter=now.AddSeconds(5);DescribeNow(item);}
            double passed=(now-viewedAt).TotalSeconds;viewedAt=now;
            bool moved=seconds!=nowSeconds;
            nowSeconds=seconds;nowDuration=duration;nowPaused=paused;
            if(paused || !moved || passed<=0 || passed>4 || nowTitle==null || desktopPrefs.noViewing)return;
            var day=DateTime.Now.ToString("yyyy-MM-dd");
            var row=Viewing.days.LastOrDefault(x=>x.item==item && x.day==day && x.profile==nowProfile);
            if(row==null){
                row=new ViewedDay{day=day,item=item,profile=nowProfile};Viewing.days.Add(row);
                if(Viewing.days.Count>20000)Viewing.days.RemoveRange(0,Viewing.days.Count-20000);
            }
            row.title=nowTitle;row.series=nowSeries;row.seconds+=passed;
            Viewing.lastItem=item;Viewing.lastTitle=nowTitle;Viewing.lastServer=Home==null?null:Home.AbsoluteUri;
            Viewing.lastDone=seconds>=duration*.95;viewingChanged=true;
            if((now-viewingSaved).TotalSeconds>60)SaveViewing();
        }
        bool describing;
        async void DescribeNow(string item){
            describing=true;
            try{
                if(localView!=null){
                    var d=Records().FirstOrDefault(x=>x.item==item);if(d==null)return;
                    string known;
                    nowProfile=ownerKey!=""?json.Deserialize<string[]>(ownerKey)[2]:Viewing.shelves.TryGetValue(Path.GetFileName(shelf),out known)?known:"";
                    if(ownerKey!="")RememberShelf(Path.GetFileName(shelf),nowProfile);
                    nowSeries=d.series==null?null:ShowName(d);nowTitle=d.title;
                }else{
                    var scope=await SafeScope();if(scope=="")return;
                    var info=await Ask(scope,"now",new {item});
                    if(IsDisposed || nowItem!=item || localView!=null)return;
                    nowProfile=json.Deserialize<string[]>(scope)[2];
                    nowSeries=string.IsNullOrEmpty(info.series_title)?null:info.series_title;
                    nowTitle=(nowSeries==null?"":nowSeries+" · S"+info.season_number+" E"+info.episode_number+" · ")+info.title;
                    await web.ExecuteScriptAsync("window.frControl?.('now',"+json.Serialize(new {info.title,artist=nowSeries==null?"":nowSeries+" · S"+info.season_number+" E"+info.episode_number,art=info.cover})+")");
                }
                if(!string.IsNullOrEmpty(nowProfile))Viewing.profile=nowProfile;
            }catch(Exception e){if(!IsDisposed)Log("Now playing: "+e.Message);}
            finally{describing=false;}
        }
        void RememberShelf(string key,string profile){
            string known;
            if(Viewing.shelves.TryGetValue(key,out known) && known==profile)return;
            Viewing.shelves[key]=profile;viewingChanged=true;SaveViewing();
        }
        void SaveViewing(){
            viewingSaved=DateTime.UtcNow;
            if(!viewingChanged)return;
            viewingChanged=false;
            try{SaveJson(ViewingPath,Viewing);}
            catch(IOException e){Log("Viewing stats: "+e.Message);}catch(UnauthorizedAccessException e){Log("Viewing stats: "+e.Message);}
        }
        static string Spent(double seconds){
            int minutes=(int)Math.Round(seconds/60);
            return minutes<60?minutes+" min":minutes/60+" h "+minutes%60+" min";
        }
        static string Count(int number,string one){return number+" "+one+(number==1?"":"s");}
        internal static string ViewingSummary(IEnumerable<ViewedDay> rows,string prefix){
            var list=rows.Where(x=>x.day.StartsWith(prefix,StringComparison.Ordinal)).ToList();
            if(list.Count==0)return "Nothing watched in this period.";
            var text=new StringBuilder();
            text.AppendLine(Spent(list.Sum(x=>x.seconds))+" watched on "+Count(list.Select(x=>x.day).Distinct().Count(),"day"));
            text.AppendLine(Count(list.Where(x=>x.series==null).Select(x=>x.item).Distinct().Count(),"film")+"   ·   "+Count(list.Where(x=>x.series!=null).Select(x=>x.item).Distinct().Count(),"episode"));
            var busiest=list.GroupBy(x=>x.day).OrderByDescending(g=>g.Sum(x=>x.seconds)).First();
            text.AppendLine("Most in a day: "+Spent(busiest.Sum(x=>x.seconds))+" on "+DateTime.ParseExact(busiest.Key,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture).ToString("d MMMM"));
            Action<string,IEnumerable<IGrouping<string,ViewedDay>>> top=(name,groups)=>{
                var best=groups.OrderByDescending(g=>g.Sum(x=>x.seconds)).Take(5).ToList();
                if(best.Count==0)return;
                text.AppendLine();text.AppendLine(name);
                foreach(var g in best)text.AppendLine("   "+(g.Last().series??g.Last().title)+"   ·   "+Spent(g.Sum(x=>x.seconds)));
            };
            top("Top shows",list.Where(x=>x.series!=null).GroupBy(x=>x.series));
            top("Top films",list.Where(x=>x.series==null).GroupBy(x=>x.item));
            return text.ToString().TrimEnd();
        }
        // The profile that is open can differ from the one that watched last.
        async void OpenViewing(){
            var scope=await SafeScope();
            if(IsDisposed)return;
            if(scope!="")Viewing.profile=json.Deserialize<string[]>(scope)[2];
            ShowViewing();
        }
        void ShowViewing(){
            SaveViewing();
            var rows=Viewing.days.Where(x=>x.profile==Viewing.profile).ToList();
            var today=DateTime.Now;
            using(var form=new Form{Text="Furrow   /   Viewing stats",StartPosition=FormStartPosition.CenterParent,Font=Font,ClientSize=new Size(520,520)}){
                var content=DialogContent(form);
                var body=new Label{Left=28,Top=78,Width=464,Height=330,UseMnemonic=false,AutoEllipsis=true};
                var periods=new[]{"This month","This year","All time"};
                var prefixes=new[]{today.ToString("yyyy-MM"),today.ToString("yyyy"),""};
                var buttons=new Button[3];
                Action<int> show=null;
                show=n=>{body.Text=ViewingSummary(rows,prefixes[n]);for(int i=0;i<3;i++)StyleAction(buttons[i],i==n);};
                for(int i=0;i<3;i++){
                    int n=i;buttons[i]=ShelfButton(periods[i],()=>show(n));
                    buttons[i].AutoSize=false;buttons[i].Bounds=new Rectangle(28+i*158,22,148,38);content.Controls.Add(buttons[i]);
                }
                var clear=ShelfButton("Delete these stats",()=>{
                    if(DesktopPrompt(form,"Delete this profile's viewing stats from this PC? Silo's own history is not changed.",AppName,true)!=DialogResult.Yes)return;
                    Viewing.days.RemoveAll(x=>x.profile==Viewing.profile);Viewing.lastItem=null;viewingChanged=true;SaveViewing();UpdateJumpList();form.Close();
                });
                clear.AutoSize=false;clear.Bounds=new Rectangle(28,426,200,40);
                content.Controls.AddRange(new Control[]{body,clear});
                show(1);form.ShowDialog(this);
            }
        }

        // The right-click menu on the taskbar button. Each entry starts Furrow with one fixed command.
        static readonly string[] OpenCommands={"continue","downloads","plan"};
        string openCommand;
        DateTime openUntil;
        bool UpdateJumpList(){
            try{
                var list=new List<string[]>();
                if(CanContinue && !desktopPrefs.noViewing){
                    var name=Viewing.lastTitle??"";
                    list.Add(new[]{"Continue "+(name.Length>60?name.Substring(0,59)+"…":name),"Open the last title you watched","--open continue"});
                }
                list.Add(new[]{"Downloads","Open saved titles","--open downloads"});
                list.Add(new[]{"Plan","Tonight's Pick, Finish by and Channels","--open plan"});
                TaskMenu.Apply(list.ToArray());return true;
            }catch(Exception e){Log("Jump list: "+e.Message);return false;}
        }
        bool CanContinue {get{return Viewing.lastItem!=null && Home!=null && Viewing.lastServer==Home.AbsoluteUri;}}
        string PipeName {get{return "Furrow.Open."+Hash(home).Substring(0,24);}}
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
        // Hand the command to a running Furrow. Returns false when there is none.
        static bool HandOver(string pipe,string command){
            try{
                using(var client=new NamedPipeClientStream(".",pipe,PipeDirection.Out)){
                    client.Connect(400);
                    AllowSetForegroundWindow(-1);
                    var bytes=Encoding.ASCII.GetBytes(command+"\n");client.Write(bytes,0,bytes.Length);client.Flush();
                    return true;
                }
            }catch(TimeoutException){return false;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }
        async void ListenForCommands(){
            while(!IsDisposed){
                try{
                    using(var pipe=new NamedPipeServerStream(PipeName,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
                        EventHandler close=delegate{pipe.Dispose();};
                        Disposed+=close;
                        try{
                            await pipe.WaitForConnectionAsync();
                            var buffer=new byte[32];
                            var read=pipe.ReadAsync(buffer,0,buffer.Length);
                            if(await Task.WhenAny(read,Task.Delay(2000))==read && !IsDisposed)
                                RequestOpen(Encoding.ASCII.GetString(buffer,0,read.Result).Trim());
                        }finally{Disposed-=close;}
                    }
                }catch(ObjectDisposedException){return;}
                catch(Exception e){
                    // Another Furrow already listens for this profile.
                    if(!IsDisposed)Log("Taskbar shortcuts: "+e.Message);
                    return;
                }
            }
        }
        void RequestOpen(string command){
            // "show" comes from starting Furrow again while it is open or in the tray.
            if(command!="show" && !OpenCommands.Contains(command))return;
            if(command!="show"){openCommand=command;openUntil=DateTime.UtcNow.AddSeconds(60);}
            if(trayHidden)ReturnFromTray();
            if(WindowState==FormWindowState.Minimized)WindowState=trayState;
            Activate();
        }
        void RequestOpenLater(string command){openCommand=command;openUntil=DateTime.UtcNow.AddSeconds(90);}
        bool opening;
        async void OpenTick(){
            if(openCommand==null || opening || IsDisposed)return;
            if(DateTime.UtcNow>openUntil){openCommand=null;return;}
            opening=true;
            try{
                bool offline=setup.Visible && downloads.Visible;
                if(web.CoreWebView2==null || (!offline && await SafeScope()=="") || IsDisposed)return;
                if(openCommand=="downloads"){
                    openCommand=null;
                    if(localView!=null)CloseLocal();
                    if(downloadPanel==null)ShowDownloads();
                    return;
                }
                if(offline)return;
                if(localView!=null)CloseLocal();
                CloseDownloads();
                if(openCommand=="continue"){
                    openCommand=null;
                    if(CanContinue && CurrentItem()!=Viewing.lastItem || watchPage==null && CanContinue)
                        web.CoreWebView2.Navigate(new Uri(Home,HomePrefix+(Viewing.lastDone?"item/":"watch/")+Uri.EscapeDataString(Viewing.lastItem).Replace("%3A",":")).AbsoluteUri);
                }else if(await web.ExecuteScriptAsync("(()=>{const b=document.querySelector('.fr-plan-open');b?.click();return !!b})()")=="true")openCommand=null;
                else if(watchPage!=null)web.CoreWebView2.Navigate(Home.AbsoluteUri);
            }catch(InvalidOperationException){}
            finally{opening=false;}
        }

        // Night sound for streams. The page decides whether it may process the audio.
        string nightNoticed;
        // Each title can use another kind of stream. Forget what the last one allowed.
        void ForgetNight(){
            nightBlocked=false;
            if(nightNoticed!=null && Text==AppName+NightNotice)Text=AppName;
            nightNoticed=null;
        }
        const string NightNotice=" | Night sound is unavailable for this stream";
        bool nightApplied,nightBlocked;
        async Task ApplyNight(){
            bool on=desktopPrefs.night && !nightBlocked;
            if(!on && !nightApplied)return;
            var result=json.Deserialize<string>(await web.ExecuteScriptAsync("window.frNight?.(document.querySelector('video'),"+(on?"true":"false")+")||''"));
            nightApplied=on;
            if(result=="lost"){
                // This player now loads a file whose sound cannot be processed. Start it afresh.
                nightBlocked=true;nightApplied=false;Log("Night sound stopped for a protected stream.");web.Reload();
            }
            if((result=="lost" || result=="unavailable") && nightNoticed!=watchPage){
                nightNoticed=watchPage;Text=AppName+NightNotice;
            }
        }
    }
}

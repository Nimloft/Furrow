using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Windows.Media;
using Microsoft.Web.WebView2.Core;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        string watchPage, stream;
        readonly Dictionary<string,string> requested = new Dictionary<string,string>();
        readonly Label fallback = new Label { AutoSize = true, Left = 18, Top = 18,
            Padding = new Padding(12,7,12,7), ForeColor = System.Drawing.Color.White,
            BackColor = System.Drawing.Color.FromArgb(42,38,33), Visible = false };

        void BrowserBadge(string reason)
        {
            if (watchPage == null || !web.Visible) return;
            fallback.Text = "Browser player  |  " + reason;
            fallback.Show();
            fallback.BringToFront();
        }

        static string MediaKey(Uri uri)
        {
            return uri.GetLeftPart(UriPartial.Path);
        }

        // Use the exact media URL Silo already requested, scoped to this watch page.
        // Never copy an authorisation query to a different origin or path.
        string MediaUrl()
        {
            if (stream == null) return null;
            string actual;
            return requested.TryGetValue(MediaKey(new Uri(stream)), out actual) ? actual : stream;
        }

        static bool MediaPath(Uri uri)
        {
            return Regex.IsMatch(uri.AbsolutePath, @"/(?:api/v2/stream/[\w.-]+|stream/(?:v3|direct)/[\w.-]+(?:/[\w.-]+)*|api/v2/playback/transcode/[\w.-]+/master\.m3u8)/?$");
        }
        // Keep evidence local to one watch route. The real video or a successful
        // media response can identify the stream even if WebView2 missed the POST.
        readonly HashSet<string> candidates = new HashSet<string>();
        string decisionState = "no playback response";

        string observedPlanKey;
        string selection = "Waiting for video";
        string elementState = "Not checked";

        void PlaybackStatus()
        {
            if (surface == null || inspector == null) {
                MessageBox.Show(this,Report(),"Furrow   |   Playback Inspector");
                return;
            }
            inspector.Visible=!inspector.Visible;
            if(inspector.Visible){ inspector.Text=Report(); inspector.BringToFront(); }
        }
        static bool TrustedMedia(Uri root, Uri uri)
        {
            return uri.UserInfo == "" && uri.Fragment == "" &&
                (SameOrigin(root, uri) || (uri.Scheme == "https" && !uri.IsLoopback &&
                (MediaPath(uri) || (Omega(root) && Omega(uri)))));
        }

        static bool IsSegment(Uri uri)
        {
            return Regex.IsMatch(uri.AbsolutePath, @"/(?:subtitles|segments|fonts|trickplay)/|\.(?:ts|m4s|vtt|srt|ass|jpg|png|webp)$", RegexOptions.IgnoreCase);
        }

        void ObserveMedia(Uri uri, string type)
        {
            if (IsSegment(uri) || requested.Count >= 32 || uri.UserInfo != "" || uri.Fragment != "") return;
            if (!TrustedMedia(server,uri) && (uri.Scheme != "https" || uri.IsLoopback)) return;
            bool manifest = uri.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);
            bool video = type.StartsWith("video/",StringComparison.OrdinalIgnoreCase);
            if (!MediaPath(uri) && !video && !manifest && !type.StartsWith("application/octet-stream",StringComparison.OrdinalIgnoreCase)) return;
            var key = MediaKey(uri);
            requested[key] = uri.AbsoluteUri;
            if (TrustedMedia(server,uri) && (MediaPath(uri) || video || manifest)) candidates.Add(key);
        }

        async Task<string> ResolveMedia(string page)
        {
            // Prefer the playing element over preloads. A blob URL is private
            // to Chromium, so use the matching request or master playlist.
            var json = await web.ExecuteScriptAsync(@"(()=>{
                const vs=[...document.querySelectorAll('video')].filter(v=>v.readyState>=1 && v.currentSrc && v.getClientRects().length);
                return vs.length===1 ? vs[0].currentSrc : '';
            })()");
            if (page != watchPage || IsDisposed) return null;
            var active = new JavaScriptSerializer().Deserialize<string>(json);
            Uri uri;
            elementState = string.IsNullOrEmpty(active) ? "No single ready video" : active.StartsWith("blob:") ? "Browser buffer" : "Media URL";
            if (Uri.TryCreate(active,UriKind.Absolute,out uri) && (uri.Scheme=="https" || uri.Scheme=="http") && !IsSegment(uri)) {
                string seen;
                if (TrustedMedia(server,uri) || (requested.TryGetValue(MediaKey(uri),out seen) && seen==uri.AbsoluteUri)) {
                    selection = "Playing video";
                    return uri.AbsoluteUri;
                }
            }
            if (stream != null && requested.ContainsKey(MediaKey(new Uri(stream)))) {
                selection = "Confirmed playback plan";
                return MediaUrl();
            }
            if (observedPlanKey != null && requested.ContainsKey(observedPlanKey)) {
                selection = "Confirmed CDN request";
                return requested[observedPlanKey];
            }
            if (candidates.Count == 1)
                foreach (var key in candidates) {
                    selection = "Single media request";
                    return requested[key];
                }
            return null;
        }
        int generation;
        IntPtr mpv;
        Panel surface;
        readonly Timer poll = new Timer { Interval = 500 };
        double position;
        bool pending;
        bool NeedsApproval() { return directOnly && delivery!="original_http"; }
        Hud hud;
        string title, episode;
        double introStart, introEnd, credits;
        bool hasNext, finishing;

        void ReadWatch(string json)
        {
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
            object value;
            if(!data.TryGetValue("content_id",out value) || Convert.ToString(value)!=CurrentItem())return;
            title=Convert.ToString(data["title"]);
            episode="";
            if(data.ContainsKey("series_title") && data["series_title"]!=null){
                episode="S"+data["season_number"]+"  ·  E"+data["episode_number"]+"    "+title;
                title=Convert.ToString(data["series_title"]);
            }
            introStart=Marker(data,"intro","start_seconds");
            introEnd=Marker(data,"intro","end_seconds");
            credits=Marker(data,"credits","start_seconds");
        }

        static double Marker(Dictionary<string,object> data,string kind,string key)
        {
            object raw,value;
            if(!data.TryGetValue(kind,out raw))return 0;
            var info=raw as Dictionary<string,object>;
            return info!=null && info.TryGetValue(key,out value)?Convert.ToDouble(value):0;
        }

        static string Seconds(double value){return value.ToString(CultureInfo.InvariantCulture);}
        async Task SyncPosition(bool stop=false, bool ended=false)
        {
            if(watchPage==null || IsDisposed || mpv==IntPtr.Zero)return;
            var active=surface;
            double now=Number("time-pos");
            if(now>=0)position=now;
            if(ended && Number("duration")>0)position=Number("duration");
            if(position<=0 && now<0)return;
            try {
                bool paused=stop || stalled || Number("pause")==1;
                var json=await web.ExecuteScriptAsync("window.frClock?.tick("+Seconds(Math.Max(0,position+offset-browserOffset))+","+
                    (paused?"true":"false")+","+(ended?"true":"false")+")");
                if(active!=surface || mpv==IntPtr.Zero || json=="null")return;
                var state=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
                hasNext=state!=null && state.ContainsKey("next") && true.Equals(state["next"]);
                if(!stop && state!=null && state.ContainsKey("seek")){
                    double seek=Convert.ToDouble(state["seek"])+browserOffset-offset;
                    if(introEnd>0 && Math.Abs(seek+offset-introEnd)<1 && position+offset<introEnd && seek<Number("duration"))
                        Command("seek",Seconds(seek),"absolute");
                }
            }catch(InvalidOperationException){}
        }

        async void NextEpisode()
        {
            if(mpv==IntPtr.Zero || finishing)return;
            var active=surface;
            Command("set","pause","yes");
            await SyncPosition(true);
            if(active!=surface)return;
            if(await web.ExecuteScriptAsync("window.frClock?.next()")!="true" && active==surface)
                hasNext=false;
        }

        void WebPlayer()
        {
            if(mpv==IntPtr.Zero)return;
            var now=Number("time-pos");
            if(now>=0)position=now;
            StopPlayer(true);
            BrowserBadge("switched from mpv");
        }

        async void FinishTitle()
        {
            if(mpv==IntPtr.Zero || finishing)return;
            if(localMovie!=null){StopPlayer(false);return;}
            finishing=true;
            var page=watchPage;
            Command("set","pause","yes");
            await SyncPosition(true);
            if(page!=watchPage || IsDisposed || mpv==IntPtr.Zero)return;
            await Task.Delay(500);
            if(page!=watchPage || IsDisposed)return;
            if(web.CanGoBack)web.GoBack();else web.CoreWebView2.Navigate(server.AbsoluteUri);
            await Task.Delay(1000);
            if(!IsDisposed && page==watchPage && finishing)StopPlayer(false);
        }
        int loadingTicks;
        bool? savedMatch;
        bool closingPlayer;

        // Read only Silo's playback decision. Never forward cookies or bearer headers.
        void ObservePlayer(CoreWebView2 core)
        {
            Controls.Add(fallback);
            fallback.Click += delegate { PlayInWindow(); };
            core.SourceChanged += (sender, change) => {
                CloseKeyboard();
                if(localMovie!=null)return;
                if (!change.IsNewDocument && watchPage != null && IsWatch(core.Source) && ItemFromRoute(server, watchPage) == CurrentItem()) return;
                fallback.Hide();
                requested.Clear();
                candidates.Clear();
                selection = "Waiting for video";
                elementState = "Not checked";
                decisionState = "no playback response";
                delivery="unknown";reason="";position=planStart=offset=browserOffset=0;
                title=episode="";introStart=introEnd=credits=0;hasNext=false;
                generation++;
                stream = null;
                observedPlanKey = null;
                watchPage = IsWatch(core.Source) ? core.Source : null;
                if (surface != null) StopPlayer(false);
                if (watchPage != null && (preferMpv || directOnly)) {
                    core.IsMuted = true;
                    if(directOnly)core.ExecuteScriptAsync("window.frBlock=e=>{if(e.target instanceof HTMLVideoElement)e.target.pause()};document.addEventListener('play',window.frBlock,true)");
                }
                if (watchPage == null && web.Visible) {
                    core.IsMuted = false;
                    core.ExecuteScriptAsync("document.removeEventListener('play',window.frBlock,true);delete window.frBlock");
                }
                if (watchPage != null && (preferMpv || directOnly) && !pending) {
                    var route = watchPage;
                    BeginInvoke(new Action(delegate { if (watchPage == route && web.Visible) PlayInWindow(true); }));
                }
            };
            core.WebResourceResponseReceived += async (sender, e) => {
                var page = watchPage;
                if (page == null || (e.Response.StatusCode < 200 || e.Response.StatusCode >= 300)) return;
                var request = new Uri(e.Request.Uri);
                if (e.Request.Method == "GET") {
                    if(SameOrigin(server,request) && request.AbsolutePath.Contains("/api/v2/watch/") &&
                       Uri.UnescapeDataString(request.Segments[request.Segments.Length-1])==CurrentItem()){
                        try{
                            using(var reader=new StreamReader(await e.Response.GetContentAsync())){
                                var json=await reader.ReadToEndAsync();
                                if(page==watchPage)ReadWatch(json);
                            }
                        }catch(Exception x){ Log("Title metadata unavailable: "+x.Message); /* Optional title metadata. */ }
                        return;
                    }
                    var headers = e.Response.Headers;
                    ObserveMedia(request, headers.Contains("Content-Type") ? headers.GetHeader("Content-Type") : "");
                    return;
                }
                if (e.Request.Method != "POST") return;
                if (!SameOrigin(server, request) || !Regex.IsMatch(request.AbsolutePath, @"/api/v2/playback/(start|[\w-]+/replan)$")) return;
                decisionState = "playback response unavailable";
                int ticket = ++generation;
                stream = null;
                observedPlanKey = null;
                try {
                    using (var reader = new StreamReader(await e.Response.GetContentAsync())) {
                        var json = await reader.ReadToEndAsync();
                        if (ticket == generation && page == watchPage)
                        {
                            ReadDecision(json);
                            stream = PlanStream(server, json, out observedPlanKey);
                            decisionState = stream != null ? "playback plan received" :
                                observedPlanKey != null ? "CDN plan received" : "unsupported delivery";
                        }
                    }
                } catch (Exception x) { Log("mpv handoff failed, web player kept: "+x.Message); }
            };
            poll.Tick += async delegate {
                if (mpv == IntPtr.Zero || finishing || closingPlayer) return;
                MonitorPlayback();
                MatchDisplay(Number("container-fps"));
                if (controls != null) controls.PlaybackStatus = Number("pause") == 1 ? MediaPlaybackStatus.Paused : MediaPlaybackStatus.Playing;
                double time = Number("time-pos");
                RestoreDialogue(time);
                if (time >= 0) { position = time; loadingTicks = 0; }
                else if (++loadingTicks > 30 || Number("idle-active") == 1) {
                    if(localMovie!=null){StopPlayer(false);Notice("Cannot open this file.");return;}
                    StopPlayer(true);
                    BrowserBadge("mpv could not open this stream");
                    return;
                }
                if(hud!=null)hud.RefreshState();
                if(localMovie!=null){
                    if(Number("eof-reached")==1){StopPlayer(false,true);}
                    else if(++checkpoint>=10){checkpoint=0;SaveLocal(false);}
                    return;
                }
                if(time>=0 && await StudioTick(Number("eof-reached")==1))return;
                if(mpv==IntPtr.Zero)return;
                if (Number("eof-reached")==1) {
                    var active=surface;
                    finishing=true;
                    await SyncPosition(true,true);
                    await Task.Delay(900);
                    if(active==surface && !IsDisposed)StopPlayer(false);
                    return;
                }
                if(time>=0)await SyncPosition();
            };
            FormClosing += async (sender,args) => {
                if(surface==null){poll.Dispose();return;}
                args.Cancel=true;
                if(closingPlayer)return;
                closingPlayer=true;
                Command("set","pause","yes");
                if(localMovie==null)await Task.WhenAny(SyncPosition(true),Task.Delay(600));
                if(surface!=null)StopPlayer(false);
                await Task.WhenAll(Task.Delay(250),lights);
                if(!IsDisposed)Close();
            };
        }

        bool IsWatch(string source)
        {
            return ItemFromRoute(server, source) != null && new Uri(source).AbsolutePath.Contains("/watch/");
        }

        internal static string PlanStream(Uri root, string json, out string observedKey)
        {
            observedKey = null;
            var data = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
            var plan = (Dictionary<string,object>)data["playback_plan"];
            var media = (Dictionary<string,object>)plan["stream"];
            Uri uri;
            string raw = media["url"] as string;
            if (string.IsNullOrEmpty(raw)) return null;
            raw = Regex.Replace(raw, @"^/(?:api/v1/)?(stream/(?!v3/|direct/)|playback/transcode/)", "/api/v2/$1");
            if (!Uri.TryCreate(root, raw, out uri) || uri.UserInfo != "" || uri.Fragment != "") return null;
            if (!SameOrigin(root, uri) && (uri.Scheme != "https" || uri.IsLoopback)) return null;
            if (IsSegment(uri)) return null;
            if (!MediaPath(uri) && !(Omega(root) && Omega(uri))) {
                if (uri.Scheme == "https" && !uri.IsLoopback) observedKey = MediaKey(uri);
                return null;
            }
            return uri.AbsoluteUri;
        }

        async void PlayInWindow(bool automatic=false)
        {
            if (pending || surface != null) return;
            var id = CurrentItem();
            if (id == null) {
                MessageBox.Show(this, "Open a movie or episode from your library first.", "Furrow");
                return;
            }
            pending = true;
            fallback.Hide();
            try {
                var core = web.CoreWebView2;
                if (watchPage == null) {
                    // Let Silo's own router create the playback session in this profile.
                    await core.ExecuteScriptAsync(@"(()=>{
                        const u=new URL(location.href);
                        u.pathname=u.pathname.replace(/\/item\/([^/]+)\/?$/, '/watch/$1');
                        history.pushState({idx:(history.state?.idx??0)+1},'',u);
                        dispatchEvent(new PopStateEvent('popstate',{state:history.state}));
                    })()");
                }
                string selected = null;
                for (int i = 0; i < 60 && !IsDisposed && web.Visible && CurrentItem() == id; i++) {
                    if(automatic && !preferMpv){
                        // Direct Play Guarantee needs only the plan, even if
                        // the web stream cannot be opened by a native player.
                        if(delivery!="unknown")break;
                    } else if (watchPage != null) {
                        selected = await ResolveMedia(watchPage);
                        if (selected != null) break;
                        if (stream != null && i >= (planStart>0 ? 4 : 12) && candidates.Count == 0) { selection = "Silo playback plan"; selected = stream; break; }
                    }
                    await Task.Delay(250);
                }
                if (IsDisposed || !web.Visible || CurrentItem() != id || watchPage == null) return;
                if(NeedsApproval()){
                    await core.ExecuteScriptAsync("document.querySelectorAll('video').forEach(v=>v.pause())");
                    string why=delivery=="unknown"?"Silo has not confirmed original playback.":"Silo selected "+delivery.Replace('_',' ')+". "+reason.Replace('_',' ');
                    if(MessageBox.Show(this,why+"\nAllow this playback once?", "Direct Play Guarantee", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
                        if(core.CanGoBack)core.GoBack();else core.Navigate(server.AbsoluteUri);
                        return;
                    }
                    await core.ExecuteScriptAsync("document.removeEventListener('play',window.frBlock,true);delete window.frBlock");
                    core.IsMuted=false;
                }
                if(automatic && !preferMpv){
                    await core.ExecuteScriptAsync("document.removeEventListener('play',window.frBlock,true);delete window.frBlock;document.querySelector('video')?.play().catch(()=>{})");
                    core.IsMuted=false;
                    return;
                }
                if (selected == null) {
                    await core.ExecuteScriptAsync("document.removeEventListener('play',window.frBlock,true);delete window.frBlock;document.querySelector('video')?.play()");
                    core.IsMuted=false;
                    BrowserBadge(candidates.Count > 1 ? "ambiguous media requests" : decisionState);
                    return;
                }
                var page = watchPage;
                var start = await core.ExecuteScriptAsync("window.frChannelPosition?.() ?? null");
                bool tuned=start!="null";
                if(!tuned)start=await core.ExecuteScriptAsync("document.querySelector('video')?.currentTime || 0");
                if (page != watchPage) return;

                double.TryParse(start, NumberStyles.Float, CultureInfo.InvariantCulture, out position);
                if(tuned)position=Math.Max(0,position-offset);
                else if(position<1 && planStart>0)position=planStart;
                if(recoveryId==id && server==recoveryServer){position=Math.Max(0,recoveryTime-offset);recoveryId=null;}
                web.CoreWebView2.IsMuted = true;
                await core.ExecuteScriptAsync(@"(()=>{
                    window.furrowPause = e => { if(e.isTrusted && e.target instanceof HTMLVideoElement) e.target.pause() };
                    document.addEventListener('play',window.furrowPause,true);
                    document.querySelector('video')?.pause();
                })()");
                if (page != watchPage) { StopPlayer(false); return; }
                await core.ExecuteScriptAsync(Resource("Clock",false));
                if(page==watchPage)StartPlayer(selected);
            }
            catch (Exception) {
                if (!IsDisposed) { StopPlayer(true); BrowserBadge("mpv unavailable"); }
            }
            finally {
                pending = false;
                if(!IsDisposed && watchPage!=null && CurrentItem()!=id && (preferMpv || directOnly))
                    BeginInvoke(new Action(delegate {if(watchPage!=null && surface==null)PlayInWindow(true);}));
            }
        }

        const string Lib = "libmpv-2.dll";
        [DllImport(Lib)] static extern IntPtr mpv_create();
        [DllImport(Lib)] static extern int mpv_initialize(IntPtr p);
        [DllImport(Lib)] static extern int mpv_set_option_string(IntPtr p, string name, string value);
        [DllImport(Lib)] static extern int mpv_get_property(IntPtr p, string name, int format, out double value);
        [DllImport(Lib)] static extern int mpv_command(IntPtr p, [MarshalAs(UnmanagedType.LPArray, ArraySubType=UnmanagedType.LPStr)] string[] args);
        [DllImport(Lib)] static extern void mpv_terminate_destroy(IntPtr p);

        [DllImport(Lib, EntryPoint="mpv_get_property")] static extern int GetFlag(IntPtr p, string name, int format, out int value);
        double Number(string key)
        {
            if (mpv == IntPtr.Zero) return -1;
            if (key == "pause" || key == "idle-active" || key == "eof-reached") {
                int flag;
                return GetFlag(mpv, key, 3, out flag) >= 0 ? flag : -1;
            }
            double value;
            return mpv_get_property(mpv, key, 5, out value) >= 0 ? value : -1;
        }

        void StartPlayer(string url)
        {
            surface = new Panel { Dock = DockStyle.Fill, BackColor = System.Drawing.Color.Black };
            var video = new Panel { Dock = DockStyle.Fill };
            surface.Controls.Add(video);
            Controls.Add(surface);
            surface.BringToFront();
            inspector=new Label{AutoSize=true,Visible=false,Left=18,Top=18,Padding=new Padding(20),BackColor=BackColor,ForeColor=ForeColor,Font=Font};
            surface.Controls.Add(inspector);
            ActiveControl=null;
            mpv = mpv_create();
            if (mpv == IntPtr.Zero) throw new InvalidOperationException();
            mpv_set_option_string(mpv, "config", "no");
            mpv_set_option_string(mpv, "load-scripts", "no");
            mpv_set_option_string(mpv, "ytdl", "no");
            var globalLayout=layout;var globalExclusive=exclusive;var globalPass=passthrough;
            savedMatch=matchRate;
            ApplyDisplayProfile();
            try { ConfigureOutput(); } finally {layout=globalLayout;exclusive=globalExclusive;passthrough=globalPass;}
            BeginCinema();
            stalls=lowTicks=stableTicks=0;stalled=false;bufferSeconds=30;
            Option("cache","yes"); Option("cache-secs","30"); Option("demuxer-max-bytes","384MiB");
            Option("demuxer-max-back-bytes","48MiB");

            mpv_set_option_string(mpv, "keep-open", "yes");
            mpv_set_option_string(mpv, "msg-level", "all=no");
            if(localMovie!=null){
                mpv_set_option_string(mpv,"access-references","no");
                mpv_set_option_string(mpv,"autoload-files","no");
                mpv_set_option_string(mpv,"load-unsafe-playlists","no");
            }
            mpv_set_option_string(mpv, "demuxer-lavf-o", localMovie!=null?"protocol_whitelist=file":"protocol_whitelist=http,https,tcp,tls,crypto,httpproxy");
            if (position > 0) mpv_set_option_string(mpv, "start", position.ToString(CultureInfo.InvariantCulture));
            finishing=suggestRoute=false;
            loadingTicks = 0;
            if (mpv_set_option_string(mpv, "wid", video.Handle.ToInt64().ToString()) < 0 ||
                mpv_initialize(mpv) < 0 || mpv_command(mpv, new[] { "loadfile", url, null }) < 0)
                throw new InvalidOperationException();
            hud=new Hud(this);
            Command("keybind","MBTN_LEFT","cycle pause");
            AttachControls();
            poll.Start();
        }

        double replayEnd=-1;
        string replaySid,replayVisibility,replayTrack;
        void ReplayDialogue()
        {
            if(mpv==IntPtr.Zero)return;
            var now=Number("time-pos");
            if(now<=0)return;
            if(replayEnd<0){
                replaySid=Property("sid");
                replayVisibility=Property("sub-visibility");
                replayTrack=replaySid;
                if(replaySid=="no" || replaySid=="auto" || replaySid=="—"){
                    for(int i=0;i<Number("track-list/count");i++){
                        string prefix="track-list/"+i+"/";
                        if(Property(prefix+"type")!="sub")continue;
                        replayTrack=Property(prefix+"id");
                        Command("set","sid",replayTrack);
                        break;
                    }
                }
                Command("set","sub-visibility","yes");
            }
            replayEnd=Math.Max(now,replayEnd);
            Command("seek",Seconds(Math.Max(0,now-15)),"absolute+exact");
        }
        void RestoreDialogue(double now){
            if(replayEnd<0 || now<replayEnd || Property("seeking")=="yes")return;
            replayEnd=-1;
            // Keep a manual subtitle change made during the replay.
            if(Property("sid")!=replayTrack || Property("sub-visibility")!="yes")return;
            if(replaySid!=replayTrack)Command("set","sid",replaySid=="—"?"no":replaySid);
            if(replayVisibility=="no")Command("set","sub-visibility","no");
        }

        void StopPlayer(bool resume,bool ended=false)
        {
            poll.Stop();replayEnd=-1;studioStatus=null;EndCinema();
            bool offline=localMovie!=null;
            if(offline){SaveLocal(ended);localMovie=null;}
            if(savedMatch.HasValue){matchRate=savedMatch.Value;savedMatch=null;}
            inspector=null;
            if(hud!=null){hud.Dispose();hud=null;}
            DetachControls();
            RestoreDisplay();
            if (mpv != IntPtr.Zero) {
                var handle = mpv;
                mpv = IntPtr.Zero;
                mpv_terminate_destroy(handle);
            }
            if (surface != null) { surface.Dispose(); surface = null; }
            if(offline){RenderLibrary();if(ownerKey!="" && !closingPlayer)Work(RefreshDownloads);return;}
            web.Focus();
            if (!IsDisposed && web.CoreWebView2 != null) {
                web.CoreWebView2.IsMuted = setup.Visible;
                web.CoreWebView2.ExecuteScriptAsync("window.frStudio?.release();window.frClock?.release();document.removeEventListener('play',window.frBlock,true);delete window.frBlock;document.removeEventListener('play',window.furrowPause,true);delete window.furrowPause");
                if (resume && web.Visible) {
                    web.Focus();
                    web.CoreWebView2.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');if(v){v.currentTime=" +
                        Seconds(Math.Max(0,position+offset-browserOffset)) + ";v.play().catch(()=>{})}})()");
                }
            }
        }
    }
}

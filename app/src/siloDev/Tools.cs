using System;

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        int zoom = 100;
        bool reduceMotion, highlight;
        string OptionsFile { get { return Path.Combine(home, "appearance.txt"); } }

        void ReadOptions()
        {
            if (!File.Exists(OptionsFile)) return;
            var values = File.ReadAllLines(OptionsFile);
            int size;
            if (values.Length > 0 && int.TryParse(values[0], out size) && size >= 70 && size <= 200) zoom = size;
            reduceMotion = values.Contains("motion-off");
            highlight = values.Contains("focus");
            themed = !values.Contains("silo-style");
        }

        // Register the palette before navigation so even the first HTML paint uses it.
        // Keep the last registration until its replacement is ready.
        string styleId,styleKey;
        int styleRevision;
        static readonly Lazy<string> skinSource=new Lazy<string>(()=>Resource("Skin",false));

        async Task UpdateAppearance()
        {
            var core=web.CoreWebView2;
            if(core==null)return;
            if(Math.Abs(web.ZoomFactor-zoom/100.0)>.001)web.ZoomFactor=zoom/100.0;
            string key=Palette.Name+"|"+Palette.Primary+"|"+themed+"|"+reduceMotion+"|"+highlight+"|"+desktopPrefs.compact+"|"+desktopPrefs.standardStreaming+"|"+HdrReady;
            if(key==styleKey)return;
            styleKey=key;
            int revision=++styleRevision;
            string css="";
            if(themed){
                string skin=skinSource.Value;
                if(Palette.Name=="Light")skin+=":root,body,.fr-surface{color-scheme:light!important}";
                css=":root{"+Palette.Variables+"--fr-turn:url("+Resource("CompactLogo",true)+");}"+skin;
            }
            if(reduceMotion)css+="*,*::before,*::after{animation-duration:0.01ms!important;animation-iteration-count:1!important;transition-duration:0.01ms!important;scroll-behavior:auto!important}";
            if(highlight)css+=":focus-visible{outline:2px solid var(--fr-text,#e3ebf6)!important;outline-offset:3px!important}";
            var script=@"(()=>{
                if(window!==top || !/^https?:$/.test(location.protocol))return;
                const revision="+revision+@";
                if((window.frRevision||0)>=revision)return;
                window.frRevision=revision;
                window.frPreferHdrHls="+(desktopPrefs.standardStreaming?"false":"true")+";window.frAutoHdr="+(HdrReady?"true":"false")+@";
                function apply(){
                    if(window.frRevision!==revision)return;
                    const root=document.documentElement;
                    const theme="+json.Serialize(themed?Palette.Name:"")+@";
                    root.dataset.frDensity='"+(desktopPrefs.compact?"compact":"comfortable")+@"';
                    root.dataset.frMotion='"+(reduceMotion?"off":"on")+@"';
                    if(theme)root.dataset.frTheme=theme;else delete root.dataset.frTheme;
                    const sheet=document.querySelector('style#furrow-local')||document.createElement('style');
                    sheet.id='furrow-local';
                    sheet.textContent="+json.Serialize(css)+@";
                    if(!sheet.isConnected)document.head.append(sheet);
                    window.dispatchEvent(new Event('furrow-theme'));
                }
                if(document.head)apply();
                else{
                    const observer=new MutationObserver(()=>{
                        if(!document.head)return;
                        observer.disconnect();apply();
                    });
                    observer.observe(document,{childList:true,subtree:true});
                }
            })()";
            try{
                var current=core.ExecuteScriptAsync(script);
                string id=await core.AddScriptToExecuteOnDocumentCreatedAsync(script);
                if(IsDisposed)return;
                if(revision!=styleRevision)core.RemoveScriptToExecuteOnDocumentCreated(id);
                else{
                    if(styleId!=null)core.RemoveScriptToExecuteOnDocumentCreated(styleId);
                    styleId=id;
                }
                await current;
            }catch(InvalidOperationException){
                if(revision==styleRevision)styleKey=null;
                if(!IsDisposed && styleId==null)throw;
            }
        }

        string[] OptionRows(){return new[] { zoom.ToString(), reduceMotion ? "motion-off" : "", highlight ? "focus" : "", themed ? "" : "silo-style" };}
        async void ApplyOptions(bool save)
        {
            if (save)
            {
                try {
                    File.WriteAllLines(OptionsFile, OptionRows());
                }
                catch (IOException) { Text = AppName+" | Could not save appearance"; }
                catch (UnauthorizedAccessException) { Text = AppName+" | Could not save appearance"; }
            }
            ApplyChrome();
            if(!IsDisposed)await UpdateAppearance();
        }

        // Silo's /title/{type}/{tmdbId} is a discovery page, not a catalog ID.
        // The browser's current route survives cache hits and resource timing eviction.
        internal static string ItemFromRoute(Uri root, string source)
        {
            Uri page;
            if (!Uri.TryCreate(source, UriKind.Absolute, out page) || !SameOrigin(root, page)) return null;
            var path = page.AbsolutePath;
            var prefix = root.AbsolutePath.TrimEnd('/') + "/";
            if (path.StartsWith(prefix, StringComparison.Ordinal))
                path = path.Substring(prefix.Length - 1);
            var match = Regex.Match(path, @"\A/(?:item|watch)/([^/]+)/?\z");
            if (!match.Success) return null;
            var id = Uri.UnescapeDataString(match.Groups[1].Value);
            return Regex.IsMatch(id, @"\A[A-Za-z0-9_][A-Za-z0-9_.:-]{0,199}\z") ? id : null;
        }

        string CurrentItem()
        {
            var core=web.CoreWebView2;
            return core==null ? null : ItemFromRoute(server,core.Source);
        }
        readonly Timer sleepTimer=new Timer { Interval=1000 };
        DateTime sleepUntil;
        bool closeAfterSleep;
        int episodesLeft;
        string countedEpisode,localItem;
        bool offlineSleep;
        Button keepWatching;
        void BuildCountdown(){
            keepWatching=ShelfButton("",CancelEpisodeSleep,true);
            keepWatching.Visible=false;
            keepWatching.AutoSize=false;
            keepWatching.Size=new System.Drawing.Size(278,40);
            Controls.Add(keepWatching);
            Resize+=delegate{keepWatching.Left=(ClientSize.Width-keepWatching.Width)/2;};
        }
        void Countdown(double remaining){
            if(episodesLeft!=1 || !(remaining>0 && remaining<=30)){
                keepWatching.Hide();return;
            }
            SleepAlert();
            keepWatching.Text=(closeAfterSleep?"Closing":"Stopping")+" in "+Math.Ceiling(remaining)+"s   ·   Keep watching";
            keepWatching.Left=(ClientSize.Width-keepWatching.Width)/2;
            keepWatching.Top=(caption.Visible?caption.Bottom:0)+(mini && localView!=null?64:14);
            keepWatching.Show();keepWatching.BringToFront();
        }
        static bool Episode(string id){
            return id!=null && (id.StartsWith("episode:") || id.StartsWith("episode-"));
        }
        string SleepLabel {
            get {
                if(!sleepTimer.Enabled)return "Sleep timer";
                var remaining=episodesLeft>0?episodesLeft+(episodesLeft==1?" episode":" episodes"):
                    Math.Max(1,Math.Ceiling((sleepUntil-DateTime.UtcNow).TotalMinutes))+" min";
                return "Sleep timer   ·   "+remaining+"   ·   "+(closeAfterSleep?"Close":"Stop");
            }
        }
        void CancelEpisodeSleep(){
            keepWatching.Hide();
            if(episodesLeft==0)return;
            episodesLeft=0;
            sleepTimer.Stop();
        }
        void StartEpisodes(int count,bool close){
            sleepAlerted=false;
            keepWatching.Hide();
            episodesLeft=count;
            countedEpisode=null;
            offlineSleep=localView!=null;
            closeAfterSleep=close;
            sleepTimer.Start();
        }
        void EpisodeFinished(string id,bool offline){
            if(episodesLeft==0 || offline!=offlineSleep || !Episode(id) || id==countedEpisode)return;
            countedEpisode=id;
            keepWatching.Hide();
            if(--episodesLeft==0)FinishSleep();
        }

        void StartSleep(TimeSpan delay,bool close)
        {
            sleepAlerted=false;
            CancelEpisodeSleep();
            sleepUntil=DateTime.UtcNow.Add(delay);
            closeAfterSleep=close;
            sleepTimer.Start();
        }

        async void SleepTick(object sender,EventArgs args)
        {
            if(!sleepTimer.Enabled)return;
            if(episodesLeft>0){
                if(offlineSleep || watchPage==null || localView!=null || downloadPanel!=null)return;
                var id=CurrentItem();
                if(id==countedEpisode)return;
                try{
                    var raw=await web.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');return v?.ended?-1:Number.isFinite(v?.duration)?Math.max(0,v.duration-v.currentTime):0})()");
                    if(IsDisposed || watchPage==null || CurrentItem()!=id || offlineSleep || episodesLeft==0 || downloadPanel!=null)return;
                    double remaining;
                    if(!double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out remaining))return;
                    if(remaining<0)EpisodeFinished(id,false);
                    else Countdown(remaining);
                }catch(InvalidOperationException){}
                return;
            }
            if(DateTime.UtcNow>=sleepUntil)FinishSleep();
            else if((sleepUntil-DateTime.UtcNow).TotalSeconds<=30)SleepAlert();
        }
        void FinishSleep(){
            sleepTimer.Stop();
            if(closeAfterSleep){
                // A Next Up transition can arrive inside a WebView2 callback.
                if(watchPage!=null && localView==null)BeginInvoke(new Action(Close));
                else Close();
                return;
            }
            if(localView!=null){CloseLocal();return;}
            var core=web.CoreWebView2;
            if(core==null || !WebAvailable)return;
            core.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(media=>media.pause())");
            if(watchPage!=null)SleepLanding();
        }

        void SleepChoices(ToolStripItemCollection items)
        {
            if(sleepTimer.Enabled)items.Add("Cancel timer",null,delegate{CancelEpisodeSleep();sleepTimer.Stop();});
            foreach(bool close in new[]{false,true}){
                var action=new ToolStripMenuItem(close?"Stop and close Furrow":"Stop playback");
                if(Episode(localView!=null?localItem:watchPage!=null?CurrentItem():null)){
                    foreach(int n in new[]{1,2,3,4,5}){
                        int count=n;bool exit=close;
                        action.DropDownItems.Add(count==1?"After this episode":"After "+count+" episodes",null,delegate{StartEpisodes(count,exit);});
                    }
                    action.DropDownItems.Add(new ToolStripSeparator());
                }
                foreach(int minutes in new[]{5,10,15,20,30,45,60,90,120,180}){
                    int duration=minutes;bool exit=close;
                    action.DropDownItems.Add(minutes+" minutes",null,delegate{StartSleep(TimeSpan.FromMinutes(duration),exit);});
                }
                items.Add(action);
            }
        }

        void ShowSleep()
        {
            var menu=new ContextMenuStrip{Font=Font};
            menu.Items.Add(SleepLabel).Enabled=false;
            SleepChoices(menu.Items);
            StyleMenu(menu);
            menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
            menu.Show(this,Math.Max(0,ClientSize.Width-330),Math.Max(0,ClientSize.Height-260));
        }

        void ShowTools()
        {
            var menu = new ContextMenuStrip { Font = Font };
            menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
            if(CanMini)menu.Items.Add("Playback statistics    Ctrl+Shift+I",null,delegate{ToggleStats();});
            if(web.Visible && localView==null && server!=null && watchPage==null && !PartyRoute(web.CoreWebView2.Source))
                menu.Items.Add("Silo playback settings",null,delegate{WebAction("playback-settings");});
            if(watchPage!=null&&localView==null)
                menu.Items.Add("Silo subtitles and search",null,delegate{WebAction("subtitle-search");});
            if (watchPage != null) menu.Items.Add("What did they say?    "+Hint(Keys.F6),null,delegate{PlayerAction("replay");});
            menu.Items.Add("Phone remote"+(remote==null?"":"   ·   On"),null,delegate{BeginInvoke(new Action(ShowRemote));});
            menu.Items.Add("Viewing stats",null,delegate{BeginInvoke(new Action(OpenViewing));});
            var sleep=new ToolStripMenuItem(SleepLabel+"    "+Hint(Keys.Control|Keys.Shift|Keys.S));
            SleepChoices(sleep.DropDownItems);
            menu.Items.Add(sleep);
            if(CanMini)menu.Items.Add((mini?"Exit mini player":"Mini player")+"    "+Hint(Keys.Control|Keys.M),null,delegate{ToggleMini();});
            var desktop=new ToolStripMenuItem("Desktop preferences");
            desktop.DropDownItems.Add(new ToolStripMenuItem("Mini player on app switch",null,delegate{
                desktopPrefs.autoMini=!desktopPrefs.autoMini;SaveDesktopPreferences();
            }){Checked=desktopPrefs.autoMini});
            desktop.DropDownItems.Add(new ToolStripMenuItem("Autoplay downloaded episodes",null,delegate{
                desktopPrefs.autoplay=!desktopPrefs.autoplay;SaveDesktopPreferences();
            }){Checked=desktopPrefs.autoplay});
            desktop.DropDownItems.Add("Keyboard shortcuts",null,delegate{BeginInvoke(new Action(EditShortcuts));});
            menu.Items.Add(desktop);
            ExperienceMenu(menu);
            menu.Items.Add("Downloads    "+Hint(Keys.Control|Keys.D),null,delegate{ShowDownloads();});
            menu.Items.Add("On-screen keyboard    "+Hint(Keys.F4),null,delegate{if(setup.Visible)OpenKeyboard();else WebAction("keyboard");});
            menu.Items.Add(new ToolStripSeparator());

            var scale = new ToolStripMenuItem("Interface size   " + zoom + "%");
            foreach (int percent in new[] { 75, 90, 100, 110, 125, 150, 175, 200 })
                scale.DropDownItems.Add(new ToolStripMenuItem(percent + "%", null,
                    delegate { zoom = percent; ApplyOptions(true); }) { Checked = zoom == percent });
            menu.Items.Add(scale);
            if(!themed)menu.Items.Add("Restore Noir",null,delegate{themed=true;ApplyOptions(true);});
            menu.Items.Add(new ToolStripMenuItem("Reduce motion", null, delegate { reduceMotion = !reduceMotion; ApplyOptions(true); }) { Checked = reduceMotion });
            menu.Items.Add(new ToolStripMenuItem("Enhanced keyboard focus", null, delegate { highlight = !highlight; ApplyOptions(true); }) { Checked = highlight });
            menu.Items.Add("Restore Silo appearance", null, delegate { zoom = 100; themed = false; reduceMotion = highlight = false; ApplyOptions(true); });
            menu.Items.Add(new ToolStripSeparator());
            if (previousRoute != null && Omega(server) && watchPage == null)
                menu.Items.Add("Return to " + previousRoute.Host, null, delegate { OfferRoute(previousRoute, this); });
            menu.Items.Add("Change server    Ctrl+L", null, delegate { Shortcut(Keys.Control | Keys.L); });
            menu.Items.Add("Cinema automation",null,delegate{BeginInvoke(new Action(RoutineSettings));});
            menu.Items.Add("Fullscreen    "+Hint(Keys.F11), null, delegate { Shortcut(Keys.F11); });
            menu.Items.Add("Furrow settings",null,delegate{BeginInvoke(new Action(ShowFurrowSettings));});
            if(pendingVersion!=null)
                menu.Items.Add("Install "+pendingVersion+" and restart",null,delegate{InstallUpdate();});
#if RELEASE
            menu.Items.Add("Check for updates",null,delegate{CheckUpdates(true);});
#endif
            var help = new ToolStripMenuItem("Troubleshooting");
            help.DropDownItems.Add("Integration health", null, delegate { ShowIntegrationHealth(); });
            help.DropDownItems.Add("Copy test report", null, delegate { CopyDiagnostics(); });
            help.DropDownItems.Add("Open log folder", null, delegate { OpenLogFolder(); });
            menu.Items.Add(help);
            StyleMenu(menu);
            menu.Show(this, 20, 20);
        }

    }
}

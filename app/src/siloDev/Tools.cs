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
            string key=Palette.Name+"|"+themed+"|"+reduceMotion+"|"+highlight;
            if(key==styleKey)return;
            styleKey=key;
            int revision=++styleRevision;
            string css="";
            if(themed){
                string skin=skinSource.Value;
                css=":root{"+Palette.Variables+"--fr-turn:url("+Resource("CompactLogo",true)+");}"+skin;
            }
            if(reduceMotion)css+="*,*::before,*::after{animation-duration:0.01ms!important;animation-iteration-count:1!important;transition-duration:0.01ms!important;scroll-behavior:auto!important}";
            if(highlight)css+=":focus-visible{outline:2px solid var(--fr-text,#e3ebf6)!important;outline-offset:3px!important}";
            var script=@"(()=>{
                if(window!==top || !/^https?:$/.test(location.protocol))return;
                const revision="+revision+@";
                if((window.frRevision||0)>=revision)return;
                window.frRevision=revision;
                function apply(){
                    if(window.frRevision!==revision)return;
                    const root=document.documentElement;
                    const theme="+json.Serialize(themed?Palette.Name:"")+@";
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

        async void ApplyOptions(bool save)
        {
            if (save)
            {
                try {
                    File.WriteAllLines(OptionsFile, new[] { zoom.ToString(), reduceMotion ? "motion-off" : "", highlight ? "focus" : "", themed ? "" : "silo-style" });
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
        string SleepLabel {
            get { return !sleepTimer.Enabled ? "Sleep timer" :
                "Sleep timer   ·   "+Math.Max(1,Math.Ceiling((sleepUntil-DateTime.UtcNow).TotalMinutes))+
                " min   ·   "+(closeAfterSleep?"Close":"Stop"); }
        }

        void StartSleep(TimeSpan delay,bool close)
        {
            sleepUntil=DateTime.UtcNow.Add(delay);
            closeAfterSleep=close;
            sleepTimer.Start();
        }

        void SleepTick(object sender,EventArgs args)
        {
            if(!sleepTimer.Enabled || DateTime.UtcNow<sleepUntil)return;
            sleepTimer.Stop();
            if(closeAfterSleep){Close();return;}
            if(localView!=null){CloseLocal();return;}
            var core=web.CoreWebView2;
            if(core==null || !web.Visible)return;
            core.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(media=>media.pause())");
            if(watchPage!=null)SleepLanding();
        }

        void SleepChoices(ToolStripItemCollection items)
        {
            if(sleepTimer.Enabled)items.Add("Cancel timer",null,delegate{sleepTimer.Stop();});
            foreach(bool close in new[]{false,true}){
                var action=new ToolStripMenuItem(close?"Stop and close Furrow":"Stop playback");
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
            if(web.Visible && localView==null && server!=null && watchPage==null && !PartyRoute(web.CoreWebView2.Source))
                menu.Items.Add("Silo playback settings",null,delegate{WebAction("playback-settings");});
            if(watchPage!=null&&localView==null)
                menu.Items.Add("Silo subtitles and search",null,delegate{WebAction("subtitle-search");});
            if (watchPage != null) menu.Items.Add("What did they say?    F6",null,delegate{PlayerAction("replay");});
            var sleep=new ToolStripMenuItem(SleepLabel);
            SleepChoices(sleep.DropDownItems);
            menu.Items.Add(sleep);
            ExperienceMenu(menu);
            menu.Items.Add("Downloads    Ctrl+D",null,delegate{ShowDownloads();});
            menu.Items.Add("On-screen keyboard    F4",null,delegate{if(setup.Visible)OpenKeyboard();else WebAction("keyboard");});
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
            menu.Items.Add("Fullscreen    F11", null, delegate { Shortcut(Keys.F11); });
            menu.Items.Add("Furrow settings",null,delegate{BeginInvoke(new Action(ShowFurrowSettings));});
            if(pendingVersion!=null)
                menu.Items.Add("Install "+pendingVersion+" and restart",null,delegate{InstallUpdate();});
#if RELEASE
            menu.Items.Add("Check for updates",null,delegate{CheckUpdates(true);});
#endif
            var help = new ToolStripMenuItem("Troubleshooting");
            help.DropDownItems.Add("Integration health", null, delegate { ShowIntegrationHealth(); });
            help.DropDownItems.Add("Copy diagnostics", null, delegate { CopyDiagnostics(); });
            help.DropDownItems.Add("Open log folder", null, delegate { OpenLogFolder(); });
            menu.Items.Add(help);
            StyleMenu(menu);
            menu.Show(this, 20, 20);
        }

    }
}

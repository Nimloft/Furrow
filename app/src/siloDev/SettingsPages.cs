using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    internal sealed partial class Furrow {
        void BuildPages(Form dialog,Panel host,Panel about,string first){
            var nav=new Panel{Width=174,Dock=DockStyle.Left,BackColor=RGB(Palette.Base)};
            var body=new BufferedFlow{Name="Preferences",Bounds=about.Bounds,AutoScroll=true,
                Padding=new Padding(24,18,12,18),FlowDirection=FlowDirection.TopDown,WrapContents=false};
            ThemeScroll(body);host.Controls.AddRange(new Control[]{nav,body});
            var titleFont=new Font(Font.FontFamily,15,FontStyle.Bold);
            dialog.Disposed+=delegate{titleFont.Dispose();};
            var pages=new[]{"Playback","Desktop","Appearance","Downloads","Shortcuts","Servers","About"};
            var icons=new[]{"\uE768","\uE7F8","\uE790","\uE896","\uE765","\uE774","\uE946"};
            var search=new TextBox{Name="SearchSettings",AccessibleName="Search settings",BorderStyle=BorderStyle.FixedSingle,
                Bounds=new Rectangle(14,32,146,28),BackColor=RGB(Palette.Raised),ForeColor=RGB(Palette.Text)};
            var hint=new Label{Text="Search    Ctrl+F",Bounds=new Rectangle(12,9,150,22),ForeColor=RGB(Palette.Muted)};
            nav.Controls.AddRange(new Control[]{hint,search});
            dialog.KeyDown+=(s,e)=>{if(e.KeyData==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();e.SuppressKeyPress=true;}};
            var slide=new Timer{Interval=15};
            var clock=new System.Diagnostics.Stopwatch();
            slide.Tick+=delegate{
                double remaining=Math.Max(0,1-clock.ElapsedMilliseconds/150d);
                body.Left=174+(int)(14*remaining*remaining);
                if(remaining==0)slide.Stop();
            };
            dialog.Disposed+=delegate{slide.Dispose();};
            string current=first;
            Action<string> select=null;
            // Text that changes while the page is open, such as speed test results.
            var live=new System.Collections.Generic.List<Action>();
            var refresh=new Timer{Interval=500};
            refresh.Tick+=delegate{foreach(var update in live)update();};
            dialog.Disposed+=delegate{refresh.Dispose();};
            refresh.Start();
            Action<Action> launch=run=>{dialog.Close();BeginInvoke(run);};
            select=target=>{
                string query=search.Text.Trim();
                bool searching=query.Length>0,compact=desktopPrefs.compact;
                slide.Stop();body.Left=174;
                if(!searching && current!=target && !reduceMotion && SystemInformation.IsMenuAnimationEnabled && target!="About"){
                    body.Left+=14;clock.Restart();slide.Start();
                }
                current=target;
                foreach(Button button in nav.Controls.OfType<Button>())StyleAction(button,!searching && button.Text==target);
                about.Visible=!searching && target=="About";body.Visible=false;
                if(target=="About" && !searching)return;
                live.Clear();
                body.SuspendLayout();
                while(body.Controls.Count>0)body.Controls[0].Dispose();
                body.AutoScrollPosition=Point.Empty;
                foreach(string page in searching?pages:new[]{target}){
                    int start=body.Controls.Count;
                    body.Controls.Add(new Label{Text=page,Font=titleFont,
                        Width=510,Height=compact?30:40,ForeColor=RGB(Palette.Text)});
                    Action<string> note=text=>body.Controls.Add(new Label{Text=text,Width=500,AutoSize=true,
                        MaximumSize=new Size(500,0),ForeColor=RGB(Palette.Muted),Margin=new Padding(4,4,0,10)});
                    Action<Func<string>> status=read=>{
                        note(read());var label=body.Controls[body.Controls.Count-1];
                        live.Add(()=>{if(!label.IsDisposed && label.Text!=read())label.Text=read();});
                    };
                    Action<string,Action> command=(text,run)=>{
                        var b=ShelfButton(text,run);b.AutoSize=false;b.Size=new Size(500,compact?34:40);
                        b.TextAlign=ContentAlignment.MiddleLeft;body.Controls.Add(b);
                    };
                    Action<string,bool,Action<bool>> toggle=(label,enabled,update)=>{
                        var box=new ToggleSwitch(Palette){Text=label,Checked=enabled,Width=500,Height=compact?26:34,
                            ForeColor=RGB(Palette.Text),FlatStyle=FlatStyle.Flat};
                        box.CheckedChanged+=delegate{update(box.Checked);SaveDesktopPreferences();};
                        body.Controls.Add(box);
                    };
                    Action<string,string[],int,Action<int>> options=(name,values,index,change)=>{
                        var row=new Panel{Width=500,Height=compact?32:38,AccessibleDescription=String.Join(" ",values)};
                        row.Controls.Add(new Label{Text=name,Left=0,Top=0,Width=220,Height=row.Height,TextAlign=ContentAlignment.MiddleLeft,ForeColor=RGB(Palette.Text)});
                        int selected=index<0 || index>=values.Length?0:index;
                        var choices=ShelfButton(values[selected]+"     ▾",()=>{});
                        choices.AccessibleName=name;choices.AutoSize=false;choices.Bounds=new Rectangle(230,0,268,row.Height);
                        choices.Click+=delegate{
                            var list=new ContextMenuStrip{Font=Font};
                            for(int i=0;i<values.Length;i++){
                                int pick=i;
                                list.Items.Add(new ToolStripMenuItem(values[i],null,delegate{
                                    selected=pick;choices.Text=values[pick]+"     ▾";
                                    change(pick);SaveDesktopPreferences();
                                }){Checked=i==selected});
                            }
                            StyleMenu(list);
                            list.Closed+=delegate{BeginInvoke(new Action(list.Dispose));};
                            list.Show(choices,0,choices.Height);
                        };
                        row.Controls.Add(choices);body.Controls.Add(row);
                    };
                    var prefs=desktopPrefs;
                    if(page=="Playback"){
                        note("Choose whether the mini player opens when you switch apps. Press "+Hint(Keys.Control|Keys.M)+" to open it yourself.");
                        if(CanMini){
                            command("Mini player     "+Hint(Keys.Control|Keys.M),()=>launch(ToggleMini));
                            command("Playback statistics     Ctrl+Shift+I",()=>launch(ToggleStats));
                        }
                        command(SleepLabel+"     "+Hint(Keys.Control|Keys.Shift|Keys.S),()=>launch(ShowSleep));
                        command("Cinema automation",()=>launch(RoutineSettings));
                        toggle("Prefer segmented streaming for 4K HDR",!prefs.standardStreaming,v=>{prefs.standardStreaming=!v;ApplyOptions(false);});
                        note("Uses HLS on compatible PCs to avoid interrupted HEVC streams. Reopen the title after changing this setting.");
                        toggle("Turn on Windows HDR for HDR titles",prefs.autoHdr,v=>{prefs.autoHdr=v;ApplyOptions(false);});
                        note(displays().Any(x=>x.hdr)?"Furrow switches HDR back off after playback. The screen can go black for a moment.":"No connected screen reports HDR support.");
                        toggle("Night sound",prefs.night,v=>{prefs.night=v;nightBlocked=false;nightNoticed=null;});
                        note("Lifts speech and softens loud scenes. Sound plays in stereo while this is on.");
                        var screens=displays().Where(x=>x.path!="").ToList();
                        options("Fullscreen on",new[]{"The screen Furrow is on"}.Concat(screens.Select(x=>x.name)).ToArray(),screens.FindIndex(x=>x.path==prefs.screen)+1,
                            i=>prefs.screen=i==0?null:screens[i-1].path);
                        toggle("Autoplay downloaded episodes",prefs.autoplay,v=>prefs.autoplay=v);
                        toggle("Open the mini player when switching apps",prefs.autoMini,v=>prefs.autoMini=v);
                        toggle("Snap the mini player to screen edges",prefs.snap,v=>prefs.snap=v);
                        toggle("Lock the mini player to 16:9 when resizing",prefs.lockRatio,v=>prefs.lockRatio=v);
                        var alpha=new[]{100,90,80,70,60,50};
                        options("Mini player opacity",alpha.Select(n=>n+"%").ToArray(),Array.IndexOf(alpha,prefs.opacity),i=>prefs.opacity=alpha[i]);
                        if(web.CoreWebView2!=null)command("More playback tools     Shift+F2",()=>launch(ShowTools));
                    }else if(page=="Desktop"){
                        note("Windows integration and startup behaviour.");
                        toggle("Minimise to the notification area",prefs.tray,v=>{prefs.tray=v;ConfigureTray();dialog.BeginInvoke(new Action(()=>select(page)));});
                        toggle("Show Windows notifications",prefs.alerts,v=>{prefs.alerts=v;ConfigureTray();});
                        note("Get download, update and sleep timer alerts. Double-click the tray icon to restore Furrow.");
                        toggle("Restore the last library or title page",prefs.restorePage,v=>{
                            prefs.restorePage=v;
                            if(!v){prefs.page=null;prefs.resumeVideo=false;dialog.BeginInvoke(new Action(()=>select(page)));}
                        });
                        toggle("Reopen playback on startup",prefs.resumeVideo,v=>{
                            prefs.resumeVideo=v;if(v){prefs.restorePage=true;dialog.BeginInvoke(new Action(()=>select(page)));}
                        });
                        note("Playback restoration needs page restoration. Silo controls the resume position. Party links are excluded.");
                        command("Phone remote"+(remote==null?"":"     On"),()=>launch(ShowRemote));
                        note("Scan a code to control Furrow from a phone on the same Wi-Fi. It stays off until you open it and stops when Furrow closes.");
                        command("Viewing stats",()=>launch(OpenViewing));
                        toggle("Keep viewing stats on this PC",!prefs.noViewing,v=>{prefs.noViewing=!v;UpdateJumpList();});
                        note("Hours watched, top shows and top films. Nothing is sent anywhere. This also adds Continue to the taskbar menu.");
                        command("Save a backup",()=>launch(SaveBackup));
                        command("Restore a backup",()=>launch(OpenBackup));
                        note("A backup holds settings, server addresses and the open profile's moments. Sign-ins and downloads stay on this PC.");
                        command("Copy a test report",()=>launch(CopyDiagnostics));
                        note("Address speeds, versions and recent errors for a bug report. Server addresses and sign-in details are removed.");
                        if(prefs.tray)command("Send Furrow to the tray",()=>launch(MinimiseToTray));
                    }else if(page=="Appearance"){
                        note("Preview a custom colour with the sliders or enter a hex code.");
                        Action repaint=()=>{
                            SelectTheme();ApplyOptions(false);
                            search.BackColor=RGB(Palette.Raised);search.ForeColor=RGB(Palette.Text);hint.ForeColor=RGB(Palette.Muted);
                            dialog.BackColor=host.BackColor=body.BackColor=RGB(Palette.Panel);
                            dialog.ForeColor=RGB(Palette.Text);nav.BackColor=RGB(Palette.Base);
                            var bar=dialog.Controls.OfType<Panel>().Single(c=>c.Dock==DockStyle.Top);
                            bar.BackColor=RGB(Palette.Base);bar.Invalidate();RefreshScroll(body);
                            foreach(Control c in about.Controls){
                                if(c is Button)StyleAction((Button)c,c.Text!="Close");
                                if(c is LinkLabel){((LinkLabel)c).LinkColor=RGB(Palette.AccentText);((LinkLabel)c).ActiveLinkColor=RGB(Palette.Text);}
                                if(c is TextBox){RefreshScroll(c);c.BackColor=RGB(Palette.Panel);c.ForeColor=RGB(Palette.Text);}
                                if(c is Label && !c.AutoSize)c.ForeColor=RGB(Palette.Muted);
                            }
                            BeginInvoke(new Action(()=>{if(!dialog.IsDisposed)select(page);}));
                        };
                        var themes=new[]{"Noir","Slate","Light","Windows"};
                        options("Theme",new[]{"Noir (OLED black)","Slate","Light","Follow Windows"},Array.IndexOf(themes,prefs.theme),i=>{prefs.theme=themes[i];themed=true;repaint();});
                        var accents=ValidAccent(prefs.customAccent)?new[]{"Amber","Blue","Mint","Lilac","Custom"}:new[]{"Amber","Blue","Mint","Lilac"};
                        options("Accent",accents,Array.IndexOf(accents,prefs.accent),i=>{prefs.accent=accents[i];repaint();});
                        command("Custom accent colour     "+Palette.Primary,()=>{
                            string color=PickAccent(dialog);
                            if(color==null)return;
                            prefs.accent="Custom";prefs.customAccent=color;SaveDesktopPreferences();repaint();
                        });
                        options("Interface density",new[]{"Comfortable","Compact"},compact?1:0,i=>{prefs.compact=i==1;repaint();});
                        note("Compact fits more settings and downloads on screen. Interface size changes the zoom in Silo.");
                        var scales=new[]{75,90,100,110,125,150,175,200};
                        options("Interface size",scales.Select(n=>n+"%").ToArray(),Array.IndexOf(scales,zoom),i=>{zoom=scales[i];ApplyOptions(true);});
                        toggle("Use Furrow styling in Silo",themed,v=>{themed=v;ApplyOptions(true);});
                        toggle("Reduce motion",reduceMotion,v=>{reduceMotion=v;ApplyOptions(true);});
                        toggle("Enhanced keyboard focus",highlight,v=>{highlight=v;ApplyOptions(true);});
                    }else if(page=="Downloads"){
                        note("Scheduled items run while Furrow is open with the matching Silo profile. Add a title or season to the queue from Downloads.");
                        var hours=Enumerable.Range(0,24).Select(n=>n.ToString("00")+":00").ToArray();
                        options("Queue start",hours,Math.Min(23,prefs.startHour),i=>prefs.startHour=i);
                        options("Queue end",hours,Math.Min(23,prefs.endHour),i=>prefs.endHour=i);
                        note("Download whole season starts at once and ignores this schedule. Equal times allow starts all day. A file already downloading can finish. Failed items retry twice. Queued transfers follow the Smart Downloads metered network setting.");
                        var rates=new[]{0,256,512,1024,2048,4096,8192,16384};
                        options("Download limit",rates.Select(r=>r==0?"Unlimited":r<1024?r+" KiB/s":r/1024+" MiB/s").ToArray(),
                            Array.IndexOf(rates,prefs.limitKiB),i=>prefs.limitKiB=rates[i]);
                        toggle("Keep the PC awake during downloads",!prefs.allowSleep,v=>prefs.allowSleep=!v);
                        options("Season and Smart quality",QualityNames,prefs.quality,i=>prefs.quality=i);
                        note("Used for whole seasons and Smart Downloads. If a title has no file at that quality, Furrow takes the next lower one, or the closest higher one.");
                        note("Saved in "+DownloadRoot);
                        command("Change download folder",()=>launch(ChooseDownloadFolder));
                        if(prefs.downloadFolder!=null)command("Move back to the default folder",()=>launch(()=>RelocateDownloads(DefaultRoot)));
                        note("Moves saved files to a folder or drive you choose. Keep an external drive connected while you use Downloads.");
                        note("The speed limit applies to manual, queued and Smart Downloads. Downloads shows the current queue and storage.");
                        if(web.CoreWebView2!=null && localView==null)command("Open Downloads     "+Hint(Keys.Control|Keys.D),()=>launch(ShowDownloads));
                    }else if(page=="Shortcuts"){
                        note("F2 opens settings. Shift+F2 opens quick tools. Ctrl+Shift+I toggles playback statistics.");
                        command("Edit keyboard shortcuts",()=>launch(EditShortcuts));
                        toggle("Enable global playback shortcuts",prefs.globalKeys,v=>{
                            prefs.globalKeys=v;
                            if(!ApplyMediaKeys()){
                                prefs.globalKeys=false;
                                DesktopPrompt(dialog,"A shortcut is in use by another app. Global shortcuts are off.");
                                dialog.BeginInvoke(new Action(()=>select(page)));
                            }
                        });
                        note("With Furrow running in the background, press Ctrl+Shift with F7 to rewind ten seconds, F8 to play or pause, or F9 to skip ten seconds.");
                    }else if(page=="Servers"){
                        note("Choose a saved server or enter another address. Each server handles its own sign-in. Removing an entry keeps its browser data.");
                        if(working)note("Wait for the active transfer to finish or pause it before switching.");
                        else command("Connect to another server     Ctrl+L",()=>launch(()=>Shortcut(Keys.Control|Keys.L)));
                        var usual=Home;
                        if(usual!=null){
                            note("Several addresses");
                            toggle("Switch when playback keeps buffering",prefs.fastRoute,v=>{
                                prefs.fastRoute=v;ForgetRoutes();dialog.BeginInvoke(new Action(()=>select(page)));
                            });
                            note("For one Silo server with several addresses, such as direct and CDN. Furrow tries each one in turn, then 1080p, then a lower bitrate. Connect to each address once to sign in and choose the same profile.");
                            if(prefs.fastRoute){
                                var known=(prefs.servers??new System.Collections.Generic.List<string>()).Concat(prefs.routes??new System.Collections.Generic.List<string>())
                                    .Concat(Omega(usual)?OmegaHosts.Select(h=>"https://"+h+"/"):new string[0]).Distinct().Where(x=>x!=usual.AbsoluteUri).Take(8).ToList();
                                if(known.Count==0)note("Connect to another address below, then return here to include it.");
                                var choices=new[]{"Choose automatically","Always play from here","Avoid during busy hours"};var rules=new[]{null,"always","busy"};
                                Action<Uri> details=uri=>{
                                    status(()=>"Recent speeds in Mbps: "+RouteHistory(uri));
                                    options("Use "+RouteName(uri),choices,Array.IndexOf(rules,RouteRule(uri)),i=>{
                                        SetRouteRule(uri,rules[i]);dialog.BeginInvoke(new Action(()=>select(page)));
                                    });
                                };
                                if(known.Count>0){
                                    status(()=>usual.Host+"   ·   Usual address   ·   "+RouteStatus(usual));
                                    if(RouteAddresses().Count>0)details(usual);
                                }
                                foreach(var item in known){
                                    var entry=item;var uri=ParseServer(entry);
                                    bool on=prefs.routes!=null && prefs.routes.Contains(entry) && prefs.routes.Contains(usual.AbsoluteUri);
                                    toggle("Include "+uri.Host+(uri.IsDefaultPort?"":":"+uri.Port)+uri.AbsolutePath.TrimEnd('/'),on,v=>{
                                        SetRoute(entry,v);dialog.BeginInvoke(new Action(()=>select(page)));
                                    });
                                    if(on){status(()=>RouteStatus(uri));details(uri);}
                                }
                                if(RouteAddresses().Count>0){
                                    var times=Enumerable.Range(0,24).Select(n=>n.ToString("00")+":00").ToArray();
                                    if(prefs.routeRules!=null && prefs.routeRules.ContainsValue("busy")){
                                        options("Busy hours start",times,prefs.busyStart,i=>prefs.busyStart=i);
                                        options("Busy hours end",times,prefs.busyEnd,i=>prefs.busyEnd=i);
                                    }
                                    toggle("Download from the fastest address too",!prefs.homeDownloads,v=>prefs.homeDownloads=!v);
                                    command("Test speeds now",()=>{
                                        if(routeTest)return;
                                        if(restrictedNetwork()){DesktopPrompt(dialog,"Speed tests need an unmetered connection.");return;}
                                        routeTest=true;routeRetry=DateTime.MinValue;
                                        foreach(var update in live)update();
                                    });
                                    var press=(Button)body.Controls[body.Controls.Count-1];
                                    live.Add(()=>{if(!press.IsDisposed)press.Text=routeTest?"Testing speeds. This can take a minute":"Test speeds now";});
                                    live[live.Count-1]();
                                    note("Furrow never tests speeds by itself. A test uses up to 20 MB for each address and needs an unmetered connection. Titles then open on the fastest address for 12 hours.");
                                }
                            }
                        }
                        if(prefs.servers!=null)foreach(var entry in prefs.servers.ToArray()){
                            var row=new Panel{Width=500,Height=46};
                            var use=ShelfButton(entry,()=>launch(()=>{if(!working){address.Text=entry;LoadServer();}}));
                            use.AutoSize=false;use.AutoEllipsis=true;use.Bounds=new Rectangle(0,0,378,40);use.Enabled=!working;
                            var remove=ShelfButton("Forget",()=>{
                                prefs.servers.Remove(entry);SaveDesktopPreferences();
                                if(prefs.routes!=null && prefs.routes.Remove(entry))ForgetRoutes();
                                SaveDesktopPreferences();
                                if(server!=null && Home.AbsoluteUri==entry){
                                    forgottenServer=entry;
                                    try{System.IO.File.Delete(ServerFile);}catch(Exception ex){Log(ex.Message);}
                                }
                                select(page);
                            });
                            remove.AutoSize=false;remove.Bounds=new Rectangle(386,0,112,40);
                            row.Controls.AddRange(new Control[]{use,remove});body.Controls.Add(row);
                        }
                    }
                    if(page=="About")command("Updates, release notes and Nimloft donations",()=>{search.Clear();select("About");});
                    if(searching){
                        Func<string,bool> matches=value=>value.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
                        var rows=body.Controls.Cast<Control>().Skip(start+1).ToArray();
                        bool section=matches(page);
                        Func<Control,bool> matchRow=c=>matches(c.Text+" "+c.AccessibleDescription+" "+String.Join(" ",c.Controls.Cast<Control>().Select(child=>child.Text)));
                        bool direct=rows.Any(c=>!(c is Label) && matchRow(c));
                        if(!direct && rows.Any(c=>c is Label && matches(c.Text)))section=true;
                        foreach(var c in rows){
                            if(!section && !(c is Label) && !matchRow(c))c.Dispose();
                        }
                        if(!rows.Any(c=>!c.IsDisposed && !(c is Label)))
                            while(body.Controls.Count>start)body.Controls[start].Dispose();
                    }
                }
                if(body.Controls.Count==0)body.Controls.Add(new Label{Text="No settings found. Try “theme” or “queue”.",Width=500,Height=44});
                if(compact)foreach(Control c in body.Controls)c.Margin=new Padding(3,1,3,2);
                body.ResumeLayout(true);
                body.Visible=true;
                body.Invalidate(true);
            };
            search.TextChanged+=delegate{select(current);};
            int top=70;
            foreach(string name in pages){
                string label=name;
                var button=(ActionButton)ShelfButton(label,()=>{search.Clear();select(label);});
                button.NavigationIcon=icons[Array.IndexOf(pages,name)];
                button.AutoSize=false;button.Bounds=new Rectangle(12,top,150,42);
                button.TextAlign=ContentAlignment.MiddleLeft;nav.Controls.Add(button);top+=49;
            }
            select(first);
        }
    }
}

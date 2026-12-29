// Compiled only by build-silo-dev.ps1 -Test. All state belongs to the temporary profile.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        ContextMenuStrip testMenu;
        string lastAlert;
        readonly Queue<bool> testAnswers=new Queue<bool>();


        partial class Smoke
        {
            static void Check(bool ok,string what)
            {
                if(!ok)throw new Exception(what);
                Console.WriteLine("PASS "+what);
            }

            static void Menu(Furrow f,params string[] path)
            {
                f.testMenu=null;
                f.ShowTools();
                var menu=f.testMenu;
                if(menu==null || !menu.Visible)throw new Exception("Menu did not open");
                try{
                    var items=menu.Items;
                    for(int i=0;i<path.Length;i++){
                        string label=path[i];
                        var item=items.OfType<ToolStripMenuItem>().SingleOrDefault(b=>b.Text.StartsWith(label,StringComparison.Ordinal));
                        if(item==null || !item.Enabled || !item.Visible)throw new Exception("Missing menu item: "+label);
                        if(i==path.Length-1)item.PerformClick();
                        else{
                            item.ShowDropDown();
                            if(!item.DropDown.Visible)throw new Exception("Submenu failed: "+label);
                            items=item.DropDownItems;
                        }
                    }
                }finally{menu.Close();}
            }

            static readonly string reportDir=Path.GetFullPath(Path.Combine(Application.StartupPath,"..","reports","tests","furrow"));
            static void CapturePanel(Control panel,string name){
                using(var image=new Bitmap(panel.Width,panel.Height)){
                    panel.DrawToBitmap(image,panel.ClientRectangle);
                    image.Save(Path.Combine(reportDir,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            // Flat checkboxes may skip background painting. Simulate a reused drawing buffer.
            sealed class RepaintProbe:Control {
                public bool Clean(ToggleSwitch toggle){
                    using(var bitmap=new Bitmap(toggle.Width,toggle.Height))
                    using(var graphics=Graphics.FromImage(bitmap))
                    using(var args=new PaintEventArgs(graphics,toggle.ClientRectangle)){
                        graphics.Clear(Color.Magenta);
                        InvokePaint(toggle,args);
                        return bitmap.GetPixel(2,2).ToArgb()==toggle.Parent.BackColor.ToArgb();
                    }
                }
            }

            static void SetupControls(Furrow f)
            {
                Directory.CreateDirectory(reportDir);
                f.WindowState=FormWindowState.Normal;
                f.ClientSize=new Size(1240,720);
                using(var probe=new RepaintProbe())
                using(var box=new ToggleSwitch(f.Palette){Parent=f.setup,Width=500,Height=34,Text="Show Windows notifications"}){
                    Check(probe.Clean(box),"switch clears a reused buffer without a separate background pass");
                }
                CapturePanel(f.setup,"setup-Noir");
                f.splash.Start(true);
                CapturePanel(f.splash,"splash-Noir");
                Check(f.splash.BackColor==RGB(f.Palette.Base)&&f.splash.ForeColor==RGB(f.Palette.Primary)&&f.Icon!=null,"Noir window icon and splash");
                f.splash.Dismiss();
                Menu(f,"On-screen keyboard");
                if(f.keyboard==null)throw new Exception("keyboard not opened");
                f.ClientSize=new Size(620,400);
                Check(f.connect.Bottom+f.setup.Top<=f.keyboard.Top && f.address.Bottom<f.status.Top && f.status.Bottom<f.connect.Top,"keyboard leaves setup input, status and actions visible after resize");
                CapturePanel(f.setup,"SetupSmall");CapturePanel(f.keyboard,"KeyboardSmall");
                f.ClientSize=new Size(1240,720);
                f.address.Clear();
                Action<int> key=i=>((Button)f.keyboard.Controls[i]).PerformClick();
                foreach(int mode in new[]{0,1,2}){
                    if(mode==1)key(40);
                    if(mode==2)key(41);
                    for(int i=0;i<40;i++)key(i);
                }
                key(41);
                for(int i=42;i<48;i++)key(i);
                Check(f.address.Text.Length==124 && f.address.Text.Contains("QWERTY") && f.address.Text.EndsWith("@/ :"),"keyboard letters, numbers, shift, symbols, punctuation and backspace");
                key(48);
                Check(f.keyboard==null,"keyboard Close");
                f.address.Clear();
            }

            // Let pending WebView2 updates and menu disposal run before reopening F2.
            static async Task Choose(Furrow f,params string[] path){
                Menu(f,path);
                await f.web.ExecuteScriptAsync("void 0");
                await Task.Delay(40);
            }

            static async Task TestShortcuts(Furrow f){
                Check(!ValidBinding(Keys.F2) && !ValidBinding(Keys.Control|Keys.Q) && ValidBinding(Keys.F8),"shortcut validation");
                bool conflict=false;
                using(var inspect=new Timer{Interval=140}){
                    inspect.Tick+=delegate{
                        var dialog=f.OwnedForms.FirstOrDefault(x=>x.Text=="Keyboard shortcuts");
                        if(dialog==null)return;
                        inspect.Stop();
                        try{
                            CapturePanel(dialog,"KeyboardShortcuts");
                            var action=Buttons(dialog).Single(b=>b.AccessibleName=="Mini player shortcut");
                            action.PerformClick();
                            SendMessage(action.Handle,0x100,(IntPtr)Keys.F6,IntPtr.Zero);
                            conflict=action.Text.StartsWith("Press");
                            SendMessage(action.Handle,0x100,(IntPtr)Keys.F8,IntPtr.Zero);
                            Buttons(dialog).Single(b=>b.Text=="Save").PerformClick();
                        }finally{if(!dialog.IsDisposed)dialog.Close();}
                    };
                    inspect.Start();f.EditShortcuts();
                }
                f.desktopPrefs=new DesktopPreferences();f.ReadDesktopPreferences();
                Check(conflict && !f.InputShortcut(Keys.Control|Keys.M) && f.InputShortcut(Keys.F8) && f.mini,"shortcut editor rejects conflicts and persists replacement");
                f.ExitMini();f.desktopPrefs.keys=null;f.SaveDesktopPreferences();f.UpdateKeyHints();
                await Choose(f,"Desktop preferences","Mini player on app switch");
                f.ReadDesktopPreferences();
                Check(f.desktopPrefs.autoMini,"automatic mini preference persists");
                await Choose(f,"Desktop preferences","Mini player on app switch");
            }

            static async Task Settings(Furrow f)
            {
                await DesktopTests(f);
                f.testMenu=null;
                f.Shortcut(Keys.Shift|Keys.F2);
                await Until(()=>f.testMenu!=null && f.testMenu.Visible,"Shift+F2 opens tools");
                f.testMenu.Close();
                await Choose(f,"Sleep timer","Stop and close Furrow","30 minutes");
                Check(f.sleepTimer.Enabled&&f.closeAfterSleep,"arm sleep and close");
                await Choose(f,"Sleep timer","Cancel timer");
                Check(!f.sleepTimer.Enabled,"cancel sleep timer");
                await Choose(f,"Sleep timer","Stop playback","10 minutes");
                Check(f.sleepTimer.Enabled&&!f.closeAfterSleep,"arm sleep and stop");
                f.sleepUntil=DateTime.UtcNow;
                f.SleepTick(null,EventArgs.Empty);
                Check(!f.sleepTimer.Enabled && !f.IsDisposed,"sleep timer expires once");
                foreach(int z in new[]{75,90,110,125,150,175,200,100}){
                    await Choose(f,"Interface size",z+"%");
                    Check(f.zoom==z && Math.Abs(f.web.ZoomFactor-z/100.0)<.01,"zoom "+z);
                }
                var flags=new Dictionary<string,Func<bool>>{
                    {"Reduce motion",()=>f.reduceMotion},
                    {"Enhanced keyboard focus",()=>f.highlight}
                };
                foreach(var pair in flags){
                    var path=new[]{pair.Key};
                    bool start=pair.Value();
                    await Choose(f,path);f.ReadOptions();
                    Check(pair.Value()!=start,pair.Key+" toggled and saved");
                    await Choose(f,path);f.ReadOptions();
                    Check(pair.Value()==start,pair.Key+" restored");
                }
                await Choose(f,"Restore Silo");
                Check(!f.themed,"restore original interface");
                await Choose(f,"Restore Noir");
                await Choose(f,"Fullscreen");Check(f.fullscreen,"fullscreen menu");
                await Choose(f,"Fullscreen");Check(!f.fullscreen,"leave fullscreen");
                await f.web.ExecuteScriptAsync("void 0");
            }

            static IEnumerable<Button> Buttons(Control parent)
            {
                foreach(Control child in parent.Controls){
                    if(child is Button)yield return (Button)child;
                    foreach(var b in Buttons(child))yield return b;
                }
            }
            static void Shelf(Furrow f,string label)
            {
                var b=Buttons(f.library).FirstOrDefault(x=>x.Text==label) ?? Buttons(f.library).FirstOrDefault(x=>x.Text.StartsWith(label,StringComparison.Ordinal));
                if(b==null || !b.Visible || !b.Enabled)throw new Exception("Unavailable shelf control "+label);
                b.PerformClick();
                Console.WriteLine("PASS shelf click "+label);
            }

            // WebView2 can decode this deterministic 60 second PCM fixture.
            static byte[] TestVideo(){
                using(var buffer=new MemoryStream())using(var w=new BinaryWriter(buffer)){
                    w.Write(0x46464952);w.Write(480036);w.Write(0x45564157);
                    w.Write(0x20746D66);w.Write(16);w.Write((short)1);w.Write((short)1);
                    w.Write(8000);w.Write(8000);w.Write((short)1);w.Write((short)8);
                    w.Write(0x61746164);w.Write(480000);w.Write(Enumerable.Repeat((byte)128,480000).ToArray());
                    return buffer.ToArray();
                }
            }
            static void CheckRows(Control container){
                var rows=container.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
                for(int i=0;i<rows.Length;i++){
                    var row=rows[i];
                    if(row.Left<0 || row.Right>container.ClientSize.Width ||
                        rows.Take(i).Any(other=>other.Bounds.IntersectsWith(row.Bounds)))
                        throw new Exception("Overlapping or clipped row: "+row.Text);
                    var toggle=row as ToggleSwitch;
                    if(toggle!=null && TextRenderer.MeasureText(toggle.Text,toggle.Font).Width>toggle.Width-58)
                        throw new Exception("Clipped switch: "+toggle.Text);
                    if(row is Panel)CheckRows(row);
                }
            }

            static void AuditPages(Furrow f){
                var prefs=f.desktopPrefs;
                foreach(string theme in new[]{"Noir","Slate","Light","Windows"})
                foreach(bool compact in new[]{false,true}){
                    prefs.theme=theme;prefs.compact=compact;prefs.accent="Lilac";
                    f.SelectTheme();f.ApplyChrome();
                    string label=theme+(compact?"Compact":"Comfortable");
                    Exception failure=null;
                    using(var timer=new Timer{Interval=45}){
                        timer.Tick+=delegate{
                            var dialog=f.OwnedForms.FirstOrDefault(w=>w.Text=="Furrow settings");
                            if(dialog==null)return;
                            timer.Stop();
                            try{
                                var search=(TextBox)dialog.Controls.Find("SearchSettings",true).Single();
                                var body=(BufferedFlow)dialog.Controls.Find("Preferences",true).Single();
                                var nav=search.Parent;
                                if(f.miniBar.BackColor!=RGB(f.Palette.Panel))throw new Exception("Stale mini theme");
                                CheckRows(nav);
                                foreach(Button page in nav.Controls.OfType<Button>()){
                                    page.PerformClick();
                                    var active=page.Text=="About"?dialog.Controls.Find("About",true).Single():body;
                                    active.Refresh();CheckRows(active);
                                    using(var probe=new RepaintProbe())
                                        foreach(var box in active.Controls.OfType<ToggleSwitch>())
                                            if(!probe.Clean(box))throw new Exception("Dirty switch "+box.Text);
                                    CapturePanel(dialog,label+page.Text);
                                }
                                search.Text="a";CheckRows(body);
                                body.AutoScrollPosition=new Point(0,800);
                                search.Text="notifications";CheckRows(body);
                                if(body.AutoScrollPosition.Y!=0 || body.Controls.OfType<ToggleSwitch>().Count()!=1)
                                    throw new Exception("Stale settings search");
                                search.Clear();
                            }catch(Exception ex){failure=ex;}
                            finally{dialog.Close();}
                        };
                        timer.Start();f.OpenSettings("Playback");
                    }
                    Check(failure==null,"seven settings layouts and search "+label+" "+failure);
                }
                prefs.theme="Noir";prefs.accent=null;prefs.compact=false;
                f.SelectTheme();f.ApplyChrome();
            }
            static async Task DesktopTests(Furrow f){
                var p=f.desktopPrefs;
                var root=f.server;
                var alternate=new Uri(root,"/other/");
                f.RememberServer(alternate);f.RememberServer(root);
                Check(p.servers.Count==2 && p.servers[0]==root.AbsoluteUri,"recent servers deduplicate and retain base paths");
                p.restorePage=true;p.page=root.AbsoluteUri+"watch/movie:1?token=private";
                Check(f.RestoredPage(root)==root.AbsoluteUri+"item/movie:1" && f.RestoredPage(alternate)==alternate.AbsoluteUri,"restore title without query or cross-server navigation");
                p.resumeVideo=true;
                Check(f.RestoredPage(root)==root.AbsoluteUri+"watch/movie:1" && f.SafePage(root,p.page+"&party=1")==null &&
                    f.SafePage(root,"https://other.example/item/movie:1")==null,"restore playback opt-in and exclude parties and foreign origins");
                p.resumeVideo=p.restorePage=false;p.page=null;
                p.tray=true;f.ConfigureTray();f.MinimiseToTray();
                Check(!f.Visible && f.trayIcon.Visible && f.WebAvailable,"tray hides window and retains server context");
                f.ReturnFromTray();p.tray=false;f.ConfigureTray();
                Check(f.Visible && !f.trayIcon.Visible,"restore window from tray");
                p.globalKeys=true;
                bool registeredKeys=f.ApplyMediaKeys();
                Check(registeredKeys==f.keysRegistered && p.globalKeys,"global shortcuts register together or report a conflict");
                Console.WriteLine("Global keys available: "+registeredKeys);
                f.ReleaseMediaKeys();p.globalKeys=false;
                Check(!f.keysRegistered,"release global shortcuts");
                var previousWindow=f.Bounds;
                f.SaveSession();
                Check(p.window.Length==5 && p.window[2]>0 && p.window[3]>0,"window placement saved with session");
                if(f.WindowState==FormWindowState.Normal)Check(previousWindow.X==p.window[0],"normal window coordinates saved");
                f.lastAlert=null;f.Alert("disabled");
                Check(f.lastAlert==null,"alerts default off");
                p.alerts=true;f.ConfigureTray();f.sleepAlerted=false;f.SleepAlert();
                Check(f.trayIcon.Visible && f.lastAlert!=null && f.lastAlert.Contains("soon"),"sleep notification reaches the Windows notification handler");
                p.alerts=false;f.ConfigureTray();
                Check(SnapLocation(new Rectangle(16,380,400,300),new Rectangle(0,0,1200,700))==new Point(0,400),"mini window snaps near a corner");
                p.theme="Light";p.accent="Blue";f.SelectTheme();f.ApplyChrome();await f.UpdateAppearance();
                Check(f.Palette.Name=="Light" && f.BackColor==RGB(Day.Base) &&
                    await f.web.ExecuteScriptAsync("getComputedStyle(document.documentElement).colorScheme")=="\"light\"","light theme reaches native and web surfaces");
                p.compact=true;p.customAccent="#112244";p.accent="Custom";f.SelectTheme();await f.UpdateAppearance();
                Check(f.Palette.Primary=="#112244" && f.Palette.Ink=="#ffffff" && AccentInk(RGB("#ffffcc"))=="#000000" &&
                    await f.web.ExecuteScriptAsync("document.documentElement.dataset.frDensity==='compact'")=="true","custom accent contrast and compact web density");
                p.customAccent="#FFFFFF";f.SelectTheme();
                Check(f.Palette.AccentText==Day.Text,"white custom accent keeps light-theme links readable");
                p.compact=false;p.customAccent=null;
                p.theme="Windows";f.SelectTheme();
                Check(f.Palette.Name=="Light" || f.Palette.Name=="Noir","Windows theme preference");
                p.theme="Noir";p.accent=null;f.SelectTheme();f.ApplyChrome();await f.UpdateAppearance();
                bool visited=false;
                using(var inspect=new Timer{Interval=200}){
                    inspect.Tick+=delegate{
                        var dialog=f.OwnedForms.FirstOrDefault(w=>w.Text=="Furrow settings");
                        if(dialog==null)return;
                        inspect.Stop();
                        try{
                            CapturePanel(dialog,"PlaybackSettings");
                            foreach(var name in new[]{"Desktop","Downloads","Shortcuts","Servers","About","Appearance"}){
                                Buttons(dialog).Single(b=>b.Text==name && b.Parent.Dock==DockStyle.Left).PerformClick();
                                var panel=dialog.Controls.Find(name=="About"?"About":"Preferences",true).Single();
                                Check(panel.Visible && panel.Controls.Count>1,"settings page "+name);
                                CapturePanel(dialog,name+"Settings");
                                using(var probe=new RepaintProbe())
                                    foreach(var box in panel.Controls.OfType<ToggleSwitch>())
                                        Check(probe.Clean(box),"switch clears previous drawing on "+name+" "+box.Text);
                            }
                            CapturePanel(dialog,"AppearanceSettings");
                            var search=(TextBox)dialog.Controls.Find("SearchSettings",true).Single();
                            search.Text="autoplay";
                            var results=dialog.Controls.Find("Preferences",true).Single();
                            var toggle=results.Controls.OfType<ToggleSwitch>().Single();
                            Check(toggle.Text.Contains("Autoplay"),"search across settings sections");
                            toggle.Checked=true;Check(p.autoplay,"switch changes playback setting");toggle.Checked=false;
                            search.Text="no such control";
                            Check(results.Controls.Count==1 && results.Controls[0].Text.Contains("No settings"),"empty search feedback");
                            search.Clear();
                            using(var preview=new Timer{Interval=80}){
                                preview.Tick+=delegate{
                                    var picker=dialog.OwnedForms.FirstOrDefault(x=>x.Text=="Custom accent");
                                    if(picker==null)return;
                                    preview.Stop();
                                    try{
                                        var hex=(TextBox)picker.Controls.Find("Hex",true).Single();
                                        hex.Text="bad";
                                        Check(!Buttons(picker).Single(b=>b.Text=="Apply").Enabled,"reject incomplete accent");
                                        hex.Text="#006699";
                                        Check(Buttons(picker).Single(b=>b.Text=="Play").BackColor.ToArgb()==RGB(hex.Text).ToArgb(),"live accent preview");
                                        CapturePanel(picker,"Accent");
                                    }finally{picker.Close();}
                                };
                                preview.Start();
                                Buttons(dialog).Single(b=>b.Text.StartsWith("Custom accent")).PerformClick();
                            }
                            Check(p.customAccent==null,"cancel leaves saved accent intact");
                            visited=true;
                        }finally{dialog.Close();}
                    };
                    inspect.Start();f.Shortcut(Keys.F2);
                    await Until(()=>visited,"F2 opens native settings");
                }
                AuditPages(f);
            }
            static async Task QueueTests(Furrow f){
                var p=f.desktopPrefs;
                Check(InWindow(22,6,23) && InWindow(22,6,3) && !InWindow(22,6,6) && InWindow(0,0,15),"overnight download schedule and all-day window");
                p.startHour=(DateTime.Now.Hour+3)%24;p.endHour=(p.startHour+1)%24;
                p.quality=2;f.testAnswers.Enqueue(true);Shelf(f,"Queue season");
                await Until(()=>!f.working && f.ReadQueue().files.Count==4,"season stored in profile queue");
                Check(f.ReadQueue().files.All(x=>x.quality=="1080") && f.QualityName=="1080p where available","season quality is stored with the queue");p.quality=0;
                Shelf(f,"Move up");
                Check(f.ReadQueue().files[0].item=="episode:2","reorder queued episodes");
                Shelf(f,"Pause queue");
                Check(f.ReadQueue().paused,"queue pause persists");
                Shelf(f,"Resume queue");
                for(int i=0;i<3;i++)Shelf(f,"Unqueue");
                Check(!f.ReadQueue().paused && f.ReadQueue().files.Count==1,"remove queue entries");
                f.RunDueQueue();
                Check(!f.working && !f.Records().Any(),"scheduled transfer waits");
                var core=f.web.CoreWebView2;
                await core.ExecuteScriptAsync("window.savedStart=frOffline.start;frOffline.start=(op,args)=>op==='add'?null:savedStart.call(frOffline,op,args)");
                p.startHour=p.endHour=0;
                f.RunDueQueue();
                await Until(()=>!f.working && f.ReadQueue().files.First().failures==1,"failed queue item scheduled for retry");
                await core.ExecuteScriptAsync("frOffline.start=savedStart");
                var plan=f.ReadQueue();
                Check(plan.files[0].retry>DateTime.UtcNow.Ticks,"retry delay retained");
                plan.files[0].retry=0;f.SaveQueue(plan);
                p.limitKiB=512;
                var clock=System.Diagnostics.Stopwatch.StartNew();
                f.RunDueQueue();
                await Until(()=>!f.working && f.ReadQueue().files.Count==0,"automatic retry completes queued download");
                Check(clock.ElapsedMilliseconds>=850 && f.Records().Single().ready,"bandwidth cap paces real offline bytes");
                p.limitKiB=0;
                await f.PaceTransfer(52428800,1);
                p.limitKiB=1024;
                var pace=f.PaceTransfer(52428800+65536,1.1);
                await Task.WhenAny(pace,Task.Delay(3000));
                bool paced=pace.IsCompleted;p.limitKiB=0;await pace;
                Check(paced,"a speed limit set during a download does not count what came before it");
                await BesideTransfer(f);
                foreach(var d in f.Records().ToArray())await f.DeleteDownload(d);
                f.RenderLibrary();
            }
            // Hold one transfer open while playing a saved title and changing the queue.
            static async Task BesideTransfer(Furrow f){
                var core=f.web.CoreWebView2;
                var saved=f.Records().Single();
                var next=saved.item=="episode:3"?"episode:4":"episode:3";
                await core.ExecuteScriptAsync(@"window.realRead=frOffline.read;window.holdBlock=false;frOffline.read=t=>{
                    const reply=realRead(t);if(reply?.block)window.holdBlock=true;
                    return window.holdBlock?false:reply;
                }");
                f.Work(()=>f.QueueMovie(next));
                await WaitFor(core,"window.holdBlock");
                Check(f.working && f.transfer!=null && f.transfer.item==next,"transfer in progress");
                f.testAnswers.Enqueue(true);Shelf(f,"Queue season");
                await Until(()=>!f.asking && f.ReadQueue().files.Count==3,"queue a season beside a transfer");
                Shelf(f,"Unqueue");
                Check(f.working && f.transfer!=null && f.ReadQueue().files.Count==2,"edit the queue without ending the transfer");
                Shelf(f,"Play");
                await Until(()=>f.localView!=null && f.localView.CoreWebView2!=null,"play a saved title beside a transfer");
                await WaitFor(f.localView.CoreWebView2,"v.readyState>=2");
                await f.localView.ExecuteScriptAsync("v.pause();v.volume=.5;v.muted=true");
                f.PlayerAction("louder");f.PlayerAction("louder");f.PlayerAction("quieter");
                Check(await f.localView.ExecuteScriptAsync("Math.abs(v.volume-.55)<.001 && !v.muted")=="true","gamepad volume for downloads");
                f.RunRemote("up");f.RunRemote("up");f.RunRemote("down");
                Check(await f.localView.ExecuteScriptAsync("Math.abs(v.volume-.6)<.001")=="true","up and down change the volume of a download, as on the keyboard");
                Check(f.working && f.transfer!=null,"playback leaves the transfer running");
                f.CloseLocal();
                await core.ExecuteScriptAsync("frOffline.read=window.realRead;window.holdBlock=false");
                f.EditQueue(plan=>plan.files.Clear());
                f.SleepAfterDownloads(true);
                Shelf(f,"Pause download");
                await Until(()=>!f.working,"stop the held transfer");
                bool sleeps=f.sleepAfterDownloads;f.SleepAfterDownloads(false);
                Check(!sleeps,"pausing a download keeps the PC on");

                var record=f.Records().Single(d=>d.item==saved.item);
                record.seconds=20;record.duration=60;record.updated=DateTime.UtcNow.ToString("o");f.SaveRecord(record);
                f.CloseDownloads();
                synced=false;f.syncAfter=DateTime.MinValue;
                await Until(()=>!f.syncing,"idle progress sync");
                await f.SyncInBackground();
                record=f.ReadRecord(f.RecordFile(record));
                Check(synced && record.updated==null && record.seconds==20,"offline progress syncs while Downloads is closed");
                f.ShowDownloads();
                await Until(()=>f.downloadPanel!=null && f.library.Controls.Count>0 && !f.working,"reopen Downloads");
            }
            // Windows lists sound by session. A PC without a sound output has none.
            static async Task AudioName(Furrow f){
                await f.localView.CoreWebView2.CallDevToolsProtocolMethodAsync("Runtime.evaluate",f.json.Serialize(new {userGesture=true,
                    expression="window.tone=new AudioContext();{const o=tone.createOscillator(),g=tone.createGain();g.gain.value=.001;o.connect(g).connect(tone.destination);o.start()}"}));
                List<string> names=null;var wanted=AppName+"|"+Application.ExecutablePath;
                for(int i=0;i<60;i++){
                    await Task.Delay(100);
                    var processes=f.BrowserProcesses();
                    names=await Task.Run(()=>AudioSessions.Names(processes));
                    if(names.Count>0 && names.All(x=>x==wanted))break;
                }
                await f.localView.ExecuteScriptAsync("tone.close()");
                if(names.Count==0){Console.WriteLine("SKIP sound name: no sound output");return;}
                Check(names.All(x=>x==wanted),"Windows lists the sound as Furrow, with its icon: "+string.Join(", ",names));
            }
            // Speed tests that Silo sends elsewhere, limits, leaves to people or never answers.
            static async Task ProbeTests(Furrow f,Uri home,Uri fast){
                var core=f.web.CoreWebView2;
                var media=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);media.Start();
                for(int i=0;i<3;i++){var m=Serve(media,true,"M");}
                probeMedia="http://"+media.LocalEndpoint+"/";
                Func<string,Task> test=async mode=>{
                    probeMode=mode;f.routeTest=true;f.routeRetry=DateTime.MinValue;
                    await Until(()=>!f.routeTest && !f.measuringRoutes,"speed test, "+(mode??"plain"));
                };
                try{
                    await test("redirect");
                    Check(f.RouteStatus(fast).EndsWith(" Mbps"),"an address that sends media from another host has a speed: "+f.RouteStatus(fast));
                    Check(mediaHeaders!="" && mediaHeaders.IndexOf("Authorization",StringComparison.OrdinalIgnoreCase)<0 && mediaHeaders.IndexOf("X-Profile-Token",StringComparison.OrdinalIgnoreCase)<0,"that host never gets the sign-in");
                    await test("manual");
                    Check(f.RouteStatus(fast).EndsWith(" Mbps"),"a server that turned off automatic tests still allows this one: "+f.RouteStatus(fast));
                    await test("limit");
                    Check(f.RouteStatus(fast)=="Speed test limit reached. Try again in 40 s","a used-up speed test says so: "+f.RouteStatus(fast));
                    await test("hang");
                    Check(f.RouteStatus(fast)=="The speed test did not connect" && f.StallRoutes().Contains(fast),"an unanswered speed test keeps the address for buffering: "+f.RouteStatus(fast));
                    await core.ExecuteScriptAsync("window.realScope=frOffline.scope;frOffline.scope=()=>''");
                    f.routeTest=true;f.routeRetry=DateTime.MinValue;
                    await Until(()=>f.RouteStatus(fast)=="Sign in to Silo and choose your profile first","a speed test without a profile says what to do");
                    f.routeTest=false;await core.ExecuteScriptAsync("frOffline.scope=realScope");
                    await test(null);
                    await Until(()=>f.bestRoute==fast,"the faster address is offered again");
                }finally{probeMode=null;media.Stop();}
            }
            // Direct, CDN, CDN 2, 1080p, a lower 1080p transcode, and then Silo's own lowering.
            static async Task ChainTests(Furrow f,Uri home,Uri second){
                var core=f.web.CoreWebView2;var p=f.desktopPrefs;int before=probes;
                var last=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);last.Start();
                for(int i=0;i<4;i++){var c=Serve(last,true,"C");}
                var third=new Uri("http://"+last.LocalEndpoint+"/");
                Func<string,Task<bool>> page=async js=>await core.ExecuteScriptAsync("(()=>{try{return !!("+js+")}catch{return false}})()")=="true";
                Func<int,string,Task> arrived=async(count,name)=>{
                    await Until(()=>chainLog.Count>=count && f.watchPage!=null,name);
                    await WaitFor(core,"document.querySelector('video') && frRoutes.started()");
                };
                try{
                    f.SetRoute(third.AbsoluteUri,true);f.routeRetry=DateTime.MinValue;
                    await Until(()=>f.routeSpeeds.Count==3 && !f.measuringRoutes,"check three addresses");
                    Check(f.bestRoute==null && f.StallRoutes().SequenceEqual(new[]{second,third}),"buffering tries the other addresses in order");
                    chainFixture=true;chainLog.Clear();
                    await core.ExecuteScriptAsync(ChainPlayer+"history.pushState({},null,'/watch/movie:5?file=42');siloStart().then(siloVideo);void 0");
                    await arrived(1,"start on the usual address");
                    f.ForgetRoutes();f.routeRetry=DateTime.MinValue;
                    await Until(()=>f.routeSpeeds.Count==3 && !f.measuringRoutes && f.watchPage!=null,"addresses are checked even when playback starts first");
                    // Furrow's own detector: eight seconds without a picture.
                    await arrived(2,"step 1: buffering moves to the second address");
                    Check(f.server==second && f.homeServer==home && chainLog[1]=="B auto 1200 90000","the title continues at its own time, not the video clock: "+chainLog[1]);
                    Check(f.stallNotice.Visible,"a message says what changed");
                    await f.CheckStall();await core.ExecuteScriptAsync("siloLower(1300)");
                    await arrived(3,"step 2: Silo's own signal moves to the third address");
                    Check(f.server==third && f.homeServer==home && chainLog[2]=="C auto 1300 90000","quality stays the same while an address is left: "+chainLog[2]);
                    await f.CheckStall();await core.ExecuteScriptAsync("siloLower(1400)");
                    await arrived(4,"step 3: lower to 1080p");
                    Check(f.server==third && chainLog[3]=="C 1080p 1400 -" && f.stallNotice.Text.EndsWith("Now 1080p"),"1080p on the address already playing: "+chainLog[3]);
                    await core.ExecuteScriptAsync("siloPost('s/replan',{operation:'track_change',quality_preference:'auto'});void 0");
                    await Until(()=>chainLog.Count==5,"change the audio track");
                    Check(chainLog[4]=="!C 1080p - -","a track change keeps 1080p: "+chainLog[4]);
                    await f.CheckStall();await core.ExecuteScriptAsync("siloLower(1500)");
                    await arrived(6,"step 4: lower the bitrate at 1080p");
                    Check(chainLog[5]=="C 1080p-medium 1500 -" && f.stallNotice.Text.EndsWith("Now 1080p Medium"),"a 6 Mbps transcode: "+chainLog[5]);
                    await f.CheckStall();await core.ExecuteScriptAsync("siloLower(1600)");
                    await arrived(7,"step 5: the lowest 1080p bitrate");
                    Check(chainLog[6]=="C 1080p-low 1600 -","a 3 Mbps transcode: "+chainLog[6]);
                    await f.CheckStall();await core.ExecuteScriptAsync("siloLower(1700)");
                    await Until(()=>chainLog.Count==8,"after that Silo lowers quality itself");
                    Check(chainLog[7]=="!C auto - 4200" && f.server==third,"Silo's request is passed on unchanged: "+chainLog[7]);
                    Check(probes==before,"the whole chain runs no speed test");

                    // A new title starts with normal quality. A quality picked in Silo is left alone.
                    chainLog.Clear();
                    await core.ExecuteScriptAsync("history.pushState({},null,'/watch/movie:6?file=42');siloStart('2160p');void 0");
                    await Until(()=>chainLog.Count==1,"start another title");
                    Check(chainLog[0]=="C 2160p - 90000" && await page("frRoutes.lower()===''"),"another title keeps the quality chosen for it: "+chainLog[0]);
                    // A download can start while Furrow asks which address answers.
                    f.working=true;bool moved=await f.MoveStalled(second);await Task.Delay(300);f.working=false;
                    Check(!moved && f.routeTarget==null && f.server==third,"playback is not stopped for a move that a download blocks");
                    await core.ExecuteScriptAsync("history.pushState({},null,'/item/movie:sample')");
                    await Until(()=>f.watchPage==null && f.homeServer==null && f.server==home,"return to the usual address after the chain");

                    // An outage is not a slow address.
                    chainLog.Clear();last.Stop();
                    Check(!await Answers(third) && await Answers(home),"an address that is down is not used");
                }finally{
                    chainFixture=false;last.Stop();f.routeAvoid.Clear();f.SetRoute(third.AbsoluteUri,false);
                    if(f.stallNotice!=null)f.stallNotice.Hide();
                }
            }
            static async Task RouteTests(Furrow f,System.Net.Sockets.TcpListener listener){
                var one=new Uri("https://one.example/");var two=new Uri("https://two.example/");
                Func<int,int,RouteSpeed> speed=(kbps,ms)=>new RouteSpeed{serverId="s",profile="p",kbps=kbps,ms=ms,target=50000};
                Func<RouteSpeed,RouteSpeed,RouteSpeed,Uri> pick=(current,a,b)=>FastestRoute(current,new[]{new KeyValuePair<Uri,RouteSpeed>(one,a),new KeyValuePair<Uri,RouteSpeed>(two,b)});
                Check(pick(speed(10000,5),speed(20000,9),speed(30000,9))==two && pick(speed(10000,5),speed(80000,20),speed(400000,9))==two &&
                    pick(speed(60000,5),speed(400000,1),speed(400000,1))==null && pick(speed(10000,5),speed(11000,1),speed(9000,1))==null,"fastest address counts only useful speed");
                var foreign=speed(90000,1);foreign.serverId="x";var other=speed(90000,1);other.profile="x";var failed=speed(90000,1);failed.error="no";
                Check(pick(speed(10000,5),foreign,other)==null && pick(speed(10000,5),failed,null)==null && pick(failed,speed(90000,1),null)==null,"other servers, profiles and failed tests are never chosen");
                var rules=new Dictionary<Uri,string>();var usual=new Uri("https://usual.example/");
                Func<Uri,string> rule=uri=>rules.ContainsKey(uri)?rules[uri]:null;
                Func<bool,bool,Uri> choose=(busy,leave)=>ChooseRoute(usual,speed(10000,5),new List<KeyValuePair<Uri,RouteSpeed>>{
                    new KeyValuePair<Uri,RouteSpeed>(one,speed(9000,5)),new KeyValuePair<Uri,RouteSpeed>(two,speed(30000,5))},rule,busy,leave);
                Check(choose(false,false)==two && choose(false,true)==two,"automatic address choice");
                rules[two]="busy";Check(choose(false,false)==two && choose(true,false)==null && choose(true,true)==one,"busy hours leave an address out");
                rules[usual]="busy";Check(choose(true,false)==one,"busy hours leave the usual address when another works");
                rules[usual]="always";Check(choose(true,true)==null,"the usual address can be pinned");
                rules.Clear();rules[one]="always";Check(choose(true,false)==one,"a slower address can be pinned");
                Check(HideAddresses("a.example cdn.a.example A.EXAMPLE",new[]{"a.example","cdn.a.example"})=="<address 1> <address 2> <address 1>","report names addresses without showing them");
                var now=DateTime.UtcNow;
                var saved=SavedRouteSpeeds(now.ToString("u")+"    silo.cdn.ompremium.cc    140 / 720.5 / — Mbps",now);
                Check(saved.Count==2 && saved["silo.cdn.ompremium.cc"]==720500 && SavedRouteSpeeds(now.AddDays(-2).ToString("u")+"    x    1 / 2 / 3 Mbps",now).Count==0,"recent Omega speeds are a fallback");

                var hosts=OmegaHosts.Select(h=>new Uri("https://"+h+"/")).ToArray();var mixed=new[]{hosts[2],hosts[0],hosts[1]};
                Check(AfterRoute(hosts[0],mixed).SequenceEqual(new[]{hosts[1],hosts[2]}) && AfterRoute(hosts[1],mixed).SequenceEqual(new[]{hosts[2],hosts[0]}) &&
                    AfterRoute(usual,new[]{usual,two,one}).SequenceEqual(new[]{two,one}),"Omega goes from Direct to CDN to CDN 2");

                var core=f.web.CoreWebView2;var p=f.desktopPrefs;
                // This test connects at another path. Later checks reopen the earlier shelf offline.
                var shelfFile=Path.Combine(f.home,"last-shelf.txt");var lastShelf=File.ReadAllText(shelfFile);
                var quick=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);quick.Start();
                // Several loops, so an idle browser connection cannot hold up a page.
                for(int i=0;i<4;i++){var a=Serve(quick,true);if(i>0){var b=Serve(listener);}}
                var home=new Uri("http://"+listener.LocalEndpoint+"/");var fast=new Uri("http://"+quick.LocalEndpoint+"/");
                try{
                    await core.ExecuteScriptAsync("sessionStorage.removeItem('furrow.tuned.v1')");
                    routeProfile="one";quickProfile="two";
                    f.address.Text=home.AbsoluteUri;f.LoadServer();
                    p.fastRoute=true;f.SetRoute(fast.AbsoluteUri,true);
                    Check(f.RouteAddresses().Single()==fast,"include another address of this server");
                    await Until(()=>f.measuredRoutes!=DateTime.MinValue && !f.measuringRoutes,"check both addresses");
                    Check(probes==0,"checking addresses runs no speed test");
                    Check(f.bestRoute==null && f.RouteStatus(fast)=="Another profile is selected there","an address with another profile is not used");
                    quickProfile="one";f.ForgetRoutes();f.routeRetry=DateTime.MinValue;
                    await Until(()=>f.measuredRoutes!=DateTime.MinValue && !f.measuringRoutes,"check again after changing profile");
                    Check(probes==0 && f.bestRoute==null && f.RouteStatus(fast)=="Ready","an address is ready without a speed test");
                    bool stayed=false,testing=false,shown=false;int ticks=0;string seen="";
                    using(var press=new Timer{Interval=100}){
                        press.Tick+=delegate{
                            var dialog=f.OwnedForms.FirstOrDefault(w=>w.Text=="Furrow settings");
                            if(dialog==null)return;
                            var body=(BufferedFlow)dialog.Controls.Find("Preferences",true).Single();
                            Func<string,bool> says=text=>body.Controls.OfType<Label>().Any(l=>l.Text.Contains(text));
                            seen=string.Join(" | ",body.Controls.OfType<Label>().Select(l=>l.Text).Where(t=>t.Length<90));
                            if(ticks++==0){
                                dialog.FormClosing+=(s,e)=>{seen+=" closed: "+e.CloseReason+" by "+new System.Diagnostics.StackTrace().ToString().Split('\n').Skip(1).Take(14).Aggregate("",(a,b)=>a+b.Trim()+"; ");};
                                body.Controls.OfType<Button>().Single(b=>b.Text=="Test speeds now").PerformClick();return;
                            }
                            stayed=true;testing|=says("Testing…");
                            shown=!f.routeTest && !says("Testing…") && says(f.RouteStatus(fast)) && says(f.RouteStatus(home)) && says("typical");
                            if(shown || ticks>250){press.Stop();dialog.Close();}
                        };
                        press.Start();f.OpenSettings("Servers");
                    }
                    Check(stayed,"settings stay open during a speed test");
                    if(!testing || !shown)Console.WriteLine("Settings after "+ticks+" ticks, testing="+testing+", wanted "+f.routeTest+" "+f.RouteStatus(home)+" "+f.RouteStatus(fast)+": "+seen);
                    Check(testing && shown,"settings show the test and then its results");
                    await Until(()=>f.bestRoute==fast && f.routeOffer!=null,"the faster address is offered");
                    Check(probes==2 && !f.routeTest,"speeds are tested once, on request "+probes);
                    f.ForgetRoutes();f.routeRetry=DateTime.MinValue;
                    for(int i=0;i<1000 && !f.measuringRoutes;i++)await Task.Delay(10);
                    Check(f.measuringRoutes && probes==2,"another address check is running");
                    f.routeTest=true;
                    await Until(()=>f.measuredRoutes!=DateTime.MinValue && !f.measuringRoutes,"the check finishes");
                    f.routeRetry=DateTime.MinValue;
                    await Until(()=>probes==4 && !f.routeTest && f.bestRoute==fast,"a speed test asked for during a check still runs");
                    Console.WriteLine("Measured: "+f.RouteStatus(home)+" and "+f.RouteStatus(fast));
                    Check(f.SpeedHistory.Any(x=>x.address==fast.AbsoluteUri) && f.RouteHistory(fast).Contains("typical") && File.Exists(f.HistoryFile),"speed history is kept");
                    await ProbeTests(f,home,fast);
                    f.SetRouteRule(fast,"busy");f.SaveDesktopPreferences();f.ReadDesktopPreferences();p=f.desktopPrefs;
                    Check(f.RouteRule(fast)=="busy" && p.busyStart==18 && p.busyEnd==23,"address rules persist");
                    f.SetRouteRule(fast,"always");f.SetRouteRule(home,"always");
                    Check(f.RouteRule(fast)==null && f.RouteRule(home)=="always","only one address is pinned");
                    f.SetRouteRule(home,null);
                    var report=await f.TestReport();
                    Check(report.Contains("Several addresses: on") && report.Contains("<address ") && !report.Contains(home.Host),"test report hides every address");
                    Exception failure=null;bool opened=false;
                    using(var inspect=new Timer{Interval=100}){
                        inspect.Tick+=delegate{
                            var dialog=f.OwnedForms.FirstOrDefault(w=>w.Text=="Furrow settings");
                            if(dialog==null)return;
                            inspect.Stop();
                            try{
                                var body=(BufferedFlow)dialog.Controls.Find("Preferences",true).Single();
                                CheckRows(body);
                                opened=body.Controls.OfType<ToggleSwitch>().Count(t=>t.Checked)==3 && body.Controls.OfType<Label>().Any(l=>l.Text==f.RouteStatus(fast));
                                CapturePanel(dialog,"FastestAddress");
                            }catch(Exception e){failure=e;}
                            finally{dialog.Close();}
                        };
                        inspect.Start();f.OpenSettings("Servers");
                    }
                    Check(opened && failure==null,"fastest address settings "+failure);

                    Func<string,Task> play=async item=>{
                        await core.ExecuteScriptAsync("history.pushState({},null,'/item/"+item+"');document.body.append(' ')");
                        await Until(()=>f.CurrentItem()==item && f.watchPage==null && f.routeOffer!=null,"choose "+item);
                        await f.OfferRoute();
                        await core.ExecuteScriptAsync("history.pushState({},null,'/watch/"+item+"');fetch('/api/v2/playback/start',{method:'POST',body:'{\"file_id\":42}'}).catch(()=>{});void 0");
                    };
                    routeStarts="";
                    await play("movie:9");
                    await Until(()=>f.homeServer==home && f.routeStarted && f.watchPage!=null,"playback opens on the faster address");
                    Check(f.server==fast && f.CurrentItem()=="movie:9" && routeStarts=="B","one playback session, on the faster address "+routeStarts);
                    Check(File.ReadAllText(f.ServerFile)==home.AbsoluteUri && p.servers[0]==home.AbsoluteUri,"the usual address stays saved");
                    f.SaveSession();
                    Check(p.page==null || p.page.StartsWith(home.AbsoluteUri,StringComparison.Ordinal),"session restores on the usual address");
                    await WaitFor(core,"frOffline.scope() && (frMoments.tick(1,100,false,false),frMoments.mark(12,''))");
                    await f.CarryMoments();
                    Check(f.carried.Count==1 && File.Exists(f.CarriedFile),"moments saved there are kept for the usual address");
                    f.ShowDownloads();
                    await Until(()=>f.homeServer==null && f.server==home && f.downloadPanel!=null && !f.working,"Downloads returns to the usual address");
                    Check(f.CurrentItem()=="movie:9" && f.carried.Count==0 && !File.Exists(f.CarriedFile) &&
                        await core.ExecuteScriptAsync("JSON.parse(localStorage.getItem('furrow.studio.1.'+frOffline.scope())).moments.some(m=>m.id==='movie:9'&&m.time===12)")=="true","moments return with playback");
                    // This shelf already holds the sample film, which later checks use.
                    bool wasRegistered=registered,wasCompleted=completed,wasSmart=smartFixture;
                    var shelfBefore=f.Records().Select(d=>d.item).OrderBy(x=>x).ToArray();
                    Check(!shelfBefore.Contains("episode:4") && f.DownloadRoute()==fast,"downloads can use the faster address");
                    smartFixture=true;fileStarts="";
                    // Opening Downloads starts a refresh. Work ignores a request made during it.
                    await Idle(f);f.Work(()=>f.QueueMovie("episode:4"));
                    try{await Until(()=>!f.working && f.Records().Any(d=>d.item=="episode:4" && d.ready),"download from the faster address");}
                    catch(Exception){Console.WriteLine("Download state: working="+f.working+" status="+f.transferStatus.Text+" files="+fileStarts+" records="+string.Join(",",f.Records().Select(d=>d.item+":"+d.ready)));throw;}
                    var copy=f.Records().Single(d=>d.item=="episode:4");
                    Check(fileStarts=="B" && new FileInfo(f.MediaFile(copy)).Length==TestVideo().Length,"the faster address served the whole file "+fileStarts);
                    Check(copy.extras==ExtrasDone && Directory.GetFiles(f.shelf,Hash(copy.id)+".*.cues").Length==1,"subtitles come with a fast download");
                    f.Work(()=>f.DeleteDownload(copy));
                    await Until(()=>!f.working && f.Records().Select(d=>d.item).OrderBy(x=>x).SequenceEqual(shelfBefore),"remove only the fast download");
                    Check(Directory.GetFiles(f.shelf,Hash(copy.id)+".*").Length==0,"removing a download removes its subtitles");
                    registered=wasRegistered;completed=wasCompleted;smartFixture=wasSmart;
                    f.CloseDownloads();

                    routeStarts="";
                    await play("movie:7");
                    await Until(()=>f.homeServer==home && f.routeStarted && f.watchPage!=null,"play on the faster address again");
                    await core.ExecuteScriptAsync("frRoutes.stalled=()=>{frRoutes.stalled=()=>false;return true}");
                    await Until(()=>f.homeServer==null && f.server==home && f.watchPage!=null && routeStarts=="BA","buffering moves playback to the other address");
                    Check(f.stallNotice.Visible && f.stallNotice.Text.Contains("Now on "),"a message names the new address");
                    Check(f.CurrentItem()=="movie:7" && f.Avoided(fast) && f.bestRoute==null,"the buffering address is left alone");
                    f.routeAvoid.Clear();
                    await core.ExecuteScriptAsync("history.pushState({},null,'/item/movie:sample')");
                    await Until(()=>f.watchPage==null && f.bestRoute==fast,"the address is available again");

                    await ChainTests(f,home,fast);

                    f.routeTest=true;f.routeRetry=DateTime.MinValue;
                    await Until(()=>f.bestRoute==fast && f.routeOffer!=null,"test speeds again");
                    routeStarts="";quickBroken=true;
                    await play("movie:8");
                    await Until(()=>f.homeServer==null && routeStarts=="A" && f.watchPage!=null,"a failed address plays on the usual one");
                    Check(f.server==home && f.CurrentItem()=="movie:8" && f.bestRoute==null && f.RouteStatus(fast).StartsWith("Had trouble"),"a failed address is left alone");
                    await core.ExecuteScriptAsync("history.pushState({},null,'/item/movie:sample')");
                    await Until(()=>f.watchPage==null,"leave the fallback player");
                }finally{
                    routeProfile=null;quickBroken=false;p.fastRoute=false;p.routes=null;p.routeRules=null;p.busyStart=p.busyEnd=0;p.page=null;f.ForgetRoutes();f.SaveDesktopPreferences();
                    quick.Stop();
                    File.WriteAllText(shelfFile,lastShelf);
                }
            }
            static async Task AlertTests(Furrow f){
                var p=f.desktopPrefs;int start=p.startHour,end=p.endHour;var folder=f.shelf;
                p.startHour=(DateTime.Now.Hour+3)%24;p.endHour=(p.startHour+1)%24;
                try{
                    f.RenderLibrary();Shelf(f,"Tell me about new");
                    await Until(()=>f.ReadAlerts(folder).Count==1,"follow a show for new episodes");
                    var show=f.ReadAlerts(folder)[0];
                    Check(show.series=="series:sample" && show.known.Count==4 && p.alerts,"released episodes are known and alerts are on");
                    f.lastAlert=null;f.episodeCheck=DateTime.MinValue;f.CheckEpisodes();
                    await Until(()=>!f.checkingEpisodes && f.episodeCheck>DateTime.UtcNow,"check for new episodes");
                    Check(f.lastAlert==null,"nothing new, no alert");
                    f.EditAlerts(folder,list=>{list[0].known.Remove("episode:4");list[0].download=true;});
                    f.episodeCheck=DateTime.MinValue;f.CheckEpisodes();
                    await Until(()=>f.lastAlert!=null && !f.checkingEpisodes,"a new episode alert");
                    Check(f.lastAlert.StartsWith("New episode: Demo series · S1 E4") && f.alertItem=="episode:4" && f.ReadQueue().files.Any(x=>x.item=="episode:4") &&
                        f.ReadAlerts(folder)[0].known.Count==4,"the alert names the episode and queues it once "+f.lastAlert);
                    f.EditQueue(q=>q.files.Clear());
                    f.shelfSettings.PerformClick();Shelf(f,"Stop alerts");
                    Check(f.ReadAlerts(folder).Count==0,"stop episode alerts");
                    f.shelfSettings.PerformClick();
                    var now=await f.Ask(f.ownerKey,"now",new {item="episode:2"});
                    Check(now.series_title=="Demo series" && now.episode_number==2,"now playing details");
                }finally{
                    File.Delete(AlertsPath(folder));f.alertItem=null;
                    p.startHour=start;p.endHour=end;p.alerts=false;f.ConfigureTray();f.SaveDesktopPreferences();
                }
            }
            static string Signed(RemoteServer r,string client,long count,string action){
                using(var hmac=new System.Security.Cryptography.HMACSHA256(r.key))
                    return client+"|"+count+"|"+action+"|"+BitConverter.ToString(hmac.ComputeHash(System.Text.Encoding.ASCII.GetBytes(r.session+"|"+client+"|"+count+"|"+action))).Replace("-","").ToLowerInvariant();
            }
            static void InspectDialog(Furrow f,string title,string capture,Action open){
                Exception failure=null;bool seen=false;
                using(var timer=new Timer{Interval=100}){
                    timer.Tick+=delegate{
                        var dialog=f.OwnedForms.FirstOrDefault(w=>w.Text==title);if(dialog==null)return;
                        timer.Stop();
                        try{seen=true;CapturePanel(dialog,capture);}catch(Exception e){failure=e;}finally{dialog.Close();}
                    };
                    timer.Start();open();
                }
                Check(seen && failure==null,capture+" dialog "+failure);
            }
            static async Task WindowsTests(Furrow f){
                var p=f.desktopPrefs;
                // Screens and HDR. The fake display never changes the real one.
                var real=f.displays;var change=f.setHdr;
                Console.WriteLine("Displays: "+string.Join(", ",ReadDisplays().Select(x=>x.name+" HDR "+x.hdr)));
                var log="";var device=Screen.FromControl(f).DeviceName;
                var fake=new Display{device=device,name="TV",path="tv",hdr=true};
                try{
                    f.displays=()=>new List<Display>{fake};
                    f.setHdr=(d,on)=>{log+=on?"+":"-";d.hdrOn=on;return true;};
                    Check(!f.EnableHdr() && log=="","HDR is left alone by default");
                    p.autoHdr=true;
                    Check(f.EnableHdr() && log=="+" && File.ReadAllText(f.HdrMarker)=="tv","HDR on for playback");
                    f.RestoreHdr();
                    Check(log=="+-" && !File.Exists(f.HdrMarker),"HDR off after playback");
                    fake.hdrOn=true;Check(f.EnableHdr() && f.hdrDisplay==null && log=="+-","HDR that was already on stays on");
                    File.WriteAllText(f.HdrMarker,"tv");f.RecoverHdr();
                    Check(log=="+--" && !File.Exists(f.HdrMarker) && !fake.hdrOn,"HDR is restored after a crash");
                    fake.hdr=false;Check(!f.EnableHdr() && !f.HdrReady && log=="+--","a screen without HDR is not changed");
                    p.screen="tv";Check(f.FullscreenTarget().DeviceName==device,"chosen fullscreen screen");
                    p.screen="gone";Check(f.FullscreenTarget().DeviceName==device,"a missing screen falls back");
                }finally{f.displays=real;f.setHdr=change;p.autoHdr=false;p.screen=null;}

                bool slept=false;var sleep=f.suspend;
                f.suspend=()=>slept=true;p.alerts=true;f.ConfigureTray();
                try{
                    f.SleepAfterDownloads(true);
                    for(int i=0;i<6;i++)f.PowerTick();
                    Check(f.stayAwake!=null && f.stayAwake.Visible && f.lastAlert.Contains("sleep") && !slept,"one minute warning before sleep");
                    f.stayAwake.PerformClick();for(int i=0;i<6;i++)f.PowerTick();
                    Check(!f.sleepAfterDownloads && !f.stayAwake.Visible && !slept,"stay awake cancels sleep");
                    f.SleepAfterDownloads(true);f.pcSleepAt=DateTime.UtcNow.AddSeconds(-1);f.quietChecks=5;f.PowerTick();
                    Check(slept && !f.sleepAfterDownloads,"sleep once downloads finish");
                }finally{f.suspend=sleep;p.alerts=false;f.ConfigureTray();}

                Func<string,string,string,string,double,ViewedDay> row=(day,item,title,series,seconds)=>new ViewedDay{day=day,item=item,title=title,series=series,seconds=seconds};
                var rows=new[]{row("2026-12-01","movie:1","Film",null,3600),row("2026-12-02","episode:1","A","Show",5400),row("2026-12-02","episode:2","B","Show",1800),row("2025-01-01","movie:2","Old",null,60)};
                var year=ViewingSummary(rows,"2026");
                Check(year.StartsWith("3 h 0 min watched on 2 days") && year.Contains("1 film   ·   2 episodes") && year.Contains("Show   ·   2 h 0 min") && !year.Contains("Old") &&
                    ViewingSummary(rows,"2024").StartsWith("Nothing"),"viewing summary");
                InspectDialog(f,"Furrow   /   Viewing stats","ViewingStats",f.ShowViewing);
                // Another profile watched last. Its history is not this one's to show or delete.
                var last=f.Viewing.profile;var here=f.json.Deserialize<string[]>(await f.SafeScope())[2];string shown=null;
                f.Viewing.days.Add(new ViewedDay{day="2024-05-01",profile="someone",item="movie:9",title="Private film",seconds=600});
                f.Viewing.profile="someone";
                using(var look=new Timer{Interval=100}){
                    look.Tick+=delegate{
                        var dialog=f.OwnedForms.FirstOrDefault(w=>w.Text=="Furrow   /   Viewing stats");if(dialog==null)return;
                        look.Stop();shown=f.Viewing.profile;dialog.Close();
                    };
                    look.Start();f.OpenViewing();
                    for(int i=0;i<50 && shown==null;i++)await Task.Delay(100);
                }
                f.Viewing.days.RemoveAll(x=>x.profile=="someone");f.Viewing.profile=last;
                Check(shown==here,"viewing stats belong to the profile that is open: "+(shown==here));
                f.CloseDownloads();f.Viewing.shelves.Clear();f.ShowDownloads();await Task.Delay(500);await Until(()=>f.library.Controls.Count>0 && !f.working,"open Downloads for the stats");
                string owner;Check(f.Viewing.shelves.TryGetValue(Path.GetFileName(f.shelf),out owner) && owner==here,"offline viewing is counted before a title was ever played online");
                Check(f.UpdateJumpList(),"taskbar shortcuts");

                f.StartRemote(System.Net.IPAddress.Loopback);
                var r=f.remote;var root="http://"+r.host;
                using(var client=new System.Net.Http.HttpClient()){
                    Func<string,string,string,string,Task<int>> send=async (path,body,host,origin)=>{
                        using(var message=new System.Net.Http.HttpRequestMessage(body==null?System.Net.Http.HttpMethod.Get:System.Net.Http.HttpMethod.Post,root+path)){
                            if(body!=null)message.Content=new System.Net.Http.StringContent(body);
                            if(host!=null)message.Headers.Host=host;
                            if(origin!=null)message.Headers.Add("Origin",origin);
                            using(var reply=await client.SendAsync(message))return (int)reply.StatusCode;
                        }
                    };
                    var page=await client.GetStringAsync(root+"/");
                    Check(page.Contains("Furrow remote") && !page.Contains(r.code),"phone page has no code in it");
                    var good=Signed(r,"0123456789abcdef",1,"state");
                    Check(await send("/do",good,null,null)==200,"signed remote request");
                    Check(await send("/do",good,null,null)==403,"a repeated request is refused");
                    Check(await send("/do","0123456789abcdef|2|toggle|"+new string('0',64),null,null)==403 && await send("/do",Signed(r,"0123456789abcdef",3,"close"),null,null)==403,"unsigned and unknown commands are refused");
                    Check(await send("/do",Signed(r,"0123456789abcdef",4,"state"),"evil.example",null)==403 && await send("/do",Signed(r,"0123456789abcdef",5,"state"),null,"http://evil.example")==403 &&
                        await send("/settings",null,null,null)==404,"other sites and paths are refused");
                    InspectDialog(f,"Furrow   /   Phone remote","PhoneRemote",f.ShowRemote);
                    f.StopRemote();bool closed=false;
                    try{await send("/",null,null,null);}catch(System.Net.Http.HttpRequestException){closed=true;}
                    Check(closed && f.remote==null,"the remote stops");
                }
                f.CloseDownloads();
                Check(await Task.Run(()=>HandOver(f.PipeName,"format")) && f.openCommand==null,"unknown launch commands are ignored");
                await Task.Delay(300);
                Check(await Task.Run(()=>HandOver(f.PipeName,"downloads")),"hand a taskbar shortcut to the open window");
                await Until(()=>f.downloadPanel!=null && f.openCommand==null && !f.working && f.shelf!="","the Downloads shortcut opens Downloads");
                f.RenderLibrary();
            }
            // Interruptions, failures and leftovers found by reading the whole app.
            static async Task Idle(Furrow f){
                for(int i=0;i<300 && (f.working || f.checkingEpisodes);i++)await Task.Delay(50);
                if(f.working || f.checkingEpisodes)throw new Exception("Still busy");
            }
            static async Task ReviewTests(Furrow f){
                var core=f.web.CoreWebView2;var p=f.desktopPrefs;int start=p.startHour,end=p.endHour;
                Action wait=()=>{p.startHour=(DateTime.Now.Hour+3)%24;p.endHour=(p.startHour+1)%24;};
                Func<string,Task> save=async item=>{f.Work(()=>f.QueueMovie(item));await Idle(f);};
                Func<Task> clear=async ()=>{f.EditQueue(q=>{q.files.Clear();q.paused=false;});await Idle(f);foreach(var x in f.Records().ToArray())await f.DeleteDownload(x);f.transfer=null;};
                wait();
                try{
                    await save("episode:3");
                    var d=f.Records().Single();var path=f.MediaFile(d);var original=File.ReadAllBytes(path);
                    bool refused=false;
                    using(new FileStream(f.RecordFile(d),FileMode.Open,FileAccess.Read,FileShare.Read))
                        try{f.LocalChoice(d,"delay:0.5");}catch(IOException){refused=true;}
                    Check(!refused,"a locked file does not interrupt the offline player");
                    Action<bool> unfinished=part=>{
                        File.Delete(path+".part");File.WriteAllBytes(part?path+".part":path,original);if(part)File.Delete(path);
                        d=f.Records().Single();d.ready=false;d.size=original.Length;d.validator="\"fixture\"";f.SaveRecord(d);f.RenderLibrary();fileStarts="";
                    };
                    Func<bool> whole=()=>f.Records().Single().ready && File.Exists(path) && !File.Exists(path+".part") && File.ReadAllBytes(path).SequenceEqual(original);
                    unfinished(true);Shelf(f,"Resume download");await Idle(f);
                    Check(whole(),"a download stopped after its last byte can finish: "+f.transferStatus.Text);
                    unfinished(true);File.WriteAllBytes(path+".part",original.Concat(new byte[16]).ToArray());
                    f.RenderLibrary();Shelf(f,"Resume download");await Idle(f);
                    Check(whole(),"a partial file that is too long starts again: "+f.transferStatus.Text);
                    unfinished(false);Shelf(f,"Resume download");await Idle(f);
                    Check(whole() && fileStarts=="","a finished file is kept when Furrow closed before saving its record: "+f.transferStatus.Text+" downloads "+fileStarts);

                    File.Delete(path+".part");File.WriteAllBytes(path,original);await clear();
                    p.alerts=true;f.ConfigureTray();f.lastAlert=null;
                    await core.ExecuteScriptAsync("window.savedStart=frOffline.start;frOffline.start=(op,args)=>op==='complete'?null:savedStart.call(frOffline,op,args)");
                    await save("episode:3");
                    await core.ExecuteScriptAsync("frOffline.start=savedStart");
                    Check(f.Records().Single().ready && f.lastAlert!=null && f.lastAlert.StartsWith("Download complete"),"a saved title is not reported as stopped when Silo misses the last message: "+f.lastAlert);
                    p.alerts=false;f.ConfigureTray();await clear();

                    f.EditQueue(q=>{q.files.Add(new PendingFile{item="episode:3",title="Three"});q.files.Add(new PendingFile{item="episode:4",title="Four"});});
                    await core.ExecuteScriptAsync(@"window.savedAsk=frOffline.ask;window.savedAnswer=frOffline.answer;window.extrasAsked=window.letGo=false;
                        frOffline.ask=(op,args)=>{if(op==='extras')window.extrasAsked=true;return savedAsk.call(frOffline,op,args)};
                        frOffline.answer=t=>extrasAsked&&!letGo?false:savedAnswer.call(frOffline,t)");
                    p.startHour=p.endHour=0;f.RunDueQueue();
                    await WaitFor(core,"window.extrasAsked",15000);
                    f.PauseDownload();await core.ExecuteScriptAsync("window.letGo=true");await Idle(f);
                    var plan=f.ReadQueue();
                    Check(plan.paused && plan.files.Count==1,"pausing while subtitles are saved also pauses the queue");
                    wait();await core.ExecuteScriptAsync("frOffline.ask=savedAsk;frOffline.answer=savedAnswer");
                    await clear();

                    await save("episode:3");d=f.Records().Single();d.extras=0;f.SaveRecord(d);
                    const string network="Network.emulateNetworkConditions";
                    await core.CallDevToolsProtocolMethodAsync("Network.enable","{}");
                    await core.CallDevToolsProtocolMethodAsync(network,"{\"offline\":true,\"latency\":0,\"downloadThroughput\":-1,\"uploadThroughput\":-1}");
                    for(int i=0;i<3;i++)await f.SaveMissingExtras();
                    await core.CallDevToolsProtocolMethodAsync(network,"{\"offline\":false,\"latency\":0,\"downloadThroughput\":-1,\"uploadThroughput\":-1}");
                    await core.CallDevToolsProtocolMethodAsync("Network.disable","{}");
                    await f.SaveMissingExtras();
                    Check(f.Records().Single().extras==ExtrasDone,"subtitles are saved after the connection returns "+f.Records().Single().extras);

                    // Episode alerts.
                    var folder=f.shelf;
                    Action<string> follow=missing=>{
                        File.Delete(AlertsPath(folder));
                        f.EditAlerts(folder,list=>list.Add(new ShowAlert{series="series:sample",title="Demo series",item="episode:1",download=true,
                            known=new[]{"episode:1","episode:2","episode:3","episode:4"}.Where(x=>x!=missing).ToList()}));
                    };
                    Func<Task> check=async ()=>{f.episodeCheck=DateTime.MinValue;f.CheckEpisodes();await Idle(f);};
                    p.alerts=true;f.ConfigureTray();
                    follow("episode:4");f.EditQueue(q=>q.files.Clear());
                    using(new FileStream(f.QueuePath,FileMode.Open,FileAccess.Read,FileShare.None))await check();
                    await check();
                    Check(f.ReadQueue().files.Any(x=>x.item=="episode:4"),"a new episode is not forgotten when the queue is busy");
                    f.EditQueue(q=>q.files.Clear());follow("episode:3");f.lastAlert=null;await check();
                    Check(!f.ReadQueue().files.Any() && f.lastAlert!=null && !f.lastAlert.Contains("Added"),"a saved episode is not queued again: "+f.lastAlert);
                    File.Delete(AlertsPath(folder));f.alertItem=null;p.alerts=false;f.ConfigureTray();

                    d=f.Records().Single();d.duration=100;d.seconds=96;
                    Check(f.LocalSource(d).Contains("\",0,{"),"a watched title starts from the beginning");
                    await clear();

                    var smart=f.ReadSmart();
                    smart.shows=new List<Follow>{new Follow{item="episode:bad",series="series:bad",title="Broken show"},new Follow{item="episode:1",series="series:sample",title="Demo series"}};
                    smart.paused=false;f.WriteSmart(smart);
                    await core.ExecuteScriptAsync("frOffline.start=(op,args)=>args.item==='episode:bad'?null:savedStart.call(frOffline,op,args)");
                    f.Work(f.RefreshDownloads);await Idle(f);
                    await core.ExecuteScriptAsync("frOffline.start=savedStart");
                    Check(f.Records().Count(x=>x.ready && x.smart=="series:sample")==3,"one unavailable show does not stop the other followed shows: "+f.transferStatus.Text);
                    smart.shows.Clear();f.WriteSmart(smart);await clear();

                    smartFixture=false;
                    var lower=f.json.Deserialize<Download>(await f.Receive(await f.BeginRequest("add",new {item="movie:sample",quality="720"})));
                    Check(lower.file=="43","720p picks 1080p rather than 4K when there is no 720p: "+lower.version);
                    smartFixture=true;
                    string problem=null;
                    try{await f.Request("remove",new {id="gone"});}catch(Exception e){problem=e.Message;}
                    Check(problem==null,"a download already removed from Silo can be removed here: "+problem);

                    // Backup.
                    var options=File.Exists(f.OptionsFile)?File.ReadAllLines(f.OptionsFile):null;int zoom=f.zoom;
                    File.Delete(f.OptionsFile);f.zoom=100;f.reduceMotion=false;
                    var text=await f.CreateBackup();
                    f.zoom=150;f.reduceMotion=true;f.ApplyOptions(true);
                    await f.RestoreBackup(text);
                    Check(f.zoom==100 && !f.reduceMotion,"restoring a backup made with standard appearance brings it back: zoom "+f.zoom);
                    var backup=f.json.Deserialize<BackupFile>(text);backup.moments="{\"furrow\":\"moments\",\"version\":1,\"moments\":[]}";
                    var told=await f.RestoreBackup(f.json.Serialize(backup));
                    Check(!told.Contains("were added"),"a backup without new moments does not claim to add some: "+told);
                    p=f.desktopPrefs;wait();
                    if(options==null)File.Delete(f.OptionsFile);else File.WriteAllLines(f.OptionsFile,options);
                    f.zoom=zoom;f.reduceMotion=false;if(options!=null)f.ReadOptions();f.ApplyOptions(false);

                    f.StartRemote(System.Net.IPAddress.Loopback);
                    var r=f.remote;string last=null;
                    for(int i=1;i<=201;i++){
                        last=RemoteCommand(r,Signed(r,i.ToString("x16"),1,"state"));
                        // The phone page asks for the session again after a refusal.
                        if(last==null)last=RemoteCommand(r,Signed(r,i.ToString("x16"),2,"state"));
                    }
                    f.StopRemote();
                    Check(last=="state","the phone remote still answers after 200 page loads");

                    var one=ViewingSummary(new[]{new ViewedDay{day="2026-12-01",item="movie:1",title="Film",seconds=3600}},"2026");
                    Check(RemoteMoved("192.168.1.20:5000",new[]{System.Net.IPAddress.Parse("192.168.1.31")}) && !RemoteMoved("192.168.1.31:5000",new[]{System.Net.IPAddress.Parse("192.168.1.31")}),"a remote code for an old PC address is replaced");
                    Check(one.Contains("on 1 day\r") && one.Contains("1 film ") && !one.Contains("1 films"),"one day and one film read correctly");

                    using(var other=new Form()){
                        bool taken=RegisterHotKey(other.Handle,1,0x4006,(uint)Keys.F7);
                        p.globalKeys=true;bool ok=f.ApplyMediaKeys();
                        Check(!ok && p.globalKeys,"a shortcut conflict at startup keeps the setting on");
                        f.ReleaseMediaKeys();p.globalKeys=false;if(taken)UnregisterHotKey(other.Handle,1);
                    }

                    var real=f.displays;var change=f.setHdr;
                    var fake=new Display{device=Screen.FromControl(f).DeviceName,name="TV",path="tv",hdr=true};bool stuck=true;
                    f.displays=()=>new List<Display>{fake};f.setHdr=(x,on)=>{if(!on && stuck)return false;x.hdrOn=on;return true;};p.autoHdr=true;
                    try{
                        f.EnableHdr();f.RestoreHdr();stuck=false;f.hdrIdle=DateTime.MinValue;f.HdrTick();
                        Check(!fake.hdrOn && !File.Exists(f.HdrMarker),"HDR is turned off on a later try when Windows refuses the first");
                    }finally{f.hdrDisplay=null;f.ClearHdrMarker();f.displays=real;f.setHdr=change;p.autoHdr=false;}

                    // Playback state on the streaming page.
                    f.CloseDownloads();f.barTimer.Stop();
                    await core.ExecuteScriptAsync("window.savedNight=window.frNight;window.frNight=()=>'unavailable';history.pushState({},null,'/watch/episode:1')");
                    await Until(()=>f.watchPage!=null,"open the streaming player");
                    p.night=true;await f.ApplyNight();
                    Check(f.Text.Contains("Night sound"),"the title bar explains missing night sound");
                    f.nightBlocked=true;
                    await core.ExecuteScriptAsync("history.pushState({},null,'/watch/episode:2')");
                    await Until(()=>f.CurrentItem()=="episode:2","play the next title");await Task.Delay(100);
                    Check(!f.nightBlocked,"night sound is tried again for the next title");
                    await core.ExecuteScriptAsync("window.frNight=savedNight;window.missed=0;frOffline.ask=(op,args)=>op==='now'&&!missed++?null:savedAsk.call(frOffline,op,args)");
                    p.night=false;f.nightBlocked=false;f.nowItem=null;
                    for(int i=1;i<70 && f.nowTitle==null;i++){f.Watching(i,1200,false);await Task.Delay(100);}
                    Check(f.nowTitle!=null,"viewing stats recover when the first title lookup fails");
                    await core.ExecuteScriptAsync("frOffline.ask=savedAsk;history.pushState({},null,'/item/episode:1')");
                    await Until(()=>f.watchPage==null,"leave the streaming player");await Task.Delay(100);
                    Check(f.Text==AppName,"the title bar is cleared after playback: "+f.Text);
                    f.Text=AppName;f.Watching(0,0,false);f.barTimer.Start();

                    p.tray=true;f.ConfigureTray();f.MinimiseToTray();
                    Check(f.trayHidden && !f.Visible,"hide in the tray");
                    await Task.Run(()=>HandOver(f.PipeName,"show"));await Task.Delay(500);
                    Check(!f.trayHidden && f.Visible,"starting Furrow again shows the window that is already open");
                    if(f.trayHidden)f.ReturnFromTray();
                    p.tray=false;f.ConfigureTray();
                    f.ShowDownloads();
                    await Until(()=>f.downloadPanel!=null && !f.working && f.shelf!="" && f.ownerKey!="","Downloads after the review checks");
                }finally{
                    p=f.desktopPrefs;p.startHour=start;p.endHour=end;p.alerts=p.night=p.tray=false;f.SaveDesktopPreferences();f.ConfigureTray();
                }
            }
            static async Task PlayerExtras(Furrow f,Download d){
                var core=f.localView.CoreWebView2;d=f.ReadRecord(f.RecordFile(d));
                Check(d.extras==ExtrasDone && d.markers.Length==2 && f.LocalSubtitles(d).Single().language=="en","subtitles and skip points saved with a download");
                Check(await core.ExecuteScriptAsync("subs.options.length===2&&subs.value==='-1'&&rate.value==='1'")=="true","offline subtitle and speed choices");
                await core.ExecuteScriptAsync("v.muted=true;v.pause();v.currentTime=1.2");
                await WaitFor(core,"!skip.hidden&&skip.textContent==='Skip intro'");
                f.PlayerAction("subs");
                await WaitFor(core,"text?.mode==='showing'&&text.cues.length===1");
                Check(await core.ExecuteScriptAsync("text.cues[0].text==='<b>Saved</b> line'")=="true","saved subtitles appear offline");
                using(var shot=File.Create(Path.Combine(reportDir,"OfflinePlayer.png")))
                    await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,shot);
                f.PlayerAction("accept");
                await WaitFor(core,"v.currentTime>=3&&skip.hidden");
                Check(true,"skip intro offline");
                await core.ExecuteScriptAsync("v.pause();setRate(1.5)");
                await Until(()=>f.desktopPrefs.offlineRate==1.5 && f.desktopPrefs.subtitleLanguage=="en","speed and subtitle language are remembered");
                Check(await core.ExecuteScriptAsync("v.playbackRate===1.5&&v.preservesPitch")=="true" && f.LocalSource(d).Contains("\"pick\":0"),"the next title uses the same choices");
                await core.ExecuteScriptAsync("setLook(2,0);setDelay(.5)");
                await Until(()=>f.desktopPrefs.subtitleLook=="2,0" && f.ReadRecord(f.RecordFile(d)).subtitleDelay==.5,"subtitle size, position and timing are remembered");
                Check(await core.ExecuteScriptAsync("text.cues[0].startTime===1&&navigator.mediaSession.metadata.title.includes('S1 E1')")=="true","subtitle timing and media controls title");
                Check(f.LocalSource(d).Contains("\"look\":[2,0]") && f.LocalSource(f.ReadRecord(f.RecordFile(d))).Contains("\"delay\":0.5"),"subtitle choices return with the title");
                Check(await core.ExecuteScriptAsync("frNight(v,true)")=="\"on\"" && await core.ExecuteScriptAsync("frNight(v,false)")=="\"off\"","night sound can read a saved file");
                await core.ExecuteScriptAsync("showPeek({clientX:line.getBoundingClientRect().left+line.offsetWidth/2})");
                await WaitFor(core,"!peek.hidden&&preview.readyState>=2&&preview.currentTime>1");
                Check(true,"timeline preview for a download");
                using(var shot=File.Create(Path.Combine(reportDir,"OfflineControls.png")))
                    await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,shot);
                await core.ExecuteScriptAsync("peek.hidden=true;v.currentTime=5;v.play()");
                await Until(()=>f.Viewing.days.Any(x=>x.item==d.item && x.series=="Demo series" && x.seconds>.5),"watching a download counts towards viewing stats");
                await core.ExecuteScriptAsync("v.pause()");
                f.SaveViewing();f.viewing=null;
                Check(f.Viewing.lastItem==d.item && f.Viewing.days.Count>0,"viewing stats persist");
                await core.ExecuteScriptAsync("setLook(1,1);setDelay(0);setRate(1);setSubs(-1);v.currentTime=0;v.muted=false");
                await Until(()=>f.desktopPrefs.offlineRate==1 && f.desktopPrefs.subtitleLanguage=="","offline choices reset");
                await BackupTests(f);
            }
            static async Task BackupTests(Furrow f){
                var p=f.desktopPrefs;var folder=p.downloadFolder;int limit=p.limitKiB;
                p.limitKiB=2048;
                var text=await f.CreateBackup();
                Check(p.limitKiB==2048 && text.Contains("\"furrow\":\"backup\"") && !text.Contains("Authorization") && !text.Contains(f.home.Replace("\\","\\\\")),"backup leaves out sign-ins and PC folders");
                p.limitKiB=0;p.x=77;
                Check((await f.RestoreBackup(text)).StartsWith("Settings") && f.desktopPrefs.limitKiB==2048 && f.desktopPrefs.x==77 && f.desktopPrefs.downloadFolder==folder,"restore keeps this PC's window and folder");
                bool refused=false;
                try{await f.RestoreBackup("{\"furrow\":\"moments\"}");}catch(InvalidDataException){refused=true;}
                Check(refused && f.desktopPrefs.limitKiB==2048,"other files are refused without changes");
                f.desktopPrefs.limitKiB=limit;f.SaveDesktopPreferences();
            }
            static async Task FolderTests(Furrow f){
                var start=f.DownloadRoot;
                var folder=Path.Combine(Path.GetTempPath(),"Furrow test "+Guid.NewGuid().ToString("N"));
                var before=f.Records().OrderBy(d=>d.id).Select(d=>d.id+new FileInfo(f.MediaFile(d)).Length).ToArray();
                Func<bool> intact=()=>f.Records().OrderBy(d=>d.id).Select(d=>d.id+new FileInfo(f.MediaFile(d)).Length).SequenceEqual(before);
                try{
                    bool stopped=false;
                    try{await f.MoveDownloads(folder,text=>{},()=>true,true);}catch(OperationCanceledException){stopped=true;}
                    Check(stopped && f.DownloadRoot==start && intact() && Shelves(folder).Length==0,"stopping a move keeps the original downloads");
                    Check(await f.MoveDownloads(folder,text=>{},()=>false,true),"copy downloads to another drive");
                    Check(f.DownloadRoot==folder && f.shelf.StartsWith(folder) && intact() && Shelves(start).Length==0,"copied downloads replace the original folder");
                    f.desktopPrefs=new DesktopPreferences();f.ReadDesktopPreferences();
                    Check(f.DownloadRoot==folder,"download folder persists");
                    bool refused=false;
                    try{f.CheckTarget(folder,Path.Combine(folder,"inside"));}catch(InvalidOperationException){refused=true;}
                    Check(refused && LocalFolder(@"\\server\share")==null && LocalFolder("downloads")==null,"unsafe download folders rejected");
                    await f.MoveDownloads(start,text=>{},()=>false);
                    Check(f.DownloadRoot==start && f.desktopPrefs.downloadFolder==null && intact(),"return to the default folder");
                }finally{
                    if(Directory.Exists(folder))Directory.Delete(folder,true);
                }
                f.RenderLibrary();
            }
            static async Task EpisodeButtons(Furrow f)
            {
                var core=f.web.CoreWebView2;
                await core.ExecuteScriptAsync("history.pushState({},null,'/item/episode:1')");
                await Until(()=>f.CurrentItem()=="episode:1","episode download route");
                f.RenderLibrary();
                smartFixture=true;
                f.testAnswers.Enqueue(false);
                Shelf(f,"Follow with Smart");
                await Until(()=>!f.working && f.testAnswers.Count==0 && !f.ReadSmart().shows.Any(),"cancel following");
                ControlEventHandler cancel=null;
                cancel=(s,e)=>{
                    if(e.Control.Text!="Cancel download")return;
                    f.library.ControlAdded-=cancel;
                    f.BeginInvoke(new Action(()=>Shelf(f,"Cancel download")));
                };
                f.library.ControlAdded+=cancel;
                f.testAnswers.Enqueue(true);
                Shelf(f,"Download whole season");
                await Until(()=>!f.working&&!f.Records().Any()&&f.transferStatus.Text.Contains("cancelled"),"cancel stops a season and removes only the incomplete transfer");
                await QueueTests(f);
                await AlertTests(f);
                await WindowsTests(f);
                await ReviewTests(f);
                // One failure must not end the season, even outside the scheduled hours.
                f.desktopPrefs.startHour=(DateTime.Now.Hour+3)%24;f.desktopPrefs.endHour=(f.desktopPrefs.startHour+1)%24;
                await core.ExecuteScriptAsync(@"window.savedStart=frOffline.start;window.failedAdd=false;
                    frOffline.start=(op,args)=>op==='add'&&args.item==='episode:2'&&!failedAdd?(failedAdd=true,null):savedStart.call(frOffline,op,args)");
                f.testAnswers.Enqueue(true);
                Shelf(f,"Download whole season");
                await Until(()=>!f.working && f.Records().Count(d=>d.ready)==3,"season continues after a failed episode");
                await core.ExecuteScriptAsync("frOffline.start=savedStart");
                Check(f.ReadQueue().files.Single().item=="episode:2" && f.ReadQueue().files.Single().failures==1,"failed episode waits in the queue");
                f.EditQueue(q=>q.files[0].retry=0);
                f.RunDueQueue();
                await Until(()=>!f.working && f.Records().Count(d=>d.ready)==4 && f.ReadQueue().files.Count==0,"season download");
                f.desktopPrefs.startHour=f.desktopPrefs.endHour=0;
                await WaitFor(core,"document.querySelector('.fr-show')?.innerText.includes('4 episodes')");
                Check(await core.ExecuteScriptAsync("document.querySelectorAll('.fr-show').length===1 && document.querySelector('.fr-show h3').textContent==='Demo series'")=="true","saved episodes grouped by show");
                await FolderTests(f);
                var first=f.Records().Single(d=>d.item=="episode:1");
                Check(f.NextLocal(first)==null,"offline autoplay defaults off");
                await Choose(f,"Desktop preferences","Autoplay downloaded episodes");
                f.ReadDesktopPreferences();
                Check(f.NextLocal(first).item=="episode:2" && f.NextLocal(f.Records().Single(d=>d.item=="episode:4"))==null,"autoplay selects only the contiguous saved episode");
                Check(f.DiskUsage(f.Records()).Contains("Manual 1") && f.DiskUsage(f.Records()).Contains("Smart 0"),"saved storage breakdown");
                await WaitFor(core,"document.querySelector('.fr-surface')?.innerText.includes('Storage on this PC')");
                Check(await core.ExecuteScriptAsync("document.querySelector('.fr-surface').innerText.includes('Partial')")=="true","storage breakdown rendered inside Silo");
                await WaitFor(core,"document.querySelectorAll('.fr-cover img').length===4");
                Check(first.cover!=null && await core.ExecuteScriptAsync("document.querySelectorAll('.fr-cover img').length===4")=="true","season thumbnails cached and rendered");
                using(var shot=File.Create(Path.Combine(reportDir,"DownloadManager.png")))
                    await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,shot);
                f.desktopPrefs.compact=true;await f.UpdateAppearance();
                Check(await core.ExecuteScriptAsync("document.querySelector('.fr-cover')?.offsetWidth===42")=="true","compact layout reduces download artwork size");
                var priorSize=f.ClientSize;
                var priorState=f.WindowState;
                f.WindowState=FormWindowState.Normal;f.ClientSize=new Size(620,400);
                f.web.ZoomFactor=2;await Task.Delay(250);
                Check(await core.ExecuteScriptAsync("(()=>{const d=document.querySelector('.fr-surface');return d.scrollWidth<=d.clientWidth+1&&d.getBoundingClientRect().right<=innerWidth})()")=="true","downloads fit narrow window at 200 percent");
                using(var shot=File.Create(Path.Combine(reportDir,"NarrowDownloads.png")))
                    await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,shot);
                f.ClientSize=priorSize;f.WindowState=priorState;
                f.desktopPrefs.compact=false;await f.UpdateAppearance();
                f.PlayLocal(first);
                await Until(()=>f.localView!=null && f.localView.CoreWebView2!=null,"offline autoplay player ready");
                await WaitFor(f.localView.CoreWebView2,"v.readyState>=2");
                await PlayerExtras(f,first);
                f.RunRemote("next");
                await Until(()=>f.localItem=="episode:2","Next on the phone remote opens the next saved episode");
                f.CloseLocal();await Idle(f);
                f.PlayLocal(first);
                await Until(()=>f.localView!=null && f.localView.CoreWebView2!=null,"play the first episode again");
                await WaitFor(f.localView.CoreWebView2,"v.readyState>=2");
                f.StartEpisodes(2,false);
                await f.localView.CoreWebView2.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                    f.json.Serialize(new {expression="v.currentTime=59.7;v.play()",userGesture=true}));
                await Until(()=>f.localItem=="episode:2" && f.localView.CoreWebView2!=null,"offline next episode opens");
                await WaitFor(f.localView.CoreWebView2,"v.currentTime>0 && !v.paused");
                Check(await f.localView.ExecuteScriptAsync("v.currentTime>0 && !v.paused && !v.muted")=="true","offline autoplay starts media with audio");
                await AudioName(f);
                await f.localView.ExecuteScriptAsync("v.currentTime=48");
                await Until(()=>f.keepWatching.Visible,"offline countdown appears on final episode");
                await f.localView.ExecuteScriptAsync("v.currentTime=59.8");
                await Until(()=>f.localView==null && !f.working,"episode timer prevents offline autoplay");
                await Choose(f,"Desktop preferences","Autoplay downloaded episodes");
                await Until(()=>f.Records().All(d=>d.updated==null),"finished episodes synced");
                f.testAnswers.Enqueue(false);
                Shelf(f,"Remove watched");
                Check(f.Records().Count()==4 && f.testAnswers.Count==0,"keep watched episodes when declined");
                f.testAnswers.Enqueue(true);
                Shelf(f,"Remove watched");
                await Until(()=>!f.working && f.Records().Select(d=>d.item).OrderBy(x=>x).SequenceEqual(new[]{"episode:3","episode:4"}),"remove watched episodes only");
                for(int i=1;i>=0;i--){
                    f.testAnswers.Enqueue(true);
                    Shelf(f,"Remove");
                    await Until(()=>!f.working && f.Records().Count()==i,"remove episode");
                }
                f.shelfSettings.PerformClick();
                f.testAnswers.Enqueue(true);
                Shelf(f,"Smart Downloads");
                await Until(()=>!f.working && f.Records().Count(d=>d.ready)==3,"follow episode");
                Shelf(f,"Pause Smart");
                Check(f.ReadSmart().paused,"paused Smart Downloads");
                Shelf(f,"Resume Smart");
                await Until(()=>!f.working && !f.ReadSmart().paused,"resume Smart Downloads");
                Shelf(f,"Refresh now");
                await Until(()=>!f.working && f.Records().Count()==3,"refresh smart shelf");
                f.shelfSettings.PerformClick();
                ControlEventHandler stop=null;
                stop=(s,e)=>{
                    if(!e.Control.Text.StartsWith("Pause download"))return;
                    f.library.ControlAdded-=stop;
                    f.BeginInvoke(new Action(()=>Shelf(f,"Pause download")));
                };
                f.library.ControlAdded+=stop;
                f.Work(f.RefreshDownloads);
                await Until(()=>!f.working && f.ReadSmart().paused,"stop running smart refresh");
                f.shelfSettings.PerformClick();
                Shelf(f,"Resume Smart");
                await Until(()=>!f.working && !f.ReadSmart().paused,"restart after pause");
                f.shelfSettings.PerformClick();
                Shelf(f,"Keep");
                Check(f.Records().Count(d=>d.smart==null)==1,"manual copy retained");
                f.shelfSettings.PerformClick();
                Shelf(f,"Stop following");
                Check(!f.ReadSmart().shows.Any() && f.Records().All(d=>d.smart==null),"unfollow retains copies");
                f.shelfSettings.PerformClick();
                foreach(var d in f.Records().ToArray())await f.DeleteDownload(d);
                smartFixture=false;
                await core.ExecuteScriptAsync("history.pushState({},null,'/item/movie:sample')");
                await Until(()=>f.CurrentItem()=="movie:sample","return to film download route");
                f.RenderLibrary();
            }

            // Each navigation creates a fresh document. Restore the fixture profile
            // through the same request path used by Silo after a page load.
            static async Task MomentsRoute(Furrow f,string id)
            {
                for(int n=0;n<100;n++){
                    var ok=await f.web.ExecuteScriptAsync(@"(()=>{
                      if(!window.frMoments||document.readyState!=='complete'||decodeURIComponent(location.pathname)!=='"+id+@"')return false;
                      if(!frOffline.scope())fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':'studio','X-Silo-Device-Id':'fixture',Authorization:'fixture'}});
                      return !!frOffline.scope();
                    })()");
                    if(ok=="true")return;
                    await Task.Delay(80);
                }
                throw new Exception("Moments route "+id);
            }

            static async Task MomentsPlayback(Furrow f)
            {
                var core=f.web.CoreWebView2;
                await core.ExecuteScriptAsync(@"sessionStorage.removeItem('furrow.tuned.v1');location.assign('/')");
                await MomentsRoute(f,"/");
                await core.ExecuteScriptAsync(@"frMoments.open('My Moments');document.querySelector('.fs-body .fs-line button').click()");
                await MomentsRoute(f,"/watch/episode:1");
                // Uncompressed mono audio drives a real HTMLMediaElement clock.
                await core.ExecuteScriptAsync(@"(()=>{
                  const buffer=new ArrayBuffer(480044),view=new DataView(buffer);
                  for(const [pos,value] of [[0,'RIFF'],[8,'WAVEfmt '],[36,'data']])
                    [...value].forEach((c,i)=>view.setUint8(pos+i,c.charCodeAt(0)));
                  for(const [pos,value] of [[4,480036],[16,16],[24,8000],[28,8000],[40,480000]])view.setUint32(pos,value,true);
                  for(const [pos,value] of [[20,1],[22,1],[32,1],[34,8]])view.setUint16(pos,value,true);
                  new Uint8Array(buffer,44).fill(128);
                  const v=document.createElement('video');document.body.prepend(v);
                  v.onseeked=()=>{window.bookmarkSeek=v.currentTime;v.pause()};
                  v.muted=true;v.src=URL.createObjectURL(new Blob([buffer],{type:'audio/wav'}));v.play();
                })()");
                await WaitFor(core,"window.bookmarkSeek!=null");
                var clock=await core.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');return [window.bookmarkSeek,v.currentTime,v.paused,v.readyState]})()");
                Check(await core.ExecuteScriptAsync("window.bookmarkSeek>=8 && window.bookmarkSeek<11")=="true","bookmark navigates and seeks HTML player "+clock);
                await core.ExecuteScriptAsync("document.querySelector('video').onseeked=null");
                await Task.Delay(550);
                Check(await core.ExecuteScriptAsync("!!document.querySelector('.fs-toast')")=="true","HTML pause overlay");
                f.desktopPrefs.globalKeys=true;
                if(f.ApplyMediaKeys()){
                    SendMessage(f.Handle,0x312,new IntPtr(712),IntPtr.Zero);
                    await WaitFor(core,"document.querySelector('video').currentTime>=18");
                    Check(await core.ExecuteScriptAsync("document.querySelector('video').currentTime>=18")=="true","global forward command moves the playback clock");
                    f.ReleaseMediaKeys();
                }
                f.desktopPrefs.globalKeys=false;
                f.ToggleStats();
                await Until(()=>f.stats.Visible && f.stats.Text.Contains("dropped"),"streaming playback statistics");
                f.ToggleStats();
                f.desktopPrefs.autoMini=true;
                using(var other=new Form{Opacity=0,ShowInTaskbar=false}){
                    other.Show();other.Activate();
                    await f.MiniOnSwitch();
                    Check(!f.mini,"paused video stays in the main window");
                    await core.ExecuteScriptAsync("document.querySelector('video').play()");
                    await WaitFor(core,"!document.querySelector('video').paused");
                    await f.MiniOnSwitch();
                    Check(f.automaticMini && f.TopMost,"app switch during playback opens automatic mini player");
                    // The invisible test window may not take foreground focus from another app.
                    f.OnActivated(EventArgs.Empty);
                    Check(!f.mini && !f.TopMost,"activation restores automatic mini player");
                }
                f.desktopPrefs.autoMini=false;f.SaveDesktopPreferences();
                f.StartEpisodes(1,true);
                await core.ExecuteScriptAsync("document.querySelector('video').currentTime=46");
                await Until(()=>f.keepWatching.Visible,"streaming countdown appears");
                await core.ExecuteScriptAsync("document.querySelector('video').currentTime=12");
                await Until(()=>!f.keepWatching.Visible,"seeking away hides countdown");
                await core.ExecuteScriptAsync("document.querySelector('video').currentTime=47");
                await Until(()=>f.keepWatching.Visible,"countdown returns near end");
                f.keepWatching.PerformClick();
                Check(!f.sleepTimer.Enabled && !f.keepWatching.Visible && !f.IsDisposed,"Keep watching cancels scheduled close");
                f.StartEpisodes(2,false);
                await core.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');v.currentTime=59.8;v.play()})()");
                await Until(()=>f.episodesLeft==1,"natural end counts one episode");
                await Task.Delay(1100);
                Check(f.episodesLeft==1,"ended video is counted only once");
                f.CancelEpisodeSleep();
                await core.ExecuteScriptAsync("frMoments.open('Previously On');document.querySelector('.fs-body button').click()");
                await Task.Delay(550);
                await MomentsRoute(f,"/watch/episode:1");
                Check(await core.ExecuteScriptAsync("frMoments.tick(20,60,false,false).seek===0")=="true","recap first clip seeks to watched interval");
                await core.ExecuteScriptAsync("frMoments.tick(11,60,false,false)");
                await MomentsRoute(f,"/");
                await core.ExecuteScriptAsync("location.assign('/watch/episode:1')");
                await MomentsRoute(f,"/watch/episode:1");
                Check(await core.ExecuteScriptAsync("frMoments.tick(1.5,60,false,false).seek===undefined && !frMoments.tick(60,60,true,true).stop")=="true","Silo owns episode transitions");
                var stopped=f.CurrentItem();
                f.StartSleep(TimeSpan.Zero,false);
                f.SleepTick(null,EventArgs.Empty);
                await Until(()=>f.watchPage==null && f.CurrentItem()==stopped,"sleep returns browser playback to title");
            }

        }
    }
}

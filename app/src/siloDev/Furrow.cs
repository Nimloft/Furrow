using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow : Form
    {
        // Quadratic curves from assets/branding/turn.svg, converted for GDI+.
        static void Curve(System.Drawing.Drawing2D.GraphicsPath p,float cx,float cy,float x,float y){
            var a=p.GetLastPoint();
            p.AddBezier(a.X,a.Y,(a.X+2*cx)/3,(a.Y+2*cy)/3,(x+2*cx)/3,(y+2*cy)/3,x,y);
        }
        internal static void TurnMark(Graphics g,Rectangle box,Color colour){
            var state=g.Save();
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.TranslateTransform(box.X,box.Y);
            bool compact=box.Width<=40;
            float grid=compact?16f:32f;
            g.ScaleTransform(box.Width/grid,box.Height/grid);
            using(var path=new System.Drawing.Drawing2D.GraphicsPath())
            using(var brush=new SolidBrush(colour)){
                if(compact){
                    // Pixel-aligned optical master from turn-compact.svg.
                    path.AddLine(1,15,1,5);Curve(path,1,1,5,1);
                    path.AddLines(new[]{new Point(15,1),new Point(13,4),new Point(5,4)});
                    Curve(path,4,4,4,5);path.AddLine(4,5,4,8);
                    Curve(path,7,6,14,6);Curve(path,7,8,4,13);path.CloseFigure();
                    path.AddLine(6,15,6,15);Curve(path,7,10,14,8);Curve(path,9,11,9,15);path.CloseFigure();
                    path.AddLine(11,15,11,15);Curve(path,11,12,14,10);Curve(path,13,13,14,15);path.CloseFigure();
                }else{
                path.AddLine(3,30,3,10);
                Curve(path,3,3,10,3);
                path.AddLines(new[]{new Point(30,3),new Point(26,9),new Point(11,9)});
                Curve(path,9,9,9,11);
                path.AddLine(9,11,9,16);
                Curve(path,15,12,27,12);
                Curve(path,13,15,9,25);
                path.CloseFigure();
                path.AddLine(12,30,12,30);
                Curve(path,14,18,28,15);
                Curve(path,18,20,18,30);
                path.CloseFigure();
                path.AddLine(21,30,21,30);
                Curve(path,21,23,28,19);
                Curve(path,25,24,27,30);
                path.CloseFigure();
                }
                g.FillPath(brush,path);
            }
            g.Restore(state);
        }

        Icon themedIcon;
        void ApplyBrand(Theme p){
            splash.BackColor=RGB(p.Base);
            splash.ForeColor=RGB(p.Primary);
            using(var stream=typeof(Furrow).Assembly.GetManifestResourceStream("TurnIcon")){
                var previous=themedIcon;
                Icon=themedIcon=new Icon(stream,32,32);
                if(previous!=null)previous.Dispose();
            }
        }

        sealed class StartupLogo : Control
        {
            readonly Timer frames=new Timer{Interval=16};
            readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
            double progress;
            System.Threading.Tasks.TaskCompletionSource<bool> firstReveal=new System.Threading.Tasks.TaskCompletionSource<bool>();
            public System.Threading.Tasks.Task FirstReveal {get{return firstReveal.Task;}}
#if SMOKE
            public int PaintedFrames {get;private set;}
#endif
            public StartupLogo(){
                DoubleBuffered=true;
                Dock=DockStyle.Fill;
                ResizeRedraw=true;
                frames.Tick+=delegate{
                    if(!Visible || !clock.IsRunning)return;
                    // WebView startup can occupy the UI thread. Never skip the entire
                    // reveal on a delayed tick, even on a cold start.
                    progress=Math.Min(1,progress+Math.Min(48,clock.Elapsed.TotalMilliseconds)/1550);
                    clock.Restart();
                    Refresh();
                    if(progress>=1){
                        frames.Stop();
                        firstReveal.TrySetResult(true);
                    }
                };
                Hide();
            }
            public void Start(bool still){
                frames.Stop();
                if(FirstReveal.IsCompleted)firstReveal=new System.Threading.Tasks.TaskCompletionSource<bool>();
                progress=still?1:0;
                Show();BringToFront();Refresh();
                if(still){firstReveal.TrySetResult(true);return;}
                clock.Restart();
                frames.Start();
            }
            public void Dismiss(){frames.Stop();Hide();firstReveal.TrySetResult(true);}
            protected override void OnPaint(PaintEventArgs e){
#if SMOKE
                if(Visible&&frames.Enabled&&progress>0&&progress<1)PaintedFrames++;
#endif
                int x=Width/2,y=Height/2;
                double reveal=Math.Min(1,progress/.67);
                double t=1-Math.Pow(1-reveal,3);
                int target=Math.Max(132,Math.Min(320,Math.Min(Width,Height)/4));
                int size=(int)(target*(.68+.32*t+.04*Math.Sin(Math.PI*reveal)));
                var accent=Color.FromArgb((int)(255*Math.Min(1,.25+progress*1.6)),ForeColor);
                var box=new Rectangle(x-size/2,y-34-size/2,size,size);
                var state=e.Graphics.Save();
                e.Graphics.SetClip(new Rectangle(box.X,box.Y,(int)(size*(.04+.96*reveal*reveal*(3-2*reveal))),size));
                TurnMark(e.Graphics,box,accent);
                e.Graphics.Restore(state);
                using(var font=new Font("Segoe UI",Math.Max(28,target/6),FontStyle.Bold,GraphicsUnit.Pixel))
                using(var brush=new SolidBrush(Color.FromArgb((int)(255*Math.Min(1,Math.Max(0,(progress-.36)/.4))),ForeColor)))
                using(var format=new StringFormat{Alignment=StringAlignment.Center})
                    e.Graphics.DrawString("Furrow",font,brush,x,y+target/2-26+(int)(14*Math.Max(0,1-progress/.76)),format);
            }
            protected override void Dispose(bool disposing){
                if(disposing)frames.Dispose();
                base.Dispose(disposing);
            }
        }
        readonly StartupLogo splash=new StartupLogo();
        int startupTicket;
        async void RevealWhenReady(int ticket)
        {
            try{
                for(int i=0;i<100 && !IsDisposed && ticket==startupTicket && splash.Visible;i++){
                    var ready=await web.ExecuteScriptAsync(@"(()=>{
                      const b=document.body;
                      if(!b)return false;
                      const text=b.innerText.trim();
                      if(!text || /^loading[. …]*$/i.test(text))return false;
                      return !!b.querySelector('form,input,video,main section,main h1,button,a[href]') || text.length>30;
                    })()");
                    if(ready=="true")break;
                    await System.Threading.Tasks.Task.Delay(120);
                }
            }catch(InvalidOperationException){}
            await splash.FirstReveal;
            if(!IsDisposed && ticket==startupTicket && !setup.Visible){
                splash.Dismiss();web.Focus();
            }
        }

        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill };
        readonly Panel setup = new CanvasPanel();
        readonly TextBox address = new TextBox { Width = 530, Top = 52 };
        readonly Label status = new Label { Top = 94, Width = 530, Height = 60 };
        readonly Button connect = new ActionButton { Text = "Connect", Width = 128, Height = 40, Top = 164, FlatStyle = FlatStyle.Flat };
        readonly string home;
        Uri server;
        Button downloads;
        bool fullscreen;
        bool alreadyRetried=false,automaticRetry,restartRequested,recovering;
        readonly DateTime launchedAt=DateTime.UtcNow;
        void RecoverBrowser(){
            if(IsDisposed||Disposing||recovering)return;
            recovering=true;
            startupTicket++;
            automaticRetry=!alreadyRetried&&!working&&watchPage==null&&localView==null&&
                DateTime.UtcNow-launchedAt<TimeSpan.FromSeconds(30);
            if(automaticRetry){
                Log("Browser stopped during startup. Retrying once.");
                restartRequested=true;Close();return;
            }
            splash.Dismiss();
            var recovery=new CanvasPanel{Dock=DockStyle.Fill,BackColor=BackColor};
            var restart=ShelfButton("Restart Furrow",()=>{restartRequested=true;Close();},true);
            recovery.Controls.Add(restart);
            recovery.Resize+=delegate{restart.Location=new Point((recovery.Width-restart.Width)/2,recovery.Height/2+20);};
            recovery.Paint+=(s,e)=>{
                int x=Math.Max(16,(recovery.Width-420)/2);
                Ink(e.Graphics,"Silo disconnected",new Rectangle(x,recovery.Height/2-70,420,40),"Segoe UI",24,ForeColor,true);
                Ink(e.Graphics,"The browser stopped. Restart Furrow to reconnect.",new Rectangle(x,recovery.Height/2-24,420,28),"Segoe UI",15,RGB(Palette.Muted));
            };
            Controls.Add(recovery);recovery.BringToFront();restart.Focus();
        }
        FormWindowState priorState;
        Rectangle priorBounds;

#if !SMOKE
        [STAThread]
        static int Main(string[] args)
        {
            if(args.Length==1 && args[0]=="--check"){
                try{
                    if(string.IsNullOrEmpty(Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString()))return 2;
                    return 0;
                }catch(Exception){return 1;}
            }
            if(args.Length==2 && args[0]=="--verify-update"){
                try{
                    string version=BuildVersion.ToString(3);
                    string hash=VerifiedDigest(version,File.ReadAllBytes(Path.Combine(args[1],"SHA256SUMS")),File.ReadAllText(Path.Combine(args[1],"SHA256SUMS.sig")));
                    using(var file=File.OpenRead(Path.Combine(args[1],Installer(version))))VerifyInstaller(file,hash);
                    return 0;
                }catch(Exception){return 1;}
            }
            Application.EnableVisualStyles();
            InstallCrashHandlers();
            string open=args.Length==2 && args[0]=="--open" && Array.IndexOf(OpenCommands,args[1])>=0?args[1]:null;
            Log("Furrow "+BuildVersion.ToString(3)+" starting");
            var form=new Furrow{alreadyRetried=Array.IndexOf(args,"--recovered")>=0};
            if(open!=null){
                if(HandOver(form.PipeName,open)){form.Dispose();return 0;}
                form.RequestOpenLater(open);
            }
            // Starting Furrow again shows the window that is open, or hidden in the tray, instead
            // of a second copy that shares its settings and downloads.
            bool first=true;
            System.Threading.Mutex running=null;
            try{running=new System.Threading.Mutex(false,form.PipeName,out first);}
            catch(UnauthorizedAccessException){first=false;}
            if(!first && open==null && HandOver(form.PipeName,"show")){form.Dispose();if(running!=null)running.Dispose();return 0;}
            Application.Run(form);
            if(running!=null)running.Dispose();
            if(form.restartRequested){
                try{
                    System.Diagnostics.Process.Start(Application.ExecutablePath,form.automaticRetry?"--recovered":"");
                }catch(Exception ex){
                    Log("Restart failed: "+ex.Message);
                    MessageBox.Show("Please reopen Furrow to reconnect to Silo.",AppName);
                    return 1;
                }
            }
            return 0;
        }

#endif
        // Keep the resizable Windows frame, system menu and native drag/snap.
        protected override CreateParams CreateParams {
            get { var cp=base.CreateParams;cp.Style&=~0x00C00000;return cp; }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
        readonly CanvasPanel caption=new CanvasPanel{Dock=DockStyle.Top,Height=34,BackColor=Color.FromArgb(15,16,18)};
        Button historyBack;
        Button CaptionAction(string label,string glyph,Action action){
            var b=new DesktopButton{AccessibleName=label,Text=glyph,Font=new Font("Segoe MDL2 Assets",10),
                FlatStyle=FlatStyle.Flat,Dock=DockStyle.Right,Width=46,ForeColor=Color.WhiteSmoke,BackColor=caption.BackColor};
            b.FlatAppearance.BorderSize=0;
            b.FlatAppearance.MouseOverBackColor=label=="Close"?Color.Firebrick:Color.FromArgb(49,50,54);
            b.Click+=delegate{action();};
            caption.Controls.Add(b);
            return b;
        }
        void BuildCaption(){
            historyBack=CaptionAction("Back (Alt+Left)","\uE72B",()=>Shortcut(Keys.Alt|Keys.Left));
            historyBack.Dock=DockStyle.Left;
            historyBack.Visible=false;
            historyBack.VisibleChanged+=delegate{caption.Invalidate();};
            Action maximize=()=>WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
            miniButton=CaptionAction("Mini player (Ctrl+M)","\uE8A7",ToggleMini);
            miniButton.Visible=false;
            fullButton=CaptionAction("Fullscreen (F11)","\uE740",()=>Shortcut(Keys.F11));
            CaptionAction("Minimize","\uE921",()=>WindowState=FormWindowState.Minimized);
            var zoom=CaptionAction("Maximize","\uE922",maximize);
            CaptionAction("Close","\uE8BB",Close);
            EventHandler refresh=delegate{
                bool large=WindowState==FormWindowState.Maximized;
                zoom.Text=large?"\uE923":"\uE922";zoom.AccessibleName=large?"Restore":"Maximize";
            };
            Resize+=refresh;refresh(this,EventArgs.Empty);
            TextChanged+=delegate{caption.Invalidate();};
            caption.Paint+=(s,e)=>{
                int h=caption.Height;
                int offset=historyBack.Visible?historyBack.Width:0;
                TurnMark(e.Graphics,new Rectangle(offset+10,(h-24)/2,24,24),RGB(Palette.Primary));
                Ink(e.Graphics,Text,new Rectangle(offset+40,0,Math.Max(1,caption.Width-240-offset-(miniButton.Visible?46:0)),h),"Segoe UI",13,ForeColor,true);
            };
            caption.MouseDown+=(s,e)=>{
                if(e.Button!=MouseButtons.Left)return;
                if(e.Clicks==2){maximize();return;}
                ReleaseCapture();
                SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);
            };
            Controls.Add(caption);caption.SendToBack();
        }

        public Furrow(string profile = null)
        {
            home = profile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProfileName);
            logFolder = Path.Combine(home, "Logs");
            sleepTimer.Tick+=SleepTick;
            Disposed+=delegate{sleepTimer.Dispose();};
            Text = AppName;
            Disposed+=delegate{if(themedIcon!=null)themedIcon.Dispose();};
            BackColor = web.DefaultBackgroundColor = Color.FromArgb(18, 21, 26);
            ForeColor = Color.WhiteSmoke;
            Font = new Font("Segoe UI", 10);
            MinimumSize = new Size(620, 400);
            WindowState = FormWindowState.Maximized;
            BuildSetup();
            Controls.Add(web);
            Controls.Add(setup);
            setup.Hide();
            Controls.Add(splash);
            splash.BringToFront();
            try { ReadOptions(); }
            catch(IOException) { /* Settings can be retried during startup. */ }
            catch(UnauthorizedAccessException) { }
            ReadDesktopPreferences();
            SelectTheme();
            ApplyChrome();
            BuildCaption();
            BuildFullscreenExit();
            UpdateKeyHints();
            InstallMiniEvents();
            BuildCountdown();
            InstallWindowsDesktop();
            Shown+=delegate{splash.Start(reduceMotion);};
            connect.Click += delegate { LoadServer(); };
            Shown += Initialize;
            Shown += delegate{InstallDesktop();};
#if RELEASE
            Shown += delegate{CheckUpdates(false);InstallUpdateChecks();};
#endif
        }

        string ServerFile { get { return Path.Combine(home, "server.txt"); } }

        async void Initialize(object sender, EventArgs args)
        {
            CenterSetup();
            connect.Enabled = false;
            status.Text = "Starting WebView2…";
            try
            {
                Directory.CreateDirectory(home);
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(home, "Browser"),
                    // A title can open on another address, where nothing has been clicked yet.
                    new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
                if (IsDisposed) return;
                await web.EnsureCoreWebView2Async(env);
                if (IsDisposed) return;
                var core = web.CoreWebView2;
                EventHandler<object> refreshBack=delegate{
                    historyBack.Visible=web.Visible && core.CanGoBack;
                };
                core.HistoryChanged+=refreshBack;
                web.VisibleChanged+=delegate{if(!Disposing&&!IsDisposed)refreshBack(null,null);};
                if(splash.Visible)splash.BringToFront();
                core.Settings.IsWebMessageEnabled = false;
                core.Settings.AreHostObjectsAllowed = false;
                await core.AddScriptToExecuteOnDocumentCreatedAsync(CodecObserver);
                core.ProcessFailed += (s, e) => {
                    Log("WebView2 " + e.ProcessFailedKind + ": " + e.Reason + ", exit " + e.ExitCode +
                        (string.IsNullOrEmpty(e.ProcessDescription) ? "" : ", " + e.ProcessDescription) +
                        (string.IsNullOrEmpty(e.FailureSourceModulePath) ? "" : ", in " + Path.GetFileName(e.FailureSourceModulePath)) +
                        ". Crash reports: " + CrashReports(home).Length);
                    // A dead page renderer leaves a blank window. Reloading starts a new one;
                    // A failed browser process needs a fresh WebView environment.
                    if(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited){
                        if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(RecoverBrowser));
                        return;
                    }
                    if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited ||
                        e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
                        BeginInvoke((Action)(() => { try { core.Reload(); } catch (Exception x) { Log("Reload after renderer failure: " + x.Message); } }));
                };
                await UpdateAppearance();
                await InstallIntegration(core);
                await core.AddScriptToExecuteOnDocumentCreatedAsync(Resource("Streaming",false));
                await core.AddScriptToExecuteOnDocumentCreatedAsync(Resource("Offline",false));
                await core.AddScriptToExecuteOnDocumentCreatedAsync(Resource("Routes",false));
                core.NavigationStarting += (s, e) => {
                    Uri next;
                    if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out next) || !SameOrigin(server, next))
                    {
                        if (next != null && MoveRoute(e, next)) return;
                        e.Cancel = true;
                        if (next != null && !e.IsRedirected) RouteRefused(next);
                        if (homeServer != null) { if (e.IsRedirected) BeginInvoke(new Action(() => RouteFailed("redirected"))); return; }
                        if (e.IsRedirected)
                            ShowSetup("Redirect blocked. Enter the final Silo server address directly.");
                    }
                };
                core.WebResourceResponseReceived += (s,e) => {
                    Uri url;
                    if(server!=null && Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out url) && SameOrigin(server,url)
                        && System.Text.RegularExpressions.Regex.IsMatch(url.AbsolutePath,@"/api/v2/(?:.*/)?(?:logout|signout)/?$")){
                        if(working)PauseDownload();
                        CloseDownloads();
                        desktopPrefs.page=null;SaveDesktopPreferences();
                        try{File.Delete(Path.Combine(home,"last-shelf.txt"));}catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                };
                core.NavigationCompleted += (s, e) => {
                    if (RouteCompleted(e)) return;
                    if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                    {
                        Log("Navigation failed: " + e.WebErrorStatus + " (HTTP " + e.HttpStatusCode + ")");
                        ShowSetup("Connection failed (" + e.WebErrorStatus + "). Check the address and retry.",true);
                    }
                    else if (e.IsSuccess && !setup.Visible)
                    {
                        if(styleKey==null)ApplyOptions(false);
                        if(splash.Visible)RevealWhenReady(startupTicket);
                        LogMissingHooks();
                        try {
                            if(server!=null && Home.AbsoluteUri!=forgottenServer){
                                File.WriteAllText(ServerFile,Home.AbsoluteUri);
                                RememberServer(Home);UpdateJumpList();
                            }
                        }
                        catch (IOException) { Text = AppName+" | Could not save server"; }
                        catch (UnauthorizedAccessException) { Text = AppName+" | Could not save server"; }
                    }
                };
                core.ContainsFullScreenElementChanged += delegate { SetFullscreen(core.ContainsFullScreenElement || fullscreen); };
                web.KeyDown += (s, e) => { if (InputShortcut(e.KeyData)) e.SuppressKeyPress = true; };
                connect.Enabled = true;

                if (File.Exists(ServerFile))
                {
                    address.Text = File.ReadAllText(ServerFile);
                    LoadServer(true);
                } else {
                    await splash.FirstReveal;
                    if(!IsDisposed && server==null)ShowSetup("Include https:// or http:// and the full path to your server.");
                }
            }
            catch (Exception ex)
            {
                Log("Startup failed: " + ex);
                if (!IsDisposed) ShowSetup("Could not start Silo. Check the WebView2 runtime and profile folder. " + ex.Message);
            }
        }

        internal static bool SameOrigin(Uri root, Uri next)
        {
            return root != null && next.Scheme == root.Scheme && next.IdnHost == root.IdnHost &&
                next.Port == root.Port && next.UserInfo.Length == 0;
        }

        internal static Uri ParseServer(string value)
        {
            Uri uri;
            if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri) ||
                (uri.Scheme != "https" && uri.Scheme != "http") || uri.UserInfo.Length != 0 ||
                uri.Query.Length != 0 || uri.Fragment.Length != 0) return null;
            return uri;
        }

        void LoadServer(bool restore=false)
        {
            var next = ParseServer(address.Text);
            if (next == null)
            {
                ShowSetup("Use an HTTP or HTTPS server address without credentials, query or fragment.");
                return;
            }
            CloseKeyboard();CloseDownloads();
            if(working)PauseDownload();
            server = next;
            homeServer=null;routeTicket++;downloadsAtHome=false;ForgetRoutes();
            forgottenServer=null;
            AcceptButton = null;
            startupTicket++;
            if(!splash.Visible || reduceMotion)splash.Start(reduceMotion);
            setup.Hide();
            web.CoreWebView2.IsMuted = false;
            web.Show();
            web.CoreWebView2.Navigate(restore?RestoredPage(next):server.AbsoluteUri);
            ResumeRoute();
        }

        void ShowSetup(string message,bool offline=false)
        {
            ExitMini();
            CancelEpisodeSleep();
            if (web.CoreWebView2 != null) web.CoreWebView2.IsMuted = true;
            startupTicket++;
            splash.Dismiss();
            web.Hide();
            downloads.Visible=offline;
            setup.Show();
            CenterSetup();
            status.Text = message;
            AcceptButton = connect;
            address.Focus();
            address.SelectAll();
        }

        bool Shortcut(Keys key)
        {
            if(key==(Keys.Control|Keys.M) && CanMini){ToggleMini();return true;}
            if(key==Keys.Escape && mini){ExitMini();return true;}
            if(key==Keys.F11){
                fullscreen=FormBorderStyle!=FormBorderStyle.None;
                if(!fullscreen && web.CoreWebView2!=null && web.CoreWebView2.ContainsFullScreenElement)
                    web.ExecuteScriptAsync("if(document.fullscreenElement)document.exitFullscreen()");
                SetFullscreen(fullscreen);return true;
            }
            if(omegaPanel!=null){
                if(key==Keys.Escape){CloseOmega();return true;}
                return false;
            }
            if(key==(Keys.Control|Keys.Shift|Keys.S)){BeginInvoke(new Action(ShowSleep));return true;}
            if(localView!=null && key==Keys.Escape){CloseLocal();return true;}
            if(keyboard!=null && (key==Keys.Escape || key==Keys.F4)){CloseKeyboard();return true;}
            if(localView==null && (key==(Keys.Control|Keys.D) || (downloadPanel!=null && key==Keys.Escape))){
                if(downloadPanel!=null)CloseDownloads();else ShowDownloads();return true;
            }
            if(localView==null && key==Keys.F4){if(setup.Visible)OpenKeyboard();else WebAction("keyboard");return true;}
            if (watchPage != null && key == (Keys.Control | Keys.Shift | Keys.R) && Omega(server)) { BeginInvoke(new Action(RouteChoice)); return true; }
            if(watchPage!=null && key==Keys.F6){PlayerAction("replay");return true;}
            if(watchPage!=null && (key==Keys.PageUp || key==Keys.PageDown)){
                WebAction(key==Keys.PageUp?"surf":"surf-back");return true;
            }
            if(key==(Keys.Control|Keys.Shift|Keys.I) && CanMini){ToggleStats();return true;}
            if(key==Keys.F2)BeginInvoke(new Action(()=>OpenSettings("Playback")));
            else if (key==(Keys.Shift|Keys.F2) && web.CoreWebView2 != null) BeginInvoke(new Action(ShowTools));
            else if (key == (Keys.Control | Keys.Q)) BeginInvoke(new Action(Close));
            else if (key == (Keys.Control | Keys.L) && connect.Enabled)
                ShowSetup("Enter your Silo server address. Press Enter to reconnect.");
            else if (web.Visible && web.CoreWebView2 != null && key == (Keys.Control | Keys.R)) web.Reload();
            else if (key == (Keys.Alt | Keys.Left) && web.Visible && web.CanGoBack) web.GoBack();
            else return false;
            return true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            return InputShortcut(key) || base.ProcessCmdKey(ref msg, key);
        }

        readonly Timer exitTimer=new Timer{Interval=150};
        readonly Button exitFullscreen=new ActionButton{Text="Exit fullscreen    F11",Size=new Size(192,40),Visible=false,TabStop=false};
        DateTime showExitUntil;
        readonly Panel transport=new Panel{Visible=false,Height=44};
        Point fullscreenPointer;
        Button playFull;
        void RefreshTransport(Point cursor){
            bool playing=CanMini;
            if(cursor!=fullscreenPointer && ClientRectangle.Contains(cursor) && (playing || cursor.Y<64))
                showExitUntil=DateTime.UtcNow.AddSeconds(3);
            fullscreenPointer=cursor;
            if(DateTime.UtcNow>=showExitUntil && !transport.Bounds.Contains(cursor)){
                transport.Hide();return;
            }
            int width=playing?444:196;
            transport.Bounds=new Rectangle((ClientSize.Width-width)/2,14,width,44);
            exitFullscreen.Location=new Point(width-194,2);
            foreach(Control c in transport.Controls)c.Visible=playing || c==exitFullscreen;
            transport.Show();transport.BringToFront();
        }
        void StyleTransport(){
            transport.BackColor=RGB(Palette.Base);
            foreach(Button b in transport.Controls)StyleAction(b,b==playFull);
        }
        void BuildFullscreenExit(){
            exitFullscreen.Click+=delegate{Shortcut(Keys.F11);};
            playFull=ShelfButton("Play / pause",()=>PlayerAction("toggle"),true);
            var back=ShelfButton("−10 s",()=>PlayerAction("rewind"));
            var next=ShelfButton("+10 s",()=>PlayerAction("forward"));
            back.AutoSize=next.AutoSize=playFull.AutoSize=false;
            back.Bounds=new Rectangle(2,2,68,40);playFull.Bounds=new Rectangle(70,2,112,40);next.Bounds=new Rectangle(182,2,68,40);
            transport.Controls.AddRange(new Control[]{back,playFull,next,exitFullscreen});
            StyleTransport();Controls.Add(transport);
            exitTimer.Tick+=delegate{RefreshTransport(PointToClient(Cursor.Position));};
            Disposed+=delegate{exitTimer.Dispose();};
        }

        // A captionless, resizable window can otherwise maximize over the taskbar.
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr hwnd);
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
        static void DarkFrame(IntPtr hwnd){
            int dark=1;
            if(DwmSetWindowAttribute(hwnd,20,ref dark,4)!=0)
                DwmSetWindowAttribute(hwnd,19,ref dark,4);
        }
        protected override void OnHandleCreated(EventArgs e){
            base.OnHandleCreated(e);
            DarkFrame(Handle);
        }
        protected override void WndProc(ref Message message){
            if(DesktopMessage(ref message))return;
            // The maximized caption is entirely client-drawn. Activating a
            // modal dialog must not repaint the native sizing frame over it.
            if((message.Msg==0x85 || message.Msg==0x86) && IsZoomed(message.HWnd)){
                message.Result=message.Msg==0x86?new IntPtr(1):IntPtr.Zero;
                return;
            }
            // WM_NCCALCSIZE: max bounds already exclude the taskbar. Don't
            // carve a second resize frame out of the work area.
            if(message.Msg==0x83 && IsZoomed(message.HWnd)){
                message.Result=IntPtr.Zero;return;
            }
            const int GetMinMaxInfo=0x24;
            if(taskbar!=null && TaskbarMessage(message))return;
            base.WndProc(ref message);
            // Move the mini player from the centre of the native top border.
            // Keep the corners and the rest of the frame available for resizing.
            const int HitTest=0x84,TopEdge=12,TitleBar=2;
            if(mini && message.Msg==HitTest && message.Result.ToInt32()==TopEdge){
                int x=(short)message.LParam.ToInt64()-Left;
                if(x>Width/5 && x<Width*4/5)message.Result=new IntPtr(TitleBar);
            }
            if(message.Msg!=GetMinMaxInfo || FormBorderStyle==FormBorderStyle.None)return;
            var monitor=Screen.FromHandle(message.HWnd);
            var work=monitor.WorkingArea;
            // MINMAXINFO has a reserved POINT followed by max size and position.
            System.Runtime.InteropServices.Marshal.WriteInt32(message.LParam,8,work.Width);
            System.Runtime.InteropServices.Marshal.WriteInt32(message.LParam,12,work.Height);
            System.Runtime.InteropServices.Marshal.WriteInt32(message.LParam,16,work.X-monitor.Bounds.X);
            System.Runtime.InteropServices.Marshal.WriteInt32(message.LParam,20,work.Y-monitor.Bounds.Y);
        }
        Button miniButton,fullButton;
        bool mini;
        Rectangle regularBounds;
        Size regularMinimum;
        FormWindowState regularState;
        bool CanMini {get{return localView!=null || (watchPage!=null && web.Visible && downloadPanel==null);}}
        void ToggleMini(){
            if(mini){ExitMini();return;}
            if(!CanMini)return;
            fullscreen=false;
            if(web.CoreWebView2.ContainsFullScreenElement)
                web.ExecuteScriptAsync("if(document.fullscreenElement)document.exitFullscreen()");
            SetFullscreen(false);
            regularState=WindowState;
            WindowState=FormWindowState.Normal;
            regularBounds=Bounds;
            regularMinimum=MinimumSize;
            var area=Screen.FromControl(this).WorkingArea;
            mini=true;
            caption.Hide();
            MinimumSize=new Size(360,240);
            RestoreMiniBounds(area);
            SetMiniChrome(true);
            TopMost=true;
        }
        void ExitMini(){
            if(!mini)return;
            RememberMini();
            automaticMini=false;
            SetMiniChrome(false);
            mini=false;
            caption.Show();
            TopMost=false;
            WindowState=FormWindowState.Normal;
            MinimumSize=regularMinimum;
            Bounds=regularBounds;
            WindowState=regularState;
        }
        void SetFullscreen(bool enabled)
        {
            if(enabled)ExitMini();
            if (enabled == (FormBorderStyle == FormBorderStyle.None)) return;
            caption.Visible=!enabled;
            if (enabled)
            {
                priorState = WindowState;
                var screen = FullscreenTarget();
                WindowState = FormWindowState.Normal;
                priorBounds = Bounds;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = screen.Bounds;
                showExitUntil=DateTime.UtcNow.AddSeconds(3);
                RefreshTransport(PointToClient(Cursor.Position));exitTimer.Start();
            }
            else
            {
                exitTimer.Stop();transport.Hide();
                WindowState=FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = priorBounds;
                WindowState = priorState;
                try{if(taskbar!=null)taskbar.MarkFullscreenWindow(Handle,false);}
                catch(System.Runtime.InteropServices.COMException ex){Log("Taskbar restore: "+ex.Message);}
            }
        }
    }
}

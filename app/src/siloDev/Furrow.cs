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
        // Reuse the native Furrow animation, holding the completed logo
        // instead of looping the GIF's fade on slow connections.
        sealed class StartupLogo : Control
        {
            readonly Stream source=typeof(Furrow).Assembly.GetManifestResourceStream("Splash");
            readonly Image animation;
            readonly Timer frames=new Timer{Interval=40};
            int frame;
            public StartupLogo(){
                animation=Image.FromStream(source);
                BackColor=Color.FromArgb(207,235,72);
                DoubleBuffered=true;
                Dock=DockStyle.Fill;
                ResizeRedraw=true;
                frames.Tick+=delegate{
                    if(frame>=30){frames.Stop();return;}
                    DrawFrame(frame+1);
                };
                Start(false);
            }
            void DrawFrame(int index){
                frame=index;
                animation.SelectActiveFrame(System.Drawing.Imaging.FrameDimension.Time,index);
                Invalidate();
            }
            public void Start(bool still){
                frames.Stop();
                DrawFrame(still?30:2);
                if(!still)frames.Start();
                Show();BringToFront();
            }
            public void Dismiss(){frames.Stop();Hide();}
            protected override void OnPaint(PaintEventArgs e){
                int w=Math.Min(720,Math.Min(Width,Height*16/9)),h=w*9/16;
                e.Graphics.DrawImage(animation,new Rectangle((Width-w)/2,(Height-h)/2,w,h),
                    0,0,animation.Width,animation.Height,GraphicsUnit.Pixel);
            }
            protected override void Dispose(bool disposing){
                if(disposing){frames.Dispose();animation.Dispose();source.Dispose();}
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
                      if(window.frArt && location.pathname==='/' && b.querySelector('main section.section-row') && !b.querySelector('.fr-dash'))return false;
                      const text=b.innerText.trim();
                      if(!text || /^loading[. …]*$/i.test(text))return false;
                      return !!b.querySelector('form,input,video,main section,main h1,button,a[href]') || text.length>30;
                    })()");
                    if(ready=="true")break;
                    await System.Threading.Tasks.Task.Delay(120);
                }
                if(!IsDisposed && ticket==startupTicket && !setup.Visible){
                    splash.Dismiss();web.Focus();
                }
            }catch(InvalidOperationException){
                if(!IsDisposed && ticket==startupTicket)splash.Dismiss();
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
        FormWindowState priorState;
        Rectangle priorBounds;

#if !SMOKE
        [STAThread]
        static int Main(string[] args)
        {
            if(args.Length==1 && args[0]=="--check"){
                try{
                    if(string.IsNullOrEmpty(Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString()))return 2;
                    var handle=mpv_create();
                    if(handle==IntPtr.Zero)return 3;
                    mpv_set_option_string(handle,"config","no");
                    int status=mpv_initialize(handle);
                    mpv_terminate_destroy(handle);
                    return status<0?4:0;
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
            Log("Furrow "+BuildVersion.ToString(3)+" starting");
            Application.Run(new Furrow());
            return 0;
        }

#endif
        public Furrow(string profile = null)
        {
            home = profile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProfileName);
            logFolder = Path.Combine(home, "Logs");
            Text = AppName;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = web.DefaultBackgroundColor = Color.FromArgb(18, 21, 26);
            ForeColor = Color.WhiteSmoke;
            Font = new Font("Segoe UI", 12);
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
            ApplyChrome();
            if(reduceMotion)splash.Start(true);
            connect.Click += delegate { LoadServer(); };
            Shown += Initialize;
            Shown += delegate{InstallDesktop();};
#if RELEASE
            Shown += delegate{CheckUpdates(false);};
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
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(home, "Browser"));
                if (IsDisposed) return;
                await web.EnsureCoreWebView2Async(env);
                if (IsDisposed) return;
                var core = web.CoreWebView2;
                core.Settings.IsWebMessageEnabled = false;
                core.Settings.AreHostObjectsAllowed = false;
                core.ProcessFailed += (s, e) => {
                    Log("WebView2 " + e.ProcessFailedKind + ": " + e.Reason + ", exit " + e.ExitCode +
                        (string.IsNullOrEmpty(e.ProcessDescription) ? "" : ", " + e.ProcessDescription) +
                        (string.IsNullOrEmpty(e.FailureSourceModulePath) ? "" : ", in " + Path.GetFileName(e.FailureSourceModulePath)) +
                        ". Crash reports: " + CrashReports(home).Length);
                    // A dead page renderer leaves a blank window. Reloading starts a new one;
                    // a browser process failure needs a restart and is only logged.
                    if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited ||
                        e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
                        BeginInvoke((Action)(() => { try { core.Reload(); } catch (Exception x) { Log("Reload after renderer failure: " + x.Message); } }));
                };
                await UpdateAppearance();
                await InstallIntegration(core);
                await core.AddScriptToExecuteOnDocumentCreatedAsync(Resource("Offline",false));
                await core.AddScriptToExecuteOnDocumentCreatedAsync(@"(()=>{
                  if (window!==top) return;
                  const request=window.fetch;
                  window.fetch=function(input,init){
                    const url=new URL(input instanceof Request?input.url:input, location.href);
                    if(url.origin===location.origin && url.pathname.includes('/api/v2/home/sections/') &&
                       url.pathname.endsWith('/items') && url.searchParams.has('backdrop_width') &&
                       (init?.method||input.method||'GET')==='GET' && window.frArt!==false){
                      url.searchParams.set('backdrop_width','1920');
                      input=input instanceof Request?new Request(url,input):url.href;
                    }
                    return request.call(this,input,init);
                  }
                })()");
                core.NavigationStarting += (s, e) => {
                    Uri next;
                    if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out next) || !SameOrigin(server, next))
                    {
                        e.Cancel = true;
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
                        try{File.Delete(Path.Combine(home,"last-shelf.txt"));}catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                };
                core.NavigationCompleted += (s, e) => {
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
                        try { File.WriteAllText(ServerFile, server.AbsoluteUri); }
                        catch (IOException) { Text = AppName+" | Could not save server"; }
                        catch (UnauthorizedAccessException) { Text = AppName+" | Could not save server"; }
                    }
                };
                core.ContainsFullScreenElementChanged += delegate { SetFullscreen(core.ContainsFullScreenElement || fullscreen); };
                web.KeyDown += (s, e) => { if (Shortcut(e.KeyData)) e.SuppressKeyPress = true; };
                connect.Enabled = true;

                if (File.Exists(ServerFile))
                {
                    address.Text = File.ReadAllText(ServerFile);
                    LoadServer();
                } else ShowSetup("Include https:// or http:// and the full path to your server.");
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

        void LoadServer()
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
            AcceptButton = null;
            startupTicket++;
            if(!splash.Visible || reduceMotion)splash.Start(reduceMotion);
            setup.Hide();
            web.CoreWebView2.IsMuted = false;
            web.Show();
            web.CoreWebView2.Navigate(server.AbsoluteUri);
            ResumeRoute();
        }

        void ShowSetup(string message,bool offline=false)
        {
            if (web.CoreWebView2 != null) web.CoreWebView2.IsMuted = true;
            startupTicket++;
            splash.Dismiss();
            fallback.Hide();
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
            if(surface!=null && localMovie==null && (key==Keys.B||key==Keys.F9)){StudioAction(key==Keys.B);return true;}
            if(keyboard!=null && (key==Keys.Escape || key==Keys.F4)){CloseKeyboard();return true;}
            if(surface==null && (key==(Keys.Control|Keys.D) || (downloadPanel!=null && key==Keys.Escape))){
                if(downloadPanel!=null)CloseDownloads();else ShowDownloads();return true;
            }
            if(surface==null && key==Keys.F4){if(setup.Visible)OpenKeyboard();else WebAction("keyboard");return true;}
            if (watchPage != null && key == (Keys.Control | Keys.Shift | Keys.R) && Omega(server)) { BeginInvoke(new Action(RouteChoice)); return true; }
            if((watchPage!=null || mpv!=IntPtr.Zero) && key==Keys.F6){PlayerAction("replay");return true;}
            if(watchPage!=null && (key==Keys.PageUp || key==Keys.PageDown)){
                WebAction(key==Keys.PageUp?"surf":"surf-back");return true;
            }
            if (watchPage != null && key == Keys.F3) { BeginInvoke(new Action(PlaybackStatus)); return true; }
            if (surface != null && key == Keys.Escape) {
                if(hud!=null && hud.CloseMenu())return true;
                if(inspector!=null && inspector.Visible)inspector.Hide();
                else if(fullscreen)Shortcut(Keys.F11);
                else FinishTitle();
                return true;
            }
            if (mpv != IntPtr.Zero && (key == Keys.Space || key == Keys.MediaPlayPause)) { Command("cycle", "pause"); return true; }
            if (mpv != IntPtr.Zero && key == Keys.MediaStop) { FinishTitle(); return true; }
            if (mpv != IntPtr.Zero && (key == Keys.Left || key == Keys.Right)) { Command("seek", key == Keys.Left ? "-10" : "10"); return true; }
            if (surface != null && key != Keys.F11 && key != (Keys.Control | Keys.Q)) return false;
            if(key==Keys.F7 && web.Visible && downloadPanel==null && web.CoreWebView2!=null){
                web.CoreWebView2.ExecuteScriptAsync("window.dispatchEvent(new Event('furrow-preview'))");
                return true;
            }
            if (key == Keys.F2 && web.CoreWebView2 != null) BeginInvoke(new Action(ShowTools));
            else if (key == (Keys.Control | Keys.Q)) BeginInvoke(new Action(Close));
            else if (key == Keys.F11) { fullscreen = !fullscreen; SetFullscreen(fullscreen); }
            else if (key == (Keys.Control | Keys.L) && connect.Enabled)
                ShowSetup("Enter your Silo server address. Press Enter to reconnect.");
            else if (web.Visible && web.CoreWebView2 != null && key == (Keys.Control | Keys.R)) web.Reload();
            else if (key == (Keys.Alt | Keys.Left) && web.Visible && web.CanGoBack) web.GoBack();
            else return false;
            return true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            return Shortcut(key) || base.ProcessCmdKey(ref msg, key);
        }

        void SetFullscreen(bool enabled)
        {
            if (enabled == (FormBorderStyle == FormBorderStyle.None)) return;
            if (enabled)
            {
                priorState = WindowState;
                var screen = Screen.FromControl(this);
                WindowState = FormWindowState.Normal;
                priorBounds = Bounds;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = screen.Bounds;
            }
            else
            {
                RestoreDisplay();
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = priorBounds;
                WindowState = priorState;
            }
        }
    }
}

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
        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill };
        readonly Panel setup = new Panel { Size = new Size(540, 210) };
        readonly TextBox address = new TextBox { Width = 530, Top = 52 };
        readonly Label status = new Label { Top = 94, Width = 530, Height = 60 };
        readonly Button connect = new Button { Text = "Connect", Width = 128, Height = 40, Top = 164, FlatStyle = FlatStyle.Flat };
        readonly string home;
        Uri server;
        bool fullscreen;
        FormWindowState priorState;
        Rectangle priorBounds;

#if !SMOKE
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new Furrow());
        }

#endif
        public Furrow(string profile = null)
        {
            home = profile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Furrow-Silo-Dev");
            Text = "Furrow Dev   •   F2  Tools      F3  Playback Inspector      F11  Fullscreen";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = web.DefaultBackgroundColor = Color.FromArgb(18, 21, 26);
            ForeColor = Color.WhiteSmoke;
            Font = new Font("Segoe UI", 12);
            MinimumSize = new Size(620, 400);
            WindowState = FormWindowState.Maximized;
            setup.Controls.AddRange(new Control[] {
                new Label { Text = "Connect to Silo", AutoSize = true, Font = new Font(Font.FontFamily, 20, FontStyle.Bold) },
                address, status, connect
            });
            Controls.Add(web);
            Controls.Add(setup);
            setup.BringToFront();
            Resize += delegate { CenterSetup(); };
            connect.Click += delegate { LoadServer(); };
            Shown += Initialize;
        }

        void CenterSetup()
        {
            setup.Location = new Point((ClientSize.Width - setup.Width) / 2, (ClientSize.Height - setup.Height) / 2);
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
                InstallIntegration(core);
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
                core.NavigationCompleted += (s, e) => {
                    if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                        ShowSetup("Connection failed (" + e.WebErrorStatus + "). Check the address and retry.");
                    else if (e.IsSuccess && !setup.Visible)
                    {
                        ApplyOptions(false);
                        try { File.WriteAllText(ServerFile, server.AbsoluteUri); }
                        catch (IOException) { Text = "Furrow Dev | Could not save server"; }
                        catch (UnauthorizedAccessException) { Text = "Furrow Dev | Could not save server"; }
                    }
                };
                core.ContainsFullScreenElementChanged += delegate { SetFullscreen(core.ContainsFullScreenElement || fullscreen); };
                web.KeyDown += (s, e) => { if (Shortcut(e.KeyData)) e.SuppressKeyPress = true; };
                ReadOptions();
                connect.Enabled = true;
                ShowSetup("Enter your server URL, including https:// or http:// and any base path.");
                if (File.Exists(ServerFile))
                {
                    address.Text = File.ReadAllText(ServerFile);
                    LoadServer();
                }
            }
            catch (Exception ex)
            {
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
            server = next;
            AcceptButton = null;
            setup.Hide();
            web.CoreWebView2.IsMuted = false;
            web.Show();
            web.Focus();
            web.CoreWebView2.Navigate(server.AbsoluteUri);
            ResumeRoute();
        }

        void ShowSetup(string message)
        {
            if (web.CoreWebView2 != null) web.CoreWebView2.IsMuted = true;
            fallback.Hide();
            web.Hide();
            setup.Show();
            status.Text = message;
            AcceptButton = connect;
            address.Focus();
            address.SelectAll();
        }

        bool Shortcut(Keys key)
        {
            if (watchPage != null && key == (Keys.Control | Keys.Shift | Keys.R) && Omega(server)) { BeginInvoke(new Action(RouteChoice)); return true; }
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

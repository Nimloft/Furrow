using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        const string OmegaTest = "https://speedtest.omegamedia.cc/";
        static bool Omega(Uri uri)
        {
            return uri != null && uri.IdnHost.TrimEnd('.').EndsWith(".ompremium.cc", StringComparison.OrdinalIgnoreCase);
        }

        static string Resource(string name, bool image)
        {
            using (var stream = typeof(Furrow).Assembly.GetManifestResourceStream(name))
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                return image ? "'data:" + (name=="Logo"?"image/svg+xml":"image/png") + ";base64," + Convert.ToBase64String(bytes.ToArray()) + "'" :
                    System.Text.Encoding.UTF8.GetString(bytes.ToArray());
            }
        }

        static string Overlay(bool omega)
        {
            return "(" + Resource("Overlay", false) + ")(" + (omega ? "true" : "false") + "," +
                Resource("Logo", true) + "," + Resource("Mark", true) + ")";
        }

        async System.Threading.Tasks.Task InstallIntegration(CoreWebView2 core)
        {
            InstallHome(core);
            // Run the shell synchronously at DOM readiness, before the first frame
            // of a client-rendered library. The route-specific overlay stays separate.
            await core.AddScriptToExecuteOnDocumentCreatedAsync(
                "if(window===top && /^https?:$/.test(location.protocol))document.addEventListener('DOMContentLoaded',()=>{\n"+
                "window.frHookList="+Resource("HookList",false)+";\nwindow.frHookLabels="+Resource("HookLabels",false)+";\n"+Resource("Hooks",false)+"\n"+
                Resource("Home",false)+"\n"+Resource("Controls",false)+"\n"+Resource("Studio",false)+"\n},{once:true})");
            string overlay=null;
            bool forOmega=false;
            core.DOMContentLoaded += async delegate {
                if (server == null || !SameOrigin(server, new Uri(core.Source))) return;
                try {
                    if(overlay==null || forOmega!=Omega(server)){
                        forOmega=Omega(server);
                        overlay=Overlay(forOmega)+";\n"+Resource("ThemeLab",false)+(forOmega?";\n"+Resource("Omega",false):"");
                    }
                    await core.ExecuteScriptAsync(overlay);
                }catch (InvalidOperationException) { }
            };
            core.NewWindowRequested += (s, e) => {
                e.Handled = true;
                if(e.IsUserInitiated && SameOrigin(server,new Uri(core.Source))){
                    if(ThemeLink(e.Uri))return;
                    if(Omega(server) && e.Uri==new Uri(new Uri(core.Source),"#furrow-omega-routes").AbsoluteUri){
                        BeginInvoke(new Action(RouteChoice));return;
                    }
                    if(e.Uri==new Uri(new Uri(core.Source),"#furrow-routine").AbsoluteUri){BeginInvoke(new Action(RoutineSettings));return;}
                    Uri link;
                    if(Uri.TryCreate(e.Uri,UriKind.Absolute,out link) && SameOrigin(server,link) && link.Fragment=="#furrow-downloads"){
                        BeginInvoke(new Action(ShowDownloads));return;
                    }
                }
                if (e.IsUserInitiated && e.Uri == OmegaTest && Omega(server) &&
                    SameOrigin(server, new Uri(core.Source))) BeginInvoke(new Action(OpenOmega));
            };
            ObservePlayer(core);
        }

        const string ReadVerdict = @"(()=>{
            const verdict = document.querySelector('#verdict');
            if (!verdict || verdict.hidden || !verdict.getClientRects().length ||
                verdict.querySelector('#v-kicker')?.textContent.trim().toLowerCase() !== 'best route for you') return '';
            const rows = [...verdict.querySelectorAll('#v-addr button.addr')]
                .filter(b => b.querySelector('.label')?.textContent.trim() === 'Silo');
            return rows.length === 1 ? rows[0].querySelector('.host')?.textContent.trim() : '';
        })()";

        static Uri Recommendation(string json)
        {
            switch (json) {
                case "\"https://silo.ompremium.cc\"": return new Uri("https://silo.ompremium.cc");
                case "\"https://silo.cdn.ompremium.cc\"": return new Uri("https://silo.cdn.ompremium.cc");
                case "\"https://silocdn2.ompremium.cc\"": return new Uri("https://silocdn2.ompremium.cc");
                default: return null;
            }
        }

        Uri previousRoute;

        void OfferRoute(Uri next, Form owner)
        {
            if (next == null || !Omega(server) || watchPage != null) return;
            var answer = MessageBox.Show(owner, "Change Furrow from " + server.Host + " to " + next.Host +
                "?\n\nYou may need to sign in again. Return to the previous route from F2.",
                "Change Omega route", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;
            previousRoute = server;
            if (owner != this) owner.Close();
            address.Text = next.AbsoluteUri;
            LoadServer();
        }

        void WatchVerdict(Form dialog, WebView2 view)
        {
            var original = server;
            var apply = new Button { Dock = DockStyle.Bottom, Height = 52, Visible = false,
                BackColor = RGB(Palette.Primary), ForeColor = RGB(Palette.Ink),
                FlatStyle = FlatStyle.Flat, Font = Font };
            dialog.Controls.Add(apply);
            apply.BringToFront();
            var timer = new Timer { Interval = 1100 };
            Uri choice = null;
            Func<System.Threading.Tasks.Task<Uri>> read = async () => {
                var core = view.CoreWebView2;
                if (core == null || !SameOrigin(new Uri(OmegaTest),new Uri(core.Source))) return null;
                return Recommendation(await core.ExecuteScriptAsync(ReadVerdict));
            };
            timer.Tick += async delegate {
                timer.Stop();
                try {
                    choice = await read();
                    if (dialog.IsDisposed) return;
                    apply.Visible = choice != null && original == server && Omega(server);
                    if (!apply.Visible) return;
                    var active = SameOrigin(server,choice);
                    var tally = await view.ExecuteScriptAsync("Array.from(document.querySelectorAll('#v-tally .t-speed')).slice(0,3).map(x=>parseFloat(x.textContent.replaceAll(',',''))||0).join(' / ')");
                    if(dialog.IsDisposed)return;
                    if(System.Text.RegularExpressions.Regex.IsMatch(tally, @"""[0-9. /]+""")) SaveVerdict(choice, tally.Trim((char)34)+" Mbps");
                    apply.Enabled = !active && watchPage == null && !setup.Visible;
                    apply.Text = active ? "Already using Omega's recommended route   ·   " + choice.Host :
                        apply.Enabled ? "Switch Furrow to " + choice.Host : "Close playback before changing routes";
                } catch (InvalidOperationException) { choice = null; }
                finally { if (!dialog.IsDisposed) timer.Start(); }
            };
            apply.Click += async delegate {
                var selected = choice;
                try {
                    if (selected != null && await read() == selected && original == server && !dialog.IsDisposed)
                        OfferRoute(selected, dialog);
                } catch (InvalidOperationException) { }
            };
            dialog.FormClosed += delegate { timer.Dispose(); };
            timer.Start();
        }
        void OpenOmega()
        {
            var dialog = new Form { Text = "Furrow  |  Omega route test", Icon = Icon,
                Width = Math.Min(1160, Width), Height = Math.Min(850, Height),
                StartPosition = FormStartPosition.CenterParent, BackColor = BackColor, KeyPreview = true };
            var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor };
            var message = new Label { Dock = DockStyle.Fill, ForeColor = ForeColor, Font = Font,
                TextAlign = System.Drawing.ContentAlignment.MiddleCenter, Text = "Loading Omega speed test..." };
            var retry = new Button { Dock = DockStyle.Bottom, Height = 42, Text = "Retry", Visible = false };
            dialog.Controls.AddRange(new Control[] { view, message, retry });
            message.BringToFront();
            retry.BringToFront();
            dialog.KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape) dialog.Close(); };
            retry.Click += (s,e) => { dialog.Close(); BeginInvoke(new Action(OpenOmega)); };
            var timeout = new Timer { Interval = 20000 };
            Action<string> fail = reason => {
                timeout.Stop();
                message.Text = "Omega did not load. " + reason;
                message.Visible = retry.Visible = true;
            };
            timeout.Tick += delegate { fail("The request timed out."); };
            dialog.FormClosed += delegate { timeout.Dispose(); };
            // Create the browser after the form has a stable, visible HWND.
            dialog.Shown += async delegate {
                timeout.Start();
                try {
                    var env = web.CoreWebView2.Environment;
                    var options = env.CreateCoreWebView2ControllerOptions();
                    options.ProfileName = "OmegaTest";
                    options.IsInPrivateModeEnabled = true;
                    if (dialog.IsDisposed) return;
                    await view.EnsureCoreWebView2Async(env, options);
                    if (dialog.IsDisposed) return;
                    var core = view.CoreWebView2;
                    core.Settings.AreHostObjectsAllowed = false;
                    core.Settings.IsWebMessageEnabled = false;
                    core.NewWindowRequested += (s,e) => e.Handled = true;
                    core.NavigationStarting += (s,e) => e.Cancel = !SameOrigin(new Uri(OmegaTest), new Uri(e.Uri));
                    core.NavigationCompleted += async (s,e) => {
                        if (dialog.IsDisposed) return;
                        if (!e.IsSuccess) { fail(e.WebErrorStatus.ToString()); return; }
                        try {
                            var visible = await core.ExecuteScriptAsync("document.body.innerText.trim().length > 20 && innerWidth>0 && innerHeight>0");
                            if (dialog.IsDisposed) return;
                            if (visible != "true") { fail("The page was empty."); return; }
                            timeout.Stop();
                            message.Visible = retry.Visible = false;
                            view.Focus();
                        } catch (Exception) { if (!dialog.IsDisposed) fail("The page could not be displayed."); }
                    };
                    WatchVerdict(dialog, view);
                    core.Navigate(OmegaTest);
                } catch (Exception ex) { if (!dialog.IsDisposed) fail(ex.Message); }
            };
            dialog.Show(this);
        }
    }
}

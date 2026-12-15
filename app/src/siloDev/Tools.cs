using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        int zoom = 100, accent;
        readonly string[] colors = { "", "#ffa937", "#52dfbb", "#b8a0ff", "#80c8ff" };
        bool reduceMotion, highlight, dusk = true;
        string OptionsFile { get { return Path.Combine(home, "appearance.txt"); } }

        void ReadOptions()
        {
            if (!File.Exists(OptionsFile)) return;
            var values = File.ReadAllLines(OptionsFile);
            customHome = !values.Contains("stock-home");
            directOnly = values.Contains("direct");
            adaptive = !values.Contains("fixed-buffer");
            int size;
            if (values.Length > 0 && int.TryParse(values[0], out size) && size >= 70 && size <= 200) zoom = size;
            reduceMotion = values.Contains("motion-off");
            highlight = values.Contains("focus");
            dusk = !values.Contains("silo-style");
            preferMpv = !values.Contains("web-player");
            matchRate = values.Contains("refresh");
            exclusive = values.Contains("exclusive");
            passthrough = values.Contains("receiver");
            layout = layouts.FirstOrDefault(v => values.Contains(v)) ?? "auto";
            accent = Math.Max(0, Array.FindIndex(colors, c => c != "" && values.Contains(c)));
        }

        async void ApplyOptions(bool save)
        {
            if (save)
            {
                try {
                    File.WriteAllLines(OptionsFile, new[] { zoom.ToString(), reduceMotion ? "motion-off" : "", highlight ? "focus" : "", colors[accent], matchRate ? "refresh" : "", exclusive ? "exclusive" : "", passthrough ? "receiver" : "", layout, preferMpv ? "" : "web-player", dusk ? "" : "silo-style", customHome ? "" : "stock-home", directOnly ? "direct" : "", adaptive ? "" : "fixed-buffer" });
                }
                catch (IOException) { Text = "Furrow Dev | Could not save appearance"; }
                catch (UnauthorizedAccessException) { Text = "Furrow Dev | Could not save appearance"; }
            }
            web.ZoomFactor = zoom / 100.0;
            // Only fixed, local CSS. No web-to-host scripting interface.
            string css = (accent == 0 ? "" : ":root,body{--primary:" + colors[accent] + "!important}") + (reduceMotion ? "*,*::before,*::after{animation-duration:0.01ms!important;animation-iteration-count:1!important;transition-duration:0.01ms!important;scroll-behavior:auto!important}" : "") +
                (highlight ? ":focus-visible{outline:2px solid #e3ebf6!important;outline-offset:3px!important}" : "");
            try {
                if (dusk || customHome) {
                    string skin = Resource("Skin", false);
                    css = (dusk ? skin : skin.Substring(skin.IndexOf("main[data-fr-tone]",StringComparison.Ordinal))) + css;
                }
                if (customHome) css += ":root{--furrow-home:1}";
                var serialized = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(css);
                await web.ExecuteScriptAsync("(()=>{window.frArt="+(customHome?"true":"false")+";document.querySelector('style#furrow-local')?.remove();" +
                    "const s=document.createElement('style');s.id='furrow-local';s.textContent=" + serialized + ";document.head.append(s)})()");
            }
            catch (InvalidOperationException) { /* Closing or navigating. */ }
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
            return ItemFromRoute(server, web.CoreWebView2.Source);
        }
        void ShowTools()
        {
            var menu = new ContextMenuStrip { Font = Font };
            menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Items.Add("Play current title in mpv", null, delegate { PlayInWindow(); }).Enabled = web.Visible;
            if (watchPage != null) menu.Items.Add("Playback status    F3", null, delegate { PlaybackStatus(); });
            OutputMenu(menu);
            ExperienceMenu(menu);
            menu.Items.Add("Open title in Furrow", null, delegate { LaunchNative("detail"); }).Enabled = web.Visible;
            menu.Items.Add("Native Furrow", null, delegate { LaunchNative("home"); });
            menu.Items.Add("Downloads", null, delegate { LaunchNative("downloads"); });
            menu.Items.Add("Companion settings", null, delegate { LaunchNative("settings"); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Furrow Dusk theme", null, delegate { dusk = !dusk; ApplyOptions(true); }) { Checked = dusk });
            var scale = new ToolStripMenuItem("Interface size   " + zoom + "%");
            foreach (int percent in new[] { 75, 90, 100, 110, 125, 150, 175, 200 })
                scale.DropDownItems.Add(new ToolStripMenuItem(percent + "%", null,
                    delegate { zoom = percent; ApplyOptions(true); }) { Checked = zoom == percent });
            menu.Items.Add(scale);
            var palette = new ToolStripMenuItem("Accent colour");
            var names = new[] { "Server default", "Furrow gold", "Mint", "Lavender", "Sky" };
            for (int i = 0; i < names.Length; i++) {
                int choice = i;
                palette.DropDownItems.Add(new ToolStripMenuItem(names[i], null,
                    delegate { accent = choice; ApplyOptions(true); }) { Checked = accent == choice });
            }
            menu.Items.Add(palette);
            menu.Items.Add(new ToolStripMenuItem("Reduce motion", null, delegate { reduceMotion = !reduceMotion; ApplyOptions(true); }) { Checked = reduceMotion });
            menu.Items.Add(new ToolStripMenuItem("Gold focus ring", null, delegate { highlight = !highlight; ApplyOptions(true); }) { Checked = highlight });
            menu.Items.Add("Restore Silo appearance", null, delegate { zoom = 100; dusk = false; customHome = false; accent = 0; reduceMotion = highlight = false; ApplyOptions(true); });
            menu.Items.Add(new ToolStripSeparator());
            if (previousRoute != null && Omega(server) && watchPage == null)
                menu.Items.Add("Return to " + previousRoute.Host, null, delegate { OfferRoute(previousRoute, this); });
            menu.Items.Add("Change server    Ctrl+L", null, delegate { Shortcut(Keys.Control | Keys.L); });
            menu.Items.Add("Fullscreen    F11", null, delegate { Shortcut(Keys.F11); });
            menu.Show(this, 20, 20);
        }

        ProcessStartInfo NativeStart(string action)
        {
            var dir = Path.Combine(Application.StartupPath, "Native");
            var info = new ProcessStartInfo(Path.Combine(dir, "furrow.exe")) { UseShellExecute = false, WorkingDirectory = dir };
            foreach (var kind in new[] { "CONFIG", "DATA", "STATE", "CACHE" })
                info.EnvironmentVariables["XDG_" + kind + "_HOME"] = Path.Combine(home, "Native", kind);
            info.EnvironmentVariables.Remove("FURROW_DEV_START");
            info.EnvironmentVariables["FURROW_SILO_ACTION"] = action;
            info.EnvironmentVariables["FURROW_SILO_SERVER"] = server == null ? "" : server.AbsoluteUri;
            return info;
        }

        bool launching;
        async void LaunchNative(string action)
        {
            if (launching) return;
            launching = true;
            try
            {
                if (action == "detail")
                {
                    var id = CurrentItem();
                    if (id == null)
                    {
                        MessageBox.Show(this, "Open a title from your Silo library or start an episode in the web player, then try F2 again. Discovery pages do not identify a library item.", "Furrow Dev");
                        return;
                    }
                    action += ":" + id;
                }
                var info = NativeStart(action);
                if (web.Visible) await web.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(m=>m.pause())");
                using (var child = Process.Start(info))
                {
                    Hide();
                    await System.Threading.Tasks.Task.Run(() => child.WaitForExit());
                }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not open native Furrow"); }
            finally
            {
                launching = false;
                if (!IsDisposed) { Show(); Activate(); if (web.Visible) web.Focus(); }
            }
        }
    }
}

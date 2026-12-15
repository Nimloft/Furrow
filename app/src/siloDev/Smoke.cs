namespace Furrow.SiloDev
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading.Tasks;
    using System.Windows.Forms;

    internal sealed partial class Furrow
    {
        class Smoke
        {
            static int version = 1;
            static bool registered,completed,synced;
            static async Task Serve(TcpListener listener)
            {
                while (true)
                using (var client = await listener.AcceptTcpClientAsync())
                using (var stream = client.GetStream())
                {
                    var reader = new StreamReader(stream);
                    var request = await reader.ReadLineAsync();
                    if (request == null) continue;
                    string line;
                    bool range=false;
                    while (!string.IsNullOrEmpty(line=await reader.ReadLineAsync()))
                        if(line.Equals("Range: bytes=16-",StringComparison.OrdinalIgnoreCase))range=true;
                    if(request.Contains("/api/v2/downloads") || request.Contains("/api/v2/capabilities/downloads") || request.Contains("/api/v2/watch/") || request.Contains("/api/v2/catalog/series/") || request.Contains("/api/v2/sync/progress")){
                        var id=new {id="receipt",content_id="movie:sample",media_file_id="42",file_size=2184949198L,device_id="fixture",status=completed?"completed":"ready",revision=1,quality="original"};
                        object dataBody=new {};
                        bool file=request.Contains("/receipt/file");
                        if(request.Contains("capabilities"))dataBody=new {enabled=true,download_allowed=true,season_download=true};
                        else if(request.Contains("/catalog/series/"))dataBody=new {items=new[]{new {content_id="episode:one"},new {content_id="episode:two"}}};
                        else if(request.Contains("/watch/episode"))dataBody=new {series_id="series:sample",season_number=1};
                        else if(request.Contains("/watch/"))dataBody=new {title="Test film",content_id="movie:sample",versions=new[]{new {file_id=42}}};
                        else if(request.Contains("/sync/")){synced=true;dataBody=new {items=new[]{new {status="success"}}};}
                        else if(request.StartsWith("PATCH"))completed=true;
                        else{
                            if(request.StartsWith("POST"))registered=true;
                            dataBody=new {items=registered?new object[]{id}:new object[0],page=new {has_more=false}};
                        }
                        byte[] content=file?File.ReadAllBytes(Path.Combine(Application.StartupPath,"..","..","docs","media","splash.gif")):
                            Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(dataBody));
                        var responseCode="200 OK";
                        if(file && range){
                            responseCode="206 Partial Content\r\nContent-Range: bytes 16-"+(content.Length-1)+"/"+content.Length;
                            content=content.Skip(16).ToArray();
                        }
                        var header=Encoding.ASCII.GetBytes("HTTP/1.1 "+responseCode+"\r\nContent-Type: "+(file?"video/mp4":"application/json")+"\r\nContent-Length: "+content.Length+"\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(header,0,header.Length);await stream.WriteAsync(content,0,content.Length);
                        continue;
                    }
                    if (request.StartsWith("POST /api/v2/playback/start ")) {
                        var response = Encoding.ASCII.GetBytes("HTTP/1.1 201 Created\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n{\"playback_plan\":{\"delivery\":\"original_http\",\"stream\":{\"url\":\"/api/v2/stream/sample\"}}}");
                        await stream.WriteAsync(response,0,response.Length);
                        continue;
                    }
                    if (request.StartsWith("GET /api/v2/stream/sample?test=signed ")) {
                        var clip = File.ReadAllBytes(Path.Combine(Application.StartupPath, "..", "..", "docs", "media", "splash.gif"));
                        var header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: image/gif\r\nContent-Length: " + clip.Length + "\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(header, 0, header.Length);
                        await stream.WriteAsync(clip, 0, clip.Length);
                        continue;
                    }
                    var title = request.StartsWith("GET /silo/ ") ? "Silo " + version : "Other";
                    var data = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n<title>" + title + "</title><body>Loading...<script>setTimeout(()=>{if(document.body.innerText.trim()==='Loading...')document.body.innerHTML='<main><h1>Ready</h1></main>'},450)</script></body>");
                    await stream.WriteAsync(data, 0, data.Length);
                }
            }

            static async Task Until(Func<bool> ready, string description)
            {
                for (int i = 0; i < 200; i++)
                {
                    if (ready()) { Console.WriteLine("PASS " + description); return; }
                    await Task.Delay(100);
                }
                throw new Exception(description);
            }

            [STAThread]
            static int Main()
            {
                // Published 0.9.0 fixture verifies compatibility with the existing release key.
                var sums=Encoding.ASCII.GetBytes("30316a14b056d74ceddee9ae8f9016e2bbed7526119c7b6eed8754be383db87c  Furrow-0.9.0-Setup.exe\n30316a14b056d74ceddee9ae8f9016e2bbed7526119c7b6eed8754be383db87c  Furrow-Setup.exe\n");
                const string sig="whaUZ73atr+vYuDrIRgTmsTdshca6OH0S5kNWw+akPqvbQNXBiROr6BN8T/tn5NHYeVm2C2XdEL8w/yQLR++Cg==";
                var hash=VerifiedDigest("0.9.0",sums,sig);
                try{VerifiedDigest("0.9.0",sums,"A"+sig.Substring(1));return 1;}catch(InvalidDataException){}
                try{VerifiedDigest("0.9.1",sums,sig);return 1;}catch(InvalidDataException){}
                try{VerifyInstaller(new MemoryStream(sums),hash);return 1;}catch(InvalidDataException){}
                if(!Newer("99.0.0")||Newer("0.9.0")||Newer("1.0.0-rc")||Newer(BuildVersion.ToString(3)))return 1;
                Console.WriteLine("PASS release key, signature, installer integrity and version checks");
                Application.EnableVisualStyles();
                Application.ThreadException+=(source,error)=>{Console.Error.WriteLine(error.Exception);Application.Exit();};
                var form = new Furrow(Path.Combine(Path.GetTempPath(), "furrow-test-" + Guid.NewGuid()));
                form.Opacity = 0;
                int result = 1;
                form.Shown += async delegate {
                    try
                    {
                        await Until(() => form.connect.Enabled, "WebView2 startup");
                        if (ParseServer("file:///test") != null || ParseServer("https://a:b@host") != null ||
                            ParseServer("https://host/?token=secret") != null ||
                            SameOrigin(new Uri("https://host"), new Uri("https://host.example"))) throw new Exception("URL validation");
                        var listener = new TcpListener(IPAddress.Loopback, 0);
                        listener.Start();
                        var serving = Serve(listener);
                        string url = "http://" + listener.LocalEndpoint + "/silo/";
                        form.address.Text = url;
                        form.connect.PerformClick();
                        if(!form.splash.Visible || form.setup.Visible)throw new Exception("startup splash");
                        var core = form.web.CoreWebView2;
                        core.ProcessFailed += (s,e) => Console.WriteLine("Browser failure " + e.ProcessFailedKind + " " + e.Reason + " " + e.ExitCode);

                        await Until(() => core.DocumentTitle == "Silo 1" && File.Exists(form.ServerFile) && File.ReadAllText(form.ServerFile) == url, "base path and saved address");
                        await core.ExecuteScriptAsync("performance.clearResourceTimings();history.pushState({},null,'/silo/item/movie%3Aheat-1995?libraryId=3')");
                        await Until(() => form.CurrentItem() == "movie:heat-1995", "cached item without catalog request");
                        await core.ExecuteScriptAsync("history.pushState({},null,'/watch/episode%3Atest-2?restart=1')");
                        await Until(() => form.CurrentItem() == "episode:test-2", "episode watch route after in-page navigation");
                        if(form.preferMpv || form.pending || core.IsMuted || form.mpv!=IntPtr.Zero)throw new Exception("Silo default");
                        await Until(()=>!form.splash.Visible,"splash dismissed after content");
                        foreach (var invalid in new[] { "title/movie/123", "item/", "item/a%2Fb", "watch/a/b", "?id=movie", "item/%252F", "admin/item/a" })
                            if (ItemFromRoute(form.server, url + invalid) != null) throw new Exception("invalid item: " + invalid);
                        if (ItemFromRoute(form.server, "https://other.example/item/movie") != null) throw new Exception("foreign origin");
                        await core.ExecuteScriptAsync("history.replaceState({},null,'/silo/')");
                        await Until(() => form.CurrentItem() == null, "home clears selected item");
                        form.zoom = 125;
                        form.highlight = true;
                        form.ApplyOptions(true);
                        form.zoom = 100;
                        form.ReadOptions();
                        if (form.zoom != 125) throw new Exception("saved zoom");
                        version++;
                        form.Shortcut(Keys.Control | Keys.R);
                        await Until(() => core.DocumentTitle == "Silo 2", "server UI change without rebuild");
                        form.Shortcut(Keys.F11);
                        if (form.FormBorderStyle != FormBorderStyle.None) throw new Exception("fullscreen");
                        form.Shortcut(Keys.F11);
                        if (form.FormBorderStyle == FormBorderStyle.None) throw new Exception("restore");
                        if (await core.ExecuteScriptAsync("document.querySelector('style#furrow-local').textContent.includes('focus-visible')") != "true") throw new Exception("local style");
                        if (!Omega(new Uri("https://uk.ompremium.cc")) || Omega(new Uri("https://uk.ompremium.cc.invalid")) ||
                            Omega(new Uri("https://badompremium.cc"))) throw new Exception("Omega hostname boundary");
                        form.WindowState = FormWindowState.Normal;
                        form.ClientSize = new System.Drawing.Size(1240,460);
                        form.zoom = 100;
                        form.themeIndex = 0;
                        form.ApplyOptions(true);
                        await core.ExecuteScriptAsync(@"history.pushState({},null,'/settings/playback');
                            document.body.innerHTML=`<style>
                              body{display:flex;margin:0;background:#151518;color:#ededf0;font:15px Segoe UI;--border:#323238}
                              a{text-decoration:none}aside{padding:28px;background:#0f0f11;width:170px;box-sizing:content-box;height:100vh}body{overflow:hidden}
                              main{padding:32px 46px;flex:1}h1{margin:0 0 34px;font-size:30px}
                              .row{display:flex;align-items:center;justify-content:space-between}
                              section>div{display:grid;grid-template-columns:165px 1fr;padding:28px 0;border-block:1px solid var(--border)}
                              p{color:#aaaab5;font-size:14px}button{color:white;background:none;border:1px solid var(--border);border-radius:10px;padding:9px 16px;font:600 14px Segoe UI}
                              aside div{padding:12px}aside .sel{margin-top:38px;color:var(--primary);background:#252529;border-radius:12px}
                            </style>
                            <aside><a class=sidebar-logo href=/><span class=sidebar-fade><span style='width:112px;height:48px'><img src='/silo-wordmark-sidebar.png'></span></span></a>
                            <div class=sel>Playback</div><div>Language &amp; Subtitles</div><div>Your Devices</div></aside>
                            <main><h1>Playback</h1><section class=settings-section><div><h3>Connection</h3>
                            <div><div class=row><strong>Connection speed</strong><button>Test speed</button></div>
                            <p>Test the connection to your Silo server.</p></div></div></section></main>`");
                        await Task.Delay(350);
                        if (await core.ExecuteScriptAsync("!!document.querySelector('#furrow-omega')") != "false") throw new Exception("unexpected Omega link");
                        await core.ExecuteScriptAsync(Overlay(true));
                        await Task.Delay(350);
                        if (await core.ExecuteScriptAsync("document.querySelectorAll('#furrow-omega').length===1 && document.querySelector('img').alt==='Furrow'") != "true") throw new Exception("branding and Omega");
                        using(var shot = File.Create(Path.Combine(Application.StartupPath,"Preview.png")))
                            await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, shot);
                        Console.WriteLine("PASS branding, Omega placement and hostname boundaries");
                        await core.ExecuteScriptAsync(@"document.body.insertAdjacentHTML('beforeend',
                            '<section id=verdict><div id=v-kicker>Best route for you</div><ul id=v-addr><li><button class=addr><span class=label>Silo</span><span class=host><span>https://</span>silo.ompremium.cc</span></button></li></ul></section>')");
                        foreach(var host in new[] { "silo.ompremium.cc", "silo.cdn.ompremium.cc", "silocdn2.ompremium.cc" }) {
                            await core.ExecuteScriptAsync("document.querySelector('.host').lastChild.textContent='" + host + "'");
                            if (Recommendation(await core.ExecuteScriptAsync(ReadVerdict)).Host != host) throw new Exception("recommendation");
                        }
                        await core.ExecuteScriptAsync("document.querySelector('.host').lastChild.textContent='silo.ompremium.cc.invalid'");
                        if (Recommendation(await core.ExecuteScriptAsync(ReadVerdict)) != null) throw new Exception("untrusted recommendation");
                        await core.ExecuteScriptAsync("document.querySelector('.host').lastChild.textContent='silo.ompremium.cc';document.querySelector('#v-kicker').textContent='Shared result'");
                        if (Recommendation(await core.ExecuteScriptAsync(ReadVerdict)) != null) throw new Exception("shared recommendation");
                        Console.WriteLine("PASS Direct, CDN, CDN2 and rejected shared or invalid verdicts");
                        await core.ExecuteScriptAsync("document.querySelector('.sidebar-logo img').click()");
                        await Until(() => core.DocumentTitle == "Other" && new Uri(core.Source).AbsolutePath == "/", "logo opens home");
                        await core.ExecuteScriptAsync(@"document.body.innerHTML=`<main><div><section class=section-row><h2>Continue Watching</h2><div class=media-card-longpress>
                            <a href=/item/sample><img src=/poster alt=Sample></a><a href=/watch/sample>Play</a></div></section>
                            <section class=section-row><h2>Comedy</h2>
                              <a href=/item/sample><img src=/poster alt=Duplicate></a>
                              <a href=/item/seen><img src=/poster alt=Watched></a>
                              <a href=/item/partial><img src=/poster alt=Started></a>
                              <a href=/item/demo onclick='window.movieOpened=true;return false'><img src=/poster alt=Demo></a>
                            </section></div></main>`;
                            for(const id of ['sample','seen','partial','demo']){
                              window.furrowCatalogue.set(id,{title:id==='demo'?'Demo title':id,type:'movie',runtime:80,genres:['Comedy'],
                                position_seconds:id==='partial'?31:0,user_state:{played:id==='seen'}});
                            }window.dispatchEvent(new Event('furrow-items'))");
                        await Task.Delay(500);
                        if(await core.ExecuteScriptAsync("document.querySelector('.fr-title')?.textContent")!="\"Demo title\"")throw new Exception("Furrow home");
                        if(await core.ExecuteScriptAsync(@"(()=>{
                          document.querySelector('.fr-nav button:last-child').click();
                          const editor=document.querySelector('.fr-editor');
                          editor.querySelector('input').click();
                          const hidden=document.querySelector('.fr-hidden');
                          editor.querySelector('input').click();
                          document.querySelector('.fr-nav button:nth-of-type(2)').click();
                          const single=editor.querySelectorAll('.fr-result').length===1;
                          editor.querySelector('button.fr-gold').click();
                          const picked=window.movieOpened&&!editor.open;
                          window.movieOpened=false;
                          document.querySelector('.fr-nav button:nth-of-type(2)').click();
                          editor.querySelector('.fr-result').click();
                          return !!hidden && single && picked && window.movieOpened && !editor.open;
                        })()")!="true")throw new Exception("designer or filter");
                        if(await core.ExecuteScriptAsync(@"(()=>{
                          document.querySelector('.fr-nav button:nth-of-type(3)').click();
                          const cinema=document.querySelector('main').classList.contains('fr-cinema');
                          document.querySelector('.fr-actions button:last-child').click();
                          return cinema&&!document.querySelector('main').classList.contains('fr-cinema');
                        })()")!="true")throw new Exception("cinema toggle");
                        Console.WriteLine("PASS unwatched spotlight, Cinema, visibility, movie results and direct pick");
                        await core.ExecuteScriptAsync("document.querySelector('.fr-nav button:last-child').click()");
                        foreach(int index in new[]{1,2,0}){
                            var name=themes[index].Name;
                            var click="document.querySelector('[data-theme-choice="+name+"]').click()";
                            var parameters=new System.Web.Script.Serialization.JavaScriptSerializer()
                                .Serialize(new {expression=click,userGesture=true});
                            await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",parameters);
                            await Until(()=>form.themeIndex==index,"theme picker "+name);
                            form.themeIndex=-1;
                            form.ReadOptions();
                            if(form.themeIndex!=index)
                                throw new Exception("saved theme");
                            if(await core.ExecuteScriptAsync("document.querySelector('[data-theme-choice="+name+"]').ariaPressed==='true' && getComputedStyle(document.body).getPropertyValue('--fr-bg').trim()==='"+themes[index].Base+"'")!="true")
                                throw new Exception("theme styles or selection");
                        }
                        if(form.ThemeLink("https://invalid.example/#furrow-theme-Velvet") || form.ThemeLink(url+"#furrow-theme-Unknown"))
                            throw new Exception("invalid theme origin or name");
                        await core.ExecuteScriptAsync("document.querySelector('.fr-editor').close()");
                        if(BufferTarget(8000000,false)!=30 || BufferTarget(50000000,false)!=75 || BufferTarget(10000,true)!=120)throw new Exception("buffer policy");
                        form.SaveVerdict(new Uri("https://silo.ompremium.cc"),"155 / 649 / 479 Mbps");
                        if(!File.ReadAllText(form.routesFile).Contains("155 / 649 / 479"))throw new Exception("route memory");
                        await core.ExecuteScriptAsync("history.pushState({},null,'/item/movie:sample');window.onpopstate=()=>fetch('/api/v2/playback/start',{method:'POST'}).then(()=>fetch('/api/v2/stream/sample?test=signed')).then(r=>r.arrayBuffer())");
                        await Until(() => form.CurrentItem() == "movie:sample", "item for playback");
                        form.PlayInWindow();
                        await Until(() => form.mpv != IntPtr.Zero && form.position > 0 && form.Number("width") > 0, "in-window mpv video over loopback");
                        if(form.delivery!="original_http")throw new Exception("201 playback response not accepted");
                        form.ReadWatch(@"{""content_id"":""movie:sample"",""title"":""Fixture"",""intro"":{""start_seconds"":0,""end_seconds"":25},""credits"":{""start_seconds"":0.1}}");
                        form.hasNext=true;
                        if(!form.hud.Intro || !form.hud.UpNext)throw new Exception("marker state");
                        using(var bar=form.hud.Render(1100,218))
                            if(!form.hud.Present(bar,new System.Drawing.Point(0,0),0))throw new Exception("Windows alpha overlay");
                        foreach(string menu in new[]{"Audio","Subtitles","More"}){
                            form.hud.Open(menu);
                            using(var image=form.hud.Render(620,380)){}
                            if(!form.Shortcut(Keys.Escape) || form.mpv==IntPtr.Zero)throw new Exception("menu exit");
                        }
                        if(await core.ExecuteScriptAsync(@"(()=>{
                            const v=document.createElement('video'),next=document.createElement('button');
                            Object.defineProperty(v,'readyState',{value:4});
                            next.ariaLabel='Next episode';
                            document.body.append(v,next);
                            let played=false,paused=false,ended=false,clicked=false;
                            v.onplay=()=>played=true;v.onpause=()=>paused=true;v.onended=()=>ended=true;next.onclick=()=>clicked=true;
                            const first=frClock.tick(14,false,false);
                            frClock.tick(18,true,false);
                            const valid=v.currentTime===18 && v.paused && first.next;
                            frClock.next();frClock.tick(20,true,true);frClock.release();
                            next.remove();v.remove();
                            return valid && played && paused && clicked && ended && !v.hasOwnProperty('currentTime');
                        })()")!="true")throw new Exception("Silo clock");
                        Console.WriteLine("PASS native overlay, menus, marker windows, Silo clock, pause, next and completion");
                        form.PlaybackStatus();
                        if(!form.inspector.Visible || !form.inspector.Text.Contains("Buffer"))throw new Exception("inspector");
                        form.PlaybackStatus();
                        form.directOnly=true;
                        if(form.NeedsApproval())throw new Exception("direct playback incorrectly blocked");
                        form.delivery="server_transcode_hls";
                        if(!form.NeedsApproval())throw new Exception("transcode warning missing");
                        form.delivery="unknown";
                        if(!form.NeedsApproval())throw new Exception("unverified playback accepted");
                        form.directOnly=false;
                        File.WriteAllLines(form.ScreenFile(),new[]{"7.1","True","True","True"});
                        form.ApplyDisplayProfile();
                        if(form.layout!="7.1" || !form.passthrough || !form.exclusive || !form.matchRate)throw new Exception("display profile");
                        File.WriteAllText(form.ScreenFile(),""); form.ReadOptions();
                        Console.WriteLine("PASS HTTP 201, Direct Play policy, display profile, native inspector, route memory and buffering policy");
                        if (form.controls == null || !form.controls.IsEnabled) throw new Exception("Windows transport");
                        form.Shortcut(Keys.MediaPlayPause);
                        await Until(() => form.Number("pause")==1, "media key pause");
                        form.Shortcut(Keys.MediaPlayPause);
                        await Until(() => form.Number("pause")==0, "media key resume");
                        form.WebPlayer();
                        if (!form.fallback.Visible || form.controls != null) throw new Exception("browser badge or controls cleanup");
                        if (RateError(23,23.976)>0.0001 || RateError(60,24)<0.01 || RateError(120,24)>0.0001) throw new Exception("rate matching");
                        form.preferMpv=true;form.ApplyOptions(true);
                        form.preferMpv=false;form.ReadOptions();
                        if(!form.preferMpv)throw new Exception("mpv opt in");
                        await core.ExecuteScriptAsync("history.pushState({},null,'/watch/episode:sample');fetch('/api/v2/stream/sample?test=signed').then(r=>r.arrayBuffer())");
                        await Until(() => form.mpv != IntPtr.Zero && form.Number("width")>0, "automatic mpv without a playback POST");
                        form.WebPlayer();
                        if (core.IsMuted) throw new Exception("web player still muted");
                        if (form.selection != "Single media request") throw new Exception("missing POST recovery");
                        form.candidates.Clear();
                        form.requested.Clear();
                        form.ObserveMedia(new Uri(url + "segments/1.m4s"),"video/mp4");
                        form.ObserveMedia(new Uri(url + "subtitles/test.vtt"),"text/vtt");
                        if (form.candidates.Count != 0) throw new Exception("segment exclusion");
                        form.ObserveMedia(new Uri(url + "first.mp4"),"video/mp4");
                        form.ObserveMedia(new Uri(url + "second.mp4"),"video/mp4");
                        if (await form.ResolveMedia(form.watchPage) != null) throw new Exception("ambiguous media");
                        Console.WriteLine("PASS segment exclusion and ambiguous media");
                        await Task.Delay(1600);
                        if (core.IsMuted) throw new Exception("web player still muted after playback");
                        form.mpv = mpv_create();
                        form.passthrough = form.exclusive = true;
                        form.layout = "5.1";
                        form.ConfigureOutput();
                        mpv_terminate_destroy(form.mpv);
                        form.mpv = IntPtr.Zero;
                        Console.WriteLine("PASS mpv accepts receiver options");
                        if (Environment.GetEnvironmentVariable("FURROW_CHECK_OMEGA") == "1") {
                            form.OpenOmega();
                            var dialog = form.OwnedForms.Single();
                            dialog.Opacity = 0;
                            var browser = dialog.Controls.OfType<Microsoft.Web.WebView2.WinForms.WebView2>().Single();
                            await Until(() => browser.CoreWebView2 != null && browser.CoreWebView2.DocumentTitle == "Omega Speedtest" && !dialog.Controls.OfType<Label>().Single().Visible, "Omega site rendered in app");
                            using (var image = File.Create(Path.Combine(Application.StartupPath,"Omega.png")))
                                await browser.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, image);
                            dialog.Close();
                        }
                        if (form.surface != null || core.IsMuted) throw new Exception("return to Silo");
                        if(form.taskbar==null || System.Runtime.InteropServices.Marshal.SizeOf(typeof(Thumb))!=552)throw new Exception("taskbar interop");
                        if(PadKey(new Windows.Gaming.Input.GamepadReading{Buttons=Windows.Gaming.Input.GamepadButtons.A})!="accept")throw new Exception("gamepad mapping");
                        await core.ExecuteScriptAsync(@"history.pushState({},null,'/item/movie:sample');const field=document.createElement('input');field.id='query';document.body.prepend(field);field.focus();
                            fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':'one','X-Silo-Device-Id':'fixture',Authorization:'fixture'}})");
                        await Until(()=>form.watchPage==null,"return from web playback");
                        form.PadAction("accept");
                        await Until(()=>form.keyboard!=null,"controller opens keyboard");
                        form.KeyboardAction("accept");
                        await Task.Delay(100);
                        if(await core.ExecuteScriptAsync("document.getElementById('query').value==='q'")!="true")throw new Exception("keyboard text");
                        form.KeyboardAction("toggle");form.KeyboardAction("back");
                        if(await core.ExecuteScriptAsync(@"(()=>{
                            const skip=document.createElement('a');skip.className='sr-only';skip.href='#main-content';skip.textContent='Skip to content';
                            document.body.prepend(skip);document.activeElement.blur();window.frControl('down');
                            const skipped=document.activeElement!==skip;skip.focus();
                            const accessible=document.activeElement===skip;skip.remove();return skipped&&accessible;
                        })()")!="true")throw new Exception("skip link focus");
                        form.ShowDownloads();
                        await Until(()=>form.ownerKey!="" && !form.working,"single sign-in downloads");
                        if((await form.Request("season",new {item="episode:one"})).episodes.Length!=2)throw new Exception("season list");
                        await form.QueueMovie("movie:sample");
                        form.transfer=null;
                        if((await form.Request("list",new {})).rows.Single().size!=2184949198L)throw new Exception("large download size");
                        var saved=form.Records().Single();
                        if(!registered || !completed || !saved.ready || !File.Exists(form.MediaFile(saved)))throw new Exception("offline file");
                        var path=form.MediaFile(saved);
                        var original=File.ReadAllBytes(path);
                        File.Move(path,path+".part");
                        File.WriteAllBytes(path+".part",original.Take(16).ToArray());
                        saved.ready=false;saved.validator="\"fixture\"";
                        await form.Transfer(saved);
                        form.transfer=null;
                        if(!File.ReadAllBytes(path).SequenceEqual(original))throw new Exception("resumed file mismatch");
                        form.PlayLocal(saved);
                        await Until(()=>form.mpv!=IntPtr.Zero && form.Number("width")>0 && form.position>0,"download playback in same window");
                        if(!form.TaskbarMessage(Message.Create(form.Handle,0x111,new IntPtr((0x1800<<16)|3201),IntPtr.Zero)))throw new Exception("thumbnail command");
                        await Until(()=>form.Number("pause")==1,"taskbar pause command");
                        form.FinishTitle();
                        await Until(()=>form.mpv==IntPtr.Zero && !form.working && synced,"offline progress sync");
                        form.CloseDownloads();
                        if(Directory.Exists(Path.Combine(Application.StartupPath,"Native")))throw new Exception("Unexpected companion");
                        Console.WriteLine("PASS standalone Windows image");
                        listener.Stop();
                        try { await serving; } catch (Exception) { if (listener.Server.IsBound) throw; }
                        form.Shortcut(Keys.Control | Keys.L);
                        form.connect.PerformClick();
                        await Until(() => form.setup.Visible && form.status.Text.Contains("failed"), "offline recovery");
                        form.ShowDownloads();
                        await Until(()=>form.ownerKey=="" && !form.working && form.downloadPanel!=null,"offline library");
                        if(!form.Records().Single().ready)throw new Exception("offline shelf lost");
                        form.CloseDownloads();
                        result = 0;
                    }
                    catch (Exception e) { Console.Error.WriteLine(e + " " + form.status.Text); }
                    finally { form.Close(); }
                };
                Application.Run(form);
                return result;
            }
        }
    }
}

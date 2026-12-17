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
        partial class Smoke
        {
            static int radarChecks,streamChecks;
            static string spoilerPuts="";
            static bool spoilerImages;
            static int brightness=172;
            static int version = 1;
            static bool registered,completed,synced,watchedFirst,smartFixture;
            static async Task Serve(TcpListener listener)
            {
                while (true)
                using (var client = await listener.AcceptTcpClientAsync())
                try {
                    var stream=client.GetStream();
                    stream.ReadTimeout=5000;
                    var reader = new StreamReader(stream);
                    var request = await Task.Run(()=>reader.ReadLine());
                    if (request == null) continue;
                    string line;
                    int contentLength=0;
                    bool range=false;
                    while (!string.IsNullOrEmpty(line=await reader.ReadLineAsync()))
                        if(line.Equals("Range: bytes=16-",StringComparison.OrdinalIgnoreCase))range=true;
                        else if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))contentLength=int.Parse(line.Split(':')[1]);
                    if(request.StartsWith("GET /api/v2/profiles/household/sessions ")){
                        int phase=streamChecks++%5;
                        var items=Enumerable.Range(1,phase==1?3:phase==3?0:2).Select(i=>new {
                            profile_name="Viewer "+i,client_label=i==1?"Living room TV":"Laptop",client_name="Silo",
                            is_paused=i==2,media_title=i==1?"Northern Lights":"Pilot",series_title=i==1?"":"Coastlines",
                            source_video_resolution="1080p",position_seconds=1800,file_duration=3600
                        }).ToArray();
                        var body=phase==2?"{}":new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new{items});
                        var response=Encoding.UTF8.GetBytes("HTTP/1.1 "+(phase==2?"403 Forbidden":"200 OK")+"\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n"+body);
                        await stream.WriteAsync(response,0,response.Length);continue;
                    }
                    if(request.Contains("/json/state ")){
                        if(request.StartsWith("POST")){
                            var bytes=new char[contentLength];
                            await reader.ReadBlockAsync(bytes,0,contentLength);
                            var state=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,int>>(new string(bytes).Replace("\"on\":true,",""));
                            brightness=state["bri"];
                        }
                        var response=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n{\"on\":true,\"bri\":"+brightness+"}");
                        await stream.WriteAsync(response,0,response.Length);continue;
                    }
                    if(request.Contains(" /api/v2/settings/values/")){
                        // Silo's per-profile spoiler switches: images start off, overviews already on.
                        string body="{}";
                        if(request.StartsWith("GET /api/v2/settings/values/effective?"))
                            body="{\"items\":[{\"key\":\"catalog.hide_unwatched_episode_images\",\"value\":"+(spoilerImages?"true":"false")+",\"source\":\"profile\"},"+
                                 "{\"key\":\"catalog.hide_unwatched_episode_overviews\",\"value\":true,\"source\":\"profile\"}]}";
                        else if(request.StartsWith("PUT ")){
                            var bytes=new char[contentLength];
                            await reader.ReadBlockAsync(bytes,0,contentLength);
                            var key=request.Split(' ')[1].Split('?')[0].Split('/').Last();
                            var on=new string(bytes).Contains("true");
                            if(key=="catalog.hide_unwatched_episode_images")spoilerImages=on;
                            spoilerPuts+=key.Replace("catalog.hide_unwatched_episode_","")+"="+on.ToString().ToLowerInvariant()+(request.Contains("scope=profile&profile_id=one")?"":"!scope")+";";
                        }
                        var settingsBody=Encoding.UTF8.GetBytes(body);
                        var head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: "+settingsBody.Length+"\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(head,0,head.Length);await stream.WriteAsync(settingsBody,0,settingsBody.Length);
                        continue;
                    }
                    if(request.StartsWith("GET /api/v2/catalog/items/series:shield/episodes ")){
                        // Silo's title-page episode row: two seasons, IDs without an "episode:" prefix.
                        var episodes=new[]{Tuple.Create(1,3,true),Tuple.Create(2,1,true),Tuple.Create(2,2,false),Tuple.Create(2,3,false),Tuple.Create(2,4,false)}
                            .Select(x=>new {content_id="show-s"+x.Item1+"e"+x.Item2,type="episode",title="Secret",series_title="Shield show",series_id="series:shield",
                                season_number=x.Item1,episode_number=x.Item2,user_data=new {played=x.Item3}}).ToArray();
                        var body=Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {items=episodes}));
                        var header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(header,0,header.Length);await stream.WriteAsync(body,0,body.Length);
                        continue;
                    }
                    if(request.Contains("/api/v2/downloads") || request.Contains("/api/v2/capabilities/downloads") || request.Contains("/api/v2/watch/") || request.Contains("/api/v2/catalog/series/") || request.Contains("/api/v2/sync/progress")){
                        var id=new {id="receipt",content_id="movie:sample",media_file_id="42",file_size=2184949198L,device_id="fixture",status=completed?"completed":"ready",revision=1,quality="original"};
                        object dataBody=new {};
                        bool file=request.Contains("/file ") && request.Contains("/api/v2/downloads/");
                        if(request.Contains("capabilities"))dataBody=new {enabled=true,download_allowed=true,season_download=true};
                        else if(request.Contains("/catalog/series/") && request.Contains("radar") && request.Contains("/episodes"))
                            dataBody=new {items=(++radarChecks%2==1?new[]{1,3}:new[]{1,2,3,4}).Select(n=>new {content_id="episode:radar"+n,episode_number=n,season_number=1,title="Radar episode "+n}).ToArray()};
                        else if(request.Contains("/catalog/series/") && request.Contains("/episodes"))
                            dataBody=new {items=Enumerable.Range(1,4).Select(n=>new {content_id="episode:"+n,episode_number=n,season_number=1,
                                runtime=20,files=new[]{new {file_size=1024}},user_data=new {played=watchedFirst&&n==1}}).ToArray()};
                        else if(request.Contains("/catalog/series/"))dataBody=new {items=new[]{new {season_number=1}}};
                        else if(request.Contains("/watch/episode")){
                            int number;int.TryParse(request.Split(' ')[1].Last().ToString(),out number);
                            dataBody=new {content_id="episode:"+number,series_id="series:sample",season_number=1,episode_number=number,
                               series_title="Demo series",title="Title",cast=new[]{new{name="Test actor",character="Hero"}},intro=new{start_seconds=1,end_seconds=3},credits=new{start_seconds=55},versions=new[]{new {file_id=number}}};
                        }
                        else if(request.Contains("/watch/"))dataBody=new {title="Test film",content_id="movie:sample",versions=new[]{new {file_id=42}}};
                        else if(request.Contains("/sync/")){synced=true;dataBody=new {items=new[]{new {status="success"}}};}
                        else if(request.StartsWith("PATCH"))completed=true;
                        else{
                            if(request.StartsWith("POST"))registered=true;
                            var rows=new System.Collections.Generic.List<object>();
                            if(registered)rows.Add(id);
                            if(smartFixture)foreach(int n in Enumerable.Range(1,4))
                                rows.Add(new {id="episode"+n,episode_id="episode:"+n,content_id="series:sample",media_file_id=n,
                                    file_size=1024,device_id="fixture",status="completed",revision=1,quality="original"});
                            dataBody=new {items=rows,page=new {has_more=false}};
                        }
                        byte[] content=file?TestVideo():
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
                    var data = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n<title>" + title + "</title><script>requestAnimationFrame(()=>window.firstTheme=document.documentElement.dataset.frTheme||'missing')</script><body>Loading...<script>setTimeout(()=>{if(document.body.innerText.trim()==='Loading...')document.body.innerHTML='<main><h1>Ready</h1></main>'},450)</script></body>");
                    await stream.WriteAsync(data, 0, data.Length);
                }catch(IOException ex){
                    // Pausing cancels the browser request while the fixture may still be writing.
                    if(!(ex.InnerException is SocketException))throw;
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

            // Wait for a page condition instead of a fixed delay. The check that
            // follows still decides pass or fail; this only stops waiting early.
            static async Task WaitFor(Microsoft.Web.WebView2.Core.CoreWebView2 core, string condition, int timeout = 5000)
            {
                for (int waited = 0; waited < timeout; waited += 50)
                {
                    if (await core.ExecuteScriptAsync("(()=>{try{return !!(" + condition + ")}catch(e){return false}})()") == "true") return;
                    await Task.Delay(50);
                }
            }

            [STAThread]
            static int Main()
            {
                var started = DateTime.UtcNow;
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
                var form = new Furrow(Path.Combine(Application.StartupPath,"test-profile"));
                form.Opacity = 0;
                int result = 1;
                form.Shown += async delegate {
                    try
                    {
                        await Until(() => form.connect.Enabled, "WebView2 startup");
                        SetupControls(form);
                        if (ParseServer("file:///test") != null || ParseServer("https://a:b@host") != null ||
                            ParseServer("https://host/?token=secret") != null ||
                            SameOrigin(new Uri("https://host"), new Uri("https://host.example"))) throw new Exception("URL validation");
                        var listener = new TcpListener(IPAddress.Loopback, 0);
                        listener.Start();
                        var serving = Serve(listener);
                        string url = "http://" + listener.LocalEndpoint + "/silo/";
                        form.address.Text="file:///invalid";
                        form.Shortcut(Keys.F4);
                        ((Button)form.keyboard.Controls[49]).PerformClick();
                        Check(form.keyboard==null && form.setup.Visible && form.status.Text.Contains("HTTP"),"keyboard Done and invalid server message");
                        var lamp="http://"+listener.LocalEndpoint+"/json/state";
                        Check(LocalLamp("192.168.1.7")&&!LocalLamp("127.0.0.1")&&!LocalLamp("example.org"),"LAN lamp choices");
                        await form.Lighting(form.lights,lamp);
                        Check(brightness==25,"WLED dim");
                        await form.Lighting(form.lights,null);
                        Check(brightness==172,"WLED restore");
                        form.address.Text = url;
                        form.connect.PerformClick();
                        if(!form.splash.Visible || form.setup.Visible)throw new Exception("startup splash");
                        var core = form.web.CoreWebView2;
                        bool browserFailed=false;
                        core.ProcessFailed += (s,e) => {
                            browserFailed=true;
                            Console.Error.WriteLine("Browser failure " + e.ProcessFailedKind + " " + e.Reason + " " + e.ExitCode + " " + e.ProcessDescription + " " + e.FailureSourceModulePath);
                        };

                        await Until(() => core.DocumentTitle == "Silo 1" && File.Exists(form.ServerFile) && File.ReadAllText(form.ServerFile) == url, "base path and saved address");
                        await core.ExecuteScriptAsync("performance.clearResourceTimings();history.pushState({},null,'/silo/item/movie%3Aheat-1995?libraryId=3')");
                        await Until(() => form.CurrentItem() == "movie:heat-1995", "cached item without catalog request");
                        await core.ExecuteScriptAsync("history.pushState({},null,'/watch/episode%3Atest-2?restart=1')");
                        await Until(() => form.CurrentItem() == "episode:test-2", "episode watch route after in-page navigation");
                        if(form.preferMpv || form.pending || core.IsMuted || form.mpv!=IntPtr.Zero)throw new Exception("Silo default");
                        await Until(()=>!form.splash.Visible,"splash dismissed after content");
                        Check(await core.ExecuteScriptAsync("window.firstTheme==='Press Play'")=="true","theme active on first animation frame");
                        foreach (var invalid in new[] { "title/movie/123", "item/", "item/a%2Fb", "watch/a/b", "?id=movie", "item/%252F", "admin/item/a" })
                            if (ItemFromRoute(form.server, url + invalid) != null) throw new Exception("invalid item: " + invalid);
                        if (ItemFromRoute(form.server, "https://other.example/item/movie") != null) throw new Exception("foreign origin");
                        await core.ExecuteScriptAsync("history.replaceState({},null,'/silo/')");
                        await Until(() => form.CurrentItem() == null, "home clears selected item");
                        await Settings(form);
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
                        foreach(int theme in new[]{1,2,3,0}){
                            form.SelectTheme(theme);
                            var match=await core.ExecuteScriptAsync(@"(()=>{
                                const settings=document.querySelector('.settings-section');
                                const key=getComputedStyle(document.body).getPropertyValue('--fr-key').trim();
                                const button=settings.querySelector('button');
                                return [document.documentElement.dataset.frTheme,key,getComputedStyle(button).borderTopColor].join('|');
                            })()");
                            var edge=RGB(themes[theme].Edge);
                            var expected=themes[theme].Name+"|"+themes[theme].Primary+"|rgb("+edge.R+", "+edge.G+", "+edge.B+")";
                            Check(match==form.json.Serialize(expected),"settings palette "+themes[theme].Name);
                        }
                        if (await core.ExecuteScriptAsync("!!document.querySelector('#furrow-omega')") != "false") throw new Exception("unexpected Omega link");
                        await core.ExecuteScriptAsync(Overlay(true));
                        await WaitFor(core,"document.querySelectorAll('#furrow-omega').length===1 && document.querySelector('img').alt==='Furrow'");
                        if (await core.ExecuteScriptAsync("document.querySelectorAll('#furrow-omega').length===1 && document.querySelector('img').alt==='Furrow'") != "true") throw new Exception("branding and Omega");
                        using(var shot = File.Create(Path.Combine(reportDir,"Settings.png")))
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
                        await core.ExecuteScriptAsync(@"document.body.innerHTML=`<aside><a class=sidebar-logo href=/>Home</a><nav><a href=/library/1>Movies</a><a href=/search>Search</a><button id=profile>Test viewer</button></nav></aside>
                            <main><div><section class=section-row><h2>Continue Watching</h2><div class=media-card-longpress>
                            <a href=/item/sample><img src=/poster alt=Sample></a><div class=caption>Demo</div><a href=/watch/sample>Play</a></div></section>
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
                        if(await core.ExecuteScriptAsync(@"(()=>{
                          const nav=document.querySelector('[data-fr-drawer]'),menu=document.querySelector('.fr-menu');
                          if(!nav||!menu||nav.getClientRects().length)return false;
                          menu.click();
                          const open=nav.getClientRects().length>0 && nav.querySelector('a[href*=library]');
                          document.querySelector('.fr-backdrop').click();
                          const caption=document.querySelector('.caption[data-fr-caption]');
                          document.querySelector('.fr-nav>button:last-child').click();
                          const editor=document.querySelector('.fr-editor');
                          editor.querySelector('.fr-artwork').click();
                          const art=caption&&!caption.getClientRects().length;
                          editor.querySelector('.fr-theme').click();
                          editor.close();
                          return !!open&&art&&caption.getClientRects().length>0&&!nav.getClientRects().length;
                        })()")!="true")throw new Exception("navigation drawer and card presentation");
                        Console.WriteLine("PASS drawer, original destinations, caption visibility and restore");
                        if(await core.ExecuteScriptAsync(@"(()=>{
                          document.querySelector('.fr-nav>button:last-child').click();
                          document.querySelector('.fr-lab-link').click();
                          const dialog=document.querySelector('dialog.fr-lab');
                          const lab=dialog?.firstChild.shadowRoot;
                          if(!lab||!dialog.open)return false;
                          const titles=new Set();
                          for(let i=0;i<10;i++){
                            const stage=lab.querySelector('.screen');
                            titles.add(stage.ariaLabel);
                            stage.querySelector('.open').click();
                            if(!stage.querySelector('.drawer').textContent.includes('Movies'))return false;
                            stage.querySelector('.drawer button').click();
                            if(i<3)lab.querySelector('[data-pick]').click();
                            lab.querySelector('footer button:last-child').click();
                          }
                          lab.querySelectorAll('header button')[1].click();
                          const ok=lab.querySelectorAll('.screen').length===3 && titles.size===10;
                          const header=lab.querySelectorAll('header button');
                          header[1].click();header[0].click();
                          if(lab.querySelectorAll('.screen').length!==10)return false;
                          lab.querySelector('footer button').click();
                          lab.querySelector('footer button').click();
                          header[2].click();
                          header[4].click();return ok&&!dialog.open;
                        })()")!="true")throw new Exception("theme preview comparison");
                        Console.WriteLine("PASS ten preview layouts, library menus and three selections");
                        if(await core.ExecuteScriptAsync("document.querySelector('.fr-title')?.textContent")!="\"Demo title\"")throw new Exception("Furrow home");
                        if(await core.ExecuteScriptAsync(@"(()=>{
                          document.querySelector('.fr-nav>button:last-child').click();
                          const editor=document.querySelector('.fr-editor');
                          editor.querySelector('input').click();
                          const hidden=document.querySelector('.fr-hidden');
                          editor.querySelector('input').click();
                          document.querySelector('.fr-plan-open').click();document.querySelector('.fr-plan-pick').click();
                          const single=editor.querySelectorAll('.fr-result').length===1;
                          editor.querySelector('button.fr-gold').click();
                          const picked=window.movieOpened&&!editor.open;
                          window.movieOpened=false;
                          document.querySelector('.fr-plan-open').click();document.querySelector('.fr-plan-pick').click();
                          editor.querySelector('.fr-result').click();
                          return !!hidden && single && picked && window.movieOpened && !editor.open;
                        })()")!="true")throw new Exception("designer or filter");
                        if(await core.ExecuteScriptAsync(@"(()=>{
                          document.querySelector('.fr-nav>button:nth-of-type(3)').click();
                          const cinema=document.querySelector('main').classList.contains('fr-cinema');
                          document.querySelector('.fr-actions button:last-child').click();
                          return cinema&&!document.querySelector('main').classList.contains('fr-cinema');
                        })()")!="true")throw new Exception("cinema toggle");
                        Console.WriteLine("PASS unwatched spotlight, Cinema, visibility, movie results and direct pick");
                        await core.ExecuteScriptAsync("document.querySelector('.fr-nav>button:last-child').click()");
                        foreach(int index in new[]{1,2,3,0}){
                            var name=themes[index].Name;
                            var click="document.querySelector('[data-theme-choice=\""+name+"\"]').click()";
                            var parameters=new System.Web.Script.Serialization.JavaScriptSerializer()
                                .Serialize(new {expression=click,userGesture=true});
                            await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",parameters);
                            await Until(()=>form.themeIndex==index,"theme picker "+name);
                            form.themeIndex=-1;
                            form.ReadOptions();
                            if(form.themeIndex!=index)
                                throw new Exception("saved theme");
                            if(await core.ExecuteScriptAsync("document.querySelector('[data-theme-choice=\""+name+"\"]').ariaPressed==='true' && getComputedStyle(document.body).getPropertyValue('--fr-bg').trim()==='"+themes[index].Base+"'")!="true")
                                throw new Exception("theme styles or selection");
                            if(await core.ExecuteScriptAsync(@"(()=>{
                              const find=s=>document.querySelector(s),visible=s=>!!find(s)?.getClientRects().length;
                              const tone=find('main').dataset.frTone;
                              if(!visible('.fr-menu')||!visible('.fr-hero'))return false;
                              if(tone==='Cassette')return visible('.fr-sticker')&&getComputedStyle(find('.fr-hero'),'::after').display==='none';
                              if(tone==='Junction')return innerWidth<1080?visible('.fr-nav>button:nth-of-type(2)'):
                                visible('.fr-finish')&&visible('.fr-resume')&&getComputedStyle(find('.fr-nav')).position==='fixed';
                              if(tone==='Panorama')return innerWidth<=900||visible('.fr-preview')&&find('.fr-preview').ariaLabel==='Play sample';
                              return tone==='Press Play'&&(innerWidth<1000||visible('.fr-resume'));
                            })()")!="true")throw new Exception("home layout "+name);
                            await core.ExecuteScriptAsync("document.querySelector('.fr-editor').close();document.querySelector('.fr-menu').click()");
                            await Task.Delay(100);
                            Check(await core.ExecuteScriptAsync(@"(()=>{
                                const logo=document.querySelector('[data-fr-open] .sidebar-logo');
                                if(!logo||document.fullscreenElement)return false;
                                const box=logo.getBoundingClientRect();
                                return logo.contains(document.elementFromPoint(box.left+24,box.top+24));
                            })()")=="true","visible Headland drawer "+name);
                            using(var capture=File.Create(Path.Combine(reportDir,"Headland-"+index+".png")))
                                await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,capture);
                            await core.ExecuteScriptAsync("document.querySelector('.fr-backdrop').click()");
                            await ThemeActions(form);
                            Check(await core.ExecuteScriptAsync(@"(()=>{
                              const b=document.querySelector('.fr-studio-open'),r=b.getBoundingClientRect();
                              b.click();
                              const d=document.querySelector('.fs-studio'),p=d.getBoundingClientRect();
                              const ok=d.open&&r.width>0&&r.left>=0&&r.right<=innerWidth&&p.width>300&&p.right<=innerWidth&&p.bottom<=innerHeight+1&&
                                d.querySelectorAll('nav button').length===10&&getComputedStyle(d).getPropertyValue('--fr-bg').trim()==='"+themes[index].Base+@"';
                              d.querySelector('.fs-close').click();return ok&&!d.open;
                            })()")=="true","Studio theme and bounds "+name);
                        }
                        var health=await form.ReadHealth();
                        Check(health!=null && health.Any(h=>h.name=="homeRows"&&h.found==true) && !health.Any(h=>h.found==false&&!h.optional),
                            "integration health on Home"+(health==null?" unavailable":string.Concat(health.Where(h=>h.found==false&&!h.optional).Select(h=>" missing "+h.name))));
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const box=document.createElement('div');
                          box.innerHTML='<button aria-label=""N\u00e4chste Folge""></button><button aria-label=""Untertitel, Aus""></button><button aria-label=""Untertitel-Werkzeuge""></button>';
                          document.body.append(box);
                          const next=frHooks.find('nextEpisode',box),subs=frHooks.all('subtitles',box);
                          box.remove();
                          return next===box.children[0]&&subs.length===1&&subs[0]===box.children[1];
                        })()")=="true","hooks match Silo's translated player labels");
                        Check(Redact("GET https://media.test/a.mkv?sig=abcdef123456 ok")=="GET https://media.test/a.mkv?… ok" &&
                            Redact("Authorization: Bearer abcdefghijklmnop")=="Authorization: Bearer …","diagnostic log redaction");
                        var controlsResult=await core.ExecuteScriptAsync(Resource("EndToEnd",false));
                        Check(controlsResult=="true","home control sweep: "+controlsResult);
                        await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                            new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {expression="document.querySelector('.fr-downloads').click()",userGesture=true}));
                        await Until(()=>form.downloadPanel!=null && form.transferStatus.Text.Contains("profile"),"Downloads from home without a selected profile");
                        form.shelfBack.PerformClick();
                        await StableShell(form);
                        await core.ExecuteScriptAsync(Resource("StudioTests",false));
                        for(int i=0;i<120&&await core.ExecuteScriptAsync("!!window.studioResult")!="true";i++)await Task.Delay(75);
                        var studioResult=await core.ExecuteScriptAsync("window.studioResult");
                        Check(studioResult=="true","Studio UI and playback scenarios "+studioResult);
                        await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                            new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {expression="frStudio.open('Cinema Automation');document.querySelector('.fs-body button').click()",userGesture=true}));
                        await Until(()=>form.OwnedForms.Any(x=>x.Text.Contains("Automation")),"open cinema routine from Studio");
                        var routine=form.OwnedForms.Single(x=>x.Text.Contains("Automation"));
                        routine.Controls.OfType<CheckBox>().Single().Checked=true;
                        routine.Controls.OfType<ComboBox>().Single().SelectedIndex=1;
                        Buttons(routine).Single().PerformClick();
                        Check(form.Routine()[0]=="True"&&form.Routine()[1].StartsWith("Night"),"save cinema settings");
                        File.Delete(form.RoutineFile);
                        await core.ExecuteScriptAsync("document.querySelector('.fs-studio').close()");
                        Check(await core.ExecuteScriptAsync("!window.frOmega&&!document.querySelector('.fo-menu')")=="true","no Hub on ordinary Silo servers");
                        // Install the Omega-only resource explicitly on the isolated loopback fixture.
                        await core.ExecuteScriptAsync(Resource("Omega",false));
                        foreach(int index in new[]{1,2,3,0}){
                            form.SelectTheme(index);
                            var expectedTheme=themes[index].Name;
                            for(int i=0;i<80&&await core.ExecuteScriptAsync("document.documentElement.dataset.frTheme")!=form.json.Serialize(expectedTheme);i++)await Task.Delay(50);
                            await core.ExecuteScriptAsync("window.radarResult=null;"+Resource("OmegaTests",false));
                            for(int i=0;i<160&&await core.ExecuteScriptAsync("!!window.radarResult")!="true";i++)await Task.Delay(60);
                            var radarOutcome=await core.ExecuteScriptAsync("window.radarResult");
                            Check(radarOutcome==form.json.Serialize(expectedTheme),"Omega Hub, Radar and profile isolation "+expectedTheme+" "+radarOutcome);
                            using(var capture=File.Create(Path.Combine(reportDir,"Radar-"+index+".png")))
                                await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,capture);
                            await core.ExecuteScriptAsync("document.querySelector('.fo-hub [data-page=Hub]').click()");
                            await Task.Delay(100);
                            using(var capture=File.Create(Path.Combine(reportDir,"Hub-"+index+".png")))
                                await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,capture);
                            await core.ExecuteScriptAsync("document.querySelector('.fo-hub [data-page=Streams]').click()");
                            for(int i=0;i<75&&await core.ExecuteScriptAsync("!!document.querySelector('.fo-monitor progress')")!="true";i++)await Task.Delay(50);
                            Check(await core.ExecuteScriptAsync("document.querySelector('.fo-monitor progress')?.max===3&&document.querySelector('.fo-monitor progress').value===2")=="true","Stream Monitor saved limit and live refresh "+expectedTheme);
                            using(var capture=File.Create(Path.Combine(reportDir,"Streams-"+index+".png")))
                                await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,capture);
                            await core.ExecuteScriptAsync("document.querySelector('.fo-hub').close()");
                        }
                        await core.ExecuteScriptAsync("fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':'one','X-Silo-Device-Id':'fixture',Authorization:'fixture'}})");
                        await SpotlightButtons(form);
                        if(form.ThemeLink("https://invalid.example/#furrow-theme-Panorama") || form.ThemeLink(url+"#furrow-theme-Unknown"))
                            throw new Exception("invalid theme origin or name");
                        await core.ExecuteScriptAsync("document.querySelector('.fr-editor').close()");
                        await core.ExecuteScriptAsync(@"{const row=document.querySelector('section.section-row');
                          for(let i=1;i<=2;i++){
                            const id='episode:'+i,card=document.createElement('article');
                            card.innerHTML='<a href=/item/'+id+'><img src=/poster>Secret</a>';
                            row.append(card);
                            furrowCatalogue.set(id,{title:'Secret',series_title:'Adventure',type:'episode',runtime:20,series_id:'series:sample',
                              season_number:1,episode_number:i,position_seconds:i===1?600:0,user_state:{played:false}});
                          }
                          window.dispatchEvent(new Event('furrow-items'));}");
                        await Task.Delay(400);
                        var planner=await core.ExecuteScriptAsync(@"(()=>{
                          try{
                          const nav=document.querySelector('.fr-nav'),dialog=document.querySelector('.fr-editor');
                          nav.lastChild.click();dialog.querySelector('label input').click();
                          const masked=document.querySelectorAll('article[data-fr-masked]').length===2;
                          dialog.close();nav.querySelector('.fr-plan-open').click();dialog.querySelector('.fr-plan-finish').click();
                          const combo=[...dialog.querySelectorAll('.fr-programme')].some(b=>b.textContent.includes('E1–2')&&b.textContent.includes('30 min'));
                          const hidden=!dialog.textContent.includes('Secret');
                          dialog.close();nav.querySelector('.fr-plan-open').click();dialog.querySelector('.fr-plan-channels').click();
                          const guide=dialog.querySelectorAll('progress').length>=2&&dialog.textContent.includes('Comedy')&&!dialog.textContent.includes('Secret');
                          dialog.close();nav.lastChild.click();dialog.querySelector('label input').click();dialog.close();
                          const cleared=!document.querySelector('[data-fr-masked]');
                          return masked&&combo&&hidden&&guide&&cleared?true:JSON.stringify({masked,combo,hidden,guide,cleared});
                          }catch(e){const n=document.querySelector('.fr-nav');return e.message+' nav='+[...n.querySelectorAll('button')].map(b=>b.className+':'+b.textContent.trim()).join('|')+' editor='+document.querySelector('.fr-editor').innerText.slice(0,200)}
                        })()");
                        if(planner!="true")throw new Exception("planner, guide and shield "+planner);
                        Check(CatalogResponse("/api/v2/catalog/items/series:x/episodes")=="list" && CatalogResponse("/api/v2/catalog/series/x/seasons/1/episodes")=="list" &&
                            CatalogResponse("/api/v2/catalog/items/ep1")=="item" && CatalogResponse("/api/v2/home/sections/a/items")=="home" &&
                            CatalogResponse("/api/v2/catalog/items/x/versions")==null,"catalogue responses Spoiler Shield reads");
                        await core.ExecuteScriptAsync(@"(()=>{
                          const nav=document.querySelector('.fr-nav'),dialog=document.querySelector('.fr-editor');
                          nav.lastChild.click();dialog.querySelector('label input').click();dialog.close();
                          history.pushState({},null,'/item/series:shield');
                          const list=document.createElement('ul');list.id='shield-row';
                          for(const id of ['s1e3','s2e1','s2e2','s2e3','s2e4']){
                            const li=document.createElement('li');li.dataset.episode=id.slice(-1);li.className='embla__slide';
                            li.innerHTML='<div class=media-card-longpress><a href=""/item/show-'+id+'?library=1""><img src=/poster></a><a href=/item/show-'+id+'>Secret</a></div>';
                            list.append(li);
                          }
                          document.querySelector('main').append(list);
                          fetch('/api/v2/catalog/items/series:shield/episodes');
                        })()");
                        for(int i=0;i<80&&await core.ExecuteScriptAsync("furrowCatalogue.has('show-s2e4')&&!!document.querySelector('#shield-row [data-fr-masked]')")!="true";i++)await Task.Delay(50);
                        var shielded=await core.ExecuteScriptAsync("[...document.querySelectorAll('#shield-row li')].map(li=>li.querySelector('[data-fr-masked]')?1:0).join('')");
                        Check(shielded=="\"00011\"","Spoiler Shield on Silo title-page episodes, season aware: "+shielded);
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          document.getElementById('shield-row').remove();
                          history.pushState({},null,'/');window.dispatchEvent(new Event('popstate'));
                          return true;
                        })()")=="true","leave shield title page");
                        await WaitFor(core,"document.querySelector('.fr-nav')");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const nav=document.querySelector('.fr-nav'),dialog=document.querySelector('.fr-editor');
                          if(!nav)return false;
                          nav.lastChild.click();dialog.querySelector('label input').click();dialog.close();
                          return !document.querySelector('[data-fr-masked]');
                        })()")=="true","Spoiler Shield off again");
                        for(int i=0;i<60&&(spoilerImages||!spoilerPuts.EndsWith("images=false;"));i++)await Task.Delay(50);
                        Check(spoilerPuts.Contains("images=true;") && spoilerPuts.EndsWith("images=false;") && !spoilerPuts.Contains("overviews") && !spoilerPuts.Contains("!scope") && !spoilerImages,
                            "Spoiler Shield switches Silo's own setting on and restores only what it changed: "+spoilerPuts);
                        if(await core.ExecuteScriptAsync(@"(()=>{
                          const v=document.createElement('video');
                          Object.defineProperty(v,'currentTime',{value:22,writable:true});
                          document.body.prepend(v);
                          const sub=v.addTextTrack('subtitles','English','en');sub.mode='disabled';
                          frControl('replay');
                          const ok=v.currentTime===7&&sub.mode==='showing';
                          v.currentTime=22;v.dispatchEvent(new Event('timeupdate'));v.remove();
                          return ok&&sub.mode==='disabled';
                        })()")!="true")throw new Exception("temporary subtitles");
                        Console.WriteLine("PASS episode planner with partial progress, spoiler masking, channel guide and dialogue replay");
                        if(BufferTarget(8000000,false)!=30 || BufferTarget(50000000,false)!=75 || BufferTarget(10000,true)!=120)throw new Exception("buffer policy");
                        var originalServer=form.server;
                        form.server=new Uri("https://silo.ompremium.cc");
                        bool routesShown=false;
                        form.BeginInvoke(new Action(()=>{
                            var routes=form.OwnedForms.Single(x=>x.Text.Contains("Omega routes"));
                            routesShown=Buttons(routes).Count()==3 && Buttons(routes).Count(b=>b.Enabled)==2;
                            routes.Close();
                        }));
                        try{Menu(form,"Omega routes and recovery");}
                        finally{form.server=originalServer;}
                        Check(routesShown,"Omega recovery menu and active route disabled");
                        form.SaveVerdict(new Uri("https://silo.ompremium.cc"),"155 / 649 / 479 Mbps");
                        if(!File.ReadAllText(form.routesFile).Contains("155 / 649 / 479"))throw new Exception("route memory");
                        await core.ExecuteScriptAsync("history.pushState({},null,'/item/movie:sample');window.onpopstate=()=>fetch('/api/v2/playback/start',{method:'POST'}).then(()=>fetch('/api/v2/stream/sample?test=signed')).then(r=>r.arrayBuffer())");
                        await Until(() => form.CurrentItem() == "movie:sample", "item for playback");
                        Menu(form,"Play current");
                        await Until(() => form.mpv != IntPtr.Zero && form.position > 0 && form.Number("width") > 0, "in-window mpv video over loopback");
                        if(form.delivery!="original_http")throw new Exception("201 playback response not accepted");
                        await PlayerControls(form);
                        Check(form.Shortcut(Keys.B),"bookmark shortcut");
                        await Until(()=>form.studioStatus!=null&&form.studioStatus.Text.Contains("Saved"),"mpv bookmark");
                        Check(form.Shortcut(Keys.F9),"director shortcut");
                        await Until(()=>form.studioStatus.Text.Contains("Test film"),"mpv credits");
                        form.studioUntil=DateTime.MinValue;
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
                        // The clock contract test released its adapter. Bind a new one for HUD actions.
                        await core.ExecuteScriptAsync(Resource("Clock",false));
                        await core.ExecuteScriptAsync(@"{
                            const button=document.createElement('button');
                            button.ariaLabel='Next episode';window.episodeClicks=0;
                            button.onclick=()=>window.episodeClicks++;
                            document.body.append(button);
                        }");
                        form.introEnd=0;
                        foreach(var control in new[]{"Next episode","Up next","More"}){
                            form.hasNext=true;
                            if(control=="More")form.hud.Press("More");
                            form.hud.Press(control=="More"?"Next episode":control);
                            for(int step=0;step<50 && await core.ExecuteScriptAsync("episodeClicks")=="0";step++)await Task.Delay(50);
                            var observed=await core.ExecuteScriptAsync("window.episodeClicks");
                            Check(observed=="1","next episode via "+control+" clicks="+observed);
                            await core.ExecuteScriptAsync("episodeClicks=0");
                        }
                        await core.ExecuteScriptAsync("document.querySelector('button[aria-label=\"Next episode\"]').remove()");
                        form.Command("set","pause","no");
                        Menu(form,"Playback status");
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
                        form.hud.Press("More");form.hud.Press("Switch to web");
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
                        for(int waited=0;waited<4000&&core.IsMuted;waited+=50)await Task.Delay(50);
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
                        Menu(form,"Downloads");
                        await Until(()=>form.ownerKey!="" && !form.working,"single sign-in downloads");
                        form.ClientSize=new System.Drawing.Size(1240,720);
                        foreach(int i in new[]{1,2,3,0}){
                            form.SelectTheme(i);
                            Check(form.downloadPanel.BackColor==RGB(themes[i].Base) && form.shelfBack.BackColor==RGB(themes[i].Raised),"downloads palette "+themes[i].Name);
                            CapturePanel(form.downloadPanel,"downloads-"+i);
                        }
                        if((await form.Request("season",new {item="episode:1"})).episodes.Length!=4)throw new Exception("season list");
                        form.shelfSettings.PerformClick();
                        if(!form.showSmart || form.library.Controls.Count<2)throw new Exception("smart shelf");
                        var originalLimit=form.ReadSmart().limit;
                        for(int step=0;step<6;step++){
                            Shelf(form,"Smart limit");
                            Check((form.ReadSmart().limit==originalLimit)==(step==5),"quota cycle "+step);
                        }
                        form.shelfSettings.PerformClick();
                        if(form.showSmart || form.library.Controls.Count==0)throw new Exception("empty shelf");
                        Shelf(form,"Return to library");
                        Check(form.downloadPanel==null,"empty shelf returns to library");
                        form.Shortcut(Keys.Control|Keys.D);
                        await Until(()=>form.downloadPanel!=null && form.library.Controls.Count>0 && !form.working,"open shelf with Ctrl+D");
                        await EpisodeButtons(form);
                        var smart=form.ReadSmart();
                        smart.limit=5;
                        smart.shows.Add(new Follow{item="episode:1",series="series:sample",title="Demo series"});
                        form.WriteSmart(smart);
                        if(form.ReadSmart().shows.Single().series!="series:sample" || form.SmartFree(null)!=5368709120L)throw new Exception("smart settings");
                        var plan=await form.Request("smart",new {item="episode:1"});
                        if(!plan.episodes.SequenceEqual(new[]{"episode:1","episode:2","episode:3"}))throw new Exception("first three episodes");
                        smartFixture=true;
                        await form.RefreshDownloads();
                        var initial=form.Records().ToArray();
                        if(initial.Length!=3 || initial.Any(x=>!x.ready || x.smart!="series:sample"))throw new Exception("smart transfers");
                        var watchedFile=form.MediaFile(initial.Single(x=>x.item=="episode:1"));
                        watchedFirst=true;
                        plan=await form.Request("smart",new {item="episode:1"});
                        if(plan.watched.Single()!="episode:1" || !plan.episodes.SequenceEqual(new[]{"episode:2","episode:3","episode:4"}))throw new Exception("episode rotation");
                        await form.RefreshDownloads();
                        if(File.Exists(watchedFile) || !form.Records().Select(x=>x.item).OrderBy(x=>x).SequenceEqual(plan.episodes))
                            throw new Exception("watched episode replacement");
                        foreach(var record in form.Records().ToArray())await form.DeleteDownload(record);
                        smartFixture=false;
                        form.transfer=null;
                        smart.shows.Clear();form.WriteSmart(smart);
                        Console.WriteLine("PASS Smart Downloads quota, profile settings and watched episode rotation");
                        form.RenderLibrary();Shelf(form,"Download current title");
                        await Until(()=>!form.working && form.Records().Any(x=>x.ready),"download button completed");
                        form.transfer=null;
                        if((await form.Request("list",new {})).rows.Single().size!=2184949198L)throw new Exception("large download size");
                        var saved=form.Records().Single();
                        if(!registered || !completed || !saved.ready || !File.Exists(form.MediaFile(saved)))throw new Exception("offline file");
                        var path=form.MediaFile(saved);
                        var original=File.ReadAllBytes(path);
                        File.Move(path,path+".part");
                        File.WriteAllBytes(path+".part",original.Take(16).ToArray());
                        saved.ready=false;saved.validator="\"fixture\"";
                        form.SaveRecord(saved);form.RenderLibrary();Shelf(form,"Resume download");
                        await Until(()=>!form.working && form.Records().Single().ready,"resume partial download button");
                        form.transfer=null;
                        if(!File.ReadAllBytes(path).SequenceEqual(original))throw new Exception("resumed file mismatch");
                        form.RenderLibrary();Shelf(form,"Play");
                        await Until(()=>form.mpv!=IntPtr.Zero && form.Number("width")>0 && form.position>0,"download playback in same window");
                        if(!form.TaskbarMessage(Message.Create(form.Handle,0x111,new IntPtr((0x1800<<16)|3201),IntPtr.Zero)))throw new Exception("thumbnail command");
                        await Until(()=>form.Number("pause")==1,"taskbar pause command");
                        form.introStart=0;form.introEnd=5;
                        form.hud.Press("Skip intro");
                        await Until(()=>Math.Abs(form.Number("time-pos")-5)<1,"skip intro marker");
                        form.introEnd=0;
                        form.hud.Press("30 seconds");
                        await Until(()=>form.Number("time-pos")>=34,"skip ahead");
                        form.hud.Press("-10 seconds");
                        await Until(()=>Math.Abs(form.Number("time-pos")-25)<3,"skip back");
                        form.hud.SeekTo(50);
                        await Until(()=>Math.Abs(form.Number("time-pos")-30)<2,"seek bar midpoint");
                        form.hud.SeekTo(0);
                        await Until(()=>form.Number("time-pos")<2,"return to start");
                        form.hud.Press("Play");
                        await Until(()=>form.Number("time-pos")>0,"advance for replay");
                        form.hud.Press("Pause");
                        var caption=Path.Combine(form.home,"dialogue.srt");
                        File.WriteAllText(caption,"1\r\n00:00:00,000 --> 00:00:30,000\r\nDialogue\r\n");
                        form.Command("sub-add",caption,"select");
                        await Until(()=>form.Property("sid")=="1","local subtitle fixture");
                        form.hud.Press("Subtitles");form.hud.Press("Off");
                        await Until(()=>form.Property("sid")=="no","subtitles off");
                        form.hud.Press("More");form.hud.Press("What did they say");
                        await Until(()=>form.Property("sid")=="1" && form.replayEnd>0,"mpv temporary subtitles");
                        form.Command("set","pause","no");
                        await Until(()=>form.replayEnd<0 && form.Property("sid")=="no","mpv subtitle restoration");
                        form.hud.Press("Back");
                        await Until(()=>form.mpv==IntPtr.Zero && !form.working && synced,"offline progress sync");
                        var progress=form.Records().Single();
                        progress.duration=60;progress.seconds=12;form.SaveRecord(progress);form.RenderLibrary();
                        File.WriteAllLines(form.RoutineFile,new[]{"True","Night",""});
                        Shelf(form,"Resume");
                        await Until(()=>form.mpv!=IntPtr.Zero && form.Number("time-pos")>=11,"resume at saved position");
                        Check(form.FormBorderStyle==FormBorderStyle.None&&form.Number("volume")==40,"cinema fullscreen and night audio");
                        form.hud.Press("Back");
                        await Until(()=>form.mpv==IntPtr.Zero && !form.working,"close resumed playback");
                        Check(form.FormBorderStyle!=FormBorderStyle.None,"restore window after cinema");
                        File.Delete(form.RoutineFile);
                        form.shelfBack.PerformClick();
                        Check(form.downloadPanel==null,"shelf Back");
                        if(Directory.Exists(Path.Combine(Application.StartupPath,"Native")))throw new Exception("Unexpected companion");
                        Console.WriteLine("PASS standalone Windows image");
                        await core.ExecuteScriptAsync(@"history.pushState({},null,'/');
                          document.body.innerHTML='<main><section class=section-row><h2>Films</h2></section></main>';
                          for(const n of [1,2]){
                            const id='movie:'+n;
                            furrowCatalogue.set(id,{type:'movie',title:'Film '+n,runtime:20,genres:['Drama'],user_state:{played:false}});
                            document.querySelector('section').insertAdjacentHTML('beforeend','<a href=/item/'+id+'><img src=/poster></a>');
                          }
                          window.dispatchEvent(new Event('furrow-items'));");
                        await Task.Delay(500);
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const title=()=>document.querySelector('.fr-title').textContent;
                          const before=title();
                          document.querySelector('.fr-step button:last-child').click();
                          const after=title();
                          document.querySelector('.fr-step button:first-child').click();
                          return after!==before && title()===before;
                        })()")=="true","spotlight previous and next");
                        await core.ExecuteScriptAsync("document.querySelector('.fr-plan-open').click();document.querySelector('.fr-plan-channels').click();document.querySelector('.fr-programme').click()");
                        await Until(()=>form.watchPage!=null && form.watchPage.Contains("/watch/movie:"),"join live programme");
                        await Task.Delay(550);
                        if(await core.ExecuteScriptAsync(@"(()=>{
                            const v=document.createElement('video');
                            Object.defineProperties(v,{duration:{value:1200},currentTime:{value:-1,writable:true}});
                            document.body.prepend(v);v.dispatchEvent(new Event('loadedmetadata'));
                            return v.currentTime>=0 && v.currentTime<1200;
                          })()")!="true")throw new Exception("join offset");
                        var previous=form.watchPage;
                        await core.ExecuteScriptAsync("document.querySelector('video').dispatchEvent(new Event('ended'))");
                        await Until(()=>form.watchPage!=null && form.watchPage!=previous,"channel auto advance");
                        await Task.Delay(550);
                        if(await core.ExecuteScriptAsync("frSurf(1)")!="true")throw new Exception("channel change");
                        await WaitFor(core,"JSON.parse(sessionStorage.getItem('furrow.tuned.v1')).index===1");
                        if(await core.ExecuteScriptAsync("JSON.parse(sessionStorage.getItem('furrow.tuned.v1')).index")!="1")throw new Exception("channel selection");
                        Console.WriteLine("PASS channel offset and surfing");
                        await StudioPlayback(form);
                        listener.Stop();
                        try { await serving; } catch (Exception) { if (listener.Server.IsBound) throw; }
                        Menu(form,"Change server");
                        form.connect.PerformClick();
                        await Until(() => form.setup.Visible && form.status.Text.Contains("failed"), "offline recovery");
                        form.downloads.PerformClick();
                        await Until(()=>form.ownerKey=="" && !form.working && form.downloadPanel!=null,"offline library");
                        if(!form.Records().Single().ready)throw new Exception("offline shelf lost");
                        form.testAnswers.Enqueue(false);
                        Shelf(form,"Remove");
                        Check(form.Records().Single().ready && form.testAnswers.Count==0,"cancel offline removal");
                        form.testAnswers.Enqueue(true);Shelf(form,"Remove");
                        await Until(()=>!form.working && !form.Records().Any(),"remove offline copy");
                        Shelf(form,"Return to setup");
                        Check(form.downloadPanel==null && form.setup.Visible,"return to setup");
                        Check(!browserFailed,"WebView2 process health");
                        Console.WriteLine("PASS end-to-end complete");
                        result = 0;
                    }
                    catch (Exception e) { Console.Error.WriteLine(e + " " + form.status.Text+" "+(form.transferStatus==null?"":form.transferStatus.Text)); }
                    finally {
                        // Keep WebView2 minidumps from this run with the test log.
                        foreach (var dump in CrashReports(form.home).Where(f => f.LastWriteTimeUtc > started))
                            try { dump.CopyTo(Path.Combine(reportDir, dump.Name), true); Console.Error.WriteLine("Kept crash report " + dump.Name); } catch (IOException) { }
                        form.Close();
                    }
                };
                Application.Run(form);
                return result;
            }
        }
    }
}

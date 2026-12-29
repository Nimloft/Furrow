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
            static int brightness=172;
            static int version = 1;
            static string fileStarts="";
            static bool registered,completed,synced,watchedFirst,smartFixture;
            // Two addresses of one server. The second is faster.
            static string routeProfile,quickProfile,routeStarts="";
            static bool quickBroken;
            // Playback requests in order: address, quality, position and estimate. A replan starts with !.
            static bool chainFixture;
            static int probes;
            // How address B answers a speed test: null, redirect, manual, limit or hang.
            static string probeMode,probeMedia,mediaHeaders="";
            static readonly System.Collections.Generic.List<string> chainLog=new System.Collections.Generic.List<string>();
            // Stand in for Silo's player on a slow connection. Its clock starts 100 seconds into the title.
            const string ChainPlayer="window.siloPost=(path,b)=>fetch('/api/v2/playback/'+path,{method:'POST',body:JSON.stringify({protocol_version:3,playback_attempt_id:'attempt',...b})});"+
                "window.siloStart=(q='auto')=>siloPost('start',{file_id:'42',quality_preference:q,bandwidth_estimate_kbps:90000});"+
                "window.siloLower=at=>{siloPost('s/replan',{operation:'quality_change',quality_preference:'auto',bandwidth_estimate_kbps:4200,bandwidth_estimate_source:'observed_rebuffer',position_seconds:at}).catch(()=>{});return true};"+
                "window.siloVideo=()=>{const v=document.createElement('video');for(const [k,x] of Object.entries({currentTime:1100,paused:false,readyState:2,seeking:false,ended:false,error:null}))Object.defineProperty(v,k,{get:()=>x,set(){}});v.pause=()=>{};document.body.append(v)};";
            static async Task Serve(TcpListener listener,bool quick=false,string name=null)
            {
                name=name??(quick?"B":"A");
                while (true)
                using (var client = await listener.AcceptTcpClientAsync())
                try {
                    var stream=client.GetStream();
                    stream.ReadTimeout=5000;
                    // HTTP Content-Length counts bytes. Read one character per
                    // byte so a buffered body can be drained before closing.
                    var reader = new StreamReader(stream,Encoding.GetEncoding(28591),false);
                    var request = await Task.Run(()=>reader.ReadLine());
                    if (request == null) continue;
                    string line;
                    int contentLength=0;
                    long rangeStart=-1;
                    var identity=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    bool media=request.Contains("/stream/bandwidth-probe/") && request.StartsWith("GET ");
                    if(media)mediaHeaders="";
                    while (!string.IsNullOrEmpty(line=await reader.ReadLineAsync()))
                        if(media)mediaHeaders+=line+"\n";
                        else if(line.StartsWith("Range: bytes=",StringComparison.OrdinalIgnoreCase))rangeStart=long.Parse(line.Substring(13).TrimEnd('-'));
                        else if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))contentLength=int.Parse(line.Split(':')[1]);
                        else if(line.StartsWith("X-Silo-",StringComparison.OrdinalIgnoreCase))identity.Add(line);
                    if(contentLength<0 || contentLength>1024*1024)throw new InvalidDataException("Unexpected fixture request length");
                    var body=new char[contentLength];
                    if(contentLength>0 && await reader.ReadBlockAsync(body,0,contentLength)!=contentLength)continue;
                    if(request.Contains("/identity-test ")){
                        bool valid=identity.Contains("X-Silo-Device-Name: Furrow") && identity.Contains("X-Silo-Client: Furrow") && identity.Contains("X-Silo-Device-Platform: windows")
                            && identity.Contains("X-Silo-Client-Version: "+BuildVersion.ToString(3)) && identity.Contains("X-Silo-Device-Id: fixture");
                        var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n"+(valid?"furrow":identity.Count==0?"none":"invalid"));
                        await stream.WriteAsync(reply,0,reply.Length);continue;
                    }
                    if(routeProfile!=null && (request.Contains("/system/identity ") || request.Contains("/playback/capabilities "))){
                        var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n"+(request.Contains("/system/identity ")?"{\"server_id\":\"one\"}":
                            "{\"features\":[\"connection_speed_v1\"],\"bandwidth_probe_url\":\"/api/v2/playback/bandwidth-probe?media_path=true\",\"bandwidth_probe_target_kbps\":900000"+(name=="B" && probeMode=="manual"?",\"bandwidth_probe_automatic\":false":"")+"}"));
                        await stream.WriteAsync(reply,0,reply.Length);continue;
                    }
                    // A media host of its own, as Silo's proxy answers it.
                    if(request.Contains("/stream/bandwidth-probe/")){
                        var reply=Encoding.ASCII.GetBytes("HTTP/1.1 "+(media?"200 OK\r\nContent-Type: application/octet-stream":"204 No Content\r\nAccess-Control-Allow-Methods: GET, HEAD, OPTIONS\r\nAccess-Control-Allow-Headers: "+
                            "Accept, Authorization, Content-Type, Range, X-Profile-Id, X-Silo-Device-Name, X-Silo-Device-Platform, X-Silo-Device-Id, X-Silo-Client, X-Silo-Client-Version")+"\r\nAccess-Control-Allow-Origin: *\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(reply,0,reply.Length);
                        for(int i=0;media && i<20;i++){await stream.WriteAsync(new byte[32768],0,32768);await Task.Delay(5);}
                        continue;
                    }
                    if(request.Contains("/playback/bandwidth-probe?media_path=true&size=20000000 ")){
                        probes++;
                        if(name=="B" && (probeMode=="redirect" || probeMode=="limit")){
                            var answer=Encoding.ASCII.GetBytes("HTTP/1.1 "+(probeMode=="limit"?"429 Too Many Requests\r\nRetry-After: 40":"307 Temporary Redirect\r\nLocation: "+probeMedia+"stream/bandwidth-probe/token?size=20000000")+"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                            await stream.WriteAsync(answer,0,answer.Length);continue;
                        }
                        if(name=="B" && probeMode=="hang"){await Task.Delay(13000);continue;}
                        var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(reply,0,reply.Length);
                        for(int i=0;i<20;i++){await stream.WriteAsync(new byte[32768],0,32768);await Task.Delay(quick?5:90);}
                        continue;
                    }
                    if(routeProfile!=null && request.StartsWith("POST /api/v2/playback/start "))routeStarts+=name;
                    if(chainFixture && request.StartsWith("POST /api/v2/playback/")){
                        var asked=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(new string(body));
                        Func<string,string> field=key=>asked.ContainsKey(key)?Convert.ToString(asked[key],System.Globalization.CultureInfo.InvariantCulture):"-";
                        var wanted=field("quality_preference");bool tall=wanted=="auto";
                        chainLog.Add((request.Contains("/replan ")?"!":"")+name+" "+wanted+" "+field("start_position")+" "+field("bandwidth_estimate_kbps"));
                        var plan=new {playback_plan=new {source=new {width=3840,height=2160,bitrate_kbps=60000},timeline=new {timeline_offset_seconds=100},
                            effective_recipe=new {width=tall?3840:1920,height=tall?2160:1080,bitrate_kbps=tall?60000:wanted=="1080p-low"?3000:wanted=="1080p-medium"?6000:9000},
                            available_qualities=new[]{new {label="2160p-low",display_name="4K Low",bitrate_kbps=10000},new {label="1080p-high",display_name="1080p High",bitrate_kbps=10000},
                                new {label="1080p-medium",display_name="1080p Medium",bitrate_kbps=6000},new {label="1080p-low",display_name="1080p Low",bitrate_kbps=3000},new {label="720p-high",display_name="720p High",bitrate_kbps=4000}}}};
                        var reply=Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n"+new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(plan));
                        await stream.WriteAsync(reply,0,reply.Length);continue;
                    }
                    if(quick && quickBroken && request.StartsWith("GET /watch/")){
                        var reply=Encoding.ASCII.GetBytes("HTTP/1.1 503 Service Unavailable\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(reply,0,reply.Length);continue;
                    }
                    if(request.StartsWith("GET /api/v2/artwork/wide?")){
                        var response=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: image/svg+xml\r\nConnection: close\r\n\r\n<svg xmlns='http://www.w3.org/2000/svg' width='3840' height='2160'><rect width='3840' height='2160' fill='#23506c'/></svg>");
                        await stream.WriteAsync(response,0,response.Length);continue;
                    }
                    if(request.StartsWith("GET /poster ") || request.StartsWith("GET /api/v2/artwork/") && !request.StartsWith("GET /api/v2/artwork/fallback ")){
                        var response=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: image/svg+xml\r\nConnection: close\r\n\r\n<svg xmlns='http://www.w3.org/2000/svg' width='30' height='40'><rect width='30' height='40' fill='#23506c'/><circle cx='16' cy='14' r='8' fill='#ffd189'/><path d='M0 26L12 16L30 32V40H0' fill='#142539'/></svg>");
                        await stream.WriteAsync(response,0,response.Length);continue;
                    }
                    if(request.Contains("/json/state ")){
                        if(request.StartsWith("POST")){
                            var state=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,int>>(new string(body).Replace("\"on\":true,",""));
                            brightness=state["bri"];
                        }
                        var response=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n{\"on\":true,\"bri\":"+brightness+"}");
                        await stream.WriteAsync(response,0,response.Length);continue;
                    }
                    if(request.Contains("/api/v2/catalog/items/movie-preview") || request.Contains("/api/v2/catalog/items/series-preview") || request.Contains("/api/v2/catalog?source=query") || request.Contains("/api/v2/downloads") || request.Contains("/api/v2/capabilities/downloads") || request.Contains("/api/v2/watch/") || request.Contains("/api/v2/catalog/series/") || request.Contains("/api/v2/sync/progress")){
                        var id=new {id="receipt",content_id="movie:sample",media_file_id=new string(body).Contains("\"media_file_id\":\"43\"")?"43":"42",file_size=2184949198L,device_id="fixture",status=completed?"completed":"ready",revision=1,quality="original"};
                        object dataBody=new {};
                        bool file=request.Contains("/file ") && request.Contains("/api/v2/downloads/");
                        if(file)fileStarts+=quick?identity.Contains("X-Silo-Device-Id: fixture")?"B":"?":"A";
                        bool subtitle=request.Contains("/api/v2/downloads/") && request.Contains("/subtitles/");
                        if(request.Contains("/manifest ")){
                            var place=request.Split(' ')[1].Replace("/manifest","/subtitles/");place=place.Substring(place.IndexOf("/api/v2/"));
                            dataBody=new {subtitles=new[]{new {language="en",format="srt",fetch_url=place+"1"},new {language="fr",format="pgs",fetch_url=place+"2"},
                                new {language="de",format="ass",fetch_url="https://example.com/api/v2/downloads/x/subtitles/3"}}};
                        }
                        else if(request.Contains("capabilities"))dataBody=new {enabled=true,download_allowed=true,season_download=true};
                        else if(request.Contains("-preview-large?backdrop_width="))dataBody=new {year=2012,overview="Large detail",backdrop_url="/api/v2/artwork/wide?token=fixture"};
                        else if(request.Contains("/catalog/items/movie-preview"))dataBody=new {year=2012,overview="Catalogue description",backdrop_url="/poster"};
                        else if(request.Contains("/catalog?source=query")){
                            bool more=!request.Contains("cursor=next");
                            dataBody=new {total=2,items=new[]{new {content_id=more?"movie:shelf-1":"movie:shelf-2",type="movie",title=more?"Library film":"Seen film",
                                year=1999,runtime=45,genres=new[]{"Documentary"},user_state=new {played=!more}}},page=new {has_more=more,next_cursor="next"}};
                        }
                        else if(request.Contains("/catalog/series/") && request.Contains("/episodes"))
                            dataBody=new {items=Enumerable.Range(1,6).Select(n=>new {content_id="episode:"+n,episode_number=n,season_number=1,
                                runtime=20,is_upcoming=n==6,files=Enumerable.Repeat(new {file_size=1024},n==5?0:1).ToArray(),user_data=new {played=watchedFirst&&n==1}}).ToArray()};
                        else if(request.Contains("/catalog/series/"))dataBody=new {items=new[]{new {season_number=1}}};
                        else if(request.Contains("/watch/episode")){
                            int number;int.TryParse(request.Split(' ')[1].Last().ToString(),out number);
                            dataBody=new {content_id="episode:"+number,series_id="series:sample",season_number=1,episode_number=number,
                               series_poster_url="/api/v2/artwork/show",series_title="Demo series",title="Title",cast=new[]{new{name="Test actor",character="Hero"}},intro=new{start_seconds=1,end_seconds=3},credits=new{start_seconds=55},versions=new[]{new {file_id=number}}};
                        }
                        else if(request.Contains("/watch/"))dataBody=new {poster_url="/api/v2/artwork/film",title="Test film",content_id="movie:sample",versions=new[]{new {file_id=42,resolution="2160p"},new {file_id=43,resolution="1080p"}}};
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
                        byte[] content=file?TestVideo():subtitle?Encoding.UTF8.GetBytes("1\r\n00:00:00,500 --> 00:00:50,000\r\n<b>Saved</b> line </script>\r\n"):
                            Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(dataBody));
                        var responseCode="200 OK";
                        if(request.StartsWith("DELETE ") && request.Contains("/downloads/gone "))responseCode="404 Not Found";
                        if(file && rangeStart>=content.Length){
                            responseCode="416 Range Not Satisfiable\r\nContent-Range: bytes */"+content.Length;
                            content=new byte[0];
                        }else if(file && rangeStart>=0){
                            responseCode="206 Partial Content\r\nContent-Range: bytes "+rangeStart+"-"+(content.Length-1)+"/"+content.Length;
                            content=content.Skip((int)rangeStart).ToArray();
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
                    var title = request.StartsWith("GET /silo/ ") ? "Silo " + version :
                        request.StartsWith("GET /silo/item/movie:sample ") ? "Saved film" : "Other";
                    var data = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n<title>" + title + "</title><script>requestAnimationFrame(()=>window.firstTheme=document.documentElement.dataset.frTheme||'missing')</script><body>Loading...<script>setTimeout(()=>{if(document.body.innerText.trim()==='Loading...')document.body.innerHTML='<main><h1>Ready</h1></main>'},450)</script></body>");
                    await stream.WriteAsync(data, 0, data.Length);
                    if(routeProfile!=null){
                        // Stand in for Silo: restore the saved sign-in, then start a watch route.
                        var signIn=Encoding.ASCII.GetBytes("<script>fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Token':'secret','X-Profile-Id':'"+(quick?quickProfile:routeProfile)+"','X-Silo-Device-Id':'fixture',Authorization:'fixture'}});"+
                            (chainFixture?ChainPlayer+"if(location.pathname.startsWith('/watch/'))setTimeout(()=>siloStart().then(siloVideo),300)</script>":
                            "if(location.pathname.startsWith('/watch/'))setTimeout(()=>fetch('/api/v2/playback/start',{method:'POST',body:'{\"file_id\":42}'}),300)</script>"));
                        await stream.WriteAsync(signIn,0,signIn.Length);
                    }
                }catch(IOException ex){
                    // Pausing cancels the browser request while the fixture may still be writing.
                    if(!(ex.InnerException is SocketException))throw;
                }
            }

            static string ReadLamp(TcpClient client){
                client.ReceiveTimeout=4000;
                var stream=client.GetStream();var text="";var buffer=new byte[4096];
                while(!text.EndsWith("}")){int n=stream.Read(buffer,0,buffer.Length);if(n<=0)break;text+=Encoding.ASCII.GetString(buffer,0,n);if(text.Contains("Expect: 100-continue"))stream.Write(Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n"),0,25);}
                var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{}");
                stream.Write(reply,0,reply.Length);return text;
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
                if(UpdateDue(started,started.AddHours(23)) || !UpdateDue(started,started.AddDays(1)) || !UpdateDue(DateTime.MinValue,started))return 1;
                Console.WriteLine("PASS release key, signature, installer integrity and version checks");
                Application.EnableVisualStyles();
                Application.ThreadException+=(source,error)=>{Console.Error.WriteLine(error.Exception);Application.Exit();};
                var form = new Furrow(Path.Combine(Application.StartupPath,"test-profile"));
                form.Opacity = 0;
                int result = 1;
                form.Shown += async delegate {
                    try
                    {
                        await Until(() => form.connect.Enabled && form.setup.Visible, "WebView2 startup");
                        Check(form.splash.PaintedFrames>=12 && !form.splash.Visible,"startup paints the logo animation before setup");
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
                        Check(Buttons(form.keyboard).All(b=>b is DesktopButton),"keyboard keys use pointer-aware focus");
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
                        await core.ExecuteScriptAsync(@"Promise.all([
                          fetch('/silo/api/v2/identity-test',{headers:{'X-Silo-Device-Name':'Edge on Windows','X-Silo-Device-Id':'fixture'}}),
                          fetch('/identity-test')
                        ].map(async r=>(await r).text())).then(values=>window.identityResult=values.join(','))");
                        await WaitFor(core,"window.identityResult");
                        Check(await core.ExecuteScriptAsync("identityResult==='furrow,none'")=="true","Silo API receives Furrow name and original device ID, ordinary requests unchanged");
                        await core.ExecuteScriptAsync(Resource("StreamingTests",false).Replace("/* STREAMING_SCRIPT */",Resource("Streaming",false)));
                        await WaitFor(core,"!!window.streamingTest");
                        var streamChecks=await core.ExecuteScriptAsync("window.streamingTest");
                        Check(streamChecks.StartsWith("[") && form.json.Deserialize<string[]>(streamChecks).Length==17,"4K streaming negotiation "+streamChecks);
                        await core.ExecuteScriptAsync("performance.clearResourceTimings();history.pushState({},null,'/silo/item/movie%3Aheat-1995?libraryId=3')");
                        await Until(() => form.CurrentItem() == "movie:heat-1995", "cached item without catalog request");
                        await core.ExecuteScriptAsync("history.pushState({},null,'/watch/episode%3Atest-2?restart=1')");
                        await Until(() => form.CurrentItem() == "episode:test-2", "episode watch route after in-page navigation");
                        Check(!core.IsMuted,"Silo Web owns the audio session");
                        await Until(()=>!form.splash.Visible,"splash dismissed after content");
                        var beforeMini=form.WindowState;
                        await Choose(form,"Mini player");
                        Check(form.mini && form.TopMost && !form.caption.Visible && form.web.Bounds==form.ClientRectangle &&
                            form.ClientSize.Width==480 && form.ClientSize.Height==270,"title-free always-on-top player");
                        Func<int,int> topHit=x=>SendMessage(form.Handle,0x84,IntPtr.Zero,
                            new IntPtr(((form.Top+2)<<16)|((form.Left+x)&65535))).ToInt32();
                        Check(topHit(form.Width/2)==2 && topHit(40)==12,"mini player moves from top centre and resizes near corner");
                        await Until(()=>form.miniBar.Visible,"mini player hover controls");
                        form.lastPointer=form.PointToClient(Cursor.Position);
                        form.hideBar=DateTime.MinValue;
                        if(!form.miniBar.Bounds.Contains(form.lastPointer))await Until(()=>!form.miniBar.Visible,"mini controls auto-hide");
                        form.Width=420;
                        var miniBounds=form.Bounds;
                        Check(form.Width==420 && form.Shortcut(Keys.Escape) && !form.TopMost && form.caption.Visible && form.WindowState==beforeMini,"resize mini player and restore window");
                        form.desktopPrefs=new DesktopPreferences();
                        form.ReadDesktopPreferences();
                        form.ToggleMini();
                        Check(form.Bounds==miniBounds,"restore saved mini player bounds from disk");
                        form.desktopPrefs.lockRatio=true;
                        var rect=new WindowEdges{left=20,top=20,right=720,bottom=320};
                        var param=System.Runtime.InteropServices.Marshal.AllocHGlobal(16);
                        try{
                            System.Runtime.InteropServices.Marshal.StructureToPtr(rect,param,false);
                            SendMessage(form.Handle,0x214,new IntPtr(2),param);
                            var resized=(WindowEdges)System.Runtime.InteropServices.Marshal.PtrToStructure(param,typeof(WindowEdges));
                            int cw=resized.right-resized.left-form.Width+form.ClientSize.Width;
                            int ch=resized.bottom-resized.top-form.Height+form.ClientSize.Height;
                            Check(Math.Abs(ch-cw*9.0/16)<1,"mini player locks client aspect ratio");
                        }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(param);}
                        form.desktopPrefs.lockRatio=false;
                        form.ExitMini();
                        await TestShortcuts(form);
                        await Choose(form,"Sleep timer","Stop playback","After 2 episodes");
                        await core.ExecuteScriptAsync("history.replaceState({},null,'/watch/episode:test-2?restart=2')");
                        Check(form.episodesLeft==2,"same episode does not advance timer");
                        await core.ExecuteScriptAsync("history.pushState({},null,'/watch/episode:test-3')");
                        await Until(()=>form.episodesLeft==1,"Next Up counts one episode");
                        await Choose(form,"Sleep timer","Cancel timer");
                        Check(!form.sleepTimer.Enabled && form.episodesLeft==0,"cancel episode timer");
                        using(var returning=new Furrow(Path.Combine(form.home,"saved-start")){Opacity=0}){
                            Directory.CreateDirectory(returning.home);
                            File.WriteAllText(returning.ServerFile,url);
                            returning.desktopPrefs.restorePage=true;
                            returning.desktopPrefs.page=url+"item/movie:sample?transient=1";
                            returning.Show();
                            await Until(()=>returning.web.CoreWebView2!=null && returning.web.CoreWebView2.DocumentTitle=="Saved film" && !returning.splash.Visible,"saved server launch");
                            Check(returning.CurrentItem()=="movie:sample" && new Uri(returning.web.CoreWebView2.Source).Query=="","launch restores the previous title without query data");
                            Check(returning.splash.PaintedFrames>=12 && !returning.setup.Visible,"saved server paints logo before content");
                            returning.alreadyRetried=true;
                            returning.RecoverBrowser();
                            var recoveryButton=returning.Controls[0].Controls.OfType<Button>().Single();
                            Check(!returning.restartRequested && recoveryButton.Text=="Restart Furrow","repeat browser failure offers recovery without looping");
                            recoveryButton.PerformClick();
                            Check(returning.restartRequested&&!returning.automaticRetry,"manual restart requested");
                        }
                        Check(await core.ExecuteScriptAsync("window.firstTheme==='Noir'")=="true","theme active on first animation frame");
                        foreach (var invalid in new[] { "title/movie/123", "item/", "item/a%2Fb", "watch/a/b", "?id=movie", "item/%252F", "admin/item/a" })
                            if (ItemFromRoute(form.server, url + invalid) != null) throw new Exception("invalid item: " + invalid);
                        if (ItemFromRoute(form.server, "https://other.example/item/movie") != null) throw new Exception("foreign origin");
                        await core.ExecuteScriptAsync("history.replaceState({},null,'/silo/')");
                        await Until(() => form.CurrentItem() == null, "home clears selected item");
                        await Settings(form);
                        await core.ExecuteScriptAsync(@"history.pushState({},'', '/silo/item/series:sample');
                            const studio=document.createElement('button');
                            studio.textContent='Paramount+';
                            studio.onclick=()=>history.pushState({},'', '/silo/search?network=Paramount%2B');
                            document.body.append(studio);studio.click();studio.remove()");
                        await Until(()=>core.Source.Contains("network=Paramount") && form.historyBack.Visible,"studio results show Back");
                        form.historyBack.PerformClick();
                        await Until(()=>core.Source.EndsWith("/item/series:sample"),"Back returns from studio to show");
                        form.Shortcut(Keys.Alt|Keys.Left);
                        await Until(()=>core.Source.EndsWith("/silo/"),"Alt+Left returns from show to library");
                        form.zoom = 125;
                        form.highlight = true;
                        form.ApplyOptions(true);
                        form.zoom = 100;
                        form.ReadOptions();
                        if (form.zoom != 125) throw new Exception("saved zoom");
                        version++;
                        form.Shortcut(Keys.Control | Keys.R);
                        await Until(() => core.DocumentTitle == "Silo 2", "server UI change without rebuild");
                        var fullButton=form.caption.Controls.OfType<Button>().Single(b=>b.AccessibleName=="Fullscreen (F11)");
                        fullButton.Focus();
                        fullButton.PerformClick();
                        Check(!form.caption.Visible && form.exitFullscreen.Visible && form.exitFullscreen.Text.Contains("F11"),"fullscreen explains how to exit");
                        if (form.FormBorderStyle != FormBorderStyle.None) throw new Exception("fullscreen");
                        form.Shortcut(Keys.F11);
                        Check(form.caption.Visible && form.web.Top>=form.caption.Bottom,"F11 restores caption above web content");
                        fullButton.Focus();
                        SendMessage(fullButton.Handle,0x201,new IntPtr(1),new IntPtr(0x000A000A));
                        SendMessage(fullButton.Handle,0x202,IntPtr.Zero,new IntPtr(0x000A000A));
                        if(!form.caption.Visible)form.Shortcut(Keys.F11);
                        using(var buttonImage=new System.Drawing.Bitmap(fullButton.Width,fullButton.Height)){
                            fullButton.DrawToBitmap(buttonImage,fullButton.ClientRectangle);
                            Check(buttonImage.GetPixel(10,0).GetBrightness()<0.5f,"fullscreen leaves no bright outline after mouse activation");
                        }
                        if (form.FormBorderStyle == FormBorderStyle.None) throw new Exception("restore");
                        form.WindowState=FormWindowState.Maximized;
                        form.Shortcut(Keys.F11);
                        form.exitFullscreen.PerformClick();
                        Check(form.WindowState==FormWindowState.Maximized && !form.exitFullscreen.Visible &&
                            Screen.FromControl(form).WorkingArea.Equals(form.RectangleToScreen(form.ClientRectangle)),"maximized fullscreen exit respects the taskbar");
                        if (await core.ExecuteScriptAsync("document.querySelector('style#furrow-local').textContent.includes('focus-visible')") != "true") throw new Exception("local style");
                        if (!Omega(new Uri("https://uk.ompremium.cc")) || Omega(new Uri("https://uk.ompremium.cc.invalid")) ||
                            Omega(new Uri("https://badompremium.cc"))) throw new Exception("Omega hostname boundary");
                        form.WindowState = FormWindowState.Normal;
                        form.ClientSize = new System.Drawing.Size(1240,460);
                        form.zoom = 100;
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
                            <div><div class=row><div><strong style='font-size:14px;font-weight:600'>Connection speed</strong><p>Last measured today</p></div><button class=silo-test data-variant=secondary>Test speed</button></div>
                            <p>Test the connection to your Silo server.</p></div></div></section></main>`");
                        await Task.Delay(350);
                        {
                            var match=await core.ExecuteScriptAsync(@"(()=>{
                                const settings=document.querySelector('.settings-section');
                                const key=getComputedStyle(document.body).getPropertyValue('--fr-key').trim();
                                const button=settings.querySelector('button');
                                return [document.documentElement.dataset.frTheme,key,getComputedStyle(button).borderTopColor].join('|');
                            })()");
                            var edge=RGB(form.Palette.Edge);
                            var expected=form.Palette.Name+"|"+form.Palette.Primary+"|rgb("+edge.R+", "+edge.G+", "+edge.B+")";
                            Check(match==form.json.Serialize(expected),"settings palette "+form.Palette.Name);
                        }
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                            // Silo's own markup: a dark track with the watched part inside it.
                            const track=document.createElement('div');track.dataset.slot='watch-progress';track.style.width='200px';
                            track.innerHTML='<div style=""height:100%;width:25%;background:var(--primary)""></div>';document.body.append(track);
                            const fill=track.firstElementChild,shown=getComputedStyle(fill).backgroundColor;
                            const right=fill.offsetWidth===50&&shown!=='rgba(0, 0, 0, 0)'&&getComputedStyle(track).backgroundColor!==shown;
                            track.remove();return right;
                        })()")=="true","watch progress colours only the watched part");
                        if (await core.ExecuteScriptAsync("!!document.querySelector('#furrow-omega')") != "false") throw new Exception("unexpected Omega link");
                        await core.ExecuteScriptAsync(Overlay(true));
                        await WaitFor(core,"document.querySelectorAll('#furrow-omega').length===1 && document.querySelector('img').alt==='Furrow'");
                        Check(await core.ExecuteScriptAsync("document.querySelectorAll('#furrow-settings').length===1")=="true","one Furrow settings entry");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                            const mark=document.querySelector('.sidebar-logo img');
                            const label=getComputedStyle(mark.parentElement,'::after');
                            return mark.src.startsWith('data:image/svg+xml') && mark.offsetWidth===44 && mark.offsetHeight===44 &&
                                label.fontSize==='20px' && label.letterSpacing==='normal';
                        })()")=="true","sidebar uses integer-sized vector mark and uncompressed lettering");
                        form.WindowState=FormWindowState.Maximized;
                        bool settingsReady=false,inspected=false,frameReady=false,darkScroll=false,aboutReady=false;
                        using(var inspect=new System.Windows.Forms.Timer{Interval=150}){
                            inspect.Tick+=delegate{
                                var dialog=form.OwnedForms.FirstOrDefault(w=>w.Text=="Furrow settings");
                                if(dialog==null)return;
                                inspect.Stop();
                                var host=dialog.Controls.OfType<Panel>().Single(p=>p.Dock==DockStyle.Fill);
                                var content=(Panel)host.Controls["About"];
                                var notes=content.Controls.OfType<TextBox>().Single();
                                var line=content.Controls.OfType<LinkLabel>().Single();
                                var links=line.Links.Cast<LinkLabel.Link>().ToArray();
                                aboutReady=line.Visible && line.CanSelect && content.ClientRectangle.Contains(line.Bounds) &&
                                    line.Text.Contains("Published by Nimloft") && line.Text.EndsWith("Donate") &&
                                    links.Select(l=>line.Text.Substring(l.Start,l.Length)).SequenceEqual(new[]{"Nimloft","Donate"}) &&
                                    links.Select(l=>(string)l.LinkData).SequenceEqual(new[]{"https://nimloft.com/","https://ko-fi.com/nimloft"});
                                settingsReady=content.Controls.OfType<TextBox>().Any(t=>t.Text.Length>0 && !t.Focused && t.SelectionLength==0) &&
                                    content.Controls.OfType<Button>().Any(b=>b.Text=="Check for updates" && b.Enabled && b.Visible &&
                                        b.ForeColor==RGB(form.Palette.Ink) && b.BackColor==RGB(form.Palette.Primary));
                                frameReady=form.caption.Top==0 && Screen.FromControl(form).WorkingArea.Equals(form.RectangleToScreen(form.ClientRectangle))
                                    && dialog.FormBorderStyle==FormBorderStyle.None && host.Top==form.caption.Height &&
                                    content.Controls.OfType<Button>().All(b=>content.ClientRectangle.Contains(b.Bounds));
                                using(var shot=new System.Drawing.Bitmap(dialog.Width,dialog.Height)){
                                    dialog.DrawToBitmap(shot, new System.Drawing.Rectangle(0,0,dialog.Width,dialog.Height));
                                    var track=dialog.PointToClient(notes.PointToScreen(new System.Drawing.Point(
                                        notes.Width-SystemInformation.VerticalScrollBarWidth/2,notes.Height-36)));
                                    darkScroll=shot.GetPixel(track.X,track.Y).GetBrightness()<0.5f;
                                    shot.Save(Path.Combine(reportDir,"FurrowSettings.png"));
                                }
                                inspected=true;
                                dialog.Close();
                            };
                            inspect.Start();
                            var point=await core.ExecuteScriptAsync("(()=>{const r=document.querySelector('#furrow-settings').getBoundingClientRect();return [Math.round(r.x+30),Math.round(r.y+15)]})()");
                            var xy=form.json.Deserialize<int[]>(point);
                            foreach(var kind in new[]{"mousePressed","mouseReleased"})
                                await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",form.json.Serialize(new{type=kind,x=xy[0],y=xy[1],button="left",clickCount=1}));
                            await Until(()=>inspected,"Furrow settings opens from a browser click");
                        }
                        Check(aboutReady,"Nimloft publisher, website and donation links in About");
                        Check(settingsReady,"unselected release notes and high contrast update button");
                        Check(darkScroll,"release notes use a dark scrollbar track");
                        Check(frameReady && form.caption.Top==0,"maximized caption stays flush during settings and after close");
                        form.WindowState=FormWindowState.Normal;
                        if (await core.ExecuteScriptAsync("document.querySelectorAll('#furrow-omega').length===1 && document.querySelector('img').alt==='Furrow'") != "true") throw new Exception("branding and Omega");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const test=document.querySelector('.silo-test'),btn=document.querySelector('#furrow-omega button');
                          const title=document.querySelector('#furrow-omega>div>div>:first-child');
                          return btn.className===test.className&&btn.dataset.variant==='secondary'&&!btn.querySelector('svg')&&btn.offsetHeight===test.offsetHeight&&
                            getComputedStyle(title).font===getComputedStyle(test.previousElementSibling.firstElementChild).font;
                        })()")=="true","Omega uses native connection typography and button");
                        using(var shot = File.Create(Path.Combine(reportDir,"Settings.png")))
                            await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, shot);
                        Console.WriteLine("PASS branding, Omega placement and hostname boundaries");
                        await core.ExecuteScriptAsync(@"document.body.insertAdjacentHTML('beforeend',
                            '<section id=verdict><div id=v-kicker>Best route for you</div><ul id=v-addr><li><button class=addr><span class=label>Silo</span><span class=host><span>https://</span>silo.ompremium.cc</span></button></li></ul></section>')");
                        await core.ExecuteScriptAsync(@"document.body.insertAdjacentHTML('beforeend',
                          '<button id=start onclick=this.disabled=true>Start</button><ul id=v-tally></ul>');
                          for(const [label,speed] of [['CDN2','45'],['Direct','1,234.5'],['Omega CDN','98']]){
                            document.querySelector('#v-tally').insertAdjacentHTML('beforeend','<li><span class=t-name>'+label+'</span><span class=t-speed>'+speed+' Mbps</span></li>');
                          }");
                        await core.ExecuteScriptAsync(@"for(const id of ['direct','cdn1','cdn2']){
                            document.body.insertAdjacentHTML('beforeend','<article class=lane data-state=running data-route='+id+'><span class=speed>128.5</span><span class=ping>32 ms</span></article>');
                        }");
                        var lanes=form.json.Deserialize<string[][]>(await core.ExecuteScriptAsync(LiveRoutes));
                        Check(lanes.Length==3 && lanes.All(row=>row.SequenceEqual(new[]{"running","128.5","32 ms"})),"live speed and ping on all routes");
                        Check(await core.ExecuteScriptAsync(StartOmega)=="true" && await core.ExecuteScriptAsync(StartOmega)=="false","Omega starts once");
                        Check(form.json.Deserialize<string>(await core.ExecuteScriptAsync(OmegaSpeeds))=="1234.5 / 98 / 45","Omega results by route");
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
                        await core.ExecuteScriptAsync(@"(()=>{
                          history.pushState({},null,'/item/movie:mock');
                          document.body.innerHTML=`<aside><a class=sidebar-logo href=/>Home</a><nav><a href=/search>Search</a></nav></aside>
                          <main><div class=hero><div class=container style='max-width:720px;margin:auto'><div class=cover><img src=/poster></div>
                          <div class=copy><h1>Northline</h1><p>Test synopsis</p><div><a href=/watch/movie:mock>Play</a><button id=save>Watchlist</button></div></div>
                          </div></div><section><h2>Episodes</h2>
                            <div class=embla__container style='display:flex'><button class=embla__slide>Season 1</button><button class=embla__slide style='width:90px' id=season2>Season 2</button></div>
                            <div class=embla__viewport style='overflow:hidden'><div class=embla__container id=episodes style='display:flex;margin-left:-18px'></div></div>
                          </section>
                          <div id=lower style='max-width:710px;margin:auto;padding-inline:30px'>
                            <section><h2>Cast and crew</h2><div class=embla__slide style='width:110px'>Actor</div></section>
                            <div><h3>Also in</h3><div>Collection</div></div>
                            <section><h2>More like this</h2></section>
                          </div></main>`;
                          const track=document.querySelector('#episodes');
                          function season(n){
                            track.innerHTML=Array.from({length:18},(_,i)=>`<div class=embla__slide style='padding-left:18px;flex:0 0 360px'>
                              <button style='width:340px' ${i<2?'disabled':''}>${i===0?'Missing':i===1?'Airs tomorrow':'S'+n+' E'+(i+1)}</button></div>`).join('');
                          }
                          season(1);
                          document.querySelector('#season2').onclick=()=>season(2);
                          window.savedButton=document.querySelector('#save');
                          savedButton.onclick=()=>savedButton.dataset.clicked='yes';
                          window.dispatchEvent(new Event('popstate'));
                        })()");
                        await WaitFor(core,"document.querySelector('.fr-chapters button')");
                        foreach(var width in new[]{1240,1440,1920,2544,3440,3840}){
                          await core.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride",form.json.Serialize(new{width=width,height=900,deviceScaleFactor=1,mobile=false}));
                          await WaitFor(core,"innerWidth==="+width);
                          Check(await core.ExecuteScriptAsync(@"(()=>{
                          const rows=[...document.querySelectorAll('main h2,main h3')].map(h=>h.getBoundingClientRect());
                          const controls=[...document.querySelectorAll('.fr-pagebar button:not(.fr-wordmark)')];
                          return rows.length===4&&rows.every(r=>r.width>innerWidth*.84&&Math.abs(r.left-rows[0].left)<1)&&
                            document.querySelector('#lower .embla__slide').offsetWidth===110&&
                            controls.every(b=>{const svg=b.querySelector('svg');return svg&&svg.getBoundingClientRect().width>=14&&
                              getComputedStyle(svg).stroke!==getComputedStyle(b).backgroundColor});
                        })()")=="true","full-width title rows, original card size and visible toolbar icons at "+width);
                          var count=await core.ExecuteScriptAsync(@"(()=>{
                            const track=document.querySelector('#episodes'),rect=track.parentElement.getBoundingClientRect();
                            const cards=[...track.querySelectorAll('button')];
                            return cards.filter(c=>{const r=c.getBoundingClientRect();return r.left>=rect.left-1&&r.right<=rect.right+1&&r.width>=205}).length;
                          })()");
                          var expectedCount=width==1240?4:width==1440?5:width==1920?7:width==2544?9:width==3440?12:14;
                          Check(count==expectedCount.ToString(),"complete episode cards at "+width+" pixels = "+count);
                        }
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const path=location.href,tab=document.querySelector('#season2');
                          tab.click();
                          const cards=document.querySelectorAll('#episodes button');
                          return tab.isConnected&&tab.offsetWidth===90&&location.href===path&&cards[0].disabled&&cards[1].disabled&&
                            cards[2].textContent==='S2 E3'&&cards[2].offsetWidth<300;
                        })()")=="true","inline season change preserves missing and upcoming slots");
                        await core.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride","{}");
                        await core.ExecuteScriptAsync(@"document.querySelector('main section').insertAdjacentHTML('beforeend',
                            '<img id=full src=/api/v2/artwork/high?w=80&amp;quality=40><img id=signed src=/api/v2/artwork/high?w=80&amp;sig=keep><img id=missing src=/api/v2/artwork/fallback?w=80>')");
                        await core.ExecuteScriptAsync(@"(async()=>{
                          const request='/api/v2/catalog/test?poster_width=70&backdrop_width=720&logo_width=1&photo_width=64&still_width=70&image_size=small';
                          const full=new URL((await fetch(new Request(request))).url);
                          const signed=new URL((await fetch(request+'&sig=untouched')).url);
                          window.artworkOk=full.pathname+full.search===request && signed.pathname+signed.search===request+'&sig=untouched';
                        })()");
                        await WaitFor(core,"window.artworkOk");
                        Check(await core.ExecuteScriptAsync("window.artworkOk")=="true","preserve Silo artwork dimensions, quality and signed requests");
                        const string quality=@"document.querySelector('#full').src.endsWith('/high?w=80&quality=40') &&
                            document.querySelector('#signed').src.endsWith('?w=80&sig=keep') &&
                            document.querySelector('#missing').src.endsWith('fallback?w=80') &&
                            [...document.querySelectorAll('main section img')].every(img=>img.naturalWidth===30)";
                        await WaitFor(core,quality);
                        Check(await core.ExecuteScriptAsync(quality)=="true","keep native artwork URLs, including size, quality and signature");
                        await core.ExecuteScriptAsync(@"(()=>{
                            const row=document.createElement('div');row.className='media-card-longpress';row.id='stills';
                            for(const width of [1600,320]){
                                const img=new Image(320,180);
                                img.src='data:image/svg+xml,'+encodeURIComponent('<svg xmlns=""http://www.w3.org/2000/svg"" width=""'+width+'"" height=""'+width*9/16+'""/>');
                                row.append(img);
                            }
                            const responsive=new Image(320,180);
                            responsive.sizes='314px';
                            responsive.srcset='/api/v2/artwork/small?w=320 320w, /api/v2/artwork/medium?w=640 640w';
                            row.append(responsive);
                            document.querySelector('main').append(row);
                        })()");
                        await WaitFor(core,"[...document.querySelectorAll('#stills img')].length===3 && [...document.querySelectorAll('#stills img')].every(i=>i.naturalWidth>0)");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                            const row=document.querySelector('#stills'),[large,small,responsive]=row.children;
                            const native=responsive.sizes==='314px' && responsive.srcset.includes('medium?w=640 640w') &&
                              [...row.children].every(img=>getComputedStyle(img).filter==='none');
                            large.style.filter='blur(12px)';
                            const protectedArt=getComputedStyle(large).filter==='blur(12px)';
                            row.remove();return native && protectedArt;
                        })()")=="true","native responsive card sizes and filtering preserve spoiler blur");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const get=s=>document.querySelector(s);
                          const commands=[...get('.fr-pagebar').querySelectorAll('button:not(.fr-wordmark)')];
                          if(!commands.every(b=>b.offsetHeight===36)||get('.fr-studio-open')||get('.fr-downloads').getBoundingClientRect().right>innerWidth||!get('.fr-downloads svg'))return false;
                          if(!get('.hero[data-fr-detail~=hero]')||!get('.container[data-fr-detail~=spread]')||!get('.copy[data-fr-detail=info]'))return false;
                          get('#save').click();get('.fr-chapters button').click();
                          return savedButton===get('#save')&&savedButton.dataset.clicked==='yes'&&document.activeElement.tagName==='H2';
                        })()")=="true","title layout, aligned commands, chapter focus and native handlers");
                        await core.ExecuteScriptAsync("history.pushState({},null,'/');window.dispatchEvent(new Event('popstate'))");
                        await core.ExecuteScriptAsync(@"document.body.innerHTML=`<aside><a class=sidebar-logo href=/>Home</a><nav><a href=/library/1>Movies</a><a href=/library/2>TV Shows</a><ul><li data-sidebar=menu-item><a data-sidebar=menu-button class=silo-link href=/search><svg></svg>Search</a></li></ul><style>.silo-link{display:flex;align-items:center;gap:8px;height:44px;width:100%;box-sizing:border-box;padding:0 12px;font:14px Segoe UI}</style><button id=profile>Test viewer</button></nav></aside>
                            <main><div><section class=section-row><h2>Continue Watching</h2><div class=media-card-longpress>
                            <a href=/item/sample><img src=/poster alt=Sample></a><div class=caption>Demo</div><a href=/watch/sample>Play</a></div></section>
                            <section class=section-row><h2>Comedy</h2>
                              <a href=/item/sample><img src=/poster alt=Duplicate></a>
                              <a href=/item/seen><img src=/poster alt=Watched></a>
                              <a href=/item/partial><img src=/poster alt=Started></a>
                              <a href=/item/demo onclick='window.movieOpened=true;return false'><img src=/poster alt=Demo></a>
                            </section></div></main>`;
                            for(const id of ['sample','seen','partial','demo']){
                              window.furrowCatalogue.set(id,{logo_url:id==='demo'?'/poster':null,year:2008,backdrop_url:'/poster',content_rating:'PG-13',overview:'A journey across the mountains.',title:id==='demo'?'Demo title':id,type:'movie',runtime:80,genres:['Comedy'],
                                position_seconds:id==='partial'?31:0,user_state:{played:id==='seen'}});
                            }window.dispatchEvent(new Event('furrow-items'))");
                        await Task.Delay(500);
                        {
                            var name=form.Palette.Name;
                            await WaitFor(core,"document.querySelector('.fr-marquee .fr-backdrop-art.fr-ready')");
                            form.Activate();form.web.Focus();
                            await core.ExecuteScriptAsync(@"document.querySelector('a[href=""/item/demo""]').focus({preventScroll:true})");
                            await WaitFor(core,"document.querySelector('.fr-marquee-name')?.textContent==='Demo title'");
                            var selectedPreview=await core.ExecuteScriptAsync(@"(()=>{
                              const hero=document.querySelector('.fr-marquee');
                              const link=document.querySelector('a[href=""/item/demo""]');
                              return hero.textContent.includes('Demo title')&&hero.textContent.includes('2008')&&hero.textContent.includes('1h 20m')&&
                                hero.textContent.includes('PG-13')&&link.hasAttribute('data-fr-selected')||[hero.textContent,document.activeElement.outerHTML.slice(0,100),document.hasFocus()];
                            })()");
                            Check(selectedPreview=="true","Silage marquee follows keyboard selection and shows server metadata "+selectedPreview);
                            await WaitFor(core,"document.querySelector('.fr-marquee .fr-title-art.fr-ready')");
                            Check(await core.ExecuteScriptAsync(@"(()=>{
                              const link=document.querySelector('a[href=""/item/demo""]');
                              link.click();
                              const first=document.querySelector('a[href=""/item/sample""]');
                              first.dispatchEvent(new PointerEvent('pointerover',{bubbles:true}));
                              return window.movieOpened&&first.hasAttribute('data-fr-selected')&&!link.hasAttribute('data-fr-selected');
                            })()")=="true","poster click preserves Silo action and pointer changes focus");
                            await WaitFor(core,"document.querySelector('.fr-marquee-name')?.textContent==='sample'");
                            Check(await core.ExecuteScriptAsync(@"(()=>{
                              const get=s=>document.querySelector(s);
                              return get('aside .sidebar-logo').getClientRects().length>0&&get('.fr-plan-open svg')&&
                                get('aside nav a[href*=library]')&&!get('.fr-studio-open')&&!!get('.fr-downloads')&&
                                !get('.fr-hero,.fr-resume,.fr-menu,.fr-find,.fr-browse,[data-fr-drawer]');
                            })()")=="true","Silo owns navigation, Home content and search");
                            {
                                using(var capture=File.Create(Path.Combine(reportDir,"Home-"+name+".png")))
                                    await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,capture);
                            }
                            Check(await core.ExecuteScriptAsync(@"(()=>{
                              document.querySelector('.fr-plan-open').click();
                              const moments=[...document.querySelectorAll('.fr-plan button')].find(b=>b.textContent==='Saved moments');
                              moments.click();
                              const d=document.querySelector('.fr-context'),p=d.getBoundingClientRect();
                              const ok=d.open&&p.width>300&&p.right<=innerWidth&&p.bottom<=innerHeight+1;
                              d.querySelector('.fs-close').click();return ok&&!d.open;
                            })()")=="true","Moments in Plan / "+name);
                        }
                        var health=await form.ReadHealth();
                        form.ShowIntegrationHealth();
                        await Until(()=>form.OwnedForms.Any(x=>x.Text.Contains("Integration health")),"open integration health");
                        var healthView=form.OwnedForms.Single(x=>x.Text.Contains("Integration health"));
                        var report=healthView.Controls.OfType<Panel>().Single(p=>p.Dock==DockStyle.Fill).Controls.OfType<ListView>().Single();
                        CapturePanel(healthView,"Health-Noir");
                        using(var frame=new System.Drawing.Bitmap(Path.Combine(reportDir,"Health-Noir.png"))){
                            var edge=healthView.PointToClient(report.PointToScreen(new System.Drawing.Point(report.ClientSize.Width-8,6)));
                            Check(frame.GetPixel(edge.X,edge.Y).GetBrightness()<.4f,"integration health header stays dark across the full width");
                        }
                        Check(healthView.FormBorderStyle==FormBorderStyle.None && report.OwnerDraw && report.BackColor.GetBrightness()<.3 &&
                            Buttons(healthView).All(b=>b is DesktopButton),"dark health frame, table and close controls");
                        healthView.Close();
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
                        await core.ExecuteScriptAsync(Resource("MomentsTests",false));
                        for(int i=0;i<120&&await core.ExecuteScriptAsync("!!window.momentsResult")!="true";i++)await Task.Delay(75);
                        var momentsResult=await core.ExecuteScriptAsync("window.momentsResult");
                        Check(momentsResult=="true","Moments and playback scenarios "+momentsResult);
                        Menu(form,"Cinema automation");
                        await Until(()=>form.OwnedForms.Any(x=>x.Text.Contains("Automation")),"open cinema routine from F2");
                        var routine=form.OwnedForms.Single(x=>x.Text.Contains("Automation"));
                        var routineBody=routine.Controls.OfType<Panel>().Single(p=>p.Dock==DockStyle.Fill);
                        CapturePanel(routine,"Cinema-Noir");
                        Check(routine.FormBorderStyle==FormBorderStyle.None && routineBody.Controls.OfType<TextBox>().Single().BackColor.GetBrightness()<.3 &&
                            Buttons(routine).All(b=>b is DesktopButton),"dark cinema frame, address and button focus");
                        var field=routineBody.Controls.OfType<TextBox>().Single();
                        field.Text="invalid";
                        var saveRoutine=Buttons(routine).Single(b=>b.Text=="Save routine");
                        routine.BeginInvoke(new Action(saveRoutine.PerformClick));
                        await Until(()=>routine.OwnedForms.Length==1,"cinema validation opens in-app message");
                        var validation=routine.OwnedForms.Single();
                        CapturePanel(validation,"Prompt-Noir");
                        Check(validation.FormBorderStyle==FormBorderStyle.None && validation.BackColor.GetBrightness()<.3 &&
                            Buttons(validation).All(b=>b is DesktopButton),"validation uses dark dialog and pointer-aware controls");
                        Buttons(validation).Single(b=>b.Text=="OK").PerformClick();
                        field.Clear();
                        routineBody.Controls.OfType<CheckBox>().Single().Checked=true;
                        Buttons(routine).Single(b=>b.Text=="Save routine").PerformClick();
                        Check(form.Routine()[0]=="True","save cinema settings");
                        File.Delete(form.RoutineFile);
                        Check(await core.ExecuteScriptAsync("!window.frCompareSpeeds&&!document.querySelector('.fr-compare')")=="true","ordinary servers omit Compare speeds");
                        await core.ExecuteScriptAsync(Overlay(true));
                        await WaitFor(core,"document.querySelector('aside .fr-compare')");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const b=document.querySelector('.fr-compare'),search=document.querySelector('.silo-link');
                          const original=window.open;let url;
                          try{window.open=u=>url=u;b.click()}finally{window.open=original}
                          return b.offsetHeight===search.offsetHeight&&b.parentElement.previousElementSibling===search.parentElement&&
                            url==='https://speedtest.omegamedia.cc/';
                        })()")=="true","Compare speeds uses the native Silo sidebar");
                        await core.ExecuteScriptAsync("fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':'one','X-Silo-Device-Id':'fixture',Authorization:'fixture'}})");
                        await core.ExecuteScriptAsync(@"{
                          const link=document.createElement('a');
                          link.href='/item/movie-preview';link.textContent='Preview';
                          document.querySelector('section.section-row').append(link);
                          link.focus();
                        }");
                        await WaitFor(core,"document.querySelector('.fr-marquee p')?.textContent==='Catalogue description'");
                        Check(await core.ExecuteScriptAsync("document.querySelector('.fr-marquee').textContent.includes('2012')")=="true","incomplete Home cards load Silo catalogue details");
                        await core.ExecuteScriptAsync("document.querySelector('a[href$=movie-preview]').remove()");
                        // Complete cards still carry small artwork. Both films and episodes must load the large version.
                        foreach(var kind in new[]{"movie","episode"}){
                            await core.ExecuteScriptAsync(@"{
                              const kind='"+kind+@"',id=kind==='movie'?'movie-preview-large':'episode-art',link=document.createElement('a');
                              furrowCatalogue.set(id,kind==='movie'?{title:'Large film',type:'movie',overview:'Row summary',backdrop_url:'/poster'}:
                                {title:'Secret',series_title:'Large show',type:'episode',series_id:'series-preview-large',season_number:1,episode_number:1,series_backdrop_url:'/poster'});
                              window.dispatchEvent(new Event('furrow-items'));
                              link.href='/item/'+id;link.id='large-art';link.textContent='Large';
                              window.artLoaded=false;window.firstArt=null;
                              new PerformanceObserver((list,o)=>{if(list.getEntries().some(e=>e.name.includes('-preview-large?'))){window.artLoaded=true;o.disconnect()}}).observe({type:'resource'});
                              document.querySelector('section.section-row').append(link);
                            }");
                            await WaitFor(core,"window.artLoaded");
                            await Task.Delay(700);
                            await core.ExecuteScriptAsync(@"{
                              const box=document.querySelector('.fr-marquee');
                              new MutationObserver((_,o)=>{
                                if(!box.textContent.includes('Large'))return;
                                const img=box.querySelector('.fr-backdrop-art');
                                window.firstArt=img?img.naturalWidth+(img.classList.contains('fr-ready')?' ready':' fading'):'none';o.disconnect();
                              }).observe(box,{childList:true});
                              // Pointing works whichever window Windows has in front. Focus events do not.
                              document.querySelector('#large-art').dispatchEvent(new PointerEvent('pointerover',{bubbles:true}));
                            }");
                            await WaitFor(core,"window.firstArt!==null");
                            var first=await core.ExecuteScriptAsync("window.firstArt");
                            if(first=="null")first+=await core.ExecuteScriptAsync("' focus '+document.hasFocus()+' active '+document.activeElement.id+' selected '+document.querySelector('[data-fr-selected]')?.outerHTML.slice(0,90)");
                            Check(first=="\"3840 ready\"","large "+kind+" artwork is loaded before its card is selected "+first);
                            await WaitFor(core,"(()=>{const x=document.querySelectorAll('.fr-marquee .fr-backdrop-art');return x.length===1&&x[0].naturalWidth===3840&&x[0].classList.contains('fr-ready')&&!x[0].classList.contains('fr-small')})()");
                            var art=await core.ExecuteScriptAsync("(()=>{const t=document.querySelector('.fr-marquee').textContent;return !t.includes('Secret')&&!t.includes('Large detail')&&(t.includes('Row summary')||t.includes('Large show'))||t})()");
                            Check(art=="true","Home preview loads large artwork for a complete "+kind+" card "+art);
                            await core.ExecuteScriptAsync("furrowCatalogue.delete('movie-preview-large');furrowCatalogue.delete('episode-art');document.querySelector('#large-art').remove()");
                        }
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
                          dialog.close();nav.querySelector('.fr-plan-open').click();dialog.querySelector('.fr-plan-finish').click();
                          const combo=[...dialog.querySelectorAll('.fr-programme')].some(b=>b.textContent.includes('E1–2')&&b.textContent.includes('30 min'));
                          const hidden=!dialog.textContent.includes('Secret');
                          dialog.close();nav.querySelector('.fr-plan-open').click();dialog.querySelector('.fr-plan-channels').click();
                          const guide=dialog.querySelectorAll('progress').length>=2&&dialog.textContent.includes('Comedy')&&!dialog.textContent.includes('Secret');
                          dialog.close();return combo&&hidden&&guide&&!document.querySelector('[data-fr-masked]');
                          }catch(e){const n=document.querySelector('.fr-nav');return e.message+' nav='+[...n.querySelectorAll('button')].map(b=>b.className+':'+b.textContent.trim()).join('|')+' editor='+document.querySelector('.fr-editor').innerText.slice(0,200)}
                        })()");
                        Check(PartyRoute(url+"watch/demo?watchPartyId=12") && PartyRoute(url+"watch-party/abc") && !PartyRoute(url+"watch/movie:party"),"Silo keeps party playback");
                        if(planner!="true")throw new Exception("planner and guide "+planner);
                        await core.ExecuteScriptAsync(@"(()=>{
                          const popup=document.createElement('div');
                          popup.setAttribute('role','dialog');popup.id='native-party';
                          popup.innerHTML='<input aria-label=Message><button>Join</button>';
                          document.body.append(popup);
                        })()");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const popup=document.querySelector('#native-party'),field=popup.querySelector('input');
                          field.focus();field.value='Hello';
                          const expected=document.createElement('div');expected.style.background='var(--fr-raised)';popup.append(expected);
                          const theme=getComputedStyle(field).backgroundColor===getComputedStyle(expected).backgroundColor;
                          const active=document.activeElement===field&&field.value==='Hello';
                          popup.remove();
                          const original=location.href;
                          history.replaceState(null,'','/watch/demo?party_id=42');
                          const party=frHooks.party();
                          history.replaceState(null,'',original);
                          return theme&&active&&party&&!frHooks.party();
                        })()")=="true","Native dialog keeps theme, focus and Silo party controls");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const nav=document.querySelector('aside nav');
                          for(const href of ['/requests','/watch-party']){
                            const a=document.createElement('a');a.href=href;a.textContent=href;
                            let clicked=false;a.onclick=e=>{e.preventDefault();clicked=true};
                            nav.append(a);a.click();a.remove();
                            if(!clicked||nav.closest('[data-fr-open]'))return false;
                          }
                          return !document.querySelector('[data-fr-masked]');
                        })()")=="true","Silo handles native requests and watch party links");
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
                        Console.WriteLine("PASS episode planner with partial progress, channel guide and dialogue replay");
                        var originalServer=form.server;
                        form.server=new Uri("https://silo.ompremium.cc");
                        try{
                            form.SaveVerdict(new Uri("https://silo.cdn.ompremium.cc"),"140 / 720 / 451 Mbps");
                            form.SaveVerdict(form.server,"155 / 649 / 479 Mbps");
                            Menu(form,"Omega routes and recovery");
                            var routes=(RouteBoard)form.omegaPanel;
                            Check(routes!=null&&Buttons(routes).Count(b=>b.Text=="Select"&&b.Enabled)==2&&Buttons(routes).Single(b=>b.Text=="Current").Enabled==false,"in-app routes and active route disabled");
                            CapturePanel(routes,"routes-Noir");
                            Buttons(routes).Single(b=>b.Text=="Earlier tests").PerformClick();
                            Check(routes.Recommended=="silo.cdn.ompremium.cc"&&routes.HasResults,"saved route comparison");
                            Buttons(routes).First(b=>b.Text=="Select").PerformClick();
                            Check(Buttons(routes).Single(b=>b.Text=="Switch route").Visible,"confirm before switching");
                            Buttons(routes).Single(b=>b.Text=="Cancel").PerformClick();
                            Buttons(routes).Single(b=>b.Text=="Close").PerformClick();
                            Check(form.omegaPanel==null&&form.server.Host=="silo.ompremium.cc","cancel route without navigation");
                        }finally{form.server=originalServer;}
                        form.SaveVerdict(new Uri("https://silo.ompremium.cc"),"155 / 649 / 479 Mbps");
                        if(!File.ReadAllText(form.routesFile).Contains("155 / 649 / 479"))throw new Exception("route memory");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const link=document.createElement('a');link.href='/settings/playback';
                          link.onclick=e=>{e.preventDefault();link.dataset.opened='true'};
                          document.body.append(link);frControl('playback-settings');link.remove();
                          return link.dataset.opened==='true';
                        })()")=="true","playback settings use the Silo link");
                        await core.ExecuteScriptAsync(@"history.pushState({},null,'/watch/episode:example');
                          const test=document.createElement('div');test.id='preferences';
                          test.innerHTML='<video></video><button aria-label=""Subtitles, Off"">Subtitles</button>';
                          document.body.prepend(test);
                          test.querySelector('button').onclick=()=>{
                            const menu=document.createElement('div');menu.role='menu';
                            menu.innerHTML='<button role=menuitem>Search subtitles</button>';
                            menu.firstChild.onclick=()=>menu.dataset.opened='true';test.append(menu);
                          };");
                        await Until(()=>form.watchPage!=null,"Silo Web playback route");
                        Menu(form,"Silo subtitles and search");
                        await WaitFor(core,"document.querySelector('#preferences [data-opened]')");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                          const test=document.querySelector('#preferences'),v=test.querySelector('video');
                          const untouched=['currentTime','paused','ended'].every(k=>!Object.hasOwn(v,k))&&!window.frClock;
                          test.remove();history.pushState({},null,'/');return untouched;
                        })()")=="true","Silo subtitle search and unmodified browser media clock");
                        File.WriteAllLines(form.OptionsFile,new[]{"100","prefer-mpv","direct","receiver"});
                        form.ReadOptions();form.ApplyOptions(true);
                        Check(!File.ReadAllText(form.OptionsFile).Contains("prefer-mpv"),"legacy playback overrides discarded");
                        if(form.taskbar==null || System.Runtime.InteropServices.Marshal.SizeOf(typeof(Thumb))!=552)throw new Exception("taskbar interop");
                        if(PadKey(new Windows.Gaming.Input.GamepadReading{Buttons=Windows.Gaming.Input.GamepadButtons.A})!="accept")throw new Exception("gamepad mapping");
                        await core.ExecuteScriptAsync(@"history.pushState({},null,'/item/movie:sample');const field=document.createElement('input');field.id='query';document.body.prepend(field);field.focus();
                            fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':'one','X-Silo-Device-Id':'fixture',Authorization:'fixture'}})");
                        await Until(()=>form.watchPage==null,"return from web playback");
                        if(Environment.GetEnvironmentVariable("FURROW_CHECK_OMEGA")=="1"){
                            var localServer=form.server;
                            var before=Application.OpenForms.Count;
                            try{
                                form.server=new Uri("https://silo.ompremium.cc");
                                form.ClientSize=new System.Drawing.Size(1920,1040);
                                form.OpenOmega();
                                var panel=form.omegaPanel;
                                Check(panel!=null && panel.Parent==form && Application.OpenForms.Count==before,"embedded Omega test");
                                var board=panel.Controls.OfType<RouteBoard>().Single();
                                for(int i=0;i<375 && panel.Controls.Count>1;i++){
                                    if(board.HasLiveSpeed && i%8==0)CapturePanel(board,"omega-live");
                                    await Task.Delay(500);
                                }
                                Check(board.HasLiveSpeed,"Omega updates during measurement "+board.Text);
                                Check(board.HasResults && Application.OpenForms.Count==before,"Omega live results "+board.Text);
                                CapturePanel(board,"omega-result");
                            }finally{form.CloseOmega();form.server=localServer;}
                        }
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
                            const hidden=()=>getComputedStyle(skip).opacity==='0';
                            const quiet=hidden();
                            document.dispatchEvent(new KeyboardEvent('keydown',{key:'Tab',bubbles:true}));
                            const accessible=document.activeElement===skip&&!hidden();
                            document.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}));
                            const reset=hidden();skip.remove();return skipped&&quiet&&accessible&&reset;
                        })()")!="true")throw new Exception("skip link focus");
                        Console.WriteLine("PASS skip link hidden until Tab and reset on pointer input");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                            const button=document.createElement('button');
                            document.body.append(button);button.dataset.frFocus='';button.focus();
                            const outlined=getComputedStyle(button).outlineStyle==='solid';
                            button.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}));
                            const cleared=!button.hasAttribute('data-fr-focus');
                            button.remove();return outlined && cleared;
                        })()")=="true","pointer input clears the controller focus outline");
                        Menu(form,"Downloads");
                        await Until(()=>form.ownerKey!="" && !form.working,"single sign-in downloads");
                        form.ClientSize=new System.Drawing.Size(1240,720);
                        {
                            Check(form.downloadPanel.BackColor==RGB(form.Palette.Base) && form.shelfBack.BackColor==RGB(form.Palette.Raised),"downloads palette "+form.Palette.Name);
                            CapturePanel(form.downloadPanel,"downloads-Noir");
                        }
                        if((await form.Request("season",new {item="episode:1"})).episodes.Length!=4)throw new Exception("season list");
                        Check(await core.ExecuteScriptAsync("!!document.querySelector('dialog.fr-surface[open] button .fr-icon')")=="true","Downloads rendered inside Silo");
                        Check(await core.ExecuteScriptAsync("getComputedStyle(document.querySelector('.fr-surface')).colorScheme==='dark' && getComputedStyle(document.querySelector('.fr-surface')).scrollbarColor!=='auto'")=="true","dark in-app panel scrollbars");
                        Check(await core.ExecuteScriptAsync("Array.from(document.querySelectorAll('.fr-surface button')).every(b=>b.offsetHeight===36)")=="true","Downloads buttons share a 36px height");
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
                        form.restrictedNetwork=()=>true;
                        await form.RefreshDownloads();
                        Check(!form.Records().Any() && form.transferStatus.Text==MeteredNotice,"metered protection blocks automatic downloads");
                        NetworkRestricted();
                        // Keep the first file pending while Windows changes its network cost.
                        await core.ExecuteScriptAsync(@"window.realRead=frOffline.read;frOffline.read=t=>{
                            const reply=realRead(t);if(reply?.block)window.holdBlock=true;
                            return window.holdBlock?false:reply;
                        }");
                        form.restrictedNetwork=()=>form.transfer!=null;
                        form.Work(form.RefreshDownloads);
                        await Until(()=>!form.working && form.transferStatus.Text==MeteredNotice,"network change interrupts an active Smart refresh");
                        await core.ExecuteScriptAsync("frOffline.read=window.realRead");
                        Check(!form.ReadSmart().paused && form.Records().Any(d=>!d.ready),"metered pause retains the partial download for retry");
                        form.restrictedNetwork=()=>true;
                        form.shelfSettings.PerformClick();
                        Shelf(form,"Metered networks");
                        Check(form.ReadSmart().allowMetered,"metered preference saved");
                        form.shelfSettings.PerformClick();
                        await form.RefreshDownloads();
                        var initial=form.Records().ToArray();
                        if(initial.Length!=3 || initial.Any(x=>!x.ready || x.smart!="series:sample"))throw new Exception("smart transfers");
                        Check(true,"explicit metered opt-in allows Smart Downloads");
                        form.restrictedNetwork=()=>false;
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
                        Shelf(form,"Choose version");
                        await Until(()=>!form.working && Buttons(form.library).Count(b=>b.Text.StartsWith("Save  "))==2,"list the versions of a title");
                        Check(Buttons(form.library).Any(b=>b.Text=="Save  2160p") && form.Records().Single().version=="2160p","version labels");
                        Shelf(form,"Save  2160p");
                        await Until(()=>!form.working && form.transferStatus.Text=="Already downloaded.","saved version is not downloaded twice");
                        form.transfer=null;
                        if((await form.Request("list",new {})).rows.Single().size!=2184949198L)throw new Exception("large download size");
                        var saved=form.Records().Single();
                        if(!registered || !completed || !saved.ready || !File.Exists(form.MediaFile(saved)))throw new Exception("offline file");
                        var path=form.MediaFile(saved);
                        var original=File.ReadAllBytes(path);
                        File.WriteAllBytes(path,new byte[original.Length]);
                        Shelf(form,"Travel mode");
                        await Until(()=>!form.working && form.travelResults.ContainsKey(saved.id),"travel check completed for invalid media");
                        Check(form.travelResults[saved.id]=="Cannot play locally","travel check rejects unsupported media of the expected size");
                        File.WriteAllBytes(path,original);
                        File.Move(path,path+".part");
                        Check(form.TravelProblem(saved)=="File missing","travel check detects missing media");
                        File.WriteAllBytes(path+".part",original.Take(16).ToArray());
                        saved.ready=false;saved.validator="\"fixture\"";
                        form.SaveRecord(saved);form.RenderLibrary();
                        await WaitFor(core,"document.querySelector('.fr-media progress')?.value>0");
                        Check(await core.ExecuteScriptAsync("document.querySelector('.fr-media progress')?.getAttribute('aria-label')==='Downloaded' && document.querySelector('.fr-media progress').value>0")=="true","partial downloads show received bytes");
                        Shelf(form,"Resume download");
                        await Until(()=>!form.working && form.Records().Single().ready,"resume partial download button");
                        form.transfer=null;
                        if(!File.ReadAllBytes(path).SequenceEqual(original))throw new Exception("resumed file mismatch");
                        Check(TransferProgress(6*1048576,4*1048576,10*1048576,2).Contains("4s left") &&
                            TransferProgress(6*1048576,4*1048576,10*1048576,2).Contains("MiB/s") &&
                            !TransferProgress(1024,0,0,1).Contains("left"),"resumed speed, ETA and unknown download size");
                        // Keep the completed record alongside its original bytes while testing other media.
                        var completedRecord=form.Records().Single();
                        form.RenderLibrary();Shelf(form,"Play");
                        await Until(()=>form.localView!=null && form.Records().Single().duration>0,"offline HTML media loaded");
                        form.Shortcut(Keys.F11);
                        Check(form.transport.Visible && form.playFull.Visible,"fullscreen transport for local playback");
                        form.showExitUntil=DateTime.MinValue;
                        form.RefreshTransport(form.fullscreenPointer=new System.Drawing.Point(12,200));
                        Check(!form.transport.Visible,"fullscreen controls hide when idle");
                        form.RefreshTransport(new System.Drawing.Point(13,200));
                        Check(form.transport.Visible,"pointer motion restores playback controls");
                        form.Shortcut(Keys.F11);
                        Check(form.TaskbarMessage(Message.Create(form.Handle,0x111,new IntPtr((0x1800<<16)|3201),IntPtr.Zero)),"taskbar controls");
                        await form.localView.ExecuteScriptAsync("v.pause();v.currentTime=12");
                        await Task.Delay(500);
                        form.CloseLocal();
                        await Until(()=>!form.working && synced,"offline progress sync");
                        Shelf(form,"Resume");
                        await Until(()=>form.localView!=null && form.localView.CoreWebView2!=null,"resume offline playback");
                        await WaitFor(form.localView.CoreWebView2,"document.querySelector('video')?.currentTime>=11");
                        form.StartSleep(TimeSpan.FromMilliseconds(100),false);
                        await Until(()=>form.localView==null&&!form.working,"sleep ends offline playback");
                        // Record a small WebM in the fixture to test actual video decoding as well as PCM seeking.
                        await core.ExecuteScriptAsync(@"(()=>{
                          const c=document.createElement('canvas'),g=c.getContext('2d');
                          c.width=128;c.height=72;
                          const stream=c.captureStream(10),rec=new MediaRecorder(stream,{mimeType:'video/webm;codecs=vp8'});
                          rec.ondataavailable=e=>{
                            if(!e.data.size)return;
                            const reader=new FileReader();
                            reader.onload=()=>window.testWebM=reader.result.split(',')[1];
                            reader.readAsDataURL(e.data);
                          };
                          rec.start();let n=0;
                          const timer=setInterval(()=>{g.fillRect(0,0,++n*6,72);if(n===15){clearInterval(timer);rec.stop();stream.getTracks().forEach(t=>t.stop())}},100);
                        })()");
                        await WaitFor(core,"!!window.testWebM");
                        File.WriteAllBytes(path,Convert.FromBase64String(form.json.Deserialize<string>(await core.ExecuteScriptAsync("window.testWebM"))));
                        var clip=form.Records().Single();clip.seconds=clip.duration=0;form.SaveRecord(clip);form.RenderLibrary();
                        Check(form.TravelProblem(clip)=="File size changed","travel check detects truncated downloads");
                        clip.size=new FileInfo(path).Length;form.SaveRecord(clip);
                        Shelf(form,"Travel mode");
                        await Until(()=>!form.working && form.travelResults.ContainsKey(clip.id),"travel check completed");
                        Check(form.travelResults[clip.id]=="Video ready" && form.Records().Single().seconds==0,"travel check decodes video without changing progress");
                        clip.item="episode:9";form.SaveRecord(clip);form.RenderLibrary();
                        Shelf(form,"Play");
                        await Until(()=>form.localView!=null&&form.localView.CoreWebView2!=null,"local video document");
                        await WaitFor(form.localView.CoreWebView2,"document.querySelector('video')?.videoWidth===128");
                        Check(true,"WebView2 decodes a downloaded VP8 video");
                        form.Shortcut(Keys.Control|Keys.Shift|Keys.I);
                        await Until(()=>form.stats.Visible && form.stats.Text.Contains("128 × 72") && form.stats.Text.Contains("buffered"),"live playback statistics for local video");
                        form.ToggleStats();
                        Check(form.Shortcut(Keys.Control|Keys.M) && form.TopMost && !form.caption.Visible &&
                            form.localView.Bounds==form.ClientRectangle,"offline mini player fills the window");
                        form.StartEpisodes(1,false);
                        await form.localView.ExecuteScriptAsync("v.muted=true;v.play()");
                        await Until(()=>form.localView==null && !form.sleepTimer.Enabled && !form.working,"offline episode ends the sleep timer");
                        Check(!form.TopMost && !form.mini,"offline player restores window on exit");
                        File.WriteAllBytes(path,original);
                        form.SaveRecord(completedRecord);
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
                        await core.ExecuteScriptAsync("document.querySelector('.fr-plan-open').click();document.querySelector('.fr-plan-pick').click()");
                        await WaitFor(core,"document.querySelector('.fr-editor').innerText.includes('Library film')");
                        Check(await core.ExecuteScriptAsync(@"(()=>{
                            const editor=document.querySelector('.fr-editor'),text=editor.innerText;
                            const ok=text.includes('Library film')&&text.includes('Film 1')&&!text.includes('Seen film')&&text.includes('from your library');
                            editor.close();return ok;
                        })()")=="true","Tonight's pick covers the library and hides watched films");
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
                        await MomentsPlayback(form);
                        await core.ExecuteScriptAsync("history.pushState({},null,'/watch/episode:11')");
                        await Until(()=>form.watchPage!=null,"episode sleep fixture");
                        form.StartEpisodes(1,false);
                        await core.ExecuteScriptAsync("history.pushState({},null,'/watch/episode:12')");
                        await Until(()=>!form.sleepTimer.Enabled && form.watchPage==null,"episode timer stops Next Up");
                        await RouteTests(form,listener);
                        form.address.Text=url;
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
                        // The process ends right after the window closes, so nothing may be left to send.
                        var lampListener=new TcpListener(IPAddress.Loopback,0);lampListener.Start();
                        string lampRequest="";
                        var lampAnswer=Task.Run(()=>{try{using(var client=lampListener.AcceptTcpClient())lampRequest=ReadLamp(client);}catch(SocketException){}});
                        form.lightAddress="http://"+lampListener.LocalEndpoint+"/json/state";form.restoreLight="{\"on\":true,\"bri\":172}";
                        form.StartSleep(TimeSpan.Zero,true);
                        form.SleepTick(null,EventArgs.Empty);
                        var restored=lampRequest;lampListener.Stop();
                        Check(form.IsDisposed,"sleep closes Furrow");
                        Check(restored.Contains("172"),"the lamp is restored before Furrow ends: "+restored.Length);
                        Console.WriteLine("PASS end-to-end complete");
                        result = 0;
                    }
                    catch (Exception e) { Console.Error.WriteLine(e + " " + form.status.Text+" "+(form.transferStatus==null?"":form.transferStatus.Text)+" window="+form.WindowState+" visible="+form.Visible+" working="+form.working+" measuring="+form.measuringRoutes+" signed out="+form.routeSignIn); }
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

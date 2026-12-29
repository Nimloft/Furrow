using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Furrow.SiloDev
{
    // Several addresses can reach one Silo server. When a stream keeps buffering, try each
    // in turn, then a lower quality. Routes.js makes every change before playback starts.
    // Speed tests cost the server real data, so they run only when someone asks.
    internal sealed partial class Furrow
    {
        internal sealed class RouteSpeed
        {
            public string serverId {get;set;}
            public string profile {get;set;}
            public int kbps {get;set;}
            public int target {get;set;}
            public int ms {get;set;}
            public string error {get;set;}
            // Why there is no speed, when the address itself works.
            public string note {get;set;}
        }
        sealed class CarriedMoments
        {
            public string home {get;set;}
            public string profile {get;set;}
            public string data {get;set;}
        }
        static readonly string[] OmegaHosts={"silo.ompremium.cc","silo.cdn.ompremium.cc","silocdn2.ompremium.cc"};
        static readonly TimeSpan RouteAge=TimeSpan.FromHours(12);

        // The address in use before playback moved. Null while Furrow is on it.
        Uri homeServer;
        Uri Home {get{return homeServer??server;}}
        Uri bestRoute;
        string routeOffer,routeProfile,measuredFor,routePage;
        bool measuringRoutes,routeTest,routeStarted,routeLeaving,downloadsAtHome;
        ulong routeNavigation;
        int routeTicket;
        DateTime measuredRoutes;
        readonly Dictionary<string,RouteSpeed> routeSpeeds=new Dictionary<string,RouteSpeed>();
        readonly Dictionary<string,DateTime> routeAvoid=new Dictionary<string,DateTime>();
        List<CarriedMoments> carried=new List<CarriedMoments>();
        CarriedMoments visit;
        string CarriedFile {get{return Path.Combine(home,"route-moments.json");}}

        List<Uri> RouteAddresses(){
            var list=new List<Uri>();
            if(!desktopPrefs.fastRoute || Home==null || desktopPrefs.routes==null || !desktopPrefs.routes.Contains(Home.AbsoluteUri))return list;
            foreach(var entry in desktopPrefs.routes){
                var uri=ParseServer(entry);
                // Never move a secure session to an unencrypted address.
                if(uri!=null && !SameOrigin(Home,uri) && (uri.Scheme=="https" || Home.Scheme=="http"))list.Add(uri);
            }
            return list.Take(4).ToList();
        }
        void SetRoute(string entry,bool on){
            var list=desktopPrefs.routes??new List<string>();
            list.Remove(entry);
            if(on){list.Add(entry);if(!list.Contains(Home.AbsoluteUri))list.Add(Home.AbsoluteUri);}
            desktopPrefs.routes=list.Take(20).ToList();
            ForgetRoutes();
        }
        void ForgetRoutes(){
            measuredRoutes=DateTime.MinValue;measuredFor=null;bestRoute=null;routesTested=false;
            routeSpeeds.Clear();routeAvoid.Clear();
        }

        // Speeds above the highest bitrate Silo would send make no difference.
        // Leaving the usual address has a cost, so a small gain is ignored.
        internal static Uri FastestRoute(RouteSpeed current,IEnumerable<KeyValuePair<Uri,RouteSpeed>> others){
            if(current==null || current.error!=null || current.kbps<=0 || string.IsNullOrEmpty(current.profile))return null;
            Func<RouteSpeed,int> useful=x=>current.target>0?Math.Min(x.kbps,current.target):x.kbps;
            var best=others.Where(x=>x.Value!=null && x.Value.error==null && x.Value.kbps>0 &&
                    x.Value.profile==current.profile && x.Value.serverId==current.serverId)
                .OrderByDescending(x=>useful(x.Value)).ThenBy(x=>x.Value.ms).FirstOrDefault();
            return best.Key!=null && useful(best.Value)>=useful(current)*1.2?best.Key:null;
        }
        // Rules come before speed. An address to avoid is used only when nothing else works.
        internal static Uri ChooseRoute(Uri usual,RouteSpeed current,List<KeyValuePair<Uri,RouteSpeed>> others,Func<Uri,string> rule,bool busy,bool leave){
            if(current==null || current.error!=null || string.IsNullOrEmpty(current.profile) || rule(usual)=="always")return null;
            others=others.Where(x=>x.Value!=null && x.Value.error==null && x.Value.profile==current.profile && x.Value.serverId==current.serverId).ToList();
            var pinned=others.FirstOrDefault(x=>rule(x.Key)=="always").Key;
            if(pinned!=null)return pinned;
            others=others.Where(x=>!(busy && rule(x.Key)=="busy")).ToList();
            if(leave || (busy && rule(usual)=="busy"))
                return others.OrderByDescending(x=>x.Value.kbps).ThenBy(x=>x.Value.ms).Select(x=>x.Key).FirstOrDefault();
            return FastestRoute(current,others);
        }
        string RouteRule(Uri uri){
            string rule;
            return desktopPrefs.routeRules!=null && desktopPrefs.routeRules.TryGetValue(uri.AbsoluteUri,out rule)?rule:null;
        }
        void SetRouteRule(Uri uri,string rule){
            var rules=desktopPrefs.routeRules??new Dictionary<string,string>();
            if(rule=="always")foreach(var key in rules.Where(x=>x.Value=="always").Select(x=>x.Key).ToList())rules.Remove(key);
            rules.Remove(uri.AbsoluteUri);
            if(rule!=null)rules[uri.AbsoluteUri]=rule;
            if(rule=="busy" && desktopPrefs.busyStart==desktopPrefs.busyEnd){desktopPrefs.busyStart=18;desktopPrefs.busyEnd=23;}
            desktopPrefs.routeRules=rules;
        }
        bool BusyHour(int hour){return desktopPrefs.busyStart!=desktopPrefs.busyEnd && InWindow(desktopPrefs.busyStart,desktopPrefs.busyEnd,hour);}
        bool Avoided(Uri uri){
            DateTime until;
            return routeAvoid.TryGetValue(uri.AbsoluteUri,out until) && until>DateTime.UtcNow;
        }
        List<KeyValuePair<Uri,RouteSpeed>> UsableRoutes(){
            return RouteAddresses().Where(x=>routeSpeeds.ContainsKey(x.AbsoluteUri) && !Avoided(x))
                .Select(x=>new KeyValuePair<Uri,RouteSpeed>(x,routeSpeeds[x.AbsoluteUri])).ToList();
        }

        sealed class SpeedSample {
            public string address {get;set;}
            public DateTime at {get;set;}
            public int kbps {get;set;}
        }
        List<SpeedSample> speedHistory;
        string HistoryFile {get{return Path.Combine(home,"route-history.json");}}
        List<SpeedSample> SpeedHistory {get{
            if(speedHistory!=null)return speedHistory;
            try{if(File.Exists(HistoryFile))speedHistory=json.Deserialize<List<SpeedSample>>(File.ReadAllText(HistoryFile));}
            catch(Exception e){Log("Speed history: "+e.Message);}
            return speedHistory=(speedHistory??new List<SpeedSample>()).Where(x=>x!=null && x.address!=null && x.kbps>0).ToList();
        }}
        void RememberSpeeds(){
            var list=SpeedHistory;
            foreach(var pair in routeSpeeds.Where(x=>x.Value.error==null && x.Value.kbps>0))
                list.Add(new SpeedSample{address=pair.Key,at=DateTime.UtcNow,kbps=pair.Value.kbps});
            if(list.Count>400)list.RemoveRange(0,list.Count-400);
            try{SaveJson(HistoryFile,list);}
            catch(IOException e){Log("Speed history: "+e.Message);}catch(UnauthorizedAccessException e){Log("Speed history: "+e.Message);}
        }
        static string Mbps(int kbps){return (kbps/1000.0).ToString(kbps<10000?"0.0":"0");}
        string RouteHistory(Uri uri){
            var rows=SpeedHistory.Where(x=>x.address==uri.AbsoluteUri).OrderByDescending(x=>x.at).Take(30).ToList();
            if(rows.Count==0)return "none yet";
            var sorted=rows.Select(x=>x.kbps).OrderBy(x=>x).ToList();
            return string.Join(", ",rows.Take(4).Select(x=>Mbps(x.kbps)+" ("+x.at.ToLocalTime().ToString(x.at.ToLocalTime().Date==DateTime.Today?"HH:mm":"d MMM HH:mm")+")"))+
                "   ·   typical "+Mbps(sorted[sorted.Count/2])+", lowest "+Mbps(sorted[0])+" Mbps";
        }

        // Older servers have no speed test. Use the last Omega comparison for a day.
        internal static Dictionary<string,int> SavedRouteSpeeds(string entry,DateTime now){
            var result=new Dictionary<string,int>();
            var parts=(entry??"").Split(new[]{"    "},StringSplitOptions.RemoveEmptyEntries);
            DateTime when;
            if(parts.Length!=3 || !DateTime.TryParse(parts[0],System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal|System.Globalization.DateTimeStyles.AssumeUniversal,out when) ||
                now-when>TimeSpan.FromDays(1))return result;
            var values=parts[2].Replace(" Mbps","").Split('/');
            if(values.Length!=OmegaHosts.Length)return result;
            for(int i=0;i<values.Length;i++){
                double mbps;
                if(double.TryParse(values[i].Trim(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out mbps) && mbps>0 && mbps<100000)
                    result[OmegaHosts[i]]=(int)(mbps*1000);
            }
            return result;
        }
        void FillSavedSpeeds(){
            if(routeSpeeds.Values.Any(x=>x.kbps>0))return;
            string entry=null;
            try{if(File.Exists(routesFile))entry=File.ReadLines(routesFile).FirstOrDefault();}
            catch(IOException){}catch(UnauthorizedAccessException){}
            var saved=SavedRouteSpeeds(entry,DateTime.UtcNow);
            foreach(var pair in routeSpeeds){
                int kbps;
                if(pair.Value.error==null && saved.TryGetValue(new Uri(pair.Key).Host,out kbps))pair.Value.kbps=kbps;
            }
        }
        string RouteStatus(Uri uri){
            RouteSpeed speed,current;
            if(routeTest){
                // Show each result as soon as it is in.
                if(routeSignIn)return "Sign in to Silo and choose your profile first";
                if(routeProgress==null)return RoutesBusy()?"Waiting for playback or a transfer to finish":"Testing…";
                if(!routeProgress.TryGetValue(uri.AbsoluteUri,out speed))return "Testing…";
                return speed.error??(speed.kbps>0?Mbps(speed.kbps)+" Mbps":speed.note??"This server has no speed test");
            }
            if(!routeSpeeds.TryGetValue(uri.AbsoluteUri,out speed))return measuringRoutes?"Checking…":"Not checked yet";
            if(speed.error!=null)return speed.error;
            if(!SameOrigin(uri,Home) && routeSpeeds.TryGetValue(Home.AbsoluteUri,out current) && current.error==null){
                if(speed.serverId!=current.serverId)return "A different Silo server";
                if(speed.profile!=current.profile)return "Another profile is selected there";
            }
            if(Avoided(uri))return "Had trouble there. Trying again later";
            return speed.kbps>0?Mbps(speed.kbps)+" Mbps":speed.note??(routesTested?"This server has no speed test":"Ready");
        }

        bool routesTested,routeSignIn;
        Dictionary<string,RouteSpeed> routeProgress;
        bool RoutesBusy(){
            return IsDisposed || working || relocating || homeServer!=null || localView!=null || omegaPanel!=null ||
                // Playback can start before the first check. It needs the addresses if it buffers.
                watchPage!=null && (routeTest || measuredRoutes!=DateTime.MinValue) || setup.Visible || !WebAvailable || web.CoreWebView2==null || PartyRoute(web.CoreWebView2.Source);
        }
        // Learn which addresses reach the same server with the same profile. Add speeds on request.
        async Task MeasureRoutes(bool test){
            if(measuringRoutes || RoutesBusy())return;
            measuringRoutes=true;
            var from=server;
            try{
                var addresses=RouteAddresses();
                var scope=await SafeScope();
                if(addresses.Count==0 || scope=="" || RoutesBusy())return;
                var found=new Dictionary<string,RouteSpeed>();
                if(test)routeProgress=found;
                // One at a time, so the tests do not share the connection.
                found[from.AbsoluteUri]=await Measure(()=>AskPage(web,scope,"speed",new {test}));
                foreach(var uri in addresses){
                    if(RoutesBusy() || server!=from)return;
                    var target=uri;
                    found[uri.AbsoluteUri]=await Measure(()=>MeasureThere(target,test));
                }
                if(RoutesBusy() || server!=from || scope!=await SafeScope())return;
                foreach(var pair in found){
                    RouteSpeed before;
                    if(!test && pair.Value.error==null && routeSpeeds.TryGetValue(pair.Key,out before) && before.error==null){
                        pair.Value.kbps=before.kbps;pair.Value.target=before.target;pair.Value.ms=before.ms;pair.Value.note=before.note;
                    }
                }
                routeSpeeds.Clear();
                foreach(var pair in found)routeSpeeds[pair.Key]=pair.Value;
                if(test){routesTested=true;RememberSpeeds();}
                FillSavedSpeeds();
                measuredRoutes=DateTime.UtcNow;measuredFor=scope;
                PickRoute();
                Log((test?"Routes measured: ":"Routes checked: ")+string.Join(", ",routeSpeeds.Values.Select(x=>x.error??x.kbps+" kbps, "+x.ms+" ms"+(x.note==null?"":" ("+x.note+")")))+
                    (bestRoute==null?". Staying on this address.":". Another address is faster."));
            }catch(InvalidOperationException){}
            finally{measuringRoutes=false;routeProgress=null;}
        }
        void PickRoute(){
            RouteSpeed current;
            bestRoute=null;
            if(Home==null || !routeSpeeds.TryGetValue(Home.AbsoluteUri,out current))return;
            routeProfile=current.profile;
            bestRoute=ChooseRoute(Home,current,UsableRoutes(),RouteRule,BusyHour(DateTime.Now.Hour),Avoided(Home));
        }
        async Task<RouteSpeed> Measure(Func<Task<string>> ask){
            try{return json.Deserialize<RouteSpeed>(await ask());}
            catch(Exception e){return new RouteSpeed{error=e is TimeoutException?e.Message:"Could not measure. "+e.Message};}
        }
        Task<string> MeasureThere(Uri uri,bool test){
            return UseRoute(uri,RoutesBusy,(view,scope)=>AskPage(view,scope,"speed",new {test},RoutesBusy),test);
        }
        // Silo's own page signs in with the session saved for that address.
        async Task<T> UseRoute<T>(Uri uri,Func<bool> stop,Func<WebView2,string,Task<T>> job,bool test=false){
            using(var view=new WebView2{Size=new Size(1,1),Location=new Point(0,0),TabStop=false,DefaultBackgroundColor=BackColor}){
                Controls.Add(view);view.SendToBack();
                await view.EnsureCoreWebView2Async(web.CoreWebView2.Environment);
                if(stop())throw new TimeoutException("Not measured yet");
                var core=view.CoreWebView2;
                core.IsMuted=true;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.IsWebMessageEnabled=false;
                core.Settings.AreDefaultScriptDialogsEnabled=false;
                core.ScriptDialogOpening+=(s,e)=>{};
                core.NewWindowRequested+=(s,e)=>e.Handled=true;
                core.DownloadStarting+=(s,e)=>e.Cancel=true;
                core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.NavigationStarting+=(s,e)=>e.Cancel=!SameOrigin(uri,new Uri(e.Uri));
                bool failed=false;
                core.NavigationCompleted+=(s,e)=>{if(!e.IsSuccess && e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled)failed=true;};
                IdentifyClient(core,()=>uri);
                // Opening Silo here must not start its own automatic speed test.
                if(!test){
                    core.AddWebResourceRequestedFilter("*/playback/bandwidth-probe*",CoreWebView2WebResourceContext.All);
                    core.WebResourceRequested+=(s,e)=>{
                        if(e.Request.Uri.Contains("/playback/bandwidth-probe"))e.Response=core.Environment.CreateWebResourceResponse(null,204,"No Content","");
                    };
                }
                await core.AddScriptToExecuteOnDocumentCreatedAsync(Resource("Offline",false));
                core.Navigate(uri.AbsoluteUri);
                var end=DateTime.UtcNow.AddSeconds(25);
                while(DateTime.UtcNow<end){
                    await Task.Delay(200);
                    if(stop())throw new TimeoutException("Not measured yet");
                    if(failed)throw new TimeoutException("Could not connect");
                    var scope=json.Deserialize<string>(await core.ExecuteScriptAsync("window.frOffline?.scope()||''"))??"";
                    if(scope!="")return await job(view,scope);
                }
                throw new TimeoutException("Connect there once to sign in and choose your profile");
            }
        }

        // When a stream keeps running dry: Direct, CDN, CDN 2, then 1080p, then a lower bitrate.
        // Playback stays on whatever works. Silo can still go lower after that.
        Button stallNotice;
        Uri routeTarget;
        DateTime stallUntil;
        internal string RouteName(Uri uri){
            int n=Array.IndexOf(OmegaHosts,uri.Host.ToLowerInvariant());
            return n<0?uri.Host:new[]{"Direct","CDN","CDN 2"}[n];
        }
        // The usual address first, then the others as listed. Omega has its own order.
        internal static List<Uri> AfterRoute(Uri now,IEnumerable<Uri> all){
            var ring=all.OrderBy(x=>{int n=Array.IndexOf(OmegaHosts,x.Host.ToLowerInvariant());return n<0?OmegaHosts.Length:n;}).ToList();
            int at=ring.FindIndex(x=>SameOrigin(now,x));
            return ring.Skip(at+1).Concat(ring.Take(Math.Max(0,at))).ToList();
        }
        List<Uri> StallRoutes(){
            RouteSpeed current;
            if(!routeSpeeds.TryGetValue(Home.AbsoluteUri,out current) || current.error!=null || string.IsNullOrEmpty(current.profile))return new List<Uri>();
            // Rules still apply, apart from pinning: that address is the one having trouble.
            bool busy=BusyHour(DateTime.Now.Hour);
            return AfterRoute(server,new[]{Home}.Concat(RouteAddresses())).Where(x=>{
                RouteSpeed there;
                return !Avoided(x) && routeSpeeds.TryGetValue(x.AbsoluteUri,out there) && there.error==null &&
                    there.profile==current.profile && there.serverId==current.serverId && !(busy && RouteRule(x)=="busy");
            }).ToList();
        }
        // A small public request, so playback never leaves for an address that is down.
        static async Task<bool> Answers(Uri uri){
            try{
                System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
                using(var client=new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(4)})
                using(var reply=await client.GetAsync(new Uri(uri,"api/v2/system/identity"),System.Net.Http.HttpCompletionOption.ResponseHeadersRead))
                    return (int)reply.StatusCode<500;
            }catch(System.Net.Http.HttpRequestException){return false;}
            catch(TaskCanceledException){return false;}
        }
        void ShowStallNotice(string text){
            if(stallNotice==null){
                stallNotice=ShelfButton("",()=>stallNotice.Hide(),true);
                stallNotice.AutoSize=false;stallNotice.Visible=false;Controls.Add(stallNotice);
            }
            StyleAction(stallNotice,true);
            stallNotice.Text="Playback kept buffering   ·   "+text;
            stallNotice.Size=new Size(Math.Min(ClientSize.Width-24,TextRenderer.MeasureText(stallNotice.Text,stallNotice.Font).Width+44),40);
            stallNotice.Location=new Point((ClientSize.Width-stallNotice.Width)/2,(caption.Visible?caption.Bottom:0)+14);
            stallUntil=DateTime.UtcNow.AddSeconds(8);
            stallNotice.Show();stallNotice.BringToFront();
        }
        async Task CheckStall(){
            if(stallNotice!=null && stallNotice.Visible && (watchPage==null || localView!=null || DateTime.UtcNow>stallUntil))stallNotice.Hide();
            if(!desktopPrefs.fastRoute || watchPage==null || localView!=null || working || relocating || !SameOrigin(server,new Uri(web.CoreWebView2.Source)))return;
            if(await web.ExecuteScriptAsync("window.frRoutes?.stalled()===true")!="true" || IsDisposed || watchPage==null)return;
            if(measuredRoutes==DateTime.MinValue && RouteAddresses().Count>0){
                // Addresses come before quality, so wait for the first check.
                await web.ExecuteScriptAsync("window.frRoutes?.pass(false)");return;
            }
            var item=CurrentItem();var from=server;
            var others=StallRoutes();
            var ready=await Task.WhenAll(others.Concat(new[]{from}).Select(x=>Answers(x)));
            if(IsDisposed || watchPage==null || server!=from || CurrentItem()!=item)return;
            // A download runs in this page. One that started meanwhile must not be cut off.
            if(working || relocating){await web.ExecuteScriptAsync("window.frRoutes?.pass(false)");return;}
            for(int i=0;i<others.Count;i++)if(ready[i] && await MoveStalled(others[i]))return;
            if(IsDisposed || watchPage==null || server!=from || CurrentItem()!=item || working || relocating)return;
            if(!ready.Last()){
                Log("Playback stopped because the address does not answer. Waiting for it.");
                await web.ExecuteScriptAsync("window.frRoutes?.pass(false)");return;
            }
            var lower=json.Deserialize<string>(await web.ExecuteScriptAsync("window.frRoutes?.lower()||''"));
            if(!string.IsNullOrEmpty(lower)){
                Log("Playback keeps buffering. Lowered to "+lower+".");
                ShowStallNotice("Now "+lower);return;
            }
            Log("Playback keeps buffering. Nothing else to try.");
            await web.ExecuteScriptAsync("window.frRoutes?.pass(true)");
        }
        async Task<bool> MoveStalled(Uri target){
            var from=server;
            await CarryMoments();
            if(IsDisposed || watchPage==null || server!=from || working || relocating)return false;
            routeTarget=target;
            var moved=await web.ExecuteScriptAsync("window.frRoutes?.move("+json.Serialize(new {root=target.AbsoluteUri,home=from.AbsolutePath})+")===true");
            if(moved!="true"){routeTarget=null;return false;}
            routeAvoid[from.AbsoluteUri]=DateTime.UtcNow.AddMinutes(30);
            PickRoute();
            Log("Playback keeps buffering. Moved to another address.");
            ShowStallNotice("Now on "+RouteName(target));
            return true;
        }

        async Task RouteTick(){
            if(IsDisposed || !WebAvailable || web.CoreWebView2==null)return;
            try{
                await CheckStall();
                if(homeServer!=null){await CarryMoments();return;}
                await DeliverMoments();
                if(downloadsAtHome && await SafeScope()!=""){downloadsAtHome=false;ShowDownloads();}
                if(!desktopPrefs.fastRoute && routeOffer==null)return;
                var scope=await SafeScope();
                if(IsDisposed || homeServer!=null)return;
                routeSignIn=scope=="";
                if(scope!="" && measuredFor!=null && scope!=measuredFor)ForgetRoutes();
                var age=DateTime.UtcNow-measuredRoutes;
                // A stale speed no longer counts. Rules can follow the clock.
                if(measuredRoutes!=DateTime.MinValue && age>RouteAge)ForgetRoutes();
                PickRoute();
                await OfferRoute();
                if(routeTest && (!desktopPrefs.fastRoute || restrictedNetwork()))routeTest=false;
                // Look again at an address that failed, such as one that still needs a sign-in.
                bool due=routeTest || measuredRoutes==DateTime.MinValue ||
                    (CurrentItem()!=null && age>TimeSpan.FromMinutes(10) && routeSpeeds.Values.Any(x=>x.error!=null));
                if(scope!="" && desktopPrefs.fastRoute && due && Visible && WindowState!=FormWindowState.Minimized){
                    // Wait before another attempt, whatever happens to this one.
                    var last=measuredRoutes;
                    if(DateTime.UtcNow<routeRetry)return;
                    routeRetry=DateTime.UtcNow.AddMinutes(1);
                    // Someone can ask for a speed test while the first check is running.
                    bool test=routeTest;
                    await MeasureRoutes(test);
                    if(measuredRoutes!=last){if(test)routeTest=false;await OfferRoute();}
                }
            }catch(InvalidOperationException){}
            catch(Exception e){Log("Routes: "+e.Message);}
        }
        DateTime routeRetry;
        async Task OfferRoute(){
            string offer=null;
            if(bestRoute!=null && !working && homeServer==null && RouteAddresses().Any(x=>x==bestRoute))
                offer=json.Serialize(new {root=bestRoute.AbsoluteUri,home=server.AbsolutePath,profile=routeProfile,
                    until=(long)(DateTime.UtcNow.AddMinutes(10)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds});
            // Repeat it: the page uses an offer once and a sign-out clears it.
            if(offer==null && routeOffer==null)return;
            if(watchPage!=null)return;
            routeOffer=offer;
            await web.ExecuteScriptAsync("window.frRoutes?.offer("+(offer??"null")+")");
        }

        // Decide on a navigation to an address other than the current one.
        bool MoveRoute(CoreWebView2NavigationStartingEventArgs e,Uri next){
            if(e.IsRedirected)return false;
            if(homeServer!=null && SameOrigin(homeServer,next)){
                server=homeServer;homeServer=null;routeTicket++;routeTarget=null;
                return true;
            }
            var goal=routeTarget??(homeServer==null?bestRoute:null);
            if(goal==null || working || relocating || !SameOrigin(goal,next) || !next.Fragment.StartsWith("#furrow-route=",StringComparison.Ordinal) ||
                ItemFromRoute(goal,next.AbsoluteUri)==null || !next.AbsolutePath.Contains("/watch/") || PartyRoute(next.GetLeftPart(UriPartial.Query)))return false;
            // Falling back keeps the chosen version and does not offer this address again.
            routePage=new Uri(HomeAddress(web.CoreWebView2.Source)).GetLeftPart(UriPartial.Query)+next.Fragment;
            if(homeServer==null){homeServer=server;visit=null;}
            server=goal;routeTarget=null;
            routeStarted=routeLeaving=false;routeNavigation=e.NavigationId;routeOffer=null;
            FollowRoute(++routeTicket);
            return true;
        }
        void RouteRefused(Uri next){
            if(homeServer==null)web.ExecuteScriptAsync("window.frRoutes?.refuse()");
            // Back can reach a page that played on another address. Show that title here instead.
            if(next.Fragment.Length>0 || Home==null || !RouteAddresses().Any(x=>SameOrigin(x,next)))return;
            var item=RouteAddresses().Where(x=>SameOrigin(x,next)).Select(x=>ItemFromRoute(x,next.AbsoluteUri)).FirstOrDefault();
            if(item!=null)BeginInvoke(new Action(()=>{if(!IsDisposed && WebAvailable)web.CoreWebView2.Navigate(new Uri(Home,HomePrefix+"item/"+Uri.EscapeDataString(item)).AbsoluteUri);}));
        }
        string HomePrefix {get{return Home.AbsolutePath.TrimEnd('/')+"/";}}
        // The same page on the usual address.
        string HomeAddress(string source){
            var page=new Uri(source);
            if(homeServer==null || !SameOrigin(server,page))return source;
            var prefix=server.AbsolutePath.TrimEnd('/')+"/";
            var path=page.AbsolutePath.StartsWith(prefix,StringComparison.Ordinal)?page.AbsolutePath.Substring(prefix.Length):"";
            return homeServer.GetLeftPart(UriPartial.Authority)+HomePrefix+path+page.Query;
        }
        async void FollowRoute(int ticket){
            var end=DateTime.UtcNow.AddSeconds(25);
            try{
                while(DateTime.UtcNow<end){
                    await Task.Delay(400);
                    if(IsDisposed || homeServer==null || ticket!=routeTicket || routeLeaving)return;
                    if(await RouteStarted())return;
                }
                if(!IsDisposed && homeServer!=null && ticket==routeTicket && !routeLeaving)RouteFailed("playback did not start");
            }catch(InvalidOperationException){}
        }
        async Task<bool> RouteStarted(){
            if(!routeStarted && WebAvailable && SameOrigin(server,new Uri(web.CoreWebView2.Source)) &&
                await web.ExecuteScriptAsync("window.frRoutes?.started()===true")=="true")routeStarted=true;
            return routeStarted;
        }
        // Play on the usual address, and leave this one alone for a while.
        void RouteFailed(string reason){
            if(homeServer==null || routeLeaving)return;
            Log("Route fallback: "+reason);
            routeLeaving=true;
            routeAvoid[server.AbsoluteUri]=DateTime.UtcNow.AddMinutes(30);
            bestRoute=null;
            web.CoreWebView2.Navigate(routePage);
        }
        // Silo left the player. Downloads, moments and Plan belong to the usual address.
        async void ReturnHome(string source){
            if(homeServer==null || routeLeaving)return;
            int ticket=routeTicket;
            try{
                bool played=PartyRoute(source) || await RouteStarted();
                if(IsDisposed || homeServer==null || ticket!=routeTicket || routeLeaving)return;
                if(!played){RouteFailed("the address asked for something else");return;}
                await CarryMoments();
                if(IsDisposed || homeServer==null || ticket!=routeTicket || routeLeaving)return;
                routeLeaving=true;
                await web.ExecuteScriptAsync("location.replace("+json.Serialize(HomeAddress(source))+")");
            }catch(InvalidOperationException){}
        }
        // Returns true when the result belonged to a route change and needs nothing more.
        bool RouteCompleted(CoreWebView2NavigationCompletedEventArgs e){
            if(homeServer==null)return false;
            if(e.NavigationId==routeNavigation && !e.IsSuccess && e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled &&
                SameOrigin(homeServer,new Uri(web.CoreWebView2.Source))){
                // The page gave up waiting and is playing on the usual address.
                routeAvoid[server.AbsoluteUri]=DateTime.UtcNow.AddMinutes(30);bestRoute=null;
                server=homeServer;homeServer=null;routeTicket++;
                return true;
            }
            if(e.IsSuccess || e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return false;
            RouteFailed(e.WebErrorStatus+" (HTTP "+e.HttpStatusCode+")");
            return true;
        }

        // Moments are stored per address. Bring back what was saved while playing elsewhere.
        async Task CarryMoments(){
            if(homeServer==null || !SameOrigin(server,new Uri(web.CoreWebView2.Source)))return;
            var root=homeServer.AbsoluteUri;
            var data=json.Deserialize<string>(await web.ExecuteScriptAsync("window.frMoments?.carry()||''"));
            if(string.IsNullOrEmpty(data) || (visit!=null && visit.data==data))return;
            if(visit==null)carried.Add(visit=new CarriedMoments{home=root,profile=routeProfile});
            visit.data=data;
            SaveCarried();
        }
        // A set stays saved until its own profile is open on the usual address.
        async Task DeliverMoments(){
            foreach(var sent in carried.Where(x=>x.home==server.AbsoluteUri).ToList()){
                var done=await web.ExecuteScriptAsync("window.frMoments?.adopt("+json.Serialize(sent.data)+","+json.Serialize(sent.profile??"")+")===true");
                if(done!="true")continue;
                carried.Remove(sent);SaveCarried();
                if(homeServer!=null)return;
            }
        }
        void SaveCarried(){
            try{if(carried.Count==0)File.Delete(CarriedFile);else SaveJson(CarriedFile,carried);}
            catch(IOException e){Log("Moments: "+e.Message);}catch(UnauthorizedAccessException e){Log("Moments: "+e.Message);}
        }
        void InstallRoutes(){
            try{if(File.Exists(CarriedFile))carried=json.Deserialize<List<CarriedMoments>>(File.ReadAllText(CarriedFile));}
            catch(Exception e){Log("Moments: "+e.Message);}
            carried=(carried??new List<CarriedMoments>()).Where(x=>x!=null && x.home!=null && x.data!=null).ToList();
            var timer=new Timer{Interval=2500};
            bool running=false;
            timer.Tick+=async delegate{
                if(running)return;
                running=true;
                try{await RouteTick();}finally{running=false;}
            };
            FormClosed+=delegate{timer.Dispose();};
            timer.Start();
        }
    }
}

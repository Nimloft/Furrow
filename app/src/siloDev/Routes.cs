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
    // Several addresses can reach one Silo server. Measure each with its own sign-in,
    // then play on the fastest. Routes.js makes the move before playback starts.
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
        }
        sealed class CarriedMoments
        {
            public string home {get;set;}
            public string profile {get;set;}
            public string data {get;set;}
        }
        static readonly string[] OmegaHosts={"silo.ompremium.cc","silo.cdn.ompremium.cc","silocdn2.ompremium.cc"};
        static readonly TimeSpan RouteAge=TimeSpan.FromMinutes(40);

        // The address in use before playback moved. Null while Furrow is on it.
        Uri homeServer;
        Uri Home {get{return homeServer??server;}}
        Uri bestRoute;
        string routeOffer,routeProfile,measuredFor,routePage;
        bool measuringRoutes,routeStarted,routeLeaving,downloadsAtHome;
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
            measuredRoutes=DateTime.MinValue;measuredFor=null;bestRoute=null;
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
            if(!routeSpeeds.TryGetValue(uri.AbsoluteUri,out speed))return measuringRoutes?"Measuring…":"Not measured yet";
            if(speed.error!=null)return speed.error;
            if(!SameOrigin(uri,Home) && routeSpeeds.TryGetValue(Home.AbsoluteUri,out current) && current.error==null){
                if(speed.serverId!=current.serverId)return "A different Silo server";
                if(speed.profile!=current.profile)return "Another profile is selected there";
            }
            if(Avoided(uri))return "Had trouble there. Trying again later";
            return speed.kbps>0?Mbps(speed.kbps)+" Mbps":"This server has no speed test";
        }

        bool RoutesBusy(){
            return IsDisposed || working || relocating || homeServer!=null || watchPage!=null || localView!=null || omegaPanel!=null ||
                setup.Visible || !WebAvailable || web.CoreWebView2==null || PartyRoute(web.CoreWebView2.Source);
        }
        async Task MeasureRoutes(){
            if(measuringRoutes || RoutesBusy())return;
            measuringRoutes=true;
            var from=server;
            try{
                var addresses=RouteAddresses();
                var scope=await SafeScope();
                if(addresses.Count==0 || scope=="" || RoutesBusy())return;
                var found=new Dictionary<string,RouteSpeed>();
                // One at a time, so the tests do not share the connection.
                found[from.AbsoluteUri]=await Measure(()=>AskPage(web,scope,"speed",new {}));
                foreach(var uri in addresses){
                    if(RoutesBusy() || server!=from)return;
                    var target=uri;
                    found[uri.AbsoluteUri]=await Measure(()=>MeasureThere(target));
                }
                if(RoutesBusy() || server!=from || scope!=await SafeScope())return;
                routeSpeeds.Clear();
                foreach(var pair in found)routeSpeeds[pair.Key]=pair.Value;
                RememberSpeeds();
                FillSavedSpeeds();
                measuredRoutes=DateTime.UtcNow;measuredFor=scope;
                PickRoute();
                Log("Routes measured: "+string.Join(", ",routeSpeeds.Values.Select(x=>x.error??x.kbps+" kbps, "+x.ms+" ms"))+
                    (bestRoute==null?". Staying on this address.":". Another address is faster."));
            }catch(InvalidOperationException){}
            finally{measuringRoutes=false;}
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
        Task<string> MeasureThere(Uri uri){
            return UseRoute(uri,RoutesBusy,(view,scope)=>AskPage(view,scope,"speed",new {},RoutesBusy));
        }
        // Silo's own page signs in with the session saved for that address.
        async Task<T> UseRoute<T>(Uri uri,Func<bool> stop,Func<WebView2,string,Task<T>> job){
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

        // A stream that keeps running dry can move to another address at the same position.
        Button stallOffer;
        Uri stallRoute,routeTarget;
        DateTime stallUntil;
        internal string RouteName(Uri uri){
            int n=Array.IndexOf(OmegaHosts,uri.Host.ToLowerInvariant());
            return n<0?uri.Host:new[]{"Direct","CDN","CDN 2"}[n];
        }
        Uri StallRoute(){
            RouteSpeed current;
            if(!desktopPrefs.fastRoute || working || relocating || watchPage==null || !routeSpeeds.TryGetValue(Home.AbsoluteUri,out current) || current.error!=null)return null;
            var others=UsableRoutes();
            if(homeServer!=null && !Avoided(Home))others.Add(new KeyValuePair<Uri,RouteSpeed>(Home,current));
            // Rules still apply, apart from pinning: that address is the one having trouble.
            bool busy=BusyHour(DateTime.Now.Hour);
            return others.Where(x=>!SameOrigin(server,x.Key) && x.Value.error==null && x.Value.profile==current.profile && x.Value.serverId==current.serverId &&
                !(busy && RouteRule(x.Key)=="busy")).OrderByDescending(x=>x.Value.kbps).ThenBy(x=>x.Value.ms).Select(x=>x.Key).FirstOrDefault();
        }
        async Task CheckStall(){
            if(stallOffer!=null && stallOffer.Visible && (watchPage==null || working || localView!=null || DateTime.UtcNow>stallUntil))stallOffer.Hide();
            if(!desktopPrefs.fastRoute || watchPage==null || localView!=null || !SameOrigin(server,new Uri(web.CoreWebView2.Source)))return;
            if(await web.ExecuteScriptAsync("window.frRoutes?.stalled()===true")!="true" || IsDisposed)return;
            stallRoute=StallRoute();
            Log("Playback keeps buffering. "+(stallRoute==null?"No other address is available.":"Offered another address."));
            if(stallRoute==null)return;
            if(stallOffer==null){
                stallOffer=ShelfButton("",MoveStalled,true);
                stallOffer.AutoSize=false;stallOffer.Visible=false;Controls.Add(stallOffer);
            }
            StyleAction(stallOffer,true);
            stallOffer.Text="Playback keeps buffering   ·   Try "+RouteName(stallRoute);
            stallOffer.Size=new Size(Math.Min(ClientSize.Width-24,TextRenderer.MeasureText(stallOffer.Text,stallOffer.Font).Width+44),40);
            stallOffer.Location=new Point((ClientSize.Width-stallOffer.Width)/2,(caption.Visible?caption.Bottom:0)+14);
            stallUntil=DateTime.UtcNow.AddSeconds(30);
            stallOffer.Show();stallOffer.BringToFront();
        }
        async void MoveStalled(){
            stallOffer.Hide();
            var target=stallRoute;
            if(target==null || watchPage==null || working || SameOrigin(server,target))return;
            try{
                await CarryMoments();
                if(IsDisposed || watchPage==null)return;
                routeAvoid[server.AbsoluteUri]=DateTime.UtcNow.AddMinutes(30);
                PickRoute();
                routeTarget=target;
                var moved=await web.ExecuteScriptAsync("window.frRoutes?.move("+json.Serialize(new {root=target.AbsoluteUri,home=server.AbsolutePath})+")===true");
                if(moved!="true")routeTarget=null;
                if(web.CanFocus)web.Focus();
            }catch(InvalidOperationException){routeTarget=null;}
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
                if(scope!="" && measuredFor!=null && scope!=measuredFor)ForgetRoutes();
                var age=DateTime.UtcNow-measuredRoutes;
                // Rules can follow the clock. A stale speed no longer counts.
                PickRoute();
                if(age>RouteAge)bestRoute=null;
                await OfferRoute();
                // A test uses real data. Repeat it only while someone is choosing a title.
                bool due=measuredRoutes==DateTime.MinValue || (CurrentItem()!=null && age>TimeSpan.FromMinutes(10));
                if(scope!="" && desktopPrefs.fastRoute && due && Visible && WindowState!=FormWindowState.Minimized && !restrictedNetwork()){
                    // Wait before another attempt, whatever happens to this one.
                    var last=measuredRoutes;
                    if(DateTime.UtcNow<routeRetry)return;
                    routeRetry=DateTime.UtcNow.AddMinutes(1);
                    await MeasureRoutes();
                    if(measuredRoutes!=last)await OfferRoute();
                }
            }catch(InvalidOperationException){}
            catch(Exception e){Log("Routes: "+e.Message);}
        }
        DateTime routeRetry;
        async Task OfferRoute(){
            string offer=null;
            if(bestRoute!=null && !working && homeServer==null && RouteAddresses().Any(x=>x==bestRoute))
                offer=json.Serialize(new {root=bestRoute.AbsoluteUri,home=server.AbsolutePath,profile=routeProfile,
                    until=(long)(measuredRoutes.Add(RouteAge)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds});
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

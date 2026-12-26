using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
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
                return image ? "'data:" + (name.EndsWith("Logo")?"image/svg+xml":"image/png") + ";base64," + Convert.ToBase64String(bytes.ToArray()) + "'" :
                    System.Text.Encoding.UTF8.GetString(bytes.ToArray());
            }
        }

        static string Overlay(bool omega)
        {
            return "(" + Resource("Overlay", false) + ")(" + (omega ? "true" : "false") + "," +
                Resource("Logo", true) + "," + Resource("CompactLogo",true) + ")";
        }

        void IdentifyClient(CoreWebView2 core,Func<Uri> root){
            foreach(var kind in new[]{CoreWebView2WebResourceContext.Fetch,CoreWebView2WebResourceContext.XmlHttpRequest})
                core.AddWebResourceRequestedFilter("*/api/v*/*",kind,CoreWebView2WebResourceRequestSourceKinds.Document);
            core.WebResourceRequested+=(sender,e)=>{
                Uri target;
                if(!Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out target) || !SameOrigin(root(),target) ||
                    !(target.AbsolutePath.Contains("/api/v2/") || target.AbsolutePath.Contains("/api/v1/")))return;
                var headers=e.Request.Headers;
                headers.SetHeader("X-Silo-Device-Name","Furrow");
                headers.SetHeader("X-Silo-Device-Platform","windows");
                headers.SetHeader("X-Silo-Client","Furrow");
                headers.SetHeader("X-Silo-Client-Version",BuildVersion.ToString(3));
            };
        }
        async System.Threading.Tasks.Task InstallIntegration(CoreWebView2 core)
        {
            // Use Silo's device metadata contract. Keep the web client's device
            // ID and settings family, including when switching profiles.
            IdentifyClient(core,()=>server);
            InstallHome(core);
            // Run the shell synchronously at DOM readiness, before the first frame
            // of a client-rendered library. The route-specific overlay stays separate.
            await core.AddScriptToExecuteOnDocumentCreatedAsync(
                "if(window===top && /^https?:$/.test(location.protocol))document.addEventListener('DOMContentLoaded',()=>{\n"+
                "window.frHookList="+Resource("HookList",false)+";\nwindow.frHookLabels="+Resource("HookLabels",false)+";\n"+Resource("Hooks",false)+"\n"+
                Resource("Home",false)+"\n"+Resource("Controls",false)+"\n"+Resource("Night",false)+"\n"+Resource("Moments",false)+"\n"+Resource("Panels",false)+"\n},{once:true})");
            string overlay=null;
            bool forOmega=false;
            core.DOMContentLoaded += async delegate {
                if (server == null || !SameOrigin(server, new Uri(core.Source))) return;
                try {
                    if(overlay==null || forOmega!=Omega(server)){
                        forOmega=Omega(server);
                        overlay=Overlay(forOmega);
                    }
                    await core.ExecuteScriptAsync(overlay);
                }catch (InvalidOperationException) { }
            };
            core.NavigationStarting+=delegate{
                if(surface!=null && surface==downloadPanel)CloseDownloads();
                if(surface!=null && surface==omegaPanel)CloseOmega();
            };
            core.NewWindowRequested += (s, e) => {
                e.Handled = true;
                if(e.IsUserInitiated && SameOrigin(server,new Uri(core.Source))){
                    Uri link;
                    Button action;
                    if(Uri.TryCreate(e.Uri,UriKind.Absolute,out link) && SameOrigin(server,link) && link.Fragment=="#furrow-settings"){
                        BeginInvoke(new Action(ShowFurrowSettings));return;
                    }
                    if(Uri.TryCreate(e.Uri,UriKind.Absolute,out link) && SameOrigin(server,link) &&
                        surface!=null && localView==null && actions.TryGetValue(link.Fragment,out action)){
                        BeginInvoke(new Action(()=>{
                            if(!action.IsDisposed && action.Visible && action.Enabled && actions.ContainsKey(link.Fragment))
                                action.PerformClick();
                        }));
                        return;
                    }
                    if(Uri.TryCreate(e.Uri,UriKind.Absolute,out link) && SameOrigin(server,link) && link.Fragment=="#furrow-downloads"){
                        BeginInvoke(new Action(ShowDownloads));return;
                    }
                }
                if (e.IsUserInitiated && e.Uri == OmegaTest && Omega(server) &&
                    SameOrigin(server, new Uri(core.Source))) BeginInvoke(new Action(OpenOmega));
            };
            ObservePlayer(core);
        }

        // Render inside the current Silo document. Keep native controls as
        // the offline fallback and the single authority for available actions.
        Panel surface;
        readonly Dictionary<string,Button> actions=new Dictionary<string,Button>();
        object PanelAction(Button button){
            if(!button.Visible || !button.Enabled)return null;
            string id=button.Tag as string;
            if(id==null)button.Tag=id="#fr-"+Guid.NewGuid().ToString("N");
            actions.Add(id,button);
            return new {id,label=button.Text,primary=button.BackColor==RGB(Palette.Primary)};
        }
        async void PaintSurface(Panel panel,object model){
            if(!web.Visible || web.CoreWebView2==null || panel.IsDisposed || setup.Visible)return;
            var core=web.CoreWebView2;
            if(!SameOrigin(server,new Uri(core.Source)))return;
            surface=panel;
            try{
                var result=await core.ExecuteScriptAsync("window.frPanel?.("+json.Serialize(model)+")");
                if(panel!=surface || panel.IsDisposed || localView!=null || setup.Visible)return;
                if(result!="true"){panel.BringToFront();return;}
                if(Controls.GetChildIndex(web)>Controls.GetChildIndex(panel)){
                    web.BringToFront();web.Focus();
                }
            }catch(InvalidOperationException){if(!panel.IsDisposed)panel.BringToFront();}
        }
        void ClearSurface(Panel panel){
            if(panel==null || surface!=panel)return;
            surface=null;actions.Clear();
            if(!web.IsDisposed && web.CoreWebView2!=null)web.ExecuteScriptAsync("window.frPanel?.(null)");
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
            if(owner!=this)owner.Close();
            RouteChoice(next);
        }

        // The official page measures the routes. Keep it in an isolated child
        // controller behind the results panel and never expose the Silo profile.
        const string StartOmega = @"(()=>{
            const start=document.querySelector('button#start');
            if(!start || start.disabled || location.hash)return false;
            start.click();return true;
        })()";
        const string OmegaSpeeds = @"(()=>{
            const rows=[...document.querySelectorAll('#v-tally li')];
            return ['direct','cdn','cdn2'].map(id=>{
                const row=rows.find(r=>{
                    const label=r.querySelector('.t-name')?.textContent.toLowerCase().replace(/\s/g,'');
                    return label===id || (id==='cdn' && ['omegacdn','cdn1'].includes(label));
                });
                if(!row || row.hasAttribute('data-err'))return '—';
                const value=parseFloat(row.querySelector('.t-speed')?.textContent.replaceAll(',',''));
                return Number.isFinite(value)&&value>=0?String(value):'—';
            }).join(' / ');
        })()";

        const string LiveRoutes = @"['direct','cdn1','cdn2'].map(id=>{
            const lane=document.querySelector('.lane[data-route='+id+']');
            const read=cls=>lane?.querySelector(cls)?.textContent.trim().slice(0,24)||'';
            const speed=parseFloat(read('.speed').replaceAll(',',''));
            return [lane?.dataset.state||'',Number.isFinite(speed)?String(speed):'',read('.ping')];
        })";

        sealed class RouteBoard:Panel
        {
            readonly string[] names={"Direct","Omega CDN","CDN2"};
            readonly string[] states={"Waiting","Waiting","Waiting"};
            readonly string[] speeds={"—","—","—"},ping={"","",""};
            readonly List<double>[] history={new List<double>(),new List<double>(),new List<double>()};
            public object Snapshot(){return new {names,states,speeds,ping,history};}
            public bool HasLiveSpeed {get;private set;}
            public bool HasResults {get;private set;}
            public RouteBoard(){
                DoubleBuffered=true;ResizeRedraw=true;Dock=DockStyle.Fill;
                BackColor=RGB(Noir.Base);ForeColor=RGB(Noir.Text);
                Text="Connecting to Omega…";
            }
            public void UpdateRoutes(string[][] rows){
                if(rows==null||rows.Length!=3)return;
                for(int i=0;i<3;i++){
                    var row=rows[i];
                    if(row==null||row.Length!=3)continue;
                    var running=row[0]=="running";
                    states[i]=running?"Testing":row[0]=="done"?"Complete":row[0]=="error"?"Unavailable":"Waiting";
                    if(running)Text="Measuring "+names[i]+"…";
                    ping[i]=row[2];
                    double value;
                    if(double.TryParse(row[1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value)&&value>=0&&value<10000000){
                        speeds[i]=row[1];
                        if(running){
                            HasLiveSpeed=true;history[i].Add(value);
                            if(history[i].Count>240)history[i].RemoveAt(0);
                        }
                    }
                }
                Invalidate();
            }
            public void Finish(string text,string[] results){
                Text=text;
                for(int i=0;i<3;i++){
                    if(results!=null){
                        speeds[i]=results[i].Trim();
                        states[i]=speeds[i]=="—"?"Unavailable":"Complete";
                        if(speeds[i]!="—")HasResults=true;
                    }else if(states[i]!="Complete")states[i]="Stopped";
                }
                Invalidate();
            }
            public string[] Hosts;
            public string Active,Recommended;
            public void ShowSaved(string entry){
                var parts=entry.Split(new[]{"    "},StringSplitOptions.RemoveEmptyEntries);
                Recommended=parts.Length==3?parts[1]:null;
                var values=parts.Length==3?parts[2].Replace(" Mbps","").Split('/'):null;
                Finish(values!=null && values.Length==3?"Tested "+parts[0]+"   ·   Saved speeds in Mbps":"Compare speeds to find the fastest route for this connection.",
                    values!=null && values.Length==3?values:null);
            }
            int BoardWidth {get{return Math.Min(Hosts==null?int.MaxValue:1040,Math.Max(1,Width-2*Math.Max(24,Width/18)));}}
            int RowHeight {get{return Math.Min(Hosts==null?int.MaxValue:116,Math.Max(56,(Height-HeaderHeight-94)/3));}}
            int HeaderHeight {get{return Height<480?74:Math.Min(160,Height/8+40);}}
            int TopEdge {get{return Math.Max(6,(Height-3*RowHeight-HeaderHeight-64)/2);}}
            protected override void OnLayout(LayoutEventArgs e){
                base.OnLayout(e);
                int x=(Width-BoardWidth)/2;
                foreach(Control b in Controls){
                    if(Hosts!=null && b.Tag is int){
                        b.Location=new Point((Width+BoardWidth)/2-b.Width-16,TopEdge+HeaderHeight+(int)b.Tag*RowHeight+(RowHeight-10-b.Height)/2);
                        continue;
                    }
                    b.Location=new Point(x,TopEdge+HeaderHeight+6+3*RowHeight);
                    x+=b.Width+10;
                }
            }
            protected override void OnPaint(PaintEventArgs e){
                base.OnPaint(e);
                var g=e.Graphics;
                int w=BoardWidth,x=(Width-w)/2,y=TopEdge,h=RowHeight;
                var key=RGB(Noir.Primary);var muted=RGB(Noir.Muted);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var disk=new SolidBrush(RGB(Noir.Raised)))g.FillEllipse(disk,x,y,40,40);
                Ink(g,"\uE9D9",new Rectangle(x+10,y,28,40),"Segoe MDL2 Assets",20,key);
                int completed=Array.FindAll(states,v=>v=="Complete"||v=="Unavailable").Length;
                if(Hosts==null){
                    if(HeaderHeight>=112){
                        int labels=y+HeaderHeight-34;
                        Ink(g,"ROUTE",new Rectangle(x+38,labels,112,22),"Segoe UI",12,muted,true);
                        Ink(g,"DOWNLOAD SPEED   /   Mbps",new Rectangle(x+Math.Max(166,w/7),labels,240,22),"Segoe UI",12,muted,true);
                        Ink(g,"MEASUREMENT",new Rectangle(x+w-Math.Max(202,w/7)+22,labels,150,22),"Segoe UI",12,muted,true);
                    }
                    Ink(g,completed+" / 3 routes",new Rectangle(x+w-106,y,106,36),"Segoe UI",14,muted,true);
                    for(int k=0;k<3;k++){
                        var c=states[k]=="Complete"?key:states[k]=="Testing"?ForeColor:RGB(Noir.Edge);
                        using(var brush=new SolidBrush(c))g.FillRectangle(brush,x+w-106+k*36,y+41,32,3);
                    }
                }
                Ink(g,Hosts==null?"Omega speed test":"Omega routes",new Rectangle(x+52,y,w-52,38),"Segoe UI",26,ForeColor,true);
                Ink(g,Text,new Rectangle(x,y+43,w-120,28),"Segoe UI",15,muted);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                double max=1;
                foreach(var series in history)foreach(var v in series)max=Math.Max(v,max);
                double best=0;
                foreach(var speed in speeds){
                    double v;
                    if(double.TryParse(speed,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v))best=Math.Max(best,v);
                }
                max=Math.Max(max,best);
                for(int i=0;i<3;i++){
                    int top=y+HeaderHeight+i*h,mid=top+(h-10)/2;
                    bool live=Hosts==null?states[i]=="Testing":Hosts[i]==Active;
                    var r=new Rectangle(x,top,w,h-10);
                    using(var path=Shape(r,9))
                    using(var fill=new SolidBrush(RGB(Noir.Panel)))
                    using(var edge=new Pen(live?key:RGB(Noir.Edge))){
                        g.FillPath(fill,path);g.DrawPath(edge,path);
                    }
                    if(Hosts!=null){
                        var title=names[i]+(Recommended==Hosts[i]?"   ·   Recommended":"");
                        Ink(g,title,new Rectangle(x+18,mid-24,w-318,24),"Segoe UI",15,Recommended==Hosts[i]?key:ForeColor,true);
                        Ink(g,Hosts[i],new Rectangle(x+18,mid,w-318,22),"Segoe UI",13,muted);
                        Ink(g,speeds[i]+(speeds[i]=="—"?"":" Mbps"),new Rectangle(x+w-290,mid-13,140,26),"Segoe UI",16,key,true);
                        continue;
                    }
                    double value;
                    bool measured=double.TryParse(speeds[i],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value);
                    bool fastest=HasResults&&measured&&value>0&&value==best;
                    var accent=live||fastest?key:muted;
                    using(var dot=new SolidBrush(accent))g.FillEllipse(dot,x+20,mid-12,7,7);
                    Ink(g,names[i],new Rectangle(x+38,mid-28,Math.Max(122,w/7-42),29),"Segoe UI",w>1450?21:16,ForeColor,true);
                    Ink(g,fastest?"Fastest route":states[i],new Rectangle(x+38,mid+1,125,22),"Segoe UI",13,accent);
                    int left=x+Math.Max(166,w/7),right=x+w-Math.Max(202,w/7),span=right-left,baseline=mid+h/5;
                    var points=history[i];
                    using(var line=new Pen(RGB(Noir.Edge))){
                        for(int j=0;j<=2;j++)g.DrawLine(line,left,baseline-j*h/5,right,baseline-j*h/5);
                    }
                    if(points.Count>1){
                        var curve=new PointF[points.Count];
                        for(int j=0;j<points.Count;j++)
                            curve[j]=new PointF(left+span*j/(float)(points.Count-1),baseline-(float)(points[j]/max*h*.4));
                        using(var area=new System.Drawing.Drawing2D.GraphicsPath())
                        using(var wash=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(left,baseline-2*h/5,span,2*h/5),Color.FromArgb(80,accent),Color.Transparent,90f))
                        using(var pen=new Pen(accent,2)){
                            area.AddLines(curve);area.AddLine(right,baseline,left,baseline);area.CloseFigure();
                            g.FillPath(wash,area);g.DrawLines(pen,curve);
                        }
                    }
                    if(measured){
                        using(var fill=new SolidBrush(accent))g.FillRectangle(fill,left,baseline+3,(int)(span*value/max),3);
                    }else if(live){
                        Ink(g,"Sampling…",new Rectangle(left,mid-16,span,32),"Segoe UI",14,key);
                    }
                    Ink(g,measured?speeds[i]+" Mbps":"—",new Rectangle(right+22,mid-37,Math.Max(174,w/7-24),39),"Segoe UI",w>1600?28:20,live||fastest?key:ForeColor,true);
                    Ink(g,string.IsNullOrWhiteSpace(ping[i])||ping[i]=="—"?"":"Latency   "+ping[i],new Rectangle(right+22,mid+4,170,21),"Segoe UI",13,muted);
                }
            }
        }

        Panel omegaPanel;
        void CloseOmega()
        {
            var panel=omegaPanel;
            ClearSurface(panel);
            omegaPanel=null;
            if(panel!=null)panel.Dispose();
            if(!IsDisposed && web.Visible)web.Focus();
        }
        async void OpenOmega()
        {
            if(downloadPanel!=null || omegaPanel!=null || !Omega(server) || watchPage!=null || setup.Visible || localView!=null)return;
            var original=server;
            var panel=omegaPanel=new Panel{Dock=DockStyle.Fill,BackColor=BackColor};
            var view=new WebView2{Dock=DockStyle.Fill,DefaultBackgroundColor=BackColor,TabStop=false};
            var cover=new RouteBoard();
            var close=new ActionButton{Text="Cancel",Width=110,Height=38};
            var retry=new ActionButton{Text="Run again",Width=124,Height=38,Visible=false};
            var apply=new ActionButton{Text="Use recommendation",Width=210,Height=38,Visible=false};
            StyleAction(close,false);StyleAction(retry,false);StyleAction(apply,true);
            cover.Controls.AddRange(new Control[]{close,retry,apply});
            panel.Controls.Add(cover);panel.Controls.Add(view);
            Controls.Add(panel);cover.BringToFront();
            if(!web.Visible || !SameOrigin(server,new Uri(web.CoreWebView2.Source))){panel.BringToFront();close.Focus();}
            close.Click+=delegate{CloseOmega();};
            retry.Click+=delegate{CloseOmega();OpenOmega();};
            Uri choice=null;
            apply.Click+=delegate{
                if(choice==null || original!=server || watchPage!=null || setup.Visible)return;
                CloseOmega();OfferRoute(choice,this);
            };
            Action render=()=>{
                actions.Clear();
                PaintSurface(panel,new {routes=cover.Snapshot(),status=cover.Text,
                    buttons=new[]{PanelAction(close),PanelAction(retry),PanelAction(apply)}});
            };
            render();
            var deadline=DateTime.UtcNow.AddMinutes(3);
            var pollTest=new Timer{Interval=350};
            string[] finalSpeeds=null;
            panel.Disposed+=delegate{pollTest.Dispose();};
            bool done=false,started=false,reading=false;
            Action<string> finish=text=>{
                if(done || panel.IsDisposed)return;
                done=true;pollTest.Stop();
                cover.Finish(text,finalSpeeds);
                close.Text="Close";retry.Visible=true;
                apply.Visible=choice!=null && !SameOrigin(original,choice) && original==server && watchPage==null;
                render();
                BeginInvoke(new Action(()=>{if(!view.IsDisposed)view.Dispose();}));
            };
            pollTest.Tick+=async delegate{
                if(original!=server || watchPage!=null || setup.Visible){CloseOmega();return;}
                if(DateTime.UtcNow>=deadline){finish("The test timed out. Try again.");return;}
                if(!started || reading || done)return;
                reading=true;
                try{
                    var core=view.CoreWebView2;
                    if(core==null || !SameOrigin(new Uri(OmegaTest),new Uri(core.Source)))return;
                    var sample=await core.ExecuteScriptAsync(LiveRoutes);
                    if(done || panel.IsDisposed)return;
                    cover.UpdateRoutes(json.Deserialize<string[][]>(sample));render();
                    var result=Recommendation(await core.ExecuteScriptAsync(ReadVerdict));
                    if(done || panel.IsDisposed)return;
                    if(result==null){
                        var complete=await core.ExecuteScriptAsync("document.querySelector('#start')?.disabled===false && document.querySelector('#verdict')?.hidden===false");
                        if(complete!="true" || done || panel.IsDisposed)return;
                    }
                    var speeds=json.Deserialize<string>(await core.ExecuteScriptAsync(OmegaSpeeds));
                    if(done || panel.IsDisposed || original!=server)return;
                    if(speeds==null || !System.Text.RegularExpressions.Regex.IsMatch(speeds,@"^(?:—|[0-9]+(?:\.[0-9]+)?)(?: / (?:—|[0-9]+(?:\.[0-9]+)?)){2}$")){
                        finish("Could not read the route speeds.");return;
                    }
                    choice=result;
                    finalSpeeds=speeds.Split('/');
                    if(choice==null){finish("No recommendation. Run again to retry incomplete routes.");return;}
                    SaveVerdict(choice,speeds+" Mbps");
                    finish(
                        (SameOrigin(original,choice)?"Already using the recommended route":"Recommended route")+"   ·   "+choice.Host);
                }catch(Exception){finish("Could not read the test result.");}
                finally{reading=false;}
            };
            pollTest.Start();
            try{
                var env=web.CoreWebView2.Environment;
                var options=env.CreateCoreWebView2ControllerOptions();
                options.ProfileName="OmegaTest";options.IsInPrivateModeEnabled=true;
                await view.EnsureCoreWebView2Async(env,options);
                if(done || panel.IsDisposed)return;
                var core=view.CoreWebView2;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.IsWebMessageEnabled=false;
                core.Settings.AreDefaultScriptDialogsEnabled=false;
                core.ScriptDialogOpening+=(s,e)=>{};
                core.NewWindowRequested+=(s,e)=>e.Handled=true;
                core.NavigationStarting+=(s,e)=>e.Cancel=!SameOrigin(new Uri(OmegaTest),new Uri(e.Uri));
                core.NavigationCompleted+=async (s,e)=>{
                    if(done || panel.IsDisposed || started)return;
                    if(!e.IsSuccess){finish("Omega could not load. "+e.WebErrorStatus);return;}
                    try{
                        var ok=await core.ExecuteScriptAsync(StartOmega);
                        if(done || panel.IsDisposed)return;
                        if(ok!="true"){finish("Omega did not start the test.");return;}
                        started=true;
                        cover.Text="Starting the route comparison…";cover.Invalidate();
                    }catch(Exception){finish("Could not start the test.");}
                };
                core.Navigate(OmegaTest);
            }catch(Exception){finish("Could not connect to Omega.");}
        }
    }
}

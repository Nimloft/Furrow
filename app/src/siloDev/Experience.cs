using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        string routesFile { get { return Path.Combine(home, "omega-routes.txt"); } }
        void ExperienceMenu(ContextMenuStrip menu)
        {
            if(Omega(server)){
                menu.Items.Add("Omega routes and recovery", null, delegate { RouteChoice(); });
                if(watchPage==null)menu.Items.Add("Test Omega routes", null, delegate {OpenOmega();});
            }
        }


        // Keep JSON processing off the WebView thread. Only Home needs this projection.
        static string HomeRows(string json)
        {
            var serializer=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
            var data=serializer.Deserialize<Dictionary<string,object>>(json);
            if(data==null || !data.ContainsKey("items"))return null;
            var rows=(IList)data["items"];
            var items=new List<Dictionary<string,object>>();
            foreach(Dictionary<string,object> item in rows){
                var clean=new Dictionary<string,object>();
                foreach(var k in new[]{"content_id","play_content_id","title","series_title","series_id","year","episode_number","season_number","genres","duration_seconds","position_seconds","poster_url","series_poster_url","backdrop_url","series_backdrop_url","logo_url","content_rating","backdrop_is_episode_still","poster_is_episode_still","overview","runtime","type","collection_name","release_date","directors","rating","added_at","season_count","episode_count","popularity","chronological_order","recommended_order"})
                    if(item.ContainsKey(k))clean[k]=item[k];
                object state;
                if(item.TryGetValue("user_state",out state) && state is Dictionary<string,object>){
                    var status=new Dictionary<string,object>();
                    foreach(var field in new[]{"played","watched_count","not_interested","position_seconds","duration_seconds"}){
                        object value;
                        if(((Dictionary<string,object>)state).TryGetValue(field,out value))status[field]=value;
                    }
                    clean["user_state"]=status;
                    foreach(var field in new[]{"duration_seconds","position_seconds"})
                        if(status.ContainsKey(field)&&status[field]!=null)clean[field]=status[field];
                }
                items.Add(clean);
            }
            return serializer.Serialize(items);
        }

        void InstallHome(CoreWebView2 core)
        {
            core.WebResourceResponseReceived += async (s,e)=>{
                var u=new Uri(e.Request.Uri);
                if(!SameOrigin(server,u) || e.Response.StatusCode!=200)return;
                if(!u.AbsolutePath.Contains("/api/v2/home/sections/") || !u.AbsolutePath.EndsWith("/items"))return;
                try {
                    var content=await e.Response.GetContentAsync();
                    // WebView2 has no body for a page that has already gone.
                    if(content==null)return;
                    using(var reader=new StreamReader(content)){
                        var json=await reader.ReadToEndAsync();
                        var rows=await System.Threading.Tasks.Task.Run(()=>HomeRows(json));
                        if(rows==null || IsDisposed || !SameOrigin(server,u) || !SameOrigin(server,new Uri(core.Source)))return;
                        await core.ExecuteScriptAsync("(()=>{const m=window.furrowCatalogue ||= new Map(),rows="+rows+
                            ";for(const x of rows){for(const id of [x.content_id,x.play_content_id])if(id)m.set(id,{...m.get(id),...x})}window.dispatchEvent(new CustomEvent('furrow-items',{detail:rows}))})()");
                    }
                }catch(Exception x){ Log("Catalogue capture skipped: "+x.GetType().Name+": "+x.Message); /* Silo's visible rows remain usable without extra metadata. */ }
            };
        }

        string lastVerdict;
        void SaveVerdict(Uri choice, string results)
        {
            if(choice==null||lastVerdict==choice.Host+results)return;
            lastVerdict=choice.Host+results;
            try {
                var entry=DateTime.UtcNow.ToString("u")+"    "+choice.Host+"    "+results;
                var old=File.Exists(routesFile)?File.ReadAllLines(routesFile):new string[0];
                File.WriteAllLines(routesFile,new[]{entry}.Concat(old.Take(4)));
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }

        string recoveryId;
        double recoveryTime;
        Uri recoveryServer;
        void RouteChoice(){RouteChoice(null);}
        void RouteChoice(Uri suggested)
        {
            if(!Omega(server)||omegaPanel!=null)return;
            var original=server;
            var board=new RouteBoard{Hosts=OmegaHosts,Active=server.Host};
            string[] entries={};
            try{if(File.Exists(routesFile))entries=File.ReadAllLines(routesFile).Take(5).ToArray();}
            catch(IOException){}catch(UnauthorizedAccessException){}
            int index=0;
            var close=new ActionButton{Text="Close",Width=110,Height=36};
            var history=new ActionButton{Text="Earlier tests",Width=154,Height=36,Visible=entries.Length>1};
            var confirm=new ActionButton{Text="Switch route",Width=150,Height=36,Visible=false};
            StyleAction(close,false);StyleAction(history,false);StyleAction(confirm,true);
            board.Controls.AddRange(new Control[]{close,history,confirm});
            Uri pending=null;
            Action<Uri> choose=target=>{
                pending=target;
                board.ShowSaved(entries.ElementAtOrDefault(index)??"");
                if(target!=null)board.Text="Switch to "+target.Host+"? You may need to sign in again."+
                    (watchPage==null?"":" Resume this title after switching.");
                confirm.Visible=target!=null;
                history.Visible=target==null && entries.Length>1;
                close.Text=target==null?"Close":"Cancel";
                board.Invalidate();
                close.Focus();
            };
            close.Click+=delegate{if(pending!=null)choose(null);else CloseOmega();};
            history.Click+=delegate{
                index=(index+1)%entries.Length;
                history.Text=index==entries.Length-1?"Latest test":"Earlier tests";
                choose(null);
            };
            confirm.Click+=async delegate{
                var target=pending;
                if(target==null||original!=server||board!=omegaPanel)return;
                confirm.Enabled=false;
                double position=0;
                var id=watchPage==null?null:CurrentItem();
                if(watchPage!=null){
                    try{
                        var seconds=await web.ExecuteScriptAsync("document.querySelector('video')?.currentTime||0");
                        if(board!=omegaPanel||original!=server||pending!=target)return;
                        double.TryParse(seconds,NumberStyles.Float,CultureInfo.InvariantCulture,out position);
                    }catch(InvalidOperationException){if(board==omegaPanel)CloseOmega();return;}
                    finally{if(!board.IsDisposed)confirm.Enabled=true;}
                }
                recoveryId=id;recoveryTime=Math.Max(0,position);recoveryServer=target;
                CloseOmega();
                previousRoute=Home;address.Text=target.AbsoluteUri;LoadServer();
            };
            for(int i=0;i<board.Hosts.Length;i++){
                var target=new Uri("https://"+board.Hosts[i]);
                var current=SameOrigin(server,target);
                var b=new ActionButton{Tag=i,Text=current?"Current":"Select",Enabled=!current,Width=110,Height=36,
                    AccessibleName=(current?"Current route ":"Select ")+target.Host};
                StyleAction(b,false);
                b.Click+=delegate{choose(target);};
                board.Controls.Add(b);
            }
            omegaPanel=board;Controls.Add(board);board.BringToFront();
            choose(suggested);
        }

        async void ResumeRoute()
        {
            if(recoveryId==null || server!=recoveryServer)return;
            var item=recoveryId;
            for(int i=0;i<900 && !IsDisposed && server==recoveryServer && recoveryId==item;i++){
                await System.Threading.Tasks.Task.Delay(1000);
                if(IsDisposed || server!=recoveryServer || recoveryId!=item)return;
                try{
                    if(await web.ExecuteScriptAsync("!!document.querySelector('main section.section-row')")!="true")continue;
                    if(DesktopPrompt(this,"Resume at "+TimeSpan.FromSeconds(recoveryTime).ToString(@"hh\:mm\:ss")+" on this route?","Furrow",true)==DialogResult.Yes){
                        web.CoreWebView2.Navigate(new Uri(server,"/watch/"+Uri.EscapeDataString(item)).AbsoluteUri);
                    }else recoveryId=null;
                    return;
                }catch(InvalidOperationException){return;}
            }
        }
    }
}

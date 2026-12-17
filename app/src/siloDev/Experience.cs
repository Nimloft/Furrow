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
        bool customHome = true, directOnly, adaptive = true;
        string delivery = "unknown", reason = "";
        double planStart, offset, browserOffset;
        int bufferSeconds = 30, stalls, lowTicks, stableTicks;
        bool stalled;
        static string Stamp(double time) { return TimeSpan.FromSeconds(Math.Max(0,time)).ToString(@"hh\:mm\:ss"); }
        Label inspector;
        string displayProfile;
        string routesFile { get { return Path.Combine(home, "omega-routes.txt"); } }
        string ScreenFile()
        {
            return Path.Combine(home, "display-" + Screen.FromControl(this).DeviceName.Replace("\\","").Replace(".","") + ".txt");
        }

        void ExperienceMenu(ContextMenuStrip menu)
        {
            menu.Items.Add(new ToolStripMenuItem("Furrow home", null, delegate { customHome=!customHome; ApplyOptions(true); }) {Checked=customHome});
            menu.Items.Add(new ToolStripMenuItem("Direct Play Guarantee", null, delegate { directOnly=!directOnly;ApplyOptions(true); }) {Checked=directOnly});
            menu.Items.Add(new ToolStripMenuItem("Adaptive buffering", null, delegate { adaptive=!adaptive; ApplyOptions(true); }) {Checked=adaptive});
            var profile=ScreenFile();
            var display=new ToolStripMenuItem("Display profile   ·   " + Screen.FromControl(this).DeviceName.Split('\\').Last());
            display.DropDownItems.Add("Save current mpv output for this display", null, delegate {
                try { File.WriteAllLines(profile,new[]{layout,exclusive.ToString(),passthrough.ToString(),matchRate.ToString()}); }
                catch(Exception ex){MessageBox.Show(this,ex.Message);}
            });
            display.DropDownItems.Add("Use global output settings",null,delegate{
                try { File.WriteAllText(profile,"");ReadOptions(); }
                catch(Exception ex){MessageBox.Show(this,ex.Message);}
            }).Enabled=File.Exists(profile);
            menu.Items.Add(display);
            if(Omega(server)){
                menu.Items.Add("Omega routes and recovery", null, delegate { RouteChoice(); });
                if(watchPage==null)menu.Items.Add("Test Omega routes", null, delegate {OpenOmega();});
            }
        }

        void ApplyDisplayProfile()
        {
            displayProfile = Screen.FromControl(this).DeviceName.Split('\\').Last();
            var file=ScreenFile();
            if(!File.Exists(file))return;
            try {
                var data=File.ReadAllLines(file);
                if(data.Length!=4 || !layouts.Contains(data[0]))return;
                layout=data[0];exclusive=data[1]=="True";passthrough=data[2]=="True";matchRate=data[3]=="True";
                displayProfile+=" (saved)";
            }catch(IOException){}
        }

        // Pass only the resolution of each source to the Radar. Playback URLs
        // and the rest of Silo's file metadata stay outside the catalogue.
        static void RadarQuality(Dictionary<string,object> item,Dictionary<string,object> clean)
        {
            var formats=new List<Dictionary<string,object>>();
            foreach(var field in new[]{"files","versions"}){
                object raw;
                if(!item.TryGetValue(field,out raw)||!(raw is IList))continue;
                foreach(var file in ((IList)raw).OfType<Dictionary<string,object>>()){
                    var format=new Dictionary<string,object>();
                    foreach(var k in new[]{"resolution","video_height","height","is_4k","width","video_width"})
                        if(file.ContainsKey(k))format[k]=file[k];
                    if(format.Count>0)formats.Add(format);
                }
            }
            if(formats.Count>0)clean["formats"]=formats;
            foreach(var k in new[]{"resolution","video_height","height","is_4k","width","video_width"})
                if(item.ContainsKey(k))clean[k]=item[k];
        }

        // Which Silo catalogue responses feed window.furrowCatalogue:
        // "home" for Home rows, "list" for episode lists (a series' season, or
        // the episode row on a title page), "item" for a single title page.
        internal static string CatalogResponse(string path)
        {
            if(path.Contains("/api/v2/home/sections/") && path.EndsWith("/items"))return "home";
            if((path.Contains("/api/v2/catalog/series/") || path.Contains("/api/v2/catalog/items/")) && path.EndsWith("/episodes"))return "list";
            if(System.Text.RegularExpressions.Regex.IsMatch(path,@"/api/v2/catalog/items/[^/]+/?\z"))return "item";
            return null;
        }

        static string EpisodeKey(Dictionary<string,object> item,int offset)
        {
            object season;
            item.TryGetValue("season_number",out season);
            return (season==null?"":Convert.ToString(season))+"/"+(Convert.ToInt32(item["episode_number"])+offset);
        }

        void InstallHome(CoreWebView2 core)
        {
            core.WebResourceResponseReceived += async (s,e)=>{
                var u=new Uri(e.Request.Uri);
                if(!SameOrigin(server,u) || e.Response.StatusCode!=200)return;
                var kind=CatalogResponse(u.AbsolutePath);
                if(kind==null)return;
                // Episode lists and single titles carry user_data. Home rows carry user_state.
                bool episodes=kind!="home";
                try {
                    var serializer=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
                    using(var reader=new StreamReader(await e.Response.GetContentAsync())){
                        var data=serializer.Deserialize<Dictionary<string,object>>(await reader.ReadToEndAsync());
                        if(data==null || !SameOrigin(server,u) || !SameOrigin(server,new Uri(core.Source)))return;
                        IList rows;
                        if(kind=="item"){
                            // A title page. Only episodes matter here: Spoiler Shield needs their watch state.
                            if(!data.ContainsKey("content_id") || !data.ContainsKey("episode_number"))return;
                            rows=new object[]{data};
                        }else if(data.ContainsKey("items"))rows=(IList)data["items"];
                        else return;
                        var items=new List<Dictionary<string,object>>();
                        var playedNumbers=new HashSet<string>();
                        foreach(Dictionary<string,object> item in rows){
                            var clean=new Dictionary<string,object>();
                            foreach(var k in new[]{"content_id","play_content_id","title","series_title","series_id","year","episode_number","season_number","genres","duration_seconds","position_seconds","backdrop_url","series_backdrop_url","overview","runtime","type","collection_name","release_date","directors","rating","added_at","season_count","episode_count","popularity","chronological_order","recommended_order"})
                                if(item.ContainsKey(k))clean[k]=item[k];
                            if(Omega(server))RadarQuality(item,clean);
                            object state;
                            if(item.TryGetValue(episodes?"user_data":"user_state",out state) && state is Dictionary<string,object>){
                                var status=new Dictionary<string,object>();
                                foreach(var field in new[]{"played","watched_count","not_interested","position_seconds","duration_seconds"}){
                                    object value;
                                    if(((Dictionary<string,object>)state).TryGetValue(field,out value))status[field]=value;
                                }
                                clean["user_state"]=status;
                                foreach(var field in new[]{"duration_seconds","position_seconds"})
                                    if(status.ContainsKey(field)&&status[field]!=null)clean[field]=status[field];
                            }
                            if(episodes && item.ContainsKey("episode_number")){
                                object status,played;
                                if(clean.TryGetValue("user_state",out status) && ((Dictionary<string,object>)status).TryGetValue("played",out played) && true.Equals(played))
                                    playedNumbers.Add(EpisodeKey(clean,0));
                            }
                            items.Add(clean);
                        }
                        // A list can span seasons, so match the previous episode within the same season.
                        // A single title page cannot tell, and leaves any earlier answer in place.
                        if(kind=="list")foreach(var entry in items)
                            if(entry.ContainsKey("episode_number") && entry["episode_number"]!=null)entry["previous_played"]=playedNumbers.Contains(EpisodeKey(entry,-1));
                        await core.ExecuteScriptAsync("(()=>{const m=window.furrowCatalogue ||= new Map(),rows="+serializer.Serialize(items)+
                            ";for(const x of rows){for(const id of [x.content_id,x.play_content_id])if(id)m.set(id,{...m.get(id),...x})}window.dispatchEvent(new CustomEvent('furrow-items',{detail:rows}))})()");
                    }
                }catch(Exception x){ Log("Catalogue capture skipped: "+x.GetType().Name+": "+x.Message); /* Silo's visible rows remain usable without extra metadata. */ }
            };
        }

        void ReadDecision(string json)
        {
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
            var plan=data["playback_plan"] as Dictionary<string,object>;
            if(plan==null)return;
            object value;
            // A browser replan may change its time origin while mpv keeps the first stream.
            if(surface==null){
                delivery=plan.TryGetValue("delivery",out value)? Convert.ToString(value) : "unknown";
                reason=plan.TryGetValue("decision_reason",out value)?Convert.ToString(value):"";
            }
            if(plan.TryGetValue("timeline",out value) && value is Dictionary<string,object>){
                var timeline=(Dictionary<string,object>)value;
                planStart=timeline.TryGetValue("player_start_seconds",out value)?Convert.ToDouble(value):0;
                browserOffset=timeline.TryGetValue("timeline_offset_seconds",out value)?Convert.ToDouble(value):0;
                if(surface==null)offset=browserOffset;
            }
        }

        [DllImport(Lib)] static extern IntPtr mpv_get_property_string(IntPtr handle,string name);
        [DllImport(Lib)] static extern void mpv_free(IntPtr data);
        string Property(string name)
        {
            var p=mpv_get_property_string(mpv,name);
            if(p==IntPtr.Zero)return "—";
            try{
                int length=0;
                while(Marshal.ReadByte(p,length)!=0)length++;
                byte[] bytes=new byte[length];
                Marshal.Copy(p,bytes,0,length);
                return System.Text.Encoding.UTF8.GetString(bytes);
            }finally{mpv_free(p);}
        }
        string Metric(string name, double scale=1)
        {
            var n=Number(name);
            return n<0?"—":(n/scale).ToString("0.##");
        }
        string Report()
        {
            var text= "FURROW    /    " + (mpv!=IntPtr.Zero?"mpv":pending?"Connecting":"Web player") +
                "\n\nDelivery     "+delivery.Replace('_',' ')+"   "+reason.Replace('_',' ')+
                "\nSource       "+selection+"   ·   "+decisionState;
            if(mpv==IntPtr.Zero)return text+"\nVideo         "+elementState+"   ·   "+candidates.Count+" requests"+
                (fallback.Visible?"\n"+fallback.Text:"");
            return text+"\nDisplay      "+displayProfile+"   ·   "+Metric("display-fps")+" Hz"+
                "\nVideo         "+Metric("width")+" × "+Metric("height")+"    "+Metric("container-fps")+" fps    "+Property("video-format")+
                "\nDecoder     "+Property("hwdec-current")+"    "+Property("video-params/gamma")+" → "+Property("video-out-params/gamma")+
                "\nAudio         "+Property("audio-codec-name")+"    "+Property("audio-out-params/channels")+"    "+Property("audio-out-params/format")+
                "\nBitrate        "+Metric("video-bitrate",1000000)+" Mbps    ·   "+Metric("frame-drop-count")+" dropped frames"+
                "\nBuffer        "+Metric("demuxer-cache-duration")+" s    ·   target "+bufferSeconds+" s    ·   "+stalls+" stalls"+
                "\nNetwork    "+Metric("cache-speed",125000)+" Mbps    ·   "+(Omega(server)?server.Host:"Silo");
        }

        static int BufferTarget(double bitrate, bool unstable)
        {
            return unstable?120:bitrate>=40000000?75:bitrate>=12000000?45:30;
        }
        void MonitorPlayback()
        {
            if(inspector!=null && inspector.Visible)inspector.Text=Report();
            bool waiting=Property("paused-for-cache")=="yes";
            if(waiting && !stalled)stalls++;
            stalled=waiting;
            lowTicks=waiting ? lowTicks+1 : 0;
            stableTicks=waiting?0:stableTicks+1;
            var next=BufferTarget(Number("video-bitrate"),waiting || (stalls>0 && stableTicks<120));
            if(adaptive && next!=bufferSeconds && (waiting || stableTicks%10==0)){
                if(mpv_command(mpv,new[]{"set","cache-secs",next.ToString(),null})>=0)bufferSeconds=next;
            }
            if(Omega(server) && (lowTicks==12 || (waiting && stalls==3 && lowTicks==1))){
                suggestRoute=true;
            }
        }

        bool suggestRoute;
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
        void RouteChoice()
        {
            if(!Omega(server))return;
            var dialog=new Form{Text="Furrow   |   Omega routes",BackColor=BackColor,ForeColor=ForeColor,Font=Font,
                Width=790,Height=420,StartPosition=FormStartPosition.CenterParent};
            var list=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
            dialog.Controls.Add(list);
            var entries=File.Exists(routesFile)?File.ReadAllLines(routesFile):new string[0];
            list.Controls.Add(new Label{AutoSize=true,Text="Current route    "+server.Host+"\n\n"+(entries.Length==0?"Run the Omega test to save recommendations.":"Saved recommendations      ·      Direct / CDN / CDN2\n"+string.Join("\n",entries))+"\n"});
            foreach(var name in new[]{"silo.ompremium.cc","silo.cdn.ompremium.cc","silocdn2.ompremium.cc"}){
                var target=new Uri("https://"+name);
                var b=new Button{BackColor=RGB(Palette.Raised),ForeColor=ForeColor,Width=670,Height=42,FlatStyle=FlatStyle.Flat,Enabled=!SameOrigin(server,target),
                  Text=(entries.Length>0 && entries[0].Contains(" "+name+" ")?"Recommended   ·   ":"")+name};
                b.Click+=async delegate{
                    if(MessageBox.Show(dialog,"Switch to "+name+"? You may need to sign in again."+
                       (watchPage==null?"":" Furrow will offer to resume this title."),"Change route",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    recoveryId=watchPage==null?null:CurrentItem();
                    if (watchPage!=null && mpv==IntPtr.Zero) {
                        double.TryParse(await web.ExecuteScriptAsync("document.querySelector('video')?.currentTime||0"),NumberStyles.Float,CultureInfo.InvariantCulture,out position);
                    }
                    recoveryTime=Math.Max(0,position+offset);
                    recoveryServer=target;
                    if(surface!=null)StopPlayer(false);
                    previousRoute=server;address.Text=target.AbsoluteUri;dialog.Close();LoadServer();
                };
                list.Controls.Add(b);
            }
            using(dialog)dialog.ShowDialog(this);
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
                    if(MessageBox.Show(this,"Resume at "+TimeSpan.FromSeconds(recoveryTime).ToString(@"hh\:mm\:ss")+" on this route?","Furrow",MessageBoxButtons.YesNo)==DialogResult.Yes){
                        web.CoreWebView2.Navigate(new Uri(server,"/watch/"+Uri.EscapeDataString(item)).AbsoluteUri);
                    }else recoveryId=null;
                    return;
                }catch(InvalidOperationException){return;}
            }
        }
    }
}

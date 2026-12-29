using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Furrow.SiloDev {
    // Subtitles and skip points saved beside a download, and the choices made in the offline player.
    internal sealed partial class Furrow {
        sealed class Marker {
            public string kind {get;set;}
            public double start {get;set;}
            public double end {get;set;}
        }
        sealed class SavedSubtitle {
            public string language {get;set;}
            public string label {get;set;}
            public bool forced {get;set;}
            public string format {get;set;}
            public string url {get;set;}
            // Set once its cues are on disk.
            public string file {get;set;}
        }
        const int ExtrasDone=100;
        static readonly string[] Qualities={null,"2160","1080","720","small"};
        static readonly string[] QualityNames={"Silo's first version","4K","1080p","720p","Smallest file"};
        string Quality {get{return Qualities[Math.Max(0,Math.Min(Qualities.Length-1,desktopPrefs.quality))];}}
        string QualityName {get{return desktopPrefs.quality<=0?"original quality":QualityNames[Array.IndexOf(Qualities,Quality)].ToLowerInvariant().Replace("4k","4K")+" where available";}}

        // A missing subtitle never makes a finished download fail.
        async Task SaveExtras(Download d){
            var owner=ownerKey;
            if(owner=="" || !d.ready || d.extras>=3 || d.status=="unavailable")return;
            var folder=shelf;var name=Hash(d.id);
            var saved=new List<SavedSubtitle>();
            Reply info=null;bool complete=true,offline=false;
            try{
                info=await Ask(owner,"extras",new {d.id,d.item,d.file});
                int number=0;
                foreach(var s in info.subtitles??new SavedSubtitle[0]){
                    if(pausedTransfer || IsDisposed || ownerKey!=owner || shelf!=folder)return;
                    var file=name+"."+number+++".cues";
                    bool failed=false;
                    try{
                        if(d.subtitles==null || !d.subtitles.Any(x=>x.url==s.url && x.file==file) || !File.Exists(Path.Combine(folder,file))){
                            var reply=json.Deserialize<Reply>(await AskPage(web,owner,"subtitle",new {d.id,s.url,s.format},null,180));
                            if(reply.error!=null)throw new Exception(reply.error);
                            if(shelf!=folder || relocating)return;
                            File.WriteAllText(Path.Combine(folder,file),reply.cues);
                        }
                        s.file=file;saved.Add(s);
                    }catch(Exception e){
                        failed=true;complete=false;offline|=Unreachable(e);Log("Subtitle not saved: "+e.Message);
                    }
                    if(failed && owner!=await SafeScope())return;
                }
            }catch(Exception e){complete=false;offline|=Unreachable(e);Log("Subtitles and skip points: "+e.Message);}
            if(!complete && owner!=await SafeScope())return;
            if(IsDisposed || ownerKey!=owner || shelf!=folder || relocating)return;
            UpdateRecord(d,x=>{
                if(info!=null){x.hdr=info.hdr;x.markers=info.markers;x.subtitles=saved;}
                // A lost connection is not an attempt. Try again when Silo is back.
                x.extras=complete?ExtrasDone:offline?x.extras:x.extras+1;
            });
        }
        // The browser's own message when a request never reached Silo.
        static bool Unreachable(Exception e){return e.Message=="Failed to fetch";}
        async Task SaveMissingExtras(){
            foreach(var d in Records().Where(x=>x.ready && x.extras<3).Take(20).ToList()){
                if(pausedTransfer || IsDisposed)return;
                if(File.Exists(MediaFile(d)))await SaveExtras(d);
            }
        }
        void DeleteExtras(Download d){
            foreach(var path in Directory.GetFiles(shelf,Hash(d.id)+".*.cues"))File.Delete(path);
        }
        List<SavedSubtitle> LocalSubtitles(Download d){
            return (d.subtitles??new List<SavedSubtitle>()).Where(x=>x!=null && x.file!=null && Path.GetFileName(x.file)==x.file &&
                x.file.StartsWith(Hash(d.id)+".",StringComparison.Ordinal) && File.Exists(Path.Combine(shelf,x.file))).ToList();
        }
        string LocalUrl(Download d){return "https://offline.furrow.invalid/"+Hash(d.id)+".mkv";}
        string LocalSource(Download d){
            // A watched title starts again instead of opening in its credits.
            var resume=Finished(d) || d.duration>0&&d.seconds>=d.duration-1?0:d.seconds;
            var tracks=LocalSubtitles(d);
            int pick=string.IsNullOrEmpty(desktopPrefs.subtitleLanguage)?-1:tracks.FindIndex(x=>x.language==desktopPrefs.subtitleLanguage && x.forced==desktopPrefs.subtitleForced);
            var more=new {markers=d.markers??new Marker[0],tracks=tracks.Select(x=>x.label).ToArray(),pick,
                rate=desktopPrefs.offlineRate>0?desktopPrefs.offlineRate:1,next=NextLocal(d)!=null,
                look=(desktopPrefs.subtitleLook??"1,1").Split(',').Select(int.Parse).ToArray(),delay=d.subtitleDelay,desktopPrefs.night,
                title=d.title,artist=d.series==null?"":ShowName(d),art=d.cover};
            // The text goes inside a script element.
            return "loadEpisode("+json.Serialize(LocalUrl(d))+","+json.Serialize(resume)+","+json.Serialize(more).Replace("</","<\\/")+")";
        }
        // Returns true for a message that sets a preference.
        bool LocalChoice(Download d,string message){
            int number;double rate;
            if(message.StartsWith("rate:",StringComparison.Ordinal)){
                if(double.TryParse(message.Substring(5),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out rate) && rate>=.75 && rate<=2){
                    desktopPrefs.offlineRate=rate;SaveDesktopPreferences();
                }
                return true;
            }
            if(message=="full"){BeginInvoke(new Action(()=>{if(localView!=null)Shortcut(System.Windows.Forms.Keys.F11);}));return true;}
            if(message.StartsWith("night:",StringComparison.Ordinal)){desktopPrefs.night=message=="night:1";SaveDesktopPreferences();return true;}
            if(message.StartsWith("look:",StringComparison.Ordinal)){
                if(System.Text.RegularExpressions.Regex.IsMatch(message,@"\Alook:[0-3],[0-2]\z")){desktopPrefs.subtitleLook=message.Substring(5);SaveDesktopPreferences();}
                return true;
            }
            if(message.StartsWith("delay:",StringComparison.Ordinal)){
                if(double.TryParse(message.Substring(6),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out rate) && Math.Abs(rate)<=60)
                    try{UpdateRecord(d,x=>x.subtitleDelay=rate);}catch(IOException e){Log("Subtitle timing: "+e.Message);}
                return true;
            }
            if(!message.StartsWith("subs:",StringComparison.Ordinal))return false;
            var tracks=LocalSubtitles(d);
            if(!int.TryParse(message.Substring(5),out number) || number>=tracks.Count)return true;
            var language=number<0?"":tracks[number].language??"";
            if(desktopPrefs.subtitleLanguage!=language || (number>=0 && desktopPrefs.subtitleForced!=tracks[number].forced)){
                desktopPrefs.subtitleLanguage=language;if(number>=0)desktopPrefs.subtitleForced=tracks[number].forced;
                SaveDesktopPreferences();
            }
            if(number<0)return true;
            try{
                var cues=File.ReadAllText(Path.Combine(shelf,tracks[number].file));
                // Parse first, so a damaged file cannot reach the page as script.
                var rows=json.Deserialize<object[][]>(cues);
                if(rows!=null)localView.ExecuteScriptAsync("showCues("+json.Serialize(LocalUrl(d))+","+number+","+json.Serialize(rows)+")");
            }catch(Exception e){Log("Subtitles: "+e.Message);}
            return true;
        }

        // The usual address registers a download. A faster one may serve the file.
        readonly Dictionary<string,DateTime> downloadAvoid=new Dictionary<string,DateTime>();
        Uri DownloadRoute(){
            if(!desktopPrefs.fastRoute || desktopPrefs.homeDownloads || homeServer!=null)return null;
            RouteSpeed current;
            if(!routeSpeeds.TryGetValue(Home.AbsoluteUri,out current) || current.error!=null)return null;
            // Playback only needs enough speed. A download can use all of it.
            var open=new RouteSpeed{serverId=current.serverId,profile=current.profile,kbps=current.kbps,ms=current.ms};
            DateTime until;
            var others=UsableRoutes().Where(x=>!downloadAvoid.TryGetValue(x.Key.AbsoluteUri,out until) || until<DateTime.UtcNow).ToList();
            return ChooseRoute(Home,open,others,RouteRule,BusyHour(DateTime.Now.Hour),false);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        sealed class DesktopPreferences {
            public bool tray {get;set;}
            public bool alerts {get;set;}
            public bool globalKeys {get;set;}
            public bool snap {get;set;}
            public bool lockRatio {get;set;}
            public int opacity {get;set;}
            public string theme {get;set;}
            public bool compact {get;set;}
            public string customAccent {get;set;}
            public string accent {get;set;}
            public bool restorePage {get;set;}
            public bool resumeVideo {get;set;}
            public string page {get;set;}
            public int[] window {get;set;}
            public List<string> servers {get;set;}
            // Play from the fastest of these addresses, which all reach one server.
            public bool fastRoute {get;set;}
            public List<string> routes {get;set;}
            // Address to "always" or "busy". Anything else is automatic.
            public Dictionary<string,string> routeRules {get;set;}
            public int busyStart {get;set;}
            public int busyEnd {get;set;}
            public bool homeDownloads {get;set;}
            public int quality {get;set;}
            public bool night {get;set;}
            public bool autoHdr {get;set;}
            // Monitor path for fullscreen, or null for the screen Furrow is on.
            public string screen {get;set;}
            public bool allowSleep {get;set;}
            public bool noViewing {get;set;}
            // Subtitle size and position in the offline player.
            public string subtitleLook {get;set;}
            public double offlineRate {get;set;}
            public string subtitleLanguage {get;set;}
            public bool subtitleForced {get;set;}
            public int startHour {get;set;}
            public int endHour {get;set;}
            public int limitKiB {get;set;}
            public string downloadFolder {get;set;}
            public bool standardStreaming {get;set;}
            public bool autoMini {get;set;}
            public bool autoplay {get;set;}
            public int x {get;set;}
            public int y {get;set;}
            public int width {get;set;}
            public int height {get;set;}
            public Dictionary<string,int> keys {get;set;}
        }
        DesktopPreferences desktopPrefs=new DesktopPreferences();
        string PreferencesPath {get{return Path.Combine(home,"desktop.json");}}
        static readonly Dictionary<Keys,string> Commands=new Dictionary<Keys,string>{
            {Keys.Control|Keys.M,"Mini player"},{Keys.Control|Keys.D,"Downloads"},
            {Keys.Control|Keys.Shift|Keys.S,"Sleep timer"},{Keys.F6,"Dialogue replay"},
            {Keys.F4,"On-screen keyboard"},{Keys.F11,"Fullscreen"}
        };
        static bool ValidBinding(Keys key){
            var code=key&Keys.KeyCode;
            var mods=key&Keys.Modifiers;
            if(mods==Keys.None)return code>=Keys.F1 && code<=Keys.F12 && code!=Keys.F2;
            return (mods==Keys.Control || mods==(Keys.Control|Keys.Shift)) &&
                code>=Keys.A && code<=Keys.Z && key!=(Keys.Control|Keys.Q) &&
                key!=(Keys.Control|Keys.L) && key!=(Keys.Control|Keys.Shift|Keys.I) && code!=Keys.R;
        }
        static Keys Binding(Dictionary<string,int> bindings,Keys command){
            int code;
            return bindings!=null && bindings.TryGetValue(command.ToString(),out code)?(Keys)code:command;
        }
        static string KeyText(Keys key){return new KeysConverter().ConvertToString(key);}
        string Hint(Keys command){return KeyText(Binding(desktopPrefs.keys,command));}
        void ReadDesktopPreferences(){
            try{
                if(!File.Exists(PreferencesPath))return;
                var prefs=json.Deserialize<DesktopPreferences>(File.ReadAllText(PreferencesPath));
                if(prefs==null)return;
                Sanitise(prefs);
                desktopPrefs=prefs;
            }catch(Exception e){Log("Desktop preferences: "+e.Message);}
        }
        // Settings come from a file that anyone can edit or restore.
        static void Sanitise(DesktopPreferences prefs){
                var keys=Commands.Keys.Select(k=>Binding(prefs.keys,k)).ToArray();
                if(!keys.All(ValidBinding) || keys.Distinct().Count()!=keys.Length)prefs.keys=null;
                if(prefs.servers!=null)prefs.servers=prefs.servers.Where(s=>!string.IsNullOrEmpty(s) && ParseServer(s)!=null).Distinct().Take(20).ToList();
                if(prefs.routes!=null)prefs.routes=prefs.routes.Where(s=>!string.IsNullOrEmpty(s) && ParseServer(s)!=null).Distinct().Take(20).ToList();
                prefs.downloadFolder=LocalFolder(prefs.downloadFolder);
                if(prefs.routeRules!=null)prefs.routeRules=prefs.routeRules.Where(x=>ParseServer(x.Key)!=null && (x.Value=="always" || x.Value=="busy")).Take(20).ToDictionary(x=>x.Key,x=>x.Value);
                prefs.busyStart=Math.Max(0,Math.Min(23,prefs.busyStart));prefs.busyEnd=Math.Max(0,Math.Min(23,prefs.busyEnd));
                prefs.startHour=Math.Max(0,Math.Min(23,prefs.startHour));prefs.endHour=Math.Max(0,Math.Min(23,prefs.endHour));
                prefs.quality=Math.Max(0,Math.Min(Qualities.Length-1,prefs.quality));
                if(prefs.subtitleLook!=null && !System.Text.RegularExpressions.Regex.IsMatch(prefs.subtitleLook,@"\A[0-3],[0-2]\z"))prefs.subtitleLook=null;
                if(prefs.screen!=null && prefs.screen.Length>260)prefs.screen=null;
                if(!(prefs.offlineRate>=.75 && prefs.offlineRate<=2))prefs.offlineRate=0;
        }
        void SaveDesktopPreferences(){
            try{Directory.CreateDirectory(home);SaveJson(PreferencesPath,desktopPrefs);}
            catch(IOException){Text=AppName+" | Could not save desktop preferences";}
            catch(UnauthorizedAccessException){Text=AppName+" | Could not save desktop preferences";}
        }
        // Translate physical keys only. Menu and caption commands keep their original meaning.
        bool InputShortcut(Keys key){
            if(desktopPrefs.keys!=null){
                foreach(var command in Commands.Keys)
                    if(Binding(desktopPrefs.keys,command)==key)return Shortcut(command);
                if(Commands.ContainsKey(key))return false;
            }
            return Shortcut(key);
        }
        void UpdateKeyHints(){
            miniButton.AccessibleName="Mini player ("+Hint(Keys.Control|Keys.M)+")";
            fullButton.AccessibleName="Fullscreen ("+Hint(Keys.F11)+")";
            exitFullscreen.Text="Exit fullscreen    "+Hint(Keys.F11);
            setup.Invalidate(true);
        }
        void EditShortcuts(){
            using(var dialog=new Form{Text="Keyboard shortcuts",Font=Font,ClientSize=new Size(500,460),
                StartPosition=FormStartPosition.CenterParent}){
                var content=DialogContent(dialog);
                var pending=Commands.Keys.ToDictionary(k=>k.ToString(),k=>(int)Binding(desktopPrefs.keys,k));
                var buttons=new Dictionary<Keys,Button>();
                const string help="Select an action, then press Ctrl or Ctrl+Shift with a letter, or a function key. F2 always opens settings.";
                var info=new Label{Text=help,Bounds=new Rectangle(24,16,450,54),ForeColor=RGB(Palette.Muted)};
                content.Controls.Add(info);
                Keys editing=Keys.None;
                Action refresh=delegate{
                    foreach(var pair in buttons)
                        pair.Value.Text=pair.Key==editing?"Press keys…":KeyText(Binding(pending,pair.Key));
                };
                int y=76;
                foreach(var pair in Commands){
                    var command=pair.Key;
                    var b=ShelfButton("",()=>{editing=command;info.Text=help;refresh();});
                    b.AutoSize=false;b.Bounds=new Rectangle(270,y,204,38);
                    b.AccessibleName=pair.Value+" shortcut";
                    buttons.Add(command,b);
                    content.Controls.Add(new Label{Text=pair.Value,Bounds=new Rectangle(24,y+9,240,28)});
                    content.Controls.Add(b);y+=46;
                }
                dialog.KeyDown+=(s,e)=>{
                    if(editing==Keys.None || e.KeyCode==Keys.Escape)return;
                    e.SuppressKeyPress=true;
                    if(e.KeyCode==Keys.ControlKey || e.KeyCode==Keys.ShiftKey)return;
                    if(!ValidBinding(e.KeyData)){info.Text="Reserved or unsupported shortcut. "+help;return;}
                    foreach(var key in Commands.Keys){
                        if(key!=editing && Binding(pending,key)==e.KeyData){
                            info.Text="Already used by "+Commands[key]+". Choose another shortcut.";return;
                        }
                    }
                    pending[editing.ToString()]=(int)e.KeyData;
                    editing=Keys.None;info.Text=help;refresh();
                };
                var reset=ShelfButton("Restore defaults",()=>{pending.Clear();editing=Keys.None;info.Text=help;refresh();});
                reset.Location=new Point(24,366);
                var save=ShelfButton("Save",()=>{
                    desktopPrefs.keys=pending;SaveDesktopPreferences();UpdateKeyHints();dialog.Close();
                },true);
                save.AutoSize=false;save.Bounds=new Rectangle(350,366,124,38);
                content.Controls.AddRange(new Control[]{reset,save});
                refresh();dialog.ShowDialog(this);
            }
        }

        bool automaticMini;
        int activationRevision;
        void RememberMini(){
            if(!mini)return;
            var r=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            desktopPrefs.x=r.X;desktopPrefs.y=r.Y;
            desktopPrefs.width=r.Width;desktopPrefs.height=r.Height;
            SaveDesktopPreferences();
        }
        void RestoreMiniBounds(Rectangle area){
            var p=desktopPrefs;
            var r=new Rectangle(p.x,p.y,p.width,p.height);
            if(r.Width>=360 && r.Height>=240 && Screen.AllScreens.Any(s=>s.WorkingArea.Contains(r)))Bounds=r;
            else{
                ClientSize=new Size(480,270);
                Location=new Point(area.Right-Width-16,area.Bottom-Height-16);
            }
        }
        async Task MiniOnSwitch(){
            if(!desktopPrefs.autoMini || mini || !CanMini || WindowState==FormWindowState.Minimized)return;
            int revision=activationRevision;
            var player=localView??web;
            if(player.CoreWebView2==null)return;
            try{
                var playing=await player.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');return !!v&&!v.paused&&!v.ended})()");
                if(playing!="true" || IsDisposed || revision!=activationRevision || !desktopPrefs.autoMini || mini || !CanMini ||
                    (localView??web)!=player || WindowState==FormWindowState.Minimized || ActiveForm==this ||
                    ContainsFocus || OwnedForms.Any(f=>f.Visible))return;
                ToggleMini();
                automaticMini=mini;
            }catch(InvalidOperationException){}
        }
        void InstallMiniEvents(){
            Deactivate+=async delegate{
                int revision=++activationRevision;
                if(!desktopPrefs.autoMini || mini || !CanMini)return;
                await Task.Delay(180);
                if(revision==activationRevision && !IsDisposed && !Disposing)await MiniOnSwitch();
            };
            Activated+=delegate{
                activationRevision++;
                if(automaticMini)ExitMini();
            };
            FormClosing+=delegate{RememberMini();};
        }
    }
}

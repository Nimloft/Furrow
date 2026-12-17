// Compiled only by build-silo-dev.ps1 -Test. All state belongs to the temporary profile.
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
        ContextMenuStrip testMenu;
        readonly Queue<bool> testAnswers=new Queue<bool>();


        partial class Smoke
        {
            static void Check(bool ok,string what)
            {
                if(!ok)throw new Exception(what);
                Console.WriteLine("PASS "+what);
            }

            static void Menu(Furrow f,params string[] path)
            {
                f.testMenu=null;
                f.ShowTools();
                var menu=f.testMenu;
                if(menu==null || !menu.Visible)throw new Exception("Menu did not open");
                try{
                    var items=menu.Items;
                    for(int i=0;i<path.Length;i++){
                        string label=path[i];
                        var item=items.OfType<ToolStripMenuItem>().SingleOrDefault(b=>b.Text.StartsWith(label,StringComparison.Ordinal));
                        if(item==null || !item.Enabled || !item.Visible)throw new Exception("Missing menu item: "+label);
                        if(i==path.Length-1)item.PerformClick();
                        else{
                            item.ShowDropDown();
                            if(!item.DropDown.Visible)throw new Exception("Submenu failed: "+label);
                            items=item.DropDownItems;
                        }
                    }
                }finally{menu.Close();}
            }

            static readonly string reportDir=Path.GetFullPath(Path.Combine(Application.StartupPath,"..","reports","tests","furrow"));
            static void CapturePanel(Control panel,string name){
                using(var image=new Bitmap(panel.Width,panel.Height)){
                    panel.DrawToBitmap(image,panel.ClientRectangle);
                    image.Save(Path.Combine(reportDir,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }

            static void SetupControls(Furrow f)
            {
                Directory.CreateDirectory(reportDir);
                f.WindowState=FormWindowState.Normal;
                f.ClientSize=new Size(1240,720);
                CapturePanel(f.setup,"setup-Noir");
                f.splash.Start(true);
                CapturePanel(f.splash,"splash-Noir");
                Check(f.splash.BackColor==RGB(f.Palette.Base)&&f.splash.ForeColor==RGB(f.Palette.Primary)&&f.Icon!=null,"Noir window icon and splash");
                f.splash.Dismiss();
                Menu(f,"On-screen keyboard");
                if(f.keyboard==null)throw new Exception("keyboard not opened");
                f.address.Clear();
                Action<int> key=i=>((Button)f.keyboard.Controls[i]).PerformClick();
                foreach(int mode in new[]{0,1,2}){
                    if(mode==1)key(40);
                    if(mode==2)key(41);
                    for(int i=0;i<40;i++)key(i);
                }
                key(41);
                for(int i=42;i<48;i++)key(i);
                Check(f.address.Text.Length==124 && f.address.Text.Contains("QWERTY") && f.address.Text.EndsWith("@/ :"),"keyboard letters, numbers, shift, symbols, punctuation and backspace");
                key(48);
                Check(f.keyboard==null,"keyboard Close");
                f.address.Clear();
            }

            // Let pending WebView2 updates and menu disposal run before reopening F2.
            static async Task Choose(Furrow f,params string[] path){
                Menu(f,path);
                await f.web.ExecuteScriptAsync("void 0");
                await Task.Delay(40);
            }

            static async Task Settings(Furrow f)
            {
                f.testMenu=null;
                f.Shortcut(Keys.F2);
                await Until(()=>f.testMenu!=null && f.testMenu.Visible,"F2 opens tools");
                f.testMenu.Close();
                await Choose(f,"Sleep timer","Stop and close Furrow","30 minutes");
                Check(f.sleepTimer.Enabled&&f.closeAfterSleep,"arm sleep and close");
                await Choose(f,"Sleep timer","Cancel timer");
                Check(!f.sleepTimer.Enabled,"cancel sleep timer");
                await Choose(f,"Sleep timer","Stop playback","10 minutes");
                Check(f.sleepTimer.Enabled&&!f.closeAfterSleep,"arm sleep and stop");
                f.sleepUntil=DateTime.UtcNow;
                f.SleepTick(null,EventArgs.Empty);
                Check(!f.sleepTimer.Enabled && !f.IsDisposed,"sleep timer expires once");
                foreach(int z in new[]{75,90,110,125,150,175,200,100}){
                    await Choose(f,"Interface size",z+"%");
                    Check(f.zoom==z && Math.Abs(f.web.ZoomFactor-z/100.0)<.01,"zoom "+z);
                }
                var flags=new Dictionary<string,Func<bool>>{
                    {"Reduce motion",()=>f.reduceMotion},
                    {"Enhanced keyboard focus",()=>f.highlight}
                };
                foreach(var pair in flags){
                    var path=new[]{pair.Key};
                    bool start=pair.Value();
                    await Choose(f,path);f.ReadOptions();
                    Check(pair.Value()!=start,pair.Key+" toggled and saved");
                    await Choose(f,path);f.ReadOptions();
                    Check(pair.Value()==start,pair.Key+" restored");
                }
                await Choose(f,"Restore Silo");
                Check(!f.themed,"restore original interface");
                await Choose(f,"Restore Noir");
                await Choose(f,"Fullscreen");Check(f.fullscreen,"fullscreen menu");
                await Choose(f,"Fullscreen");Check(!f.fullscreen,"leave fullscreen");
                await f.web.ExecuteScriptAsync("void 0");
            }

            static IEnumerable<Button> Buttons(Control parent)
            {
                foreach(Control child in parent.Controls){
                    if(child is Button)yield return (Button)child;
                    foreach(var b in Buttons(child))yield return b;
                }
            }
            static void Shelf(Furrow f,string label)
            {
                var b=Buttons(f.library).FirstOrDefault(x=>x.Text.StartsWith(label,StringComparison.Ordinal));
                if(b==null || !b.Visible || !b.Enabled)throw new Exception("Unavailable shelf control "+label);
                b.PerformClick();
                Console.WriteLine("PASS shelf click "+label);
            }

            // WebView2 can decode this deterministic 60 second PCM fixture.
            static byte[] TestVideo(){
                using(var buffer=new MemoryStream())using(var w=new BinaryWriter(buffer)){
                    w.Write(0x46464952);w.Write(480036);w.Write(0x45564157);
                    w.Write(0x20746D66);w.Write(16);w.Write((short)1);w.Write((short)1);
                    w.Write(8000);w.Write(8000);w.Write((short)1);w.Write((short)8);
                    w.Write(0x61746164);w.Write(480000);w.Write(Enumerable.Repeat((byte)128,480000).ToArray());
                    return buffer.ToArray();
                }
            }
            static async Task EpisodeButtons(Furrow f)
            {
                var core=f.web.CoreWebView2;
                await core.ExecuteScriptAsync("history.pushState({},null,'/item/episode:1')");
                await Until(()=>f.CurrentItem()=="episode:1","episode download route");
                f.RenderLibrary();
                smartFixture=true;
                f.testAnswers.Enqueue(false);
                Shelf(f,"Follow with Smart");
                await Until(()=>!f.working && f.testAnswers.Count==0 && !f.ReadSmart().shows.Any(),"cancel following");
                ControlEventHandler cancel=null;
                cancel=(s,e)=>{
                    if(e.Control.Text!="Cancel download")return;
                    f.library.ControlAdded-=cancel;
                    f.BeginInvoke(new Action(()=>Shelf(f,"Cancel download")));
                };
                f.library.ControlAdded+=cancel;
                f.testAnswers.Enqueue(true);
                Shelf(f,"Download whole season");
                await Until(()=>!f.working&&!f.Records().Any()&&f.transferStatus.Text.Contains("cancelled"),"cancel stops a season and removes only the incomplete transfer");
                f.testAnswers.Enqueue(true);
                Shelf(f,"Download whole season");
                await Until(()=>!f.working && f.Records().Count(d=>d.ready)==4,"season download");
                for(int i=3;i>=0;i--){
                    f.testAnswers.Enqueue(true);
                    Shelf(f,"Remove");
                    await Until(()=>!f.working && f.Records().Count()==i,"remove episode");
                }
                f.shelfSettings.PerformClick();
                f.testAnswers.Enqueue(true);
                Shelf(f,"Smart Downloads");
                await Until(()=>!f.working && f.Records().Count(d=>d.ready)==3,"follow episode");
                Shelf(f,"Pause Smart");
                Check(f.ReadSmart().paused,"paused Smart Downloads");
                Shelf(f,"Resume Smart");
                await Until(()=>!f.working && !f.ReadSmart().paused,"resume Smart Downloads");
                Shelf(f,"Refresh now");
                await Until(()=>!f.working && f.Records().Count()==3,"refresh smart shelf");
                f.shelfSettings.PerformClick();
                ControlEventHandler stop=null;
                stop=(s,e)=>{
                    if(!e.Control.Text.StartsWith("Pause download"))return;
                    f.library.ControlAdded-=stop;
                    f.BeginInvoke(new Action(()=>Shelf(f,"Pause download")));
                };
                f.library.ControlAdded+=stop;
                f.Work(f.RefreshDownloads);
                await Until(()=>!f.working && f.ReadSmart().paused,"stop running smart refresh");
                f.shelfSettings.PerformClick();
                Shelf(f,"Resume Smart");
                await Until(()=>!f.working && !f.ReadSmart().paused,"restart after pause");
                f.shelfSettings.PerformClick();
                Shelf(f,"Keep");
                Check(f.Records().Count(d=>d.smart==null)==1,"manual copy retained");
                f.shelfSettings.PerformClick();
                Shelf(f,"Stop following");
                Check(!f.ReadSmart().shows.Any() && f.Records().All(d=>d.smart==null),"unfollow retains copies");
                f.shelfSettings.PerformClick();
                foreach(var d in f.Records().ToArray())await f.DeleteDownload(d);
                smartFixture=false;
                await core.ExecuteScriptAsync("history.pushState({},null,'/item/movie:sample')");
                await Until(()=>f.CurrentItem()=="movie:sample","return to film download route");
                f.RenderLibrary();
            }

            // Each navigation creates a fresh document. Restore the fixture profile
            // through the same request path used by Silo after a page load.
            static async Task MomentsRoute(Furrow f,string id)
            {
                for(int n=0;n<100;n++){
                    var ok=await f.web.ExecuteScriptAsync(@"(()=>{
                      if(!window.frMoments||document.readyState!=='complete'||decodeURIComponent(location.pathname)!=='"+id+@"')return false;
                      if(!frOffline.scope())fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':'studio','X-Silo-Device-Id':'fixture',Authorization:'fixture'}});
                      return !!frOffline.scope();
                    })()");
                    if(ok=="true")return;
                    await Task.Delay(80);
                }
                throw new Exception("Moments route "+id);
            }

            static async Task MomentsPlayback(Furrow f)
            {
                var core=f.web.CoreWebView2;
                await core.ExecuteScriptAsync(@"sessionStorage.removeItem('furrow.tuned.v1');location.assign('/')");
                await MomentsRoute(f,"/");
                await core.ExecuteScriptAsync(@"frMoments.open('My Moments');document.querySelector('.fs-body .fs-line button').click()");
                await MomentsRoute(f,"/watch/episode:1");
                // Uncompressed mono audio drives a real HTMLMediaElement clock.
                await core.ExecuteScriptAsync(@"(()=>{
                  const buffer=new ArrayBuffer(480044),view=new DataView(buffer);
                  for(const [pos,value] of [[0,'RIFF'],[8,'WAVEfmt '],[36,'data']])
                    [...value].forEach((c,i)=>view.setUint8(pos+i,c.charCodeAt(0)));
                  for(const [pos,value] of [[4,480036],[16,16],[24,8000],[28,8000],[40,480000]])view.setUint32(pos,value,true);
                  for(const [pos,value] of [[20,1],[22,1],[32,1],[34,8]])view.setUint16(pos,value,true);
                  new Uint8Array(buffer,44).fill(128);
                  const v=document.createElement('video');document.body.prepend(v);
                  v.muted=true;v.src=URL.createObjectURL(new Blob([buffer],{type:'audio/wav'}));v.play();
                })()");
                for(int i=0;i<60&&await core.ExecuteScriptAsync("document.querySelector('video')?.currentTime>=8")!="true";i++)await Task.Delay(80);
                Check(await core.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');v.pause();return v.currentTime>=8&&v.currentTime<11})()")=="true","bookmark navigates and seeks HTML player");
                await Task.Delay(550);
                Check(await core.ExecuteScriptAsync("!!document.querySelector('.fs-toast')")=="true","HTML pause overlay");
                await core.ExecuteScriptAsync("frMoments.open('Previously On');document.querySelector('.fs-body button').click()");
                await Task.Delay(550);
                await MomentsRoute(f,"/watch/episode:1");
                Check(await core.ExecuteScriptAsync("frMoments.tick(20,60,false,false).seek===0")=="true","recap first clip seeks to watched interval");
                await core.ExecuteScriptAsync("frMoments.tick(11,60,false,false)");
                await MomentsRoute(f,"/");
                await core.ExecuteScriptAsync("location.assign('/watch/episode:1')");
                await MomentsRoute(f,"/watch/episode:1");
                Check(await core.ExecuteScriptAsync("frMoments.tick(1.5,60,false,false).seek===undefined && !frMoments.tick(60,60,true,true).stop")=="true","Silo owns episode transitions");
                var stopped=f.CurrentItem();
                f.StartSleep(TimeSpan.Zero,false);
                f.SleepTick(null,EventArgs.Empty);
                await Until(()=>f.watchPage==null && f.CurrentItem()==stopped,"sleep returns browser playback to title");
            }

        }
    }
}
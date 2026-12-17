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

        sealed partial class Hud
        {
            // Drive the same hit testing and mouse handlers as the layered player window.
            internal void Press(string label)
            {
                using(Render(1200,510)){
                    var hit=hits.LastOrDefault(h=>h.Item3.TrimStart('✓',' ').StartsWith(label,StringComparison.Ordinal));
                    if(hit==null)throw new Exception("Missing player control: "+label);
                    var r=hit.Item1;
                    pointer=new Point(r.X+r.Width/2,r.Y+r.Height/2);
                    if(Hit(pointer)!=hit)throw new Exception("Obscured player control: "+label);
                    OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,pointer.X,pointer.Y,0));
                }
                Console.WriteLine("PASS player click "+label);
            }
            internal void SeekTo(int percent)
            {
                using(Render(1200,510)){
                    var mouse=new MouseEventArgs(MouseButtons.Left,1,seek.Left+seek.Width*percent/100,seek.Top+12,0);
                    OnMouseDown(mouse);
                    OnMouseUp(mouse);
                }
            }
            internal string OpenMenu {get{return menu;}}
        }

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
                if(path[0]=="Setup")f.styleChoice.PerformClick();else f.ShowTools();
                var menu=f.testMenu;
                if(menu==null || !menu.Visible)throw new Exception("Menu did not open");
                try{
                    var items=menu.Items;
                    for(int i=path[0]=="Setup"?1:0;i<path.Length;i++){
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

            static async Task StableShell(Furrow f)
            {
                var core=f.web.CoreWebView2;
                var result=await core.ExecuteScriptAsync(@"(()=>{
                  const get=s=>document.querySelector(s);
                  const menu=get('.fr-menu'),stage=get('[data-fr-stage]'),drawer=get('[data-fr-drawer]');
                  const bounds=()=>[stage,menu,get('.fr-hero')].map(n=>{
                    const r=n.getBoundingClientRect();return [r.left,r.top,r.width,r.height]
                  }).join('|');
                  const start=bounds();
                  for(let i=0;i<12;i++){
                    menu.click();
                    if(!drawer.hasAttribute('data-fr-open')||bounds()!==start)return 'opening shifted page';
                    if(getComputedStyle(drawer).transitionDuration!=='0s')return 'drawer transitions';
                    get('.fr-backdrop').click();
                    if(bounds()!==start||drawer.hasAttribute('data-fr-open'))return 'closing shifted page';
                  }
                  window.beforeRefresh=[get('.fr-art'),get('.fr-resume img'),get('.fr-actions button'),menu,get('#furrow-local')];
                  const notice=document.createElement('span');
                  document.body.append(notice);
                  for(let i=0;i<200;i++)notice.textContent=String(i);
                  notice.remove();
                  window.dispatchEvent(new Event('furrow-items'));
                  return true;
                })()");
                Check(result=="true","drawer geometry stable across 12 cycles: "+result);
                await Task.Delay(300);
                Check(await core.ExecuteScriptAsync("beforeRefresh.every(n=>n?.isConnected) && document.querySelectorAll('#furrow-local').length===1")=="true",
                      "unchanged artwork, actions, stylesheet and menu survive refresh");
                await core.ExecuteScriptAsync("delete window.beforeRefresh");
            }

            static void SetupControls(Furrow f)
            {
                Directory.CreateDirectory(reportDir);
                f.WindowState=FormWindowState.Normal;
                f.ClientSize=new Size(1240,720);
                foreach(int i in new[]{1,2,3,0}){
                    Menu(f,"Setup",themes[i].Name);
                    CapturePanel(f.setup,"setup-"+i);
                    Check(f.themeIndex==i && f.BackColor==RGB(themes[i].Base),"setup theme "+themes[i].Name);
                }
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
                foreach(int z in new[]{75,90,110,125,150,175,200,100}){
                    await Choose(f,"Interface size",z+"%");
                    Check(f.zoom==z && Math.Abs(f.web.ZoomFactor-z/100.0)<.01,"zoom "+z);
                }
                foreach(int i in new[]{1,2,3,0}){
                    await Choose(f,"Theme",themes[i].Name);
                    Check(f.themeIndex==i,"tools theme "+themes[i].Name);
                }
                foreach(string l in new[]{"stereo","5.1","7.1","auto"}){
                    await Choose(f,"mpv output","PCM channel layout",l);
                    Check(f.layout==l,"PCM "+l);
                }
                var flags=new Dictionary<string,Func<bool>>{
                    {"Use mpv",()=>f.preferMpv},{"Match fullscreen",()=>f.matchRate},
                    {"Receiver passthrough",()=>f.passthrough},{"Exclusive WASAPI",()=>f.exclusive},
                    {"Furrow home",()=>f.customHome},{"Direct Play Guarantee",()=>f.directOnly},
                    {"Adaptive buffering",()=>f.adaptive},{"Reduce motion",()=>f.reduceMotion},
                    {"Enhanced keyboard focus",()=>f.highlight}
                };
                foreach(var pair in flags){
                    var path=new[]{"Use mpv","Match fullscreen","Receiver passthrough","Exclusive WASAPI"}.Contains(pair.Key)
                        ?new[]{"mpv output",pair.Key}:new[]{pair.Key};
                    bool start=pair.Value();
                    await Choose(f,path);f.ReadOptions();
                    Check(pair.Value()!=start,pair.Key+" toggled and saved");
                    await Choose(f,path);f.ReadOptions();
                    Check(pair.Value()==start,pair.Key+" restored");
                }
                await Choose(f,"Display profile","Save current");
                Check(File.ReadAllLines(f.ScreenFile()).Length==4,"save display profile");
                await Choose(f,"Display profile","Use global");
                Check(File.ReadAllText(f.ScreenFile())=="","clear display profile");
                await Choose(f,"Restore Silo");
                Check(!f.customHome && !f.themed,"restore original interface");
                await Choose(f,"Theme","Press Play");await Choose(f,"Furrow home");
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

            // Small deterministic 60-second uncompressed clip for seek and resume checks.
            static byte[] TestVideo()
            {
                using(var stream=new MemoryStream()){
                    var header=System.Text.Encoding.ASCII.GetBytes("YUV4MPEG2 W32 H24 F4:1 Ip A1:1 C420jpeg\n");
                    stream.Write(header,0,header.Length);
                    var marker=System.Text.Encoding.ASCII.GetBytes("FRAME\n");
                    var data=Enumerable.Repeat((byte)128,32*24*3/2).ToArray();
                    for(int frame=0;frame<240;frame++){
                        for(int x=0;x<32*24;x++)data[x]=(byte)(30+(x+frame)%180);
                        stream.Write(marker,0,marker.Length);
                        stream.Write(data,0,data.Length);
                    }
                    return stream.ToArray();
                }
            }

            static async Task SpotlightButtons(Furrow f)
            {
                var core=f.web.CoreWebView2;
                await core.ExecuteScriptAsync(@"(()=>{
                  const row=document.querySelector('section.section-row:last-child');
                  const card=document.createElement('div');
                  card.className='media-card-longpress';
                  card.innerHTML='<a href=/item/trailer><img src=/poster></a><a href=/watch/trailer>Play</a>';
                  card.lastChild.onclick=e=>{e.preventDefault();window.playRequested=true};
                  card.firstChild.onclick=e=>{
                    e.preventDefault();
                    history.pushState({},null,'/item/trailer');
                    const trailer=document.createElement('button');
                    trailer.textContent='Play trailer';
                    trailer.onclick=()=>{window.trailerRequested=true;trailer.remove();history.replaceState({},null,'/');card.remove()};
                    document.querySelector('main').prepend(trailer);
                  };
                  furrowCatalogue.set('trailer',{title:'Trailer fixture',type:'movie',runtime:72,user_state:{played:false}});
                  row.append(card);window.dispatchEvent(new Event('furrow-items'));
                })()");
                await Task.Delay(450);
                Check(await core.ExecuteScriptAsync(@"(()=>{
                  const get=s=>document.querySelector(s);
                  if(get('.fr-title').textContent!=='Trailer fixture')get('.fr-step button:last-child').click();
                  if(get('.fr-title').textContent!=='Trailer fixture')return false;
                  get('.fr-actions button.fr-gold').click();
                  get('.fr-nav>button:nth-of-type(3)').click();
                  [...document.querySelectorAll('.fr-actions button')].find(b=>b.textContent==='Trailers').click();
                  return !!window.playRequested && location.pathname==='/item/trailer';
                })()")=="true","spotlight Play and Cinema trailer route");
                for(int i=0;i<60 && await core.ExecuteScriptAsync("!!window.trailerRequested")!="true";i++)await Task.Delay(100);
                Check(await core.ExecuteScriptAsync("window.trailerRequested && location.pathname==='/'")=="true","trailer button on item page");
                await Task.Delay(450);
                await core.ExecuteScriptAsync("if(document.querySelector('main.fr-cinema'))document.querySelector('.fr-actions button:last-child').click()");
            }

            static async Task ThemeActions(Furrow f)
            {
                const string script=@"(()=>{
                  const get=s=>document.querySelector(s),nav=get('.fr-nav'),dialog=get('.fr-editor');
                  const tone=get('main').dataset.frTone;
                  dialog.close();
                  let destination='';
                  const record=e=>{if(e.target.closest('a')){e.preventDefault();destination=e.target.closest('a').pathname}};
                  document.addEventListener('click',record,true);
                  try {
                    get('.fr-menu').click();
                    const drawer=get('[data-fr-open]');
                    if(!drawer || getComputedStyle(drawer).position!=='fixed' || getComputedStyle(drawer).transitionDuration!=='0s')return 'Unstable drawer';
                    const logo=drawer.querySelector('.sidebar-logo');
                    if(!logo||!getComputedStyle(logo,'::after').content.includes('Furrow')||getComputedStyle(logo).columnGap!=='12px')return 'Drawer wordmark';
                    if(![logo,get('.fr-wordmark')].every(n=>n&&getComputedStyle(n,'::before').maskImage.includes('image/svg+xml')))return 'Missing Headland';
                    get('.fr-backdrop').click();
                    const shortcuts=[...nav.querySelectorAll(':scope > button')];
                    if(shortcuts.length!==5 || !nav.querySelector('.fr-downloads'))return 'Unexpected home menu';
                    const testLink=(selector,path)=>{
                      destination='';
                      const node=get(selector);
                      if(!node?.getClientRects().length)throw Error('Hidden '+selector);
                      node.click();
                      if(destination!==path)throw Error(selector+' opened '+destination);
                    };
                    if(tone==='Cassette'){
                      get('.fr-sticker').click();
                      if(!dialog.open || !get('.fr-filters'))return 'Cassette pick';
                    }
                    if(tone==='Junction' && innerWidth>=1080){
                      testLink('.fr-find','/search');
                      testLink('.fr-resume','/watch/sample');
                      get('.fr-finish').click();
                      if(!dialog.open || !get('.fr-deadline'))return 'Junction deadline';
                    }
                    if(tone==='Panorama' && innerWidth>900)testLink('.fr-preview','/watch/sample');
                    if(dialog.open)dialog.close();
                    nav.lastChild.click();
                    return dialog.open && !!get('[data-theme-choice]');
                  }catch(e){return e.message}
                  finally{document.removeEventListener('click',record,true)}
                })()";
                var result=await f.web.ExecuteScriptAsync(script);
                Check(result=="true",f.Palette.Name+" home shortcuts: "+result);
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
            static async Task StudioRoute(Furrow f,string id)
            {
                for(int n=0;n<100;n++){
                    var ok=await f.web.ExecuteScriptAsync(@"(()=>{
                      if(!window.frStudio||document.readyState!=='complete'||decodeURIComponent(location.pathname)!=='"+id+@"')return false;
                      if(!frOffline.scope())fetch('/api/v2/home/sections/sample/items',{headers:{'X-Profile-Id':'studio','X-Silo-Device-Id':'fixture',Authorization:'fixture'}});
                      return !!frOffline.scope();
                    })()");
                    if(ok=="true")return;
                    await Task.Delay(80);
                }
                throw new Exception("Studio route "+id);
            }

            static async Task StudioPlayback(Furrow f)
            {
                f.preferMpv=false;
                var core=f.web.CoreWebView2;
                await core.ExecuteScriptAsync(@"sessionStorage.removeItem('furrow.tuned.v1');location.assign('/')");
                await StudioRoute(f,"/");
                await core.ExecuteScriptAsync(@"frStudio.open('My Moments');document.querySelector('.fs-body .fs-line button').click()");
                await StudioRoute(f,"/watch/episode:1");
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
                await core.ExecuteScriptAsync("frStudio.open('Previously On');document.querySelector('.fs-body button').click()");
                await Task.Delay(550);
                await StudioRoute(f,"/watch/episode:1");
                Check(await core.ExecuteScriptAsync("frStudio.tick(20,60,false,false).seek===0")=="true","recap first clip seeks to watched interval");
                await core.ExecuteScriptAsync("frStudio.tick(11,60,false,false)");
                await StudioRoute(f,"/");
                await core.ExecuteScriptAsync("frStudio.open('Furrow Shuffle');document.querySelector('.fs-body .fs-line button').click()");
                await Until(()=>f.CurrentItem()!=null&&f.CurrentItem().StartsWith("episode:"),"shuffle starts");
                var first=f.CurrentItem();
                Check(first!="episode:1","shuffle honours excluded episode");
                await StudioRoute(f,"/watch/"+first);
                Check(await core.ExecuteScriptAsync("frStudio.tick(10,60,false,false).seek===0")=="true","shuffle starts at beginning");
                for(int i=0;i<60&&await core.ExecuteScriptAsync("frStudio.tick(1.5,60,false,false).seek===3")!="true";i++){
                    if(i==59)throw new Exception("intro marker");
                    await Task.Delay(80);
                }
                await core.ExecuteScriptAsync("frStudio.tick(56,60,false,false)");
                await Until(()=>f.CurrentItem()!=null&&f.CurrentItem()!=first&&f.CurrentItem().StartsWith("episode:"),"skip intro and advance at credits without repeating");
                await StudioRoute(f,"/watch/"+f.CurrentItem());
                await core.ExecuteScriptAsync("frStudio.open('Furrow Shuffle');document.querySelector('.fs-body button').click()");
                Check(await core.ExecuteScriptAsync("!JSON.parse(sessionStorage.getItem('furrow.studio.1.'+frOffline.scope()))")=="true","stop shuffle queue");
                f.preferMpv=true;
            }

            static async Task PlayerControls(Furrow f)
            {
                var h=f.hud;
                h.Press("Pause");await Until(()=>f.Number("pause")==1,"HUD paused");
                h.Press("Fullscreen");Check(f.fullscreen,"HUD fullscreen");
                h.Press("Fullscreen");Check(!f.fullscreen,"HUD windowed");
                string mute=f.Property("mute");
                h.Press("Mute");Check(f.Property("mute")!=mute,"HUD mute");
                h.Press("Volume");Check(Math.Abs(f.Number("volume")-50)<1,"volume slider");
                foreach(string label in new[]{"Audio","Subtitles","More"}){
                    h.Press(label);Check(h.OpenMenu==label,label+" flyout");
                    if(label=="More")h.Press("Mute / unmute");
                    else if(label=="Subtitles")h.Press("Off");
                    else f.Shortcut(Keys.Escape);
                    Check(h.OpenMenu=="",label+" dismissed");
                }
                Check(f.Property("mute")==mute,"More restores audio");
                h.Press("More");h.Press("Playback Inspector");
                Check(f.inspector.Visible && f.inspector.Text.Contains("Buffer"),"inspector opened from player");
                f.PlaybackStatus();
                h.Press("Play");await Until(()=>f.Number("pause")==0,"HUD resumed");
            }
        }
    }
}

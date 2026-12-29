using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Furrow.SiloDev {
    internal sealed partial class Furrow {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
        readonly string[] mediaCommands={"rewind","toggle","forward"};
        bool keysRegistered,trayHidden,sleepAlerted;
        NotifyIcon trayIcon;
        FormWindowState trayState;
        bool WebAvailable {get{return web.Visible || (trayHidden && server!=null && !traySetup);}}
        bool traySetup;
        string forgottenServer;
        void RememberServer(Uri root){
            if(root==null || root.AbsoluteUri==forgottenServer)return;
            var list=desktopPrefs.servers??new List<string>();
            if(list.Count>0 && list[0]==root.AbsoluteUri)return;
            list.Remove(root.AbsoluteUri);
            list.Insert(0,root.AbsoluteUri);
            desktopPrefs.servers=list.Take(20).ToList();
            SaveDesktopPreferences();
        }
        string SafePage(Uri root,string url){
            Uri page;
            if(!Uri.TryCreate(url,UriKind.Absolute,out page) || !SameOrigin(root,page) || PartyRoute(url))return null;
            string path=page.AbsolutePath;
            string prefix=root.AbsolutePath.TrimEnd('/')+"/";
            if(!path.StartsWith(prefix,StringComparison.Ordinal))return null;
            string relative=path.Substring(prefix.Length);
            if(!Regex.IsMatch(relative,@"^(?:library|libraries|watchlist|movies|series|shows|home|settings/playback|(?:library|libraries)/[\w.-]+|(?:watch|item)/[\w.:%-]+)$"))return null;
            if(relative.StartsWith("watch/") && !desktopPrefs.resumeVideo)
                path=prefix+"item/"+relative.Substring(6);
            return new Uri(root,path).GetLeftPart(UriPartial.Path);
        }
        string RestoredPage(Uri root){
            return desktopPrefs.restorePage?(SafePage(root,desktopPrefs.page)??root.AbsoluteUri):root.AbsoluteUri;
        }
        void SaveSession(){
            if(!recovering && desktopPrefs.restorePage && server!=null && Home.AbsoluteUri!=forgottenServer && WebAvailable && web.CoreWebView2!=null){
                try{desktopPrefs.page=SafePage(Home,HomeAddress(web.CoreWebView2.Source));}
                catch(InvalidOperationException){desktopPrefs.page=null;}
            }
            if(!desktopPrefs.restorePage || forgottenServer!=null)desktopPrefs.page=null;
            var state=mini?regularState:FormBorderStyle==FormBorderStyle.None?priorState:WindowState;
            var r=mini?regularBounds:FormBorderStyle==FormBorderStyle.None?priorBounds:
                state==FormWindowState.Normal?Bounds:RestoreBounds;
            desktopPrefs.window=new[]{r.X,r.Y,r.Width,r.Height,state==FormWindowState.Maximized?1:0};
            SaveDesktopPreferences();
        }
        void RestoreWindow(){
            var p=desktopPrefs.window;
            if(p==null || p.Length!=5 || p[2]<620 || p[3]<400 || p[2]>32000 || p[3]>32000)return;
            var r=new Rectangle(p[0],p[1],p[2],p[3]);
            var area=Screen.FromRectangle(r).WorkingArea;
            if(!area.IntersectsWith(r))return;
            r.Width=Math.Min(area.Width,r.Width);r.Height=Math.Min(area.Height,r.Height);
            r.X=Math.Max(area.Left,Math.Min(area.Right-r.Width,r.X));
            r.Y=Math.Max(area.Top,Math.Min(area.Bottom-r.Height,r.Y));
            StartPosition=FormStartPosition.Manual;WindowState=FormWindowState.Normal;Bounds=r;
            if(p[4]==1)WindowState=FormWindowState.Maximized;
        }
        void ReleaseMediaKeys(){
            if(!keysRegistered || !IsHandleCreated)return;
            for(int i=0;i<mediaCommands.Length;i++)UnregisterHotKey(Handle,710+i);
            keysRegistered=false;
        }
        bool ApplyMediaKeys(){
            ReleaseMediaKeys();
            if(!desktopPrefs.globalKeys)return true;
            for(int i=0;i<mediaCommands.Length;i++){
                if(RegisterHotKey(Handle,710+i,0x4006,(uint)Keys.F7+(uint)i))continue;
                for(int j=0;j<i;j++)UnregisterHotKey(Handle,710+j);
                // Another program may only hold a key for now. Leave the saved setting to the caller.
                return false;
            }
            keysRegistered=true;return true;
        }
        void ConfigureTray(){
            if(trayIcon==null){
                var menu=new ContextMenuStrip();
                menu.Items.Add("Show Furrow",null,delegate{ReturnFromTray();});
                menu.Items.Add("Play / pause",null,delegate{PlayerAction("toggle");});
                menu.Items.Add("Back 10 seconds",null,delegate{PlayerAction("rewind");});
                menu.Items.Add("Forward 10 seconds",null,delegate{PlayerAction("forward");});
                menu.Items.Add("Exit Furrow",null,delegate{Close();});
                StyleMenu(menu);
                trayIcon=new NotifyIcon{Text=AppName,ContextMenuStrip=menu};
                trayIcon.DoubleClick+=delegate{ReturnFromTray();};
                trayIcon.BalloonTipClicked+=delegate{OpenAlert();};
            }
            trayIcon.Icon=Icon;
            trayIcon.Visible=desktopPrefs.tray || desktopPrefs.alerts || trayHidden;
        }
        void MinimiseToTray(){
            if(trayHidden || !desktopPrefs.tray || IsDisposed)return;
            traySetup=setup.Visible;trayHidden=true;ConfigureTray();Hide();
        }
        void ReturnFromTray(){
            trayHidden=false;Show();
            if(WindowState==FormWindowState.Minimized)WindowState=trayState;
            if(downloadPanel!=null && localView==null)RenderLibrary();
            Activate();
        }
        void Alert(string text){
            alertItem=null;
            if(!desktopPrefs.alerts || trayIcon==null || IsDisposed || Disposing)return;
#if SMOKE
            lastAlert=text;
#else
            try{trayIcon.ShowBalloonTip(5000,AppName,text,ToolTipIcon.Info);}
            catch(System.ComponentModel.Win32Exception e){Log("Notification: "+e.Message);}
#endif
        }
        void SleepAlert(){
            if(!sleepAlerted)Alert(closeAfterSleep?"The sleep timer will close Furrow soon.":"The sleep timer will stop playback soon.");
            sleepAlerted=true;
        }

        readonly Timer desktopTimer=new Timer{Interval=200};
        FlowLayoutPanel miniBar;
        Label stats;
        Point lastPointer;
        DateTime hideBar;
        double previousOpacity;
        int desktopTicks;
        bool statsPending;
        void InstallWindowsDesktop(){
            RestoreWindow();
            miniBar=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Visible=false,BackColor=RGB(Palette.Panel)};
            miniBar.Controls.AddRange(new Control[]{ShelfButton("−10",()=>PlayerAction("rewind")),
                ShelfButton("Play / pause",()=>PlayerAction("toggle"),true),ShelfButton("+10",()=>PlayerAction("forward")),
                ShelfButton("Restore",ExitMini)});
            foreach(Button b in miniBar.Controls){
                b.AutoSize=false;b.Padding=Padding.Empty;
                b.Size=new Size(b.Text=="Play / pause"?104:b.Text=="Restore"?78:50,38);
            }
            stats=new Label{Visible=false,AutoSize=true,Padding=new Padding(10),UseMnemonic=false,
                BackColor=RGB(Palette.Panel),ForeColor=RGB(Palette.Text)};
            Controls.AddRange(new Control[]{miniBar,stats});
            ResizeEnd+=delegate{
                if(mini && desktopPrefs.snap && WindowState==FormWindowState.Normal)
                    Location=SnapLocation(Bounds,Screen.FromControl(this).WorkingArea);
            };
            Resize+=delegate{
                if(WindowState!=FormWindowState.Minimized){trayState=WindowState;FitKeyboard();}
                else if(desktopPrefs.tray && IsHandleCreated && !trayHidden)
                    BeginInvoke(new Action(()=>{if(WindowState==FormWindowState.Minimized)MinimiseToTray();}));
            };
            Shown+=delegate{
                RecoverHdr();ListenForCommands();
                ConfigureTray();
                if(!ApplyMediaKeys())Text=AppName+" | Global shortcuts unavailable";
                desktopTimer.Start();
            };
            HandleDestroyed+=delegate{keysRegistered=false;};
            HandleCreated+=delegate{if(trayIcon!=null && desktopPrefs.globalKeys)ApplyMediaKeys();};
            FormClosing+=delegate{SaveSession();};
            FormClosed+=delegate{
                desktopTimer.Dispose();ReleaseMediaKeys();
                RestoreHdr();StopRemote();SaveViewing();
                if(trayIcon!=null){trayIcon.Visible=false;trayIcon.ContextMenuStrip.Dispose();trayIcon.Dispose();}
            };
            desktopTimer.Tick+=delegate{
                if(mini){
                    var point=PointToClient(Cursor.Position);
                    if(ClientRectangle.Contains(point) && point!=lastPointer)hideBar=DateTime.UtcNow.AddSeconds(2);
                    lastPointer=point;
                    if(DateTime.UtcNow<hideBar || miniBar.Bounds.Contains(point) && miniBar.Visible){
                        miniBar.Show();
                        miniBar.Location=new Point((ClientSize.Width-miniBar.Width)/2,ClientSize.Height-miniBar.Height-10);
                        miniBar.BringToFront();
                    }else miniBar.Hide();
                }
                if(++desktopTicks%2==0)HdrTick();
                if(desktopTicks%5!=0)return;
                PowerTick();OpenTick();AudioTick();
                if(stats.Visible)RefreshStats();
                if(desktopTicks%25==0){
                    if(desktopPrefs.theme=="Windows"){
                        var old=Palette;SelectTheme();
                        if(old.Name!=Palette.Name)ApplyOptions(false);
                    }
                    RunDueQueue();CheckEpisodes();
                }
            };
        }
        static Point SnapLocation(Rectangle r,Rectangle area){
            int x=r.X,y=r.Y;
            if(Math.Abs(x-area.Left)<=32)x=area.Left;
            else if(Math.Abs(r.Right-area.Right)<=32)x=area.Right-r.Width;
            if(Math.Abs(y-area.Top)<=32)y=area.Top;
            else if(Math.Abs(r.Bottom-area.Bottom)<=32)y=area.Bottom-r.Height;
            return new Point(x,y);
        }
        void SetMiniChrome(bool enabled){
            if(enabled){
                previousOpacity=Opacity;
                if(Opacity>0 && desktopPrefs.opacity>=50 && desktopPrefs.opacity<=100)Opacity=desktopPrefs.opacity/100.0;
                if(desktopPrefs.lockRatio)ClientSize=new Size(ClientSize.Width,(int)Math.Round(ClientSize.Width*9.0/16));
                hideBar=DateTime.UtcNow.AddSeconds(2);
            }else{miniBar.Hide();Opacity=previousOpacity;}
        }
        [StructLayout(LayoutKind.Sequential)]
        struct WindowEdges {public int left,top,right,bottom;}
        bool DesktopMessage(ref Message m){
            if(m.Msg==0x312 && keysRegistered){
                int index=m.WParam.ToInt32()-710;
                if(index>=0 && index<mediaCommands.Length){PlayerAction(mediaCommands[index]);return true;}
            }
            if(m.Msg!=0x214 || !mini || !desktopPrefs.lockRatio)return false;
            var r=(WindowEdges)Marshal.PtrToStructure(m.LParam,typeof(WindowEdges));
            int side=m.WParam.ToInt32(),dx=Width-ClientSize.Width,dy=Height-ClientSize.Height;
            int width=side==3||side==6?(int)Math.Round((r.bottom-r.top-dy)*16.0/9):r.right-r.left-dx;
            width=Math.Max(width,Math.Max(MinimumSize.Width-dx,(int)Math.Ceiling((MinimumSize.Height-dy)*16.0/9)));
            int height=(int)Math.Round(width*9.0/16)+dy;width+=dx;
            if(side==1||side==4||side==7)r.left=r.right-width;else r.right=r.left+width;
            if(side>=3 && side<=5)r.top=r.bottom-height;else r.bottom=r.top+height;
            Marshal.StructureToPtr(r,m.LParam,false);m.Result=new IntPtr(1);return true;
        }
        // MediaSource exposes codec declarations but not the stream URL here.
        const string CodecObserver=@"(()=>{
          if(window!==top||!window.MediaSource)return;
          const add=MediaSource.prototype.addSourceBuffer,types=new WeakMap();
          MediaSource.prototype.addSourceBuffer=function(type){
            const buffer=add.call(this,type),known=types.get(this)||new Set();
            known.add(String(type).slice(0,90));types.set(this,known);
            window.frMediaTypes=[...known].slice(-2);return buffer;
          };
        })()";
        const string StatsScript=@"(()=>{
          const v=document.querySelector('video');if(!v)return 'Waiting for video…';
          const q=v.getVideoPlaybackQuality?.(),net=navigator.connection;
          let ahead=0;
          for(let i=0;i<v.buffered.length;i++)if(v.buffered.start(i)<=v.currentTime&&v.currentTime<=v.buffered.end(i))ahead=v.buffered.end(i)-v.currentTime;
          const bytes=(v.webkitVideoDecodedByteCount||0)+(v.webkitAudioDecodedByteCount||0),t=v.currentTime,last=window.frStatsLast;
          window.frStatsLast={v,t,bytes};
          const rate=last&&last.v===v&&t>last.t&&t-last.t<4&&bytes>last.bytes?((bytes-last.bytes)*8/(t-last.t)/1e6).toFixed(2)+' Mb/s':'—';
          const codec=window.frMediaTypes?.join('\n')||v.querySelector('source')?.type||'Codec unavailable';
          const connection=location.protocol==='about:'?'Local file':!navigator.onLine?'Offline':(net?.effectiveType||'Online')+(net?.rtt?'  ·  '+net.rtt+' ms estimated RTT':'');
          return [v.videoWidth+' × '+v.videoHeight+'   ·   '+rate+'   ·   '+(q?.droppedVideoFrames??'—')+' dropped',
            codec,ahead.toFixed(1)+'s buffered   ·   '+(v.readyState<3?'Buffering':v.paused?'Paused':'Playing'),connection].join('\n');
        })()";
        void ToggleStats(){
            if(stats.Visible){stats.Hide();return;}
            if(!CanMini)return;
            stats.Text="Reading playback…";stats.Show();stats.BringToFront();RefreshStats();
        }
        async void RefreshStats(){
            if(!CanMini){stats.Hide();return;}
            if(statsPending)return;
            var player=localView??web;
            if(player.CoreWebView2==null)return;
            statsPending=true;
            try{
                var text=json.Deserialize<string>(await player.ExecuteScriptAsync(StatsScript));
                if(IsDisposed || player!=(localView??web) || !stats.Visible)return;
                stats.MaximumSize=new Size(Math.Max(240,ClientSize.Width-32),190);
                stats.Location=new Point(14,(caption.Visible?caption.Bottom:0)+54);
                stats.Text=string.IsNullOrEmpty(text)?"Waiting for video…":text.Substring(0,Math.Min(400,text.Length))+
                    (localView==null && desktopPrefs.fastRoute?"\nPlaying from "+server.Host:"");
                stats.BringToFront();
            }catch(InvalidOperationException){}catch(ArgumentException){}
            finally{statsPending=false;}
        }
    }
}

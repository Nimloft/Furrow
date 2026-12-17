using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        // An owned, non-activating alpha window keeps the video at full size
        // and leaves the D3D output and Windows media session with mpv.
        sealed partial class Hud : Form
        {
            readonly Furrow player;
            readonly Timer pulse=new Timer{Interval=45};
            readonly List<Tuple<Rectangle,Action,string>> hits=new List<Tuple<Rectangle,Action,string>>();
            Point pointer, last;
            DateTime activity=DateTime.UtcNow;
            string menu="";
            int scroll, fade=255;
            bool dirty=true, dragging;
            Rectangle seek;
            Graphics canvas;
            Bitmap frame;
            Color ink,accent,soft,white;
            internal void ApplyPalette()
            {
                var theme=player.Palette;
                ink=RGB(theme.Panel);
                accent=RGB(theme.Primary);
                soft=RGB(theme.Muted);
                white=RGB(theme.Text);
                dirty=true;
            }

            protected override bool ShowWithoutActivation { get {return true;} }
            protected override CreateParams CreateParams {
                get {var cp=base.CreateParams;cp.ExStyle|=0x80000|0x08000000|0x80;return cp;}
            }
            public Hud(Furrow owner)
            {
                player=owner;
                ApplyPalette();
                FormBorderStyle=FormBorderStyle.None;
                StartPosition=FormStartPosition.Manual;
                ShowInTaskbar=false;
                Owner=player;
                pulse.Tick+=delegate{UpdateFrame();};
                pulse.Start();
                MouseDown+=(s,e)=>{
                    if(e.Button!=MouseButtons.Left)return;
                    if(menu=="" && seek.Contains(e.Location)){
                        Capture=dragging=true;return;
                    }
                    var hit=Hit(e.Location);
                    if(hit!=null)hit.Item2();
                    else if(menu!="")Open("");
                    else player.Command("cycle","pause");
                    dirty=true;
                };
                MouseUp+=(s,e)=>{
                    if(!dragging)return;
                    Capture=dragging=false;
                    player.Command("seek",Seconds(Math.Max(0,Math.Min(100,(e.X-seek.X)*100.0/seek.Width))),"absolute-percent+exact");
                };
                MouseWheel+=(s,e)=>{if(menu!=""){scroll=Math.Max(0,scroll-Math.Sign(e.Delta));dirty=true;}};
                player.LocationChanged+=Reposition;
                player.SizeChanged+=Reposition;
            }

            protected override void Dispose(bool disposing)
            {
                if(disposing){
                    pulse.Dispose();
                    if(frame!=null)frame.Dispose();
                    player.LocationChanged-=Reposition;
                    player.SizeChanged-=Reposition;
                }
                base.Dispose(disposing);
            }

            void Reposition(object sender,EventArgs args){dirty=true;}
            public void RefreshState(){dirty=true;}
            internal void Open(string value){menu=menu==value?"":value;scroll=0;dirty=true;}
            public bool CloseMenu(){if(menu=="")return false;Open("");return true;}
            Tuple<Rectangle,Action,string> Hit(Point point){return hits.FindLast(h=>h.Item1.Contains(point));}
            internal bool Intro {get{return player.introEnd>player.introStart && player.position+player.offset>=player.introStart && player.position+player.offset<player.introEnd;}}
            internal bool UpNext {
                get {
                    double duration=player.Number("duration");
                    return player.hasNext && ((player.credits>0 && player.position+player.offset>=player.credits) ||
                        (duration>0 && duration-player.position<=30));
                }
            }

            void UpdateFrame()
            {
                if(player.surface==null || player.WindowState==FormWindowState.Minimized || !player.Visible || !player.Enabled){
                    Hide();return;
                }
                var bounds=player.surface.RectangleToScreen(player.surface.ClientRectangle);
                if(bounds.Width<400 || bounds.Height<190)return;
                var mouse=MousePosition;
                if(last!=mouse){last=mouse;if(bounds.Contains(mouse)){activity=DateTime.UtcNow;dirty=true;}}
                double idle=(DateTime.UtcNow-activity).TotalMilliseconds;
                int alpha=(menu!="" || dragging || player.Number("pause")==1 || player.stalled || Intro || UpNext)?
                    255:(int)Math.Max(0,Math.Min(255,(3000-idle)*1.3));
                if(alpha==0){if(Visible)Hide();fade=0;return;}
                if(alpha!=fade){fade=alpha;dirty=true;}
                if(!dirty)return;
                dirty=false;
                int height=Math.Min(bounds.Height,menu==""?218:550);
                bounds.Y=bounds.Bottom-height;bounds.Height=height;
                pointer=new Point(mouse.X-bounds.X,mouse.Y-bounds.Y);
                if(player.Opacity>0){
                    if(frame==null || frame.Width!=bounds.Width || frame.Height!=height){
                        if(frame!=null)frame.Dispose();
                        frame=new Bitmap(bounds.Width,height,PixelFormat.Format32bppPArgb);
                    }
                    Render(bounds.Width,height,frame);
                    Present(frame,bounds.Location,(byte)alpha);
                    if(!Visible)Show();
                }
                Cursor=Hit(pointer)!=null || seek.Contains(pointer)?Cursors.Hand:Cursors.Default;
            }

            void LabelText(string text,Rectangle box,float size,Color color,bool centered=false,bool bold=false,bool symbol=false)
            {
                using(var font=new Font(symbol?"Segoe MDL2 Assets":"Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                using(var brush=new SolidBrush(color))
                using(var format=new StringFormat{Alignment=centered?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,
                    FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
                    canvas.DrawString(text,font,brush,box,format);
            }
            void Round(Rectangle r,int radius,Color color)
            {
                int d=radius*2;
                using(var path=new GraphicsPath())
                using(var brush=new SolidBrush(color)){
                    path.AddArc(r.Left,r.Top,d,d,180,90);
                    path.AddArc(r.Right-d,r.Top,d,d,270,90);
                    path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
                    path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
                    path.CloseFigure();canvas.FillPath(brush,path);
                }
            }
            void DrawIcon(int x,int y,string glyph,string name,Action run,int size=40,bool primary=false)
            {
                var box=new Rectangle(x-size/2,y-size/2,size,size);
                hits.Add(Tuple.Create(box,run,name));
                bool hover=box.Contains(pointer);
                if(primary || hover || name==menu)
                    Round(box,size/2,primary?(hover?accent:white):Color.FromArgb(65,white));
                LabelText(glyph,box,primary?23:19,primary?ink:white,true,false,true);
            }
            void Skip(int x,int y,int amount)
            {
                var r=new Rectangle(x-22,y-22,44,44);
                hits.Add(Tuple.Create(r,new Action(()=>player.Command("seek",amount.ToString())),amount+" seconds"));
                if(r.Contains(pointer))Round(r,22,Color.FromArgb(50,white));
                using(var pen=new Pen(white,1.7f)){
                    canvas.DrawArc(pen,x-12,y-11,24,24,amount<0?-105:-75,amount<0?310:-310);
                    int sign=Math.Sign(amount);
                    canvas.DrawLines(pen,new[]{new Point(x,y-15),new Point(x+5*sign,y-10),new Point(x-1*sign,y-7)});
                }
                LabelText(Math.Abs(amount).ToString(),new Rectangle(x-12,y-9,24,21),10,white,true,true);
            }

            internal Bitmap Render(int w,int h,Bitmap target=null)
            {
                var bitmap=target??new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                using(canvas=Graphics.FromImage(bitmap)){
                    if(target!=null)canvas.Clear(Color.Transparent);
                    canvas.SmoothingMode=SmoothingMode.AntiAlias;
                    canvas.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    hits.Clear();
                    var band=new Rectangle(0,h-216,w,217);
                    using(var brush=new LinearGradientBrush(band,Color.FromArgb(0,0,0,0),Color.FromArgb(246,RGB(player.Palette.Base)),90f))
                        canvas.FillRectangle(brush,band);
                    int y=h-48, center=w/2, pad=w>900?30:16;
                    bool narrow=w<920;
                    double duration=player.Number("duration");
                    seek=new Rectangle(pad,h-104,w-pad*2,24);
                    double ratio=duration>0?Math.Min(1,player.position/duration):0;
                    if(dragging)ratio=Math.Max(0,Math.Min(1,(pointer.X-pad)/(double)seek.Width));
                    int head=pad+(int)(seek.Width*ratio);
                    using(var track=new Pen(Color.FromArgb(102,white),4))
                    using(var played=new Pen(accent,4)){
                        canvas.DrawLine(track,pad,h-92,w-pad,h-92);
                        canvas.DrawLine(played,pad,h-92,head,h-92);
                    }
                    canvas.FillEllipse(Brushes.White,head-6,h-98,12,12);
                    DrawIcon(pad+16,y,"\uE72B","Back",player.FinishTitle);
                    int left=pad+47, textWidth=center-left-124;
                    LabelText(string.IsNullOrEmpty(player.title)?player.web.CoreWebView2.DocumentTitle:player.title,
                        new Rectangle(left,y-32,textWidth,24),16,white,false,true);
                    LabelText(player.episode,new Rectangle(left,y-9,textWidth,20),13,soft);
                    LabelText(Stamp((dragging?duration*ratio:player.position)+player.offset)+"  /  "+Stamp(duration+player.offset),
                        new Rectangle(left,y+10,textWidth,21),12,soft);
                    bool paused=player.Number("pause")==1;
                    DrawIcon(center,y,paused?"\uE768":"\uE769",paused?"Play":"Pause",()=>player.Command("cycle","pause"),54,true);
                    Skip(center-57,y,-10);Skip(center+57,y,30);
                    if(player.hasNext && !narrow)DrawIcon(center+109,y,"\uE893","Next episode",player.NextEpisode);
                    int right=w-pad-18,step=narrow?38:48;
                    DrawIcon(right,y,player.fullscreen?"\uE73F":"\uE740","Fullscreen",()=>player.Shortcut(Keys.F11));
                    DrawIcon(right-step,y,"\uE712","More",()=>Open("More"));
                    DrawIcon(right-step*2,y,"\uE7F0","Subtitles",()=>Open("Subtitles"));
                    DrawIcon(right-step*3,y,"\uE8D6","Audio",()=>Open("Audio"));
                    if(w>1010){
                        DrawIcon(right-step*4,y,player.Property("mute")=="yes"?"\uE74F":"\uE767","Mute",()=>player.Command("cycle","mute"));
                        var vol=new Rectangle(right-step*4-118,y-12,90,24);
                        canvas.FillRectangle(Brushes.Gray,vol.Left,y-2,90,4);
                        canvas.FillRectangle(Brushes.White,vol.Left,y-2,(int)Math.Max(0,Math.Min(90,player.Number("volume")*.9)),4);
                        hits.Add(Tuple.Create(vol,new Action(()=>player.Command("set","volume",Seconds((pointer.X-vol.Left)/.9))),"Volume"));
                    }
                    if(menu!="")MenuPanel(w,h);
                    else{
                        var hovered=Hit(pointer);
                        if(hovered!=null || seek.Contains(pointer)){
                            string tip=hovered!=null?hovered.Item3:Stamp(duration*(pointer.X-pad)/seek.Width+player.offset);
                            var box=new Rectangle(Math.Min(w-146,Math.Max(6,pointer.X-70)),h-144,140,31);
                            Round(box,9,ink);LabelText(tip,box,13,white,true);
                        }
                        if(Intro || UpNext || player.suggestRoute || player.stalled){
                            var box=new Rectangle(w-pad-196,h-198,196,44);
                            string label=Intro?"Skip intro   ›":UpNext?"Up next   ›":player.suggestRoute?"Try another route":"Buffering…";
                            Round(box,12,box.Contains(pointer)?accent:white);LabelText(label,box,15,ink,true,true);
                            hits.Add(Tuple.Create(box,new Action(()=>{
                                if(Intro)player.Command("seek",Seconds(Math.Max(0,player.introEnd-player.offset)),"absolute+exact");
                                else if(UpNext)player.NextEpisode();
                                else if(player.suggestRoute){player.suggestRoute=false;player.RouteChoice();}
                            }),label));
                        }
                    }
                }
                return bitmap;
            }

            void MenuPanel(int w,int h)
            {
                var items=new List<Tuple<string,Action>>();
                if(menu=="More"){
                    items.Add(Tuple.Create("What did they say?     F6",new Action(player.ReplayDialogue)));
                    if(player.hasNext)items.Add(Tuple.Create("Next episode",new Action(player.NextEpisode)));
                    items.Add(Tuple.Create("Mute / unmute",new Action(()=>player.Command("cycle","mute"))));
                    items.Add(Tuple.Create("Playback Inspector       F3",new Action(player.PlaybackStatus)));
                    if(player.localMovie==null && Omega(player.server))items.Add(Tuple.Create("Omega routes",new Action(player.RouteChoice)));
                    if(player.localMovie==null)items.Add(Tuple.Create("Switch to web player",new Action(player.WebPlayer)));
                    if(player.localMovie==null){
                        items.Add(Tuple.Create("Save moment     B",new Action(()=>player.StudioAction(true))));
                        items.Add(Tuple.Create("Director view     F9",new Action(()=>player.StudioAction(false))));
                    }
                }else{
                    bool sub=menu=="Subtitles";
                    string key=sub?"sid":"aid";
                    if(sub)items.Add(Tuple.Create((player.Property(key)=="no"?"✓   ":"")+"Off",new Action(()=>player.Command("set","sid","no"))));
                    int count=(int)player.Number("track-list/count");
                    for(int i=0;i<count;i++){
                        string prefix="track-list/"+i+"/";
                        if(player.Property(prefix+"type")!=(sub?"sub":"audio"))continue;
                        string id=player.Property(prefix+"id"), lang=player.Property(prefix+"lang"), name=player.Property(prefix+"title");
                        string label=(player.Property(prefix+"selected")=="yes"?"✓   ":"")+
                            (lang=="—"?"Track "+id:lang.ToUpperInvariant())+"   "+(name=="—"?player.Property(prefix+"codec"):name);
                        items.Add(Tuple.Create(label,new Action(()=>player.Command("set",key,id))));
                    }
                }
                int visible=Math.Min(items.Count,Math.Max(1,(h-182)/38));
                scroll=Math.Min(scroll,items.Count-visible);
                var panel=new Rectangle(w-354,h-172-visible*38,330,62+visible*38);
                Round(panel,16,Color.FromArgb(248,ink));
                hits.Add(Tuple.Create(panel,new Action(()=>{}),""));
                LabelText(menu,new Rectangle(panel.Left+18,panel.Top+8,200,34),16,white,false,true);
                if(items.Count>visible){
                    DrawIcon(w-94,panel.Top+26,"\uE70E","Previous tracks",()=>scroll=Math.Max(0,scroll-1),30);
                    DrawIcon(w-56,panel.Top+26,"\uE70D","More tracks",()=>scroll++,30);
                }
                for(int i=0;i<visible;i++){
                    var item=items[scroll+i];
                    var r=new Rectangle(panel.Left+10,panel.Top+47+i*38,310,37);
                    if(r.Contains(pointer))Round(r,8,Color.FromArgb(40,white));
                    hits.Add(Tuple.Create(r,new Action(()=>{Open("");item.Item2();}),item.Item1));
                    r.Inflate(-9,0);LabelText(item.Item1,r,14,item.Item1.StartsWith("✓")?accent:white);
                }
            }

            [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dest,ref Point origin,ref Size size,IntPtr source,ref Point from,int key,ref int blend,int flags);
            [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
            [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
            [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
            [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
            internal bool Present(Bitmap image,Point origin,byte opacity)
            {
                var dc=CreateCompatibleDC(IntPtr.Zero);
                var bitmap=image.GetHbitmap(Color.FromArgb(0));
                var old=SelectObject(dc,bitmap);
                try{
                    var size=image.Size;
                    var from=Point.Empty;
                    int blend=(1<<24)|(opacity<<16); // AC_SRC_ALPHA and constant opacity
                    return UpdateLayeredWindow(Handle,IntPtr.Zero,ref origin,ref size,dc,ref from,0,ref blend,2);
                }finally{SelectObject(dc,old);DeleteObject(bitmap);DeleteDC(dc);}
            }
        }
    }
}

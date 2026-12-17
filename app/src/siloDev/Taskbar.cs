using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Thumb {
            public uint mask,id,bitmap;
            public IntPtr icon;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string tip;
            public uint flags;
        }
        // ITaskbarList3 inherits the first six entries from ITaskbarList and ITaskbarList2.
        [ComImport,Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface TaskbarApi {
            void HrInit();
            void AddTab(IntPtr h);void DeleteTab(IntPtr h);void ActivateTab(IntPtr h);
            void SetActiveAlt(IntPtr h);void MarkFullscreenWindow(IntPtr h,bool full);
            void SetProgressValue(IntPtr h,ulong value,ulong total);
            void SetProgressState(IntPtr h,uint state);
            void RegisterTab(IntPtr h, IntPtr owner);void UnregisterTab(IntPtr h);
            void SetTabOrder(IntPtr h,IntPtr before);void SetTabActive(IntPtr h,IntPtr owner,uint flags);
            void ThumbBarAddButtons(IntPtr h,uint count,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=1)]Thumb[] buttons);
            void ThumbBarUpdateButtons(IntPtr h,uint count,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=1)]Thumb[] buttons);
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
        static readonly int taskbarReady=RegisterWindowMessage("TaskbarButtonCreated");
        TaskbarApi taskbar;
        int barState=-1;
        bool buttonsAdded,readingVideo;
        readonly Timer barTimer=new Timer{Interval=750};
        static IntPtr ThumbIcon(string glyph){
            using(var b=new Bitmap(32,32))
            using(var g=Graphics.FromImage(b))
            using(var font=new Font("Segoe MDL2 Assets",23,GraphicsUnit.Pixel))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString(glyph,font,Brushes.White,new Rectangle(0,0,32,32),format);
                return b.GetHicon();
            }
        }
        void ShowProgress(double seconds,double duration,bool paused,bool next){
            if(taskbar==null || IsDisposed)return;
            bool visible=duration>0 && seconds>=0 && !double.IsInfinity(duration);
            int state=visible?(paused?1:2)+(next?4:0):0;
            try{
                if(state!=barState){
                    taskbar.SetProgressState(Handle,visible?(paused?8u:2u):0u);
                    if(visible || buttonsAdded){
                        var buttons=new Thumb[3];
                        string[] glyphs={"\uE892",paused?"\uE768":"\uE769","\uE893"};
                        string[] labels={"Back 10 seconds",paused?"Play":"Pause",next?"Next episode":"Forward 10 seconds"};
                        try{
                            for(int i=0;i<3;i++)buttons[i]=new Thumb{mask=14,id=(uint)(3200+i),icon=ThumbIcon(glyphs[i]),tip=labels[i],flags=visible?0u:8u};
                            if(buttonsAdded)taskbar.ThumbBarUpdateButtons(Handle,3,buttons);
                            else taskbar.ThumbBarAddButtons(Handle,3,buttons);
                            buttonsAdded=true;
                        }finally{foreach(var b in buttons)if(b.icon!=IntPtr.Zero)DestroyIcon(b.icon);}
                    }
                    barState=state;
                }
                if(visible)taskbar.SetProgressValue(Handle,(ulong)(Math.Min(1,seconds/duration)*1000),1000);
            }catch(COMException){barState=-1;}catch(UnauthorizedAccessException){barState=-1;}
        }
        void TaskbarInit(){
            try{
                taskbar=(TaskbarApi)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090")));
                taskbar.HrInit();
            }catch(COMException){taskbar=null;}catch(InvalidCastException){taskbar=null;}
            barTimer.Tick+=async delegate{
                if(readingVideo || IsDisposed)return;
                if(mpv!=IntPtr.Zero){ShowProgress(position,Number("duration"),Number("pause")==1,hasNext);return;}
                if(!web.Visible || watchPage==null || web.CoreWebView2==null){ShowProgress(0,0,false,false);return;}
                readingVideo=true;
                var page=watchPage;
                try{
                    var raw=await web.ExecuteScriptAsync("window.frControl?.('state')||null");
                    if(page!=watchPage || mpv!=IntPtr.Zero || IsDisposed)return;
                    var data=new JavaScriptSerializer().Deserialize<double[]>(raw);
                    if(data!=null && data.Length==4)ShowProgress(data[0],data[1],data[2]==1,data[3]==1);
                    else ShowProgress(0,0,false,false);
                }catch(InvalidOperationException){}catch(ArgumentException){}
                finally{readingVideo=false;}
            };
            barTimer.Start();
            FormClosed+=delegate{
                barTimer.Dispose();
                if(taskbar!=null){Marshal.ReleaseComObject(taskbar);taskbar=null;}
            };
        }
        bool TaskbarMessage(Message m){
            if(m.Msg==taskbarReady){buttonsAdded=false;barState=-1;return false;}
            if(m.Msg!=0x111 || ((m.WParam.ToInt64()>>16)&65535)!=0x1800)return false;
            int button=(int)(m.WParam.ToInt64()&65535)-3200;
            if(button<0 || button>2)return false;
            PlayerAction(button==0?"rewind":button==1?"toggle":"next");
            return true;
        }
        void PlayerAction(string action){
            if(mpv==IntPtr.Zero){if(watchPage!=null)WebAction(action);return;}
            if(action=="surf"){if(localMovie==null)WebAction(action);return;}
            switch(action){
                case "replay":ReplayDialogue();break;
                case "toggle":Command("cycle","pause");break;
                case "rewind":Command("seek","-10");break;
                case "next":if(hasNext)NextEpisode();else Command("seek","10");break;
                case "forward":Command("seek","10");break;
                case "louder":Command("add","volume","5");break;
                case "quieter":Command("add","volume","-5");break;
                case "subs":Command("cycle","sid");break;
            }
        }
    }
}

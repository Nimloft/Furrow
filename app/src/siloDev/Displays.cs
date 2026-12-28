using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // Screens by their stable monitor path, and Windows HDR for each one.
    internal sealed partial class Furrow {
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref uint paths,[In,Out]byte[] path,ref uint modes,[In,Out]byte[] mode,IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo([In,Out]byte[] packet);
        [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo([In]byte[] packet);
        internal sealed class Display {
            public string device,name,path;
            public byte[] adapter;
            public int target;
            public bool hdr,hdrOn,separateHdr;
        }
        static byte[] DisplayPacket(int type,int size,byte[] adapter,int id){
            var b=new byte[size];
            BitConverter.GetBytes(type).CopyTo(b,0);BitConverter.GetBytes(size).CopyTo(b,4);
            adapter.CopyTo(b,8);BitConverter.GetBytes(id).CopyTo(b,16);
            return b;
        }
        static string DisplayText(byte[] b,int start,int bytes){return Encoding.Unicode.GetString(b,start,bytes).Split('\0')[0];}
        static List<Display> ReadDisplays(){
            const int pathSize=72,modeSize=64;
            var list=new List<Display>();
            uint paths,modes;
            if(GetDisplayConfigBufferSizes(2,out paths,out modes)!=0)return list;
            var path=new byte[paths*pathSize];var mode=new byte[modes*modeSize];
            if(QueryDisplayConfig(2,ref paths,path,ref modes,mode,IntPtr.Zero)!=0)return list;
            for(int i=0;i<paths;i++){
                int at=i*pathSize;
                var d=new Display{adapter=path.Skip(at+20).Take(8).ToArray(),target=BitConverter.ToInt32(path,at+28)};
                var source=DisplayPacket(1,84,path.Skip(at).Take(8).ToArray(),BitConverter.ToInt32(path,at+8));
                var name=DisplayPacket(2,420,d.adapter,d.target);
                if(DisplayConfigGetDeviceInfo(source)!=0 || DisplayConfigGetDeviceInfo(name)!=0)continue;
                d.device=DisplayText(source,20,64);d.name=DisplayText(name,36,128);d.path=DisplayText(name,164,256);
                // Windows 11 24H2 separates HDR from wide colour. Older versions have one switch.
                var color=DisplayPacket(15,36,d.adapter,d.target);
                if(DisplayConfigGetDeviceInfo(color)==0){
                    int bits=BitConverter.ToInt32(color,20);
                    d.separateHdr=true;d.hdr=(bits&16)!=0 && (bits&8)==0;d.hdrOn=(bits&32)!=0;
                }else{
                    color=DisplayPacket(9,32,d.adapter,d.target);
                    if(DisplayConfigGetDeviceInfo(color)==0){
                        int bits=BitConverter.ToInt32(color,20);
                        d.hdr=(bits&1)!=0 && (bits&8)==0;d.hdrOn=(bits&2)!=0;
                    }
                }
                if(d.name=="")d.name=d.device.Replace(@"\\.\","");
                list.Add(d);
            }
            return list;
        }
        static bool WriteHdr(Display d,bool on){
            var packet=DisplayPacket(d.separateHdr?16:10,24,d.adapter,d.target);
            packet[20]=(byte)(on?1:0);
            return DisplayConfigSetDeviceInfo(packet)==0;
        }
#if SMOKE
        Func<List<Display>> displays=ReadDisplays;
        Func<Display,bool,bool> setHdr=(d,on)=>{throw new InvalidOperationException("Unexpected display change");};
#else
        readonly Func<List<Display>> displays=ReadDisplays;
        readonly Func<Display,bool,bool> setHdr=WriteHdr;
#endif
        Screen FullscreenTarget(){
            var here=Screen.FromControl(this);
            if(string.IsNullOrEmpty(desktopPrefs.screen))return here;
            var chosen=displays().FirstOrDefault(x=>x.path==desktopPrefs.screen);
            return (chosen==null?null:Screen.AllScreens.FirstOrDefault(x=>x.DeviceName==chosen.device))??here;
        }

        // The display Furrow switched to HDR, until it is switched back.
        Display hdrDisplay;
        bool hdrPolling;
        DateTime hdrIdle;
        string HdrMarker {get{return Path.Combine(home,"hdr-display.txt");}}
        bool HdrReady {get{return desktopPrefs.autoHdr && displays().Any(x=>x.hdr);}}
        bool EnableHdr(){
            if(!desktopPrefs.autoHdr || hdrDisplay!=null)return hdrDisplay!=null;
            var device=Screen.FromControl(this).DeviceName;
            var d=displays().FirstOrDefault(x=>x.device==device);
            if(d==null || !d.hdr || d.hdrOn)return d!=null && d.hdrOn;
            // Remember it first, so HDR is turned off even after a crash.
            try{File.WriteAllText(HdrMarker,d.path);}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
            if(!setHdr(d,true)){ClearHdrMarker();Log("Windows did not turn on HDR.");return false;}
            hdrDisplay=d;hdrIdle=DateTime.MaxValue;Log("HDR turned on for playback.");
            return true;
        }
        void ClearHdrMarker(){try{File.Delete(HdrMarker);}catch(IOException){}catch(UnauthorizedAccessException){}}
        void RestoreHdr(){
            var d=hdrDisplay;if(d==null)return;
            // The display can have moved to another port or been switched off meanwhile.
            var now=displays().FirstOrDefault(x=>x.path==d.path);
            if(now!=null && now.hdrOn && !setHdr(now,false)){
                Log("Windows did not turn off HDR. Trying again soon.");hdrIdle=DateTime.UtcNow.AddSeconds(30);return;
            }
            hdrDisplay=null;ClearHdrMarker();Log("HDR turned off after playback.");
        }
        void RecoverHdr(){
            try{
                if(!File.Exists(HdrMarker))return;
                var path=File.ReadAllText(HdrMarker);
                hdrDisplay=displays().FirstOrDefault(x=>x.path==path);
                if(hdrDisplay!=null)RestoreHdr();
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        async void HdrTick(){
            if(hdrDisplay!=null){
                if(watchPage!=null || localView!=null)hdrIdle=DateTime.MaxValue;
                // The next episode or another title often follows at once.
                else if(hdrIdle==DateTime.MaxValue)hdrIdle=DateTime.UtcNow.AddSeconds(5);
                else if(DateTime.UtcNow>hdrIdle)RestoreHdr();
                return;
            }
            if(!desktopPrefs.autoHdr || hdrPolling || watchPage==null || localView!=null || !WebAvailable || web.CoreWebView2==null)return;
            hdrPolling=true;
            try{
                if(await web.ExecuteScriptAsync("window.frHdr?.wanted===true")=="true" && !IsDisposed && watchPage!=null && !EnableHdr())
                    await web.ExecuteScriptAsync("window.frHdr?.release()");
            }catch(InvalidOperationException){}
            finally{hdrPolling=false;}
        }
    }
}

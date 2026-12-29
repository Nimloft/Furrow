using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // WebView2 plays sound from its own process, so Windows would list it as msedgewebview2.
    // Give those sound sessions Furrow's name and icon. Volume and output stay as they are.
    internal static class AudioSessions {
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator{}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices {[PreserveSig] int EnumAudioEndpoints(int flow,int states,out ICollection devices);}
        [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICollection {[PreserveSig] int GetCount(out int count);[PreserveSig] int Item(int index,out IDevice device);}
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice {[PreserveSig] int Activate(ref Guid id,int context,IntPtr options,[MarshalAs(UnmanagedType.IUnknown)] out object result);}
        [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IManager {void GetAudioSessionControl();void GetSimpleAudioVolume();[PreserveSig] int GetSessionEnumerator(out ISessions sessions);}
        [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISessions {[PreserveSig] int GetCount(out int count);[PreserveSig] int GetSession(int index,out ISession session);}
        [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISession {
            [PreserveSig] int GetState(out int state);
            [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name,ref Guid source);
            [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
            [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path,ref Guid source);
            void GetGroupingParam();void SetGroupingParam();void RegisterNotification();void UnregisterNotification();
            void GetSessionIdentifier();void GetSessionInstanceIdentifier();
            [PreserveSig] int GetProcessId(out int id);
        }
        static void Release(object x){if(x!=null)Marshal.ReleaseComObject(x);}
        // Calls visit for each sound session of these processes, on every active output.
        static void Each(ICollection<int> processes,Action<ISession> visit){
            IDevices devices=null;ICollection list=null;
            try{
                devices=(IDevices)new DeviceEnumerator();
                int count;
                if(devices.EnumAudioEndpoints(0,1,out list)!=0 || list.GetCount(out count)!=0)return;
                for(int i=0;i<count;i++){
                    IDevice device=null;object manager=null;ISessions sessions=null;
                    try{
                        var id=typeof(IManager).GUID;int total;
                        if(list.Item(i,out device)!=0 || device.Activate(ref id,23,IntPtr.Zero,out manager)!=0 ||
                            ((IManager)manager).GetSessionEnumerator(out sessions)!=0 || sessions.GetCount(out total)!=0)continue;
                        for(int n=0;n<total;n++){
                            ISession session=null;
                            try{
                                int owner;
                                if(sessions.GetSession(n,out session)==0 && session.GetProcessId(out owner)>=0 && processes.Contains(owner))visit(session);
                            }finally{Release(session);}
                        }
                    }finally{Release(sessions);Release(manager);Release(device);}
                }
            }finally{Release(list);Release(devices);}
        }
        internal static int Name(ICollection<int> processes,string name,string icon){
            int changed=0;var source=Guid.Empty;
            Each(processes,session=>{
                string now;
                if(session.GetDisplayName(out now)!=0 || now==name)return;
                if(session.SetDisplayName(name,ref source)==0 && session.SetIconPath(icon,ref source)==0)changed++;
            });
            return changed;
        }
#if SMOKE
        internal static List<string> Names(ICollection<int> processes){
            var found=new List<string>();
            Each(processes,session=>{
                string name,icon;session.GetDisplayName(out name);session.GetIconPath(out icon);
                found.Add(name+"|"+icon);
            });
            return found;
        }
#endif
    }
    internal sealed partial class Furrow {
        bool namingAudio;
        // Each title can open a new sound session, so look again while something plays.
        async void AudioTick(){
            if(namingAudio || IsDisposed)return;
            namingAudio=true;
            try{
                var views=new[]{web,localView};
                if(!views.Any(x=>x!=null && x.CoreWebView2!=null && x.CoreWebView2.IsDocumentPlayingAudio))return;
                var processes=BrowserProcesses();var icon=Application.ExecutablePath;
                await Task.Run(()=>AudioSessions.Name(processes,AppName,icon));
            }catch(Exception e){if(!audioLogged && !IsDisposed){audioLogged=true;Log("Sound name: "+e.Message);}}
            finally{namingAudio=false;}
        }
        bool audioLogged;
        int[] BrowserProcesses(){return web.CoreWebView2.Environment.GetProcessInfos().Select(x=>x.ProcessId).ToArray();}
    }
}

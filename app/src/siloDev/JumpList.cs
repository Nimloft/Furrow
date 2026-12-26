using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // The taskbar's right-click menu, through the shell itself. The WPF JumpList class changes the
    // DPI awareness of the process, after which WebView2 refuses to create another view.
    internal static class TaskMenu {
        [ComImport,Guid("6332DEBF-87B5-4670-90C0-5E57B408A49E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface DestinationList {
            void SetAppID([MarshalAs(UnmanagedType.LPWStr)]string id);
            void BeginList(out uint slots,ref Guid type,[MarshalAs(UnmanagedType.IUnknown)]out object removed);
            void AppendCategory([MarshalAs(UnmanagedType.LPWStr)]string name,ObjectCollection items);
            void AppendKnownCategory(int category);
            void AddUserTasks([MarshalAs(UnmanagedType.IUnknown)]object items);
            void CommitList();
            void GetRemovedDestinations(ref Guid type,[MarshalAs(UnmanagedType.IUnknown)]out object removed);
            void DeleteList([MarshalAs(UnmanagedType.LPWStr)]string id);
            void AbortList();
        }
        // IObjectCollection inherits the first two entries from IObjectArray.
        [ComImport,Guid("5632B1A4-E38A-400A-928A-D4CD63230295"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ObjectCollection {
            void GetCount(out uint count);
            void GetAt(uint index,ref Guid type,[MarshalAs(UnmanagedType.IUnknown)]out object item);
            void AddObject([MarshalAs(UnmanagedType.IUnknown)]object item);
            void AddFromArray([MarshalAs(UnmanagedType.IUnknown)]object items);
            void RemoveObjectAt(uint index);
            void Clear();
        }
        [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ShellLink {
            void GetPath(IntPtr file,int size,IntPtr data,uint flags);
            void GetIDList(out IntPtr list);void SetIDList(IntPtr list);
            void GetDescription(IntPtr name,int size);void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string name);
            void GetWorkingDirectory(IntPtr folder,int size);void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string folder);
            void GetArguments(IntPtr text,int size);void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string text);
            void GetHotkey(out short key);void SetHotkey(short key);
            void GetShowCmd(out int show);void SetShowCmd(int show);
            void GetIconLocation(IntPtr path,int size,out int icon);void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string path,int icon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string path,uint reserved);
            void Resolve(IntPtr window,uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)]string file);
        }
        [StructLayout(LayoutKind.Sequential,Pack=4)] struct PropertyKey {public Guid format;public uint id;}
        [StructLayout(LayoutKind.Sequential)] struct PropertyValue {public ushort type,a,b,c;public IntPtr value,rest;}
        [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface PropertyStore {
            void GetCount(out uint count);
            void GetAt(uint index,out PropertyKey key);
            void GetValue(ref PropertyKey key,out PropertyValue value);
            void SetValue(ref PropertyKey key,ref PropertyValue value);
            void Commit();
        }
        static object Create(string id){return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id)));}
        // Each entry is a title, a description and the arguments Furrow starts with.
        internal static void Apply(string[][] entries){
            var list=(DestinationList)Create("77F10CF0-3DB5-4966-B520-B7C54FD35ED6");
            try{
                uint slots;object removed;var array=new Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9");
                list.BeginList(out slots,ref array,out removed);
                var items=(ObjectCollection)Create("2D3468C1-36A7-43B6-AC24-D3F02FD9607A");
                foreach(var entry in entries){
                    var link=(ShellLink)Create("00021401-0000-0000-C000-000000000046");
                    link.SetPath(Application.ExecutablePath);link.SetArguments(entry[2]);link.SetDescription(entry[1]);
                    link.SetIconLocation(Application.ExecutablePath,0);
                    var store=(PropertyStore)link;
                    var title=new PropertyKey{format=new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9"),id=2};
                    var value=new PropertyValue{type=31,value=Marshal.StringToCoTaskMemUni(entry[0])};
                    try{store.SetValue(ref title,ref value);store.Commit();}finally{Marshal.FreeCoTaskMem(value.value);}
                    items.AddObject(link);
                }
                list.AddUserTasks(items);list.CommitList();
            }finally{Marshal.ReleaseComObject(list);}
        }
    }
}

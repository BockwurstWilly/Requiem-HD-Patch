using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace RequiemHD {
    partial class StartupTrace {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Entry {
            internal uint size,id,pid,global,local;
            internal IntPtr address;
            internal uint length;
            internal IntPtr module;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] internal string name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string path;
        }
        [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint id);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool Module32FirstW(IntPtr handle,ref Entry e);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool Module32NextW(IntPtr handle,ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        readonly Dictionary<uint,Tuple<uint,string>> ranges=new Dictionary<uint,Tuple<uint,string>>();
        int errors,lastError,peak;
        internal string Location(uint address){
            lock(groups)foreach(var pair in ranges){
                if(address>=pair.Key && address-pair.Key<pair.Value.Item1)
                    return pair.Value.Item2+"+0x"+(address-pair.Key).ToString("X");
            }
            return "unmapped";
        }
        void Error(int code){lock(groups){errors++;lastError=code;}}
        bool Modules(int pid,string directory,List<string> items){
            // TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32 includes WOW64 modules.
            var h=CreateToolhelp32Snapshot(0x18,(uint)pid);
            if(h==new IntPtr(-1)){Error(Marshal.GetLastWin32Error());return false;}
            try{
                var e=new Entry{size=(uint)Marshal.SizeOf(typeof(Entry))};
                if(!Module32FirstW(h,ref e)){Error(Marshal.GetLastWin32Error());return false;}
                int count=0;
                do {
                    count++;
                    string name=e.name.ToLowerInvariant();
                    bool local=string.Equals(Path.GetDirectoryName(e.path),directory,StringComparison.OrdinalIgnoreCase);
                    bool show=allowed.Contains(name);
                    string label=show || name=="kernelbase.dll" || name=="ntdll.dll" || name=="user32.dll" ||
                        name=="3dfx.exe" || name=="requiemglide.exe" || name=="d3d.exe" ? name : "other";
                    ulong address=IntPtr.Size==4 ? unchecked((uint)e.address.ToInt32()) : (ulong)e.address.ToInt64();
                    if(address<=uint.MaxValue)lock(groups)ranges[(uint)address]=Tuple.Create(e.length,label);
                    if(!show)continue;
                    string tag=Path.GetFileNameWithoutExtension(name)+(local?"*":"");
                    if(seen.Add(tag))items.Add(tag);
                } while(Module32NextW(h,ref e));
                int end=Marshal.GetLastWin32Error();
                lock(groups)peak=Math.Max(peak,count);
                if(end!=18){Error(end);return false;}
                return true;
            }finally{CloseHandle(h);}
        }
    }
}

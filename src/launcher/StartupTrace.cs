using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace RequiemHD
{
    // Observe only the game process. A loaded module is not proof of device creation.
    sealed partial class StartupTrace
    {
        static readonly HashSet<string> allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "dinput.dll","glide.dll","glide2x.dll","glide3x.dll","ddraw.dll","d3dimm.dll",
            "dxgi.dll","d3d11.dll","d3d12.dll","d3d9.dll","mss32.dll","dsound.dll",
            "dsoal-aldrv.dll","oggmm.dll","audioses.dll","openal32.dll","winmm.dll"
        };
        readonly HashSet<string> seen = new HashSet<string>();
        readonly List<string> groups = new List<string>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        int reads;
        bool window;
        public StartupTrace(Process game, string directory)
        {
            try {
                var id = game.Id;
                new Thread(()=>Observe(id, directory)){IsBackground=true, Priority=ThreadPriority.BelowNormal}.Start();
            } catch(Exception) { Error(-3); }
        }
        void Observe(int id,string directory)
        {
            try {
                using(var p=Process.GetProcessById(id)){
                    while(clock.ElapsedMilliseconds<5000 && !p.HasExited){
                        p.Refresh();
                        var items=new List<string>();
                        if(!window && p.MainWindowHandle!=IntPtr.Zero){
                            items.Add("window"); window=true;
                        }
                        bool ok=false;
                        try{ok=Modules(id,directory,items);}catch(Exception){Error(-1);}
                        lock(groups){
                            if(ok)reads++;
                            if(items.Count>0)groups.Add(clock.ElapsedMilliseconds+"ms "+string.Join(" ",items));
                        }
                        if(p.WaitForExit(clock.ElapsedMilliseconds<500?80:250))break;
                    }
                }
            }catch(Exception){Error(-2);}
        }
        public string Summary(){
            lock(groups){
                return "Startup ("+reads+" scans, peak "+peak+" modules, errors "+errors+" last "+lastError+", * local DLL): "+(groups.Count==0?"-":string.Join(" / ",groups));
            }
        }
    }
}

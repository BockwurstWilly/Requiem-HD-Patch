using System;
using System.IO;
using System.Diagnostics;
namespace RequiemHD {
static class Checks {
    static int Main(){
        string dir=Environment.CurrentDirectory;
        string config="[Mouse]\r\nRawInput=1\r\nMenuCursorScale=0\r\n";
        File.WriteAllText("reqfix.ini",config);
        Console.WriteLine(Diagnosis.WindowsName());
        for(int i=0;i<4;i++)using(var probe=new Probe(i))
        using(var p=probe.Start(Path.Combine(dir,"child.exe"),dir)){
            var trace=new StartupTrace(p,dir);
            if(!p.WaitForExit(8000))return 9;
            var log=probe.Summary(trace);
            Console.WriteLine(trace.Summary()+"\n"+log);
            if(p.ExitCode!=0)return p.ExitCode;
            if(!trace.Summary().Contains("dinput*") || !log.Contains("C0000094") ||
                !log.Contains("created") || log.Contains("pass-through")!=(i==2) ||
                log.Contains("raw-off")!=(i==1) || log.Contains("raw-window")!=(i==0||i==3) ||
                log.Contains(" subtitles")!=(i==0||i==1) || File.ReadAllText("reqfix.ini")!=config)return 20+i;
        }
        return 0;
    }
}
}

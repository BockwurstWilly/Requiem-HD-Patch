using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Windows.Forms;
using System.Drawing;
using System.Threading;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Management;
using System.Globalization;
using System.Xml;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace RequiemHD {
static class Diagnosis {
    static Process child;
    internal static Probe Session;
    internal static string WindowsName(){
        var v=Environment.OSVersion.Version;
        string os="Windows",release="",build=v.ToString();
        try{
            using(var root=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,Environment.Is64BitOperatingSystem?RegistryView.Registry64:RegistryView.Registry32))
            using(var k=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")){
                if((string)k.GetValue("InstallationType")=="Client" && v.Major==10)
                    os+=v.Build>=22000?" 11":" 10";
                if(k.GetValue("DisplayVersion") is string display)release=" "+Clean(display);
                build=v.Build+"."+(k.GetValue("UBR") is int rev ? rev.ToString() : "?");
            }
        }catch(Exception){}
        return os+release+" (Build "+build+") "+(Environment.Is64BitOperatingSystem?"x64":"x86");
    }
    static StartupTrace trace;
    static string folder, executable;
    static DateTime start;
    const string Recipient = "bockwurstwilly@posteo.de";
    static string L(string de,string en) { return T.German ? de : en; }
    internal static void Track(Process p,string dir,string filename,DateTime utc) {
        child=p; folder=dir; executable=filename; start=utc;
        trace=new StartupTrace(p,dir);
    }
    internal static bool Reportable(int code, double duration) { return code!=0 || duration<30; }
    internal static void Finish() {
        if(child==null)return;
        using(var p=child){
            try {
                p.WaitForExit();
                var stop=p.ExitTime.ToUniversalTime();
                var sec=(stop-start).TotalSeconds;
                if(!Reportable(p.ExitCode,sec) && Session==null)return;
                string exe=executable;
                string outcome=string.Format(CultureInfo.InvariantCulture,
                    "{0} | {1:0.00} s | Exit 0x{2:X8}",exe,sec,p.ExitCode);
                var b=Collect(folder,outcome+"\r\n"+trace.Summary()+(Session==null?"":"\r\n"+Session.Summary(trace)));
                if(!Reportable(p.ExitCode,sec)){
                    Save(b.ToString(),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                    return;
                }
                string fault=null;
                for(int i=0;i<4 && fault==null;i++){
                    if(i>0)Thread.Sleep(750);
                    fault=FindFault(exe,p.Id,start,stop);
                }
                b.AppendLine("Event 1000: "+(fault??L("kein passender Eintrag verfügbar","no matching event available")));
                Present(b.ToString());
            } catch(Exception e){ Failure(folder,"Monitor",e); }
            finally{if(Session!=null){Session.Dispose(); Session=null;}}
        }
    }
    internal static void Failure(string dir,string step,Exception e) {
        Present(Collect(dir,step+" | "+e.GetType().Name+" 0x"+e.HResult.ToString("X8")).ToString());
    }
    internal static string ParseFault(string xml,string exe,int pid) {
        var doc=new XmlDocument { XmlResolver=null };
        doc.LoadXml(xml);
        Func<string,string> val=k=>{
            var n=doc.SelectSingleNode("//*[local-name()='EventData']/*[local-name()='Data' and @Name='"+k+"']");
            return n==null?"":n.InnerText;
        };
        string id=val("ProcessId");
        int found;
        bool hex=id.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
        if(!int.TryParse(hex?id.Substring(2):id,hex?NumberStyles.HexNumber:NumberStyles.Integer,CultureInfo.InvariantCulture,out found)
            || found!=pid || !string.Equals(val("AppName"),exe,StringComparison.OrdinalIgnoreCase))return null;
        string mod=Path.GetFileName(val("ModuleName"));
        if(!Regex.IsMatch(mod,@"^[a-zA-Z0-9._ -]{1,70}$"))mod="?";
        Func<string,string> num=k=>Regex.IsMatch(val(k),@"^(0[xX])?[a-fA-F0-9]{1,16}$")?val(k):"?";
        return mod+" | Exception "+num("ExceptionCode")+" | Offset "+num("FaultingOffset");
    }
    static string FindFault(string exe,int pid,DateTime from,DateTime to) {
        try {
            var q=new EventLogQuery("Application",PathType.LogName,
                "*[System[Provider[@Name='Application Error'] and EventID=1000]]"){ReverseDirection=true};
            using(var reader=new EventLogReader(q)){
                for(int i=0;i<40;i++)using(var record=reader.ReadEvent()){
                    if(record==null)break;
                    if(!record.TimeCreated.HasValue)continue;
                    var t=record.TimeCreated.Value.ToUniversalTime();
                    if(t<from.AddSeconds(-1))break;
                    if(t>to.AddSeconds(12))continue;
                    var r=ParseFault(record.ToXml(),exe,pid);
                    if(r!=null)return r;
                }
            }
        }catch(Exception){}
        return null;
    }
    static string Clean(string value) {
        return value!=null && Regex.IsMatch(value,@"\A[\p{L}\d +().,_%#@-]{1,85}\z") ? value : "?";
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Display {
        public int size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string adapter;
        public int flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string key;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string name,int index,ref Display display,int flags);
    static string DisplayInfo(){
        var s=new StringBuilder();
        try {
            for(int i=0;i<32;i++){
                var dev=new Display{size=Marshal.SizeOf(typeof(Display))};
                if(!EnumDisplayDevices(null,i,ref dev,0))break;
                string driver="?";
                const string prefix=@"\Registry\Machine\";
                if(dev.key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)){
                    using(var key=Registry.LocalMachine.OpenSubKey(dev.key.Substring(prefix.Length)))
                        if(key!=null)driver=Clean(key.GetValue("DriverVersion") as string);
                }
                if ((dev.flags&1)==0)continue;
                string line="Display GPU: "+Clean(dev.adapter)+" | "+driver+
                    ((dev.flags&4)!=0?" | primary":" | active");
                if(!s.ToString().Contains(line))s.AppendLine(line);
            }
        }catch(Exception){}
        return s.ToString();
    }
    static string Adapters(){
        var s=new StringBuilder();
        try {
            using(var query=new ManagementObjectSearcher("SELECT Name,DriverVersion,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate FROM Win32_VideoController"))
            using(var list=query.Get()){
                foreach(ManagementObject gpu in list)using(gpu){
                    s.Append("GPU: "+Clean(gpu["Name"] as string)+" | "+Clean(gpu["DriverVersion"] as string));
                    if(gpu["CurrentHorizontalResolution"]!=null)s.AppendFormat(" | {0}x{1} {2} Hz",gpu["CurrentHorizontalResolution"],gpu["CurrentVerticalResolution"],gpu["CurrentRefreshRate"]);
                    s.AppendLine();
                }
            }
        }catch(Exception){}
        return s.Length==0?"GPU: ?\r\n":s.ToString();
    }
    internal static StringBuilder Collect(string dir,string outcome){
        var b=new StringBuilder("Requiem HD 2.4 Beta 1 R4\r\n");
        b.AppendLine(outcome);
        b.AppendLine(WindowsName());
        string gpu=null;
        var worker=new Thread(()=>{gpu=Adapters();}){IsBackground=true};
        worker.Start();
        try {
            foreach(var screen in Screen.AllScreens)b.AppendLine((screen.Primary?"Primary ":"Display ")+screen.Bounds.Width+"x"+screen.Bounds.Height);
            var ini=IniDoc.Load(Path.Combine(dir,"dgVoodoo.conf"));
            var rf=IniDoc.Load(Path.Combine(dir,"reqfix.ini"));
            var section=rf.Get("Launcher","Renderer","glide")=="d3d"?"DirectX":"Glide";
            b.AppendLine("Renderer: "+section+" | RawInput "+Clean(rf.Get("Mouse","RawInput")));
            b.AppendLine("MouseBudget="+Clean(rf.Get("Engine","MouseBudget","0"))+" | MenuCursorScale="+Clean(rf.Get("Mouse","MenuCursorScale","0")));
            foreach(var key in new[]{"OutputAPI","Adapters","FullScreenOutput","FullScreenMode","ScalingMode"})
                b.AppendLine(key+"="+Clean(ini.Get("General",key)));
            foreach(var key in new[]{"Resolution","Antialiasing","ForceVerticalSync"})
                b.AppendLine(key+"="+Clean(ini.Get(section,key)));
            b.AppendLine("Files on disk (not load status):");
            foreach(var n in new[]{"RequiemLauncher.exe","3DFX.exe",Game.GlideAlias,"D3D.exe","Glide2x.dll","Glide.dll","Glide3x.dll","DDraw.dll","D3DImm.dll","mss32.dll","dinput.dll","dsound.dll","dsoal-aldrv.dll"}){
                string file=Path.Combine(dir,n);
                if(!File.Exists(file)){b.AppendLine(n+" -"); continue;}
                try{
                    var ver=FileVersionInfo.GetVersionInfo(file);
                    using(var sha=SHA256.Create())
                    using(var f=File.OpenRead(file))
                        b.AppendLine(Path.GetFileNameWithoutExtension(n)+" "+ver.FileMajorPart+"."+ver.FileMinorPart+"."+ver.FileBuildPart+"."+ver.FilePrivatePart+" "+BitConverter.ToString(sha.ComputeHash(f),0,8).Replace("-",""));
                }catch(Exception){b.AppendLine(n+" ?");}
            }
        }catch(Exception){b.AppendLine("Config: ?");}
        b.Append(DisplayInfo());
        b.Append(worker.Join(3000)?gpu:"GPU: Timeout\r\n");
        return b;
    }
    internal static string Save(string report,string root){
        string dir=Path.Combine(root,"RequiemHD","Diagnose");
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"Start-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".txt");
        File.WriteAllText(file,report,new UTF8Encoding(true));
        return file;
    }
    internal static string Mail(string report){
        return "mailto:"+Recipient+"?subject=Requiem%20HD%202.4%20Beta%201%20R4%20Diagnose&body="+Uri.EscapeDataString(report);
    }
    static void Present(string report){
        string path;
        try{
#if CHECKS
            path=Save(report,Environment.CurrentDirectory);
#else
            path=Save(report,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
#endif
        }
        catch(Exception){path=L("Speichern fehlgeschlagen. Bitte Bericht kopieren.","Save failed. Please copy the report.");}
        using(var form=new ReportForm(report,path,Recipient)) form.ShowDialog();
    }
}
}

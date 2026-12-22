using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
namespace RequiemHD {
static class Checks {
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("OK "+message);}
    [STAThread] static int Main(string[] args){
        if(args.Length>0)return int.Parse(args[0]);
        try{
            Require(Diagnosis.Reportable(0,5)&&Diagnosis.Reportable(-1,500)&&!Diagnosis.Reportable(0,30),"early, abnormal and normal exit");
            string xml=@"<Event xmlns='urn:test'><EventData><Data Name='AppName'>3DFX.exe</Data><Data Name='ProcessId'>0x2a</Data><Data Name='ModuleName'>C:\Users\Secret\Bad.dll</Data><Data Name='ExceptionCode'>c0000005</Data><Data Name='FaultingOffset'>0x1234</Data></EventData></Event>";
            Require(Diagnosis.ParseFault(xml,"3DFX.exe",42)=="Bad.dll | Exception c0000005 | Offset 0x1234","module without path");
            Require(Diagnosis.ParseFault(xml,"D3D.exe",42)==null && Diagnosis.ParseFault(xml,"3DFX.exe",43)==null,"reject foreign events");
            var dir=Path.GetFullPath("TestConfig");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,"reqfix.ini"),"[Launcher]\r\nRenderer=glide\r\n[Mouse]\r\nRawInput=1\r\n");
            string report=Diagnosis.Collect(dir,"3DFX.exe | 3.2 s | Exit 0xC0000005").ToString();
            Require(report.Contains("Renderer: Glide") && report.Contains("dinput.dll ") && !report.Contains(Environment.UserName) && !report.Contains(@":\"),"report settings and local path filter");
            string path=Diagnosis.Save(report,Environment.CurrentDirectory);
            Require(File.ReadAllText(path)==report,"local report");
            var uri=Diagnosis.Mail(report);
            Require(uri.StartsWith("mailto:bockwurstwilly@posteo.de?subject=Requiem%20HD%202.4%20Beta%201%20R4%20Diagnose&body=",StringComparison.Ordinal),"support recipient and subject");
            Require(Uri.UnescapeDataString(uri.Split(new[]{"&body="},StringSplitOptions.None)[1])==report,"mail body complete, URI length "+uri.Length);
            Console.WriteLine("GPU rows "+(report.Split(new[]{"GPU:"},StringSplitOptions.None).Length-1));
            string captured=null;
            using(var timer=new System.Windows.Forms.Timer{Interval=100}){
                timer.Tick+=(o,e)=>{
                    if(Application.OpenForms.Count==0)return;
                    var form=Application.OpenForms[0];
                    foreach(Control el in form.Controls)if(el is TextBox && ((TextBox)el).Multiline)captured=el.Text;
                    form.Close();
                };
                timer.Start();
                var now=DateTime.UtcNow;
                var stub=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"47"){UseShellExecute=false,CreateNoWindow=true});
                Diagnosis.Track(stub,dir,Game.GlideAlias,now);
                Diagnosis.Finish();
            }
            Require(captured!=null && captured.Contains("RequiemGlide.exe |") && captured.Contains("MouseBudget=0") && captured.Contains("Startup (") && captured.Contains("Exit 0x0000002F")&&captured.Contains("Event 1000:"),"child process exit, event lookup, report dialog");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}

using System;
using System.IO.MemoryMappedFiles;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace RequiemHD {
    // One anonymous-to-the-user session. Only the game inherits the random mapping name.
    sealed class Probe : IDisposable {
        internal static readonly string[] Modes={"baseline","no-raw","system-input","no-subtitles"};
        readonly MemoryMappedFile file;
        readonly MemoryMappedViewAccessor view;
        readonly int mode;
        readonly string name=@"Local\RequiemHD-"+Guid.NewGuid().ToString("N");
        internal Probe(int mode) {
            this.mode=mode;
            file=MemoryMappedFile.CreateNew(name,4096);
            view=file.CreateViewAccessor();
            view.Write(0,mode);
        }
        internal Process Start(string exe,string dir) {
            var info=new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=false};
            info.EnvironmentVariables["REQUIEM_HD_R4"]=name;
            return Process.Start(info);
        }
        internal string Summary(StartupTrace trace) {
            var b=new StringBuilder("Test: "+Modes[mode]+" | dinput:");
            int count=Math.Min(48,view.ReadInt32(4));
            if(count<=0)b.Append(" no probe data (DirectInputCreateA unconfirmed)");
            for(int i=0;i<count;i++){
                string s=view.ReadInt32(64+i*4).ToString(System.Globalization.CultureInfo.InvariantCulture);
                switch(s){
                    case "1":s="entry";break;
                    case "2":s="settings";break;
                    case "3":s="engine";break;
                    case "4":s="sensitivity";break;
                    case "5":s="subtitles";break;
                    case "6":s="input-thread";break;
                    case "7":s="raw-window";break;
                    case "8":s="raw-ok";break;
                    case "9":s="raw-failed";break;
                    case "10":s="system-dll";break;
                    case "11":s="created";break;
                    case "12":s="device";break;
                    case "13":s="acquired";break;
                    case "14":s="pass-through";break;
                    case "15":s="window-failed";break;
                    case "16":s="thread-failed";break;
                    case "17":s="raw-off";break;
                    case "18":s="create-failed";break;
                    case "19":s="device-failed";break;
                    case "20":s="acquire-failed";break;
                    case "21":s="observer-failed";break;
                    case "22":s="system-dll-failed";break;
                    default:s="?";break;
                }
                b.Append(" "+s);
            }
            int n=Math.Min(8,view.ReadInt32(8));
            for(int i=0;i<n;i++){
                int pos=256+i*12;
                b.AppendFormat("\r\nFirst chance (may be handled): {0:X8} {1} stage={2}",
                    view.ReadUInt32(pos),trace.Location(view.ReadUInt32(pos+4)),view.ReadInt32(pos+8));
            }
            return b.ToString();
        }
        public void Dispose(){view.Dispose();file.Dispose();}
    }

    partial class LauncherForm {
        bool starting;
        void ChooseTest(){
            if(starting)return;
            using(var f=new Form()){
                f.Text=L("R4 · Interne Diagnose","R4 · Internal diagnostics");
                f.FormBorderStyle=FormBorderStyle.FixedDialog;
                f.StartPosition=FormStartPosition.CenterParent;
                f.MinimizeBox=f.MaximizeBox=false;
                f.BackColor=Theme.Panel; f.ForeColor=Theme.Text; f.Font=Theme.Body;
                f.ClientSize=new Size(Theme.Px(488),Theme.Px(338));
                var title=new Label{Text=L("Test für einen Spielstart auswählen","Select a test for one launch"),TextAlign=ContentAlignment.MiddleCenter};
                Put(f,title,8,5,472,42);
                var names=new[]{L("1   Normaler Start","1   Normal launch"),L("2   Ohne Raw Input","2   Without raw input"),L("3   Nur System-DirectInput","3   System DirectInput only"),L("4   Ohne zusätzliche Untertitel","4   Without extra subtitles")};
                int mode=-1;
                for(int i=0;i<names.Length;i++){
                    int m=i;
                    var button=AddButton(f,names[i],BrassButton.Kind.Normal,24,49+i*49,440,43,()=>{mode=m;f.Close();});
                    if(i==0)f.ActiveControl=button;
                }
                var hint=new Label{Text=L("Die Testauswahl gilt nur für diesen Start.","The selection applies to this launch only."),TextAlign=ContentAlignment.MiddleCenter};
                Put(f,hint,5,246,478,34);
                f.CancelButton=AddButton(f,L("Abbrechen","Cancel"),BrassButton.Kind.Normal,144,285,200,40,f.Close);
                f.ShowDialog(this);
                if(mode>=0)PlayMode(mode);
            }
        }
    }
}

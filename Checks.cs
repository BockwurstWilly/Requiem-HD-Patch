using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Threading;
using System.Reflection;

namespace RequiemHD
{
    // Compiled into Checks.exe only. A copy with a game/tool filename records its arguments and exits.
    static class Checks
    {
        public static void Require(bool ok,string caption)
        {
            if(!ok)throw new InvalidOperationException(caption);
            Console.WriteLine("OK  "+caption);
        }
        [STAThread]
        static int Main(string[] args)
        {
            var exe=Assembly.GetExecutingAssembly().Location;
            if(!Path.GetFileName(exe).Equals("Checks.exe",StringComparison.OrdinalIgnoreCase)){
                var marker=Path.Combine(Environment.CurrentDirectory,".launcher-test");
                if(!File.Exists(marker))return 3;
                if(Path.GetFileName(exe)=="dgVoodooCpl.exe"){
                    var conf=IniDoc.Load("dgVoodoo.conf");
                    conf.Set("General","Brightness","137");conf.Save();
                }
                File.WriteAllText(Path.GetFileName(exe)+".called",string.Join(" ",args));
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root=Path.Combine(Path.GetDirectoryName(exe),"test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try{
                File.WriteAllText(Path.Combine(root,".launcher-test"),"");
                Directory.CreateDirectory(Path.Combine(root,"_HDPatch"));
                foreach(string n in new[]{"3DFX.exe","D3D.exe","dgVoodooCpl.exe",@"_HDPatch\RequiemHD_Setup.exe"})
                    File.Copy(exe,Path.Combine(root,n));
                foreach(bool de in new[]{true,false}){
                    T.German=de;
                    foreach(float factor in new[]{1f,1.25f,1.5f,2f}){
                        using(var f=new LauncherForm(root,factor)){
                            f.LayoutTest();
                            if(factor==1f)f.DiagnosticTest();
                        }
                    }
                }
                T.German=true;
                using(var f=new LauncherForm(root,1f))f.SettingsTest();
                foreach(string n in new[]{"3DFX.exe",Game.GlideAlias,"D3D.exe","RequiemHD_Setup.exe"}){
                    if(n==Game.GlideAlias){
                        string alias=Path.Combine(root,n);
                        File.WriteAllText(alias,"mismatch");
                        Require(Game.GlidePath(root)==Path.Combine(root,Game.GlideExe),"Ignore stale Glide copy");
                        File.Copy(exe,alias,true);
                    }
                    using(var f=new LauncherForm(root,1f))f.StartTest(n);
                    string called=Path.Combine(root,n+".called");
                    for(int i=0;i<100&&!File.Exists(called);i++)Thread.Sleep(30);
                    Thread.Sleep(100);
                    Require(File.Exists(called)&&File.ReadAllText(called)==(n=="RequiemHD_Setup.exe"?"/uninstall":""),"Stub "+n);
                }
                if(args.Length==1) {
                    File.Copy(Path.Combine(args[0],Game.GlideAlias),Path.Combine(root,Game.GlideExe),true);
                    using(var f=new LauncherForm(root,1f))f.BudgetTest();
                }
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{
                if(File.Exists(Path.Combine(root,".launcher-test")) && Path.GetDirectoryName(root)==Path.GetDirectoryName(exe))
                    Directory.Delete(root,true);
            }
        }
    }

    partial class KeyBindDialog
    {
        internal void VerifyBinding(){
            StartPosition=FormStartPosition.Manual;
            Location=new Point(-16000,-16000);
            ShowInTaskbar=false;
            Show();
            Application.DoEvents();
            var old=(byte[])cfg.Keys.Clone();
            OnCaptured(InputNames.MouseMiddle);
            OnCaptured(0x20);
            int esc=1;
            OnCaptured(esc);
            Checks.Require(keys[0x20]==action && keys[InputNames.MouseMiddle]==action && keys[esc]==GameConfig.Reserved,"Keyboard, mouse, reserved Escape");
            Checks.Require(cfg.Keys.SequenceEqual(old),"Bindings remain staged");
            Controls.OfType<BrassButton>().Single(b=>b.Text==T.Get("btn_ok")).PerformClick();
            Checks.Require(cfg.Keys[0x20]==action && cfg.Keys[InputNames.MouseMiddle]==action,"Binding confirmation");
        }
    }

    partial class LauncherForm
    {
        void HiddenTest()
        {
            StartPosition=FormStartPosition.Manual;
            Location=new Point(-16000,-16000);
            ShowInTaskbar=false;
            Show();
            Application.DoEvents();
        }
        static void CheckRepaint(Control control)
        {
            using(var bitmap=new Bitmap(control.Width,control.Height))
            using(var g=Graphics.FromImage(bitmap)){
                var paint=control.GetType().GetMethod("OnPaint",BindingFlags.Instance|BindingFlags.NonPublic);
                var sentinel=Color.Magenta;
                g.Clear(sentinel);
                using(var args=new PaintEventArgs(g,control.ClientRectangle))
                    paint.Invoke(control,new object[]{args});
                for(int y=0;y<bitmap.Height;y++)
                    for(int x=0;x<bitmap.Width;x++)
                        if(bitmap.GetPixel(x,y).ToArgb()==sentinel.ToArgb())
                            throw new Exception("Stale pixel in "+control.GetType().Name+" at "+x+","+y);
            }
        }
        internal void LayoutTest()
        {
            HiddenTest();
            for(int i=0;i<5;i++){
                if(i==4)info.PerformClick();else tabs[i].PerformClick();
                Application.DoEvents();
                if(current!=i || !pages[i].Visible)throw new Exception("Page "+i);
                foreach(Control el in pages[i].Controls){
                    if(el.Right>pages[i].Width+1 || el.Bottom>pages[i].Height+1)
                        throw new Exception(el.Text+" overflows page "+i);
                    if(el is Label && el.PreferredSize.Width>el.Width+2)throw new Exception("Label overflow: "+el.Text);
                }
            }
            ShowPage(0);
            foreach(string message in new[]{"","Test",""}){
                FooterStatus(message);
                if(status.Visible && advanced.Bounds.IntersectsWith(status.Bounds))throw new Exception("Footer overlap");
                foreach(string action in new[]{"OnMouseEnter","OnMouseLeave"}){
                    typeof(BrassButton).GetMethod(action,BindingFlags.Instance|BindingFlags.NonPublic)
                        .Invoke(advanced,new object[]{EventArgs.Empty});
                    CheckRepaint(advanced);
                }
            }
            CheckRepaint(pages[0].Controls.OfType<GoldCheck>().First());
            ShowPage(3);
            Application.DoEvents();
            grid.ScrollTo(67);
            if(grid.FirstDisplayedScrollingRowIndex+grid.DisplayedRowCount(false)<68)throw new Exception("Last binding inaccessible");
            grid.ScrollTo(0);
            Checks.Require(grid.Rows.Count==68 && grid.Rows.Cast<DataGridViewRow>().Select(r=>(byte)r.Tag).Distinct().Count()==68,
                "5 pages, 68 actions, "+(T.German?"DE":"EN")+" "+Theme.Zoom);
            Hide();
        }
        internal void BudgetTest(){
            HiddenTest();
            ShowPage(2);
            Checks.Require(chkBudget.Enabled && !chkBudget.Checked,"Available, initially off on DE v1.1");
            Select(cbRenderer,"glide");
            chkBudget.Checked=true;
            Checks.Require(SaveAll() && PatchSettings.Load(dir).MouseBudget,"Engine option persisted");
            Defaults();
            Checks.Require(!chkBudget.Checked && SaveAll() && !PatchSettings.Load(dir).MouseBudget,"Engine option reset");
            Hide();
        }
        internal void SettingsTest(){
            HiddenTest();
            cbRenderer.DroppedDown=true;
            Application.DoEvents();
            Checks.Require(cbRenderer.DroppedDown && cbRenderer.Items.Count==2,"Renderer drop-down opens");
            cbRenderer.DroppedDown=false;
            Select(cbRenderer,"d3d");Select(cbResolution,"3x");Select(cbScaling,"stretched_ar_crt");
            Select(cbFilter,"bilinear");Select(cbAA,"4x");slBrightness.Value=117;chkVSync.Checked=false;
            Select(cbProvider,"4");Select(cbOutput,"headphones");chkSubtitles.Checked=true;chkSubsAll.Checked=false;
            Checks.Require(!chkBudget.Enabled && !chkBudget.Checked, "Engine fix unavailable for unknown build");
            slLook.Value=31;chkRaw.Checked=chkMenuCursor.Checked=chkFreeLook.Checked=chkAlwaysRun.Checked=false;
            chkInvert.Checked=true;s.Config.Keys=KeyPresets.Modern();FillGrid();
            using(var bind=new KeyBindDialog(s.Config,0,actionNames))bind.VerifyBinding();
            ClearBinding(0);
            Checks.Require(!s.Config.InputsFor(0).Any(),"Clear key bindings");
            s.Config.Keys=KeyPresets.Modern();
            Checks.Require(SaveAll(),"Save");
            var p=PatchSettings.Load(dir);
            Checks.Require(IniDoc.Load(Path.Combine(dir,"reqfix.ini")).Get("Mouse","MenuCursorScale")=="0","Menu hook disabled");
            Checks.Require(p.Renderer=="d3d"&&p.Resolution=="3x"&&p.Scaling=="stretched_ar_crt"&&p.Filtering=="bilinear"&&p.Antialiasing=="4x"&&p.Brightness==117&&!p.VSync,"Graphics");
            Checks.Require(p.Config.Provider==4&&p.Headphones&&p.Config.GetFlag(GameConfig.FlagTextOnScreen)&&!p.SubtitlesAllSpeech,"Audio");
            Checks.Require(!p.RawInput&&!p.MenuCursorDesktopSpeed&&p.LookScale==.31&&!p.Config.GetFlag(GameConfig.FlagFreeLook)&&!p.Config.GetFlag(GameConfig.FlagAlwaysRun)&&p.Config.GetFlag(GameConfig.FlagInvertMouse),"Mouse");
            Checks.Require(KeyPresets.IsModern(p.Config.Keys)&&GameConfig.DefaultKeyMap()[0x12]==0,"WASD / ESDF");
            ShowPage(0);reset.PerformClick();TakeValues();
            Checks.Require(s.Renderer=="glide"&&s.Brightness==100&&s.VSync&&s.LookScale==.31&&s.Headphones&&PatchSettings.Load(dir).Brightness==117,"Defaults affect only current tab in memory");
            ShowPage(1);Defaults();ShowPage(2);Defaults();TakeValues();
            Checks.Require(s.LookScale==.25&&s.RawInput&&s.Config.Provider==1&&!s.Headphones,"Mouse & audio defaults");
            ShowPage(0);OpenDgVoodooCpl();
            Checks.Require(slBrightness.Value==137,"Control panel reload");
            Select(cbResolution,"manual");TakeValues();
            Checks.Require(s.Resolution=="manual","Custom value");
            Hide();
        }
        internal void DiagnosticTest(){
            using(var t=new System.Windows.Forms.Timer{Interval=150}){
                bool ok=false;
                t.Tick+=(sender,e)=>{
                    var dlg=Application.OpenForms.Cast<Form>().FirstOrDefault(w=>w.Text.StartsWith("R4"));
                    if(dlg==null)return;
                    t.Stop();
                    using(var image=new Bitmap(dlg.Width,dlg.Height)){
                        dlg.DrawToBitmap(image,new Rectangle(0,0,dlg.Width,dlg.Height));
                        image.Save(T.German?"R4-DE.png":"R4-EN.png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                    ok=dlg.Controls.OfType<BrassButton>().Count()==5;
                    dlg.Close();
                };
                t.Start();
                ChooseTest();
                Checks.Require(ok && !starting,"R4 test selection and cancel");
            }
        }
        internal void StartTest(string name){
            HiddenTest();
            if(name=="RequiemHD_Setup.exe"){
                ShowPage(4);pages[4].Controls.OfType<BrassButton>().Single(b=>b.Text==T.Get("info_uninstall")).PerformClick();
            }else{
                Select(cbRenderer,name=="D3D.exe"?"d3d":"glide");
                Controls.OfType<BrassButton>().Single(b=>b.Style==BrassButton.Kind.Play).PerformClick();
            }
        }
    }
}


using System;
using System.Windows.Forms;

namespace RequiemHD
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // /lang=en|de forces the language; /snapshot=<folder> renders every page to a PNG and exits (no window shown)
            string snapshot = null;
            foreach (var a in args)
            {
                if (a.StartsWith("/lang=", StringComparison.OrdinalIgnoreCase))
                    T.German = a.Substring(6).Equals("de", StringComparison.OrdinalIgnoreCase);
                else if (a.StartsWith("/snapshot=", StringComparison.OrdinalIgnoreCase))
                    snapshot = a.Substring(10).Trim('"');
            }
            var dir = Game.FindInstallDir();
            if (dir == null)
            {
                MessageBox.Show(T.Get("err_nogame"), "Requiem HD Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            try
            {
                if (snapshot != null)
                {
                    using (var form = new LauncherForm(dir))
                        form.Snapshot(snapshot);
                    return 0;
                }
                using (var form = new LauncherForm(dir)) Application.Run(form);
                Diagnosis.Finish();
                return 0;
            }
            catch (Exception ex)
            {
                if (snapshot == null) Diagnosis.Failure(dir, "Launcher", ex);
                else Console.Error.WriteLine(ex);
                return 2;
            }
        }
    }
}

// Restored 2026-12-19 by decompiling RequiemHD_Setup.exe 2.2 (the original source of this file was lost).
// The 2.2 build was IL-identical to the release; original comments are missing. Changed by hand since 2.3.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace RequiemHD
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                return Run(args);
            }
            finally
            {
                if (Has(args, "/fromtemp"))
                {
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 >nul & del \"" + Application.ExecutablePath + "\"")
                    {
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Hidden,
                        UseShellExecute = false
                    });
                }
            }
        }

        private static int Run(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(defaultValue: false);
            bool flag = Has(args, "/silent");
            bool flag2 = Has(args, "/install");
            bool flag3 = Has(args, "/uninstall");
            string text = Arg(args, "/dir=") ?? Game.FindInstallDir();
            string directoryName = Path.GetDirectoryName(Application.ExecutablePath);
            if (flag3 && text != null && !Has(args, "/fromtemp") && string.Equals(Path.GetFileName(directoryName), "_HDPatch", StringComparison.OrdinalIgnoreCase))
            {
                string text2 = Path.Combine(Path.GetTempPath(), "RequiemHD_Uninstall.exe");
                File.Copy(Application.ExecutablePath, text2, overwrite: true);
                string arguments = string.Join(" ", args.Select(Quote)) + " /fromtemp /dir=\"" + text + "\"";
                Process.Start(new ProcessStartInfo(text2, arguments)
                {
                    UseShellExecute = false
                });
                return 0;
            }
            if (flag && (flag2 || flag3))
            {
                string path = Path.Combine(Path.GetTempPath(), "RequiemHD_Setup.log");
                StreamWriter w = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                try
                {
                    if (text == null)
                    {
                        throw new InvalidOperationException(T.Get("err_nogame"));
                    }
                    Installer installer = new Installer(delegate(string line)
                    {
                        w.WriteLine(line);
                        w.Flush();
                    });
                    if (flag2)
                    {
                        installer.Install(text, Options(args, text));
                    }
                    else
                    {
                        installer.Uninstall(text);
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    w.WriteLine("!! " + ex);
                    return 1;
                }
                finally
                {
                    if (w != null)
                    {
                        ((IDisposable)w).Dispose();
                    }
                }
            }
            if (flag3 && text != null)
            {
                if (MessageBox.Show(T.Get("su_uninstall_confirm"), T.Get("su_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return 0;
                }
                try
                {
                    new Installer(delegate
                    {
                    }).Uninstall(text);
                    MessageBox.Show(T.Get("su_removed"), T.Get("su_title"), MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
                    return 0;
                }
                catch (Exception ex2)
                {
                    MessageBox.Show(ex2.Message, T.Get("su_title"), MessageBoxButtons.OK, MessageBoxIcon.Hand);
                    return 1;
                }
            }
            SetupForm form = new SetupForm(text);
            if (flag2 && text != null)
            {
                form.Shown += delegate
                {
                    form.BeginInvoke((Action)delegate
                    {
                        AutoInstall(form, args);
                    });
                };
            }
            Application.Run(form);
            return 0;
        }

        private static void AutoInstall(SetupForm form, string[] args)
        {
            string dir = Arg(args, "/dir=");
            try
            {
                new Installer(delegate
                {
                }).Install(dir, Options(args, dir));
                MessageBox.Show(form, T.Get("su_success"), form.Text, MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
            }
            catch (Exception ex)
            {
                MessageBox.Show(form, ex.Message, form.Text, MessageBoxButtons.OK, MessageBoxIcon.Hand);
            }
            form.Close();
        }

        private static InstallOptions Options(string[] args, string dir)
        {
            return new InstallOptions
            {
                Eax = !Has(args, "/noeax"),
                ModernKeys = (Has(args, "/modernkeys") || (!Has(args, "/nomodernkeys") && !Installer.IsInstalled(dir))),
                Headphones = Has(args, "/headphones"),
                DesktopShortcut = !Has(args, "/nodesktop"),
                StartMenuShortcut = !Has(args, "/nostartmenu"),
                GermanPatch = ((Arg(args, "/german=") != null) ? GermanPatch.Inspect(Arg(args, "/german=")) : (Has(args, "/german") ? GermanPatch.Find() : null))
            };
        }

        public static string OptionArgs(bool eax, bool modernKeys, bool headphones, bool desktop, bool startMenu)
        {
            return (eax ? "" : " /noeax") + (modernKeys ? " /modernkeys" : " /nomodernkeys") + (headphones ? " /headphones" : "") + (desktop ? "" : " /nodesktop") + (startMenu ? "" : " /nostartmenu");
        }

        private static bool Has(string[] args, string flag)
        {
            return args.Any((string a) => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));
        }

        private static string Arg(string[] args, string prefix)
        {
            return args.FirstOrDefault((string x) => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?.Substring(prefix.Length).Trim('"');
        }

        private static string Quote(string a)
        {
            if (!a.Contains(" "))
            {
                return a;
            }
            return "\"" + a + "\"";
        }
    }
}

// Restored 2026-12-19 by decompiling RequiemHD_Setup.exe 2.2 (the original source of this file was lost).
// The 2.2 build was IL-identical to the release; original comments are missing. Changed by hand since 2.3.
using System;
using Microsoft.Win32;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace RequiemHD
{
    internal class Installer
    {
        static bool Portable { get { return Environment.GetCommandLineArgs().Contains("/portable", StringComparer.OrdinalIgnoreCase); } }
        static string Stamp(string dir) { return Path.Combine(dir, PatchDir, "RequiemGlide.sha256"); }
        static bool Owned(string dir)
        {
            var alias = Path.Combine(dir, Game.GlideAlias);
            return File.Exists(alias) && File.Exists(Stamp(dir)) && File.ReadAllText(Stamp(dir)).Trim() == Game.Digest(alias);
        }

        public const string PatchDir = "_HDPatch";

        public const string LauncherExe = "RequiemLauncher.exe";

        public const string SetupCopy = "RequiemHD_Setup.exe";

        private const string UninstallKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\RequiemHDPatch";

        private const string ShortcutName = "Requiem - HD Launcher.lnk";

        private static readonly string[] UninstallShortcuts = new string[2] { "Requiem - HD Patch entfernen.lnk", "Requiem - Remove HD Patch.lnk" };

        private const string Resource = "payload/";

        private static readonly string[] Replaced = new string[6] { "DDraw.dll", "Glide.dll", "Glide2x.dll", "Glide3x.dll", "mss32.dll", "dinput.dll" }; // dinput.dll: the German patch v1.1 ships one

        private static readonly string[] Root = new string[17]
        {
            "DDraw.dll", "D3DImm.dll", "Glide.dll", "Glide2x.dll", "Glide3x.dll", "dgVoodoo.conf", "dgVoodooCpl.exe", "dsound.dll", "dsoal-aldrv.dll", "alsoft.ini",
            "dinput.dll", "reqfix.ini", "OGGMM.dll", "RequiemLauncher.exe", "reqfix_debug.txt", "reqfix_mouse.log", "Requiem - HD Launcher.lnk"
        };

        private static readonly string[] UserSettings = new string[3] { "dgVoodoo.conf", "reqfix.ini", "alsoft.ini" };

        private readonly Action<string> log;

        public Installer(Action<string> log)
        {
            this.log = log;
        }

        public static bool IsInstalled(string dir)
        {
            if (dir != null)
            {
                if (!File.Exists(Path.Combine(dir, "_HDPatch", "RequiemHD_Setup.exe")))
                {
                    return Directory.Exists(Path.Combine(dir, "_HDPatch_Backup"));
                }
                return true;
            }
            return false;
        }

        public void Install(string dir, InstallOptions o)
        {
            if (Game.IsRunning())
            {
                throw new InvalidOperationException(T.Get("err_running"));
            }
            string alias = Path.Combine(dir, Game.GlideAlias);
            bool replaceAlias = Owned(dir);
            if (!replaceAlias && File.Exists(alias)) throw new IOException(T.German ? "RequiemGlide.exe bereits vorhanden. Bitte zuerst umbenennen." : "RequiemGlide.exe already exists. Please rename it first.");
            if (o.GermanPatch != null && !GermanPatch.IsInstalled(dir))
            {
                o.GermanPatch.Apply(dir, log);
            }
            GameCheck gameCheck = Game.Check(dir);
            if (!gameCheck.Ok)
            {
                throw new InvalidOperationException(T.Get("err_check") + "\n" + string.Join("\n", gameCheck.Problems));
            }
            bool flag = Directory.Exists(Path.Combine(dir, "_HDPatch_Backup"));
            string text = Path.Combine(dir, "_HDPatch_Backup");
            if (!flag)
            {
                Directory.CreateDirectory(text);
                string[] replaced = Replaced;
                foreach (string name in replaced)
                {
                    BackUp(dir, text, name);
                }
                log(T.Get("log_backup", text));
            }
            else
            {
                log(T.Get("log_update"));
                if (!File.Exists(Path.Combine(text, "mss32.dll")) && !IsMssPatched(Path.Combine(dir, "mss32.dll")))
                {
                    BackUp(dir, text, "mss32.dll");
                }
            }
            string path = Path.Combine(dir, "Gamers\\latest.cfg");
            Assembly executingAssembly = Assembly.GetExecutingAssembly();
            foreach (string item in from r in executingAssembly.GetManifestResourceNames()
                where r.StartsWith("payload/")
                orderby r
                select r)
            {
                string text2 = item.Substring("payload/".Length).Replace('/', '\\');
                string path2 = ((!text2.StartsWith("doc\\")) ? Path.Combine(dir, text2) : Path.Combine(dir, "_HDPatch", text2.Substring(4)));
                if (flag && UserSettings.Contains(text2, StringComparer.OrdinalIgnoreCase) && File.Exists(path2))
                {
                    log(T.Get("log_keep", text2));
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path2));
                using (Stream stream = executingAssembly.GetManifestResourceStream(item))
                {
                    using (FileStream destination = File.Create(path2))
                    {
                        stream.CopyTo(destination);
                    }
                }
                Unblock(path2);
                log(T.Get("log_copy", text2));
            }
            if (!flag || o.Headphones || !File.Exists(Path.Combine(dir, "alsoft.ini")))
            {
                PatchSettings.WriteAlsoft(dir, o.Headphones);
            }
            if (flag)
            {
                PatchSettings.MigrateDgVoodoo(dir);
            }
            FixMusic(dir);
            File.Copy(Path.Combine(dir, Game.GlideExe), alias, replaceAlias);
            File.WriteAllText(Stamp(dir), Game.Digest(alias));
            if (o.Eax || o.ModernKeys)
            {
                GameConfig gameConfig = GameConfig.LoadOrDefault(path);
                if (o.Eax)
                {
                    gameConfig.Provider = 1;
                    log(T.Get("log_eax"));
                }
                if (o.ModernKeys)
                {
                    gameConfig.Keys = KeyPresets.Modern();
                    log(T.Get("log_keys"));
                }
                gameConfig.Save(path);
            }
            string location = Assembly.GetExecutingAssembly().Location;
            string text3 = Path.Combine(dir, "_HDPatch", "RequiemHD_Setup.exe");
            if (!string.Equals(Path.GetFullPath(location), Path.GetFullPath(text3), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(location, text3, overwrite: true);
            }
            string target = Path.Combine(dir, "RequiemLauncher.exe");
            Shortcut.Create(Path.Combine(dir, "Requiem - HD Launcher.lnk"), target, dir);
            if (!Portable && o.StartMenuShortcut)
            {
                Shortcut.Create(Path.Combine(StartMenuDir(), "Requiem - HD Launcher.lnk"), target, dir);
                Shortcut.Create(Path.Combine(StartMenuDir(), T.Get("lnk_uninstall") + ".lnk"), text3, dir, "/uninstall");
            }
            if (!Portable && o.DesktopShortcut)
            {
                Shortcut.Create(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Requiem - HD Launcher.lnk"), target, dir);
            }
            log(T.Get("log_shortcuts"));
            if (!Portable) Register(dir);
            log(T.Get("log_done"));
        }

        private static void BackUp(string dir, string backup, string name)
        {
            string text = Path.Combine(dir, name);
            if (File.Exists(text))
            {
                File.Copy(text, Path.Combine(backup, name), overwrite: true);
            }
        }

        private static bool IsMssPatched(string mss)
        {
            if (File.Exists(mss))
            {
                return Signatures.FindAscii(File.ReadAllBytes(mss), "OGGMM.dll\0") >= 0;
            }
            return false;
        }

        private void FixMusic(string dir)
        {
            string path = Path.Combine(dir, "mss32.dll");
            string text = Path.Combine(dir, "WINMM.DLL");
            if (!File.Exists(text))
            {
                log(T.Get("log_nomusic"));
                return;
            }
            File.Copy(text, Path.Combine(dir, "OGGMM.dll"), overwrite: true);
            byte[] array = File.ReadAllBytes(path);
            if (Signatures.FindAscii(array, "OGGMM.dll\0") >= 0)
            {
                log(T.Get("log_music_ok"));
                return;
            }
            int num = Signatures.FindAscii(array, "WINMM.dll\0");
            if (num < 0 || Signatures.Find(array, Encoding.ASCII.GetBytes("WINMM.dll\0"), num + 1) >= 0)
            {
                throw new InvalidDataException(T.Get("err_mss"));
            }
            Encoding.ASCII.GetBytes("OGGMM").CopyTo(array, num);
            FileUtil.WriteAtomic(path, array);
            log(T.Get("log_music"));
        }

        private static string StartMenuDir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs));
        }

        private static void Register(string dir)
        {
            using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\RequiemHDPatch"))
            {
                registryKey.SetValue("DisplayName", "Requiem: Avenging Angel - HD Patch");
                registryKey.SetValue("DisplayVersion", Version.Text);
                registryKey.SetValue("Publisher", "Requiem HD Patch");
                registryKey.SetValue("InstallLocation", dir);
                registryKey.SetValue("DisplayIcon", Path.Combine(dir, "3DFX.exe"));
                registryKey.SetValue("UninstallString", "\"" + Path.Combine(dir, "_HDPatch", "RequiemHD_Setup.exe") + "\" /uninstall");
                registryKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                registryKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                registryKey.SetValue("EstimatedSize", 6500, RegistryValueKind.DWord);
            }
        }

        public void Uninstall(string dir)
        {
            if (Game.IsRunning())
            {
                throw new InvalidOperationException(T.Get("err_running"));
            }
            string text = Path.Combine(dir, "_HDPatch_Backup");
            if (!Directory.Exists(text))
            {
                throw new InvalidOperationException(T.Get("err_nobackup"));
            }
            if (Owned(dir)) Delete(Path.Combine(dir, Game.GlideAlias));
            string[] root = Root;
            foreach (string path in root)
            {
                Delete(Path.Combine(dir, path));
            }
            root = Replaced;
            foreach (string text2 in root)
            {
                string text3 = Path.Combine(text, text2);
                if (File.Exists(text3))
                {
                    File.Copy(text3, Path.Combine(dir, text2), overwrite: true);
                    log(T.Get("log_restore", text2));
                }
            }
            DeleteShortcut(Path.Combine(StartMenuDir(), "Requiem - HD Launcher.lnk"), dir);
            DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Requiem - HD Launcher.lnk"), dir);
            root = UninstallShortcuts;
            foreach (string path2 in root)
            {
                DeleteShortcut(Path.Combine(StartMenuDir(), path2), dir);
            }
            Directory.Delete(text, recursive: true);
            string text4 = Path.Combine(dir, "_HDPatch");
            try
            {
                if (Directory.Exists(text4))
                {
                    Directory.Delete(text4, recursive: true);
                }
            }
            catch (Exception ex)
            {
                log(T.Get("log_leftover", text4, ex.Message));
            }
            if (!Portable && RegisteredFor(dir))
            {
                Registry.CurrentUser.DeleteSubKeyTree("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\RequiemHDPatch", throwOnMissingSubKey: false);
            }
            log(T.Get("log_uninstalled"));
        }

        private void DeleteShortcut(string lnk, string dir)
        {
            if (!Portable && File.Exists(lnk) && IsInside(Shortcut.Target(lnk), dir))
            {
                Delete(lnk);
            }
        }

        private static bool RegisteredFor(string dir)
        {
            using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\RequiemHDPatch"))
            {
                return registryKey != null && IsInside(registryKey.GetValue("InstallLocation") as string, dir);
            }
        }

        private static bool IsInside(string path, string dir)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            string value = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            return (Path.GetFullPath(path).TrimEnd('\\') + "\\").StartsWith(value, StringComparison.OrdinalIgnoreCase);
        }

        private void Delete(string path)
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                log(T.Get("log_delete", Path.GetFileName(path)));
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool DeleteFile(string path);

        private static void Unblock(string path)
        {
            DeleteFile(path + ":Zone.Identifier");
        }

        public static bool CanWrite(string dir)
        {
            try
            {
                string path = Path.Combine(dir, "_hdpatch_write_test.tmp");
                File.WriteAllText(path, "x");
                File.Delete(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool IsElevated()
        {
            using (WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent())
            {
                return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }
    }

    internal class InstallOptions
    {
        public bool Eax = true;

        public bool ModernKeys;

        public bool Headphones;

        public bool DesktopShortcut = true;

        public bool StartMenuShortcut = true;

        public GermanPatch GermanPatch;
    }

    internal static class Shortcut
    {
        public static void Create(string lnk, string target, string workDir, string arguments = "")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lnk));
            dynamic val = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try
            {
                dynamic val2 = val.CreateShortcut(lnk);
                val2.TargetPath = target;
                val2.Arguments = arguments;
                val2.WorkingDirectory = workDir;
                val2.IconLocation = Path.Combine(workDir, "3DFX.exe") + ",0";
                val2.Description = "Requiem: Avenging Angel - HD Launcher";
                val2.Save();
                Marshal.FinalReleaseComObject(val2);
            }
            finally
            {
                Marshal.FinalReleaseComObject(val);
            }
        }

        public static string Target(string lnk)
        {
            dynamic val = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try
            {
                dynamic val2 = val.CreateShortcut(lnk);
                string result = val2.TargetPath;
                Marshal.FinalReleaseComObject(val2);
                return result;
            }
            finally
            {
                Marshal.FinalReleaseComObject(val);
            }
        }
    }
}

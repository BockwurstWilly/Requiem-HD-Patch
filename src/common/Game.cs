using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace RequiemHD
{
    /// <summary>Locating and validating the GOG installation of Requiem: Avenging Angel.</summary>
    static class Game
    {
        public const string GogId = "1449581489";
        public static string Digest(string file)
        {
            using (var h = SHA256.Create())
            using (var input = File.OpenRead(file))
                return BitConverter.ToString(h.ComputeHash(input)).Replace("-", "");
        }
        public static bool SupportsBudget(string dir)
        {
            return Digest(Path.Combine(dir, GlideExe)) == "3D87FA318A53B1D658E99EC412C33BCCA01EEC5A665646359882F671B2B53D65";
        }
        public const string GlideExe = "3DFX.exe";
        public const string GlideAlias = "RequiemGlide.exe";
        // GOG's IgnoreAltTab rule selects 3DFX.exe by filename. Only use
        // the optional local copy when it matches the installed build.
        public static string GlidePath(string dir)
        {
            string original = Path.Combine(dir, GlideExe);
            string alias = Path.Combine(dir, GlideAlias);
            if (!File.Exists(alias)) return original;
            using (var hash = SHA256.Create())
            using (var a = File.OpenRead(original))
            using (var b = File.OpenRead(alias))
                return a.Length == b.Length && hash.ComputeHash(a).SequenceEqual(hash.ComputeHash(b))
                    ? alias : original;
        }
        public const string D3DExe = "D3D.exe";
        public const string ConfigFile = @"Gamers\latest.cfg";
        public const string BackupDir = "_HDPatch_Backup";

        // SHA-1 of the GOG executables this patch was developed and tested against (GOG build 2.0.0.8, v1.3).
        static readonly Dictionary<string, string> TestedBuilds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "3CC09165615B5429BE7B1BFE7CA2E45588724AA5", "3DFX.exe GOG 2.0.0.8 (DE)" },
            { "CD0F55E1AC705DC052FB63545B74B96FCDA246AA", "D3D.exe GOG 2.0.0.8 (DE)" },
            { "CD5A11EC6D6A746922D492C366B904C0DD048626", "3DFX.exe GOG 2.0.0.8 (EN)" },
            { "177DDB291ACCB817DF82DC42A067E0FD9AF8A567", "D3D.exe GOG 2.0.0.8 (EN)" },
            { "D6C6A3C1B5BFCD124CBE8953390AFA6686FE8DF9", "3DFX.exe 1.3 German patch v1.1" },
            { "711268364884FF866465BBEEEE8BAEEA75FF0B99", "D3D.exe 1.3 German patch v1.1" },
        };

        public static string FindInstallDir()
        {
            foreach (var candidate in Candidates())
            {
                if (!string.IsNullOrEmpty(candidate) && File.Exists(Path.Combine(candidate, GlideExe)))
                    return Path.GetFullPath(candidate.TrimEnd('\\', '"'));
            }
            return null;
        }

        static IEnumerable<string> Candidates()
        {
            // the folder this program runs from (launcher, uninstaller copy)
            yield return AppDomain.CurrentDomain.BaseDirectory;
            yield return Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));

            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                {
                    using (var root = RegistryKey.OpenBaseKey(hive, view))
                    {
                        yield return ReadValue(root, @"SOFTWARE\GOG.com\Games\" + GogId, "PATH");
                        yield return ReadValue(root, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + GogId + "_is1", "InstallLocation");
                        yield return ReadValue(root, @"SOFTWARE\3DO\Requiem", "AppPath");
                    }
                }
            }
        }

        static string ReadValue(RegistryKey root, string path, string name)
        {
            try
            {
                using (var key = root.OpenSubKey(path))
                    return key == null ? null : key.GetValue(name) as string;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static string Sha1(string file)
        {
            using (var sha = SHA1.Create())
            using (var s = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
        }

        public static bool IsRunning()
        {
            return new[] { "3DFX", "D3D", Path.GetFileNameWithoutExtension(GlideAlias) }.Any(n => Process.GetProcessesByName(n).Length > 0);
        }

        /// <summary>
        /// Checks that the folder holds a game build the patch understands. Signatures (the code and
        /// data the patch relies on) decide; the hash list only tells "tested" from "compatible".
        /// </summary>
        public static GameCheck Check(string dir)
        {
            var c = new GameCheck();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                c.Problems.Add(T.Get("chk_nodir"));
                return c;
            }
            foreach (var exe in new[] { GlideExe, D3DExe })
            {
                var path = Path.Combine(dir, exe);
                if (!File.Exists(path))
                {
                    c.Problems.Add(T.Get("chk_missing", exe));
                    continue;
                }
                var info = FileVersionInfo.GetVersionInfo(path);
                if ((info.ProductName ?? "").IndexOf("Requiem", StringComparison.OrdinalIgnoreCase) < 0)
                    c.Problems.Add(T.Get("chk_notreq", exe));
                var bytes = File.ReadAllBytes(path);
                if (Signatures.FindLookCode(bytes) < 0 || Signatures.FindActionTable(bytes) < 0)
                    c.Problems.Add(T.Get("chk_sig", exe, info.FileVersion));
                string tested;
                if (TestedBuilds.TryGetValue(Sha1(path), out tested))
                    c.Tested.Add(tested);
                c.Versions.Add(exe + " v" + info.FileVersion);
            }
            var mss = Path.Combine(dir, "mss32.dll");
            if (!File.Exists(mss))
                c.Problems.Add(T.Get("chk_missing", "mss32.dll"));
            else if (Signatures.FindAscii(File.ReadAllBytes(mss), "WINMM.dll\0") < 0 &&
                     Signatures.FindAscii(File.ReadAllBytes(mss), "OGGMM.dll\0") < 0)
                c.Problems.Add(T.Get("chk_mss"));
            c.HasGogMusic = File.Exists(Path.Combine(dir, "WINMM.DLL")) && Directory.Exists(Path.Combine(dir, "MUSIC"));
            c.Ok = c.Problems.Count == 0;
            return c;
        }
    }

    class GameCheck
    {
        public bool Ok;
        public bool HasGogMusic;
        public readonly List<string> Problems = new List<string>();
        public readonly List<string> Tested = new List<string>();
        public readonly List<string> Versions = new List<string>();

        public bool FullyTested { get { return Tested.Count == 2; } }
    }

    /// <summary>Byte patterns inside the game executables that the patch depends on.</summary>
    static class Signatures
    {
        // mov eax,[lX]; mov ecx,[lY]; mov [ebp-40h],eax; mov dl,[..]; mov [ebp-28h],ecx; fld dword [SENS]
        // (same pattern the dinput.dll proxy patches at runtime)
        public static int FindLookCode(byte[] b)
        {
            for (int i = 0; i + 29 < b.Length; i++)
            {
                if (b[i] == 0xA1 && b[i + 5] == 0x8B && b[i + 6] == 0x0D && b[i + 11] == 0x89 && b[i + 12] == 0x45 &&
                    b[i + 13] == 0xC0 && b[i + 14] == 0x8A && b[i + 15] == 0x15 && b[i + 20] == 0x89 && b[i + 21] == 0x4D &&
                    b[i + 22] == 0xD8 && b[i + 23] == 0xD9 && b[i + 24] == 0x05)
                    return i;
            }
            return -1;
        }

        // the controls menu table {action id, string id}: starts with (0,1600),(1,1601)
        public static int FindActionTable(byte[] b)
        {
            var pat = new byte[] { 0, 0, 0, 0, 0x40, 0x06, 0, 0, 1, 0, 0, 0, 0x41, 0x06, 0, 0 };
            return Find(b, pat);
        }

        public static int FindAscii(byte[] b, string s)
        {
            return Find(b, System.Text.Encoding.ASCII.GetBytes(s));
        }

        public static int Find(byte[] b, byte[] pat, int start = 0)
        {
            for (int i = start; i + pat.Length <= b.Length; i++)
            {
                int j = 0;
                while (j < pat.Length && b[i + j] == pat[j])
                    j++;
                if (j == pat.Length)
                    return i;
            }
            return -1;
        }
    }
}

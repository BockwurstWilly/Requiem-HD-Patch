using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace RequiemHD
{
    /// <summary>
    /// The German patch by ganimed ("Requiem- Avanging Angel German Patch", Inno Setup). Since 2.3 its
    /// installer v1.1 is embedded unchanged (with the author's permission) and run silently before the HD
    /// patch. A copy next to the setup or in the Downloads folder is still accepted if it is a known version.
    /// </summary>
    class GermanPatch
    {
        // SHA-256 of the German patch installers this setup was tested with (zips contain these exes)
        static readonly string[] KnownInstallerSha256 =
        {
            "38B3679C8A9F1F7FB027920DB2DA35683449D3DFF4CA0B35BFD129BDB47652F4", // v1.1 (2026), embedded
            "5721B254E3D4F010A2D4DC3565A0DD2A2DBCB17B870D45E54617F08FE4DCD0DD", // v1.0 (2022)
        };
        // SHA-1 of 3DFX.exe after the German patch: proves the patch is in place
        static readonly string[] GermanGlideExeSha1 =
        {
            "D6C6A3C1B5BFCD124CBE8953390AFA6686FE8DF9", // v1.1: 3DFX.exe 1.3
            "3CC09165615B5429BE7B1BFE7CA2E45588724AA5", // v1.0
        };
        const string ProductName = "Requiem - Avenging Angel German Patch";
        const string ProductNameV11 = "Requiem- Avanging Angel German Patch";
        const string EmbeddedResource = "german/GermanPatch.exe";
        const long MaxSize = 200L * 1024 * 1024;

        public string FilePath;   // .exe or .zip as found; null for the embedded installer
        public string ZipEntry;   // installer inside the zip, if any
        public bool Known;        // checksum matches a tested version
        public bool Embedded;     // the installer shipped inside this setup

        public string DisplayName { get { return Embedded ? T.Get("su_german_embedded_name") : Path.GetFileName(FilePath); } }

        public static bool IsInstalled(string gameDir)
        {
            var exe = Path.Combine(gameDir ?? "", Game.GlideExe);
            if (!File.Exists(exe))
                return false;
            var sha1 = Game.Sha1(exe);
            return GermanGlideExeSha1.Any(h => string.Equals(sha1, h, StringComparison.OrdinalIgnoreCase));
        }

        static bool IsKnown(string sha256)
        {
            return KnownInstallerSha256.Contains(sha256, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>The embedded installer if this setup carries one, else a known copy next to it or in Downloads.</summary>
        public static GermanPatch Find()
        {
            if (Assembly.GetExecutingAssembly().GetManifestResourceInfo(EmbeddedResource) != null)
                return new GermanPatch { Embedded = true, Known = true };
            var found = new List<GermanPatch>();
            foreach (var dir in SearchDirs().Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                foreach (var file in Directory.EnumerateFiles(dir))
                {
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    if ((ext != ".zip" && ext != ".exe") || !LooksLikeGermanPatch(file))
                        continue;
                    var p = Inspect(file);
                    if (p != null)
                        found.Add(p);
                }
            }
            return found.OrderByDescending(p => p.Known).FirstOrDefault();
        }

        static IEnumerable<string> SearchDirs()
        {
            yield return AppDomain.CurrentDomain.BaseDirectory;
            yield return Downloads();
        }

        // name first (cheap), then the embedded product name for renamed installers
        static bool LooksLikeGermanPatch(string file)
        {
            var name = Path.GetFileName(file).ToLowerInvariant();
            if (name.Contains("requiem") && (name.Contains("german") || name.Contains("deutsch")))
                return true;
            if (!name.EndsWith(".exe"))
                return false;
            try
            {
                var product = FileVersionInfo.GetVersionInfo(file).ProductName ?? "";
                return string.Equals(product, ProductName, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(product, ProductNameV11, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Selected by hand in the setup: accept it if it is (or contains) an installer.</summary>
        public static GermanPatch Inspect(string file)
        {
            try
            {
                if (new FileInfo(file).Length > MaxSize)
                    return null;
                if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    using (var zip = ZipFile.OpenRead(file))
                    {
                        var entry = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
                        if (entry == null)
                            return null;
                        using (var s = entry.Open())
                            return new GermanPatch { FilePath = file, ZipEntry = entry.FullName, Known = IsKnown(Sha256(s)) };
                    }
                }
                using (var s = File.OpenRead(file))
                    return new GermanPatch { FilePath = file, Known = IsKnown(Sha256(s)) };
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Run the installer silently into the game folder and check that it arrived.</summary>
        public void Apply(string gameDir, Action<string> log)
        {
            if (!Known)
                throw new InvalidOperationException(T.Get("err_german_unknown", DisplayName));
            string exe = FilePath, temp = null;
            if (Embedded || ZipEntry != null)
            {
                temp = Path.Combine(Path.GetTempPath(), "RequiemHD_GermanPatch");
                Directory.CreateDirectory(temp);
                if (Embedded)
                {
                    exe = Path.Combine(temp, "GermanPatch.exe");
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(EmbeddedResource))
                    using (var f = File.Create(exe))
                        s.CopyTo(f);
                }
                else
                {
                    exe = Path.Combine(temp, Path.GetFileName(ZipEntry));
                    using (var zip = ZipFile.OpenRead(FilePath))
                        zip.GetEntry(ZipEntry).ExtractToFile(exe, true);
                }
                // the copy on disk must still be a verified installer
                using (var s = File.OpenRead(exe))
                    if (!IsKnown(Sha256(s)))
                        throw new InvalidOperationException(T.Get("err_german_unknown", DisplayName));
            }
            try
            {
                log(T.Get("log_german_run", DisplayName));
                var args = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=\"" + gameDir + "\" /LOG=\"" +
                           Path.Combine(Path.GetTempPath(), "RequiemHD_GermanPatch.log") + "\"";
                using (var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }))
                {
                    p.WaitForExit();
                    if (p.ExitCode != 0)
                        throw new InvalidOperationException(T.Get("err_german_failed", p.ExitCode));
                }
                if (!IsInstalled(gameDir))
                    throw new InvalidOperationException(T.Get("err_german_failed", "3DFX.exe"));
                log(T.Get("log_german_ok"));
            }
            finally
            {
                if (temp != null)
                    try { Directory.Delete(temp, true); } catch (Exception) { }
            }
        }

        static string Sha256(Stream s)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
        }

        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        static string Downloads()
        {
            IntPtr p;
            var folderDownloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if (SHGetKnownFolderPath(folderDownloads, 0, IntPtr.Zero, out p) != 0)
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            try { return Marshal.PtrToStringUni(p); }
            finally { Marshal.FreeCoTaskMem(p); }
        }
    }
}

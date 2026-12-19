using System;
using System.IO;
using System.Linq;

namespace RequiemHD
{
    /// <summary>Self-checks of the file formats against a real game folder: Tests.exe "game dir" "scratch dir"</summary>
    static class Tests
    {
        static int failed;

        static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what);
            if (!ok) failed++;
        }

        static int Main(string[] args)
        {
            string game = args[0], tmp = args[1];
            Directory.CreateDirectory(tmp);

            // game check
            var c = Game.Check(game);
            Check(c.Ok, "game check ok: " + string.Join(" | ", c.Problems));
            Check(c.FullyTested, "both executables are the tested GOG build");

            // latest.cfg: load + save must reproduce the file byte for byte
            var cfgPath = Path.Combine(game, Game.ConfigFile);
            var orig = File.ReadAllBytes(cfgPath);
            var copy = Path.Combine(tmp, "latest.cfg");
            GameConfig.Load(cfgPath).Save(copy);
            Check(orig.SequenceEqual(File.ReadAllBytes(copy)), "latest.cfg round trip is byte-identical");
            var cfg = GameConfig.Load(copy);
            Check(cfg.Provider == GameConfig.ProviderEax, "provider in user cfg = EAX (" + cfg.Provider + ")");
            Check(cfg.Keys[0x2E] == 5 && cfg.Keys[0x39] == 4, "C = crouch(5), Space = jump(4)");
            cfg.Provider = GameConfig.ProviderDs3dSw;
            cfg.SetFlag(GameConfig.FlagInvertMouse, true);
            cfg.Save(copy);
            var re = GameConfig.Load(copy);
            Check(re.Provider == GameConfig.ProviderDs3dSw && re.GetFlag(GameConfig.FlagInvertMouse), "provider + invert flag persist");
            var diff = Enumerable.Range(0, orig.Length).Where(i => orig[i] != File.ReadAllBytes(copy)[i]).ToArray();
            Check(diff.SequenceEqual(new[] { 0x06, 0x17 }), "only flag byte 0x06 and provider byte 0x17 changed: " + string.Join(",", diff.Select(i => i.ToString("x"))));

            // defaults: a fresh config has the factory key map, EAX, 292 bytes
            var fresh = Path.Combine(tmp, "fresh.cfg");
            new GameConfig().Save(fresh);
            Check(new FileInfo(fresh).Length == 292, "fresh config is 292 bytes");
            Check(GameConfig.DefaultKeyMap()[0x12] == 0 && GameConfig.DefaultKeyMap()[0xFC] == 14, "factory map: E = forward, mouse left = fire");

            // modern preset: WASD + mouse plus E = talk/use
            var modern = KeyPresets.Modern();
            Check(modern[0x11] == 0 && modern[0x1E] == 2 && modern[0x1F] == 1 && modern[0x20] == 3, "modern preset WASD");
            Check(modern[0x12] == 30 && modern[InputNames.MouseLeft] == 14 && modern[InputNames.MouseRight] == 15, "modern preset: E use, mouse fire/defence");
            Check(modern.Count(v => v == 30) == 1, "talk/use bound exactly once");
            Check(Enumerable.Range(0, 256).All(i => GameConfig.IsReserved(i) == (modern[i] == GameConfig.Reserved)), "reserved inputs untouched");

            // action names from the exe string table
            var names = Actions.LoadNames(Path.Combine(game, Game.GlideExe));
            Check(names.Count == 68 && names.Values.All(n => !n.StartsWith("#")), "68 action names loaded from 3DFX.exe");
            Console.WriteLine("      e.g. " + names[0] + " / " + names[14] + " / " + names[30]);
            Check(InputNames.Name(0x11).Length > 0 && InputNames.Name(0xC8).Length > 0, "key names: " + InputNames.Name(0x11) + ", " + InputNames.Name(0xC8) + ", " + InputNames.Name(0x2C) + ", " + InputNames.Name(0x9D));

            // dgVoodoo.conf: load + save without changes must not change the file
            var dg = Path.Combine(tmp, "dgVoodoo.conf");
            File.Copy(Path.Combine(game, "dgVoodoo.conf"), dg, true);
            var before = File.ReadAllBytes(dg);
            IniDoc.Load(dg).Save();
            Check(before.SequenceEqual(File.ReadAllBytes(dg)), "dgVoodoo.conf untouched by load+save");
            var ini = IniDoc.Load(dg);
            ini.Set("Glide", "Antialiasing", "4x");
            ini.Save();
            var a = File.ReadAllLines(Path.Combine(game, "dgVoodoo.conf"));
            var b = File.ReadAllLines(dg);
            var changed = Enumerable.Range(0, a.Length).Where(i => a[i] != b[i]).ToArray();
            Check(a.Length == b.Length && changed.Length == 1 && b[changed[0]].Replace(" ", "") == "Antialiasing=4x", "single key edit changes exactly one line: " + (changed.Length > 0 ? b[changed[0]] : "-"));
            Check(IniDoc.Load(dg).Get("DirectX", "Antialiasing") == "8x", "same key in other section untouched");

            // full settings round trip in a scratch copy of the patch files
            var sdir = Path.Combine(tmp, "game");
            Directory.CreateDirectory(Path.Combine(sdir, "Gamers"));
            foreach (var f in new[] { "dgVoodoo.conf", "reqfix.ini", "alsoft.ini", Game.ConfigFile })
                File.Copy(Path.Combine(game, f), Path.Combine(sdir, f), true);
            var s = PatchSettings.Load(sdir);
            Check(s.Resolution == "max" && s.Antialiasing == "8x" && s.Scaling == "stretched_ar" && s.VSync, "settings read: " + s.Resolution + " " + s.Antialiasing + " " + s.Scaling);
            Check(Math.Abs(s.LookScale - 0.25) < 1e-6 && s.RawInput && s.MenuCursorDesktopSpeed, "mouse settings read");
            s.Renderer = "d3d"; s.Antialiasing = "4x"; s.Headphones = true; s.LookScale = 0.4; s.RawInput = false; s.Brightness = 120;
            s.Save();
            var s2 = PatchSettings.Load(sdir);
            Check(s2.Renderer == "d3d" && s2.Antialiasing == "4x" && s2.Headphones && Math.Abs(s2.LookScale - 0.4) < 1e-6 && !s2.RawInput && s2.Brightness == 120, "settings persist");
            Check(IniDoc.Load(Path.Combine(sdir, "dgVoodoo.conf")).Get("DirectX", "Antialiasing") == "4x", "AA applied to Direct3D too");
            Check(File.ReadAllText(Path.Combine(sdir, "alsoft.ini")).Contains("stereo-encoding=hrtf"), "headphones written to alsoft.ini");
            Check(IniDoc.Load(Path.Combine(sdir, "reqfix.ini")).Get("Mouse", "RawInput") == "0", "reqfix.ini RawInput=0");

            Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " FAILED");
            return failed == 0 ? 0 : 1;
        }
    }
}

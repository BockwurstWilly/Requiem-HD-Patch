using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace RequiemHD
{
    /// <summary>
    /// Every setting the launcher offers, read from and written to the files that own it:
    /// dgVoodoo.conf (graphics), reqfix.ini (mouse fix, subtitle fix, renderer), alsoft.ini (speakers/headphones)
    /// and Gamers\latest.cfg (3D sound provider, mouse options, key bindings).
    /// </summary>
    class PatchSettings
    {
        public const string DgVoodooConf = "dgVoodoo.conf";
        public const string ReqfixIni = "reqfix.ini";
        public const string AlsoftIni = "alsoft.ini";

        public string Dir;

        // graphics
        public string Renderer = "glide";          // glide = 3DFX.exe, d3d = D3D.exe
        public string Resolution = "max";
        public string Antialiasing = "8x";
        public string Scaling = "stretched_ar";
        public string Filtering = "appdriven";
        public bool VSync = true;
        public int Brightness = 100;

        // audio
        public bool Headphones;
        public bool SubtitlesAllSpeech = true;     // reqfix.ini [Subtitles] AllSpeech

        // mouse
        public double LookScale = 0.25;
        public bool RawInput = true;
        public bool MenuCursorDesktopSpeed;
        public bool MouseBudget;

        // game config (provider, options, key map)
        public GameConfig Config = new GameConfig();

        public string ExePath { get { return Renderer == "d3d" ? Path.Combine(Dir, Game.D3DExe) : Game.GlidePath(Dir); } }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static PatchSettings Load(string dir)
        {
            var s = new PatchSettings { Dir = dir };

            var dg = IniDoc.Load(Path.Combine(dir, DgVoodooConf));
            s.Scaling = dg.Get("General", "ScalingMode", s.Scaling);
            s.Brightness = ParseInt(dg.Get("General", "Brightness"), s.Brightness);
            s.Resolution = dg.Get("Glide", "Resolution", s.Resolution);
            s.Antialiasing = dg.Get("Glide", "Antialiasing", s.Antialiasing);
            s.Filtering = dg.Get("Glide", "TMUFiltering", s.Filtering);
            s.VSync = ParseBool(dg.Get("Glide", "ForceVerticalSync"), s.VSync);

            var rf = IniDoc.Load(Path.Combine(dir, ReqfixIni));
            s.LookScale = ParseDouble(rf.Get("Mouse", "LookScale"), s.LookScale);
            s.RawInput = ParseInt(rf.Get("Mouse", "RawInput"), 1) != 0;
            s.MouseBudget = rf.Get("Engine", "MouseBudget", "0") == "1";
            s.MenuCursorDesktopSpeed = !string.Equals(rf.Get("Mouse", "MenuCursorScale", "0"), "1", StringComparison.Ordinal) &&
                                       !string.Equals(rf.Get("Mouse", "MenuCursorScale", "0"), "0", StringComparison.Ordinal);
            s.SubtitlesAllSpeech = ParseInt(rf.Get("Subtitles", "AllSpeech"), 1) != 0;
            var renderer = rf.Get("Launcher", "Renderer", "glide");
            s.Renderer = renderer == "d3d" ? "d3d" : "glide";

            var al = Path.Combine(dir, AlsoftIni);
            s.Headphones = File.Exists(al) && File.ReadAllText(al).IndexOf("stereo-encoding=hrtf", StringComparison.OrdinalIgnoreCase) >= 0;

            s.Config = GameConfig.LoadOrDefault(Path.Combine(dir, Game.ConfigFile));
            return s;
        }

        public void Save()
        {
            var dg = IniDoc.Load(Path.Combine(Dir, DgVoodooConf));
            dg.Set("General", "ScalingMode", Scaling);
            dg.Set("General", "Brightness", Brightness.ToString(Inv));
            foreach (var sec in new[] { "Glide", "DirectX" })
            {
                dg.Set(sec, "Resolution", Resolution);
                dg.Set(sec, "Antialiasing", Antialiasing);
                dg.Set(sec, "ForceVerticalSync", VSync ? "true" : "false");
            }
            dg.Set("Glide", "TMUFiltering", Filtering);
            // Direct3D: "as the game wants" gets 16x anisotropic filtering on top (point-sampled UI stays sharp)
            dg.Set("DirectX", "Filtering", Filtering == "appdriven" ? "16" : Filtering);
            UseFakeFullscreen(dg);
            dg.Save();

            var rf = IniDoc.Load(Path.Combine(Dir, ReqfixIni));
            rf.Set("Mouse", "LookScale", LookScale.ToString("0.00", Inv));
            rf.Set("Mouse", "RawInput", RawInput ? "1" : "0");
            // 1 still installs the low-level mouse hook. 0 disables it.
            rf.Set("Engine", "MouseBudget", MouseBudget ? "1" : "0");
            rf.Set("Mouse", "MenuCursorScale", MenuCursorDesktopSpeed ? "auto" : "0");
            rf.Set("Subtitles", "AllSpeech", SubtitlesAllSpeech ? "1" : "0");
            rf.Set("Launcher", "Renderer", Renderer);
            rf.Save();

            WriteAlsoft(Dir, Headphones);
            Config.Save(Path.Combine(Dir, Game.ConfigFile));
        }

        /// <summary>
        /// Exclusive fullscreen drops the game to ~27 fps in a fixed 78 ms rhythm on current Windows/drivers
        /// (every second frame blocks ~70 ms in grBufferSwap); dgVoodoo's borderless "fake" fullscreen runs
        /// at a steady 60. Set it unless the player chose other attributes.
        /// </summary>
        static void UseFakeFullscreen(IniDoc dg)
        {
            if (string.IsNullOrEmpty(dg.Get("GeneralExt", "FullscreenAttributes")))
                dg.Set("GeneralExt", "FullscreenAttributes", "fake");
        }

        /// <summary>Applies new defaults to a dgVoodoo.conf an update kept.</summary>
        public static void MigrateDgVoodoo(string dir)
        {
            var path = Path.Combine(dir, DgVoodooConf);
            if (!File.Exists(path))
                return;
            var dg = IniDoc.Load(path);
            if (!string.IsNullOrEmpty(dg.Get("GeneralExt", "FullscreenAttributes")))
                return;
            UseFakeFullscreen(dg);
            dg.Save();
        }

        public static void WriteAlsoft(string dir, bool headphones)
        {
            var text = headphones
                ? "; Requiem HD Patch - OpenAL Soft: headphones (HRTF 3D audio)\r\n[general]\r\nchannels=stereo\r\nstereo-mode=headphones\r\nstereo-encoding=hrtf\r\n"
                : "; Requiem HD Patch - OpenAL Soft: speakers (channel layout from Windows)\r\n[general]\r\n";
            FileUtil.WriteAtomic(Path.Combine(dir, AlsoftIni), Encoding.ASCII.GetBytes(text));
        }

        static int ParseInt(string s, int fallback)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, Inv, out v) ? v : fallback;
        }

        static double ParseDouble(string s, double fallback)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, Inv, out v) && v > 0 ? v : fallback;
        }

        static bool ParseBool(string s, bool fallback)
        {
            if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase)) return false;
            return fallback;
        }
    }
}

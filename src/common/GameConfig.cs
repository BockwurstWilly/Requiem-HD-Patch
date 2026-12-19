using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace RequiemHD
{
    /// <summary>
    /// Gamers\latest.cfg as written by the game (save routine at 0x4d5490 in 3DFX.exe):
    ///   u32 name length (incl. NUL), name          u32 option flags      f32 mouse sensitivity
    ///   u32 video mode index    u8 ?    f32 ?      u8 3D sound provider   f32 x3 volumes
    ///   u8[256] input code -> action id
    /// </summary>
    class GameConfig
    {
        public const byte Unbound = 0x44;   // "Kein Befehl"
        public const byte Reserved = 0x46;  // inputs the game keeps for itself (Esc, Num Lock, ...)

        // option flag bits (verified in the look / run code)
        public const uint FlagAlwaysRun = 1u << 0;
        public const uint FlagFreeLook = 1u << 1;
        public const uint FlagInvertMouse = 1u << 2;
        public const uint FlagTextOnScreen = 1u << 18;  // tested by the speak command (0x655860 & 0x40000)

        // fixed provider numbers (bit index in the game's provider mask, see 0x4eb840)
        public const byte ProviderNone = 0, ProviderEax = 1, ProviderA3D = 2, ProviderDs3dHw = 3, ProviderDs3dSw = 4;

        // factory key map, evaluated from the default-bindings routine at 0x467070
        const string DefaultKeyMapHex =
"4446212223242526274444284444441e131200151444444444441d1c200e1f02010328444444444444440b441011054244444444444444440c0444434444443f404444444146460900443e060a073d08014444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444644444444444444444444444444444418001a440644074419011b1617444444444444444646444444444444444444444444444444444444444444444444444444444444440e0f4444";

        public byte[] Name = Encoding.ASCII.GetBytes("*\0");
        public uint Flags = 0x01290003;
        public float Sensitivity = 0.5f;
        public uint VideoMode;
        public byte Unknown1;
        public float Unknown2 = 0.5f;
        public byte Provider = ProviderEax;
        public float Volume1 = 1f, Volume2 = 1f, Volume3 = 1f;
        public byte[] Keys = DefaultKeyMap();

        public static byte[] DefaultKeyMap()
        {
            var hex = DefaultKeyMapHex;
            var keys = new byte[256];
            for (int i = 0; i < 256; i++)
                keys[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return keys;
        }

        public static GameConfig Load(string path)
        {
            var b = File.ReadAllBytes(path);
            var c = new GameConfig();
            int n = BitConverter.ToInt32(b, 0);
            // name, then 30 bytes of settings (4+4+4+1+4+1+12), then the 256-byte key map
            if (n < 1 || n > 64 || b.Length != 4 + n + 30 + 256)
                throw new InvalidDataException(T.Get("cfg_bad", path));
            int p = 4;
            c.Name = b.Skip(p).Take(n).ToArray(); p += n;
            c.Flags = BitConverter.ToUInt32(b, p); p += 4;
            c.Sensitivity = BitConverter.ToSingle(b, p); p += 4;
            c.VideoMode = BitConverter.ToUInt32(b, p); p += 4;
            c.Unknown1 = b[p++];
            c.Unknown2 = BitConverter.ToSingle(b, p); p += 4;
            c.Provider = b[p++];
            c.Volume1 = BitConverter.ToSingle(b, p); p += 4;
            c.Volume2 = BitConverter.ToSingle(b, p); p += 4;
            c.Volume3 = BitConverter.ToSingle(b, p); p += 4;
            Array.Copy(b, p, c.Keys, 0, 256);
            return c;
        }

        public static GameConfig LoadOrDefault(string path)
        {
            return File.Exists(path) ? Load(path) : new GameConfig();
        }

        public void Save(string path)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(Name.Length);
            w.Write(Name);
            w.Write(Flags);
            w.Write(Sensitivity);
            w.Write(VideoMode);
            w.Write(Unknown1);
            w.Write(Unknown2);
            w.Write(Provider);
            w.Write(Volume1);
            w.Write(Volume2);
            w.Write(Volume3);
            w.Write(Keys);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            FileUtil.WriteAtomic(path, ms.ToArray());
        }

        public bool GetFlag(uint bit) { return (Flags & bit) != 0; }
        public void SetFlag(uint bit, bool on) { Flags = on ? Flags | bit : Flags & ~bit; }

        public IEnumerable<int> InputsFor(byte action)
        {
            for (int i = 0; i < 256; i++)
                if (Keys[i] == action)
                    yield return i;
        }

        public static bool IsReserved(int input)
        {
            return DefaultKeyMap()[input] == Reserved;
        }
    }

    /// <summary>The bindable actions in the order of the game's controls menu (table at 0x535308).</summary>
    static class Actions
    {
        public static readonly int[,] Table =
        {
            { 0, 1600 }, { 1, 1601 }, { 2, 1602 }, { 3, 1603 }, { 4, 1604 }, { 5, 1605 }, { 6, 1606 }, { 7, 1607 },
            { 8, 1608 }, { 9, 1609 }, { 10, 1610 }, { 11, 1611 }, { 12, 1612 }, { 13, 1613 }, { 14, 1614 },
            { 31, 1631 }, { 18, 1618 }, { 20, 1620 }, { 32, 1632 }, { 33, 1633 }, { 34, 1634 }, { 35, 1635 },
            { 36, 1636 }, { 37, 1637 }, { 38, 1638 }, { 39, 1639 }, { 40, 1642 }, { 41, 1643 }, { 42, 1644 },
            { 43, 1645 }, { 44, 1646 }, { 45, 1647 }, { 46, 1648 }, { 47, 1649 }, { 48, 1650 }, { 49, 1651 },
            { 50, 1652 }, { 51, 1653 }, { 52, 1654 }, { 53, 1655 }, { 54, 1656 }, { 55, 1658 }, { 56, 1659 },
            { 57, 1661 }, { 58, 1662 }, { 59, 1663 }, { 60, 1664 }, { 61, 1666 }, { 62, 1667 }, { 63, 1668 },
            { 64, 1669 }, { 65, 1670 }, { 67, 1671 }, { 66, 1672 }, { 15, 1615 }, { 16, 1616 }, { 17, 1617 },
            { 19, 1619 }, { 21, 1621 }, { 22, 1622 }, { 23, 1623 }, { 24, 1624 }, { 25, 1625 }, { 26, 1626 },
            { 27, 1627 }, { 28, 1628 }, { 29, 1629 }, { 30, 1630 },
        };

        /// <summary>Action names straight from the game's string table, i.e. in the game's language.</summary>
        public static Dictionary<int, string> LoadNames(string exePath)
        {
            var names = new Dictionary<int, string>();
            IntPtr mod = NativeMethods.LoadLibraryEx(exePath, IntPtr.Zero, NativeMethods.LOAD_LIBRARY_AS_DATAFILE | NativeMethods.LOAD_LIBRARY_AS_IMAGE_RESOURCE);
            try
            {
                var sb = new StringBuilder(256);
                for (int r = 0; r < Table.GetLength(0); r++)
                {
                    string s = null;
                    if (mod != IntPtr.Zero && NativeMethods.LoadString(mod, (uint)Table[r, 1], sb, sb.Capacity) > 0)
                        s = sb.ToString().Trim();
                    names[Table[r, 0]] = string.IsNullOrEmpty(s) ? "#" + Table[r, 0] : s;
                }
            }
            finally
            {
                if (mod != IntPtr.Zero)
                    NativeMethods.FreeLibrary(mod);
            }
            return names;
        }
    }

    /// <summary>Names for the game's input codes: DirectInput scan codes plus mouse/joystick codes.</summary>
    static class InputNames
    {
        public const int MouseLeft = 0xFC, MouseRight = 0xFD, MouseMiddle = 0xFE;

        public static string Name(int code)
        {
            switch (code)
            {
                case MouseLeft: return T.Get("key_mouse_l");
                case MouseRight: return T.Get("key_mouse_r");
                case MouseMiddle: return T.Get("key_mouse_m");
                case 0xFF: return T.Get("key_wheel");
                case 0xC5: return "Pause";
            }
            if (code >= 0xE0 && code <= 0xEF)
                return T.Get("key_joy_btn", code - 0xE0 + 1);
            if (code >= 0xF0 && code <= 0xF5)
                return T.Get("key_joy_axis", code - 0xF0 + 1);
            // let Windows name the key: localized and correct for the active layout (QWERTZ, AZERTY, ...)
            int lparam = (code & 0x7F) << 16;
            if ((code & 0x80) != 0)
                lparam |= 1 << 24;
            var sb = new StringBuilder(64);
            if (NativeMethods.GetKeyNameText(lparam, sb, sb.Capacity) > 0)
            {
                // Windows reports "NACH-OBEN", "STRG-RECHTS": show "Nach-Oben", "Strg-Rechts"
                var name = sb.ToString();
                return name.Length <= 1 ? name : System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
            }
            return string.Format("0x{0:X2}", code);
        }
    }

    static class NativeMethods
    {
        public const uint LOAD_LIBRARY_AS_DATAFILE = 0x2, LOAD_LIBRARY_AS_IMAGE_RESOURCE = 0x20;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);

        [DllImport("kernel32.dll")]
        public static extern bool FreeLibrary(IntPtr mod);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int LoadString(IntPtr mod, uint id, StringBuilder buffer, int size);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetKeyNameText(int lparam, StringBuilder buffer, int size);

        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int processId);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);
    }

    static class FileUtil
    {
        /// <summary>Write via a temp file so a crash never leaves a half-written config behind.</summary>
        public static void WriteAtomic(string path, byte[] data)
        {
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, data);
            if (File.Exists(path))
                File.Replace(tmp, path, null);
            else
                File.Move(tmp, path);
        }
    }

    static class KeyPresets
    {
        // Modern layout (made with the launcher): WASD + mouse, arrow keys and numpad left free
        const string ModernHex =
"444621222324252627444428444444421f0044151444444444441d1c20440201031128444444444444440b441044054444444444444444440c0444434444443f44444440414646444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444444644444444444444444444444444444418441a444444444419441b1617444444444444444646444444444444444444444444444444444444444444444444444444444444440e0f4444";

        /// <summary>Modern layout: WASD, Space/C/Shift/Alt, mouse left fire / right defence, E use.</summary>
        public static byte[] Modern()
        {
            var k = new byte[256];
            for (int i = 0; i < 256; i++)
                k[i] = Convert.ToByte(ModernHex.Substring(i * 2, 2), 16);
            k[0x12] = 30; // E = Reden/Benutzen (talk/use), unbound in the original layout file
            return k;
        }

        /// <summary>True if the map holds the modern layout (used to label the current state).</summary>
        public static bool IsModern(byte[] keys)
        {
            return Modern().SequenceEqual(keys);
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using System.IO;
using System.Runtime.InteropServices;

namespace RequiemHD
{
    // Geometry is in 96-dpi pixels. Only the artwork is rasterized ahead of time.
    static class Brass
    {
        public static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xff000000) | rgb); }
        public static void Fill(Graphics g, int color, float x, float y, float w, float h)
        { using (var b = new SolidBrush(C(color))) g.FillRectangle(b, x, y, w, h); }
        public static void Line(Graphics g, int color, float x, float y, float x2, float y2, float width = 1)
        { using (var p = new Pen(C(color), width)) g.DrawLine(p, x, y, x2, y2); }
        public static void Rim(Graphics g, int light, int dark, float x, float y, float w, float h)
        {
            Line(g, light, x, y, x + w - 1, y); Line(g, light, x, y, x, y + h - 1);
            Line(g, dark, x + w - 1, y, x + w - 1, y + h - 1); Line(g, dark, x, y + h - 1, x + w - 1, y + h - 1);
        }
        public static void Fade(Graphics g, int a, int b, float x, float y, float w, float h, bool horizontal = false)
        {
            var r = new RectangleF(x, y, w, h);
            using (var br = new LinearGradientBrush(r, C(a), C(b), horizontal ? 0f : 90f)) g.FillRectangle(br, r);
        }
        public static void Gem(Graphics g, float x, float y, float size)
        {
            var t = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(45);
            Fill(g, 0x382815, -size / 2, -size / 2, size, size);
            using (var p = new Pen(C(0xd0a055))) g.DrawRectangle(p, -size / 2, -size / 2, size, size);
            g.Restore(t);
        }
        public static void Title(Graphics g, string text, float x, float y, float size, float spacing, int color, bool bold = true)
        {
            using (var f = new Font("Georgia", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b = new SolidBrush(C(color)))
            using (var fmt = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                var widths = new float[text.Length]; float width = -spacing;
                for (int i = 0; i < text.Length; i++) width += widths[i] = g.MeasureString(text[i].ToString(), f, 500, fmt).Width + spacing;
                x -= width / 2; y -= f.GetHeight(96) / 2;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < text.Length; i++)
                {
                    string ch = text[i].ToString();
                    g.DrawString(ch, f, Brushes.Black, x + 1, y + 2, fmt);
                    g.DrawString(ch, f, b, x, y, fmt);
                    x += widths[i];
                }
            }
        }
        public static void Icon(Graphics g, int index, float x, float y, int col)
        {
            var state = g.Save();
            g.TranslateTransform(x - 12, y - 12);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(C(col), 1.6f))
            {
                p.LineJoin = LineJoin.Round;
                switch (index)
                {
                    case 0:
                        g.DrawRectangle(p, 2, 4, 20, 14); g.DrawLine(p, 8, 21, 16, 21); g.DrawLine(p, 12, 18, 12, 21);
                        g.DrawLines(p, new[] { new Point(5, 14), new Point(10, 9), new Point(13, 12), new Point(16, 9), new Point(20, 14) });
                        g.DrawLine(p, 6, 7, 7, 7); break;
                    case 1:
                        g.DrawPolygon(p, new[] { new Point(2, 9), new Point(6, 9), new Point(12, 4), new Point(12, 20), new Point(6, 15), new Point(2, 15) });
                        g.DrawArc(p, 9, 7, 9, 10, -55, 110); g.DrawArc(p, 5, 3, 17, 18, -55, 110); break;
                    case 2:
                        g.DrawArc(p, 5, 2, 14, 14, 180, 180); g.DrawArc(p, 5, 8, 14, 14, 0, 180);
                        g.DrawLine(p, 5, 9, 5, 15); g.DrawLine(p, 19, 9, 19, 15); g.DrawLine(p, 5, 10, 19, 10);
                        g.DrawLine(p, 12, 2, 12, 10); g.DrawLine(p, 10, 6, 14, 6); break;
                    case 3:
                        g.DrawRectangle(p, 1, 5, 22, 14);
                        for (int j = 4; j <= 19; j += 5) { g.DrawLine(p, j, 9, j + 2, 9); g.DrawLine(p, j, 12, j + 2, 12); }
                        g.DrawLine(p, 7, 15, 17, 15); break;
                    default:
                        g.DrawEllipse(p, 4, 3, 16, 16); g.DrawEllipse(p, 6, 5, 12, 12);
                        g.DrawLine(p, 12, 0, 12, 24); g.DrawLine(p, 3, 9, 21, 9); g.DrawLine(p, 4, 8, 20, 8); break;
                }
            }
            g.Restore(state);
        }

        // Load game art from the selected installation. No game images are embedded in the EXE.
        static int[] Pixels(string dir, string file, int w, int h, int x, int y, int width)
        {
            using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb))
            {
                try
                {
                    using (var im = Image.FromFile(Path.Combine(dir, @"media\DIBs", file)))
                    using (var g = Graphics.FromImage(b))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(im, new Rectangle(x, y, width, width * im.Height / im.Width));
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is OutOfMemoryException || ex is UnauthorizedAccessException) { return null; }
                var data = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                int[] arr = new int[w * h];
                Marshal.Copy(data.Scan0, arr, 0, arr.Length); b.UnlockBits(data);
                return arr;
            }
        }
        static double Clamp(double x) { return Math.Max(0, Math.Min(1, x)); }
        static int RGB(double r, double g, double b)
        { return ((int)Math.Min(255, Math.Max(0, r)) << 16) | ((int)Math.Min(255, Math.Max(0, g)) << 8) | (int)Math.Min(255, Math.Max(0, b)); }
        static int Mix(int a, int b, double t)
        {
            double u = 1 - t;
            return RGB(((a >> 16) & 255) * u + ((b >> 16) & 255) * t, ((a >> 8) & 255) * u + ((b >> 8) & 255) * t, (a & 255) * u + (b & 255) * t);
        }
        public static Bitmap Artwork(string dir)
        {
            const int w = 994, h = 594;
            int[] logo = Pixels(dir, @"Splash01\splash01.BMP", 397, h, -9, -27, 606);
            int[] angel = Pixels(dir, @"Misc\Credits.bmp", 397, h, -26, 130, 610);
            int[] paper = Pixels(dir, @"Splash06\splash06.BMP", 592, h, -100, 0, 792);
            var b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            int[] data = new int[w * h]; var rnd = new Random(1999);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int c = 0x160f09;
                    if (x < 397)
                    {
                        int i = y * 397 + x;
                        if (angel != null) c = Mix(c, angel[i], Clamp((y - 130) / 101.0) * Clamp((577 - y) / 149.0));
                        if (logo != null)
                        {
                            double t = angel == null ? Clamp((430 - y) / 220.0) : Clamp((267 - y) / 113.0);
                            c = Mix(c, logo[i], t);
                        }
                        double v = Clamp(1 - Math.Min(Math.Min(x, 396 - x), Math.Min(y, h - y)) / 56.0);
                        double k = 1.15 * (1 - .59 * v * v);
                        double r = ((c >> 16) & 255), g = ((c >> 8) & 255), blue = c & 255;
                        c = RGB((r - 125) * 1.13 + 132, (g - 125) * 1.11 + 128, (blue - 125) * 1.05 + 120);
                        c = Mix(0x140c05, c, Clamp(k - .14));
                    }
                    else if (x >= 402)
                    {
                        int u = x - 402;
                        double f = Clamp(1 - Math.Pow((u - 390) / 520.0, 2) - Math.Pow((y - 120) / 580.0, 2));
                        c = Mix(0x100e0b, 0x201e1a, f);
                        if (paper != null) c = Mix(c, paper[y * 592 + u], .032 + .046 * f);
                        c = Mix(c, 0x090604, .65 * Clamp(1 - Math.Min(Math.Min(u, 591 - u), Math.Min(y, 593 - y)) / 29.0));
                        if (y >= 501) c = Mix(c, 0x100c08, .55);
                        int n = rnd.Next(-3, 4); c = RGB((c >> 16) + n, ((c >> 8) & 255) + n, (c & 255) + n);
                    }
                    data[y * w + x] = c;
                }
            var bits = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            Marshal.Copy(data, 0, bits.Scan0, data.Length); b.UnlockBits(bits);
            using (var g = Graphics.FromImage(b))
            {
                if (logo == null) { Title(g, "REQUIEM", 198, 102, 46, 3, 0xf2d295); Title(g, "AVENGING ANGEL", 198, 145, 16, 4, 0xeccd8a); }
                Rim(g, 0x876b46, 0x876b46, 0, 0, 397, h);
                Fade(g, 0xdaba80, 0x49301c, 397, 0, 5, h, true);
                Rim(g, 0x72583b, 0x72583b, 402, 0, 592, h);
                Line(g, 0x59462d, 402, 501, 993, 501);
            }
            return b;
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RequiemHD
{
    /// <summary>Typography and shared palette for the native launcher.</summary>
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(20, 16, 14);
        public static readonly Color Panel = Color.FromArgb(32, 26, 22);
        public static readonly Color PanelLight = Color.FromArgb(46, 38, 32);
        public static readonly Color Border = Color.FromArgb(90, 70, 52);
        public static readonly Color Text = Color.FromArgb(226, 210, 182);
        public static readonly Color TextDim = Color.FromArgb(190, 171, 137);
        public static readonly Color Accent = Color.FromArgb(105, 70, 38);
        public static readonly Color AccentLight = Color.FromArgb(237, 195, 130);
        public static readonly Color Good = Color.FromArgb(120, 170, 90);
        public static readonly Color Warn = Color.FromArgb(214, 160, 60);

        public const string Credits = "Made by BockwurstWilly using generative AI";

        public static float Zoom = 1;
        public static int Px(int n) { return (int)Math.Round(n * Zoom); }
        public static Font Body, Small, Bold, Field;
        public static void Init(float factor)
        {
            if (Body != null && Zoom == factor) return;
            Zoom = factor;
            Body = new Font("Tahoma", 16 * Zoom, FontStyle.Regular, GraphicsUnit.Pixel);
            Field = new Font("Tahoma", 15 * Zoom, FontStyle.Regular, GraphicsUnit.Pixel);
            Small = new Font("Tahoma", 13 * Zoom, FontStyle.Regular, GraphicsUnit.Pixel);
            Bold = new Font("Georgia", 16 * Zoom, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        public static Label Label(string text, Font font = null, Color? color = null)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = font ?? Body,
                ForeColor = color ?? Text,
                BackColor = Color.Transparent,
            };
        }

        public static CheckBox Check(string text)
        {
            return new GoldCheck { Text = text, Font = Body, ForeColor = Text };
        }

        public static BrassButton Button(string text, bool primary = false)
        {
            return new BrassButton(text, primary ? BrassButton.Kind.Gold : BrassButton.Kind.Normal);
        }

        public static void ScaleToDpi(Form form)
        {
            form.Scale(new SizeF(Zoom, Zoom));
        }

        /// <summary>The BockwurstWilly Labs logo embedded in the executable (res/labs.png), or null. A click opens the project site.</summary>
        public static Control Logo(Rectangle bounds, Color back)
        {
            var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("res/labs.png");
            if (s == null)
                return null;
            var box = new ImageBox(Image.FromStream(s)) { Bounds = bounds, BackColor = back, Cursor = Cursors.Hand };
            box.Click += delegate { try { System.Diagnostics.Process.Start("https://bockwurstwilly.github.io/"); } catch (Exception) { } };
            return box;
        }

        /// <summary>Credits line for the bottom bar of launcher and setup.</summary>
        public static Label CreditsLabel(Point location)
        {
            var l = Label(Credits, Small, TextDim);
            l.UseMnemonic = false; // show the '&' instead of treating it as a hotkey marker
            l.Location = location;
            return l;
        }

    }

    /// <summary>Image scaled with high-quality bicubic filtering (PictureBox scales crudely).</summary>
    class ImageBox : Control
    {
        readonly Image image;

        public ImageBox(Image image)
        {
            this.image = image;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(BackColor))
                g.FillRectangle(b, ClientRectangle);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = Math.Min((float)Width / image.Width, (float)Height / image.Height);
            float w = image.Width * scale, h = image.Height * scale;
            g.DrawImage(image, (Width - w) / 2, (Height - h) / 2, w, h);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                image.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Horizontal value slider in the theme colours (the stock TrackBar ignores dark colours).</summary>
    class RetroSlider : Control
    {
        int value, minimum, maximum = 100;
        bool dragging;
        public event EventHandler ValueChanged;

        public RetroSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            Size = new Size(260, 26);
            BackColor = Theme.Panel;
            TabStop = true;
        }

        public int Minimum { get { return minimum; } set { minimum = value; Value = this.value; } }
        public int Maximum { get { return maximum; } set { maximum = value; Value = this.value; } }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(minimum, Math.Min(maximum, value));
                if (v == this.value)
                    return;
                this.value = v;
                Invalidate();
                if (ValueChanged != null)
                    ValueChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnParentChanged(EventArgs e) { if (Parent != null) BackColor = Parent.BackColor; base.OnParentChanged(e); }

        int Track0 { get { return Theme.Px(8); } }
        int Track1 { get { return Width - Theme.Px(9); } }

        void SetFromX(int x)
        {
            float t = (float)(x - Track0) / (Track1 - Track0);
            Value = minimum + (int)Math.Round(t * (maximum - minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); dragging = true; SetFromX(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) SetFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dragging = false; base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Value--;
            if (e.KeyCode == Keys.Right) Value++;
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float z = Theme.Zoom;
            g.ScaleTransform(z, z);
            float cy = Height / z / 2;
            float t = maximum == minimum ? 0 : (float)(value - minimum) / (maximum - minimum);
            float x = (Track0 + t * (Track1 - Track0)) / z;
            Brass.Fill(g, 0x0b0907, 0, cy - 3, Width / z, 7);
            Brass.Rim(g, 0x403223, 0xb28c51, 0, cy - 3, Width / z, 7);
            Brass.Fade(g, 0x825a34, 0xe5c181, x - 8, cy - 11, 9, 23, true);
            Brass.Fade(g, 0xe5c181, 0x835626, x, cy - 11, 8, 23, true);
            Brass.Rim(g, Focused ? 0xffffff : 0xffdf99, 0x604120, x - 8, cy - 11, 16, 23);
        }
    }
}

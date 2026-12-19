using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace RequiemHD
{
    /// <summary>Dark, parchment-and-blood look shared by launcher and setup.</summary>
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(20, 16, 14);
        public static readonly Color Panel = Color.FromArgb(32, 26, 22);
        public static readonly Color PanelLight = Color.FromArgb(46, 38, 32);
        public static readonly Color Border = Color.FromArgb(90, 70, 52);
        public static readonly Color Text = Color.FromArgb(226, 210, 182);
        public static readonly Color TextDim = Color.FromArgb(150, 136, 114);
        public static readonly Color Accent = Color.FromArgb(150, 24, 18);
        public static readonly Color AccentLight = Color.FromArgb(196, 46, 32);
        public static readonly Color Good = Color.FromArgb(120, 170, 90);
        public static readonly Color Warn = Color.FromArgb(214, 160, 60);

        public const string Credits = "Made by BockwurstWilly using generative AI";

        public static readonly Font Body = new Font("Segoe UI", 9.5f);
        public static readonly Font Small = new Font("Segoe UI", 8.5f);
        public static readonly Font Bold = new Font("Segoe UI Semibold", 9.5f);

        static PrivateFontCollection fonts;

        /// <summary>The game's own SMASH.ttf if available, else a serif fallback.</summary>
        public static Font Display(string gameDir, float size)
        {
            try
            {
                if (fonts == null && gameDir != null)
                {
                    var ttf = Path.Combine(gameDir, @"media\Fonts\SMASH.ttf");
                    if (File.Exists(ttf))
                    {
                        fonts = new PrivateFontCollection();
                        fonts.AddFontFile(ttf);
                    }
                }
                if (fonts != null && fonts.Families.Length > 0)
                    return new Font(fonts.Families[0], size, FontStyle.Regular, GraphicsUnit.Point);
            }
            catch (Exception)
            {
            }
            return new Font("Georgia", size * 0.8f, FontStyle.Bold);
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

        public static ComboBox Combo(int width)
        {
            return new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = PanelLight,
                ForeColor = Text,
                Font = Body,
                Width = width,
            };
        }

        public static CheckBox Check(string text)
        {
            return new RetroCheck { Text = text, Font = Body, ForeColor = Text, BackColor = Panel };
        }

        public static RetroButton Button(string text, bool primary = false)
        {
            return new RetroButton { Text = text, Primary = primary, Font = primary ? Bold : Body };
        }

        /// <summary>
        /// Layouts are written in 96-DPI pixels. Fonts (in points) already follow the system DPI, so only
        /// bounds need scaling; done once, explicitly, after the form is built.
        /// </summary>
        public static void ScaleToDpi(Form form)
        {
            float dpi;
            using (var g = form.CreateGraphics())
                dpi = g.DpiX;
            if (Math.Abs(dpi - 96f) > 0.5f)
                form.Scale(new SizeF(dpi / 96f, dpi / 96f));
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

        public static void PaintBackground(Graphics g, Rectangle r)
        {
            using (var b = new LinearGradientBrush(r, Panel, Back, LinearGradientMode.Vertical))
                g.FillRectangle(b, r);
        }
    }

    /// <summary>Flat button with a dark-red bevel, drawn by hand so it looks the same everywhere.</summary>
    class RetroButton : Control
    {
        bool hover, down;
        public bool Primary;

        public RetroButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            Size = new Size(120, 32);
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color top, bottom;
            if (!Enabled)
            {
                top = bottom = Theme.Panel;
            }
            else if (Primary)
            {
                top = down ? Theme.Accent : hover ? Theme.AccentLight : Theme.Accent;
                bottom = Color.FromArgb(70, 10, 8);
            }
            else
            {
                top = hover ? Theme.PanelLight : Theme.Panel;
                bottom = Theme.Back;
            }
            using (var b = new LinearGradientBrush(r, top, bottom, LinearGradientMode.Vertical))
                g.FillRectangle(b, r);
            using (var p = new Pen(Focused || hover ? Theme.AccentLight : Theme.Border))
                g.DrawRectangle(p, r);
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? Theme.Text : Theme.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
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

    /// <summary>Check box drawn in the theme colours (the flat stock one draws a light check on white).</summary>
    class RetroCheck : CheckBox
    {
        public RetroCheck()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            AutoSize = false;
            Cursor = Cursors.Hand;
        }

        int Box { get { return Font.Height; } }

        // blend into whatever the check box sits on
        protected override void OnParentChanged(EventArgs e) { if (Parent != null) BackColor = Parent.BackColor; base.OnParentChanged(e); }

        // the size follows the (already DPI-sized) font; DPI scaling must only move the box
        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified & BoundsSpecified.Location);
        }

        protected override void OnTextChanged(EventArgs e) { FitSize(); base.OnTextChanged(e); }
        protected override void OnFontChanged(EventArgs e) { FitSize(); base.OnFontChanged(e); }

        void FitSize()
        {
            var t = TextRenderer.MeasureText(Text, Font);
            Size = new Size(Box + 8 + t.Width + 4, Math.Max(Box, t.Height) + 4);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int y = (Height - Box) / 2;
            var r = new Rectangle(1, y, Box - 2, Box - 2);
            using (var b = new SolidBrush(Checked ? Theme.Accent : Theme.PanelLight))
                g.FillRectangle(b, r);
            using (var p = new Pen(Focused ? Theme.AccentLight : Theme.Border))
                g.DrawRectangle(p, r);
            if (Checked)
            {
                using (var p = new Pen(Theme.Text, Math.Max(2f, Box / 7f)))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawLines(p, new[]
                    {
                        new PointF(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f),
                        new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.74f),
                        new PointF(r.Left + r.Width * 0.80f, r.Top + r.Height * 0.28f),
                    });
                }
            }
            TextRenderer.DrawText(g, Text, Font, new Point(Box + 8, (Height - TextRenderer.MeasureText(Text, Font).Height) / 2),
                Enabled ? ForeColor : Theme.TextDim);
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

        int Track0 { get { return 8; } }
        int Track1 { get { return Width - 9; } }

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
            using (var bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cy = Height / 2;
            float t = maximum == minimum ? 0 : (float)(value - minimum) / (maximum - minimum);
            int x = Track0 + (int)(t * (Track1 - Track0));
            using (var p = new Pen(Theme.Border, 4))
                g.DrawLine(p, Track0, cy, Track1, cy);
            using (var p = new Pen(Theme.AccentLight, 4))
                g.DrawLine(p, Track0, cy, x, cy);
            var knob = new Rectangle(x - 7, cy - 9, 14, 18);
            using (var b = new LinearGradientBrush(knob, Theme.Text, Theme.TextDim, LinearGradientMode.Vertical))
                g.FillRectangle(b, knob);
            using (var p = new Pen(Focused ? Theme.AccentLight : Theme.Back))
                g.DrawRectangle(p, knob);
        }
    }
}

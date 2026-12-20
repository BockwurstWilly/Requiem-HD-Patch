using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static RequiemHD.Brass;

namespace RequiemHD
{
    class Plate : Panel
    {
        public Plate() { DoubleBuffered = true; BackColor = Color.Transparent; }
    }

    class BrassButton : Button
    {
        public enum Kind { Normal, Tab, Play, Gold, Small, Link }
        public Kind Style;
        public int Symbol = -1;
        public bool Active;
        bool hot, down;
        public BrassButton(string caption, Kind style)
        {
            Style = style; Text = caption; Cursor = Cursors.Hand; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hot = down = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; base.OnMouseUp(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var scale = Theme.Zoom;
            var state = g.Save();
            if (Style == Kind.Link)
            {
                // A flat button may skip the background pass. Repaint the exact
                // strip of the parent artwork before drawing the caption.
                if (Parent == null) g.Clear(C(0x17130e));
                else
                {
                    var origin = g.Save();
                    g.TranslateTransform(-Left, -Top);
                    using (var background = new PaintEventArgs(g, Bounds))
                        InvokePaintBackground(Parent, background);
                    g.Restore(origin);
                }
            }
            g.ScaleTransform(scale, scale);
            float w = Width / scale, h = Height / scale;
            bool nav = Style == Kind.Tab, play = Style == Kind.Play, gold = Style == Kind.Gold;
            bool raised = Active || gold;
            if (Style == Kind.Link)
            {
                Title(g, Text, w / 2, h / 2, 14, 0, hot ? 0xffdc95 : 0xc2a675, false);
                if (hot) Line(g, 0xb38b50, 7, h - 4, w - 7, h - 4);
            }
            else
            {
                int a = play ? 0x8c3822 : raised ? 0x654e30 : 0x453d32;
                int b = play ? 0x631c12 : raised ? 0x46311b : 0x2b2620;
                int c = play ? 0x49100c : raised ? 0x352513 : 0x221e19;
                int d = play ? 0x9c3d19 : raised ? 0x533a20 : 0x342e25;
                if (Active || down) Fade(g, 0x21140b, 0x56371d, 0, 0, w, h);
                else { Fade(g, a, b, 0, 0, w, h / 2 + 1); Fade(g, c, d, 0, h / 2, w, h / 2 + 1); }
                Rim(g, 0x17100b, 0x17100b, 0, 0, w, h);
                Rim(g, play ? 0xf2bd71 : raised ? 0xc49658 : 0x857358, Active ? 0xc69250 : 0x140e0b, 1, 1, w - 2, h - 2);
                if (play)
                {
                    Rim(g, 0xc99856, 0xbe8a42, 2, 2, w - 4, h - 4);
                    Rim(g, 0x986837, 0x986837, 3, 3, w - 6, h - 6);
                    Rim(g, 0xf2b56c, 0xa56538, 6, 6, w - 12, h - 12);
                    g.SmoothingMode = SmoothingMode.AntiAlias; Gem(g, 32, h / 2, 11); Gem(g, w - 32, h / 2, 11);
                }
                else if (!nav && Style != Kind.Small) Rim(g, 0x826540, 0x705632, 5, 5, w - 10, h - 10);
                if (hot && !down) using (var brush = new SolidBrush(Color.FromArgb(34, 255, 194, 103))) g.FillRectangle(brush, 1, 1, w - 2, h - 2);
                if (down) g.TranslateTransform(1, 1);
                float size = play ? 27 : nav ? 17 : h < 40 ? 14 : 17;
                if (h < 30 && Style != Kind.Small) size = 12;
                if (Style == Kind.Small) size = 16;
                if (nav)
                {
                    using (var f = new Font("Georgia", size, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        float tw = g.MeasureString(Text, f, 500, StringFormat.GenericTypographic).Width;
                        Icon(g, Symbol, (w - tw) / 2 - 5, h / 2, Active ? 0xffce73 : 0xc8ab76);
                    }
                }
                Title(g, Text, w / 2 + (nav ? 16 : 0), h / 2, size, play ? 5 : 0,
                    !Enabled ? 0x95836b : play ? 0xffe4a3 : Active || gold || hot ? 0xffdf9c : 0xd3c09d, nav || play || Style == Kind.Small);
            }
            if (Focused && ShowFocusCues) Rim(g, 0xfadca4, 0xfadca4, 3, 3, w - 6, h - 6);
            g.Restore(state);
        }
    }

    class GoldCheck : CheckBox
    {
        public GoldCheck()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent; Cursor = Cursors.Hand; AutoSize = false;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var state = g.Save();
            g.Clear(C(0x100d08));
            g.ScaleTransform(Theme.Zoom, Theme.Zoom);
            Fill(g, 0x100d08, 1, 1, 22, 22); Rim(g, 0x080604, 0xaf8b52, 0, 0, 24, 24);
            Rim(g, Focused ? 0xffdb94 : 0x8b693f, 0x352210, 1, 1, 22, 22);
            if (Checked)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var pts = new[] { new Point(5, 12), new Point(10, 17), new Point(20, 5) };
                using (var p = new Pen(C(0x754622), 5)) g.DrawLines(p, pts);
                using (var p = new Pen(C(0xffcc79), 3)) g.DrawLines(p, pts);
            }
            g.Restore(state);
        }
    }

    class GoldCombo : ComboBox
    {
        public GoldCombo()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            DropDownStyle = ComboBoxStyle.DropDownList; DrawMode = DrawMode.OwnerDrawFixed; FlatStyle = FlatStyle.Flat;
            Font = Theme.Field; BackColor = C(0x191510); ForeColor = C(0xefd6a7); Cursor = Cursors.Hand;
            ItemHeight = Theme.Px(28); MaxDropDownItems = 9;
        }
        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; float z = Theme.Zoom, w = Width / z, h = Height / z;
            var state = g.Save(); g.ScaleTransform(z, z);
            Fade(g, 0x080705, 0x221e17, 0, 0, w, h);
            Rim(g, Focused ? 0xd4a15d : 0x4c3e2c, 0x816744, 0, 0, w, h);
            float y = (h - 23) / 2;
            Fade(g, 0x614b30, 0x45331f, w - 28, y, 23, 23);
            Rim(g, 0xad8a54, 0x362515, w - 28, y, 23, 23);
            using (var br = new SolidBrush(C(0xf6d696))) g.FillPolygon(br, new[] { new PointF(w - 22, y + 9), new PointF(w - 10, y + 9), new PointF(w - 16, y + 16) });
            g.Restore(state);
            DrawLabel(g, SelectedIndex < 0 ? "" : GetItemText(SelectedItem), ClientRectangle, Theme.Px(34));
        }
        void DrawLabel(Graphics g, string value, Rectangle r, int right)
        {
            r.X += Theme.Px(11); r.Width -= Theme.Px(11) + right;
            TextRenderer.DrawText(g, value, Font, r, ForeColor, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            using (var b = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? C(0x684222) : BackColor)) e.Graphics.FillRectangle(b, e.Bounds);
            DrawLabel(e.Graphics, GetItemText(Items[e.Index]), e.Bounds, 5);
        }
    }
}

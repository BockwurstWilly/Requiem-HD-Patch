using System;
using System.Drawing;
using System.Windows.Forms;
using static RequiemHD.Brass;

namespace RequiemHD
{
    // Keep the DataGridView selection, keyboard navigation and accessibility.
    // The brass rail mirrors the first displayed row, including after a keyboard assignment.
    class KeyGrid : DataGridView
    {
        public KeyGrid()
        {
            DoubleBuffered = true;
            ScrollBars = ScrollBars.None;
        }
        public int LastTop { get { return Math.Max(0, Rows.Count - Math.Max(1, DisplayedRowCount(false))); } }
        public void ScrollTo(int first)
        {
            if (Rows.Count > 0) FirstDisplayedScrollingRowIndex = Math.Max(0, Math.Min(LastTop, first));
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int count = SystemInformation.MouseWheelScrollLines;
            if (count < 0) count = DisplayedRowCount(false);
            ScrollTo(FirstDisplayedScrollingRowIndex - Math.Sign(e.Delta) * count);
        }
    }

    class KeyRail : Control
    {
        readonly KeyGrid view;
        int offset;
        public KeyRail(KeyGrid table)
        {
            view = table;
            view.Scroll += (s, e) => Invalidate();
            view.SelectionChanged += (s, e) => Invalidate();
            view.RowsAdded += (s, e) => Invalidate();
            view.VisibleChanged += (s, e) => Invalidate();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand; TabStop = false;
        }
        int Thumb { get { return Math.Max(Theme.Px(28), Height * view.DisplayedRowCount(false) / Math.Max(1, view.Rows.Count)); } }
        int TopY { get { return (Height - Thumb) * Math.Max(0, view.FirstDisplayedScrollingRowIndex) / Math.Max(1, view.LastTop); } }
        void MoveThumb(int y)
        {
            view.ScrollTo((int)Math.Round((y - offset) * (double)view.LastTop / Math.Max(1, Height - Thumb)));
            Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            view.Focus();
            offset = e.Y >= TopY && e.Y < TopY + Thumb ? e.Y - TopY : Thumb / 2;
            Capture = true; MoveThumb(e.Y);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && e.Button == MouseButtons.Left) MoveThumb(e.Y);
        }
        protected override void OnMouseUp(MouseEventArgs e) { Capture = false; base.OnMouseUp(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { view.ScrollTo(view.FirstDisplayedScrollingRowIndex - Math.Sign(e.Delta) * 3); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(C(0x100d09));
            Rim(g, 0x443425, 0x776044, 0, 0, Width, Height);
            int y = TopY, h = Thumb;
            Fade(g, 0xb4925e, 0x5d4527, 2, y + 1, Width - 4, h - 2, true);
            Rim(g, 0xe7be7e, 0x453013, 2, y + 1, Width - 4, h - 2);
            for (int i = -1; i <= 1; i++) Line(g, 0x4f381c, 4, y + h / 2 + i * Theme.Px(3), Width - 5, y + h / 2 + i * Theme.Px(3));
        }
    }
}

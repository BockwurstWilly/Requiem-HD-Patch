using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RequiemHD
{
    /// <summary>Assign keys / mouse buttons to one action. Works on a copy until OK.</summary>
    partial class KeyBindDialog : Form
    {
        readonly GameConfig cfg;
        readonly byte action;
        readonly Dictionary<int, string> names;
        readonly byte[] keys;
        readonly FlowLayoutPanel list = new FlowLayoutPanel();
        readonly Label note = Theme.Label("", Theme.Small, Theme.TextDim);

        public KeyBindDialog(GameConfig cfg, byte action, Dictionary<int, string> names)
        {
            this.cfg = cfg;
            this.action = action;
            this.names = names;
            keys = (byte[])cfg.Keys.Clone();

            Text = T.Get("kb_title");
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(470, 330);

            var head = Theme.Label(names[action], Theme.Bold, Theme.AccentLight);
            head.Location = new Point(18, 14);
            Controls.Add(head);

            var cur = Theme.Label(T.Get("kb_current"), Theme.Small, Theme.TextDim);
            cur.Location = new Point(18, 42);
            Controls.Add(cur);
            list.Bounds = new Rectangle(16, 62, 438, 76);
            list.BackColor = Theme.Panel;
            list.AutoScroll = true;
            Controls.Add(list);

            var box = new CaptureBox { Bounds = new Rectangle(16, 144, 438, 86) };
            box.Captured += OnCaptured;
            Controls.Add(box);

            note.Location = new Point(18, 238);
            note.MaximumSize = new Size(440, 0);
            Controls.Add(note);

            var ok = Theme.Button(T.Get("btn_ok"), true);
            ok.Bounds = new Rectangle(ClientSize.Width - 236, ClientSize.Height - 46, 106, 32);
            ok.Click += (o, e) =>
            {
                Array.Copy(keys, cfg.Keys, 256);
                DialogResult = DialogResult.OK;
            };
            var cancel = Theme.Button(T.Get("btn_cancel"));
            cancel.Bounds = new Rectangle(ClientSize.Width - 122, ClientSize.Height - 46, 106, 32);
            cancel.Click += (o, e) => DialogResult = DialogResult.Cancel;
            Controls.AddRange(new Control[] { ok, cancel });
            CancelButton = null;
            Shown += (o, e) => box.Focus();
            Theme.ScaleToDpi(this);
            Refill(); // after scaling: chips are sized from the DPI-sized font
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Brass.Fade(e.Graphics, 0x302a22, 0x14110e, 0, 0, ClientSize.Width, ClientSize.Height);
            Brass.Rim(e.Graphics, 0xb6996e, 0x695233, 0, 0, ClientSize.Width, ClientSize.Height);
        }

        void Refill()
        {
            while (list.Controls.Count > 0) list.Controls[0].Dispose();
            for (int i = 0; i < 256; i++)
            {
                if (keys[i] != action)
                    continue;
                int input = i;
                var chip = Theme.Button(InputNames.Name(input) + "   ✕");
                chip.Font = Theme.Small;
                var m = TextRenderer.MeasureText(chip.Text, Theme.Small);
                chip.Size = new Size(m.Width + Theme.Px(35), m.Height + Theme.Px(12));
                chip.Margin = new Padding(4);
                chip.Click += (o, e) => { keys[input] = GameConfig.Unbound; Refill(); };
                list.Controls.Add(chip);
            }
            if (list.Controls.Count == 0)
                list.Controls.Add(new Label { Text = T.Get("kb_none"), AutoSize = true, ForeColor = Theme.TextDim, Margin = new Padding(6) });
        }

        void OnCaptured(int input)
        {
            if (GameConfig.IsReserved(input))
            {
                note.ForeColor = Theme.Warn;
                note.Text = T.Get("kb_reserved", InputNames.Name(input));
                return;
            }
            byte before = keys[input];
            keys[input] = action;
            note.ForeColor = Theme.TextDim;
            note.Text = before != GameConfig.Unbound && before != action && names.ContainsKey(before)
                ? T.Get("kb_moved", InputNames.Name(input), names[before])
                : T.Get("kb_added", InputNames.Name(input));
            Refill();
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }
    }

    /// <summary>
    /// Focusable area that reports the game input code of the next key or mouse button:
    /// keyboard = DirectInput scan code (scan code, 0x80 for extended keys), mouse = 0xFC..0xFE.
    /// </summary>
    class CaptureBox : Control
    {
        const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
        const int VK_PAUSE = 0x13, VK_NUMLOCK = 0x90, VK_ESCAPE = 0x1B;
        const uint MAPVK_VK_TO_VSC_EX = 4;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint MapVirtualKey(uint code, uint mapType);
        public event Action<int> Captured;
        readonly Timer altGr = new Timer { Interval = 40 };
        int pendingCtrl = -1;

        public CaptureBox()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            // AltGr arrives as a fake left Ctrl followed by right Alt: hold Ctrl back for a moment
            altGr.Tick += (o, e) => { altGr.Stop(); if (pendingCtrl >= 0) Fire(pendingCtrl); pendingCtrl = -1; };
        }

        protected override bool IsInputKey(Keys keyData) { return true; }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_KEYDOWN || m.Msg == WM_SYSKEYDOWN)
            {
                int vk = (int)m.WParam;
                long lp = m.LParam.ToInt64();
                if (vk == VK_ESCAPE)
                {
                    // Esc is reserved by the game; here it closes the dialog
                    var form = FindForm();
                    if (form != null)
                        form.DialogResult = DialogResult.Cancel;
                    return;
                }
                bool repeat = (lp & (1L << 30)) != 0;
                if (!repeat)
                {
                    int scan = (int)((lp >> 16) & 0xFF);
                    bool ext = (lp & (1L << 24)) != 0;
                    if (scan == 0)
                    {
                        // injected keys (macro tools, remappers) may carry only the virtual key
                        uint sc = MapVirtualKey((uint)vk, MAPVK_VK_TO_VSC_EX);
                        scan = (int)(sc & 0xFF);
                        ext = (sc & 0xFF00) == 0xE000;
                    }
                    if (scan == 0)
                        return;
                    int code = scan | (ext ? 0x80 : 0);
                    if (vk == VK_PAUSE) code = 0xC5;
                    if (vk == VK_NUMLOCK) code = 0x45;
                    if (code == 0x1D)
                    {
                        pendingCtrl = code;
                        altGr.Stop();
                        altGr.Start();
                    }
                    else
                    {
                        if (code == 0xB8)
                            pendingCtrl = -1;
                        if (pendingCtrl >= 0) { Fire(pendingCtrl); pendingCtrl = -1; }
                        Fire(code);
                    }
                }
                return; // swallow, so Alt/F10 do not open the system menu
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!Focused)
            {
                Focus();
                return; // first click only activates the box
            }
            if (e.Button == MouseButtons.Left) Fire(InputNames.MouseLeft);
            else if (e.Button == MouseButtons.Right) Fire(InputNames.MouseRight);
            else if (e.Button == MouseButtons.Middle) Fire(InputNames.MouseMiddle);
        }

        void Fire(int code)
        {
            if (Captured != null)
                Captured(code);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Focused ? Color.FromArgb(60, 20, 16) : Theme.Panel))
                e.Graphics.FillRectangle(b, r);
            using (var p = new Pen(Focused ? Theme.AccentLight : Theme.Border, 2))
                e.Graphics.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
            TextRenderer.DrawText(e.Graphics, Focused ? T.Get("kb_press") : T.Get("kb_click"), Theme.Bold, r,
                Focused ? Theme.Text : Theme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) altGr.Dispose();
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using static RequiemHD.Brass;
using Kind = RequiemHD.BrassButton.Kind;

namespace RequiemHD
{
    partial class LauncherForm
    {
        readonly ToolTip hints = new ToolTip { InitialDelay = 650, ReshowDelay = 200, AutoPopDelay = 10000 };
        readonly List<BrassButton> tabs = new List<BrassButton>();
        BrassButton reset, advanced, info;
        int current;
        readonly Bitmap art;
        static string L(string de, string en) { return T.German ? de : en; }

        public LauncherForm(string dir, float? testScale = null)
        {
            this.dir = dir;
            check = Game.Check(dir);
            s = PatchSettings.Load(dir);
            actionNames = Actions.LoadNames(Path.Combine(dir, Game.GlideExe));
            Text = "Requiem: Avenging Angel - HD Launcher " + Version.Text;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            BackColor = Theme.Back; ForeColor = Theme.Text;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            using (var g = CreateGraphics()) Theme.Init(testScale ?? Math.Min(g.DpiX / 96f, Math.Min((area.Width - 8) / 1016f, (area.Height - 8) / 648f)));
            Font = Theme.Body;
            status.Font = Theme.Small;
            ClientSize = new Size(Theme.Px(1016), Theme.Px(648));
            StartPosition = FormStartPosition.Manual;
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Path.Combine(dir, Game.GlideExe)); } catch (IOException) { }
            art = Artwork(dir);
            SuspendLayout();
            BuildLayout();
            LoadValues(); ShowPage(0); UpdateStatus();
            ResumeLayout(true);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x84 && (int)m.Result == 1)
            {
                var p = PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
                if (p.Y < Theme.Px(43) && p.X < Theme.Px(942)) m.Result = (IntPtr)2;
            }
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.F4) { ChooseTest(); return true; }
            if (key == Keys.F1) { ShowPage(4); return true; }
            if (key == Keys.Escape && current == 4) { ShowPage(0); return true; }
            if (key == (Keys.Control | Keys.Tab)) { ShowPage((current + 1) % 4); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics; var state = g.Save();
            g.ScaleTransform(Theme.Zoom, Theme.Zoom);
            Fade(g, 0xb19363, 0x443425, 0, 0, 1016, 648, true);
            Rim(g, 0xc5a375, 0x231e18, 0, 0, 1016, 648);
            Fill(g, 0x100d0b, 7, 7, 1002, 634);
            Fade(g, 0x544738, 0x312820, 8, 8, 1000, 18);
            Fade(g, 0x201a15, 0x34291f, 8, 25, 1000, 17);
            Rim(g, 0xb19b73, 0x8e734d, 8, 8, 1000, 34);
            Brass.Icon(g, 0xff, 30, 25, 0xe5c28a);
            Title(g, "HD LAUNCHER", 118, 25, 14, 2, 0xe5c28a);
            Title(g, Version.Text, 250, 25, 13, 1, 0xd4ba8a, false);
            Line(g, 0x100b08, 314, 25, 936, 25); Line(g, 0x615038, 314, 26, 936, 26);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (art != null) g.DrawImage(art, new Rectangle(10, 45, 994, 594));
            g.Restore(state);
        }
        static void Put(Control parent, Control c, int x, int y, int w, int h)
        {
            c.Bounds = new Rectangle(Theme.Px(x), Theme.Px(y), Theme.Px(w), Theme.Px(h));
            parent.Controls.Add(c);
        }
        BrassButton AddButton(Control parent, string caption, Kind style, int x, int y, int w, int h, Action click)
        {
            var b = new BrassButton(caption, style);
            Put(parent, b, x, y, w, h);
            b.Click += (o, e) =>
            {
                try { click(); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception || ex is InvalidDataException)
                { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            return b;
        }
        void BuildLayout()
        {
            int[] starts = { 432, 567, 702, 837, 985 };
            string[] names = { T.Get("nav_gfx"), T.Get("nav_audio"), T.Get("nav_mouse"), L("Tasten", "Keys") };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var b = AddButton(this, names[i], Kind.Tab, starts[i], 62, starts[i + 1] - starts[i] - 5, 54, () => ShowPage(index));
                b.Symbol = i; tabs.Add(b);
            }
            AddButton(this,L("Diagnose  F4","Diagnostics  F4"),Kind.Small,770,12,164,26,ChooseTest);
            info = AddButton(this, "?", Kind.Small, 946, 13, 24, 24, () => ShowPage(current == 4 ? 0 : 4));
            hints.SetToolTip(info, T.Get("nav_info") + " (F1)"); info.AccessibleName = T.Get("nav_info");
            var exit = AddButton(this, "×", Kind.Small, 979, 13, 24, 24, Close);
            exit.AccessibleName = T.Get("btn_close"); hints.SetToolTip(exit, exit.AccessibleName);
            pages.Add(BuildGraphicsPage()); pages.Add(BuildAudioPage()); pages.Add(BuildMousePage());
            pages.Add(BuildKeysPage()); pages.Add(BuildInfoPage());
            foreach (var p in pages) { p.Visible = false; Put(this, p, 412, 120, 591, 425); }
            AddButton(this, T.Get("btn_play"), Kind.Play, 42, 543, 332, 73, Play);
            reset = AddButton(this, L("Standard", "Defaults"), Kind.Normal, 446, 570, 117, 46, Defaults);
            hints.SetToolTip(reset, L("Aktuellen Reiter zurücksetzen", "Reset this tab"));
            advanced = AddButton(this, L("Erweitert …", "Advanced …"), Kind.Link, 641, 579, 120, 29, OpenDgVoodooCpl);
            hints.SetToolTip(advanced, T.Get("gfx_adv"));
            status.AutoSize = false; status.AutoEllipsis = true; status.TextAlign = ContentAlignment.MiddleCenter;
            Put(this, status, 570, 565, 247, 56);
            statusTimer.Tick += (o, e) => ShowWarning();
            AddButton(this, T.Get("btn_apply"), Kind.Gold, 826, 570, 146, 46, () => { if (SaveAll()) SetStatus(T.Get("st_saved"), Theme.Good); });
        }

        void ShowPage(int index)
        {
            current = index;
            for (int i = 0; i < pages.Count; i++) pages[i].Visible = i == index;
            for (int i = 0; i < 4; i++) { tabs[i].Active = i == index; tabs[i].Invalidate(); }
            reset.Visible = index != 4; info.Active = index == 4; info.Invalidate();
            ShowWarning();
        }
        void Defaults()
        {
            switch (current)
            {
                case 0:
                    Select(cbRenderer, "glide"); Select(cbResolution, "max"); Select(cbScaling, "stretched_ar");
                    Select(cbAA, "8x"); Select(cbFilter, "appdriven"); slBrightness.Value = 100; chkVSync.Checked = true; break;
                case 1:
                    Select(cbProvider, GameConfig.ProviderEax.ToString()); Select(cbOutput, "speakers");
                    chkSubtitles.Checked = true; chkSubsAll.Checked = true; break;
                case 2:
                    slLook.Value = 25; chkMenuCursor.Checked = chkBudget.Checked = false; chkRaw.Checked = chkFreeLook.Checked = chkAlwaysRun.Checked = true;
                    chkInvert.Checked = false; break;
                case 3:
                    if (MessageBox.Show(this, T.Get("keys_preset_confirm", T.Get("keys_preset_modern")), Text, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
                    s.Config.Keys = KeyPresets.Modern(); FillGrid(); break;
                default: return;
            }
            SetStatus(L("Standardwerte geladen", "Defaults loaded"), Theme.Good);
        }
        Panel NewPage(string title, out int y)
        {
            var p = new Plate();
            p.Paint += (o, e) =>
            {
                var g = e.Graphics; var state = g.Save(); g.ScaleTransform(Theme.Zoom, Theme.Zoom);
                string name = title.ToUpperInvariant();
                int half;
                using (var f = new Font("Georgia", 26, GraphicsUnit.Pixel))
                    half = (int)(g.MeasureString(name, f, 500, StringFormat.GenericTypographic).Width / 2 + name.Length * 1.75 + 17);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Fade(g, 0x221f18, 0xb68d50, 20, 36, 275 - half, 1, true);
                Fade(g, 0xb68d50, 0x221f18, 295 + half, 36, 275 - half, 1, true);
                Gem(g, 295 - half, 36, 8); Gem(g, 295 + half, 36, 8);
                Title(g, name, 295, 36, 26, 3.5f, 0xedc382, false);
                int rows = p.Tag == null ? 0 : (int)p.Tag;
                for (int i = 1; i < rows; i++) using (var pen = new Pen(Color.FromArgb(56, 145, 116, 79))) g.DrawLine(pen, 38, 92 + 49 * i - 24, 554, 92 + 49 * i - 24);
                g.Restore(state);
            };
            y = 92; return p;
        }
        void Row(Panel page, ref int y, string name, Control c, string hint = null)
        {
            var label = Theme.Label(name); label.AutoSize = false; label.TextAlign = ContentAlignment.MiddleLeft;
            label.UseMnemonic = false; c.AccessibleName = name;
            Put(page, label, 38, y - 20, 224, 40);
            bool tick = c is CheckBox;
            Put(page, c, 266, y - 17, tick ? 24 : c is RetroSlider ? 221 : 288, tick ? 24 : 34);
            c.Top = Theme.Px(y) - c.Height / 2;
            if (tick) { label.Cursor = Cursors.Hand; label.Click += (o, e) => { var b = (CheckBox)c; if (b.Enabled) b.Checked = !b.Checked; }; }
            if (!string.IsNullOrEmpty(hint)) { hints.SetToolTip(label, hint); hints.SetToolTip(c, hint); }
            y += 49; page.Tag = (y - 92) / 49;
        }
        void CheckRow(Panel page, ref int y, CheckBox c, string hint = null) { Row(page, ref y, c.Text, c, hint); }
        Label Readout(Panel p, int y)
        {
            var l = Theme.Label("", Theme.Field, C(0xe6c793)); l.AutoSize = false; l.TextAlign = ContentAlignment.MiddleRight;
            Put(p, l, 489, y - 18, 65, 36); return l;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { statusTimer.Dispose(); hints.Dispose(); if (art != null) art.Dispose(); }
            base.Dispose(disposing);
        }
    }
}

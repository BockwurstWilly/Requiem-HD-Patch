using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace RequiemHD
{
    class LauncherForm : Form
    {
        readonly string dir;
        readonly PatchSettings s;
        readonly GameCheck check;
        readonly Dictionary<int, string> actionNames;
        Image banner;

        readonly Panel content = new Panel();
        readonly List<RetroButton> navButtons = new List<RetroButton>();
        readonly List<Control> pages = new List<Control>();
        readonly Label status = Theme.Label("", Theme.Small, Theme.TextDim);
        readonly Timer statusTimer = new Timer { Interval = 4000 };

        // graphics
        ComboBox cbRenderer, cbResolution, cbAA, cbScaling, cbFilter;
        CheckBox chkVSync;
        RetroSlider slBrightness;
        Label lblBrightness;
        // audio
        ComboBox cbProvider, cbOutput;
        // mouse
        RetroSlider slLook;
        Label lblLook;
        CheckBox chkRaw, chkMenuCursor, chkFreeLook, chkInvert, chkAlwaysRun;
        CheckBox chkSubtitles, chkSubsAll;
        // controls
        DataGridView grid;

        public LauncherForm(string dir)
        {
            this.dir = dir;
            check = Game.Check(dir);
            s = PatchSettings.Load(dir);
            actionNames = Actions.LoadNames(Path.Combine(dir, Game.GlideExe));
            try
            {
                var bmp = Path.Combine(dir, @"media\DIBs\Splash01\splash01.BMP");
                if (File.Exists(bmp))
                    banner = Image.FromFile(bmp);
            }
            catch (Exception)
            {
                banner = null;
            }

            Text = "Requiem: Avenging Angel - HD Launcher";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(840, 660);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Path.Combine(dir, Game.GlideExe)); } catch (Exception) { }

            BuildLayout();
            LoadValues();
            ShowPage(0);
            UpdateStatus();
            Theme.ScaleToDpi(this);
        }

        // ---- layout ------------------------------------------------------------------------------

        const int BannerH = 124, NavW = 170, BottomH = 56;

        void BuildLayout()
        {
            var banner = new Panel { Bounds = new Rectangle(0, 0, ClientSize.Width, BannerH) };
            banner.Paint += PaintBanner;
            Controls.Add(banner);

            var nav = new Panel { Bounds = new Rectangle(0, BannerH, NavW, ClientSize.Height - BannerH - BottomH), BackColor = Theme.Back };
            Controls.Add(nav);
            string[] names = { T.Get("nav_gfx"), T.Get("nav_audio"), T.Get("nav_mouse"), T.Get("nav_keys"), T.Get("nav_info") };
            for (int i = 0; i < names.Length; i++)
            {
                int page = i;
                var b = Theme.Button(names[i]);
                b.Bounds = new Rectangle(12, 16 + i * 44, NavW - 24, 36);
                b.Click += (o, e) => ShowPage(page);
                nav.Controls.Add(b);
                navButtons.Add(b);
            }

            content.Bounds = new Rectangle(NavW, BannerH, ClientSize.Width - NavW, ClientSize.Height - BannerH - BottomH);
            content.BackColor = Theme.Panel;
            Controls.Add(content);

            pages.Add(BuildGraphicsPage());
            pages.Add(BuildAudioPage());
            pages.Add(BuildMousePage());
            pages.Add(BuildKeysPage());
            pages.Add(BuildInfoPage());
            foreach (var p in pages)
            {
                p.Bounds = content.ClientRectangle;
                p.Visible = false;
                content.Controls.Add(p);
            }

            var bottom = new Panel { Bounds = new Rectangle(0, ClientSize.Height - BottomH, ClientSize.Width, BottomH), BackColor = Theme.Panel };
            bottom.Paint += (o, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, 0, bottom.Width, 0); };
            Controls.Add(bottom);
            status.AutoSize = false;
            status.AutoEllipsis = true;
            status.Bounds = new Rectangle(64, 9, 350, 18);
            bottom.Controls.Add(status);
            statusTimer.Tick += (o, e) => ShowWarning();
            var credits = Theme.CreditsLabel(new Point(64, 30));
            var logo = Theme.Logo(new Rectangle(12, 6, 44, 44), Theme.Panel);
            if (logo != null)
                bottom.Controls.Add(logo);
            bottom.Controls.Add(credits);

            var play = Theme.Button(T.Get("btn_play"), true);
            play.Bounds = new Rectangle(ClientSize.Width - 160, 11, 146, 34);
            play.Click += (o, e) => Play();
            var apply = Theme.Button(T.Get("btn_apply"));
            apply.Bounds = new Rectangle(ClientSize.Width - 290, 11, 120, 34);
            apply.Click += (o, e) => { if (SaveAll()) SetStatus(T.Get("st_saved"), Theme.Good); };
            var close = Theme.Button(T.Get("btn_close"));
            close.Bounds = new Rectangle(ClientSize.Width - 420, 11, 120, 34);
            close.Click += (o, e) => Close();
            bottom.Controls.AddRange(new Control[] { play, apply, close });
            AcceptButton = null;
        }

        void PaintBanner(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var p = (Panel)sender;
            g.Clear(Color.Black);
            if (banner != null)
            {
                // the game's title screen, logo part, scaled to the banner width
                float scale = (float)p.Width / banner.Width;
                // splash01 has the REQUIEM logo at y = 85..185 of 480: show that band
                var src = new RectangleF(0, 80, banner.Width, p.Height / scale);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(banner, new RectangleF(0, 0, p.Width, p.Height), src, GraphicsUnit.Pixel);
            }
            int fadeH = p.Height / 3;
            using (var fade = new LinearGradientBrush(new Rectangle(0, p.Height - fadeH - 1, p.Width, fadeH + 2), Color.FromArgb(0, Theme.Back), Theme.Back, LinearGradientMode.Vertical))
                g.FillRectangle(fade, 0, p.Height - fadeH, p.Width, fadeH);
            using (var f = Theme.Display(dir, 22))
            {
                var text = "HD Launcher";
                var size = g.MeasureString(text, f);
                float x = p.Width - size.Width - 18, y = p.Height - size.Height - 8;
                using (var sh = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                    g.DrawString(text, f, sh, x + 2, y + 2);
                using (var br = new SolidBrush(Theme.AccentLight))
                    g.DrawString(text, f, br, x, y);
            }
            TextRenderer.DrawText(g, "v" + Version.Text, Theme.Small, new Point(p.Width - 60, 8), Theme.TextDim);
        }

        /// <summary>Renders every page of the launcher (client area only, no window frame) to page<n>.png in the folder.</summary>
        public void Snapshot(string folder)
        {
            Directory.CreateDirectory(folder);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ShowInTaskbar = false;
            Show();
            for (int i = 0; i < pages.Count; i++)
            {
                ShowPage(i);
                Application.DoEvents();
                using (var whole = new Bitmap(Width, Height))
                {
                    DrawToBitmap(whole, new Rectangle(0, 0, Width, Height));
                    var origin = PointToScreen(Point.Empty);
                    var client = new Rectangle(origin.X - Left, origin.Y - Top, ClientSize.Width, ClientSize.Height);
                    using (var shot = whole.Clone(client, whole.PixelFormat))
                        shot.Save(Path.Combine(folder, "page" + i + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            Hide();
        }

        void ShowPage(int index)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].Visible = i == index;
                navButtons[i].Primary = i == index;
                navButtons[i].Invalidate();
            }
        }

        Panel NewPage(string title, out int y)
        {
            var page = new Panel { BackColor = Theme.Panel };
            var head = new Label
            {
                Text = title,
                Font = Theme.Display(dir, 16),
                ForeColor = Theme.AccentLight,
                BackColor = Color.Transparent,
                AutoSize = true,
                UseCompatibleTextRendering = true,
                Location = new Point(24, 14),
            };
            page.Controls.Add(head);
            y = 62;
            return page;
        }

        // label left, control right
        void Row(Panel page, ref int y, string label, Control control, string hint = null)
        {
            var l = Theme.Label(label);
            l.Location = new Point(28, y + 4);
            page.Controls.Add(l);
            control.Location = new Point(250, y);
            page.Controls.Add(control);
            y += control.Height + 6;
            if (hint != null)
            {
                var h = Theme.Label(hint, Theme.Small, Theme.TextDim);
                h.Location = new Point(250, y - 2);
                h.MaximumSize = new Size(380, 0);
                page.Controls.Add(h);
                y += h.PreferredHeight + 4;
            }
            y += 4;
        }

        void CheckRow(Panel page, ref int y, CheckBox box, string hint = null)
        {
            box.Location = new Point(28, y);
            page.Controls.Add(box);
            y += 26;
            if (hint != null)
            {
                var h = Theme.Label(hint, Theme.Small, Theme.TextDim);
                h.Location = new Point(48, y - 4);
                h.MaximumSize = new Size(560, 0);
                page.Controls.Add(h);
                y += h.PreferredHeight + 2;
            }
            y += 6;
        }

        static ComboBox Options(int width, params string[] pairs)
        {
            var cb = Theme.Combo(width);
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                cb.Items.Add(new Choice(pairs[i], pairs[i + 1]));
            return cb;
        }

        static void Select(ComboBox cb, string value)
        {
            foreach (Choice c in cb.Items)
            {
                if (string.Equals(c.Value, value, StringComparison.OrdinalIgnoreCase))
                {
                    cb.SelectedItem = c;
                    return;
                }
            }
            // value set by hand (e.g. via dgVoodooCpl): show it rather than silently replacing it
            var custom = new Choice(value, T.Get("opt_custom", value));
            cb.Items.Add(custom);
            cb.SelectedItem = custom;
        }

        static string Value(ComboBox cb) { return ((Choice)cb.SelectedItem).Value; }

        // ---- pages -------------------------------------------------------------------------------

        Control BuildGraphicsPage()
        {
            int y;
            var p = NewPage(T.Get("nav_gfx"), out y);
            cbRenderer = Options(330, "glide", T.Get("gfx_glide"), "d3d", T.Get("gfx_d3d"));
            Row(p, ref y, T.Get("gfx_renderer"), cbRenderer);
            cbResolution = Options(330,
                "max", T.Get("gfx_res_max"), "max_isf", T.Get("gfx_res_isf"),
                "2x", T.Get("gfx_res_x", 2), "3x", T.Get("gfx_res_x", 3), "4x", T.Get("gfx_res_x", 4),
                "unforced", T.Get("gfx_res_orig"));
            Row(p, ref y, T.Get("gfx_res"), cbResolution, T.Get("gfx_res_hint"));
            cbAA = Options(330, "off", T.Get("gfx_aa_off"), "2x", "2x MSAA", "4x", "4x MSAA", "8x", T.Get("gfx_aa_8"));
            Row(p, ref y, T.Get("gfx_aa"), cbAA);
            cbScaling = Options(330, "stretched_ar", T.Get("gfx_sc_ar"), "stretched_ar_crt", T.Get("gfx_sc_crt"), "stretched", T.Get("gfx_sc_full"));
            Row(p, ref y, T.Get("gfx_scaling"), cbScaling);
            cbFilter = Options(330, "appdriven", T.Get("gfx_f_app"), "bilinear", T.Get("gfx_f_bi"), "pointsampled", T.Get("gfx_f_point"));
            Row(p, ref y, T.Get("gfx_filter"), cbFilter);
            slBrightness = new RetroSlider { Minimum = 50, Maximum = 200, Width = 260 };
            lblBrightness = Theme.Label("", Theme.Body);
            slBrightness.ValueChanged += (o, e) => lblBrightness.Text = slBrightness.Value + " %";
            Row(p, ref y, T.Get("gfx_bright"), slBrightness);
            lblBrightness.Location = new Point(slBrightness.Right + 12, slBrightness.Top + 4);
            p.Controls.Add(lblBrightness);
            chkVSync = Theme.Check(T.Get("gfx_vsync"));
            CheckRow(p, ref y, chkVSync, T.Get("gfx_vsync_hint"));
            var adv = Theme.Button(T.Get("gfx_adv"));
            adv.Bounds = new Rectangle(28, y, 260, 30);
            adv.Click += (o, e) => OpenDgVoodooCpl();
            p.Controls.Add(adv);
            return p;
        }

        Control BuildAudioPage()
        {
            int y;
            var p = NewPage(T.Get("nav_audio"), out y);
            cbProvider = Options(330,
                GameConfig.ProviderEax.ToString(), T.Get("au_eax"),
                GameConfig.ProviderDs3dHw.ToString(), T.Get("au_ds3dhw"),
                GameConfig.ProviderDs3dSw.ToString(), T.Get("au_ds3dsw"),
                GameConfig.ProviderNone.ToString(), T.Get("au_none"));
            Row(p, ref y, T.Get("au_3d"), cbProvider, T.Get("au_3d_hint"));
            cbOutput = Options(330, "speakers", T.Get("au_speakers"), "headphones", T.Get("au_headphones"));
            Row(p, ref y, T.Get("au_out"), cbOutput, T.Get("au_out_hint"));
            chkSubtitles = Theme.Check(T.Get("au_subs"));
            CheckRow(p, ref y, chkSubtitles, T.Get("au_subs_hint"));
            chkSubsAll = Theme.Check(T.Get("au_subs_all"));
            CheckRow(p, ref y, chkSubsAll, T.Get("au_subs_all_hint"));
            var info = Theme.Label(T.Get("au_info"), Theme.Small, Theme.TextDim);
            info.MaximumSize = new Size(590, 0);
            info.Location = new Point(28, y + 6);
            p.Controls.Add(info);
            return p;
        }

        Control BuildMousePage()
        {
            int y;
            var p = NewPage(T.Get("nav_mouse"), out y);
            slLook = new RetroSlider { Minimum = 5, Maximum = 100, Width = 260 };
            lblLook = Theme.Label("", Theme.Body);
            slLook.ValueChanged += (o, e) => lblLook.Text = (slLook.Value / 100.0).ToString("0.00");
            Row(p, ref y, T.Get("mo_look"), slLook, T.Get("mo_look_hint"));
            lblLook.Location = new Point(slLook.Right + 12, slLook.Top + 4);
            p.Controls.Add(lblLook);
            chkRaw = Theme.Check(T.Get("mo_raw"));
            CheckRow(p, ref y, chkRaw, T.Get("mo_raw_hint"));
            chkMenuCursor = Theme.Check(T.Get("mo_menu"));
            CheckRow(p, ref y, chkMenuCursor, T.Get("mo_menu_hint"));
            chkFreeLook = Theme.Check(T.Get("mo_free"));
            CheckRow(p, ref y, chkFreeLook);
            chkInvert = Theme.Check(T.Get("mo_invert"));
            CheckRow(p, ref y, chkInvert);
            chkAlwaysRun = Theme.Check(T.Get("mo_run"));
            CheckRow(p, ref y, chkAlwaysRun);
            return p;
        }

        Control BuildKeysPage()
        {
            int y;
            var p = NewPage(T.Get("nav_keys"), out y);
            var hint = Theme.Label(T.Get("keys_hint"), Theme.Small, Theme.TextDim);
            hint.Location = new Point(28, 50);
            hint.MaximumSize = new Size(600, 0);
            p.Controls.Add(hint);

            grid = new DataGridView
            {
                Bounds = new Rectangle(24, 74, 620, 334),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                BackgroundColor = Theme.Panel,
                BorderStyle = BorderStyle.FixedSingle,
                GridColor = Theme.Border,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = TextRenderer.MeasureText("Ag", Theme.Bold).Height + 10,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            };
            grid.DefaultCellStyle.BackColor = Theme.Panel;
            grid.DefaultCellStyle.ForeColor = Theme.Text;
            grid.DefaultCellStyle.SelectionBackColor = Theme.Accent;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.PanelLight;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Back;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.AccentLight;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            grid.RowTemplate.Height = TextRenderer.MeasureText("Ag", Theme.Body).Height + 8;
            grid.Columns.Add("action", T.Get("keys_col_action"));
            grid.Columns.Add("keys", T.Get("keys_col_keys"));
            grid.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns[0].FillWeight = 40;
            grid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns[1].FillWeight = 60;
            grid.CellDoubleClick += (o, e) => { if (e.RowIndex >= 0) EditBinding(e.RowIndex); };
            grid.KeyDown += (o, e) =>
            {
                if (e.KeyCode == Keys.Enter && grid.CurrentRow != null) { EditBinding(grid.CurrentRow.Index); e.Handled = true; }
                if (e.KeyCode == Keys.Delete && grid.CurrentRow != null) { ClearBinding(grid.CurrentRow.Index); e.Handled = true; }
            };
            p.Controls.Add(grid);

            int by = grid.Bottom + 10;
            var edit = Theme.Button(T.Get("keys_edit"));
            edit.Bounds = new Rectangle(24, by, 130, 30);
            edit.Click += (o, e) => { if (grid.CurrentRow != null) EditBinding(grid.CurrentRow.Index); };
            var clear = Theme.Button(T.Get("keys_clear"));
            clear.Bounds = new Rectangle(162, by, 110, 30);
            clear.Click += (o, e) => { if (grid.CurrentRow != null) ClearBinding(grid.CurrentRow.Index); };
            var preset = Options(190, "modern", T.Get("keys_preset_modern"), "original", T.Get("keys_preset_orig"));
            preset.SelectedIndex = 0;
            preset.Location = new Point(330, by + 3);
            var applyPreset = Theme.Button(T.Get("keys_preset_apply"));
            applyPreset.Bounds = new Rectangle(528, by, 96, 30);
            applyPreset.Click += (o, e) =>
            {
                var which = Value(preset);
                if (MessageBox.Show(this, T.Get("keys_preset_confirm", preset.Text), Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                    return;
                s.Config.Keys = which == "modern" ? KeyPresets.Modern() : GameConfig.DefaultKeyMap();
                FillGrid();
                SetStatus(T.Get("st_preset", preset.Text), Theme.Good);
            };
            p.Controls.AddRange(new Control[] { edit, clear, preset, applyPreset });
            return p;
        }

        Control BuildInfoPage()
        {
            int y;
            var p = NewPage(T.Get("nav_info"), out y);
            var lines = new List<string>();
            lines.Add(T.Get("info_game", dir));
            lines.Add(string.Join(", ", check.Versions));
            if (!check.Ok)
                lines.Add(T.Get("info_problems") + " " + string.Join(" | ", check.Problems));
            else if (check.FullyTested)
                lines.Add(T.Get("info_tested"));
            else
                lines.Add(T.Get("info_untested"));
            lines.Add("");
            lines.Add(T.Get("info_components"));
            var text = Theme.Label(string.Join("\n", lines));
            text.MaximumSize = new Size(600, 0);
            text.Location = new Point(28, y);
            p.Controls.Add(text);
            y = text.Bottom + 16;
            var open = Theme.Button(T.Get("info_open"));
            open.Bounds = new Rectangle(28, Math.Max(y, 300), 200, 30);
            open.Click += (o, e) => Process.Start("explorer.exe", "\"" + dir + "\"");
            var readme = Theme.Button(T.Get("info_readme"));
            readme.Bounds = new Rectangle(236, open.Top, 200, 30);
            readme.Click += (o, e) =>
            {
                var r = Path.Combine(dir, @"_HDPatch\README.txt");
                if (File.Exists(r)) Process.Start("notepad.exe", "\"" + r + "\"");
            };
            var uninstall = Theme.Button(T.Get("info_uninstall"));
            uninstall.Bounds = new Rectangle(444, open.Top, 180, 30);
            uninstall.Click += (o, e) =>
            {
                // the setup copy kept in _HDPatch restores the original files byte for byte
                var setup = Path.Combine(dir, @"_HDPatch\RequiemHD_Setup.exe");
                if (!File.Exists(setup))
                    return;
                Process.Start(new ProcessStartInfo(setup, "/uninstall") { WorkingDirectory = dir });
                Close();
            };
            p.Controls.AddRange(new Control[] { open, readme, uninstall });
            return p;
        }

        // ---- values --------------------------------------------------------------------------------

        void LoadValues()
        {
            Select(cbRenderer, s.Renderer);
            Select(cbResolution, s.Resolution);
            Select(cbAA, s.Antialiasing);
            Select(cbScaling, s.Scaling);
            Select(cbFilter, s.Filtering);
            slBrightness.Value = s.Brightness;
            lblBrightness.Text = slBrightness.Value + " %";
            chkVSync.Checked = s.VSync;

            Select(cbProvider, s.Config.Provider.ToString());
            Select(cbOutput, s.Headphones ? "headphones" : "speakers");
            chkSubtitles.Checked = s.Config.GetFlag(GameConfig.FlagTextOnScreen);
            chkSubsAll.Checked = s.SubtitlesAllSpeech;

            slLook.Value = (int)Math.Round(s.LookScale * 100);
            lblLook.Text = (slLook.Value / 100.0).ToString("0.00");
            chkRaw.Checked = s.RawInput;
            chkMenuCursor.Checked = s.MenuCursorDesktopSpeed;
            chkFreeLook.Checked = s.Config.GetFlag(GameConfig.FlagFreeLook);
            chkInvert.Checked = s.Config.GetFlag(GameConfig.FlagInvertMouse);
            chkAlwaysRun.Checked = s.Config.GetFlag(GameConfig.FlagAlwaysRun);

            FillGrid();
        }

        void TakeValues()
        {
            s.Renderer = Value(cbRenderer);
            s.Resolution = Value(cbResolution);
            s.Antialiasing = Value(cbAA);
            s.Scaling = Value(cbScaling);
            s.Filtering = Value(cbFilter);
            s.Brightness = slBrightness.Value;
            s.VSync = chkVSync.Checked;

            s.Config.Provider = byte.Parse(Value(cbProvider));
            s.Headphones = Value(cbOutput) == "headphones";
            s.Config.SetFlag(GameConfig.FlagTextOnScreen, chkSubtitles.Checked);
            s.SubtitlesAllSpeech = chkSubsAll.Checked;

            s.LookScale = slLook.Value / 100.0;
            s.RawInput = chkRaw.Checked;
            s.MenuCursorDesktopSpeed = chkMenuCursor.Checked;
            s.Config.SetFlag(GameConfig.FlagFreeLook, chkFreeLook.Checked);
            s.Config.SetFlag(GameConfig.FlagInvertMouse, chkInvert.Checked);
            s.Config.SetFlag(GameConfig.FlagAlwaysRun, chkAlwaysRun.Checked);
        }

        void FillGrid()
        {
            int keep = grid.CurrentRow != null ? grid.CurrentRow.Index : 0;
            grid.Rows.Clear();
            for (int r = 0; r < Actions.Table.GetLength(0); r++)
            {
                byte action = (byte)Actions.Table[r, 0];
                var keys = s.Config.InputsFor(action).Select(InputNames.Name).ToArray();
                grid.Rows.Add(actionNames[action], keys.Length > 0 ? string.Join(",  ", keys) : "—");
                grid.Rows[r].Tag = action;
            }
            if (grid.Rows.Count > 0)
            {
                keep = Math.Min(keep, grid.Rows.Count - 1);
                grid.CurrentCell = grid.Rows[keep].Cells[0];
            }
        }

        void EditBinding(int row)
        {
            byte action = (byte)grid.Rows[row].Tag;
            using (var dlg = new KeyBindDialog(s.Config, action, actionNames))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    FillGrid();
                    SetStatus(T.Get("st_bound", actionNames[action]), Theme.Good);
                }
            }
        }

        void ClearBinding(int row)
        {
            byte action = (byte)grid.Rows[row].Tag;
            foreach (var input in s.Config.InputsFor(action).ToList())
                s.Config.Keys[input] = GameConfig.Unbound;
            FillGrid();
        }

        // ---- actions -------------------------------------------------------------------------------

        bool SaveAll()
        {
            if (Game.IsRunning())
            {
                MessageBox.Show(this, T.Get("err_running"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            try
            {
                TakeValues();
                s.Save();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, T.Get("err_save", ex.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        void Play()
        {
            if (!SaveAll())
                return;
            try
            {
                // The game needs the foreground at startup. Let it take it, and only close once its
                // window is in front - closing earlier hands the focus to whatever window was before.
                NativeMethods.AllowSetForegroundWindow(-1);
                var game = Process.Start(new ProcessStartInfo(s.ExePath) { WorkingDirectory = dir, UseShellExecute = true });
                Hide();
                var until = DateTime.Now.AddSeconds(15);
                while (game != null && !game.HasExited && DateTime.Now < until)
                {
                    game.Refresh();
                    if (game.MainWindowHandle != IntPtr.Zero)
                    {
                        NativeMethods.SetForegroundWindow(game.MainWindowHandle);
                        break;
                    }
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(100);
                }
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, T.Get("err_start", ex.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OpenDgVoodooCpl()
        {
            // save first so the control panel shows the launcher's values; reload afterwards
            if (!SaveAll())
                return;
            var cpl = Path.Combine(dir, "dgVoodooCpl.exe");
            if (!File.Exists(cpl))
                return;
            using (var p = Process.Start(new ProcessStartInfo(cpl) { WorkingDirectory = dir }))
                p.WaitForExit();
            var fresh = PatchSettings.Load(dir);
            s.Resolution = fresh.Resolution; s.Antialiasing = fresh.Antialiasing; s.Scaling = fresh.Scaling;
            s.Filtering = fresh.Filtering; s.VSync = fresh.VSync; s.Brightness = fresh.Brightness;
            LoadValues();
        }

        // a warning about the installation stays; everything else is a short confirmation
        string warning = "";

        void UpdateStatus()
        {
            if (!check.Ok)
                warning = T.Get("st_problem");
            else if (!File.Exists(Path.Combine(dir, "dinput.dll")) || !File.Exists(Path.Combine(dir, "DDraw.dll")))
                warning = T.Get("st_notinstalled");
            else
                warning = "";
            ShowWarning();
        }

        void ShowWarning()
        {
            statusTimer.Stop();
            status.Text = warning;
            status.ForeColor = Theme.Warn;
        }

        void SetStatus(string text, Color color)
        {
            status.Text = text;
            status.ForeColor = color;
            statusTimer.Stop();
            statusTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (banner != null)
                banner.Dispose();
            base.OnFormClosed(e);
        }
    }

    class Choice
    {
        public readonly string Value, Label;
        public Choice(string value, string label) { Value = value; Label = label; }
        public override string ToString() { return Label; }
    }
}

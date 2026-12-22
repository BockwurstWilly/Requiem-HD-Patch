using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace RequiemHD
{
    partial class LauncherForm : Form
    {
        readonly string dir;
        readonly PatchSettings s;
        readonly GameCheck check;
        readonly Dictionary<int, string> actionNames;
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
        CheckBox chkBudget, chkRaw, chkMenuCursor, chkFreeLook, chkInvert, chkAlwaysRun;
        CheckBox chkSubtitles, chkSubsAll;
        // controls
        KeyGrid grid;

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

        static ComboBox Options(int width, params string[] pairs)
        {
            var cb = new GoldCombo { Width = Theme.Px(width) };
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
            var p = NewPage(L("Bild & Grafik", "Display"), out y);
            cbRenderer = Options(330, "glide", T.Get("gfx_glide"), "d3d", T.Get("gfx_d3d"));
            Row(p, ref y, T.Get("gfx_renderer"), cbRenderer);
            cbResolution = Options(330,
                "max", T.Get("gfx_res_max"), "max_isf", T.Get("gfx_res_isf"),
                "2x", T.Get("gfx_res_x", 2), "3x", T.Get("gfx_res_x", 3), "4x", T.Get("gfx_res_x", 4),
                "unforced", T.Get("gfx_res_orig"));
            Row(p, ref y, T.Get("gfx_res"), cbResolution, T.Get("gfx_res_hint"));
            cbScaling = Options(330, "stretched_ar", T.Get("gfx_sc_ar"), "stretched_ar_crt", T.Get("gfx_sc_crt"), "stretched", T.Get("gfx_sc_full"));
            Row(p, ref y, T.Get("gfx_scaling"), cbScaling);
            cbAA = Options(330, "off", T.Get("gfx_aa_off"), "2x", "2× MSAA", "4x", "4× MSAA", "8x", "8× MSAA");
            Row(p, ref y, T.Get("gfx_aa"), cbAA);
            cbFilter = Options(330, "appdriven", T.Get("gfx_f_app"), "bilinear", T.Get("gfx_f_bi"), "pointsampled", T.Get("gfx_f_point"));
            Row(p, ref y, T.Get("gfx_filter"), cbFilter);
            slBrightness = new RetroSlider { Minimum = 50, Maximum = 200, Width = 260 };
            lblBrightness = Readout(p, y);
            slBrightness.ValueChanged += (o, e) => lblBrightness.Text = slBrightness.Value + " %";
            Row(p, ref y, T.Get("gfx_bright"), slBrightness);
            chkVSync = Theme.Check(T.Get("gfx_vsync"));
            CheckRow(p, ref y, chkVSync, T.Get("gfx_vsync_hint"));
            return p;
        }

        Control BuildAudioPage()
        {
            int y;
            var p = NewPage(L("Klang", "Sound"), out y);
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
            hints.SetToolTip(cbProvider, T.Get("au_3d_hint") + " " + T.Get("au_info"));
            return p;
        }

        Control BuildMousePage()
        {
            int y;
            var p = NewPage(T.Get("nav_mouse"), out y);
            slLook = new RetroSlider { Minimum = 5, Maximum = 100, Width = 260 };
            lblLook = Readout(p, y);
            slLook.ValueChanged += (o, e) => lblLook.Text = (slLook.Value / 100.0).ToString("0.00");
            Row(p, ref y, T.Get("mo_look"), slLook, T.Get("mo_look_hint"));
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
            chkBudget = Theme.Check("Engine-Fix (Glide)");
            chkBudget.Enabled = Game.SupportsBudget(dir);
            var note = Theme.Label("", Theme.Small, Theme.TextDim);
            note.AutoSize = false;
            note.TextAlign = ContentAlignment.MiddleRight;
            Put(p, note, 298, y - 18, 256, 36);
            cbRenderer.SelectedIndexChanged += (sender, args) =>
            {
                note.Text = !chkBudget.Enabled ? L("German Patch 1.1 nötig", "Requires German patch 1.1")
                    : cbRenderer.SelectedItem != null && Value(cbRenderer) == "d3d"
                    ? L("Inaktiv unter Direct3D", "Inactive in Direct3D") : "";
            };
            CheckRow(p, ref y, chkBudget, chkBudget.Enabled
                ? L("Begrenzt die Verarbeitung von Mausnachrichten auf 2 ms. Nur für Glide.", "Limits mouse message processing to 2 ms. Glide only.")
                : L("Benötigt den deutschen Patch 1.1 und Glide.", "Requires German patch 1.1 and Glide."));
            return p;
        }

        Control BuildKeysPage()
        {
            int y;
            var p = NewPage(L("Tastenbelegung", "Key bindings"), out y);
            grid = new KeyGrid
            {
                Bounds = new Rectangle(Theme.Px(24), Theme.Px(67), Theme.Px(527), Theme.Px(290)),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                BackgroundColor = Theme.Panel,
                BorderStyle = BorderStyle.None,
                GridColor = Theme.Border,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = Theme.Px(290) - 9 * Theme.Px(29),
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            };
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.DefaultCellStyle.Padding = new Padding(Theme.Px(7), 0, 0, 0);
            grid.ColumnHeadersDefaultCellStyle.Padding = grid.DefaultCellStyle.Padding;
            grid.DefaultCellStyle.BackColor = Theme.Panel;
            grid.DefaultCellStyle.ForeColor = Theme.Text;
            grid.DefaultCellStyle.SelectionBackColor = Theme.Accent;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.PanelLight;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Back;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.AccentLight;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            grid.RowTemplate.Height = Theme.Px(29);
            grid.Columns.Add("action", T.Get("keys_col_action"));
            grid.Columns.Add("keys", T.Get("keys_col_keys"));
            foreach (DataGridViewColumn col in grid.Columns) col.SortMode = DataGridViewColumnSortMode.NotSortable;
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
            Put(p, new KeyRail(grid), 553, 67, 15, 290);

            hints.SetToolTip(grid, T.Get("keys_hint"));
            const int by = 372;
            AddButton(p, T.Get("keys_edit"), BrassButton.Kind.Normal, 24, by, 102, 36,
                () => { if (grid.CurrentRow != null) EditBinding(grid.CurrentRow.Index); });
            AddButton(p, T.Get("keys_clear"), BrassButton.Kind.Normal, 132, by, 92, 36,
                () => { if (grid.CurrentRow != null) ClearBinding(grid.CurrentRow.Index); });
            var preset = Options(215, "modern", T.Get("keys_preset_modern"), "original", T.Get("keys_preset_orig"));
            Put(p, preset, 239, by, 224, 36);
            preset.SelectedIndex = 0;
            AddButton(p, T.Get("keys_preset_apply"), BrassButton.Kind.Normal, 470, by, 98, 36, () =>
            {
                var which = Value(preset);
                if (MessageBox.Show(this, T.Get("keys_preset_confirm", preset.Text), Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                    return;
                s.Config.Keys = which == "modern" ? KeyPresets.Modern() : GameConfig.DefaultKeyMap();
                FillGrid();
                SetStatus(T.Get("st_preset", preset.Text), Theme.Good);
            });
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
            var scroll = new Plate { AutoScroll = true };
            Put(p, scroll, 29, 69, 536, 205);
            var text = Theme.Label(string.Join("\n", lines), Theme.Field);
            text.UseMnemonic = false; text.MaximumSize = new Size(Theme.Px(505), 0);
            scroll.Controls.Add(text);
            var logo = Theme.Logo(new Rectangle(Theme.Px(28), Theme.Px(284), Theme.Px(61), Theme.Px(61)), Theme.Panel);
            if (logo != null) p.Controls.Add(logo);
            p.Controls.Add(Theme.CreditsLabel(new Point(Theme.Px(105), Theme.Px(304))));
            AddButton(p, T.Get("info_open"), BrassButton.Kind.Normal, 24, 362, 173, 39,
                () => Process.Start("explorer.exe", "\"" + dir + "\""));
            AddButton(p, T.Get("info_readme"), BrassButton.Kind.Normal, 202, 362, 159, 39, () =>
            {
                var r = Path.Combine(dir, @"_HDPatch\README.txt");
                if (!File.Exists(r)) throw new FileNotFoundException(T.Get("chk_missing", "README.txt"));
                Process.Start("notepad.exe", "\"" + r + "\"");
            });
            AddButton(p, T.Get("info_uninstall"), BrassButton.Kind.Normal, 366, 362, 201, 39, () =>
            {
                // the setup copy kept in _HDPatch restores the original files byte for byte
                var setup = Path.Combine(dir, @"_HDPatch\RequiemHD_Setup.exe");
                if (!File.Exists(setup)) throw new FileNotFoundException(T.Get("chk_missing", "RequiemHD_Setup.exe"));
                Process.Start(new ProcessStartInfo(setup, "/uninstall") { WorkingDirectory = dir });
                Close();
            });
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
            chkBudget.Checked = chkBudget.Enabled && s.MouseBudget;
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
            s.MouseBudget = chkBudget.Checked && chkBudget.Enabled;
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
                Diagnosis.Failure(dir, "save", ex);
                return false;
            }
        }

        void Play(){ PlayMode(0); }
        void PlayMode(int mode)
        {
            if (starting || !SaveAll())
                return;
            try
            {
                // The game needs the foreground at startup. Let it take it, and only close once its
                // window is in front - closing earlier hands the focus to whatever window was before.
                var exe = s.ExePath;
                var started = DateTime.UtcNow;
                starting=true;
                Diagnosis.Session=new Probe(mode);
                var game = Diagnosis.Session.Start(exe,dir);
                if (game == null) throw new InvalidOperationException();
                Diagnosis.Track(game, dir, Path.GetFileName(exe), started);
                NativeMethods.AllowSetForegroundWindow(game.Id);
                // Keep the launcher in front until the game has a window.
                // Hiding it immediately gives focus to the previous application.
                foreach (Control control in Controls) control.Enabled = false;
                var until = DateTime.Now.AddSeconds(15);
                while (game != null && !game.HasExited && DateTime.Now < until)
                {
                    game.Refresh();
                    if (game.MainWindowHandle != IntPtr.Zero)
                    {
                        if (Form.ActiveForm == this) NativeMethods.SetForegroundWindow(game.MainWindowHandle);
                        break;
                    }
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(100);
                }
                Close();
            }
            catch (Exception ex)
            {
                starting=false;
                if(Diagnosis.Session!=null){Diagnosis.Session.Dispose();Diagnosis.Session=null;}
                foreach (Control control in Controls) control.Enabled = true;
                if (!Visible) Show();
                Diagnosis.Failure(dir, "start", ex);
            }
        }

        void OpenDgVoodooCpl()
        {
            // save first so the control panel shows the launcher's values; reload afterwards
            if (!SaveAll())
                return;
            var cpl = Path.Combine(dir, "dgVoodooCpl.exe");
            if (!File.Exists(cpl)) throw new FileNotFoundException(T.Get("chk_missing", "dgVoodooCpl.exe"));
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
            FooterStatus(warning);
            status.ForeColor = Theme.Warn;
        }

        void FooterStatus(string text)
        {
            bool split = current == 0 && text.Length != 0;
            status.Visible = text.Length > 0;
            status.Top = Theme.Px(split ? 555 : 565);
            status.Height = Theme.Px(split ? 38 : 56);
            advanced.Top = Theme.Px(split ? 594 : 579);
            advanced.Visible = current == 0;
        }

        void SetStatus(string text, Color color)
        {
            FooterStatus(text); status.Text = text;
            status.ForeColor = color;
            statusTimer.Stop();
            statusTimer.Start();
        }

    }

    class Choice
    {
        public readonly string Value, Label;
        public Choice(string value, string label) { Value = value; Label = label; }
        public override string ToString() { return Label; }
    }
}

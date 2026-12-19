// Restored 2026-12-19 by decompiling RequiemHD_Setup.exe 2.2 (the original source of this file was lost).
// The 2.2 build was IL-identical to the release; original comments are missing. Changed by hand since 2.3.
using System;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace RequiemHD
{
    internal class SetupForm : Form
    {
        private readonly TextBox path = new TextBox();

        private readonly Label checkText = Theme.Label("");

        private readonly CheckBox chkEax = Theme.Check(T.Get("su_eax"));

        private readonly CheckBox chkKeys = Theme.Check(T.Get("su_keys"));

        private readonly CheckBox chkGerman = Theme.Check(T.Get("su_german"));

        private readonly Label lblGerman = Theme.Label("", Theme.Small, Theme.TextDim);

        private readonly RetroButton btnGerman = Theme.Button(T.Get("su_german_browse"));

        private GermanPatch german = GermanPatch.Find();

        private readonly CheckBox chkDesktop = Theme.Check(T.Get("su_desktop"));

        private readonly CheckBox chkStart = Theme.Check(T.Get("su_startmenu"));

        private readonly ComboBox cbAudio = Theme.Combo(330);

        private readonly TextBox logBox = new TextBox();

        private readonly RetroButton btnInstall = Theme.Button(T.Get("su_install"), primary: true);

        private readonly RetroButton btnUninstall = Theme.Button(T.Get("su_uninstall"));

        private readonly RetroButton btnClose = Theme.Button(T.Get("btn_close"));

        private readonly RetroButton btnLaunch = Theme.Button(T.Get("su_launch"), primary: true);

        private Image banner;

        private string Dir => path.Text.Trim().Trim('"');

        public SetupForm(string initialDir)
        {
            Text = T.Get("su_title");
            try
            {
                base.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception)
            {
            }
            base.FormBorderStyle = FormBorderStyle.FixedSingle;
            base.MaximizeBox = false;
            base.StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            base.AutoScaleMode = AutoScaleMode.None;
            base.ClientSize = new Size(700, 610);
            DoubleBuffered = true;
            Panel panel = new Panel
            {
                Bounds = new Rectangle(0, 0, base.ClientSize.Width, 120)
            };
            panel.Paint += PaintHead;
            base.Controls.Add(panel);
            int num = 134;
            Label label = Theme.Label(T.Get("su_folder"));
            label.Location = new Point(20, num);
            base.Controls.Add(label);
            path.Bounds = new Rectangle(20, num + 22, 540, 24);
            path.BackColor = Theme.PanelLight;
            path.ForeColor = Theme.Text;
            path.BorderStyle = BorderStyle.FixedSingle;
            path.Text = initialDir ?? "";
            path.TextChanged += delegate
            {
                Revalidate();
            };
            base.Controls.Add(path);
            RetroButton retroButton = Theme.Button(T.Get("su_browse"));
            retroButton.Bounds = new Rectangle(568, num + 20, 112, 28);
            retroButton.Click += delegate
            {
                Browse();
            };
            base.Controls.Add(retroButton);
            checkText.Location = new Point(20, num + 56);
            checkText.MaximumSize = new Size(660, 0);
            base.Controls.Add(checkText);
            num += 120;
            chkEax.Checked = true;
            chkEax.Location = new Point(20, num);
            chkDesktop.Checked = true;
            chkDesktop.Location = new Point(20, num + 26);
            chkStart.Checked = true;
            chkStart.Location = new Point(20, num + 52);
            chkKeys.Location = new Point(20, num + 78);
            Label label2 = Theme.Label(T.Get("au_out"));
            label2.Location = new Point(340, num + 2);
            cbAudio.Items.Add(T.Get("au_speakers"));
            cbAudio.Items.Add(T.Get("au_headphones"));
            cbAudio.SelectedIndex = 0;
            cbAudio.Location = new Point(340, num + 24);
            base.Controls.AddRange(new Control[6] { chkEax, chkDesktop, chkStart, chkKeys, label2, cbAudio });
            chkGerman.Location = new Point(20, num + 112);
            lblGerman.Location = new Point(44, num + 138);
            lblGerman.MaximumSize = new Size(500, 0);
            btnGerman.Bounds = new Rectangle(560, num + 108, 120, 28);
            btnGerman.Click += delegate
            {
                BrowseGerman();
            };
            base.Controls.AddRange(new Control[3] { chkGerman, lblGerman, btnGerman });
            num += 166;
            logBox.Bounds = new Rectangle(20, num, 660, 90);
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = Theme.Panel;
            logBox.ForeColor = Theme.TextDim;
            logBox.BorderStyle = BorderStyle.FixedSingle;
            logBox.Font = Theme.Small;
            base.Controls.Add(logBox);
            int num2 = base.ClientSize.Height - 50;
            btnClose.Bounds = new Rectangle(base.ClientSize.Width - 140, num2, 120, 34);
            btnClose.Click += delegate
            {
                Close();
            };
            btnInstall.Bounds = new Rectangle(base.ClientSize.Width - 300, num2, 150, 34);
            btnInstall.Click += delegate
            {
                RunInstall();
            };
            btnUninstall.Bounds = new Rectangle(560, 324, 120, 28);
            Control control = Theme.Logo(new Rectangle(18, num2 - 5, 44, 44), Theme.Back);
            if (control != null)
            {
                base.Controls.Add(control);
            }
            base.Controls.Add(Theme.CreditsLabel(new Point(70, num2 + 10)));
            btnUninstall.Click += delegate
            {
                RunUninstall();
            };
            btnLaunch.Bounds = btnInstall.Bounds;
            btnLaunch.Visible = false;
            btnLaunch.Click += delegate
            {
                Process.Start(new ProcessStartInfo(Path.Combine(path.Text, "RequiemLauncher.exe"))
                {
                    WorkingDirectory = path.Text
                });
                Close();
            };
            base.Controls.AddRange(new Control[4] { btnClose, btnInstall, btnUninstall, btnLaunch });
            Revalidate();
            Theme.ScaleToDpi(this);
        }

        private void PaintHead(object sender, PaintEventArgs e)
        {
            Panel panel = (Panel)sender;
            Graphics graphics = e.Graphics;
            graphics.Clear(Color.Black);
            if (banner != null)
            {
                float num = (float)panel.Width / (float)banner.Width;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(banner, new RectangleF(0f, 0f, panel.Width, panel.Height), new RectangleF(0f, 76f, banner.Width, (float)panel.Height / num), GraphicsUnit.Pixel);
            }
            using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(0, panel.Height - 41, panel.Width, 42), Color.FromArgb(0, Theme.Back), Theme.Back, LinearGradientMode.Vertical))
            {
                graphics.FillRectangle(brush, 0, panel.Height - 40, panel.Width, 40);
            }
            using (Font font = Theme.Display(Dir, 20f))
            {
                using (SolidBrush brush2 = new SolidBrush(Theme.AccentLight))
                {
                    string s = "HD Patch " + Version.Text;
                    SizeF sizeF = graphics.MeasureString(s, font);
                    graphics.DrawString(s, font, brush2, (float)panel.Width - sizeF.Width - 16f, (float)panel.Height - sizeF.Height - 6f);
                }
            }
        }

        private void Browse()
        {
            using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
            {
                Description = T.Get("su_browse_desc"),
                SelectedPath = Dir
            })
            {
                if (folderBrowserDialog.ShowDialog(this) == DialogResult.OK)
                {
                    path.Text = folderBrowserDialog.SelectedPath;
                }
            }
        }

        private void Revalidate()
        {
            GameCheck gameCheck = Game.Check(Dir);
            if (banner == null && gameCheck.Ok)
            {
                try
                {
                    banner = Image.FromFile(Path.Combine(Dir, "media\\DIBs\\Splash01\\splash01.BMP"));
                }
                catch (Exception)
                {
                }
                Invalidate(invalidateChildren: true);
            }
            if (!gameCheck.Ok)
            {
                checkText.ForeColor = Theme.Warn;
                checkText.Text = T.Get("su_bad") + "\n• " + string.Join("\n• ", gameCheck.Problems);
            }
            else
            {
                checkText.ForeColor = (gameCheck.FullyTested ? Theme.Good : Theme.Warn);
                checkText.Text = (gameCheck.FullyTested ? T.Get("su_ok_tested") : T.Get("su_ok_untested")) + "\n" + string.Join(", ", gameCheck.Versions) + (gameCheck.HasGogMusic ? "" : ("\n" + T.Get("su_nomusic")));
            }
            bool flag = Installer.IsInstalled(Dir);
            chkKeys.Checked = !flag;
            UpdateGerman();
            btnInstall.Enabled = gameCheck.Ok;
            btnInstall.Text = (flag ? T.Get("su_update") : T.Get("su_install"));
            btnUninstall.Visible = flag;
        }

        private void UpdateGerman()
        {
            bool flag = GermanPatch.IsInstalled(Dir);
            bool flag2 = !flag && german != null && german.Known;
            chkGerman.Enabled = flag2;
            // preselected on a German Windows only; everyone else can still tick it
            chkGerman.Checked = flag2 && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
            // the embedded installer needs no file picker
            btnGerman.Visible = german == null || !german.Embedded;
            chkGerman.Text = (flag2 ? (T.Get("su_german") + "  –  made by ganimed") : T.Get("su_german"));
            if (flag)
            {
                lblGerman.Text = T.Get("su_german_done");
            }
            else if (german == null)
            {
                lblGerman.Text = T.Get("su_german_none");
            }
            else if (!german.Known)
            {
                lblGerman.Text = T.Get("su_german_unknown", german.DisplayName);
            }
            else
            {
                lblGerman.Text = german.Embedded ? german.DisplayName : T.Get("su_german_found", german.DisplayName);
            }
            lblGerman.ForeColor = ((flag2 || flag) ? Theme.Good : Theme.TextDim);
        }

        private void BrowseGerman()
        {
            using (OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = T.Get("su_german_filter") + "|*.zip;*.exe",
                Title = T.Get("su_german")
            })
            {
                if (openFileDialog.ShowDialog(this) == DialogResult.OK)
                {
                    german = GermanPatch.Inspect(openFileDialog.FileName);
                    UpdateGerman();
                }
            }
        }

        private void Log(string line)
        {
            logBox.AppendText(line + Environment.NewLine);
        }

        private void RunInstall()
        {
            if (EnsureWritable("/install"))
            {
                InstallOptions o = new InstallOptions
                {
                    Eax = chkEax.Checked,
                    ModernKeys = chkKeys.Checked,
                    Headphones = (cbAudio.SelectedIndex == 1),
                    DesktopShortcut = chkDesktop.Checked,
                    StartMenuShortcut = chkStart.Checked,
                    GermanPatch = (chkGerman.Checked ? german : null)
                };
                if (Run(delegate
                {
                    new Installer(Log).Install(Dir, o);
                }))
                {
                    btnInstall.Visible = false;
                    btnUninstall.Visible = false;
                    btnLaunch.Visible = true;
                    MessageBox.Show(this, T.Get("su_success"), Text, MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
                }
            }
        }

        private void RunUninstall()
        {
            if (MessageBox.Show(this, T.Get("su_uninstall_confirm"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes && EnsureWritable("/uninstall") && Run(delegate
            {
                new Installer(Log).Uninstall(Dir);
            }))
            {
                MessageBox.Show(this, T.Get("su_removed"), Text, MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
                Revalidate();
            }
        }

        private bool Run(Action work)
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                work();
                return true;
            }
            catch (Exception ex)
            {
                Log("!! " + ex.Message);
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Hand);
                return false;
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private bool EnsureWritable(string verb)
        {
            if (Installer.CanWrite(Dir))
            {
                return true;
            }
            if (Installer.IsElevated())
            {
                MessageBox.Show(this, T.Get("err_nowrite", Dir), Text, MessageBoxButtons.OK, MessageBoxIcon.Hand);
                return false;
            }
            string arguments = verb + " /dir=\"" + Dir + "\"" + ((verb == "/install") ? (Program.OptionArgs(chkEax.Checked, chkKeys.Checked, cbAudio.SelectedIndex == 1, chkDesktop.Checked, chkStart.Checked) + ((chkGerman.Checked && german != null) ? (german.Embedded ? " /german" : (" /german=\"" + german.FilePath + "\"")) : "")) : "");
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, arguments)
                {
                    Verb = "runas",
                    UseShellExecute = true
                });
                Close();
            }
            catch (Exception)
            {
            }
            return false;
        }
    }
}

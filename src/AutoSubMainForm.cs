using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AutoSub
{
    public class AutoSubMainForm : Form
    {
        private readonly Color BgDark = Color.FromArgb(14, 20, 27);
        private readonly Color PanelDark = Color.FromArgb(22, 31, 44);
        private readonly Color CardDark = Color.FromArgb(29, 41, 58);
        private readonly Color Cyan = Color.FromArgb(0, 229, 255);
        private readonly Color Emerald = Color.FromArgb(16, 185, 129);
        private readonly Color Amber = Color.FromArgb(245, 158, 11);
        private readonly Color Muted = Color.FromArgb(156, 169, 189);

        private float scale = 1.0f;
        private AppSettings settings;
        private string settingsPath;

        private Panel tabBar;
        private Button tabDownload, tabBatch, tabTools, tabSettings;
        private Panel panelDownload, panelBatch, panelTools, panelSettings;
        private Label lblStatus, lblHeaderPro;

        // Tab 1: Download Subtitle
        private TextBox txtVideoPath;
        private Label lblParsedInfo;
        private ComboBox cmbLanguage;
        private RadioButton rbHideSrt, rbEmbedVideo, rbVisibleSrt;
        private CheckBox chkCleanSdh;
        private ListView lvResults;
        private Button btnSearch, btnDownloadApply, btnPlayVideo;
        private List<SubtitleCandidate> currentResults = new List<SubtitleCandidate>();

        // Tab 2: Batch Folder (Pro)
        private TextBox txtBatchFolder;
        private ListView lvBatch;
        private Button btnBatchRun;

        // Tab 3: Sync & Clean Tools
        private TextBox txtToolSrt, txtVisFolder;
        private NumericUpDown numOffsetMs;
        private Label lblToolStatus;

        // Tab 4: Settings & Pro
        private TextBox txtOsApiKey, txtProKey;
        private Label lblFfmpegState, lblProBadge;

        private int S(int px) { return (int)Math.Round(px * scale); }

        public AutoSubMainForm(string settingsPathOverride)
        {
            settingsPath = settingsPathOverride;
            settings = SettingsStore.Load(settingsPathOverride);

            IntPtr unused = Handle;
            NativeMethods.ApplyDarkTitleBar(Handle);
            scale = Math.Max(1.0f, NativeMethods.GetWindowDpiScale(Handle));

            Text = ProLicense.IsStoreEdition
                ? "AutoSub by GrafiGrow - Clean Subtitle Downloader"
                : (settings.HasProAccess ? "AutoSub Pro by GrafiGrow - Clean Subtitle Downloader & Embedder" : "AutoSub by GrafiGrow - Subtitle Downloader (Free + Pro)");
            Font = new Font("Segoe UI", 9.5f);
            Size = new Size(S(980), S(680));
            MinimumSize = new Size(S(840), S(580));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = Color.FromArgb(238, 240, 246);
            Icon = LoadAppIcon();
            AllowDrop = true;
            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += OnFileDropped;

            BuildShell();
            SwitchTab(0);
            RefreshUiStates();
        }

        private Icon LoadAppIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); }
            catch { return SystemIcons.Application; }
        }

        private void BuildShell()
        {
            Panel header = new Panel { Dock = DockStyle.Top, Height = S(72), BackColor = PanelDark };
            Controls.Add(header);

            Label lblTitle = new Label
            {
                Text = "AutoSub Studio",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(S(20), S(10))
            };
            header.Controls.Add(lblTitle);

            Label lblTag = new Label
            {
                Text = "Clean subtitle downloader — hides .srt clutter next to videos or embeds directly inside MKV/MP4.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Cyan,
                AutoSize = true,
                Location = new Point(S(20), S(40))
            };
            header.Controls.Add(lblTag);

            lblHeaderPro = new Label
            {
                Text = ProLicense.IsStoreEdition ? "MICROSOFT STORE EDITION" : (settings.HasProAccess ? "PRO UNLOCKED" : "FREE EDITION"),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = settings.HasProAccess ? Emerald : Amber,
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(S(790), S(16))
            };
            header.Controls.Add(lblHeaderPro);

            tabBar = new Panel { Dock = DockStyle.Top, Height = S(44), BackColor = BgDark };
            Controls.Add(tabBar);

            tabDownload = MakeTabBtn("1. Get Subtitles", S(20), true);
            tabBatch = MakeTabBtn("2. Batch Folder", S(194), false);
            tabTools = MakeTabBtn("3. Sync & Clean", S(368), false);
            tabSettings = MakeTabBtn(ProLicense.IsStoreEdition ? "4. Settings" : "4. Settings & Pro", S(542), false);

            tabDownload.Click += (s, e) => SwitchTab(0);
            tabBatch.Click += (s, e) => SwitchTab(1);
            tabTools.Click += (s, e) => SwitchTab(2);
            tabSettings.Click += (s, e) => SwitchTab(3);
            tabBar.Controls.AddRange(new Control[] { tabDownload, tabBatch, tabTools, tabSettings });

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = S(44), BackColor = PanelDark };
            Controls.Add(footer);

            lblStatus = new Label
            {
                Text = "Ready — drag & drop any movie/episode or browse below.",
                ForeColor = Emerald,
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(S(20), S(13))
            };
            footer.Controls.Add(lblStatus);

            Panel host = new Panel { Dock = DockStyle.Fill, BackColor = BgDark, Padding = new Padding(S(20), S(8), S(20), S(12)) };
            Controls.Add(host);
            host.BringToFront();
            header.SendToBack();
            tabBar.BringToFront();
            host.BringToFront();

            panelDownload = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
            panelBatch = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
            panelTools = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
            panelSettings = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
            host.Controls.AddRange(new Control[] { panelDownload, panelBatch, panelTools, panelSettings });

            BuildDownloadTab();
            BuildBatchTab();
            BuildToolsTab();
            BuildSettingsTab();
        }

        private void BuildDownloadTab()
        {
            Panel topCard = new Panel { Dock = DockStyle.Top, Height = S(162), BackColor = PanelDark };
            panelDownload.Controls.Add(topCard);

            Label l1 = new Label { Text = "Video File (Movie or TV Episode):", ForeColor = Muted, AutoSize = true, Location = new Point(S(16), S(12)) };
            txtVideoPath = new TextBox { BackColor = CardDark, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Location = new Point(S(16), S(36)), Width = S(606), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Button btnBrowse = MakeBtn("Browse Video...", Color.FromArgb(46, 62, 86), Color.White, S(130), S(28));
            btnBrowse.Location = new Point(S(634), S(34));
            btnBrowse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBrowse.Click += (s, e) => PickVideoFile();

            btnSearch = MakeBtn("Search Subtitles", Color.FromArgb(0, 148, 204), Color.White, S(132), S(28));
            btnSearch.Location = new Point(S(774), S(34));
            btnSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnSearch.Click += (s, e) => SearchCurrentVideoAsync();

            lblParsedInfo = new Label { Text = "Drop a .mp4 / .mkv / .avi file anywhere in this window.", ForeColor = Cyan, AutoSize = true, UseMnemonic = false, Location = new Point(S(16), S(70)) };

            // Clutter control radio group
            Label lMode = new Label { Text = "Subtitle Output:", ForeColor = Muted, AutoSize = true, Location = new Point(S(16), S(100)) };
            rbHideSrt = new RadioButton { Text = "Hide .srt next to video (Zero clutter)", Checked = settings.AutoHideSrt && !settings.EmbedIntoVideo, ForeColor = Color.White, AutoSize = true, UseMnemonic = false, Location = new Point(S(124), S(98)) };
            rbEmbedVideo = new RadioButton { Text = "Embed inside MKV/MP4 & delete .srt", Checked = settings.EmbedIntoVideo, ForeColor = Cyan, AutoSize = true, UseMnemonic = false, Location = new Point(S(366), S(98)) };
            rbVisibleSrt = new RadioButton { Text = "Visible .srt", Checked = !settings.AutoHideSrt && !settings.EmbedIntoVideo, ForeColor = Muted, AutoSize = true, UseMnemonic = false, Location = new Point(S(624), S(98)) };

            Label lLang = new Label { Text = "Language:", ForeColor = Muted, AutoSize = true, Location = new Point(S(16), S(130)) };
            cmbLanguage = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = CardDark, ForeColor = Color.White, Width = S(170), Location = new Point(S(96), S(126)) };
            cmbLanguage.Items.AddRange(new object[] {
                "eng - English", "ara - Arabic", "spa - Spanish", "fre - French", "ger - German",
                "hin - Hindi", "ben - Bengali", "por - Portuguese", "tur - Turkish", "jpn - Japanese", "kor - Korean"
            });
            cmbLanguage.SelectedIndex = 0;

            chkCleanSdh = new CheckBox { Text = "Auto-strip [SDH] tags & fix UTF-8", Checked = settings.CleanSdh, ForeColor = Muted, AutoSize = true, UseMnemonic = false, Location = new Point(S(284), S(129)) };

            topCard.Controls.AddRange(new Control[] { l1, txtVideoPath, btnBrowse, btnSearch, lblParsedInfo, lMode, rbHideSrt, rbEmbedVideo, rbVisibleSrt, lLang, cmbLanguage, chkCleanSdh });

            Panel bot = new Panel { Dock = DockStyle.Bottom, Height = S(50), BackColor = BgDark };
            panelDownload.Controls.Add(bot);

            btnDownloadApply = MakeBtn("Download & Apply Subtitle", Emerald, Color.White, S(230), S(38));
            btnDownloadApply.Location = new Point(0, S(8));
            btnDownloadApply.Click += (s, e) => DownloadSelectedAsync();

            btnPlayVideo = MakeBtn("Play Video", CardDark, Color.White, S(130), S(38));
            btnPlayVideo.Location = new Point(S(242), S(8));
            btnPlayVideo.Click += (s, e) => OpenVideoWithDefaultPlayer();

            bot.Controls.AddRange(new Control[] { btnDownloadApply, btnPlayVideo });

            lvResults = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                BackColor = PanelDark,
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            lvResults.Columns.Add("Match", S(125));
            lvResults.Columns.Add("Subtitle Release Name", S(440));
            lvResults.Columns.Add("Lang", S(65));
            lvResults.Columns.Add("Downloads", S(95));
            lvResults.Columns.Add("Score", S(75));
            lvResults.DoubleClick += (s, e) => DownloadSelectedAsync();
            panelDownload.Controls.Add(lvResults);
            lvResults.BringToFront();
        }

        private void BuildBatchTab()
        {
            Panel top = new Panel { Dock = DockStyle.Top, Height = S(84), BackColor = PanelDark };
            panelBatch.Controls.Add(top);

            Label l = new Label { Text = "Batch Season / Movies Folder (skips videos that already have subtitles):", ForeColor = Muted, AutoSize = true, Location = new Point(S(16), S(12)) };
            txtBatchFolder = new TextBox { BackColor = CardDark, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Location = new Point(S(16), S(40)), Width = S(564), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Button bPick = MakeBtn("Choose Folder...", Color.FromArgb(46, 62, 86), Color.White, S(130), S(28));
            bPick.Location = new Point(S(590), S(38));
            bPick.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bPick.Click += (s, e) => PickBatchFolder();

            btnBatchRun = MakeBtn(ProLicense.IsStoreEdition || settings.HasProAccess ? "Download All Missing" : "Pro: Unlock Batch ($1.99)", Emerald, Color.White, S(180), S(28));
            btnBatchRun.Location = new Point(S(728), S(38));
            btnBatchRun.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBatchRun.Click += (s, e) => RunBatchDownload();

            top.Controls.AddRange(new Control[] { l, txtBatchFolder, bPick, btnBatchRun });

            lvBatch = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, BackColor = PanelDark, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            lvBatch.Columns.Add("Video File", S(360));
            lvBatch.Columns.Add("Detected Title", S(240));
            lvBatch.Columns.Add("Status", S(260));
            panelBatch.Controls.Add(lvBatch);
            lvBatch.BringToFront();
        }

        private void BuildToolsTab()
        {
            Panel card1 = new Panel { Dock = DockStyle.Top, Height = S(200), BackColor = PanelDark };
            panelTools.Controls.Add(card1);

            Label l1 = new Label { Text = "Sync Shifter & [SDH] Cleaner (.srt file):", ForeColor = Cyan, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), AutoSize = true, UseMnemonic = false, Location = new Point(S(18), S(16)) };
            txtToolSrt = new TextBox { BackColor = CardDark, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Location = new Point(S(18), S(48)), Width = S(718), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Button bSrt = MakeBtn("Browse .srt...", Color.FromArgb(46, 62, 86), Color.White, S(156), S(28));
            bSrt.Location = new Point(S(748), S(46));
            bSrt.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bSrt.Click += (s, e) =>
            {
                using (OpenFileDialog d = new OpenFileDialog { Filter = "Subtitles (*.srt)|*.srt" })
                {
                    if (d.ShowDialog(this) == DialogResult.OK) txtToolSrt.Text = d.FileName;
                }
            };

            Label lOff = new Label { Text = "Time Shift (milliseconds, e.g. +1500 or -800):", ForeColor = Muted, AutoSize = true, Location = new Point(S(18), S(94)) };
            numOffsetMs = new NumericUpDown { Minimum = -60000, Maximum = 60000, Increment = 250, Value = 0, BackColor = CardDark, ForeColor = Color.White, Width = S(110), Location = new Point(S(310), S(90)) };

            Button bShift = MakeBtn("Apply Time Shift", Emerald, Color.White, S(165), S(36));
            bShift.Location = new Point(S(18), S(136));
            bShift.Click += (s, e) => ApplyShiftTool();

            Button bClean = MakeBtn("Clean [SDH] Tags & Fix UTF-8", Color.FromArgb(0, 148, 204), Color.White, S(230), S(36));
            bClean.Location = new Point(S(196), S(136));
            bClean.Click += (s, e) => ApplyCleanTool();

            card1.Controls.AddRange(new Control[] { l1, txtToolSrt, bSrt, lOff, numOffsetMs, bShift, bClean });

            Panel card2 = new Panel { Dock = DockStyle.Top, Height = S(170), BackColor = PanelDark, Padding = new Padding(0, S(12), 0, 0) };
            panelTools.Controls.Add(card2);
            card2.BringToFront();

            Label l2 = new Label { Text = "Folder .srt Clutter Manager (Hide or Unhide existing .srt files cleanly):", ForeColor = Cyan, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), AutoSize = true, Location = new Point(S(18), S(20)) };
            txtVisFolder = new TextBox { BackColor = CardDark, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Location = new Point(S(18), S(54)), Width = S(718), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Button bFld = MakeBtn("Choose Folder...", Color.FromArgb(46, 62, 86), Color.White, S(156), S(28));
            bFld.Location = new Point(S(748), S(52));
            bFld.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bFld.Click += (s, e) =>
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    if (d.ShowDialog(this) == DialogResult.OK) txtVisFolder.Text = d.SelectedPath;
                }
            };

            Button bHideAll = MakeBtn("Hide All .srt in Folder", CardDark, Color.White, S(180), S(36));
            bHideAll.Location = new Point(S(18), S(100));
            bHideAll.Click += (s, e) => { int c = SubtitleProcessor.ToggleVisibilityInFolder(txtVisFolder.Text, true); lblToolStatus.Text = "Hidden " + c + " subtitle file(s) in Explorer."; };

            Button bUnhideAll = MakeBtn("Make All .srt Visible", CardDark, Color.White, S(180), S(36));
            bUnhideAll.Location = new Point(S(210), S(100));
            bUnhideAll.Click += (s, e) => { int c = SubtitleProcessor.ToggleVisibilityInFolder(txtVisFolder.Text, false); lblToolStatus.Text = "Unhidden " + c + " subtitle file(s)."; };

            lblToolStatus = new Label { Text = "Hidden .srt files still auto-load inside VLC, MPC-HC, and PotPlayer.", ForeColor = Emerald, AutoSize = true, Location = new Point(S(410), S(110)) };
            card2.Controls.AddRange(new Control[] { l2, txtVisFolder, bFld, bHideAll, bUnhideAll, lblToolStatus });
        }

        private void BuildSettingsTab()
        {
            Panel card = new Panel { Dock = DockStyle.Top, Height = S(400), BackColor = PanelDark };
            panelSettings.Controls.Add(card);

            Label l1 = new Label { Text = "FFmpeg Lossless Video Embedder:", ForeColor = Cyan, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), AutoSize = true, Location = new Point(S(20), S(18)) };
            lblFfmpegState = new Label { Text = "Checking FFmpeg...", ForeColor = Color.White, AutoSize = true, Location = new Point(S(20), S(46)) };
            card.Controls.AddRange(new Control[] { l1, lblFfmpegState });

            Label lApi = new Label { Text = "Optional OpenSubtitles.com REST v1 API Key (leave blank to use built-in public OpenSubtitles JSON API):", ForeColor = Muted, AutoSize = true, Location = new Point(S(20), S(92)) };
            txtOsApiKey = new TextBox { Text = settings.OpenSubtitlesApiKey, BackColor = CardDark, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Width = S(420), Location = new Point(S(20), S(118)) };
            Button bSaveSet = MakeBtn("Save Settings", Color.FromArgb(0, 148, 204), Color.White, S(140), S(30));
            bSaveSet.Location = new Point(S(454), S(116));
            bSaveSet.Click += (s, e) =>
            {
                settings.OpenSubtitlesApiKey = txtOsApiKey.Text.Trim();
                settings.AutoHideSrt = rbHideSrt.Checked;
                settings.EmbedIntoVideo = rbEmbedVideo.Checked;
                settings.CleanSdh = chkCleanSdh.Checked;
                SettingsStore.Save(settings, settingsPath);
                lblStatus.Text = "Settings saved locally.";
            };
            card.Controls.AddRange(new Control[] { lApi, txtOsApiKey, bSaveSet });

            if (!ProLicense.IsStoreEdition)
            {
                Label lPro = new Label { Text = "AutoSub Pro Upgrade ($1.99 Lifetime License — Direct Edition):", ForeColor = Amber, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), AutoSize = true, Location = new Point(S(20), S(184)) };
                lblProBadge = new Label { Text = "Unlocks: Lossless MKV/MP4 Embedding + Batch Season Downloader + [SDH] Cleaner + 11 Languages", ForeColor = Muted, AutoSize = true, Location = new Point(S(20), S(212)) };
                txtProKey = new TextBox { Text = settings.ProLicenseKey, BackColor = CardDark, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Width = S(310), Location = new Point(S(20), S(242)) };

                Button bActivate = MakeBtn("Activate License Key", Emerald, Color.White, S(170), S(32));
                bActivate.Location = new Point(S(342), S(239));
                bActivate.Click += (s, e) => ActivateProKey();

                Button bBuy = MakeBtn("Get Pro Key ($1.99 on Gumroad)", Color.FromArgb(236, 72, 153), Color.White, S(230), S(32));
                bBuy.Location = new Point(S(524), S(239));
                bBuy.Click += (s, e) => { try { Process.Start("https://grafigrow.github.io/AutoSub/"); } catch { } };

                card.Controls.AddRange(new Control[] { lPro, lblProBadge, txtProKey, bActivate, bBuy });
            }
            else
            {
                Label lStore = new Label { Text = "Microsoft Store Edition — 100% Free & Offline-Clean Privacy.", ForeColor = Emerald, AutoSize = true, UseMnemonic = false, Location = new Point(S(20), S(188)) };
                card.Controls.Add(lStore);
            }
        }

        private void ActivateProKey()
        {
            string key = txtProKey.Text.Trim();
            if (ProLicense.VerifyKey(key))
            {
                settings.ProLicenseKey = key.ToUpperInvariant();
                SettingsStore.Save(settings, settingsPath);
                RefreshUiStates();
                MessageBox.Show(this, "AutoSub Pro activated cleanly! Batch Folder, FFmpeg Embed, SDH Cleaner & Multi-Language are unlocked.", "AutoSub Pro", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, "Invalid license key format. Expected ASPRO-XXXX-XXXX-XXXXXX.", "AutoSub Pro", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RefreshUiStates()
        {
            string ff = VideoMuxer.FindFfmpeg();
            lblFfmpegState.Text = string.IsNullOrEmpty(ff)
                ? "Not detected in PATH (Auto-Hide .srt works automatically; install FFmpeg via 'winget install Gyan.FFmpeg.Essentials' to embed into MKV/MP4)."
                : "Detected & Ready: " + ff;
            lblFfmpegState.ForeColor = string.IsNullOrEmpty(ff) ? Amber : Emerald;

            bool pro = ProLicense.IsStoreEdition || settings.HasProAccess;
            if (!ProLicense.IsStoreEdition)
            {
                lblHeaderPro.Text = pro ? "PRO UNLOCKED" : "FREE EDITION";
                lblHeaderPro.ForeColor = pro ? Emerald : Amber;
                btnBatchRun.Text = pro ? "Download All Missing" : "Pro: Unlock Batch ($1.99)";
            }
        }

        public void SwitchTab(int idx)
        {
            panelDownload.Visible = (idx == 0);
            panelBatch.Visible = (idx == 1);
            panelTools.Visible = (idx == 2);
            panelSettings.Visible = (idx == 3);
            StyleTab(tabDownload, idx == 0);
            StyleTab(tabBatch, idx == 1);
            StyleTab(tabTools, idx == 2);
            StyleTab(tabSettings, idx == 3);
        }

        private void StyleTab(Button b, bool active)
        {
            b.BackColor = active ? PanelDark : BgDark;
            b.ForeColor = active ? Cyan : Color.FromArgb(160, 170, 185);
            b.Font = new Font("Segoe UI", 9.5f, active ? FontStyle.Bold : FontStyle.Regular);
        }

        private Button MakeTabBtn(string text, int x, bool active)
        {
            Button b = new Button { Text = text, FlatStyle = FlatStyle.Flat, UseMnemonic = false, Location = new Point(x, S(4)), Size = new Size(S(168), S(38)), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            StyleTab(b, active);
            return b;
        }

        private Button MakeBtn(string text, Color bg, Color fg, int w, int h)
        {
            Button b = new Button { Text = text, BackColor = bg, ForeColor = fg, FlatStyle = FlatStyle.Flat, UseMnemonic = false, Size = new Size(w, h), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void OnFileDropped(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            string p = files[0];
            if (Directory.Exists(p))
            {
                txtBatchFolder.Text = p;
                ScanBatchFolder(p);
                SwitchTab(1);
            }
            else if (p.EndsWith(".srt", StringComparison.OrdinalIgnoreCase))
            {
                txtToolSrt.Text = p;
                SwitchTab(2);
            }
            else
            {
                LoadVideoFile(p);
                SwitchTab(0);
            }
        }

        private void PickVideoFile()
        {
            using (OpenFileDialog d = new OpenFileDialog { Filter = "Video Files (*.mp4;*.mkv;*.avi;*.mov;*.webm;*.wmv)|*.mp4;*.mkv;*.avi;*.mov;*.webm;*.wmv" })
            {
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    LoadVideoFile(d.FileName);
                }
            }
        }

        public void LoadVideoFile(string path)
        {
            txtVideoPath.Text = path;
            ParsedVideoInfo p = VideoNameParser.Parse(path);
            string hash = File.Exists(path) ? SubtitleProcessor.ComputeOpenSubtitlesHash(path) : "";
            string epInfo = p.IsEpisode ? string.Format(" · S{0:00}E{1:00}", p.Season, p.Episode) : (p.Year.HasValue ? " (" + p.Year.Value + ")" : "");
            lblParsedInfo.Text = string.Format("Detected: {0}{1} · Hash: {2}", p.CleanTitle, epInfo, string.IsNullOrEmpty(hash) ? "N/A (Title mode)" : hash);
            lblStatus.Text = "Ready — click Search Subtitles.";
        }

        private string GetSelectedLangIso3()
        {
            string sel = cmbLanguage.SelectedItem != null ? cmbLanguage.SelectedItem.ToString() : "eng";
            return sel.Split(' ')[0].Trim();
        }

        private void SearchCurrentVideoAsync()
        {
            string vp = txtVideoPath.Text.Trim();
            if (string.IsNullOrEmpty(vp)) { PickVideoFile(); return; }
            string lang = GetSelectedLangIso3();
            if (!ProLicense.IsStoreEdition && lang != "eng" && !settings.HasProAccess)
            {
                MessageBox.Show(this, "Multi-language selection requires AutoSub Pro ($1.99). Switching to English.", "AutoSub Pro", MessageBoxButtons.OK, MessageBoxIcon.Information);
                cmbLanguage.SelectedIndex = 0;
                lang = "eng";
            }

            ParsedVideoInfo parsed = VideoNameParser.Parse(vp);
            lblStatus.Text = "Searching official OpenSubtitles API for '" + parsed.CleanTitle + "'...";
            btnSearch.Enabled = false;
            lvResults.Items.Clear();

            new Thread(() =>
            {
                try
                {
                    List<SubtitleCandidate> hits = SubtitleClient.Search(vp, parsed, lang, settings.OpenSubtitlesApiKey);
                    BeginInvoke((Action)(() =>
                    {
                        currentResults = hits;
                        foreach (SubtitleCandidate c in hits)
                        {
                            ListViewItem item = new ListViewItem(c.MatchType);
                            item.SubItems.Add(c.ReleaseName);
                            item.SubItems.Add(c.LanguageIso3.ToUpperInvariant());
                            item.SubItems.Add(c.Downloads.ToString("N0"));
                            item.SubItems.Add(c.Score.ToString());
                            item.Tag = c;
                            lvResults.Items.Add(item);
                        }
                        if (lvResults.Items.Count > 0) lvResults.Items[0].Selected = true;
                        lblStatus.Text = string.Format("Found {0} subtitle match(es) for '{1}'.", hits.Count, parsed.CleanTitle);
                        btnSearch.Enabled = true;
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke((Action)(() =>
                    {
                        lblStatus.Text = "Search error: " + ex.Message;
                        btnSearch.Enabled = true;
                    }));
                }
            }) { IsBackground = true }.Start();
        }

        private void DownloadSelectedAsync()
        {
            if (lvResults.SelectedItems.Count == 0)
            {
                if (lvResults.Items.Count > 0) lvResults.Items[0].Selected = true;
                else { MessageBox.Show(this, "Search for subtitles first.", "AutoSub", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            }

            string vp = txtVideoPath.Text.Trim();
            if (string.IsNullOrEmpty(vp) || !File.Exists(vp))
            {
                MessageBox.Show(this, "Select an existing local video file first.", "AutoSub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool embedMode = rbEmbedVideo.Checked;
            if (!ProLicense.IsStoreEdition && embedMode && !settings.HasProAccess)
            {
                MessageBox.Show(this, "Lossless MKV/MP4 video embedding is an AutoSub Pro feature ($1.99) — use 'Hide .srt next to video' for free, or unlock Pro in Tab 4!", "AutoSub Pro", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (embedMode && string.IsNullOrEmpty(VideoMuxer.FindFfmpeg()))
            {
                MessageBox.Show(this, "FFmpeg was not detected on your PC. Auto-Hide .srt will be used cleanly instead, or install FFmpeg (`winget install Gyan.FFmpeg.Essentials`) to embed inside videos.", "AutoSub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SubtitleCandidate cand = lvResults.SelectedItems[0].Tag as SubtitleCandidate;
            bool hide = rbHideSrt.Checked;
            bool cleanSdh = chkCleanSdh.Checked && (ProLicense.IsStoreEdition || settings.HasProAccess);
            lblStatus.Text = "Downloading subtitle...";
            btnDownloadApply.Enabled = false;

            new Thread(() =>
            {
                try
                {
                    byte[] raw = SubtitleClient.DownloadSubtitle(cand);
                    if (cleanSdh)
                    {
                        string cleaned = SubtitleProcessor.CleanSdhTags(Encoding.UTF8.GetString(raw));
                        raw = new UTF8Encoding(false).GetBytes(cleaned);
                    }

                    string srtOut = SubtitleProcessor.SaveSubtitleCleanly(vp, cand.LanguageIso3, raw, hide && !embedMode);
                    string msg;
                    if (embedMode)
                    {
                        BeginInvoke((Action)(() => lblStatus.Text = "Embedding subtitle cleanly into video via FFmpeg (no re-encode)..."));
                        string muxed = VideoMuxer.EmbedSubtitleIntoVideo(vp, srtOut, cand.LanguageIso3, true);
                        msg = "Embedded subtitle track inside '" + Path.GetFileName(muxed) + "' & removed external .srt!";
                    }
                    else
                    {
                        msg = hide
                            ? "Saved & HIDDEN subtitle next to video (Explorer stays clean, players auto-load)!"
                            : "Saved visible subtitle: " + Path.GetFileName(srtOut);
                    }

                    BeginInvoke((Action)(() =>
                    {
                        lblStatus.Text = msg;
                        btnDownloadApply.Enabled = true;
                        MessageBox.Show(this, msg, "AutoSub", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke((Action)(() =>
                    {
                        btnDownloadApply.Enabled = true;
                        lblStatus.Text = "Error: " + ex.Message;
                        MessageBox.Show(this, ex.Message, "AutoSub Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
            }) { IsBackground = true }.Start();
        }

        private void PickBatchFolder()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    txtBatchFolder.Text = d.SelectedPath;
                    ScanBatchFolder(d.SelectedPath);
                }
            }
        }

        private void ScanBatchFolder(string dir)
        {
            lvBatch.Items.Clear();
            string[] exts = new[] { ".mp4", ".mkv", ".avi", ".mov", ".webm", ".wmv" };
            foreach (string f in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                bool match = false;
                foreach (string ext in exts) if (f.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) { match = true; break; }
                if (!match) continue;

                ParsedVideoInfo p = VideoNameParser.Parse(f);
                string baseNoExt = Path.Combine(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f));
                bool hasSub = File.Exists(baseNoExt + ".srt") || File.Exists(baseNoExt + ".en.srt");
                ListViewItem item = new ListViewItem(Path.GetFileName(f));
                item.SubItems.Add(p.CleanTitle + (p.IsEpisode ? string.Format(" S{0:00}E{1:00}", p.Season, p.Episode) : ""));
                item.SubItems.Add(hasSub ? "Already has subtitle" : "Queued");
                item.Tag = f;
                lvBatch.Items.Add(item);
            }
            lblStatus.Text = "Found " + lvBatch.Items.Count + " video(s) in batch folder.";
        }

        private void RunBatchDownload()
        {
            if (!ProLicense.IsStoreEdition && !settings.HasProAccess)
            {
                SwitchTab(3);
                MessageBox.Show(this, "Batch Folder downloader is part of AutoSub Pro ($1.99). Activate your license key or click Get Pro Key!", "AutoSub Pro", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (lvBatch.Items.Count == 0) { PickBatchFolder(); return; }

            btnBatchRun.Enabled = false;
            string lang = GetSelectedLangIso3();
            bool hide = rbHideSrt.Checked;

            new Thread(() =>
            {
                for (int i = 0; i < lvBatch.Items.Count; i++)
                {
                    int idx = i;
                    string vp = null;
                    string status = "";
                    Invoke((Action)(() => { vp = lvBatch.Items[idx].Tag as string; status = lvBatch.Items[idx].SubItems[2].Text; }));
                    if (status == "Already has subtitle" || string.IsNullOrEmpty(vp)) continue;

                    try
                    {
                        ParsedVideoInfo p = VideoNameParser.Parse(vp);
                        List<SubtitleCandidate> hits = SubtitleClient.Search(vp, p, lang, settings.OpenSubtitlesApiKey);
                        if (hits.Count == 0)
                        {
                            BeginInvoke((Action)(() => lvBatch.Items[idx].SubItems[2].Text = "No match found"));
                            continue;
                        }
                        byte[] raw = SubtitleClient.DownloadSubtitle(hits[0]);
                        SubtitleProcessor.SaveSubtitleCleanly(vp, hits[0].LanguageIso3, raw, hide);
                        BeginInvoke((Action)(() => lvBatch.Items[idx].SubItems[2].Text = "Downloaded & Hidden"));
                    }
                    catch (Exception ex)
                    {
                        BeginInvoke((Action)(() => lvBatch.Items[idx].SubItems[2].Text = "Err: " + ex.Message));
                    }
                }
                BeginInvoke((Action)(() =>
                {
                    btnBatchRun.Enabled = true;
                    lblStatus.Text = "Batch subtitle run finished!";
                }));
            }) { IsBackground = true }.Start();
        }

        private void ApplyShiftTool()
        {
            string p = txtToolSrt.Text.Trim();
            if (!File.Exists(p)) { MessageBox.Show(this, "Select an .srt file first.", "AutoSub", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            int ms = (int)numOffsetMs.Value;
            bool wasHidden = (File.GetAttributes(p) & FileAttributes.Hidden) == FileAttributes.Hidden;
            if (wasHidden) SubtitleProcessor.UnhideFile(p);
            string shifted = SubtitleProcessor.ShiftSrtTimestamps(File.ReadAllText(p, Encoding.UTF8), ms);
            File.WriteAllText(p, shifted, new UTF8Encoding(false));
            if (wasHidden) SubtitleProcessor.HideFile(p);
            lblToolStatus.Text = string.Format("Shifted timestamps by {0} ms cleanly.", ms);
        }

        private void ApplyCleanTool()
        {
            if (!ProLicense.IsStoreEdition && !settings.HasProAccess)
            {
                SwitchTab(3);
                MessageBox.Show(this, "SDH cleaner is part of AutoSub Pro ($1.99).", "AutoSub Pro", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string p = txtToolSrt.Text.Trim();
            if (!File.Exists(p)) { MessageBox.Show(this, "Select an .srt file first.", "AutoSub", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            bool wasHidden = (File.GetAttributes(p) & FileAttributes.Hidden) == FileAttributes.Hidden;
            if (wasHidden) SubtitleProcessor.UnhideFile(p);
            string cleaned = SubtitleProcessor.CleanSdhTags(File.ReadAllText(p, Encoding.UTF8));
            File.WriteAllText(p, cleaned, new UTF8Encoding(false));
            if (wasHidden) SubtitleProcessor.HideFile(p);
            lblToolStatus.Text = "Stripped [SDH] tags & saved clean UTF-8.";
        }

        private void OpenVideoWithDefaultPlayer()
        {
            string vp = txtVideoPath.Text.Trim();
            if (File.Exists(vp))
            {
                try { Process.Start(vp); } catch { }
            }
        }

        public void LoadShowcaseSnapshot(int stage)
        {
            SwitchTab(stage);
            txtVideoPath.Text = @"C:\Movies\Dune.Part.Two.2024.1080p.WEB-DL.DDP5.1.mkv";
            lblParsedInfo.Text = "Detected: Dune Part Two (2024) · Hash: 8e4b91c2f018a74d";
            if (stage == 0)
            {
                lvResults.Items.Clear();
                string[][] rows = new string[][] {
                    new[] { "Exact File Hash", "Dune.Part.Two.2024.1080p.WEB-DL.DDP5.1.Atmos.H.264", "ENG", "48,920", "380" },
                    new[] { "Title Match", "Dune.Part.Two.2024.1080p.BluRay.x264-SPARKS", "ENG", "31,410", "190" },
                    new[] { "Title Match", "Dune.Part.Two.2024.REPACK.1080p.AMZN.WEB-DL", "ENG", "14,220", "185" }
                };
                foreach (string[] r in rows) lvResults.Items.Add(new ListViewItem(r));
                lvResults.Items[0].Selected = true;
                lblStatus.Text = "Saved & HIDDEN subtitle next to video (Explorer stays clean, players auto-load)!";
            }
            else if (stage == 1)
            {
                txtBatchFolder.Text = @"D:\Series\Wednesday\Season 01";
                lvBatch.Items.Clear();
                lvBatch.Items.Add(new ListViewItem(new[] { "Wednesday.S01E01.1080p.NF.WEB-DL.mkv", "Wednesday S01E01", "Downloaded & Hidden" }));
                lvBatch.Items.Add(new ListViewItem(new[] { "Wednesday.S01E02.1080p.NF.WEB-DL.mkv", "Wednesday S01E02", "Downloaded & Hidden" }));
                lvBatch.Items.Add(new ListViewItem(new[] { "Wednesday.S01E03.1080p.NF.WEB-DL.mkv", "Wednesday S01E03", "Embedded in MKV & .srt deleted" }));
                lblStatus.Text = "Batch Season sync complete — zero visible .srt clutter in Explorer!";
            }
            else if (stage == 2)
            {
                txtToolSrt.Text = @"C:\Movies\Dune.Part.Two.2024.1080p.WEB-DL.en.srt";
                txtVisFolder.Text = @"C:\Movies";
                numOffsetMs.Value = -750;
                lblToolStatus.Text = "Hidden 12 subtitle file(s) in Explorer — players still auto-load them.";
            }
            else if (stage == 3)
            {
                lblFfmpegState.Text = "Detected & Ready: FFmpeg Lossless Remux Engine (MKV / MP4 Stream Copy)";
                lblFfmpegState.ForeColor = Emerald;
            }
        }
    }
}

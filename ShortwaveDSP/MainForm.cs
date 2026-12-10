// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.

using System;
using System.Drawing;
using System.Windows.Forms;
using NAudio.Wave;

namespace ShortwaveDSP
{
    public sealed class MainForm : Form
    {
        private readonly SsbAudioEngine audio;
        private readonly ComboBox cmbInputDevice;
        private readonly ComboBox cmbOutputDevice;
        private readonly ComboBox cmbMode;
        private readonly Button btnRefreshDevices;
        private readonly Button btnStream;
        private readonly Label lblAudioStatus;
        private readonly Label lblLevelValue;
        private readonly SsbLevelMeter inputMeter;
        private readonly Timer statusTimer;
        private readonly ComboBox cmbLanguage;
        private Label headerSubtitle;
        private Label processingHeading;
        private Label modeLabel;
        private Label meterLabel;
        private Label inputLabel;
        private Label outputLabel;
        private AppLanguage language;
        private AppStrings strings;
        private long lastDisplayedCaptureBytes;
        private DateTime lastCaptureUpdate;

        public MainForm()
        {
            audio = new SsbAudioEngine();
            language = AppStrings.DetectLanguage();
            strings = AppStrings.ForLanguage(language);

            Text = "ShortwaveDSP";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(760, 390);
            MinimumSize = new Size(660, 378);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Font = SsbTheme.Ui;
            BackColor = SsbTheme.WindowBackground;
            ForeColor = SsbTheme.TextPrimary;
            DoubleBuffered = true;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SsbTheme.WindowBackground,
                ColumnCount = 1,
                RowCount = 4,
                Margin = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
            Controls.Add(layout);
            cmbLanguage = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 112,
                Height = 26,
                Font = SsbTheme.Ui,
                ForeColor = SsbTheme.TextPrimary,
                BackColor = SsbTheme.Surface,
                FlatStyle = FlatStyle.Standard
            };
            cmbLanguage.Items.AddRange(new object[] { "Deutsch", "English", "Español" });
            cmbLanguage.SelectedIndex = (int)language;
            cmbLanguage.SelectedIndexChanged += cmbLanguage_SelectedIndexChanged;
            layout.Controls.Add(CreateHeader(), 0, 0);

            cmbInputDevice = CreateDeviceCombo();
            cmbOutputDevice = CreateDeviceCombo();
            btnRefreshDevices = CreateFlatButton(strings["Refresh"]);
            btnRefreshDevices.Dock = DockStyle.Fill;
            btnRefreshDevices.Margin = new Padding(8, 2, 0, 2);
            btnRefreshDevices.Click += btnRefreshDevices_Click;
            layout.Controls.Add(CreateDeviceStrip(), 0, 1);

            cmbMode = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Font = SsbTheme.Ui,
                ForeColor = SsbTheme.TextPrimary,
                BackColor = SsbTheme.Surface,
                FlatStyle = FlatStyle.Standard,
                Margin = new Padding(0, 2, 0, 2)
            };
            cmbMode.Items.AddRange(new object[]
            {
                "Original",
                strings["Natural"],
                "Weak DX Clean",
                "Weak DX Enhanced",
                "RNNoise"
            });
            cmbMode.SelectedIndex = (int)audio.Mode;
            cmbMode.SelectedIndexChanged += cmbMode_SelectedIndexChanged;

            inputMeter = new SsbLevelMeter
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 12, 4)
            };
            lblLevelValue = new Label
            {
                Text = "-∞ dBFS",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                Font = SsbTheme.UiBold,
                ForeColor = SsbTheme.TextSecondary,
                BackColor = Color.Transparent
            };
            lblAudioStatus = new Label
            {
                Text = strings["Stopped"],
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = SsbTheme.Small,
                ForeColor = SsbTheme.TextSecondary,
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };
            btnStream = CreateFlatButton(strings["Start"]);
            btnStream.Size = new Size(124, 34);
            btnStream.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            ApplyStreamButtonStyle(false);
            btnStream.Click += btnStream_Click;
            layout.Controls.Add(CreateProcessingCard(), 0, 2);
            layout.Controls.Add(CreateFooter(), 0, 3);

            statusTimer = new Timer { Interval = 100 };
            statusTimer.Tick += statusTimer_Tick;
            statusTimer.Start();
            audio.ErrorOccurred += Audio_ErrorOccurred;

            RefreshAudioDevices();
        }

        private static Button CreateFlatButton(string text)
        {
            var button = new Button
            {
                Text = text,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                Font = SsbTheme.Ui,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                BackColor = SsbTheme.Surface,
                ForeColor = SsbTheme.TextPrimary,
                UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = SsbTheme.BorderStrong;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(246, 246, 246);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(235, 235, 235);
            return button;
        }

        private Control CreateHeader()
        {
            var header = new SsbStripPanel
            {
                Dock = DockStyle.Fill,
                BottomBorder = true,
                Padding = new Padding(16, 8, 16, 8)
            };
            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var titlePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };
            var languagePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(8, 9, 0, 0)
            };
            cmbLanguage.Dock = DockStyle.Top;
            cmbLanguage.Width = 132;
            cmbLanguage.Margin = Padding.Empty;
            var title = new Label
            {
                Text = "ShortwaveDSP",
                Font = SsbTheme.Title,
                ForeColor = SsbTheme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 26
            };
            headerSubtitle = new Label
            {
                Text = strings["Subtitle"],
                Font = SsbTheme.Small,
                ForeColor = SsbTheme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 18
            };

            languagePanel.Controls.Add(cmbLanguage);
            titlePanel.Controls.Add(headerSubtitle);
            titlePanel.Controls.Add(title);
            content.Controls.Add(titlePanel, 0, 0);
            content.Controls.Add(languagePanel, 1, 0);
            header.Controls.Add(content);
            return header;
        }

        private Control CreateDeviceStrip()
        {
            var strip = new SsbStripPanel
            {
                Dock = DockStyle.Fill,
                BottomBorder = true,
                Padding = new Padding(26, 12, 16, 8)
            };
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SsbTheme.Surface,
                ColumnCount = 5,
                RowCount = 1,
                Margin = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            inputLabel = CreateOptionLabel(strings["Input"]);
            outputLabel = CreateOptionLabel(strings["Output"]);
            grid.Controls.Add(inputLabel, 0, 0);
            grid.Controls.Add(cmbInputDevice, 1, 0);
            grid.Controls.Add(outputLabel, 2, 0);
            grid.Controls.Add(cmbOutputDevice, 3, 0);
            grid.Controls.Add(btnRefreshDevices, 4, 0);
            strip.Controls.Add(grid);
            return strip;
        }

        private Control CreateProcessingCard()
        {
            var card = new SsbCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(14, 8, 14, 8),
                Padding = new Padding(12)
            };
            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SsbTheme.Surface,
                ColumnCount = 2,
                RowCount = 4,
                Margin = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

            processingHeading = new Label
            {
                Text = strings["Processing"],
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = SsbTheme.UiBold,
                ForeColor = SsbTheme.TextPrimary,
                BackColor = Color.Transparent
            };
            content.Controls.Add(processingHeading, 0, 0);
            content.SetColumnSpan(processingHeading, 2);

            modeLabel = new Label
            {
                Text = strings["Mode"],
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = SsbTheme.Ui,
                ForeColor = SsbTheme.TextSecondary,
                BackColor = Color.Transparent
            };
            content.Controls.Add(modeLabel, 0, 1);
            content.Controls.Add(cmbMode, 1, 1);

            meterLabel = new Label
            {
                Text = strings["Meter"],
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = SsbTheme.UiBold,
                ForeColor = SsbTheme.TextPrimary,
                BackColor = Color.Transparent
            };
            content.Controls.Add(meterLabel, 0, 2);
            content.SetColumnSpan(meterLabel, 2);
            content.Controls.Add(inputMeter, 0, 3);
            content.Controls.Add(lblLevelValue, 1, 3);

            card.Controls.Add(content);
            return card;
        }

        private Control CreateFooter()
        {
            var footer = new SsbStripPanel
            {
                Dock = DockStyle.Fill,
                TopBorder = true,
                Padding = new Padding(26, 8, 16, 24),
                Margin = Padding.Empty
            };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SsbTheme.Surface,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));

            lblAudioStatus.Margin = Padding.Empty;
            layout.Controls.Add(lblAudioStatus, 0, 0);

            btnStream.Dock = DockStyle.None;
            btnStream.Size = new Size(124, 30);
            btnStream.Margin = Padding.Empty;
            btnStream.Anchor = AnchorStyles.Right;
            layout.Controls.Add(btnStream, 1, 0);
            footer.Controls.Add(layout);
            return footer;
        }

        private static Label CreateOptionLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = SsbTheme.Ui,
                ForeColor = SsbTheme.TextSecondary,
                BackColor = Color.Transparent
            };
        }

        private static ComboBox CreateDeviceCombo()
        {
            return new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Font = SsbTheme.Ui,
                ForeColor = SsbTheme.TextPrimary,
                BackColor = SsbTheme.Surface,
                FlatStyle = FlatStyle.Standard,
                Margin = new Padding(0, 2, 8, 2)
            };
        }

        private void RefreshAudioDevices()
        {
            cmbInputDevice.Items.Clear();
            cmbOutputDevice.Items.Clear();

            for (int i = 0; i < WaveIn.DeviceCount; i++)
            {
                var capabilities = WaveIn.GetCapabilities(i);
                cmbInputDevice.Items.Add(
                    new AudioDeviceItem(i, capabilities.ProductName));
            }

            for (int i = 0; i < WaveOut.DeviceCount; i++)
            {
                var capabilities = WaveOut.GetCapabilities(i);
                cmbOutputDevice.Items.Add(
                    new AudioDeviceItem(i, capabilities.ProductName));
            }

            if (cmbInputDevice.Items.Count > 0)
                cmbInputDevice.SelectedIndex = 0;
            if (cmbOutputDevice.Items.Count > 0)
                cmbOutputDevice.SelectedIndex = 0;

            btnStream.Enabled =
                cmbInputDevice.Items.Count > 0 &&
                cmbOutputDevice.Items.Count > 0 &&
                !audio.IsRunning;

            if (cmbInputDevice.Items.Count == 0 || cmbOutputDevice.Items.Count == 0)
            {
                lblAudioStatus.Text = strings["NoDevices"];
                lblAudioStatus.ForeColor = SsbTheme.Warning;
            }
        }

        private void btnRefreshDevices_Click(object sender, EventArgs e)
        {
            if (audio.IsRunning)
            {
                MessageBox.Show(
                    strings["StopFirst"],
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            RefreshAudioDevices();
        }

        private void btnStream_Click(object sender, EventArgs e)
        {
            if (audio.IsRunning)
                StopAudio();
            else
                StartAudio();
        }

        private void StartAudio()
        {
            if (cmbInputDevice.SelectedItem == null ||
                cmbOutputDevice.SelectedItem == null)
            {
                MessageBox.Show(
                    strings["SelectDevices"],
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            var input = (AudioDeviceItem)cmbInputDevice.SelectedItem;
            var output = (AudioDeviceItem)cmbOutputDevice.SelectedItem;

            try
            {
                audio.Start(input.DeviceNumber, output.DeviceNumber);
                btnStream.Text = strings["Stop"];
                ApplyStreamButtonStyle(true);
                btnRefreshDevices.Enabled = false;
                lblAudioStatus.Text = strings["Waiting"];
                lblAudioStatus.ForeColor = SsbTheme.Accent;
                lastDisplayedCaptureBytes = audio.CapturedBytes;
                lastCaptureUpdate = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    strings["StartError"] + ex.Message,
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void StopAudio()
        {
            audio.Stop();
            btnStream.Text = strings["Start"];
            ApplyStreamButtonStyle(false);
            btnRefreshDevices.Enabled = true;
            btnStream.Enabled =
                cmbInputDevice.Items.Count > 0 &&
                cmbOutputDevice.Items.Count > 0;
            lblAudioStatus.Text = strings["Stopped"];
            lblAudioStatus.ForeColor = SsbTheme.TextSecondary;
            lblLevelValue.Text = "-∞ dBFS";
            inputMeter.Clear();
        }

        private void ApplyStreamButtonStyle(bool running)
        {
            btnStream.BackColor = running
                ? SsbTheme.Surface
                : SsbTheme.Accent;
            btnStream.ForeColor = running
                ? SsbTheme.TextPrimary
                : Color.White;
            btnStream.FlatAppearance.BorderSize = 1;
            btnStream.FlatAppearance.BorderColor = running
                ? SsbTheme.BorderStrong
                : SsbTheme.Accent;
            btnStream.FlatAppearance.MouseOverBackColor = running
                ? Color.FromArgb(246, 246, 246)
                : SsbTheme.AccentHover;
            btnStream.FlatAppearance.MouseDownBackColor = running
                ? Color.FromArgb(235, 235, 235)
                : SsbTheme.AccentPressed;
        }

        private void cmbLanguage_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbLanguage.SelectedIndex < 0)
                return;

            language = (AppLanguage)cmbLanguage.SelectedIndex;
            strings = AppStrings.ForLanguage(language);
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            btnRefreshDevices.Text = strings["Refresh"];
            headerSubtitle.Text = strings["Subtitle"];
            processingHeading.Text = strings["Processing"];
            modeLabel.Text = strings["Mode"];
            meterLabel.Text = strings["Meter"];
            inputLabel.Text = strings["Input"];
            outputLabel.Text = strings["Output"];

            int selectedMode = cmbMode.SelectedIndex;
            cmbMode.Items[1] = strings["Natural"];
            cmbMode.SelectedIndex = selectedMode;

            if (audio.IsRunning)
            {
                btnStream.Text = strings["Stop"];
                if (lblAudioStatus.ForeColor == SsbTheme.Accent)
                    lblAudioStatus.Text = strings["Waiting"];
            }
            else
            {
                btnStream.Text = strings["Start"];
                lblAudioStatus.Text = strings["Stopped"];
                lblAudioStatus.ForeColor = SsbTheme.TextSecondary;
            }

            if (cmbInputDevice.Items.Count == 0 || cmbOutputDevice.Items.Count == 0)
            {
                lblAudioStatus.Text = strings["NoDevices"];
                lblAudioStatus.ForeColor = SsbTheme.Warning;
            }
        }

        private void cmbMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbMode.SelectedIndex >= 0)
                audio.Mode = (SsbReceiveMode)cmbMode.SelectedIndex;
        }

        private void statusTimer_Tick(object sender, EventArgs e)
        {
            if (!audio.IsRunning)
                return;

            double inputLevelDb = audio.InputLevelDb;
            inputMeter.SetLevel(inputLevelDb);
            lblLevelValue.Text = inputLevelDb <= -90.0
                ? "-∞ dBFS"
                : inputLevelDb.ToString(
                    "0.0",
                    System.Globalization.CultureInfo.InvariantCulture) + " dBFS";

            if (audio.LastError != null)
            {
                SetStatus(audio.LastError, SsbTheme.Danger);
                return;
            }

            long capturedBytes = audio.CapturedBytes;
            if (capturedBytes == 0)
            {
                SetStatus(
                    strings["NoPackets"],
                    SsbTheme.Warning);
                return;
            }

            if (capturedBytes != lastDisplayedCaptureBytes)
            {
                lastDisplayedCaptureBytes = capturedBytes;
                lastCaptureUpdate = DateTime.UtcNow;
            }
            else if ((DateTime.UtcNow - lastCaptureUpdate).TotalSeconds > 1.5)
            {
                SetStatus(strings["NoNewPackets"], SsbTheme.Warning);
                return;
            }

            if (inputLevelDb <= -90.0)
            {
                SetStatus(strings["NoSignal"], SsbTheme.Warning);
                return;
            }

            SetStatus(strings["Active"], SsbTheme.Ok);
        }

        private void SetStatus(string text, Color color)
        {
            lblAudioStatus.Text = text;
            lblAudioStatus.ForeColor = color;
        }

        private void Audio_ErrorOccurred(string message)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            BeginInvoke((Action)(() =>
            {
                if (!IsDisposed)
                    SetStatus(message, SsbTheme.Danger);
            }));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            statusTimer.Stop();
            audio.Dispose();
            base.OnFormClosing(e);
        }
    }
}

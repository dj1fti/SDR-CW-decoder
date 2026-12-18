using SDRSharp.PanView;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace SDRSharp.Morse
{
    public partial class ProcessorPanel : UserControl
    {
        private readonly MorseProcessor _processor;
        private readonly MorseOutputPanel _outputPanel;
        private readonly Action<bool> _processorEnabledChanged;
        private Timer _speedRefreshTimer;
        private CheckBox enableCheckBox;
        private CheckBox showOutputCheckBox;
        private CheckBox autoSpeedCheckBox;
        private Label speedLabel;
        private Label speedValueLabel;
        private DoubleBufferedTrackBar speedTrackBar;
        private Label thresholdLabel;
        private Label thresholdValueLabel;
        private DoubleBufferedTrackBar thresholdTrackBar;
        private Label instructionsLabel;
        private DoubleBufferedTableLayoutPanel mainTableLayoutPanel;

        public ProcessorPanel(MorseProcessor processor, MorseOutputPanel outputPanel, Action<bool> processorEnabledChanged)
        {
            _processor = processor;
            _outputPanel = outputPanel;
            _processorEnabledChanged = processorEnabledChanged;

            InitializeComponent();

            this.AutoSize = true;
            this.Dock = DockStyle.Top;

            enableCheckBox.Checked = _processor.Enabled;
            showOutputCheckBox.Checked = _outputPanel.Visible;
            autoSpeedCheckBox.Checked = _processor.AutoSpeed;
            speedTrackBar.Value = Math.Min(Math.Max(_processor.SpeedWpm, speedTrackBar.Minimum), speedTrackBar.Maximum);
            thresholdTrackBar.Value = Math.Min(Math.Max(_processor.ThresholdDb, thresholdTrackBar.Minimum), thresholdTrackBar.Maximum);
            enableCheckBox_CheckedChanged(null, EventArgs.Empty);
            showOutputCheckBox_CheckedChanged(null, EventArgs.Empty);
            autoSpeedCheckBox_CheckedChanged(null, EventArgs.Empty);
            speedTrackBar_Scroll(null, EventArgs.Empty);
            thresholdTrackBar_Scroll(null, EventArgs.Empty);

            _outputPanel.VisibleChanged += outputPanel_VisibleChanged;
            _speedRefreshTimer = new Timer();
            _speedRefreshTimer.Interval = 500;
            _speedRefreshTimer.Tick += speedRefreshTimer_Tick;
            _speedRefreshTimer.Enabled = _processor.AutoSpeed;
        }

        private void InitializeComponent()
        {
            enableCheckBox = new CheckBox();
            showOutputCheckBox = new CheckBox();
            autoSpeedCheckBox = new CheckBox();
            speedLabel = new Label();
            speedValueLabel = new Label();
            speedTrackBar = new DoubleBufferedTrackBar();
            thresholdLabel = new Label();
            thresholdValueLabel = new Label();
            thresholdTrackBar = new DoubleBufferedTrackBar();
            instructionsLabel = new Label();
            mainTableLayoutPanel = new DoubleBufferedTableLayoutPanel();

            mainTableLayoutPanel.SuspendLayout();
            SuspendLayout();

            enableCheckBox.Anchor = AnchorStyles.Left;
            enableCheckBox.AutoSize = true;
            enableCheckBox.Name = "enableCheckBox";
            enableCheckBox.Text = "Enabled";
            enableCheckBox.CheckedChanged += enableCheckBox_CheckedChanged;

            showOutputCheckBox.Anchor = AnchorStyles.Left;
            showOutputCheckBox.AutoSize = true;
            showOutputCheckBox.Name = "showOutputCheckBox";
            showOutputCheckBox.Text = "Show decoded text";
            showOutputCheckBox.CheckedChanged += showOutputCheckBox_CheckedChanged;

            autoSpeedCheckBox.Anchor = AnchorStyles.Left;
            autoSpeedCheckBox.AutoSize = true;
            autoSpeedCheckBox.Name = "autoSpeedCheckBox";
            autoSpeedCheckBox.Text = "Auto WPM";
            autoSpeedCheckBox.CheckedChanged += autoSpeedCheckBox_CheckedChanged;

            speedLabel.Anchor = AnchorStyles.Left;
            speedLabel.AutoSize = true;
            speedLabel.Margin = new Padding(3);
            speedLabel.Name = "speedLabel";
            speedLabel.Text = "Speed (WPM)";
            speedLabel.TextAlign = ContentAlignment.MiddleLeft;

            speedValueLabel.Anchor = AnchorStyles.Right;
            speedValueLabel.AutoSize = true;
            speedValueLabel.Margin = new Padding(3);
            speedValueLabel.Name = "speedValueLabel";
            speedValueLabel.TextAlign = ContentAlignment.MiddleRight;

            speedTrackBar.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            speedTrackBar.MinimumSize = new Size(200, 36);
            speedTrackBar.Maximum = MorseProcessor.MaximumSpeedWpm;
            speedTrackBar.Minimum = MorseProcessor.MinimumSpeedWpm;
            speedTrackBar.Name = "speedTrackBar";
            speedTrackBar.TickFrequency = 10;
            speedTrackBar.ValueChanged += speedTrackBar_Scroll;
            mainTableLayoutPanel.SetColumnSpan(speedTrackBar, 3);

            thresholdLabel.Anchor = AnchorStyles.Left;
            thresholdLabel.AutoSize = true;
            thresholdLabel.Margin = new Padding(3);
            thresholdLabel.Name = "thresholdLabel";
            thresholdLabel.Text = "Threshold (dBFS)";
            thresholdLabel.TextAlign = ContentAlignment.MiddleLeft;

            thresholdValueLabel.Anchor = AnchorStyles.Right;
            thresholdValueLabel.AutoSize = true;
            thresholdValueLabel.Margin = new Padding(3);
            thresholdValueLabel.Name = "thresholdValueLabel";
            thresholdValueLabel.TextAlign = ContentAlignment.MiddleRight;

            thresholdTrackBar.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            thresholdTrackBar.MinimumSize = new Size(200, 36);
            thresholdTrackBar.Minimum = -80;
            thresholdTrackBar.Maximum = -10;
            thresholdTrackBar.Name = "thresholdTrackBar";
            thresholdTrackBar.TickFrequency = 10;
            thresholdTrackBar.ValueChanged += thresholdTrackBar_Scroll;
            mainTableLayoutPanel.SetColumnSpan(thresholdTrackBar, 3);

            instructionsLabel.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            instructionsLabel.AutoSize = true;
            instructionsLabel.Margin = new Padding(3);
            instructionsLabel.Name = "instructionsLabel";
            instructionsLabel.Text = "Select CW mode and tune a clear keyed tone. Set Threshold above the noise but below the keyed signal.";

            mainTableLayoutPanel.AutoSize = true;
            mainTableLayoutPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            mainTableLayoutPanel.MinimumSize = new Size(320, 190);
            mainTableLayoutPanel.ColumnCount = 3;
            mainTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            mainTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            mainTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            mainTableLayoutPanel.Controls.Add(enableCheckBox, 0, 0);
            mainTableLayoutPanel.Controls.Add(showOutputCheckBox, 1, 0);
            mainTableLayoutPanel.Controls.Add(speedLabel, 0, 1);
            mainTableLayoutPanel.Controls.Add(speedValueLabel, 1, 1);
            mainTableLayoutPanel.Controls.Add(autoSpeedCheckBox, 2, 1);
            mainTableLayoutPanel.Controls.Add(speedTrackBar, 0, 2);
            mainTableLayoutPanel.Controls.Add(thresholdLabel, 0, 3);
            mainTableLayoutPanel.Controls.Add(thresholdValueLabel, 1, 3);
            mainTableLayoutPanel.Controls.Add(thresholdTrackBar, 0, 4);
            mainTableLayoutPanel.Controls.Add(instructionsLabel, 0, 5);
            mainTableLayoutPanel.SetColumnSpan(instructionsLabel, 3);
            mainTableLayoutPanel.Dock = DockStyle.Top;
            mainTableLayoutPanel.Location = new Point(0, 0);
            mainTableLayoutPanel.Name = "mainTableLayoutPanel";
            mainTableLayoutPanel.RowCount = 6;
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(mainTableLayoutPanel);

            AutoScaleMode = AutoScaleMode.None;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            MinimumSize = new Size(320, 190);
            Name = "ProcessorPanel";
            Size = new Size(320, 190);

            mainTableLayoutPanel.ResumeLayout(false);
            mainTableLayoutPanel.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        private void enableCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            _processor.Enabled = enableCheckBox.Checked;
            if (_processorEnabledChanged != null)
            {
                _processorEnabledChanged(_processor.Enabled);
            }
        }

        private void showOutputCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            _outputPanel.Visible = showOutputCheckBox.Checked;
        }

        private void autoSpeedCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            _processor.AutoSpeed = autoSpeedCheckBox.Checked;
            speedTrackBar.Enabled = !_processor.AutoSpeed;
            if (_speedRefreshTimer != null)
            {
                _speedRefreshTimer.Enabled = _processor.AutoSpeed;
            }
            speedRefreshTimer_Tick(null, EventArgs.Empty);
        }

        private void speedRefreshTimer_Tick(object sender, EventArgs e)
        {
            if (_processor.AutoSpeed)
            {
                var speedWpm = _processor.CurrentSpeedWpm;
                if (speedWpm <= 0)
                {
                    speedValueLabel.Text = "Auto: waiting";
                }
                else
                {
                    speedValueLabel.Text = _processor.AutoSpeedLocked ? "Auto: " + speedWpm + " WPM (locked)" : "Auto: " + speedWpm + " WPM";
                }
            }
        }

        private void outputPanel_VisibleChanged(object sender, EventArgs e)
        {
            if (showOutputCheckBox.Checked != _outputPanel.Visible)
            {
                showOutputCheckBox.Checked = _outputPanel.Visible;
            }
        }

        private void speedTrackBar_Scroll(object sender, EventArgs e)
        {
            _processor.SpeedWpm = speedTrackBar.Value;
            speedValueLabel.Text = _processor.SpeedWpm + " WPM";
        }

        private void thresholdTrackBar_Scroll(object sender, EventArgs e)
        {
            _processor.ThresholdDb = thresholdTrackBar.Value;
            thresholdValueLabel.Text = _processor.ThresholdDb + " dBFS";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _outputPanel.VisibleChanged -= outputPanel_VisibleChanged;
                if (_speedRefreshTimer != null)
                {
                    _speedRefreshTimer.Stop();
                    _speedRefreshTimer.Tick -= speedRefreshTimer_Tick;
                    _speedRefreshTimer.Dispose();
                    _speedRefreshTimer = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}

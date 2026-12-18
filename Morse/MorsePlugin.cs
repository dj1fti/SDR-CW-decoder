using SDRSharp.Common;
using SDRSharp.Radio;
using System.Text;
using System.Windows.Forms;

namespace SDRSharp.Morse
{
    public class MorsePlugin : ISharpPlugin, ICanLazyLoadGui, ISupportStatus, IExtendedNameProvider
    {
        private ISharpControl _control;
        private MorseProcessor _processor;
        private ProcessorPanel _configGui;
        private MorseOutputPanel _outputPanel;
        private Timer _refreshTimer;
        private StringBuilder _decodedText;

        public UserControl Gui
        {
            get
            {
                LoadGui();
                return _configGui;
            }
        }

        public bool IsActive => _processor.Enabled;

        public string DisplayName => "CW Morse Decoder";

        public string Category => SharpConstants.CategoryNameFFT;

        public string MenuItemName => "Morse Decoder";

        public void Initialize(ISharpControl control)
        {
            _control = control;
            _processor = new MorseProcessor();
            _processor.SpeedWpm = Utils.GetIntSetting("plugin.morse.speedWpm", 20);
            _processor.AutoSpeed = Utils.GetBooleanSetting("plugin.morse.autoSpeed", true);
            _processor.ThresholdDb = Utils.GetIntSetting("plugin.morse.thresholdDb", -38);
            _processor.Enabled = Utils.GetBooleanSetting("plugin.morse.enabled");
            _decodedText = new StringBuilder();

            _control.RegisterStreamHook(_processor, ProcessorType.MonitorAF);

            _outputPanel = new MorseOutputPanel();
            _control.RegisterFrontControl(_outputPanel, PluginPosition.Bottom);

            _refreshTimer = new Timer();
            _refreshTimer.Interval = 500;
            _refreshTimer.Tick += refreshTimer_Tick;
            _refreshTimer.Enabled = _processor.Enabled;
        }

        public void Close()
        {
            Utils.SaveSetting("plugin.morse.enabled", _processor.Enabled);
            Utils.SaveSetting("plugin.morse.speedWpm", _processor.SpeedWpm);
            Utils.SaveSetting("plugin.morse.autoSpeed", _processor.AutoSpeed);
            Utils.SaveSetting("plugin.morse.thresholdDb", _processor.ThresholdDb);
            _processor.Enabled = false;

            if (_refreshTimer != null)
            {
                _refreshTimer.Stop();
                _refreshTimer.Tick -= refreshTimer_Tick;
                _refreshTimer.Dispose();
                _refreshTimer = null;
            }
        }

        public void LoadGui()
        {
            if (_configGui == null)
            {
                _configGui = new ProcessorPanel(_processor, _outputPanel, processorEnabledChanged);
            }
        }

        private void processorEnabledChanged(bool enabled)
        {
            if (_refreshTimer != null)
            {
                _refreshTimer.Enabled = enabled || _processor.HasPendingResults;
            }
        }

        private void refreshTimer_Tick(object sender, System.EventArgs e)
        {
            var textChanged = false;
            int result;
            while (_processor.TryReadResult(out result))
            {
                if (result == MorseProcessor.WordSeparator)
                {
                    if (_decodedText.Length > 0 && _decodedText[_decodedText.Length - 1] != ' ')
                    {
                        _decodedText.Append(' ');
                        textChanged = true;
                    }
                }
                else
                {
                    _decodedText.Append(MorseProcessor.DecodeCharacter(result));
                    textChanged = true;
                }
            }

            if (_decodedText.Length > 5000)
            {
                _decodedText.Remove(0, 1000);
                textChanged = true;
            }

            if (textChanged)
            {
                _outputPanel.SetDecodedText(_decodedText.ToString());
            }

            if (!_processor.Enabled)
            {
                if (_processor.OutputOverflowed)
                {
                    _outputPanel.SetStatus("Output queue filled; some decoded text may be missing.");
                }
                else
                {
                    _outputPanel.SetStatus("Decoder disabled.");
                }

                if (!_processor.HasPendingResults)
                {
                    _refreshTimer.Enabled = false;
                }
            }
            else if (!_control.IsPlaying)
            {
                _outputPanel.SetStatus("Waiting for the SDR# audio stream.");
            }
            else if (_control.DetectorType != DetectorType.CW)
            {
                _outputPanel.SetStatus("Select CW mode for best results; audio is currently monitored.");
            }
            else if (_processor.SampleRate <= 0)
            {
                _outputPanel.SetStatus("Waiting for audio samples.");
            }
            else if (_processor.OutputOverflowed)
            {
                _outputPanel.SetStatus("Output queue filled; some decoded text may be missing.");
            }
            else
            {
                _outputPanel.SetStatus(_processor.AutoSpeed ? "Auto speed: " + _processor.CurrentSpeedWpm + " WPM. Adjust Threshold until keyed tones trigger decoding." : "Listening at " + _processor.SpeedWpm + " WPM. Adjust Threshold until keyed tones trigger decoding.");
            }
        }
    }
}

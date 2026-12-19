using SDRSharp.Radio;
using System.Threading;

namespace SDRSharp.Morse
{
    public unsafe class MorseProcessor : IRealProcessor
    {
        private const int ResultBufferSize = 512;
        private const int MaxMorseSymbols = 8;
        private const int InitialAutoSpeedWpm = 20;
        private const double MinimumAutoSpeedPulseDuration = 0.015;
        public const int MinimumSpeedWpm = 1;
        public const int MaximumSpeedWpm = 100;
        public const int WordSeparator = -1;

        private readonly int[] _results = new int[ResultBufferSize];
        private double _sampleRate;
        private bool _enabled;
        private int _speedWpm = 20;
        private int _thresholdDb = -38;
        private volatile bool _autoSpeed = true;
        private volatile bool _rebuildNeeded = true;
        private volatile int _writeIndex;
        private volatile int _readIndex;
        private volatile bool _outputOverflowed;
        private float _envelope;
        private float _threshold;
        private float _releaseThreshold;
        private float _envelopeAlpha;
        private int _minimumDotSamples;
        private int _maximumDotSamples;
        private int _minimumAutoSpeedPulseSamples;
        private int _pendingAutoSpeedMarkSamples;
        private bool _autoSpeedShortGapBeforeMark;
        private volatile int _dotSamples;
        private volatile int _autoSpeedMarkCount;
        private volatile int _autoSpeedValidCharacterCount;
        private volatile bool _autoSpeedLocked;
        private bool _isMark;
        private int _markSamples;
        private int _gapSamples;
        private int _morseBits;
        private int _morseLength;
        private bool _letterFinalized;
        private bool _wordSpaceEmitted;

        public double SampleRate
        {
            get { return Interlocked.CompareExchange(ref _sampleRate, 0.0, 0.0); }
            set
            {
                Interlocked.Exchange(ref _sampleRate, value);
                _rebuildNeeded = true;
            }
        }

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (_enabled != value)
                {
                    _enabled = value;
                    _rebuildNeeded = true;
                }
            }
        }

        public int SpeedWpm
        {
            get { return _speedWpm; }
            set
            {
                var speedWpm = value;
                if (speedWpm < MinimumSpeedWpm)
                {
                    speedWpm = MinimumSpeedWpm;
                }
                else if (speedWpm > MaximumSpeedWpm)
                {
                    speedWpm = MaximumSpeedWpm;
                }

                if (_speedWpm != speedWpm)
                {
                    _speedWpm = speedWpm;
                    _rebuildNeeded = true;
                }
            }
        }

        public bool AutoSpeed
        {
            get { return _autoSpeed; }
            set
            {
                if (_autoSpeed != value)
                {
                    _autoSpeed = value;
                    _rebuildNeeded = true;
                }
            }
        }

        public int CurrentSpeedWpm
        {
            get
            {
                var sampleRate = Interlocked.CompareExchange(ref _sampleRate, 0.0, 0.0);
                var dotSamples = _dotSamples;
                if (sampleRate <= 0 || dotSamples <= 0 || (_autoSpeed && _autoSpeedMarkCount < 3))
                {
                    return 0;
                }
                var speedWpm = (int)System.Math.Round(sampleRate * 1.2 / dotSamples);
                return System.Math.Max(MinimumSpeedWpm, System.Math.Min(speedWpm, MaximumSpeedWpm));
            }
        }

        public bool AutoSpeedLocked => _autoSpeedLocked;

        public int ThresholdDb
        {
            get { return _thresholdDb; }
            set
            {
                var thresholdDb = value;
                if (thresholdDb < -80)
                {
                    thresholdDb = -80;
                }
                else if (thresholdDb > -10)
                {
                    thresholdDb = -10;
                }

                if (_thresholdDb != thresholdDb)
                {
                    _thresholdDb = thresholdDb;
                    _rebuildNeeded = true;
                }
            }
        }

        public bool HasPendingResults => _readIndex != _writeIndex;

        public bool OutputOverflowed => _outputOverflowed;

        public void Process(float* buffer, int length)
        {
            if (_rebuildNeeded)
            {
                _rebuildNeeded = false;
                var sampleRate = Interlocked.CompareExchange(ref _sampleRate, 0.0, 0.0);
                _threshold = Fourier.DecibelToVoltageRatio(_thresholdDb);
                _releaseThreshold = _threshold * 0.6f;

                if (sampleRate > 0)
                {
                    _envelopeAlpha = (float)Utils.GetAlphaFactor(sampleRate, 0.004);
                    var minimumDotSamples = sampleRate * 1.2 / MaximumSpeedWpm;
                    var maximumDotSamples = sampleRate * 1.2 / MinimumSpeedWpm;
                    if (maximumDotSamples > int.MaxValue / 8.0)
                    {
                        maximumDotSamples = int.MaxValue / 8.0;
                    }
                    _minimumDotSamples = (int)System.Math.Max(1, System.Math.Round(minimumDotSamples));
                    _maximumDotSamples = (int)System.Math.Max(_minimumDotSamples, System.Math.Round(maximumDotSamples));
                    _minimumAutoSpeedPulseSamples = (int)System.Math.Max(1, System.Math.Round(sampleRate * MinimumAutoSpeedPulseDuration));
                    var initialSpeedWpm = _autoSpeed ? InitialAutoSpeedWpm : _speedWpm;
                    var dotSamples = (int)System.Math.Round(sampleRate * 1.2 / initialSpeedWpm);
                    _dotSamples = System.Math.Max(_minimumDotSamples, System.Math.Min(dotSamples, _maximumDotSamples));
                    _pendingAutoSpeedMarkSamples = 0;
                    _autoSpeedShortGapBeforeMark = false;
                    _autoSpeedMarkCount = 0;
                    _autoSpeedValidCharacterCount = 0;
                    _autoSpeedLocked = false;
                }
                else
                {
                    _envelopeAlpha = 0;
                    _minimumDotSamples = 0;
                    _maximumDotSamples = 0;
                    _minimumAutoSpeedPulseSamples = 0;
                    _pendingAutoSpeedMarkSamples = 0;
                    _autoSpeedShortGapBeforeMark = false;
                    _dotSamples = 0;
                    _autoSpeedMarkCount = 0;
                    _autoSpeedValidCharacterCount = 0;
                    _autoSpeedLocked = false;
                }

                _envelope = 0;
                _isMark = false;
                _markSamples = 0;
                _gapSamples = 0;
                _morseBits = 0;
                _morseLength = 0;
                _letterFinalized = false;
                _wordSpaceEmitted = false;
            }

            var dotSamplesLocal = _dotSamples;
            if (dotSamplesLocal <= 0)
            {
                return;
            }

            var envelope = _envelope;
            var isMark = _isMark;
            var markSamples = _markSamples;
            var gapSamples = _gapSamples;
            var morseBits = _morseBits;
            var morseLength = _morseLength;
            var letterFinalized = _letterFinalized;
            var wordSpaceEmitted = _wordSpaceEmitted;
            var threshold = _threshold;
            var releaseThreshold = _releaseThreshold;
            var envelopeAlpha = _envelopeAlpha;
            var autoSpeed = _autoSpeed;
            var dashThreshold = dotSamplesLocal * 2;
            var characterGap = dotSamplesLocal * 3;
            var wordGap = dotSamplesLocal * 7;
            var maxMarkSamples = dotSamplesLocal * 5;
            var autoSpeedMarkCount = _autoSpeedMarkCount;
            var pendingAutoSpeedMarkSamples = _pendingAutoSpeedMarkSamples;
            var autoSpeedShortGapBeforeMark = _autoSpeedShortGapBeforeMark;
            var minimumAutoSpeedPulseSamples = _minimumAutoSpeedPulseSamples;
            var autoSpeedValidCharacterCount = _autoSpeedValidCharacterCount;
            var autoSpeedLocked = _autoSpeedLocked;

            for (var i = 0; i + 1 < length; i += 2)
            {
                var left = buffer[i];
                var right = buffer[i + 1];
                if (float.IsNaN(left) || float.IsInfinity(left))
                {
                    left = 0;
                }
                if (float.IsNaN(right) || float.IsInfinity(right))
                {
                    right = 0;
                }
                if (left < 0)
                {
                    left = -left;
                }
                if (right < 0)
                {
                    right = -right;
                }

                var magnitude = left > right ? left : right;
                envelope += envelopeAlpha * (magnitude - envelope);
                var markDetected = envelope >= (isMark ? releaseThreshold : threshold);

                if (markDetected)
                {
                    if (!isMark)
                    {
                        if (autoSpeed && !autoSpeedLocked && pendingAutoSpeedMarkSamples > 0)
                        {
                            if (gapSamples >= minimumAutoSpeedPulseSamples)
                            {
                                var estimatedDotSamples = pendingAutoSpeedMarkSamples < dotSamplesLocal * 2 ? pendingAutoSpeedMarkSamples : pendingAutoSpeedMarkSamples / 3;
                                estimatedDotSamples = System.Math.Max(_minimumDotSamples, System.Math.Min(estimatedDotSamples, _maximumDotSamples));
                                dotSamplesLocal = (dotSamplesLocal * 3 + estimatedDotSamples) / 4;
                                dotSamplesLocal = System.Math.Max(_minimumDotSamples, System.Math.Min(dotSamplesLocal, _maximumDotSamples));
                                _dotSamples = dotSamplesLocal;
                                if (autoSpeedMarkCount < 3)
                                {
                                    autoSpeedMarkCount++;
                                    _autoSpeedMarkCount = autoSpeedMarkCount;
                                }
                                dashThreshold = dotSamplesLocal * 2;
                                characterGap = dotSamplesLocal * 3;
                                wordGap = dotSamplesLocal * 7;
                                maxMarkSamples = dotSamplesLocal * 5;
                                pendingAutoSpeedMarkSamples = 0;
                                autoSpeedShortGapBeforeMark = false;
                            }
                            else
                            {
                                autoSpeedShortGapBeforeMark = true;
                            }
                        }
                        isMark = true;
                        markSamples = 0;
                        gapSamples = 0;
                        letterFinalized = false;
                        wordSpaceEmitted = false;
                    }

                    if (markSamples < maxMarkSamples)
                    {
                        markSamples++;
                    }
                }
                else if (isMark)
                {
                    isMark = false;
                    if (morseLength < MaxMorseSymbols)
                    {
                        morseBits = (morseBits << 1) | (markSamples >= dashThreshold ? 1 : 0);
                        morseLength++;
                    }
                    if (autoSpeed && !autoSpeedLocked && markSamples >= minimumAutoSpeedPulseSamples)
                    {
                        if (autoSpeedShortGapBeforeMark && pendingAutoSpeedMarkSamples > 0)
                        {
                            if (markSamples > _maximumDotSamples - pendingAutoSpeedMarkSamples)
                            {
                                pendingAutoSpeedMarkSamples = _maximumDotSamples;
                            }
                            else
                            {
                                pendingAutoSpeedMarkSamples += markSamples;
                            }
                        }
                        else
                        {
                            pendingAutoSpeedMarkSamples = markSamples;
                        }
                    }
                    autoSpeedShortGapBeforeMark = false;
                    gapSamples = 0;
                }
                else if (morseLength > 0 || letterFinalized)
                {
                    if (gapSamples < wordGap)
                    {
                        gapSamples++;
                    }
                    if (!letterFinalized && morseLength > 0 && gapSamples >= characterGap)
                    {
                        var encodedCharacter = (morseLength << 8) | morseBits;
                        EnqueueResult(encodedCharacter);
                        if (autoSpeed && autoSpeedMarkCount >= 3 && !autoSpeedLocked)
                        {
                            if (DecodeCharacter(encodedCharacter) != '?')
                            {
                                if (autoSpeedValidCharacterCount < 2)
                                {
                                    autoSpeedValidCharacterCount++;
                                    _autoSpeedValidCharacterCount = autoSpeedValidCharacterCount;
                                }
                                if (autoSpeedValidCharacterCount >= 2)
                                {
                                    autoSpeedLocked = true;
                                    _autoSpeedLocked = true;
                                }
                            }
                            else
                            {
                                autoSpeedValidCharacterCount = 0;
                                _autoSpeedValidCharacterCount = 0;
                            }
                        }
                        morseBits = 0;
                        morseLength = 0;
                        letterFinalized = true;
                    }
                    if (letterFinalized && !wordSpaceEmitted && gapSamples >= wordGap)
                    {
                        EnqueueResult(WordSeparator);
                        wordSpaceEmitted = true;
                    }
                }
            }

            _envelope = envelope;
            _isMark = isMark;
            _markSamples = markSamples;
            _gapSamples = gapSamples;
            _morseBits = morseBits;
            _morseLength = morseLength;
            _letterFinalized = letterFinalized;
            _wordSpaceEmitted = wordSpaceEmitted;
            _pendingAutoSpeedMarkSamples = pendingAutoSpeedMarkSamples;
            _autoSpeedShortGapBeforeMark = autoSpeedShortGapBeforeMark;
        }

        public bool TryReadResult(out int result)
        {
            var readIndex = _readIndex;
            if (readIndex == _writeIndex)
            {
                result = 0;
                return false;
            }

            result = _results[readIndex];
            readIndex++;
            if (readIndex >= ResultBufferSize)
            {
                readIndex = 0;
            }
            _readIndex = readIndex;
            return true;
        }

        public static char DecodeCharacter(int encoded)
        {
            switch (encoded)
            {
                case (1 << 8) | 0:
                    return 'E';

                case (1 << 8) | 1:
                    return 'T';

                case (2 << 8) | 0:
                    return 'I';

                case (2 << 8) | 1:
                    return 'A';

                case (2 << 8) | 2:
                    return 'N';

                case (2 << 8) | 3:
                    return 'M';

                case (3 << 8) | 0:
                    return 'S';

                case (3 << 8) | 1:
                    return 'U';

                case (3 << 8) | 2:
                    return 'R';

                case (3 << 8) | 3:
                    return 'W';

                case (3 << 8) | 4:
                    return 'D';

                case (3 << 8) | 5:
                    return 'K';

                case (3 << 8) | 6:
                    return 'G';

                case (3 << 8) | 7:
                    return 'O';

                case (4 << 8) | 0:
                    return 'H';

                case (4 << 8) | 1:
                    return 'V';

                case (4 << 8) | 2:
                    return 'F';

                case (4 << 8) | 4:
                    return 'L';

                case (4 << 8) | 6:
                    return 'P';

                case (4 << 8) | 7:
                    return 'J';

                case (4 << 8) | 8:
                    return 'B';

                case (4 << 8) | 9:
                    return 'X';

                case (4 << 8) | 10:
                    return 'C';

                case (4 << 8) | 11:
                    return 'Y';

                case (4 << 8) | 12:
                    return 'Z';

                case (4 << 8) | 13:
                    return 'Q';

                case (5 << 8) | 0:
                    return '5';

                case (5 << 8) | 1:
                    return '4';

                case (5 << 8) | 3:
                    return '3';

                case (5 << 8) | 7:
                    return '2';

                case (5 << 8) | 15:
                    return '1';

                case (5 << 8) | 16:
                    return '6';

                case (5 << 8) | 24:
                    return '7';

                case (5 << 8) | 28:
                    return '8';

                case (5 << 8) | 30:
                    return '9';

                case (5 << 8) | 31:
                    return '0';

                case (5 << 8) | 17:
                    return '=';

                case (5 << 8) | 18:
                    return '/';

                case (6 << 8) | 12:
                    return '?';

                case (6 << 8) | 21:
                    return '.';

                case (6 << 8) | 51:
                    return ',';

                default:
                    return '?';
            }
        }

        private void EnqueueResult(int result)
        {
            var writeIndex = _writeIndex;
            var nextIndex = writeIndex + 1;
            if (nextIndex >= ResultBufferSize)
            {
                nextIndex = 0;
            }
            if (nextIndex == _readIndex)
            {
                _outputOverflowed = true;
                return;
            }

            _results[writeIndex] = result;
            _writeIndex = nextIndex;
        }
    }
}

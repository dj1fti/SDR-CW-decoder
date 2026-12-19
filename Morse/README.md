# SDR# CW Morse Decoder

This SDR# plugin decodes keyed CW audio from the `MonitorAF` stream hook. It does not retune the radio or change the demodulator.

## Use

1. Start SDR# and select **CW** mode.
2. Tune a clear CW signal and set a filter wide enough to hear its keyed tone.
3. Open **Plugins > FFT : Morse Decoder**, enable the decoder, leave **Auto WPM** checked to estimate sending speed automatically (or uncheck it to set WPM manually), and adjust the audio threshold.
4. Select **Show decoded text** to open the docked **Decoded Morse** output panel.

**Auto WPM** is on by default. It starts with a 20-WPM timing estimate, then adapts from received marks without searching outside 1-100 WPM; you do not need to know or select the sending speed. Tone-on marks and tone-off gaps shorter than 15 ms are discarded from WPM estimation; marks separated only by a shorter off blip are combined. The timing estimate is smoothed. After two consecutive supported Morse characters are decoded, the estimate locks and is shown as **(locked)**; unknown patterns do not trigger the lock. To acquire a new speed, toggle Auto WPM off and on. Uncheck Auto WPM to set a manual speed from 1 to 100 WPM. The signal threshold is in dBFS (default -38 dBFS): set it above the noise floor but below the keyed tone; raise it if noise produces characters, or lower it if keyed marks are missed. Letters, digits, and the common punctuation `. , ? / =` are decoded. Inter-letter and word gaps use standard 3- and 7-dot timing.

## Build and deploy

The project targets .NET 10 Windows and references the SDR# assemblies from `..\lib`. Building with `dotnet build Morse\SDRSharp.Morse.csproj -c Release` deploys the plugin files to `sdrsharp-x64-next\Plugins\SDRSharp.Morse\`.

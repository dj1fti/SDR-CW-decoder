# SDR# CW Morse Decoder

An SDR# plugin for decoding amateur CW transmissions. The source project is in [`Morse/`](Morse/README.md).

Features include automatic WPM estimation with a 1-100 WPM range, timing stabilization and lock after two consecutive supported Morse characters, manual WPM selection, adjustable audio threshold, and a dockable decoded-text panel.

## Build and deploy

Requirements: Windows, the .NET 10 SDK, SDR#, and the SDR# VDK compile-time assemblies (`SDRSharp.Common.dll`, `SDRSharp.Radio.dll`, `SDRSharp.PluginsCom.dll`, and `SDRSharp.PanView.dll`). The proprietary SDK assemblies are not included in this repository. By default, the project looks for them in a sibling `lib` folder and SDR# in a sibling `sdrsharp-x64-next` folder.

When those folders are elsewhere, provide their paths as MSBuild properties:

```powershell
dotnet build Morse\SDRSharp.Morse.csproj -c Release -p:SDRSharpSdkDir="C:\path\to\vdk\lib" -p:SDRSharpDir="C:\path\to\sdrsharp-x64-next\"
```

A successful build deploys the plugin under `Plugins\SDRSharp.Morse` in the selected SDR# installation. Close SDR# before building so its loaded DLL does not block deployment.

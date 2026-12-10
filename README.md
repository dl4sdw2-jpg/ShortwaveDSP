# Shortwave DSP

**AI-Assisted Audio Processing for Shortwave SSB Reception**

Shortwave DSP is a software-based audio processing application designed to significantly improve the intelligibility of received shortwave SSB (Single Sideband) signals.

The application combines advanced digital signal processing techniques with AI-assisted noise reduction to suppress background noise, reduce interference and enhance speech clarity. The goal is to make weak and difficult-to-understand signals easier to listen to, even under challenging shortwave reception conditions.

Audio processing takes place in near real time, making Shortwave DSP suitable for everyday shortwave listening and amateur radio operation.

## Features

- **AI-assisted noise reduction** for improved speech intelligibility.
- Advanced digital audio filtering optimized for shortwave SSB reception.
- Near real-time audio processing with minimal delay.
- Effective suppression of background noise and unwanted audio components.
- Improved intelligibility of weak and noisy received signals.
- Sound card input and output support.

Under suitable signal-to-noise conditions, the processing can achieve virtually noise-free audio while preserving speech intelligibility.

## Available Processing Modes

Shortwave DSP provides four different processing modes:

| Mode | Description |
|---|---|
| **Natural** | Natural-sounding audio processing with moderate noise reduction, preserving the original character of the received signal. |
| **WeakDX** | Optimized for weak DX signals, with enhanced noise suppression to improve speech intelligibility under difficult reception conditions. |
| **WeakDXEnhanced** | More intensive processing for particularly weak signals and challenging noise conditions. |
| **RNNoise** | AI-based noise reduction using the RNNoise approach for effective suppression of background noise. |

The different modes allow users to select the processing characteristics best suited to the current reception conditions and personal listening preferences.

## System Requirements

- Windows operating system (64 Bit).
- .NET Framework 4.8.1.
- Sound card with audio input and output.
- Audio source providing the received SSB signal (e.g. SDR receiver, transceiver or external receiver).

A sound card is required for both receiving and playing back the processed audio.

## Building from Source

Shortwave DSP is written entirely in **C#** and requires **.NET Framework 4.8.1**.

The application can be compiled using the free **Visual Studio Community Edition**.

1. Clone or download this repository.
2. Open the solution file (`.sln`) in Visual Studio.
3. Make sure the .NET Framework 4.8.1 development tools are installed.
4. Build the solution using the desired configuration (Debug or Release).
5. Run the compiled application.

No precompiled binaries are provided. Shortwave DSP is distributed exclusively as open-source source code.

## License

Shortwave DSP is licensed under the **GNU General Public License v3.0 (GPL-3.0)**.

You are free to use, study, modify and redistribute the software under the terms of the GPL-3.0 license.

See the [LICENSE](LICENSE) file for the complete license text.

## Disclaimer

Shortwave DSP is an experimental digital audio processing application intended for amateur radio and shortwave listening.

The actual improvement in intelligibility depends on signal quality, signal-to-noise ratio, propagation conditions and the selected processing mode.

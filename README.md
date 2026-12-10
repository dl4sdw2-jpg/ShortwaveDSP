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

### Building from Source

The application can be built using the free **Visual Studio Community Edition**. No paid development tools or Visual Studio editions are required.

1. Clone or download this repository to your computer.
2. Open the solution file (`.sln`) in Visual Studio.
3. Make sure the **.NET Framework 4.8.1 Developer Pack** is installed.
4. Select the desired build configuration (`Debug` or `Release`).
5. Build the solution using **Build → Build Solution**.
6. After a successful build, the executable (`.exe`) can be found in the `bin\Debug` or `bin\Release` folder of the project, depending on the selected configuration.
7. To run the application, either start it directly from that folder or copy the executable and **all required DLL files** to another directory of your choice. Make sure that all required DLLs are kept in the same directory as the executable.

**Please note:** This repository provides source code only. No precompiled executable is distributed. Users must compile the application themselves before running it.

## License

Shortwave DSP is licensed under the **GNU General Public License v3.0 (GPL-3.0)**.

You are free to use, study, modify and redistribute the software under the terms of the GPL-3.0 license.

See the [LICENSE](LICENSE) file for the complete license text.

## Disclaimer

Shortwave DSP is an experimental digital audio processing application intended for amateur radio and shortwave listening.

The actual improvement in intelligibility depends on signal quality, signal-to-noise ratio, propagation conditions and the selected processing mode.

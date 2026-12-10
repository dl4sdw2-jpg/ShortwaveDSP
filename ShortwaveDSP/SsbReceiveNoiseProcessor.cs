// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.


using System;
using System.Threading;
using NAudio.Wave;

namespace ShortwaveDSP
{
    public enum SsbReceiveMode
    {
        Original,
        Natural,
        WeakDXClean,
        WeakDXEnhanced,
        RNNoise
    }

    /// <summary>
    /// Continuous 48 kHz mono receive processing. Adaptive modes use
    /// 512-sample frames with a 128-sample overlap-add hop; RNNoise uses
    /// its native 480-sample frame size.
    /// </summary>
    public sealed class SsbReceiveNoiseProcessor : ISampleProvider
    {
        private const int SampleRate = 48000;
        private const int AdaptiveFrameSize = AdaptiveSsbNoiseFilter.FrameSize;
        private const int AdaptiveHopSize = 128;
        private const int OverlapRingSize = 2048;
        private const int RnNoiseFrameSize = 480;
        private const int OutputRingSize = 4096;

        private readonly ISampleProvider source;
        private readonly AdaptiveSsbNoiseFilter adaptive;
        private readonly SsbSpeechCompressor speechCompressor;
        private readonly SsbAdaptiveMultibandCompressor adaptiveMultibandCompressor;
        private readonly Func<float[], float> rnNoiseProcess;
        private readonly float[] inputFrame = new float[AdaptiveFrameSize];
        private readonly float[] inputScratch = new float[AdaptiveFrameSize];
        private readonly float[] adaptiveFrame = new float[AdaptiveFrameSize];
        private readonly float[] rnNoiseFrame = new float[RnNoiseFrameSize];
        private readonly float[] outputRing = new float[OutputRingSize];
        private readonly double[] overlapRing = new double[OverlapRingSize];
        private readonly double[] normalizationRing = new double[OverlapRingSize];
        private readonly double[] window = new double[AdaptiveFrameSize];

        private int mode = (int)SsbReceiveMode.Natural;
        private int enabled = 1;
        private int activeMode = -1;
        private int inputHead;
        private int inputCount;
        private int overlapHead;
        private int outputHead;
        private int outputCount;
        private int rnNoiseOutputPosition = RnNoiseFrameSize;

        public WaveFormat WaveFormat => source.WaveFormat;

        public SsbReceiveMode Mode
        {
            get => (SsbReceiveMode)Volatile.Read(ref mode);
            set
            {
                if (value < SsbReceiveMode.Original ||
                    value > SsbReceiveMode.RNNoise)
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                Volatile.Write(ref mode, (int)value);
            }
        }

        public bool Enabled
        {
            get => Volatile.Read(ref enabled) != 0;
            set => Volatile.Write(ref enabled, value ? 1 : 0);
        }

        public AdaptiveSsbNoiseFilter AdaptiveFilter => adaptive;

        public SsbReceiveNoiseProcessor(
            ISampleProvider input,
            Func<float[], float> rnNoiseProcessor = null)
        {
            source = input ??
                throw new ArgumentNullException(nameof(input));

            if (input.WaveFormat.SampleRate != SampleRate)
                throw new ArgumentException(
                    "Die Eingangssamplerate muss 48000 Hz betragen.",
                    nameof(input));

            if (input.WaveFormat.Channels != 1)
                throw new ArgumentException(
                    "Es wird ein Mono-Eingangssignal benötigt.",
                    nameof(input));

            adaptive = new AdaptiveSsbNoiseFilter();
            speechCompressor = new SsbSpeechCompressor
            {
                SampleRate = SampleRate,
                ThresholdDb = -30.0,
                Ratio = 2.5,
                MakeupGainDb = 2.0,
                MaximumGainDb = 18.0,
                GainAttackMs = 30.0,
                GainReleaseMs = 120.0,
                PauseReleaseMs = 700.0
            };
            adaptiveMultibandCompressor = new SsbAdaptiveMultibandCompressor
            {
                ThresholdDb = -30.0,
                Ratio = 2.5,
                MakeupGainDb = 2.0,
                MaximumGainDb = 18.0,
                GainAttackMs = 30.0,
                GainReleaseMs = 120.0,
                PauseReleaseMs = 700.0
            };
            rnNoiseProcess = rnNoiseProcessor;

            for (int i = 0; i < AdaptiveFrameSize; i++)
            {
                window[i] = 0.5 -
                    0.5 * Math.Cos(2.0 * Math.PI * i /
                                   (AdaptiveFrameSize - 1));
            }
        }

        public int Read(float[] buffer, int offset, int count)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));

            if (offset < 0 || count < 0 ||
                offset > buffer.Length - count)
            {
                throw new ArgumentOutOfRangeException();
            }

            if (count == 0)
                return 0;

            if (!Enabled)
            {
                ActivateMode(SsbReceiveMode.Original);
                int read = source.Read(buffer, offset, count);
                if (read < count)
                    Array.Clear(buffer, offset + read, count - read);
                return count;
            }

            int written = 0;
            while (written < count)
            {
                SsbReceiveMode currentMode = Mode;
                ActivateMode(currentMode);

                if (currentMode == SsbReceiveMode.Original)
                {
                    int read = source.Read(
                        buffer,
                        offset + written,
                        count - written);

                    if (read == 0)
                    {
                        Array.Clear(
                            buffer,
                            offset + written,
                            count - written);
                        return count;
                    }

                    written += read;
                    continue;
                }

                if (currentMode == SsbReceiveMode.RNNoise)
                {
                    int read = ReadRnNoise(
                        buffer, offset + written, count - written);

                    if (read == 0)
                    {
                        Array.Clear(
                            buffer,
                            offset + written,
                            count - written);
                        return count;
                    }

                    written += read;
                    continue;
                }

                adaptive.Mode = currentMode == SsbReceiveMode.WeakDXClean ||
                    currentMode == SsbReceiveMode.WeakDXEnhanced
                    ? SsbFilterMode.WeakDX
                    : SsbFilterMode.Natural;

                if (outputCount == 0 && !ProcessAdaptiveFrame())
                {
                    Array.Clear(
                        buffer,
                        offset + written,
                        count - written);
                    return count;
                }

                int copy = Math.Min(count - written, outputCount);
                CopyOutput(buffer, offset + written, copy);
                written += copy;
            }

            return written;
        }

        public void Reset()
        {
            adaptive.Reset();
            ClearStreamingState();
            activeMode = -1;
        }

        private int ReadRnNoise(float[] buffer, int offset, int count)
        {
            if (rnNoiseProcess == null)
            {
                throw new InvalidOperationException(
                    "Kein RNNoise-Prozessor angegeben.");
            }

            if (rnNoiseOutputPosition >= RnNoiseFrameSize)
            {
                int received = 0;
                while (received < RnNoiseFrameSize)
                {
                    int read = source.Read(
                        rnNoiseFrame,
                        received,
                        RnNoiseFrameSize - received);

                    if (read == 0)
                    {
                        Array.Clear(
                            rnNoiseFrame,
                            received,
                            RnNoiseFrameSize - received);
                        break;
                    }

                    received += read;
                }

                rnNoiseProcess(rnNoiseFrame);
                rnNoiseOutputPosition = 0;
            }

            int copy = Math.Min(
                count,
                RnNoiseFrameSize - rnNoiseOutputPosition);

            Array.Copy(
                rnNoiseFrame,
                rnNoiseOutputPosition,
                buffer,
                offset,
                copy);

            rnNoiseOutputPosition += copy;
            return copy;
        }

        private bool ProcessAdaptiveFrame()
        {
            while (inputCount < AdaptiveFrameSize)
            {
                int missing = AdaptiveFrameSize - inputCount;
                int read = source.Read(inputScratch, 0, missing);

                if (read == 0)
                    return false;

                for (int i = 0; i < read; i++)
                {
                    int tail = (inputHead + inputCount) %
                        inputFrame.Length;
                    inputFrame[tail] = inputScratch[i];
                    inputCount++;
                }
            }

            for (int i = 0; i < AdaptiveFrameSize; i++)
            {
                adaptiveFrame[i] =
                    inputFrame[(inputHead + i) % inputFrame.Length];
            }

            adaptive.ProcessFrame(adaptiveFrame, adaptiveFrame);

            for (int i = 0; i < AdaptiveFrameSize; i++)
            {
                int position = (overlapHead + i) % OverlapRingSize;
                overlapRing[position] += adaptiveFrame[i];
                normalizationRing[position] += window[i] * window[i];
            }

            int outputStart = (outputHead + outputCount) % outputRing.Length;
            for (int i = 0; i < AdaptiveHopSize; i++)
            {
                int position = (overlapHead + i) % OverlapRingSize;
                double sample = normalizationRing[position] > 1e-10
                    ? overlapRing[position] / normalizationRing[position]
                    : 0.0;

                int tail = (outputStart + i) % outputRing.Length;
                outputRing[tail] = (float)sample;
                outputCount++;
                overlapRing[position] = 0.0;
                normalizationRing[position] = 0.0;
            }

            SsbReceiveMode currentMode = Mode;
            ProcessCompressorHop(
                currentMode == SsbReceiveMode.WeakDXEnhanced,
                outputStart,
                adaptive.SpeechDetected);

            overlapHead = (overlapHead + AdaptiveHopSize) % OverlapRingSize;
            inputHead = (inputHead + AdaptiveHopSize) % inputFrame.Length;
            inputCount -= AdaptiveHopSize;
            return true;
        }

        private void ProcessCompressorHop(
            bool useAdaptiveMultiband,
            int outputStart,
            bool speechDetected)
        {
            int firstPart = Math.Min(
                AdaptiveHopSize,
                outputRing.Length - outputStart);

            if (useAdaptiveMultiband)
            {
                adaptiveMultibandCompressor.Process(
                    outputRing, outputStart, firstPart, speechDetected);
            }
            else
            {
                speechCompressor.Process(
                    outputRing, outputStart, firstPart, speechDetected);
            }

            int secondPart = AdaptiveHopSize - firstPart;
            if (secondPart > 0)
            {
                if (useAdaptiveMultiband)
                {
                    adaptiveMultibandCompressor.Process(
                        outputRing, 0, secondPart, speechDetected);
                }
                else
                {
                    speechCompressor.Process(
                        outputRing, 0, secondPart, speechDetected);
                }
            }
        }

        private void CopyOutput(float[] buffer, int offset, int count)
        {
            int firstPart = Math.Min(count, outputRing.Length - outputHead);
            Array.Copy(outputRing, outputHead, buffer, offset, firstPart);

            int remaining = count - firstPart;
            if (remaining > 0)
                Array.Copy(outputRing, 0, buffer, offset + firstPart, remaining);

            outputHead = (outputHead + count) % outputRing.Length;
            outputCount -= count;
        }

        private void ActivateMode(SsbReceiveMode newMode)
        {
            if (activeMode == (int)newMode)
                return;

            ClearStreamingState();
            adaptive.Reset();
            adaptiveMultibandCompressor.Reset();
            activeMode = (int)newMode;
        }

        private void ClearStreamingState()
        {
            Array.Clear(inputFrame, 0, inputFrame.Length);
            Array.Clear(rnNoiseFrame, 0, rnNoiseFrame.Length);
            Array.Clear(outputRing, 0, outputRing.Length);
            Array.Clear(overlapRing, 0, overlapRing.Length);
            Array.Clear(normalizationRing, 0, normalizationRing.Length);

            inputHead = 0;
            inputCount = 0;
            overlapHead = 0;
            outputHead = 0;
            outputCount = 0;
            rnNoiseOutputPosition = RnNoiseFrameSize;
            speechCompressor.Reset();
            adaptiveMultibandCompressor.Reset();
        }
    }
}

// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.

using System;
using NAudio.Wave;

namespace ShortwaveDSP
{
    /// <summary>
    /// Kontinuierlicher STFT-Audioprovider:
    /// 512 Samples Fenster, 128 Samples Hop, 75 % Überlappung.
    /// Ein- und Ausgang: 48 kHz, Mono, 16-bit PCM.
    /// </summary>
    public sealed class AdaptiveSsbWaveProvider : IWaveProvider
    {
        private const int N = 512;
        private const int Hop = 128;
        private const int RingSize = 2048;

        private readonly IWaveProvider source;
        private readonly AdaptiveSsbNoiseFilter filter;

        private readonly float[] inputRing = new float[8192];
        private int inputHead;
        private int inputCount;

        private readonly float[] frame = new float[N];
        private readonly float[] processed = new float[N];

        private readonly double[] ola = new double[RingSize];
        private readonly double[] norm = new double[RingSize];
        private int olaHead;

        private readonly float[] outputRing = new float[8192];
        private int outputHead;
        private int outputCount;

        private readonly byte[] inputBytes = new byte[N * 2];

        private readonly double[] window = new double[N];

        public WaveFormat WaveFormat => source.WaveFormat;

        public AdaptiveSsbNoiseFilter Filter => filter;

        public AdaptiveSsbWaveProvider(
            IWaveProvider source,
            AdaptiveSsbNoiseFilter filter)
        {
            this.source = source ??
                throw new ArgumentNullException(nameof(source));

            this.filter = filter ??
                throw new ArgumentNullException(nameof(filter));

            if (source.WaveFormat.SampleRate != 48000 ||
                source.WaveFormat.Channels != 1 ||
                source.WaveFormat.BitsPerSample != 16 ||
                source.WaveFormat.Encoding != WaveFormatEncoding.Pcm)
            {
                throw new ArgumentException(
                    "Erwartet werden 48000 Hz, Mono, 16-bit PCM.");
            }

            for (int i = 0; i < N; i++)
            {
                window[i] = 0.5 -
                    0.5 * Math.Cos(2.0 * Math.PI * i / (N - 1));
            }
        }

        public int Read(byte[] buffer, int offset, int count)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));

            int requestedSamples = count / 2;
            int writtenSamples = 0;

            while (writtenSamples < requestedSamples)
            {
                if (outputCount == 0)
                {
                    if (!TryProcessFrame())
                    {
                        // Kein vollständiger neuer Eingabeblock
                        // verfügbar: Audiostream trotzdem bedienen.
                        int remaining = requestedSamples - writtenSamples;

                        Array.Clear(
                            buffer,
                            offset + writtenSamples * 2,
                            remaining * 2);

                        writtenSamples += remaining;
                        break;
                    }
                }

                int dst = offset + writtenSamples * 2;

                float sample = outputRing[outputHead];
                outputHead = (outputHead + 1) % outputRing.Length;
                outputCount--;

                int pcm = (int)Math.Round(
                    Math.Max(-1.0, Math.Min(0.999969, sample)) * 32768.0);

                buffer[dst] = (byte)(pcm & 0xFF);
                buffer[dst + 1] = (byte)((pcm >> 8) & 0xFF);

                writtenSamples++;
            }

            if ((count & 1) != 0)
                buffer[offset + count - 1] = 0;

            return count;
        }

        private bool TryProcessFrame()
        {
            if (!EnsureInput(N))
                return false;

            // 512 Samples aus dem Ringpuffer lesen.
            for (int i = 0; i < N; i++)
                frame[i] = inputRing[(inputHead + i) % inputRing.Length];

            // FFT-basierte Filterung inklusive Analyse- und
            // Synthesefenster.
            filter.ProcessFrame(frame, processed);

            // Overlap-Add: gefilterte Fenster aufsummieren.
            for (int i = 0; i < N; i++)
            {
                int p = (olaHead + i) % RingSize;

                ola[p] += processed[i];
                norm[p] += window[i] * window[i];
            }

            // Die ersten 128 Samples sind vollständig:
            // Kein zukünftiges Fenster kann diese Samples überdecken.
            for (int i = 0; i < Hop; i++)
            {
                int p = (olaHead + i) % RingSize;

                double value = norm[p] > 1e-10
                    ? ola[p] / norm[p]
                    : 0.0;

                int tail = (outputHead + outputCount)
                    % outputRing.Length;

                outputRing[tail] = (float)value;
                outputCount++;

                // Verarbeitete OLA-Samples freigeben.
                ola[p] = 0.0;
                norm[p] = 0.0;
            }

            olaHead = (olaHead + Hop) % RingSize;

            // Eingang um genau einen Hop weiterschieben.
            inputHead = (inputHead + Hop) % inputRing.Length;
            inputCount -= Hop;

            return true;
        }

        private bool EnsureInput(int required)
        {
            while (inputCount < required)
            {
                int missing = required - inputCount;
                int bytesToRead = Math.Min(
                    missing * 2, inputBytes.Length);

                int bytesRead = source.Read(
                    inputBytes, 0, bytesToRead);

                if (bytesRead <= 0)
                    return false;

                bytesRead &= ~1;

                int samplesRead = bytesRead / 2;

                for (int i = 0; i < samplesRead; i++)
                {
                    int b = i * 2;

                    short pcm = (short)(
                        inputBytes[b] |
                        (inputBytes[b + 1] << 8));

                    int tail = (inputHead + inputCount)
                        % inputRing.Length;

                    inputRing[tail] = pcm / 32768.0f;
                    inputCount++;
                }
            }

            return true;
        }
    }
}

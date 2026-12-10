// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.

using System;

namespace ShortwaveDSP
{
    public enum SsbFilterMode
    {
        Natural,
        WeakDX
    }

    /// <summary>
    /// Adaptiver STFT-Rauschfilter für SSB-Empfang.
    ///
    /// SampleRate: 48000 Hz
    /// FrameSize: 512 Samples
    /// Frequenzauflösung: 93.75 Hz
    ///
    /// ProcessFrame erwartet überlappende Frames.
    /// Overlap-Add erfolgt weiterhin im AdaptiveSsbWaveProvider.
    /// </summary>
    public sealed class AdaptiveSsbNoiseFilter
    {
        public const int FrameSize = 512;
        private const int Bins = FrameSize / 2 + 1;
        private const double SampleRate = 48000.0;

        private readonly double[] window = new double[FrameSize];
        private readonly double[] re = new double[FrameSize];
        private readonly double[] im = new double[FrameSize];

        private readonly double[] noise = new double[Bins];
        private readonly double[] gain = new double[Bins];
        private readonly double[] target = new double[Bins];
        private readonly double[] smoothed = new double[Bins];
        private readonly double[] power = new double[Bins];

        private bool initialized;
        private bool speechActive;
        private int hangoverFrames;
        private int mode;

        // Bei 128 Samples Hop entspricht ein Frame ca. 2,67 ms.
        private const int HangoverFrames = 94;

        public SsbFilterMode Mode
        {
            get => (SsbFilterMode)System.Threading.Volatile.Read(ref mode);
            set => System.Threading.Volatile.Write(ref mode, (int)value);
        }

        // Mindestverstärkung innerhalb des Sprachbandes.
        public double NaturalFloor { get; set; } = 0.25;
        public double WeakDxFloor { get; set; } = 0.12;

        // Rauschschätzung während erkannter Sprachpausen.
        public double NoiseFall { get; set; } = 0.12;
        public double NoiseRise { get; set; } = 0.003;

        // Glättung zwischen FFT-Frames.
        public double GainSmoothing { get; set; } = 0.65;

        // Sprachpausenerkennung:
        // Verhältnis Sprachbandenergie / geschätzte Rauschenergie.
        public double NaturalSpeechThreshold { get; set; } = 1.65;
        public double WeakDxSpeechThreshold { get; set; } = 1.25;

        // Stärke des spektralen Rauschabzugs.
        public double NaturalNoiseReduction { get; set; } = 1.0;
        public double WeakDxNoiseReduction { get; set; } = 1.15;

        // Statusinformationen für Anzeige und Debugging.
        public bool SpeechDetected => speechActive;

        public double CurrentNoiseRatio { get; private set; }

        public AdaptiveSsbNoiseFilter()
        {
            for (int i = 0; i < FrameSize; i++)
            {
                window[i] = 0.5 -
                    0.5 * Math.Cos(
                        2.0 * Math.PI * i / (FrameSize - 1));
            }

            for (int k = 0; k < Bins; k++)
                gain[k] = 1.0;
        }

        public void Reset()
        {
            Array.Clear(noise, 0, noise.Length);
            Array.Clear(target, 0, target.Length);
            Array.Clear(power, 0, power.Length);

            for (int k = 0; k < Bins; k++)
                gain[k] = 1.0;

            initialized = false;
            speechActive = false;
            hangoverFrames = 0;
            CurrentNoiseRatio = 1.0;
        }

        public void ProcessFrame(float[] input, float[] output)
        {
            if (input == null || output == null ||
                input.Length < FrameSize ||
                output.Length < FrameSize)
            {
                throw new ArgumentException(
                    "Ein- und Ausgabe müssen mindestens 512 Samples enthalten.");
            }

            // -------------------------------------------------
            // 1. FFT-Analyse
            // -------------------------------------------------

            for (int i = 0; i < FrameSize; i++)
            {
                re[i] = input[i] * window[i];
                im[i] = 0.0;
            }

            FFT(re, im, false);

            double bandPower = 0.0;
            double bandNoise = 0.0;

            for (int k = 0; k < Bins; k++)
            {
                power[k] =
                    re[k] * re[k] +
                    im[k] * im[k];
            }

            // Sprachbandenergie ungefähr 300 bis 2400 Hz.
            for (int k = 3; k <= 26; k++)
            {
                bandPower += power[k];

                if (initialized)
                    bandNoise += noise[k];
            }

            // -------------------------------------------------
            // 2. Initialisierung des Rauschprofils
            // -------------------------------------------------

            if (!initialized)
            {
                for (int k = 0; k < Bins; k++)
                {
                    noise[k] = Math.Max(power[k], 1e-20);
                    gain[k] = 1.0;
                }

                initialized = true;
                bandNoise = bandPower;
            }

            // -------------------------------------------------
            // 3. Sprach-/Pausenerkennung
            // -------------------------------------------------

            CurrentNoiseRatio =
                bandPower / Math.Max(bandNoise, 1e-20);

            double speechThreshold =
                Mode == SsbFilterMode.Natural
                ? NaturalSpeechThreshold
                : WeakDxSpeechThreshold;

            double closeThreshold =
                speechThreshold * 0.72;

            if (CurrentNoiseRatio >= speechThreshold)
            {
                speechActive = true;
                hangoverFrames = HangoverFrames;
            }
            else if (speechActive)
            {
                if (CurrentNoiseRatio >= closeThreshold)
                {
                    hangoverFrames = HangoverFrames;
                }
                else
                {
                    hangoverFrames--;

                    if (hangoverFrames <= 0)
                    {
                        speechActive = false;
                        hangoverFrames = 0;
                    }
                }
            }

            // -------------------------------------------------
            // 4. Rauschprofil nur in Sprachpausen aktualisieren
            // -------------------------------------------------

            if (!speechActive)
            {
                double fall = Clamp(NoiseFall, 0.001, 1.0);
                double rise = Clamp(NoiseRise, 0.00001, 0.1);

                for (int k = 0; k < Bins; k++)
                {
                    double a =
                        power[k] < noise[k] ? fall : rise;

                    noise[k] += a * (power[k] - noise[k]);
                    noise[k] = Math.Max(noise[k], 1e-20);
                }
            }

            // -------------------------------------------------
            // 5. Parameter der Rauschunterdrückung
            // -------------------------------------------------

            bool weakDx = Mode == SsbFilterMode.WeakDX;

            double floor = weakDx
                ? Clamp(WeakDxFloor, 0.01, 1.0)
                : Clamp(NaturalFloor, 0.05, 1.0);

            double reduction = weakDx
                ? Clamp(WeakDxNoiseReduction, 0.1, 3.0)
                : Clamp(NaturalNoiseReduction, 0.1, 3.0);

            double smoothing =
                Clamp(GainSmoothing, 0.0, 0.99);

            // -------------------------------------------------
            // 6. Spektrale Rauschunterdrückung
            // -------------------------------------------------

            for (int k = 0; k < Bins; k++)
            {
                double frequency =
                    k * SampleRate / FrameSize;

                double bandWeight =
                    GetBandWeight(frequency);

                double p = power[k];

                double g;

                if (bandWeight <= 0.001)
                {
                    g = 0.005;
                }
                else
                {
                    // Spektraler Rauschabzug.
                    double remaining =
                        Math.Max(0.0, p - reduction * noise[k]);

                    // Leistungsquotient in Amplitudenverstärkung
                    // umrechnen.
                    double calculatedGain =
                        Math.Sqrt(remaining / (p + 1e-20));

                    g = Clamp(calculatedGain, floor, 1.0);
                }

                // Sprachbandbegrenzung mit weichen Übergängen.
                target[k] = g * bandWeight;
            }

            // -------------------------------------------------
            // 7. Frequenzglättung
            // -------------------------------------------------

            smoothed[0] = target[0];
            smoothed[Bins - 1] = target[Bins - 1];

            for (int k = 1; k < Bins - 1; k++)
            {
                smoothed[k] =
                    0.25 * target[k - 1] +
                    0.50 * target[k] +
                    0.25 * target[k + 1];
            }

            // -------------------------------------------------
            // 8. Verstärkung und konjugierte Symmetrie
            // -------------------------------------------------

            for (int k = 0; k < Bins; k++)
            {
                gain[k] =
                    smoothing * gain[k] +
                    (1.0 - smoothing) * smoothed[k];

                re[k] *= gain[k];
                im[k] *= gain[k];

                if (k > 0 && k < FrameSize / 2)
                {
                    re[FrameSize - k] = re[k];
                    im[FrameSize - k] = -im[k];
                }
            }

            im[0] = 0.0;
            im[FrameSize / 2] = 0.0;

            // -------------------------------------------------
            // 9. Inverse FFT
            // -------------------------------------------------

            FFT(re, im, true);

            // Synthesefenster für Overlap-Add.
            for (int i = 0; i < FrameSize; i++)
                output[i] = (float)(re[i] * window[i]);
        }

        /// <summary>
        /// Weiche Begrenzung des Sprachbandes.
        /// Übergänge vermeiden harte Filterkanten.
        /// </summary>
        private static double GetBandWeight(double frequency)
        {
            // Unterhalb 220 Hz stark unterdrücken.
            if (frequency < 220.0)
                return 0.005;

            // 220 bis 320 Hz anheben.
            if (frequency < 320.0)
                return (frequency - 220.0) / 100.0;

            // Nutzband.
            if (frequency <= 2200.0)
                return 1.0;

            // 2200 bis 2600 Hz absenken.
            if (frequency < 2600.0)
                return 1.0 -
                    (frequency - 2200.0) / 400.0;

            // Oberhalb 2600 Hz stark unterdrücken.
            return 0.005;
        }

        private static double Clamp(
            double value,
            double min,
            double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private static void FFT(
            double[] re,
            double[] im,
            bool inverse)
        {
            int n = re.Length;

            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;

                while ((j & bit) != 0)
                {
                    j ^= bit;
                    bit >>= 1;
                }

                j ^= bit;

                if (i < j)
                {
                    double t = re[i];
                    re[i] = re[j];
                    re[j] = t;

                    t = im[i];
                    im[i] = im[j];
                    im[j] = t;
                }
            }

            for (int len = 2; len <= n; len <<= 1)
            {
                double angle = 2.0 * Math.PI / len *
                    (inverse ? 1.0 : -1.0);

                double wr0 = Math.Cos(angle);
                double wi0 = Math.Sin(angle);

                for (int i = 0; i < n; i += len)
                {
                    double wr = 1.0;
                    double wi = 0.0;

                    for (int j = 0; j < len / 2; j++)
                    {
                        int u = i + j;
                        int v = u + len / 2;

                        double vr =
                            re[v] * wr - im[v] * wi;

                        double vi =
                            re[v] * wi + im[v] * wr;

                        re[v] = re[u] - vr;
                        im[v] = im[u] - vi;

                        re[u] += vr;
                        im[u] += vi;

                        double nextWr =
                            wr * wr0 - wi * wi0;

                        double nextWi =
                            wr * wi0 + wi * wr0;

                        wr = nextWr;
                        wi = nextWi;
                    }
                }
            }

            if (inverse)
            {
                for (int i = 0; i < n; i++)
                {
                    re[i] /= n;
                    im[i] /= n;
                }
            }
        }
    }
}

// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.

using System;

namespace ShortwaveDSP
{
    /// <summary>
    /// Four-band speech compressor with a slowly learned speech-band profile.
    /// </summary>
    public sealed class SsbAdaptiveMultibandCompressor
    {
        private const int BandCount = 4;
        private const double SampleRate = 48000.0;
        private const double ProfileLearningSeconds = 4.0;
        private const double ProfileWarmupSeconds = 0.75;
        private const double ProfileCorrectionStrength = 0.25;

        private readonly Crossover lowCrossover = new Crossover(350.0);
        private readonly Crossover midCrossover = new Crossover(1000.0);
        private readonly Crossover highCrossover = new Crossover(2500.0);
        private readonly Crossover lowBandMidAlignment = new Crossover(1000.0);
        private readonly Crossover lowBandHighAlignment = new Crossover(2500.0);
        private readonly Crossover midBandHighAlignment = new Crossover(2500.0);
        private readonly double[] bands = new double[BandCount];
        private readonly double[] envelopes = new double[BandCount];
        private readonly double[] profilesDb = new double[BandCount];
        private readonly double[] gains = { 1.0, 1.0, 1.0, 1.0 };

        private bool profileInitialized;
        private long speechSampleCount;

        public double ThresholdDb { get; set; } = -30.0;
        public double Ratio { get; set; } = 2.5;
        public double MakeupGainDb { get; set; } = 2.0;
        public double MaximumGainDb { get; set; } = 18.0;
        public double MinimumGainDb { get; set; } = -12.0;
        public double EnvelopeAttackMs { get; set; } = 8.0;
        public double EnvelopeReleaseMs { get; set; } = 250.0;
        public double GainAttackMs { get; set; } = 30.0;
        public double GainReleaseMs { get; set; } = 120.0;
        public double PauseReleaseMs { get; set; } = 700.0;
        public double OutputCeilingDb { get; set; } = -1.0;

        public double CurrentGainDb { get; private set; }
        public bool ProfileReady =>
            profileInitialized &&
            speechSampleCount >= SampleRate * ProfileWarmupSeconds;

        public void Reset()
        {
            lowCrossover.Reset();
            midCrossover.Reset();
            highCrossover.Reset();
            lowBandMidAlignment.Reset();
            lowBandHighAlignment.Reset();
            midBandHighAlignment.Reset();
            Array.Clear(envelopes, 0, envelopes.Length);
            Array.Clear(profilesDb, 0, profilesDb.Length);
            for (int i = 0; i < gains.Length; i++)
                gains[i] = 1.0;

            profileInitialized = false;
            speechSampleCount = 0;
            CurrentGainDb = 0.0;
        }

        public void Process(
            float[] buffer,
            int offset,
            int count,
            bool speechDetected)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || count < 0 || offset > buffer.Length - count)
                throw new ArgumentOutOfRangeException();

            double envelopeAttack = Coefficient(EnvelopeAttackMs);
            double envelopeRelease = Coefficient(EnvelopeReleaseMs);
            double gainAttack = Coefficient(GainAttackMs);
            double gainRelease = Coefficient(GainReleaseMs);
            double pauseRelease = Coefficient(PauseReleaseMs);
            double profileLearning = 1.0 -
                Math.Exp(-1.0 / (SampleRate * ProfileLearningSeconds));

            double ratio = Math.Max(1.0, Ratio);
            double threshold = ThresholdDb;
            double makeup = MakeupGainDb;
            double minimumGain = DbToLinear(MinimumGainDb);
            double maximumGain = DbToLinear(MaximumGainDb);
            double outputCeiling = DbToLinear(OutputCeilingDb);

            for (int i = offset; i < offset + count; i++)
            {
                double input = buffer[i];
                double low = lowCrossover.SplitLow(input);
                double high = lowCrossover.High;
                double lowMid = midCrossover.SplitLow(high);
                double highMid = midCrossover.High;
                double presence = highCrossover.SplitLow(highMid);
                double highFrequency = highCrossover.High;

                bands[0] = lowBandHighAlignment.ProcessAllPass(
                    lowBandMidAlignment.ProcessAllPass(low));
                bands[1] = midBandHighAlignment.ProcessAllPass(lowMid);
                bands[2] = presence;
                bands[3] = highFrequency;
                double profileMeanDb = 0.0;

                for (int band = 0; band < BandCount; band++)
                {
                    double magnitude = Math.Abs(bands[band]);
                    double coefficient = magnitude > envelopes[band]
                        ? envelopeAttack
                        : envelopeRelease;
                    envelopes[band] =
                        coefficient * envelopes[band] +
                        (1.0 - coefficient) * magnitude;
                }

                if (speechDetected)
                {
                    speechSampleCount++;
                    if (!profileInitialized)
                    {
                        for (int band = 0; band < BandCount; band++)
                        {
                            profilesDb[band] = LinearToDb(
                                Math.Max(envelopes[band], 1e-8));
                        }

                        profileInitialized = true;
                    }
                    else
                    {
                        for (int band = 0; band < BandCount; band++)
                        {
                            double bandDb = LinearToDb(
                                Math.Max(envelopes[band], 1e-8));
                            profilesDb[band] += profileLearning *
                                (bandDb - profilesDb[band]);
                        }
                    }
                }

                for (int band = 0; band < BandCount; band++)
                    profileMeanDb += profilesDb[band];
                profileMeanDb /= BandCount;

                double output = 0.0;
                for (int band = 0; band < BandCount; band++)
                {
                    double wantedGain;
                    if (speechDetected)
                    {
                        double levelDb = LinearToDb(
                            Math.Max(envelopes[band], 1e-12));
                        double compressionDb = levelDb > threshold
                            ? -(levelDb - threshold) *
                                (1.0 - 1.0 / ratio)
                            : 0.0;
                        double profileCorrectionDb =
                            GetProfileCorrectionDb(
                                band,
                                profileMeanDb,
                                profilesDb[band]);

                        double wantedGainDb =
                            compressionDb + makeup + profileCorrectionDb;
                        wantedGain = Clamp(
                            DbToLinear(wantedGainDb),
                            minimumGain,
                            maximumGain);
                    }
                    else
                    {
                        wantedGain = 1.0;
                    }

                    double gainCoefficient = wantedGain < gains[band]
                        ? gainAttack
                        : speechDetected ? gainRelease : pauseRelease;
                    gains[band] =
                        gainCoefficient * gains[band] +
                        (1.0 - gainCoefficient) * wantedGain;
                    output += bands[band] * gains[band];
                }

                if (Math.Abs(output) > outputCeiling)
                    output = Math.Sign(output) * outputCeiling;

                buffer[i] = (float)output;
            }

            double averageGain = 0.0;
            for (int band = 0; band < BandCount; band++)
                averageGain += gains[band];
            CurrentGainDb = LinearToDb(averageGain / BandCount);
        }

        private static double Coefficient(double milliseconds)
        {
            double time = Math.Max(0.1, milliseconds) / 1000.0;
            return Math.Exp(-1.0 / (SampleRate * time));
        }

        private static double DbToLinear(double db)
        {
            return Math.Pow(10.0, db / 20.0);
        }

        private static double LinearToDb(double value)
        {
            return 20.0 * Math.Log10(Math.Max(value, 1e-12));
        }

        private static double Clamp(double value, double minimum, double maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private double GetProfileCorrectionDb(
            int band,
            double profileMeanDb,
            double bandProfileDb)
        {
            if (!ProfileReady)
                return 0.0;

            double correction =
                (profileMeanDb - bandProfileDb) *
                ProfileCorrectionStrength;

            switch (band)
            {
                case 0:
                    return Clamp(correction, -3.0, 0.0);
                case 1:
                    return Clamp(correction, -2.0, 0.0);
                case 2:
                default:
                    return 0.0;
            }
        }

        private sealed class Crossover
        {
            private readonly Biquad lowFirst;
            private readonly Biquad lowSecond;
            private readonly Biquad highFirst;
            private readonly Biquad highSecond;

            public double High { get; private set; }

            public Crossover(double frequency)
            {
                lowFirst = new Biquad(frequency, false);
                lowSecond = new Biquad(frequency, false);
                highFirst = new Biquad(frequency, true);
                highSecond = new Biquad(frequency, true);
            }

            public double SplitLow(double input)
            {
                double low = lowSecond.Process(lowFirst.Process(input));
                High = highSecond.Process(highFirst.Process(input));
                return low;
            }

            public double ProcessAllPass(double input)
            {
                return SplitLow(input) + High;
            }

            public void Reset()
            {
                lowFirst.Reset();
                lowSecond.Reset();
                highFirst.Reset();
                highSecond.Reset();
                High = 0.0;
            }
        }

        private sealed class Biquad
        {
            private readonly double b0;
            private readonly double b1;
            private readonly double b2;
            private readonly double a1;
            private readonly double a2;
            private double x1;
            private double x2;
            private double y1;
            private double y2;

            public Biquad(double frequency, bool highPass)
            {
                double omega = 2.0 * Math.PI * frequency / SampleRate;
                double cosine = Math.Cos(omega);
                double alpha = Math.Sin(omega) / Math.Sqrt(2.0);
                double a0 = 1.0 + alpha;

                if (highPass)
                {
                    b0 = (1.0 + cosine) / (2.0 * a0);
                    b1 = -(1.0 + cosine) / a0;
                    b2 = b0;
                }
                else
                {
                    b0 = (1.0 - cosine) / (2.0 * a0);
                    b1 = (1.0 - cosine) / a0;
                    b2 = b0;
                }

                a1 = -2.0 * cosine / a0;
                a2 = (1.0 - alpha) / a0;
            }

            public double Process(double input)
            {
                double output =
                    b0 * input + b1 * x1 + b2 * x2 -
                    a1 * y1 - a2 * y2;
                x2 = x1;
                x1 = input;
                y2 = y1;
                y1 = output;
                return output;
            }

            public void Reset()
            {
                x1 = 0.0;
                x2 = 0.0;
                y1 = 0.0;
                y2 = 0.0;
            }
        }
    }
}

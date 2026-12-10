
// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.

using System;

namespace ShortwaveDSP
{
    public sealed class SsbVoiceCompressor
    {
        public double ThresholdDb { get; set; } = -35.0;
        public double Ratio { get; set; } = 2.5;
        public double MakeupGainDb { get; set; } = 6.0;

        public double AttackMs { get; set; } = 15.0;
        public double ReleaseMs { get; set; } = 180.0;

        public double MaximumGainDb { get; set; } = 12.0;
        public double LimiterDb { get; set; } = -1.0;

        public double SampleRate { get; set; } = 48000.0;

        private double envelope;
        private double currentGain = 1.0;

        public void Reset()
        {
            envelope = 0.0;
            currentGain = 1.0;
        }

        public void Process(float[] buffer, int offset, int count)
        {
            Process(buffer, offset, count, true);
        }

        public void Process(
            float[] buffer,
            int offset,
            int count,
            bool speechDetected)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));

            if (offset < 0 || count < 0 ||
                offset > buffer.Length - count)
            {
                throw new ArgumentOutOfRangeException();
            }

            double attack = Math.Exp(
                -1.0 / (Math.Max(1.0, SampleRate) *
                        Math.Max(0.1, AttackMs) / 1000.0));

            double release = Math.Exp(
                -1.0 / (Math.Max(1.0, SampleRate) *
                        Math.Max(0.1, ReleaseMs) / 1000.0));

            double threshold = DbToLinear(ThresholdDb);
            double makeup = DbToLinear(MakeupGainDb);
            double maxGain = DbToLinear(MaximumGainDb);
            double limiter = DbToLinear(LimiterDb);

            double ratio = Math.Max(1.0, Ratio);

            for (int i = 0; i < count; i++)
            {
                double input = buffer[offset + i];
                double level = Math.Abs(input);

                // Hüllkurve
                double coefficient =
                    level > envelope ? attack : release;

                envelope =
                    coefficient * envelope +
                    (1.0 - coefficient) * level;

                double wantedGain;
                if (speechDetected)
                {
                    // Speech-controlled compression and make-up gain are
                    // active only while the adaptive filter detects speech.
                    double envelopeDb =
                        20.0 * Math.Log10(
                            Math.Max(envelope, 1e-12));

                    double gainDb = 0.0;
                    if (envelopeDb > ThresholdDb)
                    {
                        double reduction =
                            (envelopeDb - ThresholdDb) *
                            (1.0 - 1.0 / ratio);

                        gainDb = -reduction;
                    }

                    wantedGain = Math.Min(
                        DbToLinear(gainDb) * makeup,
                        maxGain);
                }
                else
                {
                    // Return to unity during pauses instead of amplifying
                    // the receiver noise between speech segments.
                    wantedGain = 1.0;
                }

                double gainCoefficient =
                    wantedGain < currentGain
                    ? attack
                    : release;

                currentGain =
                    gainCoefficient * currentGain +
                    (1.0 - gainCoefficient) * wantedGain;

                double output = input * currentGain;

                // Ausgangs-Limiter
                output = Math.Max(
                    -limiter,
                    Math.Min(limiter, output));

                buffer[offset + i] = (float)output;
            }
        }

        private static double DbToLinear(double db)
        {
            return Math.Pow(10.0, db / 20.0);
        }
    }
}

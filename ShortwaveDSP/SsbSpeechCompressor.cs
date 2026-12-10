
// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.


using System;

namespace ShortwaveDSP
{
    /// <summary>
    /// Sprachgesteuerter Kompressor / AGC fuer SSB-Empfang.
    /// Wird hinter dem adaptiven Rauschfilter auf das fertige
    /// Audio-Signal angewendet.
    /// </summary>
    public sealed class SsbSpeechCompressor
    {
        // Zielpegel, ab dem die Kompression einsetzt
        public double ThresholdDb { get; set; } = -30.0;

        // Kompressionsverhaeltnis
        public double Ratio { get; set; } = 2.5;

        // Zusaetzliche Grundverstaerkung
        public double MakeupGainDb { get; set; } = 2.0;

        // Maximale Gesamtverstaerkung
        public double MaximumGainDb { get; set; } = 18.0;

        // Maximale Absenkung
        public double MinimumGainDb { get; set; } = -12.0;

        // Huellkurven-Zeitkonstanten
        public double EnvelopeAttackMs { get; set; } = 8.0;
        public double EnvelopeReleaseMs { get; set; } = 250.0;

        // Reaktion der Verstaerkung
        public double GainAttackMs { get; set; } = 30.0;
        public double GainReleaseMs { get; set; } = 120.0;

        // Rueckkehr zur Normalverstaerkung in Sprechpausen
        public double PauseReleaseMs { get; set; } = 700.0;

        // Ausgangsbegrenzung
        public double OutputCeilingDb { get; set; } = -1.0;

        public double SampleRate { get; set; } = 48000.0;

        private double envelope;
        private double currentGain = 1.0;

        public double CurrentGainDb =>
            20.0 * Math.Log10(Math.Max(currentGain, 1e-12));

        public void Reset()
        {
            envelope = 0.0;
            currentGain = 1.0;
        }

        /// <summary>
        /// Verarbeitet einen Audioblock.
        /// speechDetected wird vom AdaptiveSsbNoiseFilter geliefert.
        /// </summary>
        public void Process(
            float[] buffer,
            int offset,
            int count,
            bool speechDetected)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));

            if (offset < 0 || count < 0 ||
                offset + count > buffer.Length)
                throw new ArgumentOutOfRangeException();

            double sr = Math.Max(1.0, SampleRate);

            double envAttack = Coefficient(EnvelopeAttackMs, sr);
            double envRelease = Coefficient(EnvelopeReleaseMs, sr);

            double gainAttack = Coefficient(GainAttackMs, sr);
            double gainRelease = Coefficient(GainReleaseMs, sr);
            double pauseRelease = Coefficient(PauseReleaseMs, sr);

            double ratio = Math.Max(1.0, Ratio);
            double threshold = ThresholdDb;
            double makeup = MakeupGainDb;

            double maxGain = DbToLinear(MaximumGainDb);
            double minGain = DbToLinear(MinimumGainDb);
            double ceiling = DbToLinear(OutputCeilingDb);

            for (int i = offset; i < offset + count; i++)
            {
                double input = buffer[i];
                double level = Math.Abs(input);

                if (speechDetected)
                {
                    // Huellkurve des Sprachsignals
                    double envCoeff =
                        level > envelope ? envAttack : envRelease;

                    envelope =
                        envCoeff * envelope +
                        (1.0 - envCoeff) * level;

                    double levelDb =
                        20.0 * Math.Log10(Math.Max(envelope, 1e-12));

                    double gainDb;

                    if (levelDb < threshold)
                    {
                        // Aufwaertskompression:
                        // Leise Sprache wird angehoben.
                        gainDb =
                            (threshold - levelDb) *
                            (1.0 - 1.0 / ratio);
                    }
                    else
                    {
                        // Abwaertskompression:
                        // Laute Sprache wird reduziert.
                        gainDb =
                            -(levelDb - threshold) *
                            (1.0 - 1.0 / ratio);
                    }

                    gainDb += makeup;

                    double wantedGain = DbToLinear(gainDb);

                    wantedGain = Math.Max(
                        minGain,
                        Math.Min(maxGain, wantedGain));

                    // Bei benoetigter Verstaerkungsabsenkung
                    // schneller reagieren als beim Anheben.
                    double gainCoeff =
                        wantedGain < currentGain
                            ? gainAttack
                            : gainRelease;

                    currentGain =
                        gainCoeff * currentGain +
                        (1.0 - gainCoeff) * wantedGain;
                }
                else
                {
                    // In Sprechpausen keine neue Regelung anhand
                    // des Rauschpegels. Langsam auf 0 dB zurueck.
                    currentGain =
                        pauseRelease * currentGain +
                        (1.0 - pauseRelease);
                }

                double output = input * currentGain;

                // Schutz vor Uebersteuerung.
                if (Math.Abs(output) > ceiling)
                {
                    output = Math.Sign(output) * ceiling;

                    // Verstaerkung bei Spitzen sofort reduzieren.
                    if (level > 0.0)
                        currentGain = Math.Min(
                            currentGain,
                            ceiling / level);
                }

                buffer[i] = (float)output;
            }
        }

        private static double Coefficient(
            double milliseconds,
            double sampleRate)
        {
            double time = Math.Max(0.1, milliseconds) / 1000.0;

            return Math.Exp(-1.0 / (sampleRate * time));
        }

        private static double DbToLinear(double db)
        {
            return Math.Pow(10.0, db / 20.0);
        }
    }
}

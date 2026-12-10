// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.


using System;
using System.Threading;
using RNNoise.NET;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace ShortwaveDSP
{
    public sealed class SsbAudioEngine : IDisposable
    {
        private WaveInEvent capture;
        private WaveOutEvent playback;
        private BufferedWaveProvider inputBuffer;
        private SsbReceiveNoiseProcessor processor;
        private Denoiser rnNoise;
        private SsbReceiveMode mode = SsbReceiveMode.Natural;
        private long capturedBytes;
        private int inputLevelDbTenths = -900;
        private string lastError;

        public bool IsRunning { get; private set; }

        public long CapturedBytes => Interlocked.Read(ref capturedBytes);

        public double InputLevelDb =>
            Volatile.Read(ref inputLevelDbTenths) / 10.0;

        public string LastError => Volatile.Read(ref lastError);

        public event Action<string> ErrorOccurred;

        public SsbReceiveMode Mode
        {
            get => mode;
            set
            {
                mode = value;
                if (processor != null)
                    processor.Mode = value;
            }
        }

        public void Start(int inputDeviceNumber, int outputDeviceNumber)
        {
            if (IsRunning)
                return;

            try
            {
                var format = new WaveFormat(48000, 16, 1);
                inputBuffer = new BufferedWaveProvider(format)
                {
                    BufferDuration = TimeSpan.FromSeconds(2),
                    DiscardOnBufferOverflow = true,
                    ReadFully = true
                };
                Interlocked.Exchange(ref capturedBytes, 0);
                Volatile.Write(ref inputLevelDbTenths, -900);
                Volatile.Write(ref lastError, null);

                rnNoise = new Denoiser();
                processor = new SsbReceiveNoiseProcessor(
                    inputBuffer.ToSampleProvider(),
                    frame => rnNoise.Denoise(frame.AsSpan(), false));
                processor.Mode = mode;

                var outputProvider = new SampleToWaveProvider16(processor);
                capture = new WaveInEvent
                {
                    DeviceNumber = inputDeviceNumber,
                    WaveFormat = format,
                    BufferMilliseconds = 20,
                    NumberOfBuffers = 3
                };
                capture.DataAvailable += OnDataAvailable;
                capture.RecordingStopped += OnRecordingStopped;

                playback = new WaveOutEvent
                {
                    DeviceNumber = outputDeviceNumber,
                    DesiredLatency = 100,
                    NumberOfBuffers = 3
                };
                playback.PlaybackStopped += OnPlaybackStopped;
                playback.Init(outputProvider);

                capture.StartRecording();
                playback.Play();
                IsRunning = true;
            }
            catch
            {
                Stop();
                throw;
            }
        }


        private void OnDataAvailable(
            object sender, WaveInEventArgs e)
        {
            if (inputBuffer == null || e.BytesRecorded <= 0)
                return;

            int peak = 0;
            for (int i = 0; i + 1 < e.BytesRecorded; i += 2)
            {
                int sample = (short)(e.Buffer[i] | (e.Buffer[i + 1] << 8));
                peak = Math.Max(peak, Math.Abs(sample));
            }

            inputBuffer.AddSamples(
                e.Buffer, 0, e.BytesRecorded);
            Interlocked.Add(ref capturedBytes, e.BytesRecorded);

            int levelDbTenths = peak == 0
                ? -900
                : (int)(200.0 * Math.Log10(peak / 32768.0));

            Volatile.Write(ref inputLevelDbTenths, levelDbTenths);
        }

        private void OnRecordingStopped(
            object sender,
            StoppedEventArgs e)
        {
            if (e.Exception != null)
                ReportError("Audioeingang: " + e.Exception.Message);
        }

        private void OnPlaybackStopped(
            object sender,
            StoppedEventArgs e)
        {
            if (e.Exception != null)
                ReportError("Audioausgang: " + e.Exception.Message);
        }

        private void ReportError(string message)
        {
            Volatile.Write(ref lastError, message);
            var handler = ErrorOccurred;
            if (handler != null)
                handler(message);
        }

        public void Stop()
        {
            if (capture != null)
            {
                capture.DataAvailable -= OnDataAvailable;
                capture.RecordingStopped -= OnRecordingStopped;

                try { capture.StopRecording(); }
                catch { }

                capture.Dispose();
                capture = null;
            }

            if (playback != null)
            {
                playback.PlaybackStopped -= OnPlaybackStopped;
                playback.Stop();
                playback.Dispose();
                playback = null;
            }

            inputBuffer = null;
            processor = null;

            if (rnNoise != null)
            {
                rnNoise.Dispose();
                rnNoise = null;
            }

            IsRunning = false;
        }

        public void Dispose()
        {
            Stop();
        }
    }
}

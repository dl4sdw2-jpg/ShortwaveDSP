// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace ShortwaveDSP
{
    internal enum AppLanguage
    {
        German,
        English,
        Spanish
    }

    internal sealed class AppStrings
    {
        private readonly Dictionary<string, string> values;

        private AppStrings(Dictionary<string, string> values)
        {
            this.values = values;
        }

        public string this[string key]
        {
            get
            {
                string value;
                return values.TryGetValue(key, out value) ? value : key;
            }
        }

        public static AppStrings German { get; } = Create(
            "Deutsch", "Echtzeit-Audioverarbeitung für Kurzwellenempfang",
            "Aktualisieren", "Eingang:", "Ausgang:", "Empfangsverarbeitung",
            "Betriebsart", "Audioeingangspegel", "Start", "Stop",
            "Audiostream gestoppt", "Warte auf Audioeingang",
            "Keine Audioeingangs- oder -ausgabegeräte gefunden",
            "Keine Audiopakete – Eingabegerät prüfen",
            "Eingang liefert keine neuen Pakete",
            "Eingang aktiv – kein Signalpegel", "Audioeingang aktiv",
            "Bitte stoppe zuerst den Audiostream.",
            "Bitte wähle einen Audioeingang und -ausgang.",
            "Audio konnte nicht gestartet werden:\n",
            "Sprache", "Natürlich");

        public static AppStrings English { get; } = Create(
            "English", "Real-time audio processing for shortwave reception",
            "Refresh", "Input:", "Output:", "Receive processing",
            "Mode", "Audio input level", "Start", "Stop",
            "Audio stream stopped", "Waiting for audio input",
            "No audio input or output devices found",
            "No audio packets - check the input device",
            "Input is providing no new packets",
            "Input active - no signal level", "Audio input active",
            "Please stop the audio stream first.",
            "Please select an audio input and output.",
            "Could not start audio:\n",
            "Language", "Natural");

        public static AppStrings Spanish { get; } = Create(
            "Español", "Procesamiento de audio en tiempo real para recepción de onda corta",
            "Actualizar", "Entrada:", "Salida:", "Procesamiento de recepción",
            "Modo", "Nivel de entrada de audio", "Iniciar", "Detener",
            "Transmisión de audio detenida", "Esperando entrada de audio",
            "No se encontraron dispositivos de entrada o salida de audio",
            "No hay paquetes de audio - revise el dispositivo de entrada",
            "La entrada no proporciona paquetes nuevos",
            "Entrada activa - sin nivel de señal", "Entrada de audio activa",
            "Detenga primero la transmisión de audio.",
            "Seleccione una entrada y salida de audio.",
            "No se pudo iniciar el audio:\n",
            "Idioma", "Natural");

        private static AppStrings Create(
            string languageName,
            string subtitle,
            string refresh,
            string input,
            string output,
            string processing,
            string mode,
            string meter,
            string start,
            string stop,
            string stopped,
            string waiting,
            string noDevices,
            string noPackets,
            string noNewPackets,
            string noSignal,
            string active,
            string stopFirst,
            string selectDevices,
            string startError,
            string language,
            string natural)
        {
            return new AppStrings(new Dictionary<string, string>
            {
                { "LanguageName", languageName },
                { "Subtitle", subtitle },
                { "Refresh", refresh },
                { "Input", input },
                { "Output", output },
                { "Processing", processing },
                { "Mode", mode },
                { "Meter", meter },
                { "Start", start },
                { "Stop", stop },
                { "Stopped", stopped },
                { "Waiting", waiting },
                { "NoDevices", noDevices },
                { "NoPackets", noPackets },
                { "NoNewPackets", noNewPackets },
                { "NoSignal", noSignal },
                { "Active", active },
                { "StopFirst", stopFirst },
                { "SelectDevices", selectDevices },
                { "StartError", startError },
                { "Language", language },
                { "Natural", natural }
            });
        }

        public static AppLanguage DetectLanguage()
        {
            string twoLetter = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (twoLetter == "de")
                return AppLanguage.German;
            if (twoLetter == "es")
                return AppLanguage.Spanish;
            return AppLanguage.English;
        }

        public static AppStrings ForLanguage(AppLanguage language)
        {
            switch (language)
            {
                case AppLanguage.German:
                    return German;
                case AppLanguage.Spanish:
                    return Spanish;
                default:
                    return English;
            }
        }
    }
}

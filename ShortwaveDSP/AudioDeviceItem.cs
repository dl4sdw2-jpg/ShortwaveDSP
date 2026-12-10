// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.

namespace ShortwaveDSP
{
    public sealed class AudioDeviceItem
    {
        public AudioDeviceItem(int deviceNumber, string name)
        {
            DeviceNumber = deviceNumber;
            Name = name;
        }

        public int DeviceNumber { get; private set; }

        public string Name { get; private set; }

        public override string ToString()
        {
            return Name;
        }
    }
}

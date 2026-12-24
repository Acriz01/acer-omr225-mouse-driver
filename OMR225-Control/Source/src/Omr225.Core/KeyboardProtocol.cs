using System;
using System.Collections.Generic;
using System.Globalization;

namespace Omr225.Core
{
    public static class KeyboardProtocol
    {
        // Windows virtual keys mapped to the USB HID Keyboard/Keypad page.
        private static readonly Dictionary<int, byte> Keys = new Dictionary<int, byte>
        {
            { 0x08, 0x2a }, { 0x09, 0x2b }, { 0x0d, 0x28 }, { 0x13, 0x48 },
            { 0x14, 0x39 }, { 0x1b, 0x29 }, { 0x20, 0x2c }, { 0x21, 0x4b },
            { 0x22, 0x4e }, { 0x23, 0x4d }, { 0x24, 0x4a }, { 0x25, 0x50 },
            { 0x26, 0x52 }, { 0x27, 0x4f }, { 0x28, 0x51 }, { 0x2c, 0x46 },
            { 0x2d, 0x49 }, { 0x2e, 0x4c }, { 0x90, 0x53 }, { 0x91, 0x47 },
            // Numeric keypad * + - . / and the application (menu) key.
            { 0x6a, 0x55 }, { 0x6b, 0x57 }, { 0x6d, 0x56 }, { 0x6e, 0x63 },
            { 0x6f, 0x54 }, { 0x5d, 0x65 },
            { 0xba, 0x33 }, { 0xbb, 0x2e }, { 0xbc, 0x36 }, { 0xbd, 0x2d },
            { 0xbe, 0x37 }, { 0xbf, 0x38 }, { 0xc0, 0x35 }, { 0xdb, 0x2f },
            { 0xdc, 0x31 }, { 0xdd, 0x30 }, { 0xde, 0x34 }, { 0xe2, 0x64 }
        };

        public static bool TryGetUsage(int virtualKey, out byte usage)
        {
            if (virtualKey >= 0x41 && virtualKey <= 0x5a) usage = (byte)(virtualKey - 0x41 + 0x04);
            else if (virtualKey >= 0x31 && virtualKey <= 0x39) usage = (byte)(virtualKey - 0x31 + 0x1e);
            else if (virtualKey == 0x30) usage = 0x27;
            else if (virtualKey >= 0x70 && virtualKey <= 0x7b) usage = (byte)(virtualKey - 0x70 + 0x3a);
            else if (virtualKey >= 0x7c && virtualKey <= 0x87) usage = (byte)(virtualKey - 0x7c + 0x68);
            else if (virtualKey >= 0x61 && virtualKey <= 0x69) usage = (byte)(virtualKey - 0x61 + 0x59);
            else if (virtualKey == 0x60) usage = 0x62;
            else return Keys.TryGetValue(virtualKey, out usage);
            return true;
        }

        public static bool IsSupportedUsage(byte usage)
        {
            return (usage >= 0x04 && usage <= 0x27) || (usage >= 0x3a && usage <= 0x45)
                || (usage >= 0x68 && usage <= 0x73) || (usage >= 0x59 && usage <= 0x62)
                || Keys.ContainsValue(usage);
        }

        public static string Encode(byte modifiers, byte usage)
        {
            if (!IsSupportedUsage(usage)) throw new ArgumentOutOfRangeException("usage");
            // OEM Office presets use type 70, HID modifier mask, keyboard usage.
            return "70" + modifiers.ToString("X2") + usage.ToString("X2");
        }

        public static bool IsShortcutAction(string value)
        {
            uint bytes;
            return value != null && value.Length == 6 &&
                uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out bytes)
                && bytes >> 16 == 0x70 && IsSupportedUsage((byte)bytes);
        }
    }
}

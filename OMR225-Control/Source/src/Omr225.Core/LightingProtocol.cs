using System;

namespace Omr225.Core
{
    /// <summary>Encodes the original application's persistent lighting command.</summary>
    public static class LightingProtocol
    {
        public const byte Off = 0x00;
        public const byte ColorfulStreaming = 0x01;
        public const byte Breathing = 0x02;
        public const byte Steady = 0x03;
        public const byte Neon = 0x04;
        public const byte Snake = 0x05;
        public const byte ColorfulSteady = 0x06;
        public const byte Wave = 0x07;
        public const int WriteLength = 33;

        /// <summary>
        /// Brightness and speed are already one-based wire values. The
        /// nibble bounds describe the encoding, not the device's UI range.
        /// </summary>
        public static byte[] CreateWrite(byte mode, int brightness, int speed, byte sequence)
        {
            // The command stores the mode at 0x401592. The embedded firmware's
            // lighting predicate at 0x4bd8 disables the effect for mode zero.
            // Mode three uses the active DPI slot's palette entry directly
            // and applies brightness (embedded firmware 0x4f82..0x502a).
            // Mode two scales the active slot color by a rising and falling
            // factor (embedded firmware 0x503a..0x50ac).
            // The original lighting popup maps its eight visible rows to
            // 01,02,03,04,05,06,07,00 via the table at EXE offset 0x2199bb.
            if (mode > Wave)
                throw new ArgumentOutOfRangeException("mode", "Unknown lighting mode.");
            if (brightness < 1 || brightness > 15)
                throw new ArgumentOutOfRangeException("brightness");
            if (speed < 1 || speed > 15)
                throw new ArgumentOutOfRangeException("speed");

            // GamingMS.exe 0x36b50..0x36b9b packs mode, brightness and speed.
            // 0x375d3..0x37667 then sends 33 bytes with a 32-byte checksum.
            // The direction byte and trailing padding are zero in shipped PSFs.
            byte[] frame = BekenProtocol.CreateSettingsFrame(0x06, sequence, 0x01,
                new byte[] { 0, mode, (byte)((brightness << 4) | speed), 0 });

            Array.Resize(ref frame, WriteLength);
            return frame;
        }

        /// <summary>
        /// Replaces all eight stored DPI indicator colors. Steady mode then
        /// displays the same color regardless of which DPI slot is active.
        /// </summary>
        public static byte[] CreateUniformDpiPaletteWrite(byte red, byte green, byte blue, byte sequence)
        {
            // The PSF serializer and command-03 sender both emit each color's
            // low, middle and high COLORREF bytes in that order (0x2f17c,
            // 0x369cd..0x36ad8, 0x37022..0x371c8). These are R, G and B.
            var colors = new byte[8 * 3];
            for (int slot = 0; slot < 8; slot++)
            {
                int offset = slot * 3;
                colors[offset] = red;
                colors[offset + 1] = green;
                colors[offset + 2] = blue;
            }
            return BekenProtocol.CreateSettingsFrame(0x03, sequence, 0x01, colors);
        }
    }
}

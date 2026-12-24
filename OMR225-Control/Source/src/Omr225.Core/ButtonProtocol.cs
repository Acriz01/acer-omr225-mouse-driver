using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Omr225.Core
{
    public static class ButtonProtocol
    {
        public const string MacroSlotZero = "900000";

        // Keep the UI/profile order here. The original sender swaps
        // Forward and Back when building the 27-byte command 01 payload.
        private static readonly int[] WireOrder = { 0, 1, 2, 4, 3, 5, 6, 7, 8 };
        private static readonly HashSet<string> Actions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "100100", "100200", "100400", "101000", "100800", "400100", "400200", "400300",
            "600600", "600700", "303203", "600400", "000000",
            "80E900", "80EA00", "80E200", "80CD00", "80B500", "80B600", "80B700",
            MacroSlotZero
        };

        public static bool CanApply(IList<ButtonMapping> mappings)
        {
            return mappings != null && mappings.Count == WireOrder.Length && WireOrder.All(i =>
                mappings.Count(m => m.Index == i && (Actions.Contains(m.Value) || KeyboardProtocol.IsShortcutAction(m.Value))) == 1)
                && mappings.Any(m => m.Index == 0 && m.Value == "100100");
        }

        public static byte[] CreateWrite(IList<ButtonMapping> mappings, byte sequence)
        {
            if (!CanApply(mappings))
                throw new ArgumentException("A complete supported button map with the primary left click is required.");
            byte[] payload = new byte[27];
            for (int slot = 0; slot < WireOrder.Length; slot++)
            {
                string code = mappings.Single(m => m.Index == WireOrder[slot]).Value;
                for (int i = 0; i < 3; i++)
                    payload[slot * 3 + i] = byte.Parse(code.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
            return BekenProtocol.CreateSettingsFrame(0x01, sequence, 0x01, payload);
        }
    }
}

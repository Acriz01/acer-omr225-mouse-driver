using System;
using System.Collections.Generic;

namespace Omr225.Core
{
    /// <summary>Encodes the replacement of onboard macro slot zero.</summary>
    public static class OnboardMacroProtocol
    {
        public const int MaxEvents = 125;
        private const int ChunkSize = 25;

        /// <summary>
        /// Builds an initialization frame followed by the macro's data frames.
        /// Sending the initialization frame clears the existing onboard macro area.
        /// </summary>
        public static IList<byte[]> CreateUpload(IList<MacroStep> steps, byte firstSequence)
        {
            if (steps == null) throw new ArgumentNullException("steps");
            if (steps.Count < 1 || steps.Count > MacroDraft.MaxSteps)
                throw new ArgumentOutOfRangeException("steps", "Choose at least one step within the macro draft limit.");

            var data = new List<byte>();
            foreach (MacroStep step in steps)
            {
                if (step == null || !KeyboardProtocol.IsSupportedUsage(step.KeyUsage))
                    throw new ArgumentException("The macro contains an unsupported keyboard key.");

                AddStep(data, step);
            }
            if (data.Count > MaxEvents * 3)
                throw new ArgumentException("The macro exceeds 125 key and modifier events.");

            int chunkCount = (data.Count + ChunkSize - 1) / ChunkSize;
            var frames = new List<byte[]>(1 + chunkCount);
            // OEM 0x35220..0x352a2: command 11 initializes the macro area.
            frames.Add(BekenProtocol.CreateSettingsFrame(0x11, firstSequence, 0x01, new byte[] { 0xff }));
            for (int index = 0; index < chunkCount; index++)
            {
                int offset = index * ChunkSize;
                int count = Math.Min(ChunkSize, data.Count - offset);
                var payload = new byte[count + 2];
                // OEM 0x35620..0x356a0: length includes the slot byte.
                payload[0] = (byte)(count + 1);
                payload[1] = 0;
                data.CopyTo(offset, payload, 2, count);
                byte page = (byte)((index << 4) | chunkCount);
                byte sequence = unchecked((byte)(firstSequence + index + 1));
                frames.Add(BekenProtocol.CreateSettingsFrame(0x10, sequence, page, payload));
            }
            return frames;
        }

        /// <summary>Press and release events used: two per key and two per modifier.</summary>
        public static int CountEvents(IEnumerable<MacroStep> steps)
        {
            if (steps == null) throw new ArgumentNullException("steps");
            int events = 0;
            foreach (MacroStep step in steps)
            {
                events += 2;
                for (int bits = step.ModifierMask; bits != 0; bits >>= 1) events += (bits & 1) * 2;
            }
            return events;
        }

        private static void AddStep(List<byte> data, MacroStep step)
        {
            // The OEM writer emits one modifier bit per event. Release in the
            // reverse order so the step finishes with no held modifiers.
            int modifiers = step.ModifierMask;
            for (int bit = 1; bit <= 0x80; bit <<= 1)
            {
                if ((modifiers & bit) != 0) AddEvent(data, 0x20, (byte)bit, 0);
            }
            AddEvent(data, 0x30, step.KeyUsage, 0);
            AddEvent(data, 0xb0, step.KeyUsage, modifiers == 0 ? step.DelayAfterMilliseconds : 0);
            for (int bit = 0x80; bit != 0; bit >>= 1)
            {
                if ((modifiers & bit) == 0) continue;
                modifiers &= ~bit;
                int delay = modifiers == 0 ? step.DelayAfterMilliseconds : 0;
                AddEvent(data, 0xa0, (byte)bit, delay);
            }
        }

        private static void AddEvent(List<byte> data, byte kind, byte value, int delay)
        {
            // OEM 0x3547e..0x354ec: the delay occupies the low 12 bits
            // of the first two bytes and bit 7 of the first is key-up.
            data.Add((byte)(kind | (delay >> 8)));
            data.Add((byte)(delay & 0xff));
            data.Add(value);
        }
    }
}

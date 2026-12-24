using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Omr225.Core
{
    public sealed class MacroStep
    {
        public const int MaxDelayMilliseconds = 4095;

        public byte ModifierMask { get; private set; }
        public byte KeyUsage { get; private set; }
        public int DelayAfterMilliseconds { get; private set; }

        public MacroStep(byte modifierMask, byte keyUsage, int delayAfterMilliseconds)
        {
            if (keyUsage < 0x04 || keyUsage >= 0xe0)
                throw new ArgumentOutOfRangeException("keyUsage");
            if (delayAfterMilliseconds < 0 || delayAfterMilliseconds > MaxDelayMilliseconds)
                throw new ArgumentOutOfRangeException("delayAfterMilliseconds");
            ModifierMask = modifierMask;
            KeyUsage = keyUsage;
            DelayAfterMilliseconds = delayAfterMilliseconds;
        }
    }

    /// <summary>Editable app-owned macro steps stored in a profile file.</summary>
    public sealed class MacroDraft
    {
        public const int MaxSteps = 24;

        // Leave the OEM's per-button MacroActionNum and AllAction blocks intact.
        // Each draft record is hex modifier, hex usage, decimal delay.
        private const string SettingKey = "Omr225ControlMacroV1";
        private readonly List<MacroStep> steps = new List<MacroStep>();

        public IList<MacroStep> Steps { get { return steps; } }

        public static MacroDraft Load(ProfileDocument profile)
        {
            if (profile == null) throw new ArgumentNullException("profile");
            var draft = new MacroDraft();
            string value = profile.Get(SettingKey, "");
            if (value.Length == 0) return draft;

            // A maximal record such as FF,DF,4095 has ten characters.
            if (value.Length > MaxSteps * 11 - 1 || value.IndexOf('\0') >= 0) throw Malformed();
            string[] records = value.Split(';');
            if (records.Length > MaxSteps) throw Malformed();
            foreach (string record in records)
            {
                string[] fields = record.Split(',');
                byte modifiers, usage;
                int delay;
                if (fields.Length != 3 || fields[0].Length != 2 || fields[1].Length != 2
                    || !byte.TryParse(fields[0], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out modifiers)
                    || !byte.TryParse(fields[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out usage)
                    || !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out delay)
                    || usage < 0x04 || usage >= 0xe0 || delay > MacroStep.MaxDelayMilliseconds)
                    throw Malformed();
                draft.steps.Add(new MacroStep(modifiers, usage, delay));
            }
            return draft;
        }

        public void Save(ProfileDocument profile)
        {
            if (profile == null) throw new ArgumentNullException("profile");
            if (steps.Count > MaxSteps) throw new InvalidOperationException("The macro draft exceeds the step limit.");

            // Validate all steps before changing the profile. An absent draft
            // remains absent until the user actually adds steps.
            if (steps.Count == 0 && !profile.Contains(SettingKey)) return;
            string[] records = new string[steps.Count];
            for (int i = 0; i < steps.Count; i++)
            {
                MacroStep step = steps[i];
                if (step == null) throw new InvalidOperationException("The macro draft contains an empty step.");
                records[i] = string.Format(CultureInfo.InvariantCulture, "{0:X2},{1:X2},{2}",
                    step.ModifierMask, step.KeyUsage, step.DelayAfterMilliseconds);
            }
            profile.Set(SettingKey, string.Join(";", records));
        }

        private static InvalidDataException Malformed()
        {
            return new InvalidDataException("The profile's editable macro draft has an invalid format.");
        }
    }
}

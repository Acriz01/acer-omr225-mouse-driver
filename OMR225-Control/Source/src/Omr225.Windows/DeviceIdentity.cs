using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Omr225.Windows
{
    /// <summary>
    /// The current release supports only the OMR225 wired identity observed on
    /// the development machine. It deliberately does not use a generic mouse,
    /// a friendly name, or an enumeration position as a device selector.
    /// </summary>
    public static class DeviceIdentity
    {
        public const int VendorId = 0x04f3;
        public const int ProductId = 0x026e;

        // Anchor the entire HID interface path. In particular, VID/PID-looking
        // text in a serial number or a trailing string must never pass the gate.
        private static readonly Regex PathPattern = new Regex(
            @"\A\\\\\?\\hid#vid_(?<vid>[0-9a-f]{4})&pid_(?<pid>[0-9a-f]{4})(?<qualifiers>(?:&[a-z0-9_]+)*)#[^#\r\n]+#\{4d1e55b2-f16f-11cf-88cb-001111000030\}\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsOmr225Path(string path)
        {
            int vendorId, productId, interfaceNumber, collectionNumber;
            return TryParsePath(path, out vendorId, out productId,
                out interfaceNumber, out collectionNumber)
                && vendorId == VendorId && productId == ProductId;
        }

        /// <summary>
        /// Parses a USB HID device-interface path without opening any device.
        /// Missing MI/Col qualifiers return -1. A successfully parsed path is
        /// not a verified device identity; HidD_GetAttributes supplies that.
        /// </summary>
        public static bool TryParsePath(string path, out int vendorId,
            out int productId, out int interfaceNumber, out int collectionNumber)
        {
            vendorId = productId = interfaceNumber = collectionNumber = -1;
            if (String.IsNullOrEmpty(path)) return false;
            Match match = PathPattern.Match(path);
            if (!match.Success) return false;

            int parsedInterface = -1, parsedCollection = -1;
            string[] qualifiers = match.Groups["qualifiers"].Value.Split('&');
            foreach (string qualifier in qualifiers)
            {
                if (qualifier.StartsWith("mi_", StringComparison.OrdinalIgnoreCase))
                {
                    if (parsedInterface != -1 || qualifier.Length != 5
                        || !Int32.TryParse(qualifier.Substring(3),
                            NumberStyles.HexNumber, CultureInfo.InvariantCulture,
                            out parsedInterface)) return false;
                }
                else if (qualifier.StartsWith("col", StringComparison.OrdinalIgnoreCase))
                {
                    if (parsedCollection != -1 || qualifier.Length != 5
                        || !Int32.TryParse(qualifier.Substring(3),
                            NumberStyles.HexNumber, CultureInfo.InvariantCulture,
                            out parsedCollection)) return false;
                }
            }

            vendorId = Int32.Parse(match.Groups["vid"].Value,
                NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            productId = Int32.Parse(match.Groups["pid"].Value,
                NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            interfaceNumber = parsedInterface;
            collectionNumber = parsedCollection;
            return true;
        }
    }
}

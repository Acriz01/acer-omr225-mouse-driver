using System;

namespace Omr225.Core
{
    /// <summary>
    /// Transport-independent packets recovered from this OMR225 software build.
    /// These are NOT the similarly named protocols used by other Beken mice.
    /// No method in this class opens a device or performs I/O.
    /// </summary>
    public static class BekenProtocol
    {
        public const int ReportLength = 32;
        public const byte SettingsReportId = 0x06;
        public const byte OnlineStatusReportId = 0x05;
        public const byte RuntimeInputReportId = 0x04;

        /// <summary>
        /// Creates the buffer for HidD_GetFeature, not HidD_SetFeature.
        /// Original GamingMS.exe file offsets 0x38d60-0x38dff fill with FF,
        /// select report 05 and call GetFeature with a length of 32.
        /// </summary>
        public static byte[] CreateOnlineStatusReadBuffer()
        {
            byte[] report = new byte[ReportLength];
            for (int i = 0; i < report.Length; i++) report[i] = 0xff;
            report[0] = OnlineStatusReportId;
            return report;
        }

        /// <summary>
        /// The signature and online byte are checked by the original parser
        /// at file offset 0x38e10. This response is not a settings snapshot.
        /// </summary>
        public static bool TryParseOnlineStatus(byte[] report, out bool online)
        {
            online = false;
            if (report == null || report.Length != ReportLength) return false;
            if (report[0] != 0x05 || report[1] != 0x31 || report[2] != 0x30 ||
                report[3] != 0x31 || report[4] != 0x30) return false;
            online = report[5] != 0;
            return true;
        }

        /// <summary>
        /// Creates the buffer for a GetFeature acknowledgement request.
        /// The original application does not read a full configuration here.
        /// </summary>
        public static byte[] CreateAcknowledgementReadBuffer()
        {
            byte[] report = new byte[ReportLength];
            report[0] = SettingsReportId;
            return report;
        }

        public static bool IsAcknowledgement(byte[] reply)
        {
            return reply != null && reply.Length == ReportLength && reply[0] == SettingsReportId && reply[1] != 0;
        }

        /// <summary>
        /// Reads the reply again while the mouse is still busy, for example
        /// during a flash erase. Only the read is repeated, never the command.
        /// </summary>
        public static bool WaitForAcknowledgement(Func<byte[]> read, Action wait, int attempts)
        {
            if (read == null) throw new ArgumentNullException("read");
            if (wait == null) throw new ArgumentNullException("wait");
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                wait();
                if (IsAcknowledgement(read())) return true;
            }
            return false;
        }

        /// <summary>
        /// Encodes only the four polling rates explicitly exposed by this UI.
        /// Command 04 and payload position 5: file offset 0x3726f.
        /// Rate-to-interval mapping: file offsets 0x3674a-0x367a6.
        /// Hardware acceptance must be checked separately by the transport.
        /// </summary>
        public static byte[] CreatePollingRateWrite(int hertz, byte sequence)
        {
            byte interval;
            switch (hertz)
            {
                case 125: interval = 8; break;
                case 250: interval = 4; break;
                case 500: interval = 2; break;
                case 1000: interval = 1; break;
                default:
                    throw new ArgumentOutOfRangeException("hertz", "Supported polling rates are 125, 250, 500 and 1000 Hz.");
            }
            return CreateSettingsFrame(0x04, sequence, 0x01, new byte[] { interval });
        }

        /// <summary>
        /// Builds the two DPI pages after a sensor-specific encoder has supplied
        /// the exact hardware words. Do not pass DPI/100 speculatively: the
        /// original executable has different lookup tables for different sensors.
        /// The page shape is recovered from 0x36c21-0x36f7f; physical DPI-to-word
        /// conversion is deliberately outside this codec until verified.
        /// </summary>
        public static byte[][] CreateEncodedDpiWrites(byte activeIndex, byte enabledMask,
            ushort[] encodedX, ushort[] encodedY, byte firstSequence)
        {
            if (encodedX == null || encodedX.Length != 8 || encodedY == null || encodedY.Length != 8)
                throw new ArgumentException("Exactly eight encoded X and eight encoded Y values are required.");
            if (activeIndex > 7 || (enabledMask & (1 << activeIndex)) == 0)
                throw new ArgumentException("The active DPI slot must be enabled and in the range 0-7.");
            byte[] xPage = CreateDpiPayload(activeIndex, enabledMask, encodedX);
            byte[] yPage = CreateDpiPayload(activeIndex, enabledMask, encodedY);
            return new byte[][]
            {
                CreateSettingsFrame(0x02, firstSequence, 0x02, xPage),
                CreateSettingsFrame(0x02, unchecked((byte)(firstSequence + 1)), 0x12, yPage)
            };
        }

        private static byte[] CreateDpiPayload(byte activeIndex, byte enabledMask, ushort[] encoded)
        {
            byte[] payload = new byte[18];
            payload[0] = activeIndex;
            payload[1] = enabledMask;
            for (int i = 0; i < 8; i++)
            {
                payload[2 + i * 2] = (byte)(encoded[i] & 0xff);
                payload[3 + i * 2] = (byte)(encoded[i] >> 8);
            }
            return payload;
        }

        /// <summary>
        /// Decodes runtime input report 04, not a Feature response.
        /// Fields are used by the original ReadFile loop at 0x32e00 onwards.
        /// Unknown polling codes are preserved as raw data rather than guessed.
        /// </summary>
        public static bool TryParseRuntimeStatus(byte[] report, out MouseRuntimeStatus status)
        {
            status = null;
            if (report == null || report.Length != ReportLength || report[0] != RuntimeInputReportId)
                return false;
            // Runtime metadata must not manufacture plausible values from an
            // unrelated report. Values beyond these bounds remain untrusted.
            if (report[2] > 7 || report[4] > 100) return false;
            int? hertz = null;
            switch (report[3])
            {
                case 8: hertz = 125; break;
                case 4: hertz = 250; break;
                case 2: hertz = 500; break;
                case 1: hertz = 1000; break;
            }
            status = new MouseRuntimeStatus
            {
                ActiveDpiIndex = report[2],
                PollingCode = report[3],
                PollingRateHertz = hertz,
                BatteryPercent = report[5] == 2 ? 100 : report[4],
                ChargingState = report[5],
                LightingModeCode = report[6],
                SensorCode = report[9]
            };
            return true;
        }

        /// <summary>
        /// Original code sums alternating bytes over all 32 bytes with byte 4
        /// cleared, adds the two sums, then stores the low byte at position 4
        /// (0x3526b-0x35288 and equivalent command paths).
        /// This is an additive checksum, not a two's-complement checksum.
        /// </summary>
        public static byte ComputeSettingsChecksum(byte[] report)
        {
            if (report == null || report.Length != ReportLength)
                throw new ArgumentException("A settings frame is exactly 32 bytes.", "report");
            int sum = 0;
            for (int i = 0; i < report.Length; i++)
                if (i != 4) sum += report[i];
            return unchecked((byte)sum);
        }

        public static bool HasValidSettingsChecksum(byte[] report)
        {
            return report != null && report.Length == ReportLength &&
                report[0] == SettingsReportId && report[4] == ComputeSettingsChecksum(report);
        }

        internal static byte[] CreateSettingsFrame(byte command, byte sequence, byte page, byte[] payload)
        {
            if (payload == null || payload.Length > ReportLength - 5)
                throw new ArgumentException("Settings payload exceeds the 27-byte frame capacity.", "payload");
            byte[] report = new byte[ReportLength];
            report[0] = SettingsReportId;
            report[1] = command;
            report[2] = sequence;
            report[3] = page;
            Array.Copy(payload, 0, report, 5, payload.Length);
            report[4] = ComputeSettingsChecksum(report);
            return report;
        }
    }

    /// <summary>
    /// Live metadata from the mouse. This intentionally does not masquerade as
    /// a full profile: button assignments and all DPI values are not present.
    /// Charging state values are raw: 0=normal, 1=charging, 2=full in original UI.
    /// </summary>
    public sealed class MouseRuntimeStatus
    {
        public int ActiveDpiIndex { get; set; }
        public byte PollingCode { get; set; }
        public int? PollingRateHertz { get; set; }
        public int BatteryPercent { get; set; }
        public byte ChargingState { get; set; }
        public byte LightingModeCode { get; set; }
        public byte SensorCode { get; set; }
    }
}

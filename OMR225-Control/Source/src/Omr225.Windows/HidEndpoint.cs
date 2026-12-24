using System.Collections.Generic;

namespace Omr225.Windows
{
    /// <summary>
    /// A single HID top-level collection. VID/PID parsed from the path are
    /// retained even if opening the device fails, so access denied does not
    /// become the misleading message "mouse not connected".
    /// </summary>
    public sealed class HidEndpoint
    {
        public string Path { get; set; }
        public int VendorId { get; set; }
        public int ProductId { get; set; }
        public int InterfaceNumber { get; set; }
        public int CollectionNumber { get; set; }
        public string ProductName { get; set; }
        public int UsagePage { get; set; }
        public int Usage { get; set; }
        public int InputReportLength { get; set; }
        public int OutputReportLength { get; set; }
        public int FeatureReportLength { get; set; }
        /// <summary>Lengths of individually described byte-array reports, including report ID.</summary>
        public IDictionary<byte, int> FeatureReports { get; private set; }
        public IDictionary<byte, int> InputReports { get; private set; }
        public bool IdentityVerified { get; set; }
        public string Error { get; set; }

        public HidEndpoint()
        {
            Path = ProductName = Error = "";
            VendorId = ProductId = InterfaceNumber = CollectionNumber = -1;
            UsagePage = Usage = -1;
            FeatureReports = new Dictionary<byte, int>();
            InputReports = new Dictionary<byte, int>();
        }
    }
}

using System;
using System.Collections.Generic;
using Microsoft.Win32.SafeHandles;

namespace Omr225.Windows
{
    /// <summary>
    /// A shared HID handle tied to one verified OMR225 collection. This class
    /// knows transport rules only; a verified protocol codec must decide which
    /// setting reports are appropriate. It never pairs or updates firmware.
    /// </summary>
    public sealed class HidConnection : IDisposable
    {
        private readonly object gate = new object();
        private readonly SafeFileHandle handle;
        private readonly bool writable;
        private readonly int featureLength;
        private readonly int inputLength;
        private readonly IDictionary<byte, int> featureReports;
        private readonly IDictionary<byte, int> inputReports;
        private bool disposed;

        private HidConnection(SafeFileHandle handle, bool writable,
            int featureLength, int inputLength, IDictionary<byte, int> featureReports,
            IDictionary<byte, int> inputReports)
        {
            this.handle = handle;
            this.writable = writable;
            this.featureLength = featureLength;
            this.inputLength = inputLength;
            this.featureReports = featureReports;
            this.inputReports = inputReports;
        }

        public int FeatureReportLength { get { return featureLength; } }
        public int InputReportLength { get { return inputLength; } }

        public static HidConnection Open(HidEndpoint endpoint, bool writable)
        {
            if (endpoint == null) throw new ArgumentNullException("endpoint");
            // Do not trust mutable metadata or a caller's selection. Gate the
            // complete path before CreateFile, then verify the opened handle.
            if (!DeviceIdentity.IsOmr225Path(endpoint.Path))
                throw new InvalidOperationException("Only the supported wired OMR225 HID path may be opened.");

            SafeFileHandle handle = NativeMethods.CreateFile(endpoint.Path,
                writable ? NativeMethods.GenericReadWrite : 0,
                NativeMethods.ShareReadWrite, IntPtr.Zero,
                NativeMethods.OpenExisting, 0, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                var error = HidDiscovery.LastError("Opening the selected OMR225 collection");
                handle.Dispose();
                throw error;
            }
            try
            {
                HidDiscovery.VerifyHandleIdentity(handle);
                NativeMethods.HidCaps caps = HidDiscovery.ReadCapabilities(handle);
                var features = new Dictionary<byte, int>();
                var inputs = new Dictionary<byte, int>();
                HidDiscovery.ReadReportLengths(handle, caps, features, inputs);
                return new HidConnection(handle, writable, caps.FeatureReportByteLength,
                    caps.InputReportByteLength, features, inputs);
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }

        public byte[] GetFeature(byte reportId, int length)
        {
            lock (gate)
            {
                ValidateFeatureOperation(reportId, length);
                var report = new byte[length];
                report[0] = reportId;
                return GetFeatureCore(report);
            }
        }

        /// <summary>
        /// Uses an initialized request buffer when the verified device protocol
        /// needs bytes beyond the report ID (for example an FF-filled request).
        /// Caller-owned data is cloned; the caller's buffer is never overwritten.
        /// </summary>
        public byte[] GetFeature(byte[] initializedReport)
        {
            if (initializedReport == null) throw new ArgumentNullException("initializedReport");
            lock (gate)
            {
                if (initializedReport.Length == 0) throw new ArgumentException("A report ID is required.", "initializedReport");
                ValidateFeatureOperation(initializedReport[0], initializedReport.Length);
                return GetFeatureCore((byte[])initializedReport.Clone());
            }
        }

        // Both public entry points have already checked length, handle identity,
        // and lifetime while holding the same gate before reaching this helper.
        private byte[] GetFeatureCore(byte[] report)
        {
            byte reportId = report[0];
            if (!NativeMethods.HidD_GetFeature(handle, report, report.Length))
                throw HidDiscovery.LastError("Reading an OMR225 feature report");
            if (report[0] != reportId)
                throw new InvalidOperationException("The device returned a different feature report ID.");
            return report;
        }

        /// <summary>
        /// Performs one HID control GET_INPUT_REPORT request. This does not
        /// capture the mouse's interrupt/input stream or retry until something
        /// looks successful. Some devices do not implement this request; that
        /// failure is returned to the caller and must not be treated as readback.
        /// </summary>
        public byte[] GetInputReport(byte reportId, int length)
        {
            lock (gate)
            {
                // Report 04 is the observed runtime status. Mouse/keyboard
                // input reports and firmware reports are not generic read APIs.
                if (reportId != 0x04)
                    throw new NotSupportedException("Only the verified OMR225 runtime input report is supported.");
                ValidateReportOperation(reportId, length, inputLength, inputReports, "input");
                var report = new byte[length];
                report[0] = reportId;
                if (!NativeMethods.HidD_GetInputReport(handle, report, report.Length))
                    throw HidDiscovery.LastError("Reading an OMR225 input report by control request");
                if (report[0] != reportId)
                    throw new InvalidOperationException("The device returned a different input report ID.");
                // Transport success alone does not prove a setting applied.
                // The protocol layer must validate the signature and value.
                return report;
            }
        }

        public void SetFeature(byte[] report)
        {
            if (report == null) throw new ArgumentNullException("report");
            lock (gate)
            {
                if (!writable) throw new InvalidOperationException("This HID connection is read-only.");
                if (report.Length == 0) throw new ArgumentException("A report ID is required.", "report");
                if (report[0] != 0x06)
                    throw new NotSupportedException("Only verified OMR225 configuration report 06 may be written.");
                // Snapshot caller-owned bytes before handing them to native
                // code; a concurrent editor must not mutate an in-flight report.
                byte[] snapshot = (byte[])report.Clone();
                // GamingMS.exe sends exactly one trailing zero for command 06.
                // The HID descriptor still declares a 32-byte logical report.
                bool lightingPadding = snapshot.Length == 33 && snapshot[1] == 0x06
                    && snapshot[3] == 0x01 && snapshot[32] == 0 && featureLength >= 33;
                ValidateFeatureOperation(snapshot[0], lightingPadding ? 32 : snapshot.Length);
                if (!NativeMethods.HidD_SetFeature(handle, snapshot, snapshot.Length))
                    throw HidDiscovery.LastError("Writing an OMR225 feature report");
            }
        }

        private void ValidateFeatureOperation(byte reportId, int length)
        {
            // The collection's maximum (136) includes IAP report BF. The known
            // status/configuration reports 05/06 are 32 bytes, not 136. Never
            // pad a setting packet to a firmware report's size, and never expose
            // IAP access through this configuration application's transport.
            if (reportId != 0x05 && reportId != 0x06)
                throw new NotSupportedException("Only verified OMR225 status and configuration feature reports are supported.");
            ValidateReportOperation(reportId, length, featureLength, featureReports, "feature");
        }

        private void ValidateReportOperation(byte reportId, int length, int maximumLength,
            IDictionary<byte, int> describedReports, string reportKind)
        {
            if (disposed) throw new ObjectDisposedException("HidConnection");
            if (maximumLength < 1)
                throw new NotSupportedException("This HID collection advertises no " + reportKind + " reports.");
            int individualLength;
            if (!describedReports.TryGetValue(reportId, out individualLength))
                throw new NotSupportedException("This collection does not advertise the expected byte-array "
                    + reportKind + " report 0x" + reportId.ToString("X2") + ".");
            if (length != 32 || individualLength != length || length > maximumLength)
                throw new ArgumentException("The " + reportKind + " report must match both the verified 32-byte protocol"
                    + " and its individual descriptor length (" + individualLength + " bytes, including report ID).", "length");

            // Recheck on every report, not just at discovery. A stale endpoint
            // after unplug/replug must never silently route to another device.
            HidDiscovery.VerifyHandleIdentity(handle);
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                handle.Dispose();
            }
        }
    }
}

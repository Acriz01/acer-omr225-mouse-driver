using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Omr225.Windows
{
    public static class HidDiscovery
    {
        /// <summary>
        /// Enumerates present HID interface paths, then opens only the exact
        /// wired OMR225 identity. Other mice, including a connected G502, are
        /// excluded before CreateFile is reached.
        /// </summary>
        public static List<HidEndpoint> Scan()
        {
            var endpoints = new List<HidEndpoint>();
            Guid hidGuid;
            NativeMethods.HidD_GetHidGuid(out hidGuid);
            IntPtr set = NativeMethods.SetupDiGetClassDevs(ref hidGuid, null,
                IntPtr.Zero, NativeMethods.DigcfPresent | NativeMethods.DigcfDeviceInterface);
            if (set == new IntPtr(-1))
                throw LastError("Enumerating present HID devices");

            try
            {
                for (uint index = 0; ; index++)
                {
                    var data = new NativeMethods.DeviceInterfaceData();
                    data.Size = (uint)Marshal.SizeOf(typeof(NativeMethods.DeviceInterfaceData));
                    if (!NativeMethods.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero,
                        ref hidGuid, index, ref data))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error == NativeMethods.ErrorNoMoreItems) break;
                        throw new Win32Exception(error, "Enumerating HID interface paths");
                    }

                    string path = GetPath(set, ref data);
                    if (!DeviceIdentity.IsOmr225Path(path)) continue;

                    int vid, pid, mi, col;
                    DeviceIdentity.TryParsePath(path, out vid, out pid, out mi, out col);
                    var endpoint = new HidEndpoint
                    {
                        Path = path, VendorId = vid, ProductId = pid,
                        InterfaceNumber = mi, CollectionNumber = col
                    };
                    ReadMetadata(endpoint);
                    endpoints.Add(endpoint);
                }
            }
            finally
            {
                NativeMethods.SetupDiDestroyDeviceInfoList(set);
            }
            return endpoints;
        }

        private static string GetPath(IntPtr set, ref NativeMethods.DeviceInterfaceData data)
        {
            uint size;
            bool first = NativeMethods.SetupDiGetDeviceInterfaceDetail(set, ref data,
                IntPtr.Zero, 0, out size, IntPtr.Zero);
            int firstError = Marshal.GetLastWin32Error();
            if (!first && firstError != NativeMethods.ErrorInsufficientBuffer)
                throw new Win32Exception(firstError, "Reading HID interface path size");
            if (size < 8 || size > 65536)
                throw new InvalidOperationException("Windows returned an invalid HID interface path size.");

            IntPtr detail = Marshal.AllocHGlobal((int)size);
            try
            {
                // The detail cbSize is architecture-dependent, but DevicePath
                // always starts at byte 4 (the native struct has trailing padding).
                Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                uint returnedSize;
                if (!NativeMethods.SetupDiGetDeviceInterfaceDetail(set, ref data,
                    detail, size, out returnedSize, IntPtr.Zero))
                    throw LastError("Reading HID interface path");
                return Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
            }
            finally
            {
                Marshal.FreeHGlobal(detail);
            }
        }

        private static void ReadMetadata(HidEndpoint endpoint)
        {
            // Metadata uses no generic read/write access and never seizes the
            // device. Access-denied collections stay visible with an error.
            using (SafeFileHandle handle = NativeMethods.CreateFile(endpoint.Path,
                0, NativeMethods.ShareReadWrite, IntPtr.Zero,
                NativeMethods.OpenExisting, 0, IntPtr.Zero))
            {
                if (handle.IsInvalid)
                {
                    endpoint.Error = LastError("Opening HID metadata").Message;
                    return;
                }
                try
                {
                    VerifyHandleIdentity(handle);
                    endpoint.IdentityVerified = true;
                    var name = new StringBuilder(256);
                    if (NativeMethods.HidD_GetProductString(handle, name, name.Capacity * 2))
                        endpoint.ProductName = name.ToString();
                    NativeMethods.HidCaps caps = ReadCapabilities(handle);
                    endpoint.Usage = caps.Usage;
                    endpoint.UsagePage = caps.UsagePage;
                    endpoint.InputReportLength = caps.InputReportByteLength;
                    endpoint.OutputReportLength = caps.OutputReportByteLength;
                    endpoint.FeatureReportLength = caps.FeatureReportByteLength;
                    ReadReportLengths(handle, caps, endpoint.FeatureReports, endpoint.InputReports);
                }
                catch (Exception exception)
                {
                    if (!(exception is Win32Exception) && !(exception is InvalidOperationException)) throw;
                    endpoint.Error = exception.Message;
                }
            }
        }

        internal static void VerifyHandleIdentity(SafeFileHandle handle)
        {
            var attributes = new NativeMethods.HidAttributes();
            attributes.Size = Marshal.SizeOf(typeof(NativeMethods.HidAttributes));
            if (!NativeMethods.HidD_GetAttributes(handle, ref attributes))
                throw LastError("Verifying HID device identity");
            if (attributes.VendorId != DeviceIdentity.VendorId
                || attributes.ProductId != DeviceIdentity.ProductId)
                throw new InvalidOperationException("The opened device is not the supported wired OMR225. No report was sent.");
        }

        internal static NativeMethods.HidCaps ReadCapabilities(SafeFileHandle handle)
        {
            IntPtr preparsedData;
            if (!NativeMethods.HidD_GetPreparsedData(handle, out preparsedData))
                throw LastError("Reading HID collection capabilities");
            try
            {
                NativeMethods.HidCaps caps;
                int status = NativeMethods.HidP_GetCaps(preparsedData, out caps);
                if (status < 0)
                    throw new InvalidOperationException("HidP_GetCaps failed (NTSTATUS 0x"
                        + status.ToString("X8") + ").");
                return caps;
            }
            finally
            {
                NativeMethods.HidD_FreePreparsedData(preparsedData);
            }
        }

        internal static void ReadReportLengths(SafeFileHandle handle,
            NativeMethods.HidCaps caps, IDictionary<byte, int> features,
            IDictionary<byte, int> inputs)
        {
            IntPtr preparsedData;
            if (!NativeMethods.HidD_GetPreparsedData(handle, out preparsedData))
                throw LastError("Reading individual HID report capabilities");
            try
            {
                ReadByteArrayReportLengths(preparsedData, 2, caps.NumberFeatureValueCaps,
                    caps.NumberFeatureButtonCaps, caps.FeatureReportByteLength, features);
                ReadByteArrayReportLengths(preparsedData, 0, caps.NumberInputValueCaps,
                    caps.NumberInputButtonCaps, caps.InputReportByteLength, inputs);
                ReadRuntimeInputLength(preparsedData, caps, inputs);
            }
            finally { NativeMethods.HidD_FreePreparsedData(preparsedData); }
        }

        private static void ReadRuntimeInputLength(IntPtr preparsedData,
            NativeMethods.HidCaps caps, IDictionary<byte, int> inputs)
        {
            if (inputs.ContainsKey(0x04) || caps.UsagePage != 0x000a
                || caps.Usage != 0 || caps.InputReportByteLength != 32
                || caps.FeatureReportByteLength != 0) return;

            // The embedded OMR225 app's HID descriptor at decoded BIN366
            // offset 0x148d7 declares:
            // 05 0A 09 00 A1 01 85 04 19 00 29 00 15 00 25 00
            // 75 08 95 1F 81 02 C0
            // i.e. input ID04, 8-bit fields x31, plus the report ID =32 bytes.
            // Its zero logical maximum/usage range can be represented by
            // Windows as button caps or repeated value caps. The generic
            // byte-array inference above intentionally does not guess these.
            // Accept this known layout only when the live collection matches
            // its page/usage/max length AND actually advertises report04.
            bool describesRuntimeReport = false;
            if (caps.NumberInputButtonCaps > 0 && caps.NumberInputButtonCaps <= 1024)
            {
                ushort count = caps.NumberInputButtonCaps;
                var buttons = new NativeMethods.HidButtonCaps[count];
                int status = NativeMethods.HidP_GetButtonCaps(0, buttons, ref count, preparsedData);
                if (status < 0)
                    throw new InvalidOperationException("HidP_GetButtonCaps failed (NTSTATUS 0x"
                        + status.ToString("X8") + ").");
                for (int i = 0; i < count; i++)
                    if (buttons[i].ReportId == 0x04 && buttons[i].UsagePage == 0x000a)
                        describesRuntimeReport = true;
            }
            if (!describesRuntimeReport && caps.NumberInputValueCaps > 0
                && caps.NumberInputValueCaps <= 1024)
            {
                ushort count = caps.NumberInputValueCaps;
                var values = new NativeMethods.HidValueCaps[count];
                int status = NativeMethods.HidP_GetValueCaps(0, values, ref count, preparsedData);
                if (status < 0)
                    throw new InvalidOperationException("HidP_GetValueCaps failed (NTSTATUS 0x"
                        + status.ToString("X8") + ").");
                for (int i = 0; i < count; i++)
                    if (values[i].ReportId == 0x04 && values[i].UsagePage == 0x000a)
                        describesRuntimeReport = true;
            }
            if (describesRuntimeReport) inputs[0x04] = 32;
        }

        private static void ReadByteArrayReportLengths(IntPtr preparsedData,
            int type, ushort count, ushort buttonCaps, int maximum,
            IDictionary<byte, int> destination)
        {
            if (count == 0 || buttonCaps != 0 || count > 1024) return;
            var values = new NativeMethods.HidValueCaps[count];
            ushort returned = count;
            int status = NativeMethods.HidP_GetValueCaps(type, values, ref returned, preparsedData);
            if (status < 0)
                throw new InvalidOperationException("HidP_GetValueCaps failed (NTSTATUS 0x"
                    + status.ToString("X8") + ").");

            var occurrences = new Dictionary<byte, int>();
            for (int i = 0; i < returned; i++)
            {
                byte id = values[i].ReportId;
                int occurrencesSoFar;
                occurrences.TryGetValue(id, out occurrencesSoFar);
                occurrences[id] = occurrencesSoFar + 1;
            }
            for (int i = 0; i < returned; i++)
            {
                NativeMethods.HidValueCaps value = values[i];
                // Limit inference to the OMR225's observed page-0A byte-array
                // reports with exactly one value-cap block and no button caps.
                // General HID reports can contain padding/aliases/ranges; do
                // not infer their full sizes by summing arbitrary capabilities.
                if (value.UsagePage != 0x000a || value.BitSize != 8
                    || value.ReportCount == 0 || occurrences[value.ReportId] != 1) continue;
                int length = value.ReportCount + 1; // Windows includes a leading report ID byte.
                if (length <= maximum) destination[value.ReportId] = length;
            }
        }

        internal static Win32Exception LastError(string operation)
        {
            int error = Marshal.GetLastWin32Error();
            return new Win32Exception(error, operation + " failed (Win32 " + error
                + "): " + new Win32Exception(error).Message);
        }
    }
}

using System;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Omr225.Windows
{
    // Keep Windows layout/interop in one file so protocol code contains no
    // pointer arithmetic or platform-specific handle ownership.
    internal static class NativeMethods
    {
        internal const uint DigcfPresent = 0x02;
        internal const uint DigcfDeviceInterface = 0x10;
        internal const int ErrorNoMoreItems = 259;
        internal const int ErrorInsufficientBuffer = 122;
        internal const uint ShareReadWrite = 0x01 | 0x02;
        internal const uint GenericReadWrite = 0x80000000 | 0x40000000;
        internal const uint OpenExisting = 3;

        [StructLayout(LayoutKind.Sequential)]
        internal struct DeviceInterfaceData
        {
            internal uint Size;
            internal Guid InterfaceClassGuid;
            internal uint Flags;
            internal UIntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct HidAttributes
        {
            internal int Size;
            internal ushort VendorId;
            internal ushort ProductId;
            internal ushort VersionNumber;
        }

        // HIDP_CAPS is 64 bytes on both x86 and x64. The reserved array is inline,
        // not a pointer: changing this layout can turn report lengths into junk.
        [StructLayout(LayoutKind.Sequential)]
        internal struct HidCaps
        {
            internal ushort Usage;
            internal ushort UsagePage;
            internal ushort InputReportByteLength;
            internal ushort OutputReportByteLength;
            internal ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            internal ushort[] Reserved;
            internal ushort NumberLinkCollectionNodes;
            internal ushort NumberInputButtonCaps;
            internal ushort NumberInputValueCaps;
            internal ushort NumberInputDataIndices;
            internal ushort NumberOutputButtonCaps;
            internal ushort NumberOutputValueCaps;
            internal ushort NumberOutputDataIndices;
            internal ushort NumberFeatureButtonCaps;
            internal ushort NumberFeatureValueCaps;
            internal ushort NumberFeatureDataIndices;
        }

        // HIDP_VALUE_CAPS has a 72-byte fixed native layout. Only documented
        // fields needed for the observed byte-array reports are projected here.
        [StructLayout(LayoutKind.Explicit, Size = 72)]
        internal struct HidValueCaps
        {
            [FieldOffset(0)] internal ushort UsagePage;
            [FieldOffset(2)] internal byte ReportId;
            [FieldOffset(18)] internal ushort BitSize;
            [FieldOffset(20)] internal ushort ReportCount;
        }

        [StructLayout(LayoutKind.Explicit, Size = 72)]
        internal struct HidButtonCaps
        {
            [FieldOffset(0)] internal ushort UsagePage;
            [FieldOffset(2)] internal byte ReportId;
        }

        [DllImport("hid.dll")]
        internal static extern void HidD_GetHidGuid(out Guid hidGuid);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid,
            string enumerator, IntPtr parent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiEnumDeviceInterfaces(IntPtr set,
            IntPtr device, ref Guid classGuid, uint index,
            ref DeviceInterfaceData interfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set,
            ref DeviceInterfaceData interfaceData, IntPtr detail,
            uint detailSize, out uint requiredSize, IntPtr deviceData);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern SafeFileHandle CreateFile(string fileName,
            uint access, uint share, IntPtr security, uint creation,
            uint flags, IntPtr template);

        // These HID routines return Windows BOOLEAN (one byte), unlike the
        // four-byte Win32 BOOL returned by SetupAPI.
        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool HidD_GetAttributes(SafeFileHandle handle,
            ref HidAttributes attributes);

        [DllImport("hid.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool HidD_GetProductString(SafeFileHandle handle,
            [Out] StringBuilder buffer, int lengthBytes);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool HidD_GetPreparsedData(SafeFileHandle handle,
            out IntPtr preparsedData);

        [DllImport("hid.dll")]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetCaps(IntPtr preparsedData,
            out HidCaps capabilities);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetValueCaps(int reportType,
            [In, Out] HidValueCaps[] valueCaps, ref ushort valueCapsLength,
            IntPtr preparsedData);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetButtonCaps(int reportType,
            [In, Out] HidButtonCaps[] buttonCaps, ref ushort buttonCapsLength,
            IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool HidD_GetFeature(SafeFileHandle handle,
            [In, Out] byte[] report, int reportLength);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool HidD_GetInputReport(SafeFileHandle handle,
            [In, Out] byte[] report, int reportLength);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool HidD_SetFeature(SafeFileHandle handle,
            [In] byte[] report, int reportLength);
    }
}

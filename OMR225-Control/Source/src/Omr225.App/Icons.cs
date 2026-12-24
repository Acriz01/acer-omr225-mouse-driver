using System.Windows.Media;

namespace Omr225.App
{
    // All paths share a 24 x 24 view box and inherit the label's foreground.
    internal static class Icons
    {
        public static readonly Geometry Mouse = Geometry.Parse("M12,2 C7,2 5,5 5,10 V14 C5,19 8,22 12,22 C16,22 19,19 19,14 V10 C19,5 17,2 12,2 Z M12,6 V10");
        public static readonly Geometry Pointer = Geometry.Parse("M4,3 L21,10 L13,13 L10,21 Z M14,14 L20,20");
        public static readonly Geometry Light = Geometry.Parse("M12,7 A5,5 0 1 1 11.99,7 M12,2 V4 M12,20 V22 M2,12 H4 M20,12 H22 M5,5 L6.5,6.5 M17.5,17.5 L19,19 M5,19 L6.5,17.5 M17.5,6.5 L19,5");
        public static readonly Geometry Macro = Geometry.Parse("M3,5 H21 V13 H3 Z M7,9 H8 M11,9 H12 M15,9 H16 M6,17 H14 M16,15 L21,18.5 L16,22 Z");
        public static readonly Geometry Folder = Geometry.Parse("M3,6 Q3,4 5,4 H10 L13,7 H19 Q21,7 21,9 V18 Q21,20 19,20 H5 Q3,20 3,18 Z M3,10 H21");
        public static readonly Geometry Info = Geometry.Parse("M12,2 A10,10 0 1 1 11.99,2 M12,11 V17 M12,7 V7.5");
        public static readonly Geometry Usb = Geometry.Parse("M9,2 V7 M15,2 V7 M6,7 H18 V10 Q18,16 12,16 Q6,16 6,10 Z M12,16 V22");
        public static readonly Geometry Refresh = Geometry.Parse("M20,10 A8.3,8.3 0 0 0 5,7 L3,10 M3,4 V10 H9 M4,14 A8.3,8.3 0 0 0 19,17 L21,14 M21,20 V14 H15");
        public static readonly Geometry Save = Geometry.Parse("M12,3 V15 M7,10 L12,15 L17,10 M3,15 V19 Q3,21 5,21 H19 Q21,21 21,19 V15");
        public static readonly Geometry Keyboard = Geometry.Parse("M4,5 H20 Q22,5 22,7 V17 Q22,19 20,19 H4 Q2,19 2,17 V7 Q2,5 4,5 Z M6,9 H7 M11.5,9 H12.5 M17,9 H18 M6,12 H7 M11.5,12 H12.5 M17,12 H18 M8,15.5 H16");
        public static readonly Geometry Launch = Geometry.Parse("M10,5 H5 Q3,5 3,7 V19 Q3,21 5,21 H17 Q19,21 19,19 V14 M13,3 H21 V11 M21,3 L10,14");
        public static readonly Geometry List = Geometry.Parse("M3,5 H4 M3,12 H4 M3,19 H4 M9,5 H21 M9,12 H21 M9,19 H21");
        public static readonly Geometry Clock = Geometry.Parse("M12,2 A10,10 0 1 1 11.99,2 M12,6 V12 L16,15");
        public static readonly Geometry Up = Geometry.Parse("M12,21 V3 M5,10 L12,3 L19,10");
        public static readonly Geometry Down = Geometry.Parse("M12,3 V21 M5,14 L12,21 L19,14");
        public static readonly Geometry Delete = Geometry.Parse("M3,6 H21 M8,6 V3 H16 V6 M5,6 L6,21 H18 L19,6 M10,10 V17 M14,10 V17");
    }
}

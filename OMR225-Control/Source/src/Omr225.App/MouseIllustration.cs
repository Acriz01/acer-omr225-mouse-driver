using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Omr225.App
{
    /// <summary>
    /// Original vector artwork based on the user's OMR225 product reference.
    /// The top switches have separate callouts. Their profile bindings are handled by the editor.
    /// </summary>
    internal static class MouseIllustration
    {
        public static FrameworkElement Create(Action<int> select, int selected, Brush previewColor = null)
        {
            Canvas canvas = new Canvas { Width = 440, Height = 430 };
            Ellipse shadow = new Ellipse
            {
                Width = 250, Height = 32, Fill = Brush("#000000"), Opacity = 0.32,
                Effect = new BlurEffect { Radius = 14 }
            };
            Canvas.SetLeft(shadow, 111); Canvas.SetTop(shadow, 382);
            canvas.Children.Add(shadow);
            Canvas mouse = new Canvas { Width = 350, Height = 420, IsHitTestVisible = false };
            Canvas.SetLeft(mouse, 36); canvas.Children.Add(mouse);

            // Broad thumb shelf, high right shoulder, and an off-centre palm hump.
            Shape(mouse,
                "M 179,6 C 166,6 155,15 151,31 C 145,54 146,85 139,111 " +
                "C 132,137 125,149 104,157 C 77,165 64,179 60,201 " +
                "C 54,224 50,262 54,293 C 55,321 72,340 98,355 " +
                "C 129,375 167,394 204,406 C 231,415 254,411 271,399 " +
                "C 293,384 304,355 313,323 C 324,284 330,248 329,210 " +
                "C 329,167 323,126 314,91 C 309,65 303,46 290,35 " +
                "C 272,21 244,16 213,11 L 208,6 Z",
                Linear("#42484A", "#16191B", 0.12, 0.14, 0.88, 0.88), "#15191A", 1.5);
            Shape(mouse,
                "M 136,131 C 125,147 116,151 99,158 C 76,167 65,181 61,203 " +
                "C 55,231 51,266 55,294 C 57,319 72,335 97,350 " +
                "C 126,369 159,385 190,398 C 197,368 193,338 181,311 " +
                "C 167,280 152,245 148,210 C 144,178 145,151 136,131 Z",
                Radial("#414749", "#24292B", 0.21, 0.42, 0.94, 0.9), null, 0);
            Stroke(mouse,
                "M 134,139 C 121,152 108,155 92,163 C 75,172 66,186 63,207 " +
                "C 57,232 54,267 57,291", "#767E80", 0.8, 0.29);

            // Thumb pad, with recessed diagonal ribs on the lower outer edge.
            Shape(mouse,
                "M 90,169 C 80,174 72,182 68,192 L 58,244 " +
                "C 71,237 80,232 88,225 C 91,213 95,186 90,169 Z",
                Linear("#333A3D", "#171C1F", 0, 0, 1, 0.2), "#181D20", 0.8);
            Stroke(mouse, "M 66,202 L 87,189 M 63,214 L 87,200 M 61,226 L 86,211 M 59,238 L 84,224",
                "#090D0F", 3, 0.68);
            Stroke(mouse, "M 65,200 L 86,188 M 62,212 L 86,199 M 60,224 L 85,210 M 59,236 L 83,223",
                "#576062", 0.8, 0.4);
            Stroke(mouse, "M 74,184 C 77,181 81,180 84,181", "#727A7B", 0.8, 0.4);

            // The raised rear plane flows down into the sculpted left-side seam.
            Shape(mouse,
                "M 169,214 C 205,220 250,231 287,232 C 306,232 318,228 326,222 " +
                "C 327,256 321,293 313,323 C 304,355 293,383 271,399 " +
                "C 252,412 231,414 205,406 L 190,400 C 199,366 195,336 182,307 " +
                "C 172,283 165,255 169,214 Z",
                Radial("#393E40", "#141719", 0.54, 0.25, 0.73, 0.82), null, 0);
            Stroke(mouse, "M 175,276 C 184,295 193,312 195,337 C 197,359 194,383 190,400",
                "#101517", 1.1, 0.78);
            Stroke(mouse, "M 177,277 C 187,298 195,319 197,340 C 199,359 196,383 192,398",
                "#5F686A", 0.7, 0.12);
            Shape(mouse,
                "M 291,36 C 308,50 313,78 319,103 C 326,137 330,178 329,211 " +
                "L 326,239 C 319,244 313,245 308,245 L 300,121 Z",
                Linear("#2E3335", "#111618", 0, 0, 1, 0), null, 0);
            Stroke(mouse, "M 295,42 C 312,70 321,118 326,162 C 330,190 329,214 326,230",
                "#82898A", 0.8, 0.28);

            // Narrow centre spine between the distinctly angled click plates.
            Shape(mouse,
                "M 209,10 C 220,11 233,14 243,17 L 262,133 L 278,232 L 260,230 " +
                "C 252,191 243,144 231,101 C 222,67 215,34 209,10 Z",
                Linear("#424748", "#24292B", 0, 0, 1, 0), "#111719", 1);
            Stroke(mouse, "M 212,12 C 219,40 225,67 234,101 L 261,228", "#747C7D", 0.65, 0.31);
            Shape(mouse,
                "M 179,5 C 165,5 154,15 151,31 C 145,55 148,83 146,106 " +
                "C 148,138 157,177 171,214 L 259,231 " +
                "C 251,192 242,146 231,103 C 221,65 214,31 208,7 Z",
                Linear("#414647", "#2C3133", 0.16, 0, 0.85, 1), "#171D1F", 1.1);
            Stroke(mouse, "M 179,7 C 167,7 157,16 154,30 C 151,44 152,58 151,73", "#8A9292", 0.85, 0.4);
            Stroke(mouse, "M 151,93 C 153,133 160,175 173,211", "#687173", 0.7, 0.3);
            Shape(mouse,
                "M 244,17 C 263,21 279,26 291,36 C 303,48 309,69 314,91 " +
                "C 323,130 329,173 327,211 C 327,223 323,229 314,232 " +
                "L 277,232 L 260,135 Z",
                Linear("#373D3F", "#202629", 0.1, 0.1, 0.93, 1), "#121719", 1.2);
            Stroke(mouse, "M 248,20 C 267,25 280,29 290,38 C 298,46 302,55 305,66", "#757E80", 0.8, 0.32);
            Stroke(mouse, "M 174,216 L 259,233 L 313,234 C 320,234 324,232 326,228", "#080D0F", 1.8, 0.88);
            Stroke(mouse, "M 175,218 L 258,235 L 310,236", "#596164", 0.65, 0.22);

            // Brushed main wheel, inset into a dark slot, with fine metal ribs.
            Shape(mouse, "M 225,55 L 247,54 C 250,66 255,91 257,109 L 235,105 Z",
                Brush("#111719"), "#0A0F11", 1.4);
            Shape(mouse, "M 228,59 L 245,58 C 249,72 252,91 253,104 L 237,100 Z",
                Linear("#585F61", "#C0C7C5", 0, 0, 1, 0), "#727A7B", 0.6);
            Shape(mouse, "M 230,59 L 234,59 L 244,102 L 239,101 Z",
                Linear("#727B7C", "#E0E3DF", 0, 0, 1, 1), null, 0);
            for (int i = 0; i < 12; i++)
            {
                double y = 62 + i * 3.25, x = 229 + i * 0.72;
                Line(mouse, x, y, x + 16.6, y + 2.4, "#3E4648", 0.9, 0.84);
                Line(mouse, x + 0.2, y + 1, x + 16.8, y + 3.4, "#E2E6DF", 0.55, 0.7);
            }
            Stroke(mouse, "M 245,60 C 248,74 251,91 252,101", "#F0F3E9", 1, 0.65);

            // Separate DPI increase and decrease switches.
            Shape(mouse, "M 242,124 L 257,127 L 262,153 L 248,151 Z",
                Brush("#101719"), "#535C5E", 0.8);
            Shape(mouse, "M 246,129 L 254,130 L 257,147 L 250,146 Z",
                Linear("#373E40", "#1D2528", 0, 0, 1, 0), null, 0);
            Stroke(mouse, "M 249,133 L 253,134 M 250,136 L 254,137 M 251,139 L 255,140", "#A5AEAD", 0.8, 0.74);
            Shape(mouse, "M 249,158 L 265,161 L 271,190 C 267,193 261,192 255,190 Z",
                Brush("#101719"), "#596264", 0.8);
            Shape(mouse, "M 253,163 L 262,165 L 266,182 L 258,181 Z",
                Linear("#394245", "#202A2D", 0, 0, 1, 0), null, 0);
            Stroke(mouse, "M 257,168 L 261,169 M 258,172 L 262,173", "#A0AAA9", 0.75, 0.7);
            Stroke(mouse, "M 257,186 L 265,188", "#4FDFD7", 1.8, 0.88);

            // The real mouse's narrow cyan/violet light strip follows its side
            // wheel housing. A blurred underlay gives a small, contained halo.
            string rim = "M 135,129 C 145,132 145,150 150,169 L 159,234 " +
                         "C 162,252 164,273 172,274 C 176,274 177,269 176,263";
            LinearGradientBrush rgb = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.25, 1) };
            rgb.GradientStops.Add(new GradientStop(Color.FromRgb(191, 241, 110), 0));
            rgb.GradientStops.Add(new GradientStop(Color.FromRgb(83, 237, 221), 0.22));
            rgb.GradientStops.Add(new GradientStop(Color.FromRgb(83, 226, 245), 0.66));
            rgb.GradientStops.Add(new GradientStop(Color.FromRgb(227, 110, 232), 1));
            Brush rimColor = previewColor ?? rgb;
            Path glow = ShapeBrush(mouse, rim, null, rimColor, 9);
            glow.Opacity = 0.4; glow.Effect = new BlurEffect { Radius = 8 };
            Path glowEdge = ShapeBrush(mouse, rim, null, rimColor, 4.2); glowEdge.Opacity = 0.75;
            ShapeBrush(mouse, rim, null, rimColor, 1.6);

            // Silver thumb roller, a long slim cylinder on the sloped shoulder.
            Shape(mouse, "M 146,169 L 162,166 L 173,225 L 157,231 Z", Brush("#122123"), "#0B1719", 1.4);
            Shape(mouse, "M 151,174 L 162,172 L 170,221 L 159,225 Z",
                Linear("#737F80", "#E1E5E0", 0, 0, 1, 0), "#C7D1CB", 0.6);
            Shape(mouse, "M 153,175 L 157,174 L 165,222 L 161,223 Z",
                Linear("#E6EBE3", "#9BA8A5", 0, 0, 1, 1), null, 0);
            for (int i = 0; i < 16; i++)
            {
                double y = 177 + i * 2.8, x = 151.8 + i * 0.46;
                Line(mouse, x, y, x + 10.1, y - 1.6, "#697779", 0.7, 0.78);
                Line(mouse, x + 0.1, y + 0.9, x + 10.3, y - 0.7, "#F0F3E8", 0.45, 0.72);
            }
            Stroke(mouse, "M 162,174 L 169,219", "#F9FAED", 0.9, 0.83);

            // Forward/back paddles run immediately beside the thumb roller.
            Shape(mouse, "M 138,171 L 146,169 L 150,196 L 142,199 Z",
                Linear("#474F51", "#232C2F", 0, 0, 1, 0), "#11191C", 1);
            Stroke(mouse, "M 139,174 L 145,173 L 148,193", "#8F9998", 0.55, 0.42);
            Shape(mouse, "M 146,226 L 154,224 L 159,249 L 151,252 Z",
                Linear("#3E484B", "#202A2D", 0, 0, 1, 0), "#10181B", 1);
            Stroke(mouse, "M 148,229 L 153,228 L 157,246", "#7B8887", 0.55, 0.36);

            TextBlock name = new TextBlock
            {
                Text = "omr225", FontSize = 10.5, FontWeight = FontWeights.SemiBold,
                Foreground = Brush("#ADB5B1"), Opacity = 0.62,
                RenderTransform = new RotateTransform(11)
            };
            Canvas.SetLeft(name, 203); Canvas.SetTop(name, 194); mouse.Children.Add(name);
            for (int i = 0; i < 3; i++)
            {
                Line(mouse, 190 + i * 0.8, 237 + i * 13, 193 + i * 0.8, 237 + i * 13, "#48D9E0", 1.3, 0.75 - i * 0.12);
                Line(mouse, 195 + i * 0.8, 235 + i * 13, 196 + i * 0.8, 240 + i * 13, "#48D9E0", 0.8, 0.75 - i * 0.12);
            }
            Stroke(mouse, "M 190,280 L 194,282 L 191,284", "#43D6D9", 1, 0.66);

            // Callouts remain outside the shell, leaving the actual parts visible.
            if (select == null)
                return new Viewbox { Child = canvas, Stretch = Stretch.Uniform, MaxHeight = 360 };
            AddMarker(canvas, 0, 128, 45, 209, 48, selected, select, UiLanguage.T("左鍵"));
            AddMarker(canvas, 1, 389, 83, 326, 66, selected, select, UiLanguage.T("右鍵"));
            AddMarker(canvas, 2, 352, 34, 279, 82, selected, select, UiLanguage.T("中鍵／主滾輪"));
            AddMarker(canvas, 3, 66, 177, 178, 184, selected, select, UiLanguage.T("前進鍵"));
            AddMarker(canvas, 4, 65, 280, 188, 239, selected, select, UiLanguage.T("後退鍵"));
            AddMarker(canvas, 5, 390, 151, 290, 138, selected, select, "DPI+");
            AddMarker(canvas, 6, 390, 199, 297, 175, selected, select, "DPI−");
            AddMarker(canvas, 7, 66, 211, 183, 200, selected, select, UiLanguage.T("向左捲動"));
            AddMarker(canvas, 8, 66, 244, 185, 212, selected, select, UiLanguage.T("向右捲動"));
            return new Viewbox
            {
                Child = canvas, Stretch = Stretch.Uniform, MaxHeight = 406,
                HorizontalAlignment = HorizontalAlignment.Center
            };
        }

        private static void AddMarker(Canvas canvas, int index, double x, double y,
            double targetX, double targetY, int selected, Action<int> select, string name)
        {
            bool active = index == selected;
            string color = active ? "#C8EF87" : "#8DA49A";
            bool left = x < targetX;
            double edge = x + (left ? 15 : -15), bend = targetX + (left ? -17 : 17);
            Path leader = new Path
            {
                Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "M {0},{1} L {2},{1} L {3},{4}", edge, y, bend, targetX, targetY)),
                Stroke = Brush(color), StrokeThickness = active ? 1.3 : 0.9,
                Opacity = active ? 0.95 : 0.6, IsHitTestVisible = false
            };
            canvas.Children.Add(leader);
            Ellipse anchor = new Ellipse { Width = active ? 5 : 3.5, Height = active ? 5 : 3.5, Fill = Brush(color), IsHitTestVisible = false };
            Canvas.SetLeft(anchor, targetX - anchor.Width / 2); Canvas.SetTop(anchor, targetY - anchor.Height / 2);
            canvas.Children.Add(anchor);
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(15));
            border.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            FrameworkElementFactory content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);
            Button marker = new Button
            {
                Content = (index + 1).ToString(), Width = 30, Height = 30, MinHeight = 0,
                FontSize = 12, FontWeight = FontWeights.SemiBold,
                Background = Brush(active ? "#C8EF87" : "#17251F"), Foreground = Brush(active ? "#1B2A1D" : "#E0EBDF"),
                BorderBrush = Brush(active ? "#DAF8AD" : "#647D6C"), Cursor = System.Windows.Input.Cursors.Hand,
                Template = new ControlTemplate(typeof(Button)) { VisualTree = border },
                ToolTip = (index + 1) + " · " + name, Padding = new Thickness(0)
            };
            Action updateMarker = delegate
            {
                bool highlight = marker.IsMouseOver || marker.IsKeyboardFocused;
                marker.BorderBrush = Brush(highlight ? "#DEF7B9" : active ? "#DAF8AD" : "#647D6C");
                leader.Opacity = active || highlight ? 1 : 0.6;
                leader.StrokeThickness = active || highlight ? 1.6 : 0.9;
            };
            marker.MouseEnter += delegate { updateMarker(); };
            marker.MouseLeave += delegate { updateMarker(); };
            marker.GotKeyboardFocus += delegate { updateMarker(); };
            marker.LostKeyboardFocus += delegate { updateMarker(); };
            marker.Click += delegate { if (select != null) select(index); };
            System.Windows.Automation.AutomationProperties.SetName(marker, UiLanguage.T("按鍵 ") + (index + 1) + "，" + name);
            Canvas.SetLeft(marker, x - 15); Canvas.SetTop(marker, y - 15); canvas.Children.Add(marker);
        }

        private static Path Shape(Canvas canvas, string geometry, Brush fill, string stroke, double width)
        { return ShapeBrush(canvas, geometry, fill, stroke == null ? null : Brush(stroke), width); }

        private static Path ShapeBrush(Canvas canvas, string geometry, Brush fill, Brush stroke, double width)
        {
            Path path = new Path
            {
                Data = Geometry.Parse(geometry), Fill = fill, Stroke = stroke, StrokeThickness = width,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
            canvas.Children.Add(path); return path;
        }

        private static void Stroke(Canvas canvas, string geometry, string color, double width, double opacity)
        { Path path = Shape(canvas, geometry, null, color, width); path.Opacity = opacity; }

        private static void Line(Canvas canvas, double x1, double y1, double x2, double y2, string color, double width, double opacity)
        {
            canvas.Children.Add(new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = Brush(color), StrokeThickness = width, Opacity = opacity,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
        }

        private static LinearGradientBrush Linear(string start, string end, double x1, double y1, double x2, double y2)
        { return new LinearGradientBrush(ColorOf(start), ColorOf(end), new Point(x1, y1), new Point(x2, y2)); }

        private static RadialGradientBrush Radial(string centre, string edge, double x, double y, double rx, double ry)
        {
            return new RadialGradientBrush(ColorOf(centre), ColorOf(edge))
            { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = rx, RadiusY = ry };
        }

        private static Color ColorOf(string color) { return (Color)ColorConverter.ConvertFromString(color); }
        private static SolidColorBrush Brush(string color) { return new SolidColorBrush(ColorOf(color)); }
    }
}

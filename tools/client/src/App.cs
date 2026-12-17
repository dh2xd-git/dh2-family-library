// =====================================================================
//  dh2 Library (add-in người dùng) — App.cs
//  Tab "dh2 Library" trên ribbon Revit (Revit 2020 trở lên):
//    [Thư viện family]  Thư viện · Dán từ web
//    [Web]              Mở web · Cài đặt
//  Không có chức năng upload/quản trị: dành cho người dùng thư viện.
//  Icon vẽ bằng code, không cần file ảnh.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;
using Color = System.Windows.Media.Color;

namespace Dh2.LibraryClient
{
    public class App : IExternalApplication
    {
        public const string TabName = "dh2 Library";

        public Result OnStartup(UIControlledApplication app)
        {
            try { app.CreateRibbonTab(TabName); } catch { /* tab đã có */ }
            const string ALWAYS = "Dh2.LibraryClient.AlwaysAvailable";
            // Tông "Aqua Splash" giống trang web: nền xanh ngọc, nét vẽ xanh than
            Color aqua = C(0x85, 0xce, 0xd1), aquaLight = C(0xb6, 0xe2, 0xe3);

            RibbonPanel lib = app.CreateRibbonPanel(TabName, "Thư viện family");
            lib.AddItem(Btn("dh2LibBrowse", "Thư viện", typeof(LibraryCommand), "library", aqua,
                "Mở dh2 Family Library ngay trong Revit: tìm family, xem ảnh, chọn type rồi đặt vào dự án.",
                "Family được tải từ web về máy một lần, lần sau dùng lại ngay. Có thể duyệt khi chưa mở dự án.", ALWAYS));
            lib.AddItem(Btn("dh2LibPaste", "Dán\ntừ web", typeof(PasteFromWebCommand), "clipboard", aqua,
                "Trên web: chỉnh thông số family rồi bấm \"Copy thông số cho Revit\". Bấm nút này để tạo type mới đúng thông số đó, xem hình thật rồi đặt.", null));

            RibbonPanel web = app.CreateRibbonPanel(TabName, "Web");
            web.AddStackedItems(
                Btn("dh2LibWeb", "Mở web", typeof(OpenWebCommand), "globe", aquaLight, "Mở thư viện trên trình duyệt (xem 3D, hình chiếu, chỉnh thông số).", null, ALWAYS),
                Btn("dh2LibSettings", "Cài đặt", typeof(SettingsCommand), "gear", aquaLight, "Địa chỉ thư viện, file đã tải về máy, phiên bản add-in.", null, ALWAYS));
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication app) => Result.Succeeded;

        static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

        static PushButtonData Btn(string name, string text, Type cmd, string glyph, Color color, string tip, string longTip, string availability = null)
        {
            var d = new PushButtonData(name, text, cmd.Assembly.Location, cmd.FullName)
            {
                ToolTip = tip,
                LargeImage = Icon(glyph, color, 32),
                Image = Icon(glyph, color, 16)
            };
            if (!string.IsNullOrEmpty(longTip)) d.LongDescription = longTip;
            if (availability != null) d.AvailabilityClassName = availability;
            return d;
        }

        /// <summary>Hình vẽ trên lưới 24×24 (cú pháp như SVG path).</summary>
        static readonly Dictionary<string, string> Paths = new Dictionary<string, string>
        {
            ["library"]   = "M4 4 H8 V20 H4 Z M10 4 H14 V20 H10 Z M15.5 5.5 L19 4.6 L22 19 L18.5 20 Z",          // giá sách
            ["clipboard"] = "M6 5 H18 V21 H6 Z M9 3 H15 V7 H9 Z M9 14 L11 16.5 L15.5 11.5",                     // bảng kẹp + tích
            ["globe"]     = "M12 3 A9 9 0 1 0 12.01 3 Z M12 3 C8 7 8 17 12 21 M12 3 C16 7 16 17 12 21 M3 12 H21", // web
            ["gear"]      = "M12 8.5 A3.5 3.5 0 1 0 12.01 8.5 Z M12 2.5 V5.5 M12 18.5 V21.5 M2.5 12 H5.5 M18.5 12 H21.5 M5.3 5.3 L7.4 7.4 M16.6 16.6 L18.7 18.7 M5.3 18.7 L7.4 16.6 M16.6 7.4 L18.7 5.3"
        };

        static readonly Color Ink = Color.FromRgb(0x11, 0x29, 0x3a);   // xanh than của web

        /// <summary>Icon: ô bo góc xanh ngọc (sáng dần lên trên, viền mảnh) + hình vẽ nét xanh than.</summary>
        static BitmapSource Icon(string key, Color bg, int size)
        {
            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                double r = size * 0.24;
                Color top = Color.FromRgb((byte)(bg.R + (255 - bg.R) * 0.35), (byte)(bg.G + (255 - bg.G) * 0.35), (byte)(bg.B + (255 - bg.B) * 0.35));
                var fill = new LinearGradientBrush(top, bg, 90);
                var edge = new Pen(new SolidColorBrush(Color.FromArgb(0x55, Ink.R, Ink.G, Ink.B)), size <= 16 ? 0.8 : 1.0);
                double h = edge.Thickness / 2;
                dc.DrawRoundedRectangle(fill, edge, new Rect(h, h, size - 2 * h, size - 2 * h), r, r);
                double s = size * 0.72 / 24, off = (size - 24 * s) / 2;
                dc.PushTransform(new TranslateTransform(off, off));
                dc.PushTransform(new ScaleTransform(s, s));
                var pen = new Pen(new SolidColorBrush(Ink), size <= 16 ? 2.8 : 2.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                pen.Freeze();
                dc.DrawGeometry(null, pen, Geometry.Parse(Paths[key]));
                dc.Pop(); dc.Pop();
            }
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }
    }
}

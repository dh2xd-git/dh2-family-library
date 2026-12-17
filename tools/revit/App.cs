// =====================================================================
//  dh2 Family Library — App.cs
//  Tạo tab riêng "dh2 Git" trên ribbon Revit:
//    [Thư viện]    Upload family · Xoá khỏi web · Xuất hàng loạt
//    [Dùng family] Apply từ web · Preview family
//    [Web]         Mở thư viện · Builder trực quan
//  Icon vẽ bằng code (nét trắng trên nền màu), không cần file ảnh đi kèm.
//  Thường được Dh2.GitLoader.dll nạp từ bộ nhớ (cập nhật không cần tắt Revit), xem tools/shared/Loader.cs.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace Dh2.FamilyLibrary
{
    public class App : IExternalApplication
    {
        public const string TabName = "dh2 Git";

        /// <summary>
        /// Do loader (Dh2.GitLoader.dll) gán khi nạp bản core từ bộ nhớ: nút ribbon trỏ tới
        /// [assembly, class lệnh, class luôn-bấm-được] của loader. Null = Revit nạp thẳng DLL này.
        /// </summary>
        public static Func<Type, bool, string[]> CommandTarget;

        /// <summary>Bố cục ribbon: (nhóm, các nút). 1 nút = nút lớn, 2–3 nút = xếp chồng.</summary>
        static List<KeyValuePair<string, PushButtonData[]>> Layout()
        {
            const string ALWAYS = "always";
            Color blue = C(0x2f, 0x8f, 0xdc), red = C(0xc6, 0x28, 0x28), slate = C(0x22, 0x30, 0x3f),
                  green = C(0x15, 0x80, 0x3d), amber = C(0xd9, 0x77, 0x06), teal = C(0x0e, 0x74, 0x90), navy = C(0x0b, 0x1f, 0x4b);
            var L = new List<KeyValuePair<string, PushButtonData[]>>();
            void Add(string panel, params PushButtonData[] items) => L.Add(new KeyValuePair<string, PushButtonData[]>(panel, items));

            Add("Thư viện", Btn("dh2Upload", "Upload\nfamily", typeof(UploadFamilyCommand), "upload", blue,
                "Đưa family đang mở (Family Editor) hoặc family đang chọn (project) lên dh2 Family Library.",
                "Tự xuất thông số, ảnh, hình 3D và builder tự động. Ô \"Ghi đè lên\" tự chọn family cùng tên file để cập nhật bản cũ."));
            Add("Thư viện",
                Btn("dh2UploadObj", "Upload đối tượng", typeof(UploadElementsCommand), "objects", blue,
                    "Upload đối tượng hệ thống đang chọn trong project: lan can, vách kính, cầu thang, ống gió, ống nước, tường…",
                    "Đối tượng được chép sang một file .rvt nhỏ kèm hình 3D và ảnh. Người dùng đặt vào project khác bằng add-in dh2 Library (chọn điểm trên mặt bằng)."),
                Btn("dh2Remove", "Xoá khỏi web", typeof(RemoveFamilyCommand), "trash", red,
                    "Chọn family trong danh sách để xoá khỏi web (xoá cả file .rfa trên GitHub Releases).", null, ALWAYS),
                Btn("dh2Export", "Xuất hàng loạt", typeof(ExportLibraryCommand), "layers", slate,
                    "Xuất hàng loạt mọi family trong D:\\dh2-library\\rfa (chưa có thì tự tạo cấu trúc mẫu) rồi đưa lên web.", null, ALWAYS));
            Add("Dùng family", Btn("dh2Apply", "Apply\ntừ web", typeof(ApplyFromClipboardCommand), "clipboard", green,
                "Trên web bấm \"Copy thông số cho Revit\", rồi bấm nút này: tải family, tạo type mới theo thông số, xem Preview rồi Place.", null));
            Add("Dùng family", Btn("dh2Preview", "Preview\nfamily", typeof(PreviewLocalFamilyCommand), "cube", amber,
                "Mở 1 file .rfa trên máy trong cửa sổ Preview: chỉnh thông số, xem hình thật, rồi Place.", null));
            Add("Web", Btn("dh2Open", "Mở\nthư viện", typeof(OpenLibraryCommand), "globe", teal,
                "Mở dh2 Family Library trên trình duyệt.", null, ALWAYS));
            Add("Web", Btn("dh2Builder", "Builder\ntrực quan", typeof(OpenBuilderCommand), "shapes", navy,
                "Mở trang Builder trực quan: tạo builder để chỉnh tham số family trên web.", null, ALWAYS));
            return L;
        }

        public Result OnStartup(UIControlledApplication app)
        {
            try { app.CreateRibbonTab(TabName); } catch { /* tab đã tồn tại */ }
            var panels = new Dictionary<string, RibbonPanel>();
            foreach (var g in Layout())
            {
                if (!panels.TryGetValue(g.Key, out RibbonPanel p)) panels[g.Key] = p = app.CreateRibbonPanel(TabName, g.Key);
                var it = g.Value;
                if (it.Length == 1) p.AddItem(it[0]);
                else if (it.Length == 2) p.AddStackedItems(it[0], it[1]);
                else p.AddStackedItems(it[0], it[1], it[2]);
            }
            return Result.Succeeded;
        }

        /// <summary>Loader gọi sau khi nạp bản mới lúc Revit đang mở: cập nhật chữ/icon/ghi chú; nút mới thêm vào cuối nhóm.</summary>
        public static void Refresh(UIApplication uiapp)
        {
            var panels = uiapp.GetRibbonPanels(TabName);
            foreach (var g in Layout())
            {
                RibbonPanel p = panels.FirstOrDefault(x => x.Name == g.Key);
                if (p == null) { p = uiapp.CreateRibbonPanel(TabName, g.Key); panels.Add(p); }
                foreach (PushButtonData d in g.Value)
                {
                    var b = p.GetItems().OfType<PushButton>().FirstOrDefault(x => x.Name == d.Name);
                    if (b == null) { p.AddItem(d); continue; }
                    b.ItemText = d.Text; b.ToolTip = d.ToolTip;
                    if (!string.IsNullOrEmpty(d.LongDescription)) b.LongDescription = d.LongDescription;
                    b.LargeImage = d.LargeImage; b.Image = d.Image;
                }
            }
        }

        public Result OnShutdown(UIControlledApplication app) => Result.Succeeded;

        static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

        static PushButtonData Btn(string name, string text, Type cmd, string glyph, Color color, string tip, string longTip, string availability = null)
        {
            string[] t = CommandTarget?.Invoke(cmd, availability != null)
                         ?? new[] { cmd.Assembly.Location, cmd.FullName, availability != null ? typeof(AlwaysAvailable).FullName : null };
            availability = t[2];
            var d = new PushButtonData(name, text, t[0], t[1])
            {
                ToolTip = tip,
                LargeImage = Icon(glyph, color, 32),
                Image = Icon(glyph, color, 16)
            };
            if (!string.IsNullOrEmpty(longTip)) d.LongDescription = longTip;
            if (availability != null) d.AvailabilityClassName = availability;
            return d;
        }

        /// <summary>Hình vẽ icon trên lưới 24×24 (nét trắng, cú pháp giống SVG path).</summary>
        static readonly System.Collections.Generic.Dictionary<string, string> Paths = new System.Collections.Generic.Dictionary<string, string>
        {
            ["upload"]    = "M12 15 V4 M7 9 L12 4 L17 9 M4 14 V19 H20 V14",                                   // khay + mũi tên lên
            ["trash"]     = "M4 7 H20 M9 7 V4 H15 V7 M6 7 L7 20 H17 L18 7 M10 11 V16 M14 11 V16",           // thùng rác
            ["objects"]   = "M3 20 H21 M5 20 V9 H9 V20 M12 20 V5 H16 V20 M5 13 H9 M12 9 H16 M12 13 H16 M18 20 V12 H21",   // lan can / ống / tường
            ["layers"]    = "M12 3 L21 8 L12 13 L3 8 Z M3 12 L12 17 L21 12 M3 16 L12 21 L21 16",            // nhiều lớp = hàng loạt
            ["clipboard"] = "M6 5 H18 V21 H6 Z M9 3 H15 V7 H9 Z M9 14 L11 16.5 L15.5 11.5",                 // bảng kẹp + dấu tích
            ["cube"]      = "M12 3 L20 7.5 V16.5 L12 21 L4 16.5 V7.5 Z M4 7.5 L12 12 L20 7.5 M12 12 V21",   // khối 3D
            ["globe"]     = "M12 3 A9 9 0 1 0 12.01 3 Z M12 3 C8 7 8 17 12 21 M12 3 C16 7 16 17 12 21 M3 12 H21", // quả địa cầu = web
            ["shapes"]    = "M4 13 H11 V20 H4 Z M16.5 13 A3.5 3.5 0 1 0 16.51 13 Z M7.5 4 L11 10 H4 Z M17 3.5 V10.5 M13.5 7 H20.5" // khối hình = builder
        };

        /// <summary>Icon: ô vuông bo góc màu + hình vẽ nét trắng.</summary>
        static BitmapSource Icon(string key, Color bg, int size)
        {
            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                double r = size * 0.22;
                dc.DrawRoundedRectangle(new SolidColorBrush(bg), null, new Rect(0, 0, size, size), r, r);
                double s = size * 0.74 / 24, off = (size - 24 * s) / 2;
                dc.PushTransform(new TranslateTransform(off, off));
                dc.PushTransform(new ScaleTransform(s, s));
                var pen = new Pen(Brushes.White, size <= 16 ? 2.6 : 2.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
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

    /// <summary>Cho phép bấm nút kể cả khi chưa mở file nào.</summary>
    public class AlwaysAvailable : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication app, Autodesk.Revit.DB.CategorySet selected) => true;
    }

    [Transaction(TransactionMode.ReadOnly)]
    public class OpenLibraryCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, Autodesk.Revit.DB.ElementSet elements)
        {
            Process.Start(new ProcessStartInfo(GitHubLibrary.PagesUrlFor(LibrarySettings.Load().Repo)) { UseShellExecute = true });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public class OpenBuilderCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, Autodesk.Revit.DB.ElementSet elements)
        {
            Process.Start(new ProcessStartInfo(GitHubLibrary.PagesUrlFor(LibrarySettings.Load().Repo) + "builder.html") { UseShellExecute = true });
            return Result.Succeeded;
        }
    }
}

// =====================================================================
//  dh2 Library — TabLogo.cs
//  Trên thanh tab ribbon: hiện [logo dh2 xanh ngọc] + "Library" thay cho chữ "dh2 Library"
//  (tên tab thật trong Revit vẫn là "dh2 Library").
//  Revit API không có icon cho tab, nên tìm chỗ hiển thị tên tab trong giao diện WPF
//  của ribbon (Autodesk.Windows.ComponentManager.Ribbon, lấy qua reflection) rồi chèn hình.
//  Tên tab có thể nằm trong TextBlock, AccessText hoặc ContentPresenter tuỳ phiên bản Revit:
//  xử lý cả ba. Revit vẽ lại thanh tab thì lần rảnh kế tiếp tự gắn lại.
//  Không tìm thấy: ghi file chẩn đoán %LocalAppData%\dh2\Library\tab-logo.txt (một lần mỗi phiên).
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Autodesk.Revit.UI;

namespace Dh2.LibraryClient
{
    static class TabLogo
    {
        const string Mark = "dh2-tab-logo";            // khoá dùng chung giữa các bản core (AppDomain)
        const string Cur = "dh2-tab-logo:3";           // nhãn gắn trên phần tử; đổi kiểu logo thì tăng số
        const string Shown = "Library";                // chữ hiện cạnh logo (logo thay cho chữ "dh2")
        static bool Tagged(object tag) => tag is string t && (t == Mark || t.StartsWith(Mark + ":"));   // cả nhãn của bản 1.1.3
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static long _next;
        static int _tries;
        static bool _dumped;

        public static void Hook(UIControlledApplication app) { int g = Claim(); app.Idling += (s, e) => OnIdle(g); }
        public static void Hook(UIApplication app) { int g = Claim(); app.Idling += (s, e) => OnIdle(g); try { Apply(); } catch { } }

        static int Claim()
        {
            // dùng chung giữa các bản core đã nạp trong phiên Revit: chỉ bản mới nhất làm việc
            int g = (AppDomain.CurrentDomain.GetData(Mark) as int? ?? 0) + 1;
            AppDomain.CurrentDomain.SetData(Mark, g);
            return g;
        }

        static void OnIdle(int g)
        {
            if (g != (AppDomain.CurrentDomain.GetData(Mark) as int? ?? 0)) return;
            long now = Clock.ElapsedMilliseconds;
            if (now < _next) return;
            _next = now + 2000;
            try { Apply(); } catch (Exception ex) { Dump(null, "Lỗi: " + ex); }
        }

        static DependencyObject Ribbon()
        {
            Type cm = Type.GetType("Autodesk.Windows.ComponentManager, AdWindows", false);
            return cm?.GetProperty("Ribbon")?.GetValue(null) as DependencyObject;
        }

        static void Apply()
        {
            DependencyObject ribbon = Ribbon();
            if (ribbon == null) { if (++_tries == 5) Dump(null, "Không lấy được Autodesk.Windows.ComponentManager.Ribbon"); return; }

            int found = 0;
            foreach (var d in Walk(ribbon).ToList())
            {
                switch (d)
                {
                    case StackPanel row when Tagged(row.Tag):
                        found++;                                                  // đã gắn từ lần trước
                        if (row.Tag as string != Cur)                             // kiểu logo cũ -> làm lại
                        {
                            double fs = (row.Children.OfType<TextBlock>().FirstOrDefault()?.FontSize) ?? 12;
                            Fill(row, fs);
                        }
                        break;
                    case TextBlock old when Tagged(old.Tag):
                        found++;
                        if (old.Tag as string != Cur) Inline(old);
                        break;
                    case TextBlock tb when tb.Text == App.TabName:
                        found++;
                        if (tb.TemplatedParent is AccessText) break;             // xử lý ở AccessText
                        Inline(tb);
                        break;
                    case AccessText at when at.Text == App.TabName:
                        found++;
                        Wrap(at);
                        break;
                    case ContentPresenter cp when cp.Content as string == App.TabName:
                        found++;
                        Wrap(cp);
                        break;
                }
            }
            if (found == 0 && ++_tries >= 3) Dump(ribbon, "Không thấy chữ \"" + App.TabName + "\" trong ribbon");
        }

        static void Inline(TextBlock tb)
        {
            tb.Inlines.Clear();
            tb.Inlines.Add(new InlineUIContainer(Logo(tb.FontSize)) { BaselineAlignment = BaselineAlignment.Center });
            tb.Inlines.Add(new Run(Shown));
            tb.Tag = Cur;
        }

        /// <summary>Thay nội dung chữ bằng [logo + chữ] ở ContentPresenter/ContentControl gần nhất.</summary>
        static bool Wrap(FrameworkElement el)
        {
            DependencyObject p = el;
            for (int i = 0; i < 6 && p != null; i++, p = VisualTreeHelper.GetParent(p))
            {
                double fs = (el as AccessText)?.FontSize ?? (p as Control)?.FontSize ?? 12;
                if (p is ContentPresenter cp && cp.Content as string == App.TabName) { cp.Content = Row(fs); return true; }
                if (p is ContentControl cc && cc.Content as string == App.TabName) { cc.Content = Row(fs); return true; }
            }
            return false;
        }

        static StackPanel Row(double fs)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            Fill(row, fs);
            return row;
        }

        static void Fill(StackPanel row, double fs)
        {
            row.Children.Clear();
            row.Children.Add(Logo(fs));
            row.Children.Add(new TextBlock { Text = Shown, VerticalAlignment = VerticalAlignment.Center });
            row.Tag = Cur;
        }

        /// <summary>Màu logo trên tab: xanh ngọc đậm, đọc rõ trên ribbon tối lẫn sáng.</summary>
        static readonly Color TabColor = Color.FromRgb(0x2e, 0xa3, 0xa8);

        static FrameworkElement Logo(double fontSize)
        {
            double h = Math.Max(11, Math.Min(16, (double.IsNaN(fontSize) ? 12 : fontSize) + 1));
            var brush = new SolidColorBrush(TabColor); brush.Freeze();
            // chỉ hình logo, không nền
            return new System.Windows.Shapes.Path
            {
                Data = LibraryWindow.LogoGeometry, Fill = brush, Stretch = Stretch.Uniform,
                Height = h, Width = h * 1.29, Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center, SnapsToDevicePixels = true
            };
        }

        static IEnumerable<DependencyObject> Walk(DependencyObject root)
        {
            var stack = new Stack<DependencyObject>();
            stack.Push(root);
            int guard = 0;
            while (stack.Count > 0 && guard++ < 80000)
            {
                var d = stack.Pop();
                yield return d;
                if (d is StackPanel sp && Tagged(sp.Tag)) continue;   // đã gắn logo
                int n = 0;
                try { n = VisualTreeHelper.GetChildrenCount(d); } catch { }
                for (int i = n - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(d, i));
            }
        }

        /// <summary>Ghi các phần tử có chữ "dh2" và chuỗi cha của chúng, để tìm cách gắn logo cho phiên bản Revit này.</summary>
        static void Dump(DependencyObject ribbon, string why)
        {
            if (_dumped) return;
            _dumped = true;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("dh2 Library " + typeof(TabLogo).Assembly.GetName().Version + " · " + DateTime.Now + " · " + why);
                sb.AppendLine("Revit: " + Process.GetCurrentProcess().MainModule?.FileName);
                if (ribbon != null)
                {
                    sb.AppendLine("Ribbon: " + ribbon.GetType().FullName);
                    int n = 0;
                    foreach (var d in Walk(ribbon))
                    {
                        string t = TextOf(d);
                        if (t == null || t.IndexOf("dh2", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        sb.Append("• ").Append(d.GetType().FullName).Append(" \"").Append(t).Append("\"  <- ");
                        var p = VisualTreeHelper.GetParent(d);
                        for (int i = 0; i < 8 && p != null; i++, p = VisualTreeHelper.GetParent(p)) sb.Append(p.GetType().Name).Append(" <- ");
                        sb.AppendLine();
                        if (++n > 40) break;
                    }
                    if (n == 0) sb.AppendLine("(không phần tử nào có chữ dh2: tên tab được vẽ trực tiếp, không qua TextBlock)");
                }
                Directory.CreateDirectory(Library.Root);
                File.WriteAllText(Path.Combine(Library.Root, "tab-logo.txt"), sb.ToString(), new UTF8Encoding(true));
            }
            catch { }
        }

        static string TextOf(DependencyObject d)
        {
            switch (d)
            {
                case TextBlock tb: return tb.Text;
                case AccessText at: return at.Text;
                case ContentPresenter cp: return cp.Content as string ?? cp.Content?.ToString();
                case ContentControl cc: return cc.Content as string;
                default: return null;
            }
        }
    }
}

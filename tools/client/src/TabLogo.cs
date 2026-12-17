// =====================================================================
//  dh2 Library — TabLogo.cs
//  Gắn logo dh2 xanh ngọc bên cạnh chữ "dh2 Library" trên thanh tab ribbon.
//  Revit API không có icon cho tab, nên tìm ô chữ của tab trong giao diện WPF của ribbon
//  (Autodesk.Windows.ComponentManager.Ribbon, lấy qua reflection, không cần tham chiếu AdWindows)
//  rồi chèn hình vào trước chữ. Revit vẽ lại thanh tab (thu gọn ribbon, đổi giao diện…)
//  thì lần rảnh kế tiếp tự gắn lại. Không tìm thấy thì thôi, không ảnh hưởng gì.
// =====================================================================
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace Dh2.LibraryClient
{
    static class TabLogo
    {
        const string Mark = "dh2-tab-logo";
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static long _next;

        public static void Hook(UIControlledApplication app) { int g = Claim(); app.Idling += (s, e) => OnIdle(g); }
        public static void Hook(UIApplication app) { int g = Claim(); app.Idling += (s, e) => OnIdle(g); }

        static int Claim()
        {
            // dùng chung giữa các bản core đã nạp: chỉ bản mới nhất làm việc
            int g = (AppDomain.CurrentDomain.GetData(Mark) as int? ?? 0) + 1;
            AppDomain.CurrentDomain.SetData(Mark, g);
            return g;
        }

        static void OnIdle(int g)
        {
            if (g != (AppDomain.CurrentDomain.GetData(Mark) as int? ?? 0)) return;
            long now = Clock.ElapsedMilliseconds;
            if (now < _next) return;
            _next = now + 2500;               // kiểm tra nhẹ, 2,5 giây một lần
            try { Apply(); } catch { }
        }

        static void Apply()
        {
            Type cm = Type.GetType("Autodesk.Windows.ComponentManager, AdWindows", false);
            var ribbon = cm?.GetProperty("Ribbon")?.GetValue(null) as DependencyObject;
            if (ribbon == null) return;
            foreach (TextBlock tb in new System.Collections.Generic.List<TextBlock>(Find(ribbon)))
            {
                if (tb.Tag as string == Mark) continue;
                string text = tb.Text;
                tb.Inlines.Clear();
                var img = new System.Windows.Controls.Image
                {
                    Source = LibraryWindow.LogoIcon, Width = 14, Height = 14, Margin = new Thickness(0, 0, 5, 0),
                    SnapsToDevicePixels = true
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                tb.Inlines.Add(new InlineUIContainer(img) { BaselineAlignment = BaselineAlignment.Center });
                tb.Inlines.Add(new Run(text));
                tb.Tag = Mark;
            }
        }

        /// <summary>Các ô chữ đúng bằng tên tab (bỏ qua chữ đã gắn logo).</summary>
        static System.Collections.Generic.IEnumerable<TextBlock> Find(DependencyObject root)
        {
            var stack = new System.Collections.Generic.Stack<DependencyObject>();
            stack.Push(root);
            int guard = 0;
            while (stack.Count > 0 && guard++ < 60000)
            {
                var d = stack.Pop();
                if (d is TextBlock tb && tb.Tag as string != Mark && tb.Text == App.TabName) yield return tb;
                int n = 0;
                try { n = VisualTreeHelper.GetChildrenCount(d); } catch { }
                for (int i = 0; i < n; i++) stack.Push(VisualTreeHelper.GetChild(d, i));
            }
        }
    }
}

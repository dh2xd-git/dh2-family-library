// =====================================================================
//  dh2 Library (add-in người dùng) — SettingsWindow.cs
//  Địa chỉ thư viện · dung lượng file đã tải · phiên bản add-in.
// =====================================================================
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dh2.LibraryClient
{
    public class SettingsWindow : Window
    {
        public const string ReleasesUrl = "https://github.com/dh2xd-git/dh2-family-library/releases/tag/client";
        readonly ClientSettings _s;
        readonly TextBox _url = new TextBox();
        readonly TextBlock _cache = new TextBlock();

        public SettingsWindow(ClientSettings s)
        {
            _s = s;
            Title = "dh2 Library — Cài đặt";
            Width = 560; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Icon = LibraryWindow.LogoIcon;
            Background = LibraryWindow.B(LibraryWindow.Bg); FontFamily = new FontFamily("Segoe UI"); FontSize = 13; Foreground = LibraryWindow.B(LibraryWindow.Navy);

            var p = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };
            p.Children.Add(H("Địa chỉ thư viện"));
            p.Children.Add(new TextBlock { Text = "Trang web của thư viện (GitHub Pages). Đổi khi dùng thư viện của đơn vị khác.", Foreground = LibraryWindow.B(LibraryWindow.Mute), TextWrapping = TextWrapping.Wrap });
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var bDef = LibraryWindow.Btn("Mặc định", false); bDef.Margin = new Thickness(8, 0, 0, 0);
            bDef.Click += (o, e) => _url.Text = ClientSettings.DefaultUrl;
            DockPanel.SetDock(bDef, Dock.Right);
            row.Children.Add(bDef);
            _url.Text = s.LibraryUrl; _url.MinHeight = 34; _url.VerticalContentAlignment = VerticalAlignment.Center; _url.Padding = new Thickness(6, 0, 6, 0);
            row.Children.Add(_url);
            p.Children.Add(row);

            p.Children.Add(H("File đã tải về máy"));
            _cache.TextWrapping = TextWrapping.Wrap; _cache.Foreground = LibraryWindow.B(LibraryWindow.Mute);
            p.Children.Add(_cache);
            var cr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var bOpen = LibraryWindow.Btn("Mở thư mục", false);
            bOpen.Click += (o, e) => { Directory.CreateDirectory(Library.Root); Process.Start(new ProcessStartInfo(Library.Root) { UseShellExecute = true }); };
            var bClear = LibraryWindow.Btn("Xoá file đã tải", false); bClear.Margin = new Thickness(8, 0, 0, 0);
            bClear.Click += (o, e) =>
            {
                if (MessageBox.Show(this, "Xoá các file .rfa và ảnh đã tải? Lần sau dùng family nào sẽ tải lại family đó.", "dh2 Library", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                Library.ClearCache(); ShowCache();
            };
            cr.Children.Add(bOpen); cr.Children.Add(bClear);
            p.Children.Add(cr);

            p.Children.Add(H("Phiên bản"));
            var ver = typeof(SettingsWindow).Assembly.GetName().Version;
            p.Children.Add(new TextBlock { Text = $"dh2 Library add-in {ver.ToString(3)} · tab dh2 Library trên ribbon Revit", Foreground = LibraryWindow.B(LibraryWindow.Mute) });
            var bUp = LibraryWindow.Btn("Tải bản mới nhất", false); bUp.Margin = new Thickness(0, 8, 0, 0); bUp.HorizontalAlignment = HorizontalAlignment.Left;
            bUp.Click += (o, e) => LibraryWindow.Open(ReleasesUrl);
            p.Children.Add(bUp);

            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            var bCancel = LibraryWindow.Btn("Huỷ", false); bCancel.IsCancel = true; bCancel.MinWidth = 90;
            var bSave = LibraryWindow.Btn("Lưu", true); bSave.IsDefault = true; bSave.MinWidth = 90; bSave.Margin = new Thickness(8, 0, 0, 0);
            bSave.Click += (o, e) =>
            {
                _s.LibraryUrl = ClientSettings.Normalize(_url.Text);
                try { _s.Save(); DialogResult = true; }
                catch (Exception ex) { MessageBox.Show(this, "Không lưu được: " + ex.Message, "dh2 Library"); }
            };
            foot.Children.Add(bCancel); foot.Children.Add(bSave);
            p.Children.Add(foot);
            Content = p;
            ShowCache();
        }

        static TextBlock H(string t) => new TextBlock { Text = t, FontWeight = FontWeights.Bold, FontSize = 14.5, Margin = new Thickness(0, 14, 0, 4) };

        void ShowCache()
        {
            long b = 0; try { b = Library.CacheBytes(); } catch { }
            _cache.Text = $"{Library.Root}\nĐang dùng {(b / 1048576.0):0.0} MB. Family đã tải được dùng lại, chỉ tải lại khi thư viện có bản mới.";
        }
    }
}

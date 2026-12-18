// =====================================================================
//  dh2 Library (add-in người dùng) — LibraryWindow.cs
//  Cửa sổ duyệt thư viện ngay trong Revit:
//    trái  : cây thư mục (chỉ thư mục đã có family)
//    giữa  : danh sách family có ảnh nhỏ, ô tìm kiếm không phân biệt dấu
//    phải  : ảnh lớn, chọn type, nút Đặt / Chỉnh thông số / Load / Xem trên web
//  Cửa sổ chỉ tải file; việc load/đặt family làm SAU khi cửa sổ đóng (trong lệnh Revit).
//  Không dùng Revit API trong file này.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Dh2.LibraryClient
{
    public enum LibAction { None, Place, Edit, Load }

    public class LibraryWindow : Window
    {
        // ---- màu theo trang web (Aqua Splash) ----
        internal static readonly Color Navy = Color.FromRgb(0x11, 0x29, 0x3a), Aqua = Color.FromRgb(0x85, 0xce, 0xd1),
            AquaLight = Color.FromRgb(0xe0, 0xf3, 0xf4), Mid = Color.FromRgb(0x5d, 0x90, 0x92), Teal = Color.FromRgb(0x35, 0x52, 0x54),
            Bg = Color.FromRgb(0xf2, 0xf5, 0xf6), Line = Color.FromRgb(0xd6, 0xdf, 0xe2), Mute = Color.FromRgb(0x5b, 0x6f, 0x78);
        internal static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        // ---- kết quả trả về cho lệnh Revit ----
        public LibAction Action { get; private set; }
        public LibFamily Selected { get; private set; }
        public string SelectedType { get; private set; }
        public string FilePath { get; private set; }
        public LibCatalog Catalog { get; private set; }

        readonly ClientSettings _settings;
        readonly string _docTitle;           // null = chưa mở dự án nào
        readonly TextBox _search = new TextBox();
        readonly TextBlock _placeholder = new TextBlock();
        readonly TreeView _tree = new TreeView();
        readonly ListBox _list = new ListBox();
        readonly TextBlock _crumb = new TextBlock();
        readonly TextBlock _status = new TextBlock();
        readonly Image _big = new Image();
        readonly TextBlock _dName = new TextBlock(), _dFile = new TextBlock(), _dInfo = new TextBlock(), _dMsg = new TextBlock();
        readonly WrapPanel _dTags = new WrapPanel();
        readonly ComboBox _dType = new ComboBox();
        readonly Button _bPlace, _bEdit, _bLoad, _bWeb;
        readonly ProgressBar _prog = new ProgressBar();
        readonly StackPanel _detail = new StackPanel();
        readonly TextBlock _empty = new TextBlock();
        readonly DispatcherTimer _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        readonly Dictionary<string, BitmapSource> _thumbs = new Dictionary<string, BitmapSource>();
        string _folder = "";
        bool _busy;

        public LibraryWindow(ClientSettings settings, string docTitle)
        {
            _settings = settings; _docTitle = docTitle;
            Title = "dh2 Family Library";
            Width = 1240; Height = 780; MinWidth = 900; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = B(Bg); FontFamily = new FontFamily("Segoe UI"); FontSize = 13; Foreground = B(Navy);
            UseLayoutRounding = true;
            Icon = LogoIcon;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ---------------- đầu trang ----------------
            var head = new Grid { Background = Brushes.White, Margin = new Thickness(0) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 10, 22, 10), VerticalAlignment = VerticalAlignment.Center };
            brandRow.Children.Add(new System.Windows.Shapes.Path { Data = LogoGeometry, Fill = B(Navy), Width = 46, Height = 36, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center, SnapsToDevicePixels = true });
            var brand = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandRow.Children.Add(brand);
            var t1 = new TextBlock { FontSize = 20, FontWeight = FontWeights.Bold };
            t1.Inlines.Add(new System.Windows.Documents.Run("dh2 ") { Foreground = B(Mid) });
            t1.Inlines.Add(new System.Windows.Documents.Run("Family Library"));
            brand.Children.Add(t1);
            brand.Children.Add(new TextBlock { Text = "Thư viện family Revit · lấy thẳng từ web về dự án", Foreground = B(Mute), FontSize = 12 });
            head.Children.Add(brandRow);

            var sbox = new Border { Margin = new Thickness(0, 12, 12, 12), Background = B(Bg), BorderBrush = B(Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Height = 38 };
            var sg = new Grid();
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            sg.ColumnDefinitions.Add(new ColumnDefinition());
            var mag = new System.Windows.Shapes.Path { Data = Geometry.Parse("M11 4a7 7 0 1 0 0.01 0Z M16 16 L21 21"), Stroke = B(Mute), StrokeThickness = 2, Width = 16, Height = 16, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sg.Children.Add(mag);
            _search.BorderThickness = new Thickness(0); _search.Background = Brushes.Transparent; _search.VerticalContentAlignment = VerticalAlignment.Center; _search.FontSize = 14;
            _placeholder.Text = "Tìm theo tên, mã, hãng, loại… (gõ không dấu cũng được)"; _placeholder.Foreground = B(Mute); _placeholder.IsHitTestVisible = false; _placeholder.VerticalAlignment = VerticalAlignment.Center; _placeholder.Margin = new Thickness(3, 0, 0, 0); _placeholder.FontSize = 14;
            Grid.SetColumn(_search, 1); Grid.SetColumn(_placeholder, 1);
            sg.Children.Add(_search); sg.Children.Add(_placeholder);
            sbox.Child = sg;
            Grid.SetColumn(sbox, 1);
            head.Children.Add(sbox);

            var hb = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 16, 12) };
            var bRefresh = Btn("Làm mới", false); bRefresh.Click += async (s, e) => await LoadAsync();
            var bSite = Btn("Mở web", false); bSite.Margin = new Thickness(8, 0, 0, 0); bSite.Click += (s, e) => Open(_settings.LibraryUrl);
            hb.Children.Add(bRefresh); hb.Children.Add(bSite);
            Grid.SetColumn(hb, 2);
            head.Children.Add(hb);
            var headWrap = new Border { Child = head, BorderBrush = B(Line), BorderThickness = new Thickness(0, 0, 0, 1) };
            root.Children.Add(headWrap);

            // ---------------- thân ----------------
            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // cây thư mục
            var left = new DockPanel { Background = B(AquaLight) };
            left.Children.Add(Dock(new TextBlock { Text = "THƯ MỤC", FontWeight = FontWeights.SemiBold, FontSize = 12, Foreground = B(Mute), Margin = new Thickness(14, 14, 0, 6) }, System.Windows.Controls.Dock.Top));
            _tree.Background = Brushes.Transparent; _tree.BorderThickness = new Thickness(0); _tree.Padding = new Thickness(6, 0, 6, 8);
            _tree.SelectedItemChanged += (s, e) => { if (_tree.SelectedItem is TreeViewItem ti) { _folder = ti.Tag as string ?? ""; Refresh(); } };
            left.Children.Add(_tree);
            body.Children.Add(left);

            // danh sách
            var mid = new DockPanel { Margin = new Thickness(14, 12, 10, 12) };
            _crumb.Margin = new Thickness(2, 0, 0, 8); _crumb.Foreground = B(Mute);
            mid.Children.Add(Dock(_crumb, System.Windows.Controls.Dock.Top));
            _list.BorderThickness = new Thickness(0); _list.Background = Brushes.Transparent;
            _list.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(_list, true);
            _list.SelectionChanged += (s, e) => ShowDetail((_list.SelectedItem as ListBoxItem)?.Tag as LibFamily);
            _list.MouseDoubleClick += async (s, e) => { if (_list.SelectedItem != null) await Do(LibAction.Place); };
            _list.KeyDown += async (s, e) => { if (e.Key == Key.Enter && _list.SelectedItem != null) { e.Handled = true; await Do(LibAction.Place); } };
            var lg = new Grid();
            lg.Children.Add(_list);
            _empty.Text = "Đang tải thư viện…"; _empty.Foreground = B(Mute); _empty.HorizontalAlignment = HorizontalAlignment.Center; _empty.Margin = new Thickness(0, 40, 0, 0); _empty.TextWrapping = TextWrapping.Wrap; _empty.TextAlignment = TextAlignment.Center;
            lg.Children.Add(_empty);
            mid.Children.Add(lg);
            Grid.SetColumn(mid, 1);
            body.Children.Add(mid);

            // chi tiết
            var right = new Border { Background = Brushes.White, BorderBrush = B(Line), BorderThickness = new Thickness(1, 0, 0, 0) };
            var rs = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _detail };
            _detail.Margin = new Thickness(18, 16, 18, 16);
            right.Child = rs;
            Grid.SetColumn(right, 2);
            body.Children.Add(right);

            var bigFrame = new Border { Height = 230, Background = B(AquaLight), CornerRadius = new CornerRadius(14), Child = _big, Padding = new Thickness(10) };
            _big.Stretch = Stretch.Uniform; RenderOptions.SetBitmapScalingMode(_big, BitmapScalingMode.HighQuality);
            _detail.Children.Add(bigFrame);
            _dName.FontSize = 19; _dName.FontWeight = FontWeights.Bold; _dName.TextWrapping = TextWrapping.Wrap; _dName.Margin = new Thickness(0, 14, 0, 2);
            _dFile.Foreground = B(Mute); _dFile.TextWrapping = TextWrapping.Wrap;
            _dTags.Margin = new Thickness(0, 8, 0, 0);
            _detail.Children.Add(_dName); _detail.Children.Add(_dFile); _detail.Children.Add(_dTags);
            _detail.Children.Add(new TextBlock { Text = "Type", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 4) });
            _dType.MinHeight = 32; _dType.Padding = new Thickness(6, 4, 6, 4);
            _detail.Children.Add(_dType);
            _dInfo.Foreground = B(Mute); _dInfo.TextWrapping = TextWrapping.Wrap; _dInfo.Margin = new Thickness(0, 8, 0, 4); _dInfo.FontSize = 12;
            _detail.Children.Add(_dInfo);

            _bPlace = Btn("Đặt vào dự án", true); _bPlace.ToolTip = "Tải family (nếu chưa có), load vào dự án rồi click để đặt. Phím tắt: Enter hoặc nhấp đúp vào danh sách.";
            _bEdit = Btn("Chỉnh thông số rồi đặt…", false); _bEdit.ToolTip = "Mở cửa sổ xem hình thật của family, sửa thông số, đặt tên type mới rồi đặt.";
            _bLoad = Btn("Chỉ load vào dự án", false); _bLoad.ToolTip = "Load family (mọi type) vào dự án, không đặt. Dùng sau trong Project Browser hoặc lệnh Component.";
            _bWeb = Btn("Xem trên web (3D, hình chiếu)", false);
            foreach (var b in new[] { _bPlace, _bEdit, _bLoad, _bWeb }) { b.Margin = new Thickness(0, 8, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Stretch; _detail.Children.Add(b); }
            _bPlace.Margin = new Thickness(0, 12, 0, 0);
            _bPlace.Click += async (s, e) => await Do(LibAction.Place);
            _bEdit.Click += async (s, e) => await Do(LibAction.Edit);
            _bLoad.Click += async (s, e) => await Do(LibAction.Load);
            _bWeb.Click += (s, e) => { if (Selected != null) Open(Catalog.WebUrl(Selected)); };
            _prog.Height = 6; _prog.Margin = new Thickness(0, 12, 0, 0); _prog.Visibility = Visibility.Collapsed; _prog.Foreground = B(Mid); _prog.Background = B(AquaLight); _prog.BorderThickness = new Thickness(0);
            _detail.Children.Add(_prog);
            _dMsg.TextWrapping = TextWrapping.Wrap; _dMsg.Margin = new Thickness(0, 8, 0, 0); _dMsg.Foreground = B(Teal);
            _detail.Children.Add(_dMsg);
            if (_docTitle == null)
                _dMsg.Text = "Chưa mở dự án nào: bạn vẫn duyệt được thư viện, nhưng cần mở một dự án (hoặc family) để đặt.";
            _detail.Visibility = Visibility.Hidden;

            // ---------------- thanh trạng thái ----------------
            var sb = new Border { Background = Brushes.White, BorderBrush = B(Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(14, 5, 14, 5), Child = _status };
            _status.Foreground = B(Mute); _status.FontSize = 12;
            Grid.SetRow(sb, 2);
            root.Children.Add(sb);
            Content = root;

            _search.TextChanged += (s, e) => { _placeholder.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; _debounce.Stop(); _debounce.Start(); };
            _debounce.Tick += (s, e) => { _debounce.Stop(); Refresh(); };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && !_busy) Close();
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { _search.Focus(); _search.SelectAll(); e.Handled = true; }
                if (e.Key == Key.Down && _search.IsKeyboardFocused && _list.Items.Count > 0) { _list.SelectedIndex = Math.Max(0, _list.SelectedIndex); (_list.ItemContainerGenerator.ContainerFromIndex(_list.SelectedIndex) as ListBoxItem)?.Focus(); e.Handled = true; }
            };
            Loaded += async (s, e) => { _search.Focus(); await LoadAsync(); };
        }

        // ================================================================== dữ liệu
        async Task LoadAsync()
        {
            _empty.Text = "Đang tải thư viện…"; _empty.Visibility = Visibility.Visible;
            _status.Text = "Đang kết nối " + _settings.LibraryUrl;
            try
            {
                Catalog = await Library.LoadCatalogAsync(_settings.LibraryUrl);
            }
            catch (Exception ex)
            {
                _empty.Text = ex.Message;
                _status.Text = "Không kết nối được thư viện.";
                return;
            }
            BuildTree();
            Refresh();
            _status.Text = $"{Catalog.Families.Count} family · {Catalog.Name} · {_settings.LibraryUrl}"
                         + (Catalog.FromCache ? $"  ·  KHÔNG CÓ MẠNG: đang dùng bản lưu lúc {Catalog.SavedAt:dd/MM HH:mm}" : "")
                         + $"  ·  add-in {typeof(LibraryWindow).Assembly.GetName().Version.ToString(3)}";
        }

        void BuildTree()
        {
            _tree.Items.Clear();
            var all = Node("Tất cả", "", Catalog.Families.Count, true);
            _tree.Items.Add(all);
            // chỉ thư mục đã có family, sắp theo tên; thư mục con lồng bên trong
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in Catalog.Families)
            {
                var parts = f.Folder.Split('/');
                for (int i = 1; i <= parts.Length; i++) { string p = string.Join("/", parts.Take(i)); counts[p] = (counts.TryGetValue(p, out int n) ? n : 0) + 1; }
            }
            var nodes = new Dictionary<string, TreeViewItem>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in counts.Keys.OrderBy(k => k.Count(ch => ch == '/')).ThenBy(k => k, StringComparer.CurrentCultureIgnoreCase))
            {
                int cut = p.LastIndexOf('/');
                string name = cut < 0 ? p : p.Substring(cut + 1);
                var ti = Node(name, p, counts[p], false);
                nodes[p] = ti;
                if (cut < 0) all.Items.Add(ti);
                else if (nodes.TryGetValue(p.Substring(0, cut), out var parent)) parent.Items.Add(ti);
            }
            all.IsExpanded = true;
            all.IsSelected = true;
            _folder = "";
        }

        TreeViewItem Node(string name, string path, int count, bool bold)
        {
            var sp = new DockPanel { LastChildFill = true, MinWidth = 180 };
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M1 2.2C1 1.5 1.5 1 2.2 1h4.3l1.6 2h7.7c.7 0 1.2.5 1.2 1.2v8.6c0 .7-.5 1.2-1.2 1.2H2.2C1.5 14 1 13.5 1 12.8z"),
                Fill = B(Teal), Width = 16, Height = 13, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(Dock(icon, System.Windows.Controls.Dock.Left));
            sp.Children.Add(Dock(new TextBlock { Text = count.ToString(), Foreground = B(Mute), Margin = new Thickness(10, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }, System.Windows.Controls.Dock.Right));
            sp.Children.Add(new TextBlock { Text = name, FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = path.Length > 0 ? path : null });
            return new TreeViewItem { Header = sp, Tag = path, Padding = new Thickness(2, 4, 2, 4), Foreground = B(Navy) };
        }

        void Refresh()
        {
            if (Catalog == null) return;
            string[] words = Library.Fold(_search.Text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            _words = words;
            // đang tìm thì tìm trong mọi thư mục (giống trang web)
            string folder = words.Length > 0 ? "" : _folder;
            var shown = Catalog.Families
                .Where(f => folder.Length == 0 || f.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase) || f.Folder.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase))
                .Where(f => words.All(w => f.SearchText.Contains(w)))
                .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

            string keep = Selected?.Id;
            _list.Items.Clear();
            foreach (var f in shown) _list.Items.Add(Card(f));
            _crumb.Text = (words.Length > 0 ? $"Kết quả tìm \"{_search.Text.Trim()}\"" : (folder.Length == 0 ? "Tất cả" : folder.Replace("/", " › "))) + $" · {shown.Count} family";
            _empty.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _empty.Text = Catalog.Families.Count == 0 ? "Thư viện chưa có family nào." : "Không có family phù hợp. Thử từ khoá khác hoặc chọn \"Tất cả\".";
            int idx = shown.FindIndex(f => f.Id == keep);
            _list.SelectedIndex = idx >= 0 ? idx : (shown.Count > 0 ? 0 : -1);
            if (shown.Count == 0) ShowDetail(null);
        }

        string[] _words = new string[0];
        static readonly Brush HitBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x1C)));
        static Brush Frozen(Brush b) { b.Freeze(); return b; }

        /// <summary>Tên family với các ký tự khớp từ khoá tô nền cam (không phân biệt dấu, gõ liền cũng khớp).</summary>
        static void HighlightName(TextBlock tb, string name, string[] words)
        {
            tb.Inlines.Clear();
            if (string.IsNullOrEmpty(name) || words == null || words.Length == 0) { tb.Text = name ?? ""; return; }
            var full = new System.Text.StringBuilder(); var fmap = new List<int>();
            var comp = new System.Text.StringBuilder(); var cmap = new List<int>();
            for (int i = 0; i < name.Length; i++)
                foreach (char x in Library.Fold(name[i].ToString()))
                {
                    full.Append(x); fmap.Add(i);
                    if (x != '-' && x != '_' && x != '.' && !char.IsWhiteSpace(x)) { comp.Append(x); cmap.Add(i); }
                }
            string fs = full.ToString(), cs = comp.ToString();
            var on = new bool[name.Length];
            foreach (string w in words)
            {
                bool found = false;
                for (int k = fs.IndexOf(w, StringComparison.Ordinal); k >= 0; k = fs.IndexOf(w, k + 1, StringComparison.Ordinal))
                { found = true; for (int m = k; m < k + w.Length; m++) on[fmap[m]] = true; }
                if (!found)
                    for (int k = cs.IndexOf(w, StringComparison.Ordinal); k >= 0; k = cs.IndexOf(w, k + 1, StringComparison.Ordinal))
                        for (int m = k; m < k + w.Length; m++) on[cmap[m]] = true;
            }
            int start = 0;
            for (int i = 1; i <= name.Length; i++)
            {
                if (i < name.Length && on[i] == on[start]) continue;
                var run = new System.Windows.Documents.Run(name.Substring(start, i - start));
                if (on[start]) { run.Background = HitBrush; run.Foreground = Brushes.Black; }
                tb.Inlines.Add(run);
                start = i;
            }
        }

        ListBoxItem Card(LibFamily f)
        {
            var g = new Grid { Margin = new Thickness(0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var img = new Image { Width = 88, Height = 66, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            var frame = new Border { Child = img, BorderBrush = B(Mid), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(9), Width = 88, Height = 66, HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.White };
            g.Children.Add(frame);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            var nameTb = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = f.Name };
            HighlightName(nameTb, f.Name, _words);
            txt.Children.Add(nameTb);
            txt.Children.Add(new TextBlock { Text = f.File, Foreground = B(Mute), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            var tags = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var t in new[] { f.Ver, f.Brand, f.TopFolder, f.IsRvt ? "Đối tượng hệ thống" : null }.Where(x => !string.IsNullOrEmpty(x))) tags.Children.Add(Chip(t));
            txt.Children.Add(tags);
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);
            var card = new Border { Child = g, Background = Brushes.White, BorderBrush = B(Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8, 10, 8) };
            var item = new ListBoxItem { Content = card, Tag = f, Padding = new Thickness(0, 0, 0, 6), Background = Brushes.Transparent, BorderThickness = new Thickness(0), FocusVisualStyle = null };
            item.Selected += (s, e) => { card.BorderBrush = B(Navy); card.BorderThickness = new Thickness(2); };
            item.Unselected += (s, e) => { card.BorderBrush = B(Line); card.BorderThickness = new Thickness(1); };
            SetThumb(f, img);
            return item;
        }

        static Border Chip(string text) => new Border
        {
            BorderBrush = B(Teal), BorderThickness = new Thickness(1.2), CornerRadius = new CornerRadius(7), Padding = new Thickness(7, 0, 7, 1), Margin = new Thickness(0, 0, 5, 3),
            Child = new TextBlock { Text = text, FontSize = 11.5 }
        };

        async void SetThumb(LibFamily f, Image img)
        {
            if (_thumbs.TryGetValue(f.Id, out var have)) { img.Source = have; return; }
            byte[] b = await Library.ThumbAsync(Catalog, f);
            if (b == null) return;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = new MemoryStream(b); bmp.EndInit(); bmp.Freeze();
                _thumbs[f.Id] = bmp;
                img.Source = bmp;
                if (Selected?.Id == f.Id) _big.Source = bmp;
            }
            catch { /* ảnh hỏng */ }
        }

        void ShowDetail(LibFamily f)
        {
            Selected = f;
            if (f == null) { _detail.Visibility = Visibility.Hidden; return; }
            _detail.Visibility = Visibility.Visible;
            _big.Source = _thumbs.TryGetValue(f.Id, out var bmp) ? bmp : null;
            if (_big.Source == null) SetThumb(f, _big);
            _dName.Text = f.Name;
            _dFile.Text = f.File;
            _dTags.Children.Clear();
            foreach (var t in new[] { f.Ver, f.Brand, f.Folder.Replace("/", " › ") }.Where(x => !string.IsNullOrEmpty(x))) _dTags.Children.Add(Chip(t));
            bool rvt = f.IsRvt;
            _bEdit.Visibility = _bLoad.Visibility = rvt ? Visibility.Collapsed : Visibility.Visible;
            _dType.IsEnabled = !rvt;
            _bPlace.Content = rvt ? "Đặt vào dự án (chọn điểm)" : "Đặt vào dự án";
            _dType.Items.Clear();
            foreach (var t in f.Types) _dType.Items.Add(t);
            if (_dType.Items.Count == 0) _dType.Items.Add("(type mặc định)");
            _dType.SelectedIndex = 0;
            UpdateInfo();
            if (!_busy) _dMsg.Text = _docTitle == null ? "Chưa mở dự án nào: bạn vẫn duyệt được thư viện, nhưng cần mở một dự án (hoặc family) để đặt." : "Đặt vào: " + _docTitle;
        }

        void UpdateInfo()
        {
            var f = Selected; if (f == null) return;
            var parts = new List<string>();
            if (f.SizeKb > 0) parts.Add(f.SizeKb >= 1024 ? (f.SizeKb / 1024).ToString("0.0") + " MB" : f.SizeKb.ToString("0") + " KB");
            if (!string.IsNullOrEmpty(f.Ver)) parts.Add("lưu bằng Revit " + f.Ver);
            parts.Add(f.IsRvt ? "đối tượng hệ thống (.rvt): bấm Đặt rồi chọn điểm trên mặt bằng" : f.Types.Count + " type");
            bool cached = false; try { cached = Library.IsCached(f); } catch { }
            parts.Add(cached ? "đã có trong máy ✓" : "chưa tải về máy");
            _dInfo.Text = string.Join(" · ", parts);
        }

        // ================================================================== hành động
        async Task Do(LibAction act)
        {
            if (_busy || Selected == null) return;
            if (_docTitle == null) { MessageBox.Show(this, "Mở một dự án (hoặc family) trong Revit trước, rồi bấm lại.", "dh2 Library", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            _busy = true; SetEnabled(false);
            _prog.Visibility = Visibility.Visible; _prog.IsIndeterminate = true;
            _dMsg.Text = Library.IsCached(Selected) ? "Đang mở file trong máy…" : "Đang tải " + Selected.File + "…";
            var progress = new Progress<double>(p =>
            {
                if (p < 0) { _prog.IsIndeterminate = true; return; }
                _prog.IsIndeterminate = false; _prog.Value = p * 100;
                _dMsg.Text = $"Đang tải {Selected.File}… {p * 100:0}%";
            });
            try
            {
                FilePath = await Library.DownloadAsync(Catalog, Selected, progress);
                SelectedType = Selected.Types.Count > 0 ? _dType.SelectedItem as string : null;
                Action = act;
                DialogResult = true;          // đóng cửa sổ, lệnh Revit làm tiếp phần load/đặt
            }
            catch (Exception ex)
            {
                _dMsg.Text = "Lỗi: " + ex.Message;
                _prog.Visibility = Visibility.Collapsed;
                _busy = false; SetEnabled(true);
                UpdateInfo();
            }
        }

        void SetEnabled(bool on)
        {
            foreach (var b in new[] { _bPlace, _bEdit, _bLoad }) b.IsEnabled = on;
            _list.IsEnabled = on; _tree.IsEnabled = on; _dType.IsEnabled = on;
        }

        // ================================================================== logo dh2
        /// <summary>Logo d2 (vẽ lại từ logo gốc, giống docs/logo-dh2.svg).</summary>
        internal static readonly Geometry LogoGeometry = Freeze(Geometry.Parse(
            "M186 204A120 120 0 0 0 186 444Z M197 105H295V445H197Z M373 105A67 67 0 0 0 373 239Z M384 105A120 120 0 0 1 384 345Z M306 347H504V444H306Z"));

        /// <summary>Biểu tượng cửa sổ: logo xanh than trên ô xanh ngọc bo góc.</summary>
        internal static readonly ImageSource LogoIcon = MakeIcon();

        static Geometry Freeze(Geometry g) { g.Freeze(); return g; }

        static ImageSource MakeIcon()
        {
            var grp = new DrawingGroup();
            grp.Children.Add(new GeometryDrawing(B(Aqua), null, new RectangleGeometry(new Rect(40, 60, 490, 490), 90, 90)));
            grp.Children.Add(new GeometryDrawing(B(Navy), null, LogoGeometry));
            var img = new DrawingImage(grp);
            img.Freeze();
            return img;
        }

        // ================================================================== tiện ích giao diện
        static T Dock<T>(T el, System.Windows.Controls.Dock d) where T : UIElement { DockPanel.SetDock(el, d); return el; }

        internal static Button Btn(string text, bool primary)
        {
            var b = new Button
            {
                Content = text, MinHeight = 36, Padding = new Thickness(14, 4, 14, 4), Cursor = Cursors.Hand, FontWeight = FontWeights.SemiBold,
                Background = primary ? B(Navy) : Brushes.White, Foreground = primary ? Brushes.White : B(Navy),
                BorderBrush = B(Navy), BorderThickness = new Thickness(1.5)
            };
            // bo góc: dùng template đơn giản để Windows không vẽ nút kiểu mặc định
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            var dis = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            dis.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
            tpl.Triggers.Add(dis);
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88));
            tpl.Triggers.Add(over);
            b.Template = tpl;
            return b;
        }

        internal static void Open(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show("Không mở được trình duyệt: " + ex.Message, "dh2 Library"); }
        }
    }
}

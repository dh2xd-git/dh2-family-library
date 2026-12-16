// =====================================================================
//  dh2 Family Library — FamilyPreviewWindow.cs
//  Cửa sổ WPF trong Revit: PreviewControl hiển thị ĐÚNG hình học family thật,
//  bên trái là danh sách tham số. Sửa số -> Enter -> family regenerate -> 3D cập nhật.
//  Bấm "Place Family" -> tạo type mới với các giá trị đã sửa, load vào project, đặt family.
//
//  Cách dùng từ add-in của bạn (ví dụ nút "View 3D" trong Online Family Browser):
//      FamilyPreview.Show(uiapp, @"C:\...\cache\首長チャンバー.rfa");
//  Phải gọi trong ngữ cảnh API (trong IExternalCommand.Execute hoặc ExternalEvent).
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Grid = System.Windows.Controls.Grid;
using TextBox = System.Windows.Controls.TextBox;
using ComboBox = System.Windows.Controls.ComboBox;
using CheckBox = System.Windows.Controls.CheckBox;
using Color = System.Windows.Media.Color;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;

namespace Dh2.FamilyLibrary
{
    public static class FamilyPreview
    {
        /// <param name="prepare">Tuỳ chọn: chạy trên family document trước khi mở cửa sổ (vd. áp JSON từ web). Trả về tên type gợi ý.</param>
        public static bool Show(UIApplication uiapp, string rfaPath, Func<Document, string> prepare = null)
        {
            Document fam = uiapp.Application.OpenDocumentFile(rfaPath);
            FamilyPreviewWindow win = null;
            try
            {
                string suggested = prepare?.Invoke(fam);
                win = new FamilyPreviewWindow(fam, suggested);
                new WindowInteropHelper(win).Owner = uiapp.MainWindowHandle;
                if (win.ShowDialog() != true) return false;

                string typeName = win.ResultTypeName;
                win.DisposePreview();                                           // giải phóng PreviewControl TRƯỚC khi đóng document
                Document proj = uiapp.ActiveUIDocument.Document;
                Family f = fam.LoadFamily(proj, new FamilyValues.LoadOptions(false)); // không ghi đè type đang dùng trong project
                FamilySymbol sym = FamilyValues.FindSymbol(proj, f, typeName);
                fam.Close(false); fam = null;
                if (sym != null)
                    try { uiapp.ActiveUIDocument.PromptForFamilyInstancePlacement(sym); }
                    catch (Autodesk.Revit.Exceptions.OperationCanceledException) { }
                return true;
            }
            finally
            {
                win?.DisposePreview();
                fam?.Close(false);
            }
        }
    }

    public class FamilyPreviewWindow : Window
    {
        readonly Document _fam;
        readonly FamilyManager _fm;
        PreviewControl _preview;
        readonly StackPanel _fields = new StackPanel();
        readonly ComboBox _types = new ComboBox { Margin = new Thickness(0, 4, 0, 10), MinHeight = 28 };
        readonly TextBox _newName = new TextBox { MinHeight = 28, Padding = new Thickness(4, 2, 4, 2) };
        readonly Dictionary<string, FrameworkElement> _inputs = new Dictionary<string, FrameworkElement>();
        bool _loading;

        public string ResultTypeName { get; private set; }

        public FamilyPreviewWindow(Document famDoc, string suggestedType = null)
        {
            _fam = famDoc; _fm = famDoc.FamilyManager;
            Title = "dh2 Family Library — " + famDoc.Title;
            Width = 1180; Height = 760; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontSize = 13;

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });
            root.ColumnDefinitions.Add(new ColumnDefinition());

            // ---- cột trái: type + tham số + nút ----
            var left = new DockPanel { Margin = new Thickness(14) };
            var head = new StackPanel();
            head.Children.Add(new TextBlock { Text = "Type", FontWeight = FontWeights.SemiBold });
            head.Children.Add(_types);
            DockPanel.SetDock(head, Dock.Top);
            left.Children.Add(head);

            var foot = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            foot.Children.Add(new TextBlock { Text = "Tên type mới khi đặt vào project", FontWeight = FontWeights.SemiBold });
            foot.Children.Add(_newName);
            var place = new Button { Content = "Place Family", MinHeight = 36, Margin = new Thickness(0, 10, 0, 0), Background = new SolidColorBrush(Color.FromRgb(0x2f, 0x8f, 0xdc)), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold };
            place.Click += (s, e) => Place();
            foot.Children.Add(place);
            DockPanel.SetDock(foot, Dock.Bottom);
            left.Children.Add(foot);
            left.Children.Add(new ScrollViewer { Content = _fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            root.Children.Add(left);

            // ---- cột phải: PreviewControl ----
            View3D v3d = Ensure3DView();
            _preview = new PreviewControl(_fam, v3d.Id);
            var frame = new Border { Child = _preview, Margin = new Thickness(0, 14, 14, 14), BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1) };
            Grid.SetColumn(frame, 1);
            root.Children.Add(frame);
            Content = root;

            foreach (FamilyType ft in _fm.Types) if (!string.IsNullOrWhiteSpace(ft.Name)) _types.Items.Add(ft.Name);
            _types.SelectedItem = _fm.CurrentType?.Name;
            _types.SelectionChanged += (s, e) => SwitchType(_types.SelectedItem as string);
            _newName.Text = suggestedType ?? (_fm.CurrentType?.Name + "_custom");
            BuildFields();
            Closed += (s, e) => DisposePreview();
        }

        public void DisposePreview()
        {
            if (_preview == null) return;
            _preview.Dispose();
            _preview = null;
        }

        View3D Ensure3DView()
        {
            View3D v = new FilteredElementCollector(_fam).OfClass(typeof(View3D)).Cast<View3D>().FirstOrDefault(x => !x.IsTemplate);
            using (var t = new Transaction(_fam, "dh2 preview view"))
            {
                t.Start();
                if (v == null)
                {
                    var vft = new FilteredElementCollector(_fam).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                              .First(x => x.ViewFamily == ViewFamily.ThreeDimensional);
                    v = View3D.CreateIsometric(_fam, vft.Id);
                }
                v.DetailLevel = ViewDetailLevel.Fine;
                v.DisplayStyle = DisplayStyle.ShadingWithEdges;
                t.Commit();
            }
            return v;
        }

        void BuildFields()
        {
            _fields.Children.Clear(); _inputs.Clear();
            var ps = _fm.GetParameters().Where(p => FamilyValues.Kind(p) != "other").ToList();
            foreach (var grp in ps.GroupBy(p => p.IsInstance ? "Tham số instance" : "Tham số type"))
            {
                _fields.Children.Add(new TextBlock { Text = grp.Key, Margin = new Thickness(0, 10, 0, 4), FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x2f, 0x8f, 0xdc)) });
                foreach (FamilyParameter fp in grp) _fields.Children.Add(Field(fp));
            }
            RefreshValues();
        }

        FrameworkElement Field(FamilyParameter fp)
        {
            string kind = FamilyValues.Kind(fp), name = fp.Definition.Name;
            bool locked = !string.IsNullOrEmpty(fp.Formula);
            string unit = kind == "length" ? " (mm)" : kind == "angle" ? " (°)" : "";
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            var label = new TextBlock { Text = name + unit, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = locked ? "= " + fp.Formula : name };
            row.Children.Add(label);

            FrameworkElement input;
            if (kind == "bool")
            {
                var cb = new CheckBox { IsEnabled = !locked, VerticalAlignment = VerticalAlignment.Center };
                cb.Click += (s, e) => Commit(fp, cb.IsChecked == true);
                input = cb;
            }
            else
            {
                var tb = new TextBox { IsReadOnly = locked, MinHeight = 26, Padding = new Thickness(4, 2, 4, 2), Background = locked ? Brushes.WhiteSmoke : Brushes.White };
                tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) Commit(fp, tb.Text); };
                tb.LostKeyboardFocus += (s, e) => { if (!locked && tb.Tag as string != tb.Text) Commit(fp, tb.Text); };
                input = tb;
            }
            Grid.SetColumn(input, 1);
            row.Children.Add(input);
            _inputs[name] = input;
            return row;
        }

        void RefreshValues()
        {
            _loading = true;
            FamilyType ft = _fm.CurrentType;
            foreach (FamilyParameter fp in _fm.GetParameters())
            {
                if (!_inputs.TryGetValue(fp.Definition.Name, out var el)) continue;
                object v = ft == null ? null : FamilyValues.Read(ft, fp);
                if (el is CheckBox cb) cb.IsChecked = v is bool b && b;
                else if (el is TextBox tb)
                {
                    tb.Text = v is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : v?.ToString() ?? "";
                    tb.Tag = tb.Text;
                }
            }
            _loading = false;
        }

        void Commit(FamilyParameter fp, object value)
        {
            if (_loading) return;
            var quiet = new SilentFailures();
            using (var t = new Transaction(_fam, "dh2 set " + fp.Definition.Name))
            {
                SilentFailures.Apply(t, quiet);
                t.Start();
                try
                {
                    FamilyValues.Set(_fm, fp, value);
                    if (t.Commit() != TransactionStatus.Committed || quiet.HadError)
                        throw new Exception("Giá trị này làm family vỡ ràng buộc kích thước, đã hoàn tác. Thử giá trị khác.");
                }
                catch (Exception ex)
                {
                    if (t.HasStarted() && !t.HasEnded()) t.RollBack();
                    TaskDialog.Show("dh2", fp.Definition.Name + ": " + ex.Message);
                }
            }
            RefreshValues();          // công thức có thể làm đổi tham số khác
        }

        void SwitchType(string name)
        {
            FamilyType ft = _fm.Types.Cast<FamilyType>().FirstOrDefault(x => x.Name == name);
            if (ft == null) return;
            using (var t = new Transaction(_fam, "dh2 type")) { t.Start(); _fm.CurrentType = ft; t.Commit(); }
            _newName.Text = name + "_custom";
            RefreshValues();
        }

        void Place()
        {
            string name = (_newName.Text ?? "").Trim();
            if (name.Length == 0) { TaskDialog.Show("dh2", "Nhập tên type."); return; }
            if (!_fm.Types.Cast<FamilyType>().Any(x => x.Name == name))
                using (var t = new Transaction(_fam, "dh2 new type")) { t.Start(); _fm.NewType(name); t.Commit(); } // copy giá trị của type hiện tại
            ResultTypeName = name;
            DialogResult = true;
        }
    }

    /// <summary>Lệnh thử: chọn 1 file .rfa trên máy để mở cửa sổ preview + chỉnh tham số.</summary>
    [Transaction(TransactionMode.Manual)]
    public class PreviewLocalFamilyCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Revit family (*.rfa)|*.rfa" };
            if (dlg.ShowDialog() != true) return Result.Cancelled;
            return FamilyPreview.Show(data.Application, dlg.FileName) ? Result.Succeeded : Result.Cancelled;
        }
    }
}

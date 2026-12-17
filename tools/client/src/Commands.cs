// =====================================================================
//  dh2 Library (add-in người dùng) — Commands.cs
//  Các lệnh trên tab "dh2 Library":
//    Thư viện      : mở cửa sổ duyệt, tải và đặt family
//    Dán từ web    : trên web bấm "Copy thông số cho Revit" → tạo type theo thông số → xem → đặt
//    Mở web        : mở thư viện trên trình duyệt
//    Cài đặt       : địa chỉ thư viện, dung lượng file tải về, phiên bản
// =====================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Dh2.LibraryClient
{
    [Transaction(TransactionMode.Manual)]
    public class LibraryCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            UIApplication uiapp = data.Application;
            UIDocument uidoc = uiapp.ActiveUIDocument;
            string docTitle = uidoc?.Document?.Title;
            var settings = ClientSettings.Load();

            var win = new LibraryWindow(settings, docTitle);
            new WindowInteropHelper(win).Owner = uiapp.MainWindowHandle;
            if (win.ShowDialog() != true || win.Action == LibAction.None) return Result.Cancelled;

            try
            {
                switch (win.Action)
                {
                    case LibAction.Place:
                        if (win.Selected.IsRvt)
                        {
                            if (uidoc.Document.IsFamilyDocument) throw new Exception("Đối tượng hệ thống chỉ đặt được vào project. Mở project rồi bấm lại.");
                            int n = RevitPlace.PlaceRvt(uiapp, win.FilePath, win.Selected.CopyIds);
                            if (n == 0) return Result.Cancelled;
                        }
                        else RevitPlace.Place(uiapp, win.FilePath, win.SelectedType);
                        break;

                    case LibAction.Load:
                        Family fam = RevitPlace.Load(uidoc.Document, win.FilePath, out bool already);
                        if (fam == null) throw new Exception("Revit không load được family này (có thể file lưu bằng phiên bản Revit mới hơn).");
                        TaskDialog.Show("dh2 Library", already
                            ? $"Family \"{fam.Name}\" đã có sẵn trong dự án. Giữ nguyên các type đang dùng."
                            : $"Đã load \"{fam.Name}\" ({fam.GetFamilySymbolIds().Count} type) vào dự án.\nĐặt bằng Project Browser › Families, hoặc lệnh Component.");
                        break;

                    case LibAction.Edit:
                        string type = win.SelectedType;
                        FamilyPreview.Show(uiapp, win.FilePath, famDoc =>
                        {
                            FamilyManager fm = famDoc.FamilyManager;
                            FamilyType ft = fm.Types.Cast<FamilyType>().FirstOrDefault(x => x.Name == type);
                            if (ft != null)
                                using (var t = new Transaction(famDoc, "dh2 type")) { t.Start(); fm.CurrentType = ft; t.Commit(); }
                            return (fm.CurrentType?.Name ?? "Type") + "_custom";
                        });
                        break;
                }
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("dh2 Library", ex.Message);
                return Result.Failed;
            }
        }
    }

    /// <summary>Dán JSON copy từ trang web (nút "Copy thông số cho Revit").</summary>
    [Transaction(TransactionMode.Manual)]
    public class PasteFromWebCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            string txt = "";
            try { txt = System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : ""; } catch { }
            IDictionary<string, object> j = null;
            try { j = MiniJson.Parse(txt.Trim()) as IDictionary<string, object>; } catch { }
            string file = j.S("family"), url = j.S("url");
            if (j == null || string.IsNullOrEmpty(file) || string.IsNullOrEmpty(url))
            {
                TaskDialog.Show("dh2 Library", "Chưa có thông số trong clipboard.\n\nTrên web: mở family → chỉnh thông số → bấm \"Copy thông số cho Revit\", rồi quay lại bấm nút này.");
                return Result.Cancelled;
            }
            string baseType = j.S("baseType"), newType = j.S("newType") ?? (baseType + "_web");
            var values = j.O("params") ?? new Dictionary<string, object>();

            string path;
            try { path = Library.DownloadUrlAsync(url, file).GetAwaiter().GetResult(); }
            catch (Exception ex) { TaskDialog.Show("dh2 Library", "Không tải được family:\n" + ex.Message); return Result.Failed; }

            try
            {
                bool placed = FamilyPreview.Show(data.Application, path, famDoc =>
                {
                    FamilyManager fm = famDoc.FamilyManager;
                    var quiet = new SilentFailures();
                    var skipped = new List<string>();
                    using (var t = new Transaction(famDoc, "dh2 apply web params"))
                    {
                        SilentFailures.Apply(t, quiet);
                        t.Start();
                        FamilyType start = fm.Types.Cast<FamilyType>().FirstOrDefault(x => x.Name == baseType);
                        if (start != null) fm.CurrentType = start;
                        FamilyType exist = fm.Types.Cast<FamilyType>().FirstOrDefault(x => x.Name == newType);
                        if (exist != null) fm.CurrentType = exist; else fm.NewType(newType);
                        foreach (var kv in values)
                        {
                            bool ok = false;
                            try { ok = FamilyValues.Set(fm, fm.get_Parameter(kv.Key), kv.Value); } catch { }
                            if (!ok) skipped.Add(kv.Key);
                        }
                        t.Commit();
                    }
                    if (quiet.HadError)
                        TaskDialog.Show("dh2 Library", "Bộ thông số từ web làm family vỡ ràng buộc kích thước nên chưa áp dụng được.\nCửa sổ mở với type gốc: chỉnh từng thông số trong đó.");
                    else if (skipped.Count > 0)
                        TaskDialog.Show("dh2 Library", "Không gán được (không có trong family hoặc do công thức điều khiển):\n" + string.Join(", ", skipped));
                    return newType;
                });
                return placed ? Result.Succeeded : Result.Cancelled;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("dh2 Library", ex.Message);
                return Result.Failed;
            }
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public class OpenWebCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            LibraryWindow.Open(ClientSettings.Load().LibraryUrl);
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public class SettingsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            var win = new SettingsWindow(ClientSettings.Load());
            new WindowInteropHelper(win).Owner = data.Application.MainWindowHandle;
            win.ShowDialog();
            return Result.Succeeded;
        }
    }

    /// <summary>Cho phép bấm nút kể cả khi chưa mở dự án nào.</summary>
    public class AlwaysAvailable : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication app, CategorySet selected) => true;
    }
}

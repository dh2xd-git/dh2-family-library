// =====================================================================
//  dh2 Library (add-in người dùng) — RevitHelpers.cs
//  FamilyValues: đọc/ghi tham số family (mm, độ, bool, chuỗi) cho Revit 2020 → 2026+.
//  SilentFailures: tắt hộp thoại cảnh báo của Revit khi đổi thông số (vỡ ràng buộc -> hoàn tác im lặng).
//  RevitPlace: load family vào dự án và đặt (Place).
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;

namespace Dh2.LibraryClient
{
    public static class FamilyValues
    {
        // Revit 2020–2021: API đơn vị cũ (ParameterType/DisplayUnitType). Revit 2022+: ForgeTypeId.
        // Build với hằng PRE2022 cho Revit 2020/2021 (xem Dh2.LibraryClient.csproj).
        public static string Kind(FamilyParameter fp)
        {
#if PRE2022
            switch (fp.Definition.ParameterType)
            {
                case ParameterType.Length: return "length";
                case ParameterType.Angle: return "angle";
                case ParameterType.YesNo: return "bool";
            }
#else
            ForgeTypeId dt = fp.Definition.GetDataType();
            if (dt.Equals(SpecTypeId.Length)) return "length";
            if (dt.Equals(SpecTypeId.Angle)) return "angle";
            if (dt.Equals(SpecTypeId.Boolean.YesNo)) return "bool";
#endif
            switch (fp.StorageType)
            {
                case StorageType.Double: return "number";
                case StorageType.Integer: return "int";
                case StorageType.String: return "text";
                default: return "other";
            }
        }

        public static object Read(FamilyType ft, FamilyParameter fp)
        {
            if (!ft.HasValue(fp)) return null;
            string k = Kind(fp);
            switch (fp.StorageType)
            {
                case StorageType.Double:
                    double? d = ft.AsDouble(fp);
                    if (d == null) return null;
                    if (k == "length") return Math.Round(d.Value * 304.8, 2);
                    if (k == "angle") return Math.Round(d.Value * 180 / Math.PI, 3);
                    try { return Math.Round(FromInternal(d.Value, fp), 4); }
                    catch { return d.Value; }
                case StorageType.Integer:
                    int? n = ft.AsInteger(fp);
                    if (n == null) return null;
                    return k == "bool" ? (object)(n.Value == 1) : n.Value;
                case StorageType.String: return ft.AsString(fp);
                case StorageType.ElementId: return ft.AsValueString(fp);
            }
            return null;
        }

        /// <summary>Gán giá trị (mm / độ / bool / chuỗi) cho CurrentType. Gọi bên trong Transaction của family document.</summary>
        public static bool Set(FamilyManager fm, FamilyParameter fp, object value)
        {
            if (fp == null || value == null || !string.IsNullOrEmpty(fp.Formula)) return false; // bỏ qua tham số do công thức điều khiển
            string k = Kind(fp);
            var ci = CultureInfo.InvariantCulture;
            switch (fp.StorageType)
            {
                case StorageType.Double:
                    double x = Convert.ToDouble(value is string s ? double.Parse(s.Replace(',', '.'), ci) : value, ci);
                    if (k == "length") x /= 304.8;
                    else if (k == "angle") x *= Math.PI / 180;
                    else { try { x = ToInternal(x, fp); } catch { } }
                    fm.Set(fp, x); return true;
                case StorageType.Integer:
                    int n = value is bool b ? (b ? 1 : 0)
                          : value is string t ? (t == "true" ? 1 : t == "false" ? 0 : int.Parse(t, ci))
                          : Convert.ToInt32(value, ci);
                    fm.Set(fp, n); return true;
                case StorageType.String:
                    fm.Set(fp, Convert.ToString(value, ci)); return true;
            }
            return false;
        }

#if PRE2022
        static double FromInternal(double v, FamilyParameter fp) => UnitUtils.ConvertFromInternalUnits(v, fp.DisplayUnitType);
        static double ToInternal(double v, FamilyParameter fp) => UnitUtils.ConvertToInternalUnits(v, fp.DisplayUnitType);
#else
        static double FromInternal(double v, FamilyParameter fp) => UnitUtils.ConvertFromInternalUnits(v, fp.GetUnitTypeId());
        static double ToInternal(double v, FamilyParameter fp) => UnitUtils.ConvertToInternalUnits(v, fp.GetUnitTypeId());
#endif

        public static FamilySymbol FindSymbol(Document doc, Family f, string typeName) =>
            f?.GetFamilySymbolIds().Select(i => (FamilySymbol)doc.GetElement(i))
              .FirstOrDefault(s => s.Name == typeName)
            ?? f?.GetFamilySymbolIds().Select(i => (FamilySymbol)doc.GetElement(i)).FirstOrDefault();

        public class LoadOptions : IFamilyLoadOptions
        {
            readonly bool _overwriteValues;
            public LoadOptions(bool overwriteValues) { _overwriteValues = overwriteValues; }
            public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
            { overwriteParameterValues = _overwriteValues; return true; }
            public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
            { source = FamilySource.Family; overwriteParameterValues = _overwriteValues; return true; }
        }
    }

    public class SilentFailures : IFailuresPreprocessor
    {
        public bool HadError { get; private set; }

        public static void Apply(Transaction t, SilentFailures handler)
        {
            FailureHandlingOptions o = t.GetFailureHandlingOptions();
            o.SetFailuresPreprocessor(handler);
            o.SetClearAfterRollback(true);
            o.SetForcedModalHandling(false);
            t.SetFailureHandlingOptions(o);
        }

        public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
        {
            bool error = false;
            foreach (FailureMessageAccessor m in fa.GetFailureMessages())
            {
                if (m.GetSeverity() == FailureSeverity.Warning) fa.DeleteWarning(m);
                else error = true;
            }
            if (!error) return FailureProcessingResult.Continue;
            HadError = true;
            return FailureProcessingResult.ProceedWithRollBack;
        }
    }

    public static class RevitPlace
    {
        /// <summary>Load family (.rfa) vào tài liệu đang mở; trả về Family (kể cả khi family đã có sẵn).</summary>
        public static Family Load(Document doc, string path, out bool already)
        {
            already = false;
            Family fam;
            string famName = Path.GetFileNameWithoutExtension(path);
            using (var t = new Transaction(doc, "dh2 load family"))
            {
                var quiet = new SilentFailures();
                SilentFailures.Apply(t, quiet);
                t.Start();
                bool ok = doc.LoadFamily(path, new FamilyValues.LoadOptions(false), out fam);
                t.Commit();
                if (!ok || fam == null)
                {
                    already = true;
                    fam = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>()
                          .FirstOrDefault(f => string.Equals(f.Name, famName, StringComparison.OrdinalIgnoreCase));
                }
            }
            return fam;
        }

        /// <summary>Load rồi cho người dùng click đặt family (type typeName, rỗng = type đầu).</summary>
        public static void Place(UIApplication uiapp, string path, string typeName)
        {
            Document doc = uiapp.ActiveUIDocument.Document;
            Family fam = Load(doc, path, out _);
            if (fam == null) throw new Exception("Revit không load được family này (có thể file lưu bằng phiên bản Revit mới hơn).");
            FamilySymbol sym = FamilyValues.FindSymbol(doc, fam, typeName);
            if (sym == null) throw new Exception("Family không có type nào để đặt.");
            if (!sym.IsActive)
                using (var t = new Transaction(doc, "dh2 activate type")) { t.Start(); sym.Activate(); t.Commit(); }
            try { uiapp.ActiveUIDocument.PromptForFamilyInstancePlacement(sym); }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { /* người dùng bấm Esc */ }
        }

        // ================================================================ đối tượng hệ thống (.rvt)
        /// <summary>
        /// Đặt đối tượng hệ thống (lan can, vách kính, cầu thang, ống…) từ file .rvt của thư viện:
        /// chọn điểm trên mặt bằng -> chép các đối tượng (copy_ids) vào project, khớp level theo thứ tự cao độ
        /// bắt đầu từ level của view hiện tại. Trả về số đối tượng đã đặt (0 = huỷ).
        /// </summary>
        public static int PlaceRvt(UIApplication uiapp, string path, IList<long> copyIds)
        {
            UIDocument uidoc = uiapp.ActiveUIDocument;
            Document dest = uidoc.Document;
            if (dest.IsFamilyDocument) throw new Exception("Đối tượng hệ thống chỉ đặt được vào project. Mở project rồi bấm lại.");
            XYZ pt;
            try
            {
                pt = uidoc.Selection.PickPoint(ObjectSnapTypes.Endpoints | ObjectSnapTypes.Midpoints | ObjectSnapTypes.Intersections | ObjectSnapTypes.Nearest,
                    "Chọn điểm đặt (tâm nhóm đối tượng). Esc để huỷ");
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return 0; }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException)
            { throw new Exception("View hiện tại chưa có mặt phẳng làm việc. Mở một mặt bằng (Floor Plan) rồi bấm Đặt lại."); }

            List<Level> destLevels = new FilteredElementCollector(dest).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.ProjectElevation).ToList();
            Level baseLevel = uidoc.ActiveView.GenLevel ?? destLevels.FirstOrDefault();
            int start = Math.Max(0, destLevels.FindIndex(l => l.Id == baseLevel?.Id));
            var before = new HashSet<ElementId>(destLevels.Select(l => l.Id));

            Document src = uiapp.Application.OpenDocumentFile(path);
            try
            {
                List<ElementId> ids = (copyIds ?? new List<long>()).Select(ToId).Where(i => src.GetElement(i) != null).ToList();
                if (ids.Count == 0) ids = TopLevelModel(src);
                if (ids.Count == 0) throw new Exception("File không có đối tượng nào để đặt.");

                // level của file nguồn -> đổi tên + cao độ theo level đích, để Revit dùng level có sẵn
                using (var t = new Transaction(src, "dh2 khớp level"))
                {
                    t.Start();
                    var sl = new FilteredElementCollector(src).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.ProjectElevation).ToList();
                    foreach (var l in sl) l.Name = "dh2-tmp-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    var destNames = new HashSet<string>(destLevels.Select(l => l.Name));
                    for (int i = 0; i < sl.Count; i++)
                    {
                        int j = start + i;
                        if (j < destLevels.Count)
                        {
                            sl[i].Elevation += destLevels[j].ProjectElevation - sl[i].ProjectElevation;
                            sl[i].Name = destLevels[j].Name;
                        }
                        else
                        {
                            string n = "dh2 Level " + (i + 1);
                            while (destNames.Contains(n)) n += "'";
                            sl[i].Name = n;
                        }
                    }
                    t.Commit();
                }

                var opts = new CopyPasteOptions();
                opts.SetDuplicateTypeNamesHandler(new UseDestinationTypes());
                ICollection<ElementId> made;
                using (var t = new Transaction(dest, "dh2 đặt đối tượng"))
                {
                    SilentFailures.Apply(t, new SilentFailures());
                    t.Start();
                    made = ElementTransformUtils.CopyElements(src, ids, dest, Transform.CreateTranslation(new XYZ(pt.X, pt.Y, 0)), opts);
                    MergeNewLevels(dest, before, made);
                    t.Commit();
                }
                try { uidoc.Selection.SetElementIds(made.Where(i => dest.GetElement(i) != null).ToList()); } catch { }
                return made.Count;
            }
            finally { src.Close(false); }
        }

        /// <summary>Level Revit tự tạo thêm khi chép mà trùng cao độ với level có sẵn: chuyển đối tượng sang level có sẵn rồi xoá.</summary>
        static void MergeNewLevels(Document doc, HashSet<ElementId> before, ICollection<ElementId> made)
        {
            var all = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().ToList();
            var old = all.Where(l => before.Contains(l.Id)).ToList();
            var keep = new HashSet<ElementId>(made);
            foreach (var id in made.ToList())
                try { foreach (var d in doc.GetElement(id)?.GetDependentElements(null) ?? new List<ElementId>()) keep.Add(d); } catch { }
            foreach (Level nl in all.Where(l => !before.Contains(l.Id)))
            {
                Level same = old.FirstOrDefault(o => Math.Abs(o.ProjectElevation - nl.ProjectElevation) < 1e-4);
                if (same == null) continue;
                foreach (ElementId id in keep)
                {
                    Element e = doc.GetElement(id);
                    if (e == null) continue;
                    foreach (Parameter p in e.Parameters)
                        if (p.StorageType == StorageType.ElementId && !p.IsReadOnly && p.AsElementId() == nl.Id)
                            try { p.Set(same.Id); } catch { }
                }
                var sub = new SubTransaction(doc);
                sub.Start();
                bool ok;
                try { ok = !doc.Delete(nl.Id).Any(keep.Contains); } catch { ok = false; }
                if (ok) sub.Commit(); else sub.RollBack();
            }
        }

        /// <summary>Dự phòng khi catalog không có copy_ids: đối tượng mô hình không phụ thuộc đối tượng khác.</summary>
        static List<ElementId> TopLevelModel(Document doc) =>
            new FilteredElementCollector(doc).WhereElementIsNotElementType()
                .Where(e => e.Category != null && e.Category.CategoryType == CategoryType.Model && !e.ViewSpecific
                            && !(e is View) && !(e is Level) && !(e is Mullion) && !(e is Panel)
                            && !(e is FamilyInstance fi && fi.SuperComponent != null)
                            && !(e is Autodesk.Revit.DB.Architecture.StairsRun) && !(e is Autodesk.Revit.DB.Architecture.StairsLanding)
                            && e.get_BoundingBox(null) != null)
                .Select(e => e.Id).ToList();

        static ElementId ToId(long v)
        {
#if R2024
            return new ElementId(v);
#else
            return new ElementId((int)v);
#endif
        }

        class UseDestinationTypes : IDuplicateTypeNamesHandler
        {
            public DuplicateTypeAction OnDuplicateTypeNamesFound(DuplicateTypeNamesHandlerArgs args) => DuplicateTypeAction.UseDestinationTypes;
        }
    }
}

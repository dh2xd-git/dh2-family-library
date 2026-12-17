// =====================================================================
//  dh2 Library (add-in người dùng) — RevitHelpers.cs
//  FamilyValues: đọc/ghi tham số family (mm, độ, bool, chuỗi) cho Revit 2020 → 2026+.
//  SilentFailures: tắt hộp thoại cảnh báo của Revit khi đổi thông số (vỡ ràng buộc -> hoàn tác im lặng).
//  RevitPlace: load family vào dự án và đặt (Place).
// =====================================================================
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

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
    }
}

// =====================================================================
//  dh2 Family Library — ExportLibrary.cs
//  Lệnh Revit: quét thư mục .rfa, xuất cho mỗi family:
//     export/<id>/meta.json   (tên, loại, hãng, danh sách tham số, giá trị từng type)
//     export/<id>/<i>.png     (ảnh preview từng type)
//     export/<id>/<i>.obj     (lưới tam giác từng type, toạ độ Revit, mm)
//  Chạy lại được: family nào đã có meta.json thì bỏ qua (xoá thư mục để xuất lại).
//  Revit 2022+ (.NET Framework 4.8) hoặc 2025+ (.NET 8, cần package System.Drawing.Common).
// =====================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;

namespace Dh2.FamilyLibrary
{
    [Transaction(TransactionMode.Manual)]
    public class ExportLibraryCommand : IExternalCommand
    {
        // ---- SỬA 2 ĐƯỜNG DẪN NÀY ----
        // Cấu trúc gợi ý: rfa\<Hãng>\<nhóm>\*.rfa  (thư mục cấp 1 = hãng/nguồn, dùng cho bộ lọc web)
        public static string SourceDir = @"D:\dh2-library\rfa";
        public static string OutDir = @"D:\dh2-library\export";
        public static double MeshDetail = 0.3;   // 0..1, càng cao lưới càng mịn, file OBJ càng nặng

        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            Application app = data.Application.Application;
            Directory.CreateDirectory(OutDir);
            var log = new StringBuilder();
            int ok = 0, skip = 0, fail = 0;

            Document proj = app.NewProjectDocument(UnitSystem.Metric); // project tạm để đặt thử family
            Level level = EnsureLevel(proj);
            try
            {
                foreach (string path in Directory.EnumerateFiles(SourceDir, "*.rfa", SearchOption.AllDirectories))
                {
                    if (Regex.IsMatch(path, @"\.\d{4}\.rfa$", RegexOptions.IgnoreCase)) continue; // file backup
                    string id = MakeId(path);
                    string dir = Path.Combine(OutDir, id);
                    if (File.Exists(Path.Combine(dir, "meta.json"))) { skip++; continue; }
                    string rel = path.Substring(SourceDir.Length).TrimStart('\\', '/').Replace('\\', '/');
                    try { ExportOne(app, proj, level, path, id, dir, rel); ok++; }
                    catch (Exception ex) { fail++; log.AppendLine(path + " :: " + ex.Message); }
                }
            }
            finally { proj.Close(false); }

            File.WriteAllText(Path.Combine(OutDir, "_errors.log"), log.ToString(), Encoding.UTF8);
            TaskDialog.Show("dh2 Family Library", $"Đã xuất: {ok}\nBỏ qua (đã có): {skip}\nLỗi: {fail}\n\n{OutDir}");
            return Result.Succeeded;
        }

        /// <param name="rel">"&lt;Hãng&gt;/.../tên.rfa" — phần trước dấu / đầu tiên là hãng/nguồn.</param>
        public static void ExportOne(Application app, Document proj, Level level, string path, string id, string dir, string rel)
        {
            Directory.CreateDirectory(dir);
            var defs = new List<object>();
            var types = new List<Dictionary<string, object>>();
            string category;

            Document fam = app.OpenDocumentFile(path);
            Family loaded;
            try
            {
                if (!fam.IsFamilyDocument) throw new Exception("Không phải family document");
                FamilyManager fm = fam.FamilyManager;
                IList<FamilyParameter> fps = fm.GetParameters();
                foreach (FamilyParameter fp in fps)
                    defs.Add(new Dictionary<string, object>
                    {
                        ["name"] = fp.Definition.Name, ["kind"] = FamilyValues.Kind(fp),
                        ["instance"] = fp.IsInstance, ["shared"] = fp.IsShared, ["formula"] = fp.Formula
                    });
                foreach (FamilyType ft in fm.Types)
                {
                    if (string.IsNullOrWhiteSpace(ft.Name)) continue;
                    var v = new Dictionary<string, object>();
                    foreach (FamilyParameter fp in fps)
                    {
                        object val = FamilyValues.Read(ft, fp);
                        if (val != null) v[fp.Definition.Name] = val;
                    }
                    types.Add(new Dictionary<string, object> { ["name"] = ft.Name, ["v"] = v });
                }
                category = fam.OwnerFamily.FamilyCategory?.Name ?? "";
                loaded = fam.LoadFamily(proj, new FamilyValues.LoadOptions(true));
            }
            finally { fam.Close(false); }

            // Ảnh + hình học: đặt thử từng type trong project tạm rồi rollback
            foreach (ElementId sid in loaded.GetFamilySymbolIds())
            {
                var sym = (FamilySymbol)proj.GetElement(sid);
                var t = types.FirstOrDefault(x => (string)x["name"] == sym.Name);
                if (t == null) { t = new Dictionary<string, object> { ["name"] = sym.Name, ["v"] = new Dictionary<string, object>() }; types.Add(t); }
                int i = types.IndexOf(t);
                try
                {
                    using (Bitmap bmp = sym.GetPreviewImage(new Size(256, 192)))
                        if (bmp != null) { bmp.Save(Path.Combine(dir, i + ".png"), ImageFormat.Png); t["png"] = i + ".png"; }
                }
                catch { /* một số family không có preview */ }
                if (ExportGeometry(proj, level, sym, Path.Combine(dir, i + ".obj"))) t["obj"] = i + ".obj";
            }
            using (var tx = new Transaction(proj, "dh2 cleanup")) { tx.Start(); proj.Delete(loaded.Id); tx.Commit(); }

            var fi = new FileInfo(path);
            var meta = new Dictionary<string, object>
            {
                ["id"] = id, ["file"] = fi.Name, ["rel"] = rel, ["name"] = Path.GetFileNameWithoutExtension(fi.Name),
                ["brand"] = rel.Contains("/") ? rel.Substring(0, rel.IndexOf('/')) : "Khác",
                ["category"] = category, ["revit"] = app.VersionNumber,
                ["size_kb"] = (int)Math.Ceiling(fi.Length / 1024.0), ["sha1"] = Sha1File(path),
                ["params"] = defs, ["types"] = types
            };
            File.WriteAllText(Path.Combine(dir, "meta.json"), Json.Write(meta), new UTF8Encoding(false));
        }

        static bool ExportGeometry(Document proj, Level level, FamilySymbol sym, string objPath)
        {
            using (var tx = new Transaction(proj, "dh2 probe"))
            {
                tx.Start();
                try
                {
                    if (!sym.IsActive) { sym.Activate(); proj.Regenerate(); }
                    FamilyInstance inst = null;
                    try { inst = proj.Create.NewFamilyInstance(XYZ.Zero, sym, level, StructuralType.NonStructural); } catch { }
                    if (inst == null) try { inst = proj.Create.NewFamilyInstance(XYZ.Zero, sym, StructuralType.NonStructural); } catch { }
                    if (inst == null) return false;   // family host tường/mặt: chỉ có ảnh, không có OBJ
                    proj.Regenerate();
                    var w = new ObjWriter();
                    w.Add(inst.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine }));
                    return w.Save(objPath);
                }
                finally { tx.RollBack(); }
            }
        }

        public static Level EnsureLevel(Document doc)
        {
            Level lv = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).FirstOrDefault();
            if (lv != null) return lv;
            using (var t = new Transaction(doc, "dh2 level")) { t.Start(); lv = Level.Create(doc, 0); t.Commit(); }
            return lv;
        }

        // id ổn định, chỉ ký tự ASCII (dùng làm tên asset trên GitHub Release và URL)
        public static string MakeId(string path) =>
            MakeIdFromRel(path.Substring(SourceDir.Length).TrimStart('\\', '/').Replace('\\', '/'));

        /// <summary>Cùng hãng + cùng tên file => cùng id (dùng chung cho export hàng loạt và upload từng family).</summary>
        public static string MakeIdFromRel(string relPath)
        {
            string[] seg = relPath.ToLowerInvariant().Split('/');
            string rel = seg.Length > 1 ? seg[0] + "/" + seg[seg.Length - 1] : seg[0];   // khoá = hãng + tên file
            string a = Regex.Replace(Path.GetFileNameWithoutExtension(relPath).ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (a.Length > 40) a = a.Substring(0, 40).Trim('-');
            using (var sh = SHA1.Create())
            {
                string hx = BitConverter.ToString(sh.ComputeHash(Encoding.UTF8.GetBytes(rel)), 0, 4).Replace("-", "").ToLowerInvariant();
                return (a.Length > 0 ? a + "-" : "f-") + hx;
            }
        }

        static string Sha1File(string path)
        {
            using (var sh = SHA1.Create()) using (var fs = File.OpenRead(path))
                return BitConverter.ToString(sh.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }
    }

    /// <summary>Gom lưới tam giác từ GeometryElement và ghi file OBJ (mm, Z hướng lên).</summary>
    class ObjWriter
    {
        readonly List<XYZ> _v = new List<XYZ>();
        readonly List<int[]> _f = new List<int[]>();

        public void Add(GeometryElement ge)
        {
            if (ge == null) return;
            foreach (GeometryObject go in ge)
            {
                if (go is Solid s && s.Faces.Size > 0) { foreach (Face face in s.Faces) AddMesh(face.Triangulate(ExportLibraryCommand.MeshDetail)); }
                else if (go is Mesh m) AddMesh(m);
                else if (go is GeometryInstance gi) Add(gi.GetInstanceGeometry());
            }
        }
        void AddMesh(Mesh m)
        {
            if (m == null) return;
            int b = _v.Count;
            for (int i = 0; i < m.Vertices.Count; i++) _v.Add(m.Vertices[i]);
            for (int i = 0; i < m.NumTriangles; i++)
            {
                MeshTriangle t = m.get_Triangle(i);
                _f.Add(new[] { b + (int)t.get_Index(0) + 1, b + (int)t.get_Index(1) + 1, b + (int)t.get_Index(2) + 1 });
            }
        }
        public bool Save(string path)
        {
            if (_f.Count == 0) return false;
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("# dh2 Family Library — Revit coords, mm\n");
            foreach (XYZ p in _v) sb.Append("v ").Append((p.X * 304.8).ToString("0.#", ci)).Append(' ')
                                   .Append((p.Y * 304.8).ToString("0.#", ci)).Append(' ').Append((p.Z * 304.8).ToString("0.#", ci)).Append('\n');
            foreach (int[] f in _f) sb.Append("f ").Append(f[0]).Append(' ').Append(f[1]).Append(' ').Append(f[2]).Append('\n');
            File.WriteAllText(path, sb.ToString());
            return true;
        }
    }

    /// <summary>Đọc/ghi giá trị tham số family với đơn vị dễ dùng (mm, độ, true/false).</summary>
    public static class FamilyValues
    {
        // Revit 2020–2021: API đơn vị cũ (ParameterType/DisplayUnitType). Revit 2022+: ForgeTypeId.
        // Build với hằng PRE2022 cho Revit 2020/2021 (xem Dh2.FamilyLibrary.csproj).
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

    /// <summary>JSON writer tối giản, không cần thư viện ngoài.</summary>
    static class Json
    {
        public static string Write(object o) { var sb = new StringBuilder(); W(sb, o); return sb.ToString(); }
        static void W(StringBuilder sb, object o)
        {
            switch (o)
            {
                case null: sb.Append("null"); break;
                case string s:
                    sb.Append('"');
                    foreach (char c in s)
                    {
                        if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                        else if (c < 0x20) sb.AppendFormat("\\u{0:x4}", (int)c);
                        else sb.Append(c);
                    }
                    sb.Append('"'); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case double d when double.IsNaN(d) || double.IsInfinity(d): sb.Append("null"); break;
                case IDictionary<string, object> dict:
                    sb.Append('{'); bool first = true;
                    foreach (var kv in dict) { if (!first) sb.Append(','); first = false; W(sb, kv.Key); sb.Append(':'); W(sb, kv.Value); }
                    sb.Append('}'); break;
                case IEnumerable e:
                    sb.Append('['); bool f2 = true;
                    foreach (object x in e) { if (!f2) sb.Append(','); f2 = false; W(sb, x); }
                    sb.Append(']'); break;
                case IFormattable n: sb.Append(n.ToString(null, CultureInfo.InvariantCulture)); break;
                default: W(sb, o.ToString()); break;
            }
        }
    }
}

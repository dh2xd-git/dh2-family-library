// =====================================================================
//  dh2 Family Library — MorphExporter.cs
//  "Builder tự động": khi upload/xuất family, add-in tự đo xem MỖI tham số kích thước
//  làm hình học thay đổi thế nào, để web dựng lại hình cho giá trị bất kỳ mà không cần vẽ tay.
//
//  Cách làm (trong family document, không lưu gì vào file .rfa):
//    1. Lấy lưới tam giác của family ở type hiện tại  -> hình gốc.
//    2. Với từng tham số độ dài/góc KHÔNG có công thức: đặt giá trị +Δ và −Δ, regenerate,
//       lấy lại lưới, rollback. Độ dịch của từng đỉnh / Δ = "hệ số" của tham số đó.
//    3. Web: đỉnh = gốc + Σ hệ số × (giá trị mới − giá trị gốc).
//  Chính xác với quan hệ tuyến tính (kích thước, vị trí, công thức cộng/trừ/nhân hằng số).
//  Góc quay là phi tuyến -> đánh dấu "gần đúng", web giới hạn ±15°.
//  Tham số làm đổi số lượng phần tử (mảng, ẩn/hiện) bị bỏ qua.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Dh2.FamilyLibrary
{
    public static class MorphExporter
    {
        public static bool Enabled = true;
        public static int MaxParams = 40;          // tối đa số tham số được đo (mỗi tham số = 2 lần regenerate)
        public static int MaxVertices = 60000;     // family quá nặng thì bỏ qua builder tự động
        const double FT = 304.8;

        class Snap { public List<XYZ> V; public List<int[]> F; }

        /// <returns>true nếu ghi được morph.json (có ít nhất 1 tham số ảnh hưởng hình học).</returns>
        public static bool Export(Document fam, string outPath)
        {
            FamilyManager fm = fam.FamilyManager;
            FamilyType baseType = fm.CurrentType ?? fm.Types.Cast<FamilyType>().FirstOrDefault();
            if (baseType == null) return false;

            Snap b = Capture(fam);
            if (b == null || b.V.Count == 0 || b.V.Count > MaxVertices) return false;

            var cands = fm.GetParameters()
                .Where(fp => string.IsNullOrEmpty(fp.Formula) && !fp.IsReporting && fp.StorageType == StorageType.Double)
                .Where(fp => { string k = FamilyValues.Kind(fp); return k == "length" || k == "angle"; })
                .Take(MaxParams).ToList();

            var outParams = new List<string>();
            var ci = CultureInfo.InvariantCulture;
            foreach (FamilyParameter fp in cands)
            {
                double? cur = baseType.AsDouble(fp);
                if (cur == null) continue;
                bool angle = FamilyValues.Kind(fp) == "angle";
                double v0 = cur.Value;                                   // đơn vị nội bộ (feet / radian)
                double step = angle ? 2 * Math.PI / 180 : Math.Max(10 / FT, Math.Abs(v0) * 0.05);
                double lo = v0 - step, hi = v0 + step;
                if (!angle && lo <= 0 && v0 > 0) lo = v0;                // không cho độ dài âm: đo một phía

                Snap p = Perturb(fam, fm, fp, hi), m = lo == v0 ? b : Perturb(fam, fm, fp, lo);
                if (p == null || m == null || p.V.Count != b.V.Count || m.V.Count != b.V.Count) continue;

                double unit = angle ? (hi - lo) * 180 / Math.PI : (hi - lo) * FT;   // độ / mm
                var sb = new StringBuilder();
                double nonlin = 0; int n = 0;
                for (int i = 0; i < b.V.Count; i++)
                {
                    XYZ g = (p.V[i] - m.V[i]) * (FT / unit);              // mm thay đổi cho mỗi mm (hoặc mỗi độ)
                    if (g.GetLength() < 1e-5) continue;
                    if (lo != v0) nonlin = Math.Max(nonlin, ((p.V[i] - b.V[i]) - (b.V[i] - m.V[i])).GetLength() * FT);
                    if (n++ > 0) sb.Append(',');
                    sb.Append('[').Append(i).Append(',').Append(G(g.X)).Append(',').Append(G(g.Y)).Append(',').Append(G(g.Z)).Append(']');
                }
                if (n == 0) continue;                                    // tham số không ảnh hưởng hình
                double def = angle ? v0 * 180 / Math.PI : v0 * FT;
                bool approx = angle || nonlin > 0.5;
                outParams.Add("{\"name\":" + Q(fp.Definition.Name) + ",\"kind\":\"" + (angle ? "angle" : "length") + "\",\"def\":" + def.ToString("0.###", ci)
                              + ",\"instance\":" + (fp.IsInstance ? "true" : "false") + ",\"approx\":" + (approx ? "true" : "false") + ",\"d\":[" + sb + "]}");
            }
            if (outParams.Count == 0) return false;

            // Kiểm tra các type khác: cùng cấu trúc lưới thì dựng được bằng hệ số
            var typeInfo = new List<string>();
            foreach (FamilyType ft in fm.Types)
            {
                string name = (ft.Name ?? "").Trim();
                bool ok = ft.Name == baseType.Name;
                if (!ok)
                    using (var t = new Transaction(fam, "dh2 morph type"))
                    {
                        var quiet = new SilentFailures();
                        SilentFailures.Apply(t, quiet);
                        t.Start();
                        try { fm.CurrentType = ft; fam.Regenerate(); Snap s = Capture(fam); ok = s != null && s.V.Count == b.V.Count; }
                        catch { ok = false; }
                        finally { if (t.HasStarted() && !t.HasEnded()) t.RollBack(); }
                        if (quiet.HadError) ok = false;
                    }
                typeInfo.Add("{\"name\":" + Q(name) + ",\"same\":" + (ok ? "true" : "false") + "}");
            }

            var o = new StringBuilder("{\"version\":1,\"unit\":\"mm\",\"v\":[");
            for (int i = 0; i < b.V.Count; i++)
            {
                if (i > 0) o.Append(',');
                o.Append(R(b.V[i].X * FT)).Append(',').Append(R(b.V[i].Y * FT)).Append(',').Append(R(b.V[i].Z * FT));
            }
            o.Append("],\"f\":[");
            for (int i = 0; i < b.F.Count; i++)
            {
                if (i > 0) o.Append(',');
                o.Append(b.F[i][0] - 1).Append(',').Append(b.F[i][1] - 1).Append(',').Append(b.F[i][2] - 1);
            }
            o.Append("],\"baseType\":").Append(Q((baseType.Name ?? "").Trim()))
             .Append(",\"types\":[").Append(string.Join(",", typeInfo)).Append("]")
             .Append(",\"params\":[").Append(string.Join(",", outParams)).Append("]}");
            File.WriteAllText(outPath, o.ToString(), new UTF8Encoding(false));
            return true;
        }

        static Snap Perturb(Document fam, FamilyManager fm, FamilyParameter fp, double value)
        {
            var quiet = new SilentFailures();
            Snap snap = null;
            using (var t = new Transaction(fam, "dh2 morph"))
            {
                SilentFailures.Apply(t, quiet);
                t.Start();
                try { fm.Set(fp, value); fam.Regenerate(); snap = Capture(fam); }
                catch { snap = null; }                                   // giá trị làm family lỗi ràng buộc
                finally { if (t.HasStarted() && !t.HasEnded()) t.RollBack(); }
            }
            return quiet.HadError ? null : snap;                         // vỡ ràng buộc => bỏ qua tham số, không hỏi người dùng
        }

        /// <summary>Lưới tam giác của các khối hình (solid, family lồng) đang hiện trong family document.</summary>
        static Snap Capture(Document fam)
        {
            var w = new ObjWriter();
            var opt = new Options { DetailLevel = ViewDetailLevel.Fine, IncludeNonVisibleObjects = false };
            foreach (Element e in new FilteredElementCollector(fam).WhereElementIsNotElementType())
            {
                if (e is GenericForm gf) { if (!gf.IsSolid) continue; }  // bỏ khối void
                else if (!(e is FreeFormElement) && !(e is FamilyInstance)) continue;   // bỏ tường host, mặt phẳng tham chiếu, đường, kích thước…
                Parameter vis = e.get_Parameter(BuiltInParameter.IS_VISIBLE_PARAM);
                if (vis != null && vis.HasValue && vis.AsInteger() == 0) continue;
                w.Add(e.get_Geometry(opt));
            }
            return new Snap { V = w.Vertices, F = w.Faces };
        }

        static string G(double x) => (Math.Abs(x) < 1e-5 ? 0 : x).ToString("0.#####", CultureInfo.InvariantCulture);
        static string R(double x) => (Math.Round(x * 10) / 10).ToString("0.#", CultureInfo.InvariantCulture);
        static string Q(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "") { if (c == '"' || c == '\\') sb.Append('\\').Append(c); else if (c < 0x20) sb.AppendFormat("\\u{0:x4}", (int)c); else sb.Append(c); }
            return sb.Append('"').ToString();
        }
    }

    /// <summary>Xử lý lỗi/cảnh báo của Revit trong im lặng: xoá cảnh báo, lỗi thì rollback và ghi nhận
    /// (thay vì bật hộp thoại "Errors must be addressed" chặn người dùng).</summary>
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
}

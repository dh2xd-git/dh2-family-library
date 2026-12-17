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
        // Thư mục gốc: D:\dh2-library (máy không có ổ D thì Documents\dh2-library)
        //   rfa\<Hãng>\<Thư mục Revit>\[thư mục con]\*.rfa   -> nguồn
        //   export\                                         -> kết quả cho build_catalog.py
        // Thư mục rfa chưa có thì lệnh tự tạo sẵn cấu trúc mẫu và mở ra.
        public static string Root = Directory.Exists(@"D:\")
            ? @"D:\dh2-library"
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "dh2-library");
        public static string SourceDir = Path.Combine(Root, "rfa");
        public static string OutDir = Path.Combine(Root, "export");

        // Tên thư mục cấp 2 nên trùng cây thư mục trên web (docs/folders.json) để family vào đúng chỗ
        static readonly string[] SampleFolders = { "Casework", "Doors", "Electrical", "Furniture", "Generic Models", "Lighting",
            "Mechanical", "Plumbing", "Railings", "Specialty Equipment", "Structural Columns", "Structural Framing", "Windows" };

        /// <summary>Tạo rfa\dh2\<thư mục mẫu> + HUONG-DAN.txt rồi mở thư mục.</summary>
        static void CreateSample()
        {
            foreach (string f in SampleFolders) Directory.CreateDirectory(Path.Combine(SourceDir, "dh2", f));
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(Path.Combine(SourceDir, "HUONG-DAN.txt"),
                "dh2 Family Library - thư mục nguồn cho lệnh Xuất hàng loạt (tab dh2 Git)\r\n\r\n" +
                "Cấu trúc:\r\n" +
                "  " + SourceDir + "\\<Hãng>\\<Thư mục Revit>\\[thư mục con]\\tên family.rfa\r\n\r\n" +
                "Ví dụ:\r\n" +
                "  rfa\\dh2\\Doors\\Cửa nhôm\\Cửa đi 2 cánh.rfa     -> hãng dh2, thư mục web Doors › Cửa nhôm\r\n" +
                "  rfa\\Xingfa\\Windows\\Cửa sổ mở quay.rfa        -> hãng Xingfa, thư mục web Windows\r\n\r\n" +
                "- Thư mục cấp 1 = hãng / nguồn (bộ lọc Hãng trên web). Thêm hãng: tạo thư mục mới cạnh 'dh2'.\r\n" +
                "- Thư mục cấp 2 = thư mục trên web, nên đặt đúng tên như thư viện Revit:\r\n    " +
                "Annotations, Casework, Columns, Detail Items, Doors, Electrical, Entourage, Fire Protection, Furniture, " +
                "Furniture System, Generic Models, Lighting, Mass, Mechanical, Openings, Pipe, Planting, Plumbing, Profiles, " +
                "Railings, Site, Specialty Equipment, Structural Columns, Structural Connections, Structural Foundations, " +
                "Structural Framing, Structural Trusses, Windows ...\r\n" +
                "  Tên khác (vd 'Hàng rào') vẫn được, web sẽ thêm thư mục mới.\r\n" +
                "- Thư mục cấp 3 trở xuống (tuỳ ý) = thư mục con trên web.\r\n" +
                "- Thư mục trống không sao, cứ để.\r\n" +
                "- Chép file .rfa vào xong, quay lại Revit bấm Xuất hàng loạt. Kết quả ở " + OutDir + "\r\n" +
                "- Chỉ vài family thì dùng nút Upload family cho nhanh, không cần thư mục này.\r\n",
                new UTF8Encoding(true));
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SourceDir) { UseShellExecute = true }); } catch { }
        }
        public static double MeshDetail = 0.3;   // 0..1, càng cao lưới càng mịn, file OBJ càng nặng

        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            Application app = data.Application.Application;
            if (!Directory.Exists(SourceDir))
            {
                CreateSample();
                TaskDialog.Show("dh2 Family Library",
                    "Chưa có thư mục nguồn, đã tạo sẵn:\n" + SourceDir + "\\dh2\\<Doors, Casework, Generic Models…>\n\n" +
                    "Chép file .rfa vào đúng thư mục (xem HUONG-DAN.txt vừa mở), rồi bấm Xuất hàng loạt lần nữa.\n\n" +
                    "Cấu trúc: rfa\\<Hãng>\\<Thư mục Revit>\\[thư mục con]\\tên.rfa");
                return Result.Cancelled;
            }
            if (!Directory.EnumerateFiles(SourceDir, "*.rfa", SearchOption.AllDirectories).Any())
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SourceDir) { UseShellExecute = true }); } catch { }
                TaskDialog.Show("dh2 Family Library", "Thư mục " + SourceDir + " chưa có file .rfa nào.\n\nChép family vào rfa\\<Hãng>\\<Thư mục Revit>\\… (xem HUONG-DAN.txt) rồi bấm lại.");
                return Result.Cancelled;
            }
            Directory.CreateDirectory(OutDir);
            var log = new StringBuilder();
            int ok = 0, skip = 0, fail = 0;

            Document proj = NewTempProject(app); // project tạm để đặt thử family
            Level level = EnsureLevel(proj);
            try
            {
                foreach (string path in Directory.EnumerateFiles(SourceDir, "*.rfa", SearchOption.AllDirectories))
                {
                    if (Regex.IsMatch(path, @"\.\d{4}\.rfa$", RegexOptions.IgnoreCase)) continue; // file backup
                    string id = MakeId(path);
                    string dir = Path.Combine(OutDir, id);
                    if (File.Exists(Path.Combine(dir, "meta.json")))
                    {
                        // đã xuất và file .rfa không đổi -> bỏ qua; file đã sửa -> xuất lại
                        if (string.Equals(MetaSha1(dir), Sha1File(path), StringComparison.OrdinalIgnoreCase)) { skip++; continue; }
                        try { Directory.Delete(dir, true); } catch { }
                    }
                    string rel = path.Substring(SourceDir.Length).TrimStart('\\', '/').Replace('\\', '/');
                    try { ExportOne(app, proj, level, path, id, dir, rel); ok++; }
                    catch (Exception ex) { fail++; log.AppendLine(path + " :: " + ex.Message); }
                }
            }
            finally { proj.Close(false); }

            File.WriteAllText(Path.Combine(OutDir, "_errors.log"), log.ToString(), Encoding.UTF8);

            // ---- bước tiếp: đưa lên web ngay (thay cho build_catalog.py) ----
            var pending = PendingPublish();
            string summary = $"Đã xuất: {ok}   ·   Bỏ qua (không đổi): {skip}   ·   Lỗi: {fail}" + (fail > 0 ? "\nChi tiết lỗi: " + Path.Combine(OutDir, "_errors.log") : "");
            if (pending.Count == 0)
            {
                TaskDialog.Show("dh2 Family Library", summary + "\n\nMọi family đã xuất đều đã có trên web.");
                return Result.Succeeded;
            }
            var td = new TaskDialog("dh2 Family Library")
            {
                MainInstruction = $"Đưa {pending.Count} family lên web?",
                MainContent = summary + $"\n\n{pending.Count} family chưa có trên web hoặc đã sửa so với bản trên web.",
                FooterText = "Revit sẽ bận trong lúc upload (khoảng 10–30 giây mỗi family). Dùng token đã lưu khi Upload family."
            };
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Đưa lên web ngay", string.Join(", ", pending.Take(6).Select(x => x.Name)) + (pending.Count > 6 ? $" … (+{pending.Count - 6})" : ""));
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Để sau", "Lần sau bấm Xuất hàng loạt, add-in sẽ hỏi lại.");
            if (td.Show() != TaskDialogResult.CommandLink1) return Result.Succeeded;
            PublishPending(pending);
            return Result.Succeeded;
        }

        // ================================================================ đưa lên web
        class Pending { public string Dir, Rfa, Name, Folder, Sha1; }

        /// <summary>Thư mục export có meta.json mà chưa đưa lên web (hoặc đã sửa sau lần đưa trước).</summary>
        static List<Pending> PendingPublish()
        {
            var list = new List<Pending>();
            if (!Directory.Exists(OutDir)) return list;
            foreach (string dir in Directory.EnumerateDirectories(OutDir))
            {
                string metaFile = Path.Combine(dir, "meta.json");
                if (!File.Exists(metaFile)) continue;
                try
                {
                    var m = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(metaFile, Encoding.UTF8));
                    string sha = (string)m["sha1"] ?? "", rel = (string)m["rel"] ?? "";
                    string done = Path.Combine(dir, "published.txt");
                    if (File.Exists(done) && File.ReadAllText(done).Trim() == sha) continue;
                    string rfa = Path.Combine(SourceDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(rfa)) continue;
                    string[] seg = rel.Split('/');
                    list.Add(new Pending
                    {
                        Dir = dir, Rfa = rfa, Sha1 = sha,
                        Name = (string)m["name"] ?? Path.GetFileNameWithoutExtension(rfa),
                        Folder = seg.Length > 2 ? string.Join("/", seg.Skip(1).Take(seg.Length - 2)) : null   // <Hãng>/<Thư mục>/…/tên.rfa
                    });
                }
                catch { }
            }
            return list;
        }

        static void PublishPending(List<Pending> pending)
        {
            var cfg = LibrarySettings.Load();
            if (string.IsNullOrWhiteSpace(cfg.Token))
            {
                TaskDialog.Show("dh2 Family Library", "Chưa có GitHub token đã lưu.\n\nBấm Upload family một lần (nhập token, có thể bấm Huỷ ở bước cuối), rồi bấm lại Xuất hàng loạt: add-in sẽ đưa các family này lên.");
                return;
            }
            GitHubLibrary gh;
            try { gh = new GitHubLibrary(cfg.Repo, cfg.Branch, cfg.Token); }
            catch (Exception ex) { TaskDialog.Show("dh2 Family Library", ex.Message); return; }
            int ok = 0; var errs = new StringBuilder();
            foreach (var p in pending)
            {
                try
                {
                    gh.Publish(p.Dir, p.Rfa, p.Name, p.Folder, keepWebFolder: true);
                    File.WriteAllText(Path.Combine(p.Dir, "published.txt"), p.Sha1);
                    ok++;
                }
                catch (Exception ex) { errs.AppendLine(p.Name + " :: " + ex.Message); }
            }
            File.WriteAllText(Path.Combine(OutDir, "_publish.log"), errs.ToString(), Encoding.UTF8);
            string web = GitHubLibrary.PagesUrlFor(cfg.Repo);
            var td = new TaskDialog("dh2 Family Library")
            {
                MainInstruction = $"Đã đưa lên web: {ok}/{pending.Count} family",
                MainContent = (errs.Length > 0 ? "Lỗi:\n" + errs.ToString().Trim() + "\n\n(" + Path.Combine(OutDir, "_publish.log") + ")\n\n" : "") +
                              "Web cập nhật sau khoảng 1–2 phút.",
                CommonButtons = TaskDialogCommonButtons.Close
            };
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Mở thư viện trên web");
            if (td.Show() == TaskDialogResult.CommandLink1)
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(web) { UseShellExecute = true }); } catch { }
        }

        static string MetaSha1(string dir)
        {
            try { return (string)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(dir, "meta.json"), Encoding.UTF8))["sha1"] ?? ""; }
            catch { return ""; }
        }

        /// <param name="rel">"&lt;Hãng&gt;/.../tên.rfa" — phần trước dấu / đầu tiên là hãng/nguồn.</param>
        public static void ExportOne(Application app, Document proj, Level level, string path, string id, string dir, string rel)
        {
            Directory.CreateDirectory(dir);
            var defs = new List<object>();
            var types = new List<Dictionary<string, object>>();
            string category, morph = null;

            Document fam = app.OpenDocumentFile(path);
            Family loaded;
            bool has3D = true;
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
                    // family không đặt tên type vẫn có 1 type "rỗng" — giữ lại, đổi tên theo symbol ở dưới
                    var v = new Dictionary<string, object>();
                    foreach (FamilyParameter fp in fps)
                    {
                        object val = FamilyValues.Read(ft, fp);
                        if (val != null) v[fp.Definition.Name] = val;
                    }
                    types.Add(new Dictionary<string, object> { ["name"] = (ft.Name ?? "").Trim(), ["v"] = v });
                }
                category = fam.OwnerFamily.FamilyCategory?.Name ?? "";
                has3D = Has3DForms(fam);
                // Builder tự động: đo ảnh hưởng của từng tham số lên hình học (xem MorphExporter.cs)
                try { if (MorphExporter.Enabled && MorphExporter.Export(fam, Path.Combine(dir, "morph.json"))) morph = "morph.json"; }
                catch { morph = null; }
                loaded = fam.LoadFamily(proj, new FamilyValues.LoadOptions(true));
            }
            finally { fam.Close(false); }

            // Ảnh + hình học: đặt thử từng type trong project tạm rồi rollback
            foreach (ElementId sid in loaded.GetFamilySymbolIds())
            {
                var sym = (FamilySymbol)proj.GetElement(sid);
                var t = types.FirstOrDefault(x => (string)x["name"] == sym.Name)
                     ?? types.FirstOrDefault(x => (string)x["name"] == "");   // type không tên -> mang tên symbol
                if (t != null) t["name"] = sym.Name;
                if (t == null) { t = new Dictionary<string, object> { ["name"] = sym.Name, ["v"] = new Dictionary<string, object>() }; types.Add(t); }
                int i = types.IndexOf(t);
                try
                {
                    using (Bitmap bmp = sym.GetPreviewImage(new Size(256, 192)))
                        if (bmp != null) { using (var clear = ThumbAlpha.ClearWhite(bmp)) clear.Save(Path.Combine(dir, i + ".png"), ImageFormat.Png); t["png"] = i + ".png"; }   // bỏ nền trắng
                }
                catch { /* một số family không có preview */ }
                if (ExportGeometry(proj, level, sym, Path.Combine(dir, i + ".obj"))) t["obj"] = i + ".obj";
                else if (!has3D && ExportPlanImage(proj, level, sym, Path.Combine(dir, i + "-plan.png"), Path.Combine(dir, i + ".png")))
                {   // family chỉ có nét 2D: ảnh lấy theo mặt bằng (thay cho preview 3D trống)
                    t["plan"] = i + "-plan.png"; t["png"] = i + ".png";
                }
            }
            bool is2d = types.Any(x => x.ContainsKey("plan")) && !types.Any(x => x.ContainsKey("obj"));
            types.RemoveAll(x => (string)x["name"] == "");
            using (var tx = new Transaction(proj, "dh2 cleanup")) { tx.Start(); proj.Delete(loaded.Id); tx.Commit(); }

            var fi = new FileInfo(path);
            var meta = new Dictionary<string, object>
            {
                ["id"] = id, ["file"] = fi.Name, ["rel"] = rel, ["name"] = Path.GetFileNameWithoutExtension(fi.Name),
                ["brand"] = rel.Contains("/") ? rel.Substring(0, rel.IndexOf('/')) : "Khác",
                ["category"] = category, ["revit"] = app.VersionNumber,
                ["size_kb"] = (int)Math.Ceiling(fi.Length / 1024.0), ["sha1"] = Sha1File(path),
                ["params"] = defs, ["types"] = types, ["morph"] = morph, ["is2d"] = is2d
            };
            File.WriteAllText(Path.Combine(dir, "meta.json"), Json.Write(meta), new UTF8Encoding(false));
        }

        static bool ExportGeometry(Document proj, Level level, FamilySymbol sym, string objPath)
        {
            // Thử lần lượt: theo level -> điểm tự do -> host vào tường (cửa, cửa sổ) -> host vào mặt (face-based)
            var tries = new List<Func<FamilyInstance>>
            {
                () => proj.Create.NewFamilyInstance(XYZ.Zero, sym, level, StructuralType.NonStructural),
                () => proj.Create.NewFamilyInstance(XYZ.Zero, sym, StructuralType.NonStructural),
                () => proj.Create.NewFamilyInstance(XYZ.Zero, sym, TempWall(proj, level), level, StructuralType.NonStructural),
                () =>
                {
                    Element floor = TempFloor(proj, level);
                    proj.Regenerate();
                    Reference top = HostObjectUtils.GetTopFaces((HostObject)floor).First();
                    return proj.Create.NewFamilyInstance(top, new XYZ(0, 0, level.Elevation), XYZ.BasisX, sym);
                }
            };
            foreach (var make in tries)
            {
                using (var tx = new Transaction(proj, "dh2 probe"))
                {
                    SilentFailures.Apply(tx, new SilentFailures());   // không bật hộp thoại lỗi khi đặt thử
                    tx.Start();
                    try
                    {
                        if (!sym.IsActive) { sym.Activate(); proj.Regenerate(); }
                        FamilyInstance inst = make();
                        if (inst == null) continue;
                        proj.Regenerate();
                        var w = new ObjWriter();
                        w.Add(inst.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine }));   // chỉ lấy hình family, không lấy tường/sàn tạm
                        if (w.Save(objPath)) return true;
                    }
                    catch { /* cách này không hợp, thử cách tiếp theo */ }
                    finally { if (tx.HasStarted() && !tx.HasEnded()) tx.RollBack(); }
                }
            }
            return false;   // không đặt được (vd. host vào trần): chỉ có ảnh preview
        }

        /// <summary>Family có khối 3D không (extrusion, blend, sweep…, family lồng 3D, CAD 3D). Không có = family chỉ có nét 2D.</summary>
        static bool Has3DForms(Document fam)
        {
            try
            {
                if (new FilteredElementCollector(fam).OfClass(typeof(GenericForm)).Any()) return true;
                if (new FilteredElementCollector(fam).OfClass(typeof(FreeFormElement)).Any()) return true;
                if (new FilteredElementCollector(fam).OfClass(typeof(FamilyInstance)).Any(e => !e.ViewSpecific)) return true;
                if (new FilteredElementCollector(fam).OfClass(typeof(ImportInstance)).Any(e => !e.ViewSpecific)) return true;
                return false;
            }
            catch { return true; }
        }

        /// <summary>Đặt family vào một mặt bằng tạm, cắt khung vừa family, xuất ảnh PNG (bỏ nền trắng) + ảnh nhỏ làm thumbnail.</summary>
        static bool ExportPlanImage(Document proj, Level level, FamilySymbol sym, string planPng, string thumbPng)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "dh2plan-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            ViewPlan view = null; FamilyInstance inst = null;
            try
            {
                Directory.CreateDirectory(tmp);
                using (var tx = new Transaction(proj, "dh2 plan image"))
                {
                    SilentFailures.Apply(tx, new SilentFailures());
                    tx.Start();
                    var vft = new FilteredElementCollector(proj).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().FirstOrDefault(x => x.ViewFamily == ViewFamily.FloorPlan);
                    if (vft == null) { tx.RollBack(); return false; }
                    view = ViewPlan.Create(proj, vft.Id, level.Id);
                    try { view.ViewTemplateId = ElementId.InvalidElementId; } catch { }
                    view.DetailLevel = ViewDetailLevel.Fine;
                    try { view.Name = "dh2-plan-" + Guid.NewGuid().ToString("N").Substring(0, 6); } catch { }
                    if (!sym.IsActive) { sym.Activate(); proj.Regenerate(); }
                    var tries = new List<Func<FamilyInstance>>
                    {
                        () => proj.Create.NewFamilyInstance(XYZ.Zero, sym, view),   // detail item / annotation (vẽ riêng trong view)
                        () => proj.Create.NewFamilyInstance(XYZ.Zero, sym, level, StructuralType.NonStructural),
                        () => proj.Create.NewFamilyInstance(XYZ.Zero, sym, StructuralType.NonStructural),
                    };
                    foreach (var make in tries)
                    {
                        using (var st = new SubTransaction(proj))
                        {
                            try { st.Start(); inst = make(); proj.Regenerate(); if (inst != null && inst.get_BoundingBox(view) != null) { st.Commit(); break; } }
                            catch { }
                            inst = null;
                            if (st.HasStarted() && !st.HasEnded()) st.RollBack();
                        }
                    }
                    if (inst == null) { tx.RollBack(); view = null; return false; }

                    // ẩn mọi thứ khác (ký hiệu mặt đứng, level…) để ảnh chỉ còn family
                    var others = new FilteredElementCollector(proj, view.Id).WhereElementIsNotElementType().ToElements()
                        .Where(e => e.Id != inst.Id && !(e is FamilyInstance fi && fi.SuperComponent != null) && e.CanBeHidden(view))
                        .Select(e => e.Id).ToList();
                    if (others.Count > 0) try { view.HideElements(others); } catch { }

                    BoundingBoxXYZ bb = inst.get_BoundingBox(view), cb = view.CropBox;
                    Transform inv = cb.Transform.Inverse;
                    double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
                    foreach (var pt in new[] { bb.Min, bb.Max, new XYZ(bb.Min.X, bb.Max.Y, 0), new XYZ(bb.Max.X, bb.Min.Y, 0) })
                    {
                        XYZ q = inv.OfPoint(pt);
                        minX = Math.Min(minX, q.X); minY = Math.Min(minY, q.Y); maxX = Math.Max(maxX, q.X); maxY = Math.Max(maxY, q.Y);
                    }
                    double pad = Math.Max(Math.Max(maxX - minX, maxY - minY) * 0.06, 0.15);
                    cb.Min = new XYZ(minX - pad, minY - pad, cb.Min.Z);
                    cb.Max = new XYZ(maxX + pad, maxY + pad, cb.Max.Z);
                    view.CropBox = cb; view.CropBoxActive = true; view.CropBoxVisible = false;
                    try { view.get_Parameter(BuiltInParameter.VIEWER_ANNOTATION_CROP_ACTIVE)?.Set(0); } catch { }
                    tx.Commit();
                }

                var o = new ImageExportOptions
                {
                    ExportRange = ExportRange.SetOfViews, ZoomType = ZoomFitType.FitToPage, PixelSize = 900,
                    ImageResolution = ImageResolution.DPI_150, HLRandWFViewsFileType = ImageFileType.PNG,
                    ShadowViewsFileType = ImageFileType.PNG, FilePath = Path.Combine(tmp, "plan"), FitDirection = FitDirectionType.Horizontal
                };
                o.SetViewsAndSheets(new List<ElementId> { view.Id });
                proj.ExportImage(o);
                string made = Directory.GetFiles(tmp, "*.png").FirstOrDefault();
                if (made == null) return false;
                using (var bmp = new Bitmap(made))
                using (var clear = ThumbAlpha.ClearWhite(bmp))
                {
                    clear.Save(planPng, ImageFormat.Png);
                    double k = Math.Min(256.0 / clear.Width, 192.0 / clear.Height);
                    using (var th = new Bitmap(256, 192))
                    using (var g = Graphics.FromImage(th))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                        int w = Math.Max(1, (int)(clear.Width * k)), h = Math.Max(1, (int)(clear.Height * k));
                        g.DrawImage(clear, (256 - w) / 2, (192 - h) / 2, w, h);
                        th.Save(thumbPng, ImageFormat.Png);
                    }
                }
                return true;
            }
            catch { return false; }
            finally
            {
                if (view != null)
                    try
                    {
                        using (var tx = new Transaction(proj, "dh2 plan cleanup"))
                        {
                            tx.Start();
                            if (inst != null && inst.IsValidObject) proj.Delete(inst.Id);
                            if (view.IsValidObject) proj.Delete(view.Id);
                            tx.Commit();
                        }
                    }
                    catch { }
                try { Directory.Delete(tmp, true); } catch { }
            }
        }

        static Wall TempWall(Document doc, Level level)
        {
            ElementId wt = doc.GetDefaultElementTypeId(ElementTypeGroup.WallType);
            if (wt == ElementId.InvalidElementId)
                wt = new FilteredElementCollector(doc).OfClass(typeof(WallType)).Cast<WallType>().First(x => x.Kind == WallKind.Basic).Id;
            return Wall.Create(doc, Line.CreateBound(new XYZ(-30, 0, 0), new XYZ(30, 0, 0)), wt, level.Id, 30, 0, false, false); // dài ~18 m, cao ~9 m
        }

        static Element TempFloor(Document doc, Level level)
        {
            double r = 30; // ~9 m mỗi phía
            var pts = new[] { new XYZ(-r, -r, 0), new XYZ(r, -r, 0), new XYZ(r, r, 0), new XYZ(-r, r, 0) };
            ElementId ft = doc.GetDefaultElementTypeId(ElementTypeGroup.FloorType);
            if (ft == ElementId.InvalidElementId) ft = new FilteredElementCollector(doc).OfClass(typeof(FloorType)).FirstElementId();
#if PRE2022
            var arr = new CurveArray();
            for (int i = 0; i < 4; i++) arr.Append(Line.CreateBound(pts[i], pts[(i + 1) % 4]));
            return doc.Create.NewFloor(arr, (FloorType)doc.GetElement(ft), level, false);
#else
            var loop = new CurveLoop();
            for (int i = 0; i < 4; i++) loop.Append(Line.CreateBound(pts[i], pts[(i + 1) % 4]));
            return Floor.Create(doc, new List<CurveLoop> { loop }, ft, level.Id);
#endif
        }

        /// <summary>Project tạm để đặt thử family: dùng template mặc định của Revit (có sẵn tường, sàn) nếu có.</summary>
        public static Document NewTempProject(Application app)
        {
            string tpl = app.DefaultProjectTemplate;
            return !string.IsNullOrEmpty(tpl) && File.Exists(tpl) ? app.NewProjectDocument(tpl) : app.NewProjectDocument(UnitSystem.Metric);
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
    /// <summary>Bỏ nền trắng của ảnh preview Revit: loang từ mép ảnh, điểm gần trắng nối với mép -> trong suốt.
    /// Phần trắng nằm bên trong vật thể (mặt lavabo, chân lan can…) được giữ nguyên. Viền được làm mờ cho khỏi răng cưa.</summary>
    static class ThumbAlpha
    {
        public static Bitmap ClearWhite(Bitmap src)
        {
            int w = src.Width, h = src.Height;
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = System.Drawing.Graphics.FromImage(bmp)) g.DrawImage(src, 0, 0, w, h);
            var rect = new System.Drawing.Rectangle(0, 0, w, h);
            var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            var px = new byte[data.Stride * h];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
            int stride = data.Stride;
            Func<int, int, int> at = (x, y) => y * stride + x * 4;                  // BGRA
            Func<int, int> mn = o => Math.Min(px[o], Math.Min(px[o + 1], px[o + 2]));
            const int T = 238;
            var bg = new bool[w * h]; var seen = new bool[w * h];
            var q = new Queue<int>();
            for (int x = 0; x < w; x++) { q.Enqueue(x); q.Enqueue((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { q.Enqueue(y * w); q.Enqueue(y * w + w - 1); }
            while (q.Count > 0)
            {
                int k = q.Dequeue(); if (seen[k]) continue; seen[k] = true;
                int x = k % w, y = k / w;
                if (mn(at(x, y)) < T) continue;
                bg[k] = true;
                if (x > 0) q.Enqueue(k - 1); if (x < w - 1) q.Enqueue(k + 1);
                if (y > 0) q.Enqueue(k - w); if (y < h - 1) q.Enqueue(k + w);
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int k = y * w + x, o = at(x, y);
                    if (bg[k]) { px[o] = px[o + 1] = px[o + 2] = 255; px[o + 3] = 0; continue; }
                    bool edge = (x > 0 && bg[k - 1]) || (x < w - 1 && bg[k + 1]) || (y > 0 && bg[k - w]) || (y < h - 1 && bg[k + w]);
                    int m = mn(o);
                    if (!edge || m < 150) continue;
                    double al = Math.Max(0, Math.Min(1, (255 - m) / 105.0));
                    if (al <= 0) { px[o + 3] = 0; continue; }
                    for (int c = 0; c < 3; c++) px[o + c] = (byte)Math.Max(0, Math.Min(255, Math.Round((px[o + c] - 255 * (1 - al)) / al)));
                    px[o + 3] = (byte)Math.Round(al * 255);
                }
            System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
            bmp.UnlockBits(data);
            return bmp;
        }
    }

    class ObjWriter
    {
        readonly List<XYZ> _v = new List<XYZ>();
        readonly List<int[]> _f = new List<int[]>();
        public List<XYZ> Vertices => _v;      // toạ độ nội bộ Revit (feet)
        public List<int[]> Faces => _f;       // chỉ số bắt đầu từ 1 (kiểu OBJ)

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

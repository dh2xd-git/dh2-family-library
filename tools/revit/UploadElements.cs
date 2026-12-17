// =====================================================================
//  dh2 Family Library — UploadElements.cs
//  Upload ĐỐI TƯỢNG HỆ THỐNG từ project: lan can, vách kính, cầu thang, ống gió, ống nước, tường…
//  (không có file .rfa). Cách làm:
//    1. Chọn đối tượng trong project (chọn trước hoặc chọn sau khi bấm nút).
//    2. Chép sang một project tạm (cùng các type cần thiết), dời về gốc toạ độ theo mặt bằng.
//    3. Lưu project tạm thành <tên>.rvt, xuất hình 3D (OBJ) và ảnh từ một view 3D.
//    4. Đưa lên thư viện như family: file .rvt lên GitHub Releases, catalog ghi kind = "rvt"
//       và copy_ids (id các đối tượng cần chép) để add-in dh2 Library đặt vào project khác.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Newtonsoft.Json.Linq;

namespace Dh2.FamilyLibrary
{
    [Transaction(TransactionMode.Manual)]
    public class UploadElementsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            UIApplication uiapp = data.Application;
            UIDocument uidoc = uiapp.ActiveUIDocument;
            Document doc = uidoc.Document;
            if (doc.IsFamilyDocument) { TaskDialog.Show("dh2", "Mở project (không phải Family Editor) rồi chọn đối tượng cần upload.\nFamily thì dùng nút Upload family."); return Result.Cancelled; }

            // ---- 1. chọn đối tượng ----
            List<ElementId> ids = uidoc.Selection.GetElementIds().Where(i => IsModel(doc.GetElement(i))).ToList();
            if (ids.Count == 0)
            {
                try
                {
                    ids = uidoc.Selection.PickObjects(ObjectType.Element, new ModelFilter(),
                        "Chọn đối tượng cần upload (lan can, vách kính, cầu thang, ống gió, ống nước…) rồi bấm Finish")
                        .Select(r => r.ElementId).ToList();
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return Result.Cancelled; }
            }
            if (ids.Count == 0) return Result.Cancelled;

            Element first = doc.GetElement(ids[0]);
            string typeName = doc.GetElement(first.GetTypeId())?.Name;
            string suggested = !string.IsNullOrWhiteSpace(typeName) ? typeName : first.Category?.Name ?? "Doi tuong";
            string revitCategory = first.Category?.Name;

            // ---- 2. hộp thoại (dùng chung với Upload family) ----
            var cfg = LibrarySettings.Load();
            List<JObject> existing = GitHubLibrary.TryListFamilies(cfg);
            JObject folders = GitHubLibrary.TryReadJson(cfg, "docs/folders.json");
            var dlg = new UploadDialog(cfg, suggested, existing, Safe(suggested) + ".rvt", folders, revitCategory)
            { Title = $"Upload {ids.Count} đối tượng lên dh2 Family Library" };
            new WindowInteropHelper(dlg).Owner = uiapp.MainWindowHandle;
            if (dlg.ShowDialog() != true) return Result.Cancelled;
            cfg.Save();

            string tmp = Path.Combine(Path.GetTempPath(), "dh2-upload", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                string fileName = Safe(dlg.DisplayName) + ".rvt";
                string rvt = Path.Combine(tmp, fileName);
                string rel = dlg.Brand + "/" + fileName;
                string id = dlg.OverwriteId ?? ExportLibraryCommand.MakeIdFromRel(rel);
                string exp = Path.Combine(tmp, "export", id);
                Directory.CreateDirectory(exp);

                // ---- 3. project tạm chứa đúng các đối tượng đã chọn ----
                Document tmpDoc = ExportLibraryCommand.NewTempProject(uiapp.Application);
                List<ElementId> copied;
                string summary;
                Dictionary<string, object> type;
                try
                {
                    copied = CopyInto(doc, ids, tmpDoc);
                    if (copied.Count == 0) throw new Exception("Không chép được đối tượng nào sang project tạm.");
                    PurgeLevels(tmpDoc, copied);
                    tmpDoc.SaveAs(rvt, new SaveAsOptions { OverwriteExistingFile = true, Compact = true, MaximumBackups = 1 });

                    // hình 3D cho web
                    var w = new ObjWriter();
                    var opt = new Options { DetailLevel = ViewDetailLevel.Fine };
                    foreach (Element e in ModelElements(tmpDoc)) w.Add(e.get_Geometry(opt));
                    bool hasObj = w.Save(Path.Combine(exp, "0.obj"));
                    bool hasPng = Snapshot(tmpDoc, Path.Combine(exp, "0.png"));

                    var cats = ModelElements(tmpDoc).Select(e => e.Category?.Name).Where(n => n != null).Distinct().ToList();
                    summary = string.Join(", ", cats);
                    type = new Dictionary<string, object>
                    {
                        ["name"] = dlg.DisplayName,
                        ["v"] = new Dictionary<string, object> { ["Số đối tượng"] = copied.Count, ["Loại đối tượng"] = summary }
                    };
                    if (hasObj) type["obj"] = "0.obj";
                    if (hasPng) type["png"] = "0.png";
                }
                finally { tmpDoc.Close(false); }   // đóng trước: Revit khoá file .rvt khi project còn mở

                {
                    var fi = new FileInfo(rvt);
                    var meta = new Dictionary<string, object>
                    {
                        ["id"] = id, ["file"] = fileName, ["rel"] = rel, ["name"] = dlg.DisplayName,
                        ["brand"] = dlg.Brand, ["category"] = revitCategory ?? "", ["revit"] = uiapp.Application.VersionNumber,
                        ["size_kb"] = (int)Math.Ceiling(fi.Length / 1024.0), ["sha1"] = Sha1(rvt),
                        ["params"] = new List<object>(), ["types"] = new List<object> { type }, ["morph"] = null,
                        ["kind"] = "rvt", ["copy_ids"] = copied.Select(i => (object)IdVal(i)).ToList()
                    };
                    File.WriteAllText(Path.Combine(exp, "meta.json"), Json.Write(meta), new UTF8Encoding(false));
                }

                // ---- 4. đưa lên GitHub ----
                var gh = new GitHubLibrary(cfg.Repo, cfg.Branch, cfg.Token);
                string url = gh.Publish(exp, rvt, dlg.DisplayName, dlg.Category);
                var td = new TaskDialog("dh2 Family Library")
                {
                    MainInstruction = (dlg.OverwriteId != null ? "Đã cập nhật: " : "Đã upload: ") + dlg.DisplayName,
                    MainContent = $"{copied.Count} đối tượng ({summary}).\nNgười dùng đặt vào project bằng add-in dh2 Library (chọn điểm trên mặt bằng).\nWeb cập nhật sau khoảng 1–2 phút.\n{url}",
                    CommonButtons = TaskDialogCommonButtons.Close
                };
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Mở trang trên web");
                if (td.Show() == TaskDialogResult.CommandLink1) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                return Result.Succeeded;
            }
            catch (Exception ex) { message = "Upload lỗi: " + ex.Message; return Result.Failed; }
            finally { try { Directory.Delete(tmp, true); } catch { } }
        }

        // ------------------------------------------------------------------ chép sang project tạm
        static List<ElementId> CopyInto(Document src, List<ElementId> ids, Document dst)
        {
            // dời tâm mặt bằng của nhóm đối tượng về gốc (0,0); giữ nguyên cao độ
            BoundingBoxXYZ box = null;
            foreach (var i in ids)
            {
                var b = src.GetElement(i)?.get_BoundingBox(null);
                if (b == null) continue;
                if (box == null) box = new BoundingBoxXYZ { Min = b.Min, Max = b.Max };
                else
                {
                    box.Min = new XYZ(Math.Min(box.Min.X, b.Min.X), Math.Min(box.Min.Y, b.Min.Y), Math.Min(box.Min.Z, b.Min.Z));
                    box.Max = new XYZ(Math.Max(box.Max.X, b.Max.X), Math.Max(box.Max.Y, b.Max.Y), Math.Max(box.Max.Z, b.Max.Z));
                }
            }
            XYZ c = box == null ? XYZ.Zero : (box.Min + box.Max) / 2;
            var opts = new CopyPasteOptions();
            opts.SetDuplicateTypeNamesHandler(new UseDestinationTypes());
            using (var t = new Transaction(dst, "dh2 copy"))
            {
                SilentFailures.Apply(t, new SilentFailures());
                t.Start();
                var res = ElementTransformUtils.CopyElements(src, ids, dst, Transform.CreateTranslation(new XYZ(-c.X, -c.Y, 0)), opts);
                t.Commit();
                return res.Where(i => dst.GetElement(i) != null).ToList();
            }
        }

        /// <summary>Xoá level không dùng (của template) để lúc đặt vào project khác khớp level theo thứ tự cao độ.</summary>
        static void PurgeLevels(Document doc, List<ElementId> keep)
        {
            var keepSet = new HashSet<ElementId>(keep);
            foreach (Level lv in new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().ToList())
            {
                if (new FilteredElementCollector(doc).OfClass(typeof(Level)).GetElementCount() <= 1) break;
                using (var t = new Transaction(doc, "dh2 purge level"))
                {
                    SilentFailures.Apply(t, new SilentFailures());
                    t.Start();
                    bool ok;
                    try { ok = !doc.Delete(lv.Id).Any(d => keepSet.Contains(d)); } catch { ok = false; }
                    if (ok) t.Commit(); else t.RollBack();
                }
            }
        }

        static IEnumerable<Element> ModelElements(Document doc) =>
            new FilteredElementCollector(doc).WhereElementIsNotElementType().Where(IsModel).Where(e => e.get_BoundingBox(null) != null);

        internal static bool IsModel(Element e) =>
            e != null && !(e is ElementType) && !(e is View) && !(e is Level) && !(e is Grid) && !e.ViewSpecific &&
            e.Category != null && e.Category.CategoryType == CategoryType.Model &&
            e.Category.Id.IntegerValueCompat() != (int)BuiltInCategory.OST_ProjectBasePoint &&
            e.Category.Id.IntegerValueCompat() != (int)BuiltInCategory.OST_SharedBasePoint &&
            e.Category.Id.IntegerValueCompat() != (int)BuiltInCategory.OST_Cameras;

        class ModelFilter : ISelectionFilter
        {
            public bool AllowElement(Element e) => IsModel(e);
            public bool AllowReference(Reference r, XYZ p) => false;
        }

        class UseDestinationTypes : IDuplicateTypeNamesHandler
        {
            public DuplicateTypeAction OnDuplicateTypeNamesFound(DuplicateTypeNamesHandlerArgs args) => DuplicateTypeAction.UseDestinationTypes;
        }

        // ------------------------------------------------------------------ ảnh từ view 3D
        static bool Snapshot(Document doc, string pngPath)
        {
            try
            {
                ElementId vft = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                    .First(x => x.ViewFamily == ViewFamily.ThreeDimensional).Id;
                View3D v;
                using (var t = new Transaction(doc, "dh2 view"))
                {
                    t.Start();
                    v = View3D.CreateIsometric(doc, vft);
                    v.DetailLevel = ViewDetailLevel.Fine;
                    v.DisplayStyle = DisplayStyle.ShadingWithEdges;
                    try { v.Name = "dh2-snapshot"; } catch { }
                    t.Commit();
                }
                string dir = Path.GetDirectoryName(pngPath), baseName = Path.Combine(dir, "snap");
                var o = new ImageExportOptions
                {
                    ExportRange = ExportRange.SetOfViews, ZoomType = ZoomFitType.FitToPage, PixelSize = 640,
                    ImageResolution = ImageResolution.DPI_150, HLRandWFViewsFileType = ImageFileType.PNG,
                    ShadowViewsFileType = ImageFileType.PNG, FilePath = baseName, FitDirection = FitDirectionType.Horizontal
                };
                o.SetViewsAndSheets(new List<ElementId> { v.Id });
                doc.ExportImage(o);
                string made = Directory.GetFiles(dir, "snap*.png").OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
                if (made == null) return false;
                using (var bmp = new Bitmap(made))
                using (var clear = ThumbAlpha.ClearWhite(bmp))
                    clear.Save(pngPath, ImageFormat.Png);
                return true;
            }
            catch { return false; }
        }

        // ------------------------------------------------------------------ tiện ích
        static string Safe(string s)
        {
            s = string.Concat((s ?? "").Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch)).Trim();
            return s.Length == 0 ? "Doi tuong" : s;
        }

        static string Sha1(string path)
        {
            using (var sh = System.Security.Cryptography.SHA1.Create()) using (var fs = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return BitConverter.ToString(sh.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        static long IdVal(ElementId id)
        {
#if R2024
            return id.Value;
#else
            return id.IntegerValue;
#endif
        }
    }

    static class ElementIdCompat
    {
        public static long IntegerValueCompat(this ElementId id)
        {
#if R2024
            return id.Value;
#else
            return id.IntegerValue;
#endif
        }
    }
}

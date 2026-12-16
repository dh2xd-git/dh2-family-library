// =====================================================================
//  dh2 Family Library — OnlineFamilyLoader.cs
//  1) OnlineFamily.Download(url, fileName): tải .rfa từ GitHub Release về cache máy
//     (lưu bằng TÊN GỐC để tên family trong Revit đúng, không phải id).
//  2) ApplyFromClipboardCommand: đọc JSON copy từ trang web (nút "Copy thông số cho Revit"),
//     tải family, tạo type mới với các thông số đó, mở FamilyPreviewWindow để xem hình thật,
//     rồi Place Family.
//  Cần tham chiếu Newtonsoft.Json.dll (có sẵn trong thư mục cài Revit).
// =====================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace Dh2.FamilyLibrary
{
    public static class OnlineFamily
    {
        public static readonly string CacheDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "dh2", "FamilyCache");
        static readonly HttpClient Http;

        static OnlineFamily()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;   // .NET Framework 4.8
            Http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };            // tự theo redirect của GitHub Release
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("dh2-family-library");
        }

        /// <summary>Tải về cache (nếu chưa có hoặc force) và trả đường dẫn file .rfa.</summary>
        public static string Download(string url, string originalFileName, bool force = false)
        {
            Directory.CreateDirectory(CacheDir);
            string path = Path.Combine(CacheDir, originalFileName);
            if (File.Exists(path) && !force) return path;
            byte[] bytes = Http.GetByteArrayAsync(url).GetAwaiter().GetResult();
            string tmp = path + ".part";
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return path;
        }

        /// <summary>Đặt family nguyên bản (không đổi thông số) — dùng cho nút "Place Family" trong browser.</summary>
        public static void Place(UIApplication uiapp, string url, string originalFileName, string typeName = null)
        {
            string path = Download(url, originalFileName);
            Document doc = uiapp.ActiveUIDocument.Document;
            Family fam;
            using (var t = new Transaction(doc, "dh2 load family"))
            {
                t.Start();
                if (!doc.LoadFamily(path, new FamilyValues.LoadOptions(false), out fam))
                    fam = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>()
                          .FirstOrDefault(f => f.Name == Path.GetFileNameWithoutExtension(originalFileName));
                t.Commit();
            }
            FamilySymbol sym = FamilyValues.FindSymbol(doc, fam, typeName);
            if (sym == null) return;
            try { uiapp.ActiveUIDocument.PromptForFamilyInstancePlacement(sym); }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { }
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class ApplyFromClipboardCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            string txt = System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : "";
            JObject j;
            try { j = JObject.Parse(txt); }
            catch { TaskDialog.Show("dh2", "Clipboard không chứa JSON. Trên web bấm \"Copy thông số cho Revit\" trước."); return Result.Cancelled; }

            string file = (string)j["family"], url = (string)j["url"];
            string baseType = (string)j["baseType"], newType = (string)j["newType"] ?? baseType + "_web";
            var values = ((JObject)j["params"] ?? new JObject()).Properties().ToDictionary(p => p.Name, p => ToObject(p.Value));

            string path;
            try { path = OnlineFamily.Download(url, file); }
            catch (Exception ex) { message = "Không tải được family: " + ex.Message; return Result.Failed; }

            bool placed = FamilyPreview.Show(data.Application, path, famDoc =>
            {
                FamilyManager fm = famDoc.FamilyManager;
                var quiet = new SilentFailures();
                using (var t = new Transaction(famDoc, "dh2 apply web params"))
                {
                    SilentFailures.Apply(t, quiet);
                    t.Start();
                    FamilyType start = fm.Types.Cast<FamilyType>().FirstOrDefault(x => x.Name == baseType);
                    if (start != null) fm.CurrentType = start;
                    FamilyType exist = fm.Types.Cast<FamilyType>().FirstOrDefault(x => x.Name == newType);
                    if (exist != null) fm.CurrentType = exist; else fm.NewType(newType);
                    var skipped = new List<string>();
                    foreach (var kv in values)
                        if (!FamilyValues.Set(fm, fm.get_Parameter(kv.Key), kv.Value)) skipped.Add(kv.Key);
                    t.Commit();
                    if (quiet.HadError)
                        TaskDialog.Show("dh2", "Bộ thông số từ web làm family vỡ ràng buộc kích thước nên chưa áp dụng được.\n" +
                                               "Cửa sổ Preview mở với type gốc: chỉnh từng thông số trong đó.");
                    if (skipped.Count > 0)
                        TaskDialog.Show("dh2", "Không gán được (không có trong family hoặc do công thức điều khiển):\n" + string.Join(", ", skipped));
                }
                return newType;
            });
            return placed ? Result.Succeeded : Result.Cancelled;
        }

        static object ToObject(JToken v)
        {
            switch (v.Type)
            {
                case JTokenType.Boolean: return (bool)v;
                case JTokenType.Integer:
                case JTokenType.Float: return (double)v;
                default: return (string)v;
            }
        }
    }
}

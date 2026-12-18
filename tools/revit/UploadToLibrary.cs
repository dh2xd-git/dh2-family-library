// =====================================================================
//  dh2 Family Library — UploadToLibrary.cs
//  Lệnh "Upload to dh2 Library": đưa 1 family từ Revit lên web, không cần Python/gh.
//    • Đang ở Family Editor  -> upload family đang mở (phải Save trước).
//    • Đang ở project        -> chọn 1 family instance (hoặc chọn trước rồi chạy lệnh).
//  Các bước tự động:
//    1. Lưu bản sao .rfa ra thư mục tạm, xuất meta.json + ảnh + OBJ (dùng lại ExportLibrary).
//    2. Upload .rfa lên GitHub Release (lib-001, lib-002…; trùng tên thì thay file cũ).
//    3. Cập nhật docs/catalog.json + thumbs + models trong MỘT commit (Git Data API).
//       Nếu có người khác vừa push, tự đọc lại và thử lại (tối đa 3 lần).
//    4. GitHub Pages tự build lại -> family xuất hiện trên web sau ~1–2 phút.
//  Token: fine-grained personal access token, chỉ repo thư viện, quyền "Contents: Read and write".
//  Token được mã hoá bằng DPAPI (chỉ tài khoản Windows của bạn giải mã được) trong %AppData%\dh2\settings.json.
//  Tham chiếu thêm: Newtonsoft.Json.dll (thư mục Revit), System.Security (.NET 4.8)
//  hoặc package System.Security.Cryptography.ProtectedData (.NET 8 / Revit 2025+).
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TextBox = System.Windows.Controls.TextBox;
using Grid = System.Windows.Controls.Grid;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;

namespace Dh2.FamilyLibrary
{
    [Transaction(TransactionMode.Manual)]
    public class UploadFamilyCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            UIApplication uiapp = data.Application;
            UIDocument uidoc = uiapp.ActiveUIDocument;
            Document doc = uidoc.Document;
            string tmp = Path.Combine(Path.GetTempPath(), "dh2-upload", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);

            // ---- 1. lấy file .rfa ----
            string rfa, revitCategory;
            if (doc.IsFamilyDocument)
            {
                revitCategory = doc.OwnerFamily?.FamilyCategory?.Name;
                if (string.IsNullOrEmpty(doc.PathName) || doc.IsModified)
                { TaskDialog.Show("dh2", "Hãy Save family trước khi upload."); return Result.Cancelled; }
                rfa = Path.Combine(tmp, Path.GetFileName(doc.PathName));
                File.Copy(doc.PathName, rfa);
            }
            else
            {
                Family fam = PickFamily(uidoc);
                if (fam == null) return Result.Cancelled;
                revitCategory = fam.FamilyCategory?.Name;
                if (fam.IsInPlace || !fam.IsEditable)
                { TaskDialog.Show("dh2", "Family in-place hoặc family hệ thống không upload được."); return Result.Cancelled; }
                string safe = string.Concat(fam.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
                rfa = Path.Combine(tmp, safe + ".rfa");
                Document fd = doc.EditFamily(fam);
                try { fd.SaveAs(rfa, new SaveAsOptions { OverwriteExistingFile = true }); }
                finally { fd.Close(false); }
            }

            // ---- 2. hộp thoại: repo, token, hãng, tên hiển thị ----
            var cfg = LibrarySettings.Load();
            List<JObject> existing = GitHubLibrary.TryListFamilies(cfg);   // để chọn family cần ghi đè
            JObject folders = GitHubLibrary.TryReadJson(cfg, "docs/folders.json");   // cây thư mục chuẩn (giống thư viện Revit)
            var dlg = new UploadDialog(cfg, Path.GetFileNameWithoutExtension(rfa), existing, Path.GetFileName(rfa), folders, revitCategory);
            new WindowInteropHelper(dlg).Owner = uiapp.MainWindowHandle;
            if (dlg.ShowDialog() != true) return Result.Cancelled;
            cfg.Save();

            // ---- 3. xuất meta / ảnh / OBJ ----
            string rel = dlg.Brand + "/" + Path.GetFileName(rfa);
            string id = dlg.OverwriteId ?? ExportLibraryCommand.MakeIdFromRel(rel);   // ghi đè: giữ id cũ => link chia sẻ không đổi
            string exp = Path.Combine(tmp, "export", id);
            Document proj = ExportLibraryCommand.NewTempProject(uiapp.Application);
            try { ExportLibraryCommand.ExportOne(uiapp.Application, proj, ExportLibraryCommand.EnsureLevel(proj), rfa, id, exp, rel); }
            finally { proj.Close(false); }

            // ---- 4. đưa lên GitHub ----
            try
            {
                var gh = new GitHubLibrary(cfg.Repo, cfg.Branch, cfg.Token);
                string url = gh.Publish(exp, rfa, dlg.DisplayName, dlg.Category);
                var td = new TaskDialog("dh2 Family Library")
                {
                    MainInstruction = (dlg.OverwriteId != null ? "Đã cập nhật: " : "Đã upload: ") + dlg.DisplayName,
                    MainContent = "Web sẽ cập nhật sau khoảng 1–2 phút (GitHub Pages build lại).\n" + url,
                    CommonButtons = TaskDialogCommonButtons.Close
                };
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Mở trang family trên web");
                if (td.Show() == TaskDialogResult.CommandLink1) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                return Result.Succeeded;
            }
            catch (Exception ex) { message = "Upload lỗi: " + ex.Message; return Result.Failed; }
            finally { try { Directory.Delete(tmp, true); } catch { } }
        }

        static Family PickFamily(UIDocument uidoc)
        {
            Document doc = uidoc.Document;
            var pre = uidoc.Selection.GetElementIds().Select(doc.GetElement).OfType<FamilyInstance>().FirstOrDefault();
            if (pre != null) return pre.Symbol.Family;
            try
            {
                Reference r = uidoc.Selection.PickObject(ObjectType.Element, new FamilyInstanceFilter(), "Chọn family cần upload");
                return (doc.GetElement(r) as FamilyInstance)?.Symbol.Family;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return null; }
        }

        class FamilyInstanceFilter : ISelectionFilter
        {
            public bool AllowElement(Element e) => e is FamilyInstance;
            public bool AllowReference(Reference r, XYZ p) => false;
        }
    }

    // ------------------------------------------------------------------
    //  Gọi GitHub REST API: Releases + Git Data API (blobs/trees/commits/refs)
    // ------------------------------------------------------------------
    public class GitHubLibrary
    {
        const int PerRelease = 900;   // giới hạn GitHub: 1000 asset / release
        readonly string _repo, _branch;
        readonly HttpClient _http;

        public GitHubLibrary(string repo, string branch, string token)
        {
            if (string.IsNullOrWhiteSpace(token)) throw new Exception("Chưa nhập GitHub token.");
            _repo = repo.Trim().Trim('/'); _branch = string.IsNullOrWhiteSpace(branch) ? "main" : branch.Trim();
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            _http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("dh2-family-library");
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
            _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        }

        string Api(string path) => "https://api.github.com/repos/" + _repo + path;

        /// <returns>Link tới family trên web.</returns>
        // 422: branch vừa có commit khác -> làm lại trên commit mới nhất.
        // 403: commit dựng trên bản cũ trong khi repo vừa đổi .github/workflows (token không có quyền Workflows
        //      nên GitHub chặn) -> đọc lại branch là hết; lần cuối vẫn 403 thì đúng là token thiếu quyền ghi.
        static bool RefRetry(HttpResponseMessage res, int attempt)
        {
            int code = (int)res.StatusCode;
            if (code == 422) return true;
            if (code == 403 && attempt < 2) { System.Threading.Thread.Sleep(1500); return true; }
            string body = res.Content.ReadAsStringAsync().Result;
            if (code == 403 || code == 404)
                throw new Exception("GitHub từ chối ghi vào repo (" + code + ").\n\nToken hiện tại không có quyền ghi. Tạo lại token: GitHub → Settings → Developer settings → Fine-grained tokens, " +
                    "Repository access: chọn repo dh2-family-library, Permissions → Contents: Read and write (thêm Workflows: Read and write càng tốt). Rồi bấm Cài đặt trong tab dh2 Git và dán token mới.\n\n" + body);
            throw new Exception("Cập nhật branch lỗi " + code + ": " + body);
        }

        // keepWebFolder: xuất hàng loạt (thư mục lấy theo ổ đĩa) -> nếu admin đã kéo family sang thư mục khác trên web thì giữ thư mục trên web
        public string Publish(string exportDir, string rfaPath, string displayName, string category = null, bool keepWebFolder = false)
        {
            JObject meta = JObject.Parse(File.ReadAllText(Path.Combine(exportDir, "meta.json"), Encoding.UTF8));
            string id = (string)meta["id"];
            bool uploaded = false;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                string head = (string)Send(HttpMethod.Get, Api("/git/ref/heads/" + _branch))["object"]["sha"];
                string baseTree = (string)Send(HttpMethod.Get, Api("/git/commits/" + head))["tree"]["sha"];
                JObject catalog = ReadJson("docs/catalog.json") ?? new JObject { ["name"] = "dh2 Family Library", ["families"] = new JArray() };
                JObject rules = ReadJson("docs/builders.json") ?? new JObject();
                var fams = (JArray)catalog["families"];
                JObject old = fams.OfType<JObject>().FirstOrDefault(f => (string)f["id"] == id);
                // family upload từ web: file nằm trong repo (repo_file), asset là link đầy đủ -> chuyển sang Release
                string oldRepoFile = (string)old?["repo_file"];
                string oldAsset = (string)old?["asset"] ?? "";
                string tag = old != null && !oldAsset.StartsWith("http") && oldAsset.Contains("/") ? oldAsset.Split('/')[0] : PickTag(fams);

                string ext = Path.GetExtension(rfaPath).ToLowerInvariant();   // .rfa (family) hoặc .rvt (đối tượng hệ thống)
                if (!uploaded) { UploadAsset(EnsureRelease(tag), id + ext, rfaPath); uploaded = true; }

                var files = new List<KeyValuePair<string, byte[]>>();
                JObject entry = BuildEntry(meta, rules, tag, displayName, exportDir, files);
                if (!string.IsNullOrWhiteSpace(category))   // thư mục do người dùng chọn, vd "Structural Framing/Steel"
                {
                    string folder = string.Join("/", category.Split('/').Select(x => x.Trim()).Where(x => x.Length > 0));
                    entry["path"] = folder;
                    entry["cat"] = folder.Split('/')[0];
                }
                if (old != null && (bool?)old["moved"] == true && old["path"] != null
                    && (keepWebFolder || string.Equals((string)entry["path"], (string)old["path"], StringComparison.OrdinalIgnoreCase)))
                {
                    entry["path"] = old["path"]; entry["cat"] = old["cat"]; entry["moved"] = true;
                }
                if (old != null) old.Replace(entry); else fams.Add(entry);
                catalog["release_base"] = "https://github.com/" + _repo + "/releases/download/";
                files.Add(new KeyValuePair<string, byte[]>("docs/catalog.json", Encoding.UTF8.GetBytes(catalog.ToString(Formatting.None))));
                if (ReadRaw("docs/.nojekyll") == null) files.Add(new KeyValuePair<string, byte[]>("docs/.nojekyll", new byte[0]));

                var tree = new JArray();
                if (!string.IsNullOrEmpty(oldRepoFile) && Exists(oldRepoFile))   // bản upload từ web: xoá file .rfa cũ trong repo
                    tree.Add(new JObject { ["path"] = oldRepoFile, ["mode"] = "100644", ["type"] = "blob", ["sha"] = JValue.CreateNull() });
                foreach (var f in files)
                {
                    string blob = (string)Send(HttpMethod.Post, Api("/git/blobs"),
                        new JObject { ["content"] = Convert.ToBase64String(f.Value), ["encoding"] = "base64" })["sha"];
                    tree.Add(new JObject { ["path"] = f.Key, ["mode"] = "100644", ["type"] = "blob", ["sha"] = blob });
                }
                string newTree = (string)Send(HttpMethod.Post, Api("/git/trees"), new JObject { ["base_tree"] = baseTree, ["tree"] = tree })["sha"];
                string commit = (string)Send(HttpMethod.Post, Api("/git/commits"), new JObject
                {
                    ["message"] = (old != null ? "Cập nhật family: " : "Thêm family: ") + displayName,
                    ["tree"] = newTree, ["parents"] = new JArray(head)
                })["sha"];
                var res = SendRaw(new HttpMethod("PATCH"), Api("/git/refs/heads/" + _branch), new JObject { ["sha"] = commit, ["force"] = false });
                if (res.IsSuccessStatusCode) return PagesUrl() + "?f=" + Uri.EscapeDataString(id);   // ?f= mở thẳng family (vào web bình thường hiện trang chủ)
                if (RefRetry(res, attempt)) continue;
                // 422 = có commit khác vừa được push -> làm lại với catalog mới nhất
            }
            throw new Exception("Repo đang được cập nhật liên tục, thử lại sau.");
        }

        JObject BuildEntry(JObject m, JObject cfg, string tag, string displayName, string dir, List<KeyValuePair<string, byte[]>> files)
        {
            string id = (string)m["id"], file = (string)m["file"], cat = (string)m["category"] ?? "";
            JObject rule = (cfg["rules"] as JArray)?.OfType<JObject>()
                .FirstOrDefault(r => Regex.IsMatch(file, (string)r["match"], RegexOptions.IgnoreCase));
            var e = new JObject
            {
                ["id"] = id, ["name"] = displayName, ["file"] = file,
                ["cat"] = (string)cfg["category_names"]?[cat] ?? (cat.Length > 0 ? cat : "Khác"),
                ["brand"] = m["brand"], ["ver"] = (string)m["revit"], ["size_kb"] = m["size_kb"],
                ["asset"] = tag + "/" + id + (file.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase) ? ".rvt" : ".rfa"), ["sha1"] = m["sha1"]
            };
            if ((string)m["kind"] == "rvt") { e["kind"] = "rvt"; e["copy_ids"] = m["copy_ids"]; }   // đối tượng hệ thống: dh2 Library chép các id này
            string shard = id.Substring(id.Length - 2);
            var types = new JArray();
            int i = 0;
            foreach (JObject t in (JArray)m["types"])
            {
                var v = (JObject)t["v"];
                var te = new JObject { ["name"] = t["name"] };
                if (rule != null)
                {
                    var nv = new JObject();
                    foreach (var kv in (JObject)rule["map"]) { var val = v[(string)kv.Value]; if (val != null) nv[kv.Key] = val; }
                    te["v"] = nv;
                }
                else
                {
                    te["v"] = v;
                    if (t["obj"] != null)
                    {
                        string p = "models/" + shard + "/" + id + "/" + (string)t["obj"];
                        files.Add(new KeyValuePair<string, byte[]>("docs/" + p, File.ReadAllBytes(Path.Combine(dir, (string)t["obj"]))));
                        te["model"] = p;
                    }
                }
                if (t["plan"] != null && File.Exists(Path.Combine(dir, (string)t["plan"])))
                {   // family chỉ có nét 2D: ảnh mặt bằng lớn cho khung xem
                    string pp = "models/" + shard + "/" + id + "/" + (string)t["plan"];
                    files.Add(new KeyValuePair<string, byte[]>("docs/" + pp, File.ReadAllBytes(Path.Combine(dir, (string)t["plan"]))));
                    te["plan"] = pp;
                }
                if (i++ == 0 && t["png"] != null)
                {
                    files.Add(new KeyValuePair<string, byte[]>("docs/thumbs/" + id + ".png", File.ReadAllBytes(Path.Combine(dir, (string)t["png"]))));
                    e["thumb"] = "thumbs/" + id + ".png";
                }
                types.Add(te);
            }
            e["types"] = types;
            if ((bool?)m["is2d"] == true) e["is2d"] = true;
            if (m["morph"] != null && m["morph"].Type != JTokenType.Null && File.Exists(Path.Combine(dir, (string)m["morph"])))
            {   // builder tự động (MorphExporter)
                string mp = "models/" + shard + "/" + id + "/morph.json";
                files.Add(new KeyValuePair<string, byte[]>("docs/" + mp, File.ReadAllBytes(Path.Combine(dir, (string)m["morph"]))));
                e["morph"] = mp;
            }
            if (rule != null)
            {
                e["builder"] = rule["builder"];
                if (((JObject)rule["map"]).Properties().Any(p => p.Name != (string)p.Value)) e["map"] = rule["map"];
            }
            return e;
        }

        static string PickTag(JArray fams)
        {
            var count = fams.OfType<JObject>().Select(f => ((string)f["asset"] ?? "").Split('/')[0])
                            .GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
            for (int i = 1; ; i++)
            {
                string tag = "lib-" + i.ToString("000");
                if (!count.TryGetValue(tag, out int n) || n < PerRelease) return tag;
            }
        }

        long EnsureRelease(string tag)
        {
            var res = SendRaw(HttpMethod.Get, Api("/releases/tags/" + tag));
            if (res.IsSuccessStatusCode) return (long)JObject.Parse(res.Content.ReadAsStringAsync().Result)["id"];
            return (long)Send(HttpMethod.Post, Api("/releases"), new JObject
            {
                ["tag_name"] = tag, ["target_commitish"] = _branch,
                ["name"] = "dh2 Family Library " + tag, ["body"] = "Family .rfa cho dh2 Family Library"
            })["id"];
        }

        void UploadAsset(long releaseId, string name, string path)
        {
            string url = "https://uploads.github.com/repos/" + _repo + "/releases/" + releaseId + "/assets?name=" + Uri.EscapeDataString(name);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var content = new ByteArrayContent(File.ReadAllBytes(path));
                content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                var res = _http.PostAsync(url, content).GetAwaiter().GetResult();
                if (res.IsSuccessStatusCode) return;
                if ((int)res.StatusCode != 422 || attempt > 0)
                    throw new Exception("Upload .rfa lỗi " + (int)res.StatusCode + ": " + res.Content.ReadAsStringAsync().Result);
                DeleteAsset(releaseId, name);   // 422 = đã có file cùng tên -> xoá rồi upload lại
            }
        }

        bool DeleteAsset(long releaseId, string name)
        {
            for (int page = 1; page < 20; page++)
            {
                var list = JArray.Parse(SendRaw(HttpMethod.Get, Api($"/releases/{releaseId}/assets?per_page=100&page={page}")).Content.ReadAsStringAsync().Result);
                if (list.Count == 0) return false;
                var a = list.OfType<JObject>().FirstOrDefault(x => (string)x["name"] == name);
                if (a != null)
                {
                    var r = SendRaw(HttpMethod.Delete, Api("/releases/assets/" + (long)a["id"]));
                    if (!r.IsSuccessStatusCode) throw new Exception("Xoá file " + name + " trên Release lỗi " + (int)r.StatusCode);
                    return true;
                }
            }
            return false;
        }

        long? ReleaseId(string tag)
        {
            var res = SendRaw(HttpMethod.Get, Api("/releases/tags/" + tag));
            return res.IsSuccessStatusCode ? (long?)(long)JObject.Parse(res.Content.ReadAsStringAsync().Result)["id"] : null;
        }

        bool Exists(string path) =>
            SendRaw(HttpMethod.Get, Api("/contents/" + path + "?ref=" + Uri.EscapeDataString(_branch))).IsSuccessStatusCode;

        /// <summary>Đọc danh sách family để chọn ghi đè. Có token: đọc qua API (mới nhất);
        /// chưa có token: đọc bản public. Lỗi mạng => danh sách rỗng (vẫn upload được như family mới).</summary>
        /// <summary>Đọc 1 file JSON trong repo (docs/...). Lỗi => null.</summary>
        public static JObject TryReadJson(LibrarySettings cfg, string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(cfg.Token)) return new GitHubLibrary(cfg.Repo, cfg.Branch, cfg.Token).ReadJson(path);
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("dh2-family-library");
                    return JObject.Parse(http.GetStringAsync($"https://raw.githubusercontent.com/{cfg.Repo}/{cfg.Branch}/{path}").GetAwaiter().GetResult());
                }
            }
            catch { return null; }
        }

        public static List<JObject> TryListFamilies(LibrarySettings cfg)
        {
            try
            {
                if (!string.IsNullOrEmpty(cfg.Token)) return new GitHubLibrary(cfg.Repo, cfg.Branch, cfg.Token).ListFamilies();
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("dh2-family-library");
                    string json = http.GetStringAsync($"https://raw.githubusercontent.com/{cfg.Repo}/{cfg.Branch}/docs/catalog.json").GetAwaiter().GetResult();
                    return ((JObject.Parse(json)["families"] as JArray) ?? new JArray()).OfType<JObject>().ToList();
                }
            }
            catch { return new List<JObject>(); }
        }

        /// <summary>Danh sách family hiện có trên web (đọc docs/catalog.json).</summary>
        public List<JObject> ListFamilies() =>
            ((ReadJson("docs/catalog.json")?["families"] as JArray) ?? new JArray()).OfType<JObject>().ToList();

        /// <summary>Xoá family: file .rfa trên Release + mục trong catalog + ảnh + OBJ, trong 1 commit.</summary>
        /// <returns>Số family đã xoá khỏi web.</returns>
        public int Remove(ICollection<string> ids)
        {
            bool assetsDone = false;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                string head = (string)Send(HttpMethod.Get, Api("/git/ref/heads/" + _branch))["object"]["sha"];
                string baseTree = (string)Send(HttpMethod.Get, Api("/git/commits/" + head))["tree"]["sha"];
                JObject catalog = ReadJson("docs/catalog.json");
                var fams = catalog?["families"] as JArray;
                if (fams == null) return 0;
                var victims = fams.OfType<JObject>().Where(f => ids.Contains((string)f["id"])).ToList();
                if (victims.Count == 0) return 0;

                if (!assetsDone)
                {
                    foreach (var g in victims.Where(v => v["asset"] != null && !((string)v["asset"]).StartsWith("http")).GroupBy(v => ((string)v["asset"]).Split('/')[0]))
                    {
                        long? rid = ReleaseId(g.Key);
                        if (rid == null) continue;
                        foreach (var v in g) DeleteAsset(rid.Value, ((string)v["asset"]).Split('/')[1]);
                    }
                    assetsDone = true;
                }

                var tree = new JArray();
                var paths = new HashSet<string>();
                foreach (var v in victims)
                {
                    if (v["thumb"] != null) paths.Add("docs/" + (string)v["thumb"]);
                    if (v["morph"] != null) paths.Add("docs/" + (string)v["morph"]);
                    if (v["repo_file"] != null) paths.Add((string)v["repo_file"]);   // .rfa upload từ web
                    foreach (JObject t in (v["types"] as JArray ?? new JArray()).OfType<JObject>())
                    {
                        if (t["model"] != null) paths.Add("docs/" + (string)t["model"]);
                        if (t["plan"] != null) paths.Add("docs/" + (string)t["plan"]);
                    }
                    v.Remove();
                }
                foreach (string p in paths.Where(Exists))   // sha = null => xoá file khỏi repo
                    tree.Add(new JObject { ["path"] = p, ["mode"] = "100644", ["type"] = "blob", ["sha"] = JValue.CreateNull() });
                string blob = (string)Send(HttpMethod.Post, Api("/git/blobs"), new JObject
                {
                    ["content"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(catalog.ToString(Formatting.None))), ["encoding"] = "base64"
                })["sha"];
                tree.Add(new JObject { ["path"] = "docs/catalog.json", ["mode"] = "100644", ["type"] = "blob", ["sha"] = blob });
                string newTree = (string)Send(HttpMethod.Post, Api("/git/trees"), new JObject { ["base_tree"] = baseTree, ["tree"] = tree })["sha"];
                string names = string.Join(", ", victims.Select(v => (string)v["name"]).Take(5)) + (victims.Count > 5 ? $" … (+{victims.Count - 5})" : "");
                string commit = (string)Send(HttpMethod.Post, Api("/git/commits"), new JObject
                {
                    ["message"] = "Xoá family: " + names, ["tree"] = newTree, ["parents"] = new JArray(head)
                })["sha"];
                var res = SendRaw(new HttpMethod("PATCH"), Api("/git/refs/heads/" + _branch), new JObject { ["sha"] = commit, ["force"] = false });
                if (res.IsSuccessStatusCode) return victims.Count;
                if (RefRetry(res, attempt)) continue;
            }
            throw new Exception("Repo đang được cập nhật liên tục, thử lại sau.");
        }

        public JObject ReadJson(string path) { string s = ReadRaw(path); return s == null ? null : JObject.Parse(s); }

        string ReadRaw(string path)   // media type raw: đọc được file tới 100 MB
        {
            var req = new HttpRequestMessage(HttpMethod.Get, Api("/contents/" + path + "?ref=" + Uri.EscapeDataString(_branch)));
            req.Headers.Accept.Clear();
            req.Headers.Accept.ParseAdd("application/vnd.github.raw+json");
            var res = _http.SendAsync(req).GetAwaiter().GetResult();
            if (res.StatusCode == HttpStatusCode.NotFound) return null;
            if (!res.IsSuccessStatusCode) throw new Exception("Đọc " + path + " lỗi " + (int)res.StatusCode);
            return Encoding.UTF8.GetString(res.Content.ReadAsByteArrayAsync().Result);
        }

        JObject Send(HttpMethod m, string url, JObject body = null)
        {
            var res = SendRaw(m, url, body);
            string txt = res.Content.ReadAsStringAsync().Result;
            if (!res.IsSuccessStatusCode)
            {
                string step = m + " " + url.Replace("https://api.github.com/repos/" + _repo, "");
                if (res.StatusCode == HttpStatusCode.NotFound && url.Contains("/git/ref/heads/"))
                    throw new Exception("Repo " + _repo + " không có nhánh \"" + _branch + "\". Ô \"Nhánh Git (branch)\" phải là main (thư mục family nhập vào ô \"Thư mục trên web\").");
                if (res.StatusCode == HttpStatusCode.Unauthorized)
                    throw new Exception("401 – GitHub không nhận token (sai, hết hạn hoặc đã bị xoá). Dán lại token mới vào ô GitHub token.\nBước: " + step);
                if (res.StatusCode == HttpStatusCode.Forbidden || res.StatusCode == HttpStatusCode.NotFound && m != HttpMethod.Get)
                    throw new Exception((int)res.StatusCode + " – Token hợp lệ nhưng không được GHI vào " + _repo +
                        ". Sửa token: Repository access = Only select → " + _repo + "; Contents = Read and write.\nBước: " + step);
                throw new Exception(m + " " + url + " -> " + (int)res.StatusCode + ": " + txt);
            }
            return txt.Length > 0 ? JObject.Parse(txt) : new JObject();
        }

        HttpResponseMessage SendRaw(HttpMethod m, string url, JObject body = null)
        {
            var req = new HttpRequestMessage(m, url);
            if (body != null) req.Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
            return _http.SendAsync(req).GetAwaiter().GetResult();
        }

        string PagesUrl() => PagesUrlFor(_repo);

        /// <summary>Địa chỉ GitHub Pages của repo, ví dụ https://dh2xd-git.github.io/dh2-family-library/</summary>
        public static string PagesUrlFor(string repo)
        {
            string[] p = (repo ?? "").Trim().Trim('/').Split('/');
            if (p.Length < 2) return "https://github.com/";
            string owner = p[0].ToLowerInvariant();
            return p[1].ToLowerInvariant() == owner + ".github.io" ? $"https://{owner}.github.io/" : $"https://{owner}.github.io/{p[1]}/";
        }
    }


    // ------------------------------------------------------------------
    //  Lệnh "Xoá khỏi web" (tab dh2 Git): chọn family trong danh sách rồi xoá khỏi web
    // ------------------------------------------------------------------
    [Transaction(TransactionMode.Manual)]
    public class RemoveFamilyCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            var cfg = LibrarySettings.Load();
            if (string.IsNullOrEmpty(cfg.Token))
            { TaskDialog.Show("dh2", "Chưa có GitHub token. Bấm tab dh2 Git → Upload family một lần để nhập và lưu token."); return Result.Cancelled; }
            try
            {
                var gh = new GitHubLibrary(cfg.Repo, cfg.Branch, cfg.Token);
                List<JObject> fams = gh.ListFamilies();
                if (fams.Count == 0) { TaskDialog.Show("dh2", "Thư viện " + cfg.Repo + " chưa có family nào."); return Result.Cancelled; }

                var win = new RemoveDialog(fams, cfg.Repo);
                new WindowInteropHelper(win).Owner = data.Application.MainWindowHandle;
                if (win.ShowDialog() != true || win.Selected.Count == 0) return Result.Cancelled;

                var td = new TaskDialog("Xoá family khỏi dh2 Family Library")
                {
                    MainIcon = TaskDialogIcon.TaskDialogIconWarning,
                    MainInstruction = $"Xoá {win.Selected.Count} family khỏi web?",
                    MainContent = "File .rfa trên GitHub Releases sẽ bị xoá vĩnh viễn (hãy chắc chắn bạn còn bản trên máy).\n" +
                                  "Mục trong danh mục, ảnh và hình 3D bị gỡ khỏi web; có thể khôi phục qua lịch sử commit trên GitHub.",
                    CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
                    DefaultButton = TaskDialogResult.No
                };
                if (td.Show() != TaskDialogResult.Yes) return Result.Cancelled;

                int n = gh.Remove(win.Selected);
                TaskDialog.Show("dh2 Family Library", $"Đã xoá {n} family. Web cập nhật sau khoảng 1–2 phút.");
                return Result.Succeeded;
            }
            catch (Exception ex) { message = "Xoá lỗi: " + ex.Message; return Result.Failed; }
        }
    }

    public class RemoveDialog : Window
    {
        readonly List<JObject> _all;
        readonly HashSet<string> _picked = new HashSet<string>();
        readonly TextBox _filter = new TextBox { MinHeight = 28, Padding = new Thickness(4, 2, 4, 2) };
        readonly StackPanel _list = new StackPanel();
        readonly TextBlock _count = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = System.Windows.Media.Brushes.DimGray };
        readonly CheckBox _selAll = new CheckBox { Margin = new Thickness(0, 10, 0, 0), FontWeight = FontWeights.SemiBold, IsThreeState = false };
        List<JObject> _hits = new List<JObject>();
        bool _syncing;
        public HashSet<string> Selected => _picked;

        public RemoveDialog(List<JObject> fams, string repo)
        {
            _all = fams.OrderBy(f => (string)f["name"]).ToList();
            Title = "Remove from dh2 Family Library — " + repo;
            Width = 620; Height = 640; WindowStartupLocation = WindowStartupLocation.CenterOwner; FontSize = 13;

            var root = new DockPanel { Margin = new Thickness(14) };
            var top = new StackPanel();
            top.Children.Add(new TextBlock { Text = "Tìm (tên, file, hãng):", Margin = new Thickness(0, 0, 0, 4) });
            top.Children.Add(_filter);
            top.Children.Add(_selAll);
            // Chọn tất cả: áp cho mọi family đang khớp ô tìm (gõ "hl_" rồi tích là chọn hết các family HL_)
            _selAll.Click += (s, e) =>
            {
                bool allOn = _hits.Count > 0 && _hits.All(f => _picked.Contains((string)f["id"]));
                foreach (var f in _hits) { if (allOn) _picked.Remove((string)f["id"]); else _picked.Add((string)f["id"]); }
                Render();
            };
            DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);

            var bottom = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var del = new Button { Content = "Xoá đã chọn", MinWidth = 120, MinHeight = 32, Margin = new Thickness(8, 0, 0, 0),
                                   Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xc6, 0x28, 0x28)),
                                   Foreground = System.Windows.Media.Brushes.White, FontWeight = FontWeights.SemiBold };
            var cancel = new Button { Content = "Huỷ", MinWidth = 80, MinHeight = 32, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
            del.Click += (s, e) => { if (_picked.Count > 0) DialogResult = true; };
            DockPanel.SetDock(cancel, Dock.Right); DockPanel.SetDock(del, Dock.Right);
            bottom.Children.Add(cancel); bottom.Children.Add(del); bottom.Children.Add(_count);
            DockPanel.SetDock(bottom, Dock.Bottom); root.Children.Add(bottom);

            root.Children.Add(new ScrollViewer { Content = _list, Margin = new Thickness(0, 10, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root;
            _filter.TextChanged += (s, e) => Render();
            Render();
        }

        void Render()
        {
            string[] q = _filter.Text.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var hits = _all.Where(f =>
            {
                string hay = ((string)f["name"] + " " + (string)f["file"] + " " + (string)f["brand"] + " " + (string)f["cat"]).ToLowerInvariant();
                return q.All(hay.Contains);
            }).ToList();
            _hits = hits;
            _list.Children.Clear();
            foreach (var f in hits.Take(500))
            {
                string id = (string)f["id"];
                var cb = new CheckBox
                {
                    IsChecked = _picked.Contains(id), Margin = new Thickness(0, 3, 0, 3),
                    Content = new TextBlock { Text = (string)f["name"] + "   ·  " + (string)f["file"] + "  ·  " + (string)f["brand"], TextTrimming = TextTrimming.CharacterEllipsis }
                };
                cb.Checked += (s, e) => { if (_syncing) return; _picked.Add(id); Count(); };
                cb.Unchecked += (s, e) => { if (_syncing) return; _picked.Remove(id); Count(); };
                _list.Children.Add(cb);
            }
            if (hits.Count > 500) _list.Children.Add(new TextBlock { Text = $"… còn {hits.Count - 500} family, gõ thêm từ khoá để thu hẹp.", Foreground = System.Windows.Media.Brushes.DimGray });
            Count();
        }

        void Count()
        {
            _count.Text = $"Đã chọn {_picked.Count} / {_all.Count} family";
            int on = _hits.Count(f => _picked.Contains((string)f["id"]));
            _syncing = true;
            _selAll.Content = string.IsNullOrWhiteSpace(_filter.Text) ? $"Chọn tất cả ({_hits.Count} family)" : $"Chọn tất cả kết quả tìm ({_hits.Count} family)";
            _selAll.IsEnabled = _hits.Count > 0;
            _selAll.IsChecked = _hits.Count > 0 && on == _hits.Count;
            _syncing = false;
        }
    }

    // ------------------------------------------------------------------
    //  Cài đặt lưu ở %AppData%\dh2\settings.json (token mã hoá DPAPI)
    // ------------------------------------------------------------------
    public class LibrarySettings
    {
        public string Repo = "dh2xd-git/dh2-family-library";
        public string Branch = "main";
        public string LastBrand = "dh2";

        /// <summary>Tên nhánh Git hợp lệ: chữ không dấu, số, . _ - /, không có dấu cách.</summary>
        public static bool ValidBranch(string b) => !string.IsNullOrWhiteSpace(b) && Regex.IsMatch(b.Trim(), @"^[A-Za-z0-9._/-]+$");
        public string TokenProtected = "";

        static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "dh2", "settings.json");

        public static LibrarySettings Load()
        {
            LibrarySettings s;
            try { s = File.Exists(FilePath) ? JsonConvert.DeserializeObject<LibrarySettings>(File.ReadAllText(FilePath)) : null; }
            catch { s = null; }
            s = s ?? new LibrarySettings();
            if (!ValidBranch(s.Branch)) s.Branch = "main";            // sửa giá trị sai đã lưu (vd. gõ nhầm tên nhóm vào ô Branch)
            if (string.IsNullOrWhiteSpace(s.Repo) || s.Repo.StartsWith("ten-ban/", StringComparison.OrdinalIgnoreCase))
                s.Repo = new LibrarySettings().Repo;   // bỏ giá trị mẫu còn lưu từ bản cũ
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented));
        }

        [JsonIgnore]
        public string Token
        {
            get
            {
                if (string.IsNullOrEmpty(TokenProtected)) return "";
                try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(TokenProtected), null, DataProtectionScope.CurrentUser)); }
                catch { return ""; }
            }
            set { TokenProtected = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value ?? ""), null, DataProtectionScope.CurrentUser)); }
        }
    }

    // ------------------------------------------------------------------
    //  Hộp thoại upload (WPF dựng bằng code, không cần XAML)
    // ------------------------------------------------------------------
    public class UploadDialog : Window
    {
        readonly LibrarySettings _cfg;
        readonly TextBox _repo = Box(), _branch = Box(), _brand = Box(), _name = Box();
        readonly ComboBox _cat = new ComboBox { MinHeight = 28, IsEditable = true, IsTextSearchEnabled = true };
        readonly PasswordBox _token = new PasswordBox { MinHeight = 28, Padding = new Thickness(4, 2, 4, 2) };
        readonly ComboBox _target = new ComboBox { MinHeight = 28, IsEditable = true, IsTextSearchEnabled = true, StaysOpenOnEdit = true };
        readonly TextBlock _hint = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = System.Windows.Media.Brushes.DimGray, FontSize = 12 };
        readonly string _defaultName;
        public string Brand => _brand.Text.Trim();
        /// <summary>Thư mục trên web, vd "Structural Framing/Steel". Trống = theo category của Revit.</summary>
        public string Category => (_cat.Text ?? "").Trim();
        public string DisplayName => _name.Text.Trim();
        /// <summary>id family trên web sẽ bị ghi đè; null = family mới.</summary>
        public string OverwriteId => (_target.SelectedItem as FamItem)?.Id;

        class FamItem
        {
            public readonly JObject F;
            public FamItem(JObject f) { F = f; }
            public string Id => (string)F?["id"];
            public override string ToString() => F == null ? "(Family mới – không ghi đè)" : $"{(string)F["name"]}  ·  {(string)F["brand"]}  ·  {(string)F["file"]}";
        }

        static TextBox Box() => new TextBox { MinHeight = 28, Padding = new Thickness(4, 2, 4, 2) };

        readonly string _defaultFolder;

        public UploadDialog(LibrarySettings cfg, string familyName, List<JObject> existing = null, string rfaFileName = null,
                            JObject folders = null, string revitCategory = null)
        {
            _cfg = cfg; _defaultName = familyName;
            _defaultFolder = revitCategory == null ? "" : ((string)folders?["map"]?[revitCategory] ?? revitCategory);
            Title = "Upload to dh2 Family Library";
            Width = 480; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; FontSize = 13;
            _repo.Text = cfg.Repo; _branch.Text = cfg.Branch; _brand.Text = cfg.LastBrand; _name.Text = familyName;

            var g = new Grid { Margin = new Thickness(16) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            void Row(string label, UIElement input, string hint = null)
            {
                int r = g.RowDefinitions.Count;
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 8, 6) };
                if (hint != null) l.ToolTip = hint;
                Grid.SetRow(l, r); Grid.SetRow(input, r); Grid.SetColumn(input, 1);
                ((FrameworkElement)input).Margin = new Thickness(0, 4, 0, 4);
                g.Children.Add(l); g.Children.Add(input);
            }
            // ---- chọn family cần ghi đè (tự nhận theo tên file) ----
            _target.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
            var items = new List<FamItem> { new FamItem(null) };
            items.AddRange((existing ?? new List<JObject>()).OrderBy(f => (string)f["name"]).Select(f => new FamItem(f)));
            _target.ItemsSource = items;
            FamItem auto = items.Skip(1)
                .Where(i => string.Equals((string)i.F["file"], rfaFileName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(i => (string)i.F["brand"] == cfg.LastBrand).FirstOrDefault();
            _target.SelectionChanged += (s, e) => OnTarget();
            _target.SelectedItem = auto ?? items[0];
            _cat.ItemsSource = ((folders?["tree"] as JArray)?.Select(t => (string)t) ?? Enumerable.Empty<string>())
                                .Concat((existing ?? new List<JObject>()).Select(f => (string)f["path"] ?? (string)f["cat"]))
                                .Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().OrderBy(c => c, StringComparer.CurrentCultureIgnoreCase).ToList();
            Row("Ghi đè lên", _target, "Gõ vài chữ đầu của tên family để tìm nhanh");
            int hr = g.RowDefinitions.Count; g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_hint, hr); Grid.SetColumn(_hint, 1); _hint.Margin = new Thickness(0, 0, 0, 6); g.Children.Add(_hint);
            OnTarget();

            Row("Tên hiển thị trên web", _name);
            Row("Thư mục trên web", _cat, "Chọn thư mục giống thư viện Revit (Doors, Structural Framing/Steel…) hoặc gõ thư mục mới.\nDùng dấu / cho thư mục con, ví dụ: Railings/Hàng rào.");
            Row("Hãng / nguồn", _brand, "Dùng cho bộ lọc trên web. Cùng hãng + cùng tên file = cập nhật family cũ.");
            Row("Repo (owner/repo)", _repo);
            Row("Nhánh Git (branch)", _branch, "Tên nhánh Git của repo – để nguyên \"main\". Không phải nhóm family.");
            Row("GitHub token", _token, string.IsNullOrEmpty(cfg.TokenProtected) ? "Fine-grained token, quyền Contents: Read and write" : "Để trống = dùng token đã lưu");

            var ok = new Button { Content = "Upload", MinWidth = 110, MinHeight = 32, IsDefault = true, Margin = new Thickness(0, 12, 8, 0) };
            var cancel = new Button { Content = "Huỷ", MinWidth = 80, MinHeight = 32, IsCancel = true, Margin = new Thickness(0, 12, 0, 0) };
            ok.Click += (s, e) => Accept();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(ok); buttons.Children.Add(cancel);
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(buttons, g.RowDefinitions.Count - 1); Grid.SetColumnSpan(buttons, 2);
            g.Children.Add(buttons);
            Content = g;
        }

        void OnTarget()
        {
            if (_target.SelectedItem is FamItem it && it.F != null)
            {
                _name.Text = (string)it.F["name"];
                _brand.Text = (string)it.F["brand"];
                _brand.IsEnabled = false;
                _cat.Text = (string)it.F["path"] ?? (string)it.F["cat"] ?? "";
                _hint.Text = "Thay file .rfa, ảnh, hình 3D và thông số của family này. Tên, hãng và link chia sẻ giữ nguyên (sửa tên hiển thị nếu muốn).";
            }
            else
            {
                _name.Text = _defaultName;
                _brand.Text = _cfg.LastBrand;
                _brand.IsEnabled = true;
                _cat.Text = _defaultFolder;
                _hint.Text = _target.Items.Count > 1 ? "Tạo family mới trên web." : "Chưa đọc được danh sách family trên web – sẽ upload như family mới.";
            }
        }

        void Accept()
        {
            if (_target.SelectedItem == null && !string.IsNullOrWhiteSpace(_target.Text))
            { MessageBox.Show("Chọn family cần ghi đè trong danh sách (hoặc chọn \"(Family mới)\")."); return; }
            if (!Regex.IsMatch(_repo.Text.Trim(), @"^[\w.-]+/[\w.-]+$")) { MessageBox.Show("Repo phải có dạng owner/repo."); return; }
            if (Brand.Length == 0 || DisplayName.Length == 0) { MessageBox.Show("Nhập tên hiển thị và hãng."); return; }
            if (_token.Password.Length == 0 && string.IsNullOrEmpty(_cfg.TokenProtected)) { MessageBox.Show("Nhập GitHub token."); return; }
            if (!LibrarySettings.ValidBranch(_branch.Text))
            {
                MessageBox.Show("Ô \"Nhánh Git (branch)\" là tên nhánh của repo, thường là main – không phải tên nhóm family.\n" +
                                "Muốn xếp family vào thư mục (vd. \"" + _branch.Text.Trim() + "\") thì nhập vào ô \"Thư mục trên web\".");
                if (string.IsNullOrWhiteSpace(_cat.Text)) _cat.Text = _branch.Text.Trim();
                _branch.Text = "main";
                return;
            }
            _cfg.Repo = _repo.Text.Trim(); _cfg.Branch = _branch.Text.Trim();
            if (OverwriteId == null) _cfg.LastBrand = Brand;
            if (_token.Password.Length > 0) _cfg.Token = _token.Password;
            DialogResult = true;
        }
    }
}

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
            string rfa;
            if (doc.IsFamilyDocument)
            {
                if (string.IsNullOrEmpty(doc.PathName) || doc.IsModified)
                { TaskDialog.Show("dh2", "Hãy Save family trước khi upload."); return Result.Cancelled; }
                rfa = Path.Combine(tmp, Path.GetFileName(doc.PathName));
                File.Copy(doc.PathName, rfa);
            }
            else
            {
                Family fam = PickFamily(uidoc);
                if (fam == null) return Result.Cancelled;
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
            var dlg = new UploadDialog(cfg, Path.GetFileNameWithoutExtension(rfa));
            new WindowInteropHelper(dlg).Owner = uiapp.MainWindowHandle;
            if (dlg.ShowDialog() != true) return Result.Cancelled;
            cfg.Save();

            // ---- 3. xuất meta / ảnh / OBJ ----
            string rel = dlg.Brand + "/" + Path.GetFileName(rfa);
            string id = ExportLibraryCommand.MakeIdFromRel(rel);
            string exp = Path.Combine(tmp, "export", id);
            Document proj = uiapp.Application.NewProjectDocument(UnitSystem.Metric);
            try { ExportLibraryCommand.ExportOne(uiapp.Application, proj, ExportLibraryCommand.EnsureLevel(proj), rfa, id, exp, rel); }
            finally { proj.Close(false); }

            // ---- 4. đưa lên GitHub ----
            try
            {
                var gh = new GitHubLibrary(cfg.Repo, cfg.Branch, cfg.Token);
                string url = gh.Publish(exp, rfa, dlg.DisplayName);
                var td = new TaskDialog("dh2 Family Library")
                {
                    MainInstruction = "Đã upload: " + dlg.DisplayName,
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
        public string Publish(string exportDir, string rfaPath, string displayName)
        {
            JObject meta = JObject.Parse(File.ReadAllText(Path.Combine(exportDir, "meta.json"), Encoding.UTF8));
            string id = (string)meta["id"];
            bool uploaded = false;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                string head = (string)Send(HttpMethod.Get, Api("/git/ref/heads/" + _branch))["object"]["sha"];
                string baseTree = (string)Send(HttpMethod.Get, Api("/git/commits/" + head))["tree"]["sha"];
                JObject catalog = ReadJson("docs/catalog.json") ?? new JObject { ["name"] = "dh2 Family Library", ["families"] = new JArray() };
                JObject rules = ReadJson("tools/python/builders.json") ?? new JObject();
                var fams = (JArray)catalog["families"];
                JObject old = fams.OfType<JObject>().FirstOrDefault(f => (string)f["id"] == id);
                string tag = old != null ? ((string)old["asset"]).Split('/')[0] : PickTag(fams);

                if (!uploaded) { UploadAsset(EnsureRelease(tag), id + ".rfa", rfaPath); uploaded = true; }

                var files = new List<KeyValuePair<string, byte[]>>();
                JObject entry = BuildEntry(meta, rules, tag, displayName, exportDir, files);
                if (old != null) old.Replace(entry); else fams.Add(entry);
                catalog["release_base"] = "https://github.com/" + _repo + "/releases/download/";
                files.Add(new KeyValuePair<string, byte[]>("docs/catalog.json", Encoding.UTF8.GetBytes(catalog.ToString(Formatting.None))));
                if (ReadRaw("docs/.nojekyll") == null) files.Add(new KeyValuePair<string, byte[]>("docs/.nojekyll", new byte[0]));

                var tree = new JArray();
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
                if (res.IsSuccessStatusCode) return PagesUrl() + "#" + id;
                if ((int)res.StatusCode != 422) throw new Exception("Cập nhật branch lỗi " + (int)res.StatusCode + ": " + res.Content.ReadAsStringAsync().Result);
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
                ["asset"] = tag + "/" + id + ".rfa", ["sha1"] = m["sha1"]
            };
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
                if (i++ == 0 && t["png"] != null)
                {
                    files.Add(new KeyValuePair<string, byte[]>("docs/thumbs/" + id + ".png", File.ReadAllBytes(Path.Combine(dir, (string)t["png"]))));
                    e["thumb"] = "thumbs/" + id + ".png";
                }
                types.Add(te);
            }
            e["types"] = types;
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

        void DeleteAsset(long releaseId, string name)
        {
            for (int page = 1; page < 20; page++)
            {
                var list = JArray.Parse(SendRaw(HttpMethod.Get, Api($"/releases/{releaseId}/assets?per_page=100&page={page}")).Content.ReadAsStringAsync().Result);
                if (list.Count == 0) return;
                var a = list.OfType<JObject>().FirstOrDefault(x => (string)x["name"] == name);
                if (a != null) { SendRaw(HttpMethod.Delete, Api("/releases/assets/" + (long)a["id"])); return; }
            }
        }

        JObject ReadJson(string path) { string s = ReadRaw(path); return s == null ? null : JObject.Parse(s); }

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

        string PagesUrl()
        {
            string[] p = _repo.Split('/');
            string owner = p[0].ToLowerInvariant();
            return p[1].ToLowerInvariant() == owner + ".github.io" ? $"https://{owner}.github.io/" : $"https://{owner}.github.io/{p[1]}/";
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
        public string TokenProtected = "";

        static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "dh2", "settings.json");

        public static LibrarySettings Load()
        {
            LibrarySettings s;
            try { s = File.Exists(FilePath) ? JsonConvert.DeserializeObject<LibrarySettings>(File.ReadAllText(FilePath)) : null; }
            catch { s = null; }
            s = s ?? new LibrarySettings();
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
        readonly PasswordBox _token = new PasswordBox { MinHeight = 28, Padding = new Thickness(4, 2, 4, 2) };
        public string Brand => _brand.Text.Trim();
        public string DisplayName => _name.Text.Trim();

        static TextBox Box() => new TextBox { MinHeight = 28, Padding = new Thickness(4, 2, 4, 2) };

        public UploadDialog(LibrarySettings cfg, string familyName)
        {
            _cfg = cfg;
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
            Row("Tên hiển thị trên web", _name);
            Row("Hãng / nguồn", _brand, "Dùng cho bộ lọc trên web. Cùng hãng + cùng tên file = cập nhật family cũ.");
            Row("Repo (owner/repo)", _repo);
            Row("Branch", _branch);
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

        void Accept()
        {
            if (!Regex.IsMatch(_repo.Text.Trim(), @"^[\w.-]+/[\w.-]+$")) { MessageBox.Show("Repo phải có dạng owner/repo."); return; }
            if (Brand.Length == 0 || DisplayName.Length == 0) { MessageBox.Show("Nhập tên hiển thị và hãng."); return; }
            if (_token.Password.Length == 0 && string.IsNullOrEmpty(_cfg.TokenProtected)) { MessageBox.Show("Nhập GitHub token."); return; }
            _cfg.Repo = _repo.Text.Trim(); _cfg.Branch = _branch.Text.Trim(); _cfg.LastBrand = Brand;
            if (_token.Password.Length > 0) _cfg.Token = _token.Password;
            DialogResult = true;
        }
    }
}

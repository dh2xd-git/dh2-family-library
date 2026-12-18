// =====================================================================
//  dh2 Library (add-in người dùng) — Library.cs
//  Kết nối thư viện trên web (GitHub Pages) — KHÔNG cần tài khoản hay token:
//    <LibraryUrl>catalog.json   danh sách family
//    <LibraryUrl>folders.json   cây thư mục (map category -> thư mục)
//    <LibraryUrl>thumbs/...     ảnh nhỏ
//    release_base + asset       file .rfa trên GitHub Releases
//  Mọi thứ được lưu tạm ở %LocalAppData%\dh2\Library để dùng lại và dùng khi mất mạng.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Dh2.LibraryClient
{
    /// <summary>Cài đặt người dùng: %AppData%\dh2\library-client.json</summary>
    public class ClientSettings
    {
        public const string DefaultUrl = "https://dh2xd-git.github.io/dh2-family-library/";
        public string LibraryUrl = DefaultUrl;

        static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "dh2", "library-client.json");

        public static ClientSettings Load()
        {
            var s = new ClientSettings();
            try
            {
                if (File.Exists(FilePath) && MiniJson.Parse(File.ReadAllText(FilePath, Encoding.UTF8)) is IDictionary<string, object> d)
                    s.LibraryUrl = Normalize(d.S("libraryUrl"));
            }
            catch { /* file hỏng -> mặc định */ }
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, MiniJson.Write(new Dictionary<string, object> { ["libraryUrl"] = LibraryUrl }), new UTF8Encoding(false));
        }

        public static string Normalize(string url)
        {
            url = (url ?? "").Trim();
            if (url.Length == 0) return DefaultUrl;
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) url = "https://" + url;
            int q = url.IndexOfAny(new[] { '?', '#' });
            if (q >= 0) url = url.Substring(0, q);
            if (url.EndsWith("index.html", StringComparison.OrdinalIgnoreCase)) url = url.Substring(0, url.Length - 10);
            if (!url.EndsWith("/")) url += "/";
            return url;
        }
    }

    /// <summary>Một family trong catalog.json.</summary>
    public class LibFamily
    {
        public string Id, Name, File, Cat, Brand, Ver, Asset, Sha1, Thumb, Path;
        public double SizeKb;
        public List<string> Types = new List<string>();
        public string Kind;                                  // "rvt" = đối tượng hệ thống (lan can, ống…), còn lại là family
        public List<long> CopyIds = new List<long>();        // id các đối tượng cần chép trong file .rvt
        public bool IsRvt => Kind == "rvt";
        public string SearchText;      // bỏ dấu, chữ thường
        public string Folder;          // thư mục đầy đủ "Doors/Cửa nhôm"
        public string TopFolder => Folder.Split('/')[0];
    }

    public class LibCatalog
    {
        public string Name = "dh2 Family Library", ReleaseBase = "", BaseUrl = "";
        public List<LibFamily> Families = new List<LibFamily>();
        public List<string> FolderTree = new List<string>();
        public Dictionary<string, string> FolderMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public bool FromCache;          // true = đang dùng bản lưu vì không vào được web
        public DateTime SavedAt;

        // family upload từ web: asset là link đầy đủ (raw.githubusercontent.com); còn lại là file trên Release
        public string DownloadUrl(LibFamily f) => string.IsNullOrEmpty(f.Asset) ? null
            : f.Asset.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? f.Asset : ReleaseBase + f.Asset;
        public string ThumbUrl(LibFamily f) => string.IsNullOrEmpty(f.Thumb) ? null : (f.Thumb.StartsWith("http") ? f.Thumb : BaseUrl + f.Thumb);
        public string WebUrl(LibFamily f) => BaseUrl + "?f=" + Uri.EscapeDataString(f.Id);
    }

    public static class Library
    {
        public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "dh2", "Library");
        public static string FamilyCache => Path.Combine(Root, "families");
        static string ThumbCache => Path.Combine(Root, "thumbs");

        static readonly HttpClient Http;

        static Library()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }   // Revit 2020/.NET 4.7 mặc định TLS cũ
            Http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("dh2-library-client/" + typeof(Library).Assembly.GetName().Version);
        }

        // ------------------------------------------------------------------ catalog
        public static async Task<LibCatalog> LoadCatalogAsync(string baseUrl)
        {
            baseUrl = ClientSettings.Normalize(baseUrl);
            string cacheDir = Path.Combine(Root, "catalog", Hash(baseUrl).Substring(0, 10));
            Directory.CreateDirectory(cacheDir);
            string catFile = Path.Combine(cacheDir, "catalog.json"), foldFile = Path.Combine(cacheDir, "folders.json");
            string catJson, foldJson = null;
            bool fromCache = false;
            try
            {
                string bust = "?t=" + DateTime.UtcNow.Ticks;                 // GitHub Pages giữ cache ~10 phút
                catJson = await Http.GetStringAsync(baseUrl + "catalog.json" + bust).ConfigureAwait(false);
                MiniJson.Parse(catJson);                                       // kiểm tra trước khi lưu
                File.WriteAllText(catFile, catJson, new UTF8Encoding(false));
                try
                {
                    foldJson = await Http.GetStringAsync(baseUrl + "folders.json" + bust).ConfigureAwait(false);
                    File.WriteAllText(foldFile, foldJson, new UTF8Encoding(false));
                }
                catch { if (File.Exists(foldFile)) foldJson = File.ReadAllText(foldFile, Encoding.UTF8); }
            }
            catch (Exception ex)
            {
                if (!File.Exists(catFile))
                    throw new Exception("Không tải được thư viện từ " + baseUrl + "\n" + Root2(ex).Message + "\n\nKiểm tra mạng, hoặc địa chỉ thư viện trong Cài đặt.");
                catJson = File.ReadAllText(catFile, Encoding.UTF8);
                if (File.Exists(foldFile)) foldJson = File.ReadAllText(foldFile, Encoding.UTF8);
                fromCache = true;
            }
            var cat = Build(catJson, foldJson, baseUrl);
            cat.FromCache = fromCache;
            cat.SavedAt = File.GetLastWriteTime(catFile);
            return cat;
        }

        static Exception Root2(Exception e) { while (e.InnerException != null) e = e.InnerException; return e; }

        static LibCatalog Build(string catJson, string foldJson, string baseUrl)
        {
            var c = new LibCatalog { BaseUrl = baseUrl };
            var root = (IDictionary<string, object>)MiniJson.Parse(catJson);
            c.Name = root.S("name") ?? c.Name;
            c.ReleaseBase = root.S("release_base") ?? "";
            if (c.ReleaseBase.Length > 0 && !c.ReleaseBase.EndsWith("/")) c.ReleaseBase += "/";

            if (!string.IsNullOrEmpty(foldJson))
                try
                {
                    var fj = (IDictionary<string, object>)MiniJson.Parse(foldJson);
                    c.FolderTree = fj.A("tree").Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                    var map = fj.O("map");
                    if (map != null) foreach (var kv in map) if (kv.Value is string v) c.FolderMap[kv.Key] = v;
                }
                catch { }

            foreach (var o in root.A("families").OfType<IDictionary<string, object>>())
            {
                var f = new LibFamily
                {
                    Id = o.S("id"), Name = o.S("name"), File = o.S("file"), Cat = o.S("cat"), Brand = o.S("brand"),
                    Ver = o.S("ver"), Asset = o.S("asset"), Sha1 = o.S("sha1"), Thumb = o.S("thumb"), Path = o.S("path"),
                    SizeKb = o.N("size_kb"), Kind = o.S("kind")
                };
                foreach (var x in o.A("copy_ids")) if (x is double dv) f.CopyIds.Add((long)dv);
                if (string.IsNullOrEmpty(f.Id) || string.IsNullOrEmpty(f.File)) continue;
                if (string.IsNullOrEmpty(f.Name)) f.Name = System.IO.Path.GetFileNameWithoutExtension(f.File);
                foreach (var t in o.A("types").OfType<IDictionary<string, object>>())
                {
                    string n = t.S("name");
                    if (!string.IsNullOrWhiteSpace(n)) f.Types.Add(n);
                }
                string folder = !string.IsNullOrWhiteSpace(f.Path) ? f.Path
                              : (f.Cat != null && c.FolderMap.TryGetValue(f.Cat, out var m)) ? m
                              : !string.IsNullOrWhiteSpace(f.Cat) ? f.Cat : "Khác";
                f.Folder = string.Join("/", folder.Split('/').Select(x => x.Trim()).Where(x => x.Length > 0));
                if (f.Folder.Length == 0) f.Folder = "Khác";
                f.SearchText = Fold(string.Join(" ", new[] { f.Name, f.File, f.Brand, f.Cat, f.Folder, f.Ver, System.Text.RegularExpressions.Regex.Replace(f.Name ?? "", @"[-_.\s]+", "") }.Concat(f.Types)));   // + tên viết liền: gõ "cuadi4canh" vẫn ra
                c.Families.Add(f);
            }
            return c;
        }

        /// <summary>Chữ thường, bỏ dấu tiếng Việt: "Cửa đi" -> "cua di".</summary>
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s.Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
        }

        // ------------------------------------------------------------------ file .rfa
        /// <summary>Đường dẫn .rfa trong cache (giữ TÊN FILE GỐC để tên family trong Revit đúng).</summary>
        public static string CachedPath(LibFamily f) => System.IO.Path.Combine(FamilyCache, Safe(f.Id), f.File);

        /// <summary>Đã có bản mới nhất trong máy chưa (so sha1 với catalog).</summary>
        public static bool IsCached(LibFamily f)
        {
            string p = CachedPath(f);
            if (!File.Exists(p)) return false;
            if (string.IsNullOrEmpty(f.Sha1)) return true;
            return string.Equals(FileSha1(p), f.Sha1, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Tải .rfa về cache nếu chưa có / đã cũ. progress: 0..1 (âm = không biết dung lượng).</summary>
        public static async Task<string> DownloadAsync(LibCatalog cat, LibFamily f, IProgress<double> progress = null, CancellationToken ct = default(CancellationToken))
        {
            string path = CachedPath(f);
            if (IsCached(f)) return path;
            string url = cat.DownloadUrl(f) ?? throw new Exception("Family này chưa có file .rfa trên thư viện.");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            string tmp = path + ".part";
            using (var res = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                if (!res.IsSuccessStatusCode) throw new Exception("Tải file lỗi " + (int)res.StatusCode + " " + res.ReasonPhrase + "\n" + url);
                long total = res.Content.Headers.ContentLength ?? -1, got = 0;
                using (var src = await res.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var dst = File.Create(tmp))
                {
                    var buf = new byte[81920];
                    int n;
                    while ((n = await src.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false)) > 0)
                    {
                        await dst.WriteAsync(buf, 0, n, ct).ConfigureAwait(false);
                        got += n;
                        progress?.Report(total > 0 ? (double)got / total : -1);
                    }
                }
            }
            if (!string.IsNullOrEmpty(f.Sha1) && !string.Equals(FileSha1(tmp), f.Sha1, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(tmp); } catch { }
                throw new Exception("File tải về không khớp mã kiểm tra (sha1). Thử lại sau ít phút: thư viện có thể vừa cập nhật family này.");
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return path;
        }

        /// <summary>Tải theo link trực tiếp (dùng cho JSON dán từ web).</summary>
        public static async Task<string> DownloadUrlAsync(string url, string fileName)
        {
            string dir = System.IO.Path.Combine(FamilyCache, "_web", Hash(url).Substring(0, 12));
            string path = System.IO.Path.Combine(dir, Safe(fileName));
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(dir);
            byte[] bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
            File.WriteAllBytes(path + ".part", bytes);
            File.Move(path + ".part", path);
            return path;
        }

        // ------------------------------------------------------------------ ảnh nhỏ
        static readonly SemaphoreSlim ThumbGate = new SemaphoreSlim(6);

        public static async Task<byte[]> ThumbAsync(LibCatalog cat, LibFamily f)
        {
            string url = cat.ThumbUrl(f);
            if (url == null) return null;
            string path = System.IO.Path.Combine(ThumbCache, Safe(f.Id) + "-" + (f.Sha1 ?? "x").Substring(0, Math.Min(8, (f.Sha1 ?? "x").Length)) + ".png");
            if (File.Exists(path)) return File.ReadAllBytes(path);
            await ThumbGate.WaitAsync().ConfigureAwait(false);
            try
            {
                byte[] b = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
                Directory.CreateDirectory(ThumbCache);
                File.WriteAllBytes(path, b);
                return b;
            }
            catch { return null; }
            finally { ThumbGate.Release(); }
        }

        // ------------------------------------------------------------------ cache
        public static long CacheBytes()
        {
            if (!Directory.Exists(Root)) return 0;
            return new DirectoryInfo(Root).EnumerateFiles("*", SearchOption.AllDirectories).Sum(x => { try { return x.Length; } catch { return 0L; } });
        }

        public static void ClearCache()
        {
            foreach (var d in new[] { FamilyCache, ThumbCache })
                if (Directory.Exists(d)) try { Directory.Delete(d, true); } catch { /* file đang dùng */ }
        }

        // ------------------------------------------------------------------ tiện ích
        static string FileSha1(string path)
        {
            using (var sha = SHA1.Create())
            using (var fs = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        static string Hash(string s)
        {
            using (var sha = SHA1.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant();
        }

        static string Safe(string s)
        {
            foreach (char ch in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
            return s;
        }
    }
}

// =====================================================================
//  dh2 — Loader dùng chung cho 2 add-in (CẬP NHẬT KHÔNG CẦN TẮT REVIT):
//    Dh2.LibraryLoader.dll  (dh2 Library, người dùng)   -> core\Dh2.LibraryClient.dll
//    Dh2.GitLoader.dll      (dh2 Git, quản trị; GIT_LOADER) -> core\Dh2.FamilyLibrary.dll (+ Newtonsoft.Json.dll)
//  Mục đích: CẬP NHẬT ADD-IN KHÔNG CẦN TẮT REVIT.
//
//  Revit nạp file DLL nào thì khoá file đó tới khi tắt Revit. Vì vậy:
//    - Revit chỉ nạp file loader nhỏ này (rất ít khi thay đổi).
//    - Phần chính trong thư mục core\ (và thư viện đi kèm) được loader ĐỌC VÀO BỘ NHỚ
//      (không khoá file) → bộ cài ghi đè được lúc Revit đang mở.
//    - Loader theo dõi thư mục core: có bản mới thì Revit hiện hộp thoại
//      "Nạp lại ngay", hoặc tự nạp khi bấm một nút của tab dh2 Library.
//    - Nút trên ribbon trỏ tới các lệnh trung gian Cmd0..Cmd15 của loader;
//      lệnh trung gian chuyển tiếp tới lệnh thật trong bản core đang dùng.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
#if !NETFRAMEWORK
using System.Runtime.Loader;
#endif

#if GIT_LOADER
namespace Dh2.GitLoader
#else
namespace Dh2.LibraryLoader
#endif
{
    public class LoaderApp : IExternalApplication
    {
#if GIT_LOADER
        const string Product = "dh2 Git", CoreFile = "Dh2.FamilyLibrary.dll", CoreType = "Dh2.FamilyLibrary.App", Setup = "dh2-Git-Setup.exe";
#else
        const string Product = "dh2 Library", CoreFile = "Dh2.LibraryClient.dll", CoreType = "Dh2.LibraryClient.App", Setup = "dh2-Library-Setup.exe";
#endif
        internal const int MaxSlots = 16;

        static string Dir => Path.GetDirectoryName(typeof(LoaderApp).Assembly.Location);
        static string CoreDir => Path.Combine(Dir, "core");
        static string CorePath => Path.Combine(CoreDir, CoreFile);

        static Assembly _core;
        static Type _coreApp;
        static DateTime _stamp; static long _len;
        static readonly List<string> Slots = new List<string>();   // vị trí CmdN -> tên lệnh thật trong core
        static FileSystemWatcher _watch;
        static volatile bool _changed;
        static bool _asking;
        static int _gen;

        public Result OnStartup(UIControlledApplication app)
        {
#if NETFRAMEWORK
            AppDomain.CurrentDomain.AssemblyResolve += ResolveDependency;   // thư viện đi kèm core (vd Newtonsoft.Json)
#endif
            try
            {
                LoadCore();
                object inst = Activator.CreateInstance(_coreApp);
                var r = _coreApp.GetMethod("OnStartup").Invoke(inst, new object[] { app });
                if (r is Result res && res != Result.Succeeded) return res;
            }
            catch (Exception ex)
            {
                TaskDialog.Show(Product, "Không khởi động được " + Product + ":\n" + Inner(ex).Message + "\n\nCài lại bằng " + Setup + ".");
                return Result.Failed;
            }
            app.Idling += OnIdling;
            try
            {
                Directory.CreateDirectory(CoreDir);
                _watch = new FileSystemWatcher(CoreDir, "*.dll")
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
                    EnableRaisingEvents = true
                };
                FileSystemEventHandler h = (s, e) => _changed = true;
                _watch.Changed += h; _watch.Created += h;
                _watch.Renamed += (s, e) => _changed = true;
            }
            catch { /* không theo dõi được: vẫn tự nạp khi bấm nút */ }
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication app)
        {
            try { app.Idling -= OnIdling; _watch?.Dispose(); } catch { }
            return Result.Succeeded;
        }

        // ------------------------------------------------------------ nạp core từ bộ nhớ
        static void LoadCore()
        {
            byte[] bytes = null;
            for (int i = 0; ; i++)            // bộ cài có thể đang ghi file
            {
                try { bytes = File.ReadAllBytes(CorePath); break; }
                catch (IOException) when (i < 20) { Thread.Sleep(150); }
            }
            var fi = new FileInfo(CorePath);
            Assembly asm;
#if NETFRAMEWORK
            asm = Assembly.Load(bytes);
#else
            var alc = new CoreContext(Product + " core " + (++_gen), CoreDir);   // mỗi lần nạp một ngữ cảnh mới; RevitAPI dùng chung từ Revit
            asm = alc.LoadFromStream(new MemoryStream(bytes));
#endif
            Type t = asm.GetType(CoreType, true);
            // core hỏi loader: nút trên ribbon trỏ tới đâu (assembly, class lệnh, class "luôn bấm được")
            FieldInfo hook = t.GetField("CommandTarget", BindingFlags.Public | BindingFlags.Static);
            if (hook != null) hook.SetValue(null, new Func<Type, bool, string[]>(Map));
            _core = asm; _coreApp = t;
            _stamp = fi.LastWriteTimeUtc; _len = fi.Length;
        }

        static string[] Map(Type cmd, bool always)
        {
            int i = Slots.IndexOf(cmd.FullName);
            if (i < 0)
            {
                if (Slots.Count >= MaxSlots) throw new InvalidOperationException("Quá " + MaxSlots + " lệnh");
                Slots.Add(cmd.FullName); i = Slots.Count - 1;
            }
            string me = typeof(LoaderApp).Assembly.Location, ns = typeof(LoaderApp).Namespace;
            return new[] { me, ns + ".Cmd" + i, always ? ns + ".AlwaysAvailable" : null };
        }

        static bool CoreChanged()
        {
            try { var fi = new FileInfo(CorePath); return fi.Exists && (fi.LastWriteTimeUtc != _stamp || fi.Length != _len); }
            catch { return false; }
        }

        static bool CoreReadable()
        {
            try { using (File.Open(CorePath, FileMode.Open, FileAccess.Read, FileShare.Read)) return true; }
            catch { return false; }
        }

        static string CoreVersion()
        {
            try { return FileVersionInfo.GetVersionInfo(CorePath).ProductVersion?.Split('+')[0]; } catch { return null; }
        }

        /// <summary>Nạp bản core mới và cập nhật chữ/icon trên ribbon.</summary>
        static void Reload(UIApplication uiapp)
        {
            LoadCore();
            MethodInfo refresh = _coreApp.GetMethod("Refresh", BindingFlags.Public | BindingFlags.Static);
            try { refresh?.Invoke(null, new object[] { uiapp }); } catch { /* ribbon giữ nguyên, lệnh vẫn chạy bản mới */ }
        }

        // ------------------------------------------------------------ Revit rảnh -> hỏi nạp lại
        static void OnIdling(object sender, IdlingEventArgs e)
        {
            if (!_changed || _asking) return;
            if (!CoreReadable()) return;          // bộ cài chưa ghi xong
            _changed = false;
            if (!CoreChanged()) return;
            var uiapp = sender as UIApplication;
            if (uiapp == null) return;
            _asking = true;
            try
            {
                string ver = CoreVersion();
                var td = new TaskDialog(Product)
                {
                    MainInstruction = "Đã cài " + Product + " " + (ver ?? "bản mới"),
                    MainContent = "Nạp bản mới ngay để dùng luôn, không cần mở lại Revit.",
                    FooterText = "Chọn \"Để sau\" thì bản mới tự nạp khi bạn bấm một nút trên tab " + Product + "."
                };
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Nạp lại ngay (Reload)");
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Để sau");
                if (td.Show() == TaskDialogResult.CommandLink1)
                {
                    Reload(uiapp);
                    TaskDialog.Show(Product, "Đã nạp " + Product + " " + (ver ?? "") + ". Dùng được ngay trên tab " + Product + ".");
                }
            }
            catch (Exception ex) { TaskDialog.Show(Product, "Chưa nạp được bản mới:\n" + Inner(ex).Message + "\n\nMở lại Revit để dùng bản mới."); }
            finally { _asking = false; }
        }

        // ------------------------------------------------------------ lệnh trung gian
        internal static Result Run(int slot, ExternalCommandData data, ref string message, ElementSet elements)
        {
            try
            {
                if (CoreChanged() && CoreReadable()) { _changed = false; Reload(data.Application); }   // có bản mới -> tự nạp rồi chạy luôn
                if (slot >= Slots.Count) throw new InvalidOperationException("Nút này không còn trong bản add-in hiện tại.");
                Type t = _core.GetType(Slots[slot], true);
                var cmd = (IExternalCommand)Activator.CreateInstance(t);
                return cmd.Execute(data, ref message, elements);
            }
            catch (Exception ex)
            {
                TaskDialog.Show(Product, Inner(ex).Message);
                return Result.Failed;
            }
        }

#if NETFRAMEWORK
        // Thư viện đi kèm core (Newtonsoft.Json…): đọc vào bộ nhớ từ thư mục core, không khoá file
        static readonly Dictionary<string, Assembly> Deps = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        static Assembly ResolveDependency(object sender, ResolveEventArgs e)
        {
            string name = new AssemblyName(e.Name).Name;
            if (string.Equals(name + ".dll", CoreFile, StringComparison.OrdinalIgnoreCase)) return null;
            if (Deps.TryGetValue(name, out var a)) return a;
            string p = Path.Combine(CoreDir, name + ".dll");
            if (!File.Exists(p)) return null;
            try { a = Assembly.Load(File.ReadAllBytes(p)); Deps[name] = a; return a; } catch { return null; }
        }
#else
        /// <summary>Ngữ cảnh nạp core: thư viện đi kèm lấy từ thư mục core (đọc vào bộ nhớ), còn lại dùng của Revit.</summary>
        class CoreContext : AssemblyLoadContext
        {
            readonly string _dir;
            public CoreContext(string name, string dir) : base(name) { _dir = dir; }
            protected override Assembly Load(AssemblyName n)
            {
                string p = Path.Combine(_dir, n.Name + ".dll");
                if (string.Equals(n.Name + ".dll", CoreFile, StringComparison.OrdinalIgnoreCase) || !File.Exists(p)) return null;
                return LoadFromStream(new MemoryStream(File.ReadAllBytes(p)));
            }
        }
#endif

        static Exception Inner(Exception e) { while ((e is TargetInvocationException || e is TypeInitializationException) && e.InnerException != null) e = e.InnerException; return e; }
    }

    public class AlwaysAvailable : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication app, CategorySet selected) => true;
    }

    [Transaction(TransactionMode.Manual)] public class Cmd0 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(0, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd1 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(1, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd2 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(2, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd3 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(3, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd4 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(4, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd5 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(5, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd6 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(6, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd7 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(7, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd8 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(8, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd9 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(9, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd10 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(10, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd11 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(11, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd12 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(12, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd13 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(13, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd14 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(14, d, ref m, e); }
    [Transaction(TransactionMode.Manual)] public class Cmd15 : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) => LoaderApp.Run(15, d, ref m, e); }
}

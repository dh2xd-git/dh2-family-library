// =====================================================================
//  dh2 Library (add-in người dùng) — MiniJson.cs
//  Bộ đọc/ghi JSON nhỏ, không cần Newtonsoft: add-in chỉ có 1 file DLL,
//  không đụng phiên bản Newtonsoft.Json mà Revit hoặc add-in khác đã nạp.
//  object  -> Dictionary<string, object>
//  array   -> List<object>
//  số      -> double ; true/false -> bool ; null -> null ; chuỗi -> string
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Dh2.LibraryClient
{
    public static class MiniJson
    {
        public static object Parse(string s)
        {
            int i = 0;
            object v = Value(s, ref i);
            Ws(s, ref i);
            if (i < s.Length) throw new FormatException("JSON thừa ký tự ở vị trí " + i);
            return v;
        }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON bị cắt ngang");
            char c = s[i];
            if (c == '{') return Obj(s, ref i);
            if (c == '[') return Arr(s, ref i);
            if (c == '"') return Str(s, ref i);
            if (c == 't' && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (c == 'f' && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (c == 'n' && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            return Num(s, ref i);
        }

        static Dictionary<string, object> Obj(string s, ref int i)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            i++; Ws(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                string k = Str(s, ref i);
                Ws(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException("Thiếu ':' ở vị trí " + i);
                i++;
                d[k] = Value(s, ref i);
                Ws(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return d; }
                throw new FormatException("Thiếu ',' hoặc '}' ở vị trí " + i);
            }
        }

        static List<object> Arr(string s, ref int i)
        {
            var a = new List<object>();
            i++; Ws(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return a; }
            while (true)
            {
                a.Add(Value(s, ref i));
                Ws(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return a; }
                throw new FormatException("Thiếu ',' hoặc ']' ở vị trí " + i);
            }
        }

        static string Str(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("Cần chuỗi ở vị trí " + i);
            i++;
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; break;
                    default: sb.Append(e); break;   // \" \\ \/
                }
            }
            throw new FormatException("Chuỗi không đóng");
        }

        static object Num(string s, ref int i)
        {
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (st == i) throw new FormatException("Ký tự lạ '" + s[i] + "' ở vị trí " + i);
            return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        // ---------- ghi ----------
        public static string Write(object o) { var sb = new StringBuilder(); W(sb, o, 0); return sb.ToString(); }

        static void W(StringBuilder sb, object o, int ind)
        {
            switch (o)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case string s: Q(sb, s); break;
                case IDictionary<string, object> d:
                    sb.Append("{\n");
                    int k = 0;
                    foreach (var kv in d)
                    {
                        sb.Append(' ', ind + 2); Q(sb, kv.Key); sb.Append(": "); W(sb, kv.Value, ind + 2);
                        sb.Append(++k < d.Count ? ",\n" : "\n");
                    }
                    sb.Append(' ', ind).Append('}');
                    break;
                case System.Collections.IEnumerable e:
                    sb.Append('[');
                    bool first = true;
                    foreach (var x in e) { if (!first) sb.Append(", "); W(sb, x, ind); first = false; }
                    sb.Append(']');
                    break;
                case IFormattable f: sb.Append(f.ToString(null, CultureInfo.InvariantCulture)); break;
                default: Q(sb, o.ToString()); break;
            }
        }

        static void Q(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------- tiện ích đọc ----------
        public static string S(this IDictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;
        public static double N(this IDictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) && v is double x ? x : 0;
        public static IDictionary<string, object> O(this IDictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v as IDictionary<string, object> : null;
        public static List<object> A(this IDictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) && v is List<object> a ? a : new List<object>();
    }
}

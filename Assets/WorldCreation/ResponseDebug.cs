#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace WorldCreation
{
    // Log only parsed response bodies. No request, URL, header collection or exception text.
    // Decode JSON escapes before matching secrets. Never fall back to a raw body.
    internal static class ResponseDebug
    {
        static readonly Regex Secret = new Regex(
            @"(?i)(?:\b(?:proxy[-_ ]?)?authorization\b|\bx[-_]api[-_]key\b|\bapi[-_ ]?key\s*[:=]|\bbearer\s+)[^\r\n]*|sk-[a-z0-9_.-]+",
            RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
        static bool Private(string name)
        {
            string k = name.ToLowerInvariant().Replace("-","").Replace("_","").Replace(" ","");
            return k.Contains("authorization") || k.Contains("apikey") || k.Contains("cookie") ||
                k.Contains("credential") || k.Contains("password") || k.Contains("secret") ||
                k.Contains("headers") || k.EndsWith("token",StringComparison.Ordinal) || k=="key";
        }
        static string Clean(string s,string key)
        {
            string clean = Secret.Replace(s.Replace(key,"[redacted]"),"[redacted]");
            var b = new StringBuilder();
            foreach (char c in clean)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32 || c > 126 || c == '<' || c == '>') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.ToString();
        }
        static void Write(StringBuilder b,object v,string key)
        {
            if (v is string s) b.Append('"').Append(Clean(s,key)).Append('"');
            else if (v is Map m)
            {
                if (m.TryGetValue("type",out object kind) && kind as string=="reasoning")
                {
                    b.Append("{\"type\":\"reasoning\"}");
                    return;
                }
                b.Append('{');
                bool first = true;
                foreach (var pair in m)
                {
                    if (Private(pair.Key)) continue;
                    if (!first) b.Append(',');
                    first = false;
                    Write(b,pair.Key,key);
                    b.Append(':');
                    Write(b,pair.Value,key);
                }
                b.Append('}');
            }
            else if (v is List<object> list)
            {
                b.Append('[');
                for (int i=0;i<list.Count;i++) { if (i>0) b.Append(','); Write(b,list[i],key); }
                b.Append(']');
            }
            else if (v is int n) b.Append(n);
            else if (v is MeshJson.Number number) b.Append(number.Text);
            else b.Append(v is bool flag ? (flag ? "true" : "false") : "null");
        }
        internal static string Render(Map body,string key)
        {
            try
            {
                if (!string.IsNullOrEmpty(key))
                {
                    var b = new StringBuilder();
                    Write(b,body,key);
                    return b.ToString().Replace(key,"[redacted]");
                }
            }
            catch { }
            return "[response withheld]";
        }
    }
}
#endif

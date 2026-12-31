#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Text;
using System.Globalization;
using System.Collections.Generic;

namespace WorldCreation
{
    // Small bounded JSON reader for SSE envelopes and exact integer geometry.
    // Fractional/oversized numbers in metadata are consumed but never count as integers.
    internal sealed class MeshJson
    {
        internal sealed class Number { public string Text; }
        readonly string s;
        int i, nodes;
        MeshJson(string text) { s = text; }
        public static Dictionary<string,object> Parse(string text)
        {
            var reader = new MeshJson(text);
            var value = reader.Value(0) as Dictionary<string,object>;
            reader.Space();
            Check(value != null && reader.i == text.Length);
            return value;
        }
        static void Check(bool ok) { if (!ok) throw new FormatException("Malformed JSON"); }
        char Peek => i < s.Length ? s[i] : '\0';
        bool Take(char c) { if (Peek != c) return false; i++; return true; }
        void Space() { while (Take(' ') || Take('\t') || Take('\r') || Take('\n')) {} }
        bool Digit => Peek >= '0' && Peek <= '9';
        void Digits() { Check(Digit); while (Digit) i++; }
        string ReadString()
        {
            Check(Take('"'));
            var b = new StringBuilder();
            while (!Take('"'))
            {
                Check(Peek >= ' ');
                if (!Take('\\')) { b.Append(s[i++]); continue; }
                if (Take('u'))
                {
                    Check(i+4 <= s.Length);
                    Check(ushort.TryParse(s.Substring(i,4),NumberStyles.AllowHexSpecifier,
                        CultureInfo.InvariantCulture,out ushort code));
                    i+=4;
                    b.Append((char)code);
                }
                else
                {
                    int index = "\"\\/bfnrt".IndexOf(Peek);
                    Check(index >= 0);
                    b.Append("\"\\/\b\f\n\r\t"[index]);
                    i++;
                }
            }
            return b.ToString();
        }
        object Value(int depth)
        {
            Check(depth <= 24 && ++nodes <= 12000);
            Space();
            if (Peek == '"') return ReadString();
            if (Take('{'))
            {
                var obj = new Dictionary<string,object>();
                Space();
                if (Take('}')) return obj;
                do
                {
                    Space();
                    string key = ReadString();
                    Space();
                    Check(Take(':') && !obj.ContainsKey(key));
                    obj.Add(key,Value(depth+1));
                    Space();
                } while (Take(','));
                Check(Take('}'));
                return obj;
            }
            if (Take('['))
            {
                var a = new List<object>();
                Space();
                if (Take(']')) return a;
                do { a.Add(Value(depth+1)); Space(); } while (Take(','));
                Check(Take(']'));
                return a;
            }
            if (Peek == 't' || Peek == 'f' || Peek == 'n')
            {
                string literal = Peek == 't' ? "true" : Peek == 'f' ? "false" : "null";
                foreach (char c in literal) Check(Take(c));
                if (literal == "null") return null;
                return literal == "true";
            }
            int start = i;
            Take('-');
            if (!Take('0')) Digits();
            if (Take('.')) Digits();
            if (Take('e') || Take('E')) { if (!Take('+')) Take('-'); Digits(); }
            if (int.TryParse(s.Substring(start,i-start),NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,out int n)) return n;
            return new Number { Text = s.Substring(start,i-start) };
        }
    }
}
#endif

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Ledgefall.Client
{
    /// <summary>Small JSON reader for the GitHub API. Objects become dictionaries, arrays become lists.</summary>
    public static class MiniJson
    {
        public static object Parse(string json)
        {
            int i = 0;
            var v = Value(json, ref i, 0);
            Space(json, ref i);
            if (i != json.Length) throw new FormatException("Unexpected text after JSON.");
            return v;
        }

        private static void Space(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        private static char Peek(string s, int i) => i < s.Length ? s[i] : throw new FormatException("JSON ended early.");

        private static object Value(string s, ref int i, int depth)
        {
            if (depth > 64) throw new FormatException("JSON is nested too deeply.");
            Space(s, ref i);
            char c = Peek(s, i);
            if (c == '"') return Str(s, ref i);
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++;
                Space(s, ref i);
                if (Peek(s, i) == '}') { i++; return d; }
                while (true)
                {
                    Space(s, ref i);
                    string k = Str(s, ref i);
                    Space(s, ref i);
                    if (Peek(s, i++) != ':') throw new FormatException("Expected ':'.");
                    d[k] = Value(s, ref i, depth + 1);
                    Space(s, ref i);
                    char n = Peek(s, i++);
                    if (n == '}') return d;
                    if (n != ',') throw new FormatException("Expected ',' or '}'.");
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++;
                Space(s, ref i);
                if (Peek(s, i) == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i, depth + 1));
                    Space(s, ref i);
                    char n = Peek(s, i++);
                    if (n == ']') return l;
                    if (n != ',') throw new FormatException("Expected ',' or ']'.");
                }
            }
            int start = i;
            while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.')) i++;
            string word = s.Substring(start, i - start);
            if (word == "true") return true;
            if (word == "false") return false;
            if (word == "null") return null;
            if (double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out double num)) return num;
            throw new FormatException("Unexpected JSON value.");
        }

        private static string Str(string s, ref int i)
        {
            if (Peek(s, i++) != '"') throw new FormatException("Expected a string.");
            var sb = new StringBuilder();
            while (true)
            {
                char c = Peek(s, i++);
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                c = Peek(s, i++);
                switch (c)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("Bad escape.");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(c); break;
                }
            }
        }
    }
}

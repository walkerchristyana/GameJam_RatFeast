/*
ALGORITHM: RatJson (reads JSON text into simple C# objects so the game can use the level data)

1. Parse(text) starts at the first character of the text and reads one value.
2. Reading a value:
   2.1 Skip spaces, tabs and new lines.
   2.2 If the next character is { read an object: a Dictionary of name -> value.
   2.3 If the next character is [ read an array: a List of values.
   2.4 If the next character is " read a string, turning \n, \", \\, \u0041 and the rest back into real characters.
   2.5 If the next word is true, false or null, give back true, false or null.
   2.6 Otherwise read a number and give it back as a double.
3. Reading an object:
   3.1 Read a string (the name), then a colon, then a value, and store it.
   3.2 Keep going while there is a comma, stop at the closing }.
4. Reading an array:
   4.1 Read values separated by commas until the closing ].
5. Helper functions make the data easy to use:
   5.1 Obj(value, name) gives a child object (or null), Arr gives a child list (or an empty list).
   5.2 Num(value, name, fallback) gives a number as a float, or the fallback when it is missing.
   5.3 Str(value, name, fallback) gives text, Bool gives true or false, Has checks that a name exists.
   5.4 NumAt(list, index) gives one number from a list.
*/
using System.Collections.Generic;
using System.Globalization;
using System.Text;

public static class RatJson
{
    static string src;
    static int at;

    public static object Parse(string text)
    {
        src = text;
        at = 0;
        object value = ReadValue();
        src = null;
        return value;
    }

    static void SkipSpace()
    {
        while (at < src.Length && (src[at] == ' ' || src[at] == '\n' || src[at] == '\r' || src[at] == '\t'))
        {
            at++;
        }
    }

    static object ReadValue()
    {
        SkipSpace();
        if (at >= src.Length)
        {
            return null;
        }
        char c = src[at];
        if (c == '{')
        {
            return ReadObject();
        }
        if (c == '[')
        {
            return ReadArray();
        }
        if (c == '"')
        {
            return ReadString();
        }
        if (string.CompareOrdinal(src, at, "true", 0, 4) == 0)
        {
            at += 4;
            return true;
        }
        if (string.CompareOrdinal(src, at, "false", 0, 5) == 0)
        {
            at += 5;
            return false;
        }
        if (string.CompareOrdinal(src, at, "null", 0, 4) == 0)
        {
            at += 4;
            return null;
        }
        return ReadNumber();
    }

    static Dictionary<string, object> ReadObject()
    {
        Dictionary<string, object> result = new Dictionary<string, object>();
        at++;
        SkipSpace();
        if (src[at] == '}')
        {
            at++;
            return result;
        }
        while (at < src.Length)
        {
            SkipSpace();
            string name = ReadString();
            SkipSpace();
            at++;
            object value = ReadValue();
            result[name] = value;
            SkipSpace();
            if (src[at] == ',')
            {
                at++;
                continue;
            }
            at++;
            break;
        }
        return result;
    }

    static List<object> ReadArray()
    {
        List<object> result = new List<object>();
        at++;
        SkipSpace();
        if (src[at] == ']')
        {
            at++;
            return result;
        }
        while (at < src.Length)
        {
            result.Add(ReadValue());
            SkipSpace();
            if (src[at] == ',')
            {
                at++;
                continue;
            }
            at++;
            break;
        }
        return result;
    }

    static string ReadString()
    {
        StringBuilder sb = new StringBuilder();
        at++;
        while (at < src.Length)
        {
            char c = src[at];
            if (c == '"')
            {
                at++;
                break;
            }
            if (c == '\\')
            {
                at++;
                char e = src[at];
                if (e == 'n') sb.Append('\n');
                else if (e == 't') sb.Append('\t');
                else if (e == 'r') sb.Append('\r');
                else if (e == 'b') sb.Append('\b');
                else if (e == 'f') sb.Append('\f');
                else if (e == 'u')
                {
                    string hex = src.Substring(at + 1, 4);
                    sb.Append((char)int.Parse(hex, NumberStyles.HexNumber));
                    at += 4;
                }
                else sb.Append(e);
                at++;
                continue;
            }
            sb.Append(c);
            at++;
        }
        return sb.ToString();
    }

    static object ReadNumber()
    {
        int start = at;
        while (at < src.Length && "+-0123456789.eE".IndexOf(src[at]) >= 0)
        {
            at++;
        }
        double value;
        double.TryParse(src.Substring(start, at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        return value;
    }

    public static Dictionary<string, object> Obj(object value, string name)
    {
        Dictionary<string, object> d = value as Dictionary<string, object>;
        if (d == null || !d.ContainsKey(name))
        {
            return null;
        }
        return d[name] as Dictionary<string, object>;
    }

    public static List<object> Arr(object value, string name)
    {
        Dictionary<string, object> d = value as Dictionary<string, object>;
        if (d == null || !d.ContainsKey(name) || !(d[name] is List<object>))
        {
            return new List<object>();
        }
        return (List<object>)d[name];
    }

    public static bool Has(object value, string name)
    {
        Dictionary<string, object> d = value as Dictionary<string, object>;
        return d != null && d.ContainsKey(name) && d[name] != null;
    }

    public static object Get(object value, string name)
    {
        Dictionary<string, object> d = value as Dictionary<string, object>;
        if (d == null || !d.ContainsKey(name))
        {
            return null;
        }
        return d[name];
    }

    public static float Num(object value, string name, float fallback)
    {
        object v = Get(value, name);
        return ToNum(v, fallback);
    }

    public static float ToNum(object v, float fallback)
    {
        if (v is double)
        {
            return (float)(double)v;
        }
        if (v is bool)
        {
            return (bool)v ? 1f : 0f;
        }
        if (v is string)
        {
            float parsed;
            if (float.TryParse((string)v, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
        }
        return fallback;
    }

    public static string Str(object value, string name, string fallback)
    {
        object v = Get(value, name);
        if (v is string)
        {
            return (string)v;
        }
        if (v is double)
        {
            return ((double)v).ToString(CultureInfo.InvariantCulture);
        }
        return fallback;
    }

    public static bool Bool(object value, string name, bool fallback)
    {
        object v = Get(value, name);
        if (v is bool)
        {
            return (bool)v;
        }
        if (v is double)
        {
            return (double)v != 0;
        }
        if (v is string)
        {
            return ((string)v).Length > 0;
        }
        return fallback;
    }

    public static float NumAt(List<object> list, int index, float fallback)
    {
        if (list == null || index < 0 || index >= list.Count)
        {
            return fallback;
        }
        return ToNum(list[index], fallback);
    }

    public static string StrAt(List<object> list, int index, string fallback)
    {
        if (list == null || index < 0 || index >= list.Count || !(list[index] is string))
        {
            return fallback;
        }
        return (string)list[index];
    }
}

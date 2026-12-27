#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ProjectStealth
{
    public enum Language { English, Hindi, Bengali }

    /// Turns the English words on the screen into Hindi or Bengali.
    /// The English text is the key. Hindi and Bengali letters join and change shape, which Unity's simple text cannot do,
    /// so the joined shapes are made beforehand and sit in the two fonts under Resources/Languages.
    /// Program code, key names and numbers stay as they are.
    public static class Loc
    {
        public static Language Current { get; private set; }
        public static event Action Changed;
        /// What has no translation yet. For the self-test.
        public static readonly HashSet<string> Missing = new HashSet<string>();

        class Template { public Regex find; public string say; public int fixedPart; }
        static readonly Dictionary<string, string> words = new Dictionary<string, string>(), cache = new Dictionary<string, string>();
        static readonly List<Template> templates = new List<Template>();
        static readonly Regex pieces = new Regex(@"(<[^<>]{1,40}>|\r?\n| {2,})"), plain = new Regex(@"^[\s\d\W]*$|^[A-Z]$|^(ENTER|TAB|Esc|Space|Shift|WASD|Left Ctrl|Left Alt|Caps Lock|SPACE|\d+(\.\d+)? ?(m|x|fps|%|s))$");
        static Font latin, own;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Changed = null; words.Clear(); cache.Clear(); templates.Clear(); Missing.Clear(); Current = Language.English; own = null; }

        public static Font Font
        {
            get
            {
                if (!latin) latin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return Current == Language.English || !own ? latin : own;
            }
        }

        public static string Name(Language l) => l == Language.English ? "English" : l == Language.Hindi ? "Hindi" : "Bengali";

        public static void Use(Language l)
        {
            if (l == Current && (l == Language.English || own)) return;
            Current = l;
            words.Clear(); cache.Clear(); templates.Clear();
            own = null;
            if (l != Language.English)
            {
                own = Resources.Load<Font>("Languages/" + l);
                var file = Resources.Load<TextAsset>("Languages/" + l + "Words");
                if (file)
                    foreach (string line in file.text.Split('\n'))
                    {
                        int tab = line.IndexOf('\t');
                        if (tab < 1) continue;
                        string key = line.Substring(0, tab), say = line.Substring(tab + 1).TrimEnd('\r');
                        if (key.Contains("{0}"))
                        {
                            string rx = "^" + Regex.Escape(key).Replace("\\{0}", "(.+?)").Replace("\\{1}", "(.+?)").Replace("\\{2}", "(.+?)") + "$";
                            templates.Add(new Template { find = new Regex(rx), say = say, fixedPart = key.Length });
                        }
                        else words[key] = say;
                    }
                templates.Sort((a, b) => b.fixedPart.CompareTo(a.fixedPart));
            }
            Changed?.Invoke();
        }

        public static string T(string english)
        {
            if (Current == Language.English || string.IsNullOrEmpty(english)) return english;
            if (cache.TryGetValue(english, out string known)) return known;
            var sb = new StringBuilder();
            foreach (string bit in pieces.Split(english)) sb.Append(Bit(bit));
            if (cache.Count > 4000) cache.Clear();
            return cache[english] = sb.ToString();
        }

        static string Bit(string s)
        {
            if (s.Length == 0 || s[0] == '<' && s[s.Length - 1] == '>' || s == "\n" || s == "\r\n" || plain.IsMatch(s)) return s;
            string t = s.Trim();
            if (t.Length == 0) return s;
            string found = Look(t);
            if (found == null) { if (Missing.Count < 500) Missing.Add(t); return s; }
            return t.Length == s.Length ? found : s.Replace(t, found);
        }

        static string Look(string t)
        {
            if (words.TryGetValue(t, out string say)) return say;
            foreach (var q in templates)
            {
                var m = q.find.Match(t);
                if (!m.Success) continue;
                string r = q.say;
                for (int i = 1; i < m.Groups.Count; i++) r = r.Replace("{" + (i - 1) + "}", Bit(m.Groups[i].Value));
                return r;
            }
            return null;
        }
    }
}

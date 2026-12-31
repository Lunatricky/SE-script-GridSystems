using System;
using System.Collections.Generic;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    // Sectioned Custom Data for the new Grid Systems scripts (policy: header above the sections, organized by topic).
    // Layout: "[<Script>: <PB id> ]" header, then "[<Script> <Topic>]" sections. On every sync the script reads the
    // player's values, drops its own old sections and writes a fresh ordered set; other scripts' sections and any
    // trailing "---" content are kept. Unparseable text that mentions this script is left alone (Bad = true).
    class ScriptIni
    {
        readonly MyIni _old = new MyIni(), _new = new MyIni();
        readonly List<string> _secs = new List<string>();
        readonly List<MyIniKey> _keys = new List<MyIniKey>();
        readonly string _name;
        bool _has;
        string _end = "";
        public bool Bad;

        public ScriptIni(string name) { _name = name; }

        bool Owned(string sec)
        {
            return sec.StartsWith(_name + " ", StringComparison.OrdinalIgnoreCase) || sec.StartsWith(_name + ":", StringComparison.OrdinalIgnoreCase);
        }

        public void Begin(string raw)
        {
            raw = raw ?? "";
            Bad = false; _has = false; _end = "";
            _old.Clear(); _new.Clear();
            if (raw.Trim().Length == 0) return;
            MyIniParseResult res;
            if (_old.TryParse(raw, out res)) { _has = true; _end = _old.EndContent ?? ""; }
            else if (raw.IndexOf("[" + _name, StringComparison.OrdinalIgnoreCase) >= 0) Bad = true;
            else _end = raw;
        }

        public string Str(string topic, string key, string def, string comment)
        {
            var sec = _name + " " + topic;
            var v = _has ? _old.Get(sec, key).ToString(def) : def;
            _new.Set(sec, key, v);
            if (comment != null) _new.SetComment(sec, key, comment);
            return v;
        }

        public double Num(string topic, string key, double def, double min, double max, string comment)
        {
            double v;
            if (!double.TryParse(Str(topic, key, def.ToString(), comment), out v)) v = def;
            v = Math.Max(min, Math.Min(max, v));
            _new.Set(_name + " " + topic, key, v.ToString());
            return v;
        }

        public bool Flag(string topic, string key, bool def, string comment)
        {
            var s = Str(topic, key, def ? "true" : "false", comment).Trim().ToLowerInvariant();
            var v = s == "true" || s == "1" || s == "yes" || (s != "false" && s != "0" && s != "no" && def);
            _new.Set(_name + " " + topic, key, v ? "true" : "false");
            return v;
        }

        // Script-owned output (not read back from the player's text).
        public void Put(string topic, string key, string value) { _new.Set(_name + " " + topic, key, value); }

        // Returns the full Custom Data text, or null when it is unchanged or Bad.
        public string End(long pbId, string current)
        {
            if (Bad) return null;
            if (_has)
            {
                _secs.Clear();
                _old.GetSections(_secs);
                foreach (var s in _secs)
                {
                    if (Owned(s)) continue;
                    _keys.Clear();
                    _old.GetKeys(s, _keys);
                    if (_keys.Count == 0) _new.AddSection(s);
                    foreach (var k in _keys) _new.Set(s, k.Name, _old.Get(s, k.Name).ToString());
                }
            }
            if (_end.Length > 0) _new.EndContent = _end;
            var body = _new.ToString();
            if (body.Length == 0 || body[body.Length - 1] != '\n') body += "\n";
            var text = "[" + _name + ": " + pbId + " ]\n\n" + body;
            return text == current ? null : text;
        }
    }
}

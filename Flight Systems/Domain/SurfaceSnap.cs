using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    // Borrowed cockpit surface for the open menu: snapshot first, restore on close / seat exit /
    // recompile (menu starts closed) / block gone. Persisted in Storage as S| lines.
    // Drawn script sprites cannot be read back: a SCRIPT surface gets an empty frame and its owner repaints it.
    public class SurfaceSnap
    {
        class Snap
        {
            public long Id; public int Idx, Ct, Align;
            public string Script = "", Font = "", Text = "";
            public Color Fg, Bg, Fc, Bc;
            public float Size, Pad, Interval;
            public bool Keep;
            public byte Alpha;
            public readonly List<string> Images = new List<string>();
        }

        readonly Dictionary<string, Snap> snaps = new Dictionary<string, Snap>();
        readonly List<string> drop = new List<string>();
        string wantKey;

        static string Key(long id, int idx) { return id + ":" + idx; }

        public void Borrow(long id, int idx, IMyTextSurface s, IMyGridTerminalSystem gts)
        {
            wantKey = s == null ? null : Key(id, idx);
            if (s != null && wantKey != null && !snaps.ContainsKey(wantKey))
                Take(wantKey, id, idx, s);
            Sync(gts);
        }

        // Forget without restoring: the block now belongs to FS.
        public void Drop()
        {
            snaps.Clear();
            wantKey = null;
        }

        public void ReleaseAll(IMyGridTerminalSystem gts)
        {
            wantKey = null;
            Sync(gts);
        }

        void Sync(IMyGridTerminalSystem gts)
        {
            drop.Clear();
            foreach (var kv in snaps)
                if (kv.Key != wantKey)
                    drop.Add(kv.Key);
            for (int i = 0; i < drop.Count; i++)
            {
                Restore(snaps[drop[i]], gts);
                snaps.Remove(drop[i]);
            }
        }

        void Take(string key, long id, int idx, IMyTextSurface s)
        {
            var n = new Snap { Id = id, Idx = idx, Ct = (int)s.ContentType, Align = (int)s.Alignment, Script = s.Script ?? "", Font = s.Font ?? "", Text = s.GetText() ?? "" };
            n.Fg = s.ScriptForegroundColor; n.Bg = s.ScriptBackgroundColor; n.Fc = s.FontColor; n.Bc = s.BackgroundColor;
            n.Size = s.FontSize; n.Pad = s.TextPadding; n.Interval = s.ChangeInterval; n.Keep = s.PreserveAspectRatio; n.Alpha = s.BackgroundAlpha;
            s.GetSelectedImages(n.Images);
            snaps[key] = n;
        }

        static IMyTextSurface SurfAt(IMyGridTerminalSystem gts, long id, int idx)
        {
            if (gts == null) return null;
            var sp = gts.GetBlockWithId(id) as IMyTextSurfaceProvider;
            if (sp == null || idx < 0 || idx >= sp.SurfaceCount) return null;
            return sp.GetSurface(idx);
        }

        static void Restore(Snap n, IMyGridTerminalSystem gts)
        {
            var s = SurfAt(gts, n.Id, n.Idx);
            if (s == null) return;
            s.Font = n.Font; s.FontSize = n.Size; s.FontColor = n.Fc; s.BackgroundColor = n.Bc; s.BackgroundAlpha = n.Alpha;
            s.Alignment = (TextAlignment)n.Align; s.TextPadding = n.Pad; s.PreserveAspectRatio = n.Keep; s.ChangeInterval = n.Interval;
            s.ScriptBackgroundColor = n.Bg; s.ScriptForegroundColor = n.Fg;
            s.Script = n.Script;
            s.ClearImagesFromSelection();
            if (n.Images.Count > 0) s.AddImagesToSelection(n.Images, false);
            s.WriteText(n.Text, false);
            s.ContentType = (ContentType)n.Ct;
            if (n.Ct == (int)ContentType.SCRIPT && n.Script == "")
                using (var frame = s.DrawFrame()) { }
        }

        public void Load(string text)
        {
            snaps.Clear();
            wantKey = null;
            if (string.IsNullOrEmpty(text)) return;
            int i = 0;
            while (i < text.Length)
            {
                int e = text.IndexOf('\n', i);
                if (e < 0) e = text.Length;
                string line = text.Substring(i, e - i);
                if (line.Length > 0 && line[line.Length - 1] == '\r')
                    line = line.Substring(0, line.Length - 1);
                LoadLine(line);
                i = e + 1;
            }
        }

        public string Save()
        {
            var sb = new StringBuilder();
            foreach (var n in snaps.Values)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("S|").Append(n.Id).Append('|').Append(n.Idx).Append('|').Append(n.Ct).Append('|').Append(n.Align).Append('|').Append(n.Keep ? 1 : 0)
                    .Append('|').Append(n.Alpha).Append('|').Append(F(n.Size)).Append('|').Append(F(n.Pad)).Append('|').Append(F(n.Interval))
                    .Append('|').Append(Col(n.Fg)).Append('|').Append(Col(n.Bg)).Append('|').Append(Col(n.Fc)).Append('|').Append(Col(n.Bc))
                    .Append('|').Append(Esc(n.Font)).Append('|').Append(Esc(n.Script)).Append('|');
                for (int i = 0; i < n.Images.Count; i++) { if (i > 0) sb.Append(';'); sb.Append(Esc(n.Images[i])); }
                sb.Append('|').Append(Esc(n.Text));
            }
            return sb.ToString();
        }

        void LoadLine(string line)
        {
            if (line == null || !line.StartsWith("S|")) return;
            string[] p = line.Split('|');
            long id; int idx, ct, al, keep, alpha;
            double size, pad, iv;
            if (p.Length < 18 || !long.TryParse(p[1], out id) || !int.TryParse(p[2], out idx) || !int.TryParse(p[3], out ct)
                || !int.TryParse(p[4], out al) || !int.TryParse(p[5], out keep) || !int.TryParse(p[6], out alpha)
                || !Num(p[7], out size) || !Num(p[8], out pad) || !Num(p[9], out iv)) return;
            var n = new Snap { Id = id, Idx = idx, Ct = ct, Align = al, Keep = keep == 1, Alpha = (byte)Math.Max(0, Math.Min(255, alpha)), Size = (float)size, Pad = (float)pad, Interval = (float)iv };
            Color fg, bg, fc, bc;
            if (!ColParse(p[10], out fg) || !ColParse(p[11], out bg) || !ColParse(p[12], out fc) || !ColParse(p[13], out bc)) return;
            n.Fg = fg; n.Bg = bg; n.Fc = fc; n.Bc = bc;
            n.Font = Unesc(p[14]); n.Script = Unesc(p[15]); n.Text = Unesc(p[17]);
            if (p[16] != "") foreach (var im in p[16].Split(';')) n.Images.Add(Unesc(im));
            snaps[Key(id, idx)] = n;
        }

        static string Esc(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("|", "\\p").Replace(";", "\\s").Replace("\n", "\\n").Replace("\r", "\\r");
        }

        static string Unesc(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char d = s[++i];
                sb.Append(d == 'p' ? '|' : d == 's' ? ';' : d == 'n' ? '\n' : d == 'r' ? '\r' : d);
            }
            return sb.ToString();
        }

        static string Col(Color c) { return c.R + "," + c.G + "," + c.B + "," + c.A; }

        static bool ColParse(string v, out Color c)
        {
            c = Color.Black;
            string[] p = v.Split(',');
            int r, g, b, a;
            if (p.Length != 4 || !int.TryParse(p[0], out r) || !int.TryParse(p[1], out g) || !int.TryParse(p[2], out b) || !int.TryParse(p[3], out a)) return false;
            c = new Color(r, g, b, a);
            return true;
        }

        static string F(double d) { return d.ToString("R").Replace(',', '.'); }

        static bool Num(string s, out double d)
        {
            s = (s ?? "").Trim();
            string sep = 1.5.ToString();
            char dec = sep.Length >= 3 ? sep[1] : '.';
            s = s.Replace('.', dec).Replace(',', dec);
            return double.TryParse(s, out d);
        }
    }
}

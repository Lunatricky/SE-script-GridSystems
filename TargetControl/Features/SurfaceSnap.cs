using System.Collections.Generic;
using System.Text;
using System;
using Sandbox.ModAPI.Ingame;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // A surface the script borrows (cockpit screen for the open menu, the Screens page marker) is snapshotted first
        // and restored when it is no longer needed. Snapshots live in Storage, so a recompile restores them too.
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
        readonly List<string> snapDone = new List<string>();
        readonly List<string> wantKeys = new List<string>();
        readonly List<long> wantIds = new List<long>();
        readonly List<int> wantIdx = new List<int>();
        readonly List<IMyTextSurface> wantSurf = new List<IMyTextSurface>();
        readonly List<IMyTextSurface> transientMenu = new List<IMyTextSurface>();   // cockpit surfaces drawing the open menu
        long markId;
        int markIdx = -1;
        string markName = "";

        static string SnapKey(long id, int idx) { return id + ":" + idx; }

        void WantSnap(long id, int idx, IMyTextSurface s)
        {
            // Surfaces TargetControl already owns (info / dedicated menu LCDs) are not borrowed.
            if (s == null || infoSurfaces.Contains(s) || menuSurfaces.Contains(s)) return;
            string key = SnapKey(id, idx);
            if (wantKeys.Contains(key)) return;
            wantKeys.Add(key); wantIds.Add(id); wantIdx.Add(idx); wantSurf.Add(s);
        }

        // Decide which surfaces are borrowed right now, snapshot new ones, restore the rest.
        // Menu closed: nothing is wanted, so everything (including leftovers from before a recompile) is restored.
        void SyncSnaps()
        {
            transientMenu.Clear();
            wantKeys.Clear(); wantIds.Clear(); wantIdx.Clear(); wantSurf.Clear();
            if (menuOpen)
            {
                for (int i = 0; i < menuCandB.Count; i++)
                {
                    var b = menuCandB[i];
                    if (b == null || b.Closed) continue;
                    var sp = b as IMyTextSurfaceProvider;
                    if (sp == null) continue;
                    int slot = menuCandV[i];
                    if (slot == -1) slot = menuCockpit != null && b.EntityId == menuCockpit.EntityId ? 0 : -2;
                    if (slot < 0 || slot >= sp.SurfaceCount) continue;
                    var s = sp.GetSurface(slot);
                    if (s == null || transientMenu.Contains(s)) continue;
                    transientMenu.Add(s);
                    WantSnap(b.EntityId, slot, s);
                }
                if (markIdx >= 0) WantSnap(markId, markIdx, SurfAt(markId, markIdx));
            }
            bool changed = false;
            for (int i = 0; i < wantKeys.Count; i++)
                if (!snaps.ContainsKey(wantKeys[i])) { TakeSnap(wantKeys[i], wantIds[i], wantIdx[i], wantSurf[i]); changed = true; }
            snapDone.Clear();
            foreach (var kv in snaps) if (!wantKeys.Contains(kv.Key)) snapDone.Add(kv.Key);
            for (int i = 0; i < snapDone.Count; i++) { RestoreSnap(snaps[snapDone[i]]); snaps.Remove(snapDone[i]); changed = true; }
            if (changed) SaveStore();
        }

        void TakeSnap(string key, long id, int idx, IMyTextSurface s)
        {
            var n = new Snap { Id = id, Idx = idx, Ct = (int)s.ContentType, Align = (int)s.Alignment, Script = s.Script ?? "", Font = s.Font ?? "", Text = s.GetText() ?? "" };
            n.Fg = s.ScriptForegroundColor; n.Bg = s.ScriptBackgroundColor; n.Fc = s.FontColor; n.Bc = s.BackgroundColor;
            n.Size = s.FontSize; n.Pad = s.TextPadding; n.Interval = s.ChangeInterval; n.Keep = s.PreserveAspectRatio; n.Alpha = s.BackgroundAlpha;
            s.GetSelectedImages(n.Images);
            snaps[key] = n;
        }

        // The block may be gone (nothing to restore). Drawn script sprites cannot be read back: a SCRIPT surface
        // gets an empty frame and its owner repaints it.
        void RestoreSnap(Snap n)
        {
            var s = SurfAt(n.Id, n.Idx);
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

        // ---- Storage: S|id|idx|ct|align|keep|alpha|size|pad|interval|fg|bg|fc|bc|font|script|images|text ----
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

        void SaveSnaps(StringBuilder sb)
        {
            foreach (var n in snaps.Values)
            {
                sb.Append("\nS|").Append(n.Id).Append('|').Append(n.Idx).Append('|').Append(n.Ct).Append('|').Append(n.Align).Append('|').Append(n.Keep ? 1 : 0)
                    .Append('|').Append(n.Alpha).Append('|').Append(F(n.Size)).Append('|').Append(F(n.Pad)).Append('|').Append(F(n.Interval))
                    .Append('|').Append(Col(n.Fg)).Append('|').Append(Col(n.Bg)).Append('|').Append(Col(n.Fc)).Append('|').Append(Col(n.Bc))
                    .Append('|').Append(Esc(n.Font)).Append('|').Append(Esc(n.Script)).Append('|');
                for (int i = 0; i < n.Images.Count; i++) { if (i > 0) sb.Append(';'); sb.Append(Esc(n.Images[i])); }
                sb.Append('|').Append(Esc(n.Text));
            }
        }

        void LoadSnapLine(string line)
        {
            if (!line.StartsWith("S|")) return;
            string[] p = line.Split('|');
            long id; int idx, ct, al, keep, alpha;
            double size, pad, iv;
            if (p.Length < 18 || !long.TryParse(p[1], out id) || !int.TryParse(p[2], out idx) || !int.TryParse(p[3], out ct)
                || !int.TryParse(p[4], out al) || !int.TryParse(p[5], out keep) || !int.TryParse(p[6], out alpha)
                || !Num(p[7], out size) || !Num(p[8], out pad) || !Num(p[9], out iv)) return;
            var n = new Snap { Id = id, Idx = idx, Ct = ct, Align = al, Keep = keep == 1, Alpha = (byte)Math.Max(0, Math.Min(255, alpha)), Size = (float)size, Pad = (float)pad, Interval = (float)iv };
            if (!ColParse(p[10], out n.Fg) || !ColParse(p[11], out n.Bg) || !ColParse(p[12], out n.Fc) || !ColParse(p[13], out n.Bc)) return;
            n.Font = Unesc(p[14]); n.Script = Unesc(p[15]); n.Text = Unesc(p[17]);
            if (p[16] != "") foreach (var im in p[16].Split(';')) n.Images.Add(Unesc(im));
            snaps[SnapKey(id, idx)] = n;
        }
    }
}

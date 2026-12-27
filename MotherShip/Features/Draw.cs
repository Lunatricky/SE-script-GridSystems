using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        int lcdSurface;

        readonly List<IMyTextSurface> lcds = new List<IMyTextSurface>();

        double lastLcd = -99;
        bool lcdDirty = true;
        string lcdSig = "";


        // ---------- LCD sprites (Fire Control text surfaces) ----------
        void CollectLcds()
        {
            lcds.Clear();
            if (fc == null) return;
            var blocks = new List<IMyTerminalBlock>();
            fc.GetBlocks(blocks);
            foreach (var b in blocks)
            {
                if (lcdTag != "" && !b.CustomName.Contains(lcdTag)) continue;
                var p = b as IMyTextPanel;
                if (p != null) { lcds.Add(p); continue; }
                var sp = b as IMyTextSurfaceProvider;
                if (sp != null && sp.SurfaceCount > 0) lcds.Add(sp.GetSurface(Math.Max(0, Math.Min(lcdSurface, sp.SurfaceCount - 1))));
            }
        }


        void DrawLcds(int ready)
        {
            string sig = ready + "/" + gstate.Count + "|" + queue + "|" + fireOn + "|" + spread + "|" + salvoCount + "|" + waveLaunched + "|" + waveGo + "|" + waveWaitMore + "|" + WaveReported() + "|" + paintLine;
            foreach (var kv in gstate) sig += "|" + kv.Key + kv.Value + (greason.ContainsKey(kv.Key) ? greason[kv.Key] : "");
            if (!lcdDirty && t - lastLcd < 1 && sig == lcdSig) return;
            lcdDirty = false; lastLcd = t; lcdSig = sig;
            CollectLcds();
            if (lcds.Count == 0) return;
            var rows = new List<MyTuple<int, string, string, Color>>();
            foreach (var kv in gstate)
            {
                string d = SlotState(kv.Key);
                string st = d, why = "";
                int sp = d.IndexOf(' ');
                if (sp > 0) { st = d.Substring(0, sp); why = d.Substring(sp + 1); }
                rows.Add(new MyTuple<int, string, string, Color>(kv.Key, st, why, StateColor(st)));
            }
            rows.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            int total = rows.Count, maxPages = 1;
            foreach (var surf in lcds)
            {
                surf.ContentType = ContentType.SCRIPT;
                surf.Script = "";
                surf.ScriptBackgroundColor = new Color(0, 0, 0);
                Vector2 tex = surf.TextureSize, area = surf.SurfaceSize;
                if (area.X < 1f || area.Y < 1f) area = tex;
                if (tex.X < 1f || tex.Y < 1f) tex = area;
                Vector2 view = (tex - area) * 0.5f;
                float pad = Math.Max(4f, Math.Min(area.X, area.Y) * 0.03f);
                int cols = area.X >= area.Y * 1.2f ? 2 : 1;
                string head = "MSL  " + ready + "/" + total + " ready" + (queue > 0 ? "  Q" + queue : "")
                    + "  Fire " + (fireOn ? "ON" : "OFF") + "  " + WaveLabel()
                    + (paintLine != "" ? "  " + paintLine : (hasTgt ? "  Tgt " + Vector3D.Distance(Me.GetPosition(), tgt).ToString("0") + " m" : ""));
                float headMaxH = Math.Min(area.Y * 0.12f, 36f);
                float headSc = FitText(surf, head, "Debug", area.X - pad * 2f, headMaxH, 1.2f);
                Vector2 headSz = Measure(surf, head, "Debug", headSc);
                float headerH = pad * 0.5f + headSz.Y + pad * 0.6f;
                float body = Math.Max(8f, area.Y - headerH - pad);
                float stride = Math.Max(36f, Math.Min(body * 0.2f, 88f));
                int rowsFit = total == 0 ? 1 : Math.Max(1, (int)((body + pad) / (stride + pad)));
                int perPage = Math.Max(1, cols * rowsFit);
                int pages = Math.Max(1, total == 0 ? 1 : (total + perPage - 1) / perPage);
                if (pages > maxPages) maxPages = pages;
                if (lcdPage >= pages) lcdPage = 0;
                if (pages > 1) head += "  p" + (lcdPage + 1) + "/" + pages;
                headSc = FitText(surf, head, "Debug", area.X - pad * 2f, headMaxH, 1.2f);
                headSz = Measure(surf, head, "Debug", headSc);
                headerH = pad * 0.5f + headSz.Y + pad * 0.6f;
                body = Math.Max(8f, area.Y - headerH - pad);
                using (var frame = surf.DrawFrame())
                {
                    frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", view + area * 0.5f, area, Color.Black));
                    frame.Add(new MySprite(SpriteType.TEXT, head, view + new Vector2(pad, pad * 0.5f), new Vector2(area.X - pad * 2f, headSz.Y), Color.White, "Debug", TextAlignment.LEFT, headSc));
                    if (total == 0)
                    {
                        string empty = "No missiles found";
                        string hint = "Add groups named '" + grpTag + " N'";
                        float eSc = FitText(surf, empty, "Debug", area.X - pad * 2f, body * 0.35f, 1.4f);
                        Vector2 eSz = Measure(surf, empty, "Debug", eSc);
                        float hSc = FitText(surf, hint, "Debug", area.X - pad * 2f, body * 0.28f, 1.1f);
                        Vector2 hSz = Measure(surf, hint, "Debug", hSc);
                        float y = view.Y + headerH + Math.Max(0f, (body - eSz.Y - hSz.Y - pad) * 0.35f);
                        float ex = view.X + (area.X - eSz.X) * 0.5f;
                        float hx = view.X + (area.X - hSz.X) * 0.5f;
                        frame.Add(new MySprite(SpriteType.TEXT, empty, new Vector2(ex, y), new Vector2(eSz.X, eSz.Y), Color.White, "Debug", TextAlignment.LEFT, eSc));
                        frame.Add(new MySprite(SpriteType.TEXT, hint, new Vector2(hx, y + eSz.Y + pad * 0.6f), new Vector2(hSz.X, hSz.Y), new Color(180, 180, 190), "Debug", TextAlignment.LEFT, hSc));
                    }
                    else
                    {
                        int start = lcdPage * perPage;
                        float tileW = (area.X - pad * (cols + 1)) / cols;
                        float tileH = (body - pad * (rowsFit - 1)) / rowsFit;
                        if (tileW < 8f) tileW = 8f;
                        if (tileH < 8f) tileH = 8f;
                        for (int i = 0; i < perPage && start + i < total; i++)
                        {
                            var r = rows[start + i];
                            int c = i % cols, row = i / cols;
                            Vector2 tl = view + new Vector2(pad + c * (tileW + pad), headerH + row * (tileH + pad));
                            frame.Add(new MySprite(SpriteType.CLIP_RECT, null, tl, new Vector2(tileW, tileH)));
                            frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", tl + new Vector2(tileW * 0.5f, tileH * 0.5f), new Vector2(tileW, tileH), new Color(20, 20, 24)));
                            float barW = Math.Max(6f, Math.Min(tileW * 0.08f, tileH * 0.28f));
                            float inn = Math.Max(3f, tileH * 0.08f);
                            frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", tl + new Vector2(inn + barW * 0.5f, tileH * 0.5f), new Vector2(barW, tileH - inn * 2f), r.Item4));
                            string title = "#" + r.Item1 + "  " + r.Item2;
                            string det = r.Item3;
                            if (det.Length > 28) det = det.Substring(0, 28);
                            float textW = Math.Max(8f, tileW - barW - inn * 3f);
                            bool two = det != "";
                            float tMaxH = two ? (tileH - inn * 3f) * 0.55f : tileH - inn * 2f;
                            float tSc = FitText(surf, title, "Debug", textW, tMaxH, 1.3f);
                            Vector2 tSz = Measure(surf, title, "Debug", tSc);
                            Vector2 tPos = tl + new Vector2(inn * 2f + barW, inn);
                            frame.Add(new MySprite(SpriteType.TEXT, title, tPos, new Vector2(textW, tSz.Y), Color.White, "Debug", TextAlignment.LEFT, tSc));
                            if (two)
                            {
                                float dMaxH = Math.Max(8f, tileH - inn * 3f - tSz.Y);
                                float dSc = FitText(surf, det, "Debug", textW, dMaxH, 1.1f);
                                frame.Add(new MySprite(SpriteType.TEXT, det, tPos + new Vector2(0f, tSz.Y + inn * 0.4f), new Vector2(textW, dMaxH), new Color(180, 180, 190), "Debug", TextAlignment.LEFT, dSc));
                            }
                            frame.Add(new MySprite(SpriteType.CLIP_RECT));
                        }
                    }
                }
            }
            if (maxPages > 1 && (int)(t / 5) != (int)((t - Runtime.TimeSinceLastRun.TotalSeconds) / 5)) lcdPage = (lcdPage + 1) % maxPages;
        }


        static Vector2 Measure(IMyTextSurface s, string text, string font, float scale)
        {
            Vector2 m = s.MeasureStringInPixels(text, font, scale);
            if (m.X < 0.1f) m.X = (text.Length <= 0 ? 1 : text.Length) * 16f * scale;
            if (m.Y < 0.1f) m.Y = 28.8f * scale;
            return m;
        }


        static float FitText(IMyTextSurface s, string text, string font, float maxW, float maxH, float cap)
        {
            if (text == "" || maxW < 1f || maxH < 1f) return 0.2f;
            Vector2 m = Measure(s, text, font, 1f);
            float sc = cap;
            if (m.X > 0f) sc = Math.Min(sc, maxW / m.X);
            if (m.Y > 0f) sc = Math.Min(sc, maxH / m.Y);
            return Math.Max(0.15f, sc);
        }


        static Color StateColor(string st)
        {
            if (st == "Ready") return new Color(40, 180, 70);
            if (st == "Fueling") return new Color(220, 180, 40);
            if (st == "Printing" || st == "Reloading") return new Color(80, 140, 220);
            if (st == "NotSetup") return new Color(200, 80, 60);
            if (st == "Launched" || st == "Fired") return new Color(80, 200, 220);
            if (st == "Unknown" || st == "Off") return new Color(90, 90, 90);
            return new Color(140, 140, 140);
        }
    }
}

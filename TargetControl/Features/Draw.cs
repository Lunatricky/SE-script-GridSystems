using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame;
using VRage.Game;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        const float LineHeight = 28.8f, MinScale = 0.35f;
        const int MinRows = 7, MaxRows = 10;
        readonly List<MySprite> sprites = new List<MySprite>();
        readonly List<Row> idleRows = new List<Row>();

        // Info surfaces always show the target list + tally (every 10 ticks).
        // While the menu is open it draws on dedicated menu LCDs and on the borrowed cockpit surfaces; closed, dedicated
        // menu LCDs show the same info + a hint and the borrowed surfaces are already restored.
        void Draw()
        {
            IMyTextSurface mark = menuOpen && markIdx >= 0 ? SurfAt(markId, markIdx) : null;
            bool drawInfo = surfacesDirty || scanTick == 0;
            surfacesDirty = false;
            if (menuOpen)
            {
                BuildRows();
                for (int i = 0; i < menuSurfaces.Count; i++)
                    DrawSurface(menuSurfaces[i], rows, cursor);
                for (int i = 0; i < transientMenu.Count; i++)
                    DrawSurface(transientMenu[i], rows, cursor);
                if (mark != null && !transientMenu.Contains(mark) && !menuSurfaces.Contains(mark)) DrawMark(mark);
            }
            if (!drawInfo) return;
            BuildIdle();
            for (int i = 0; i < infoSurfaces.Count; i++)
            {
                var s = infoSurfaces[i];
                if (menuOpen && (menuSurfaces.Contains(s) || transientMenu.Contains(s) || s == mark)) continue;
                DrawSurface(s, idleRows, -1);
            }
            if (!menuOpen)
            {
                for (int i = 0; i < menuSurfaces.Count; i++)
                {
                    if (infoSurfaces.Contains(menuSurfaces[i])) continue;
                    DrawSurface(menuSurfaces[i], idleRows, -1);
                }
            }
        }

        void BuildIdle()
        {
            idleRows.Clear();
            listBuf.Clear();
            SortTargets(listBuf);
            idleRows.Add(new Row { Kind = Kind.Title, Text = "TARGETS " + listBuf.Count + "   Hits " + hits + " / " + launches });
            foreach (var g in listBuf) idleRows.Add(new Row { Kind = Kind.Info, Text = TargetLine(g) });
            if (listBuf.Count == 0) idleRows.Add(new Row { Kind = Kind.Info, Text = "No targets" });
            idleRows.Add(new Row { Kind = Kind.Info, Text = "Run 'menu' in a cockpit to open" });
            if (msg != "") idleRows.Add(new Row { Kind = Kind.Info, Text = msg });
        }


        void DrawSurface(IMyTextSurface panel, List<Row> list, int sel)
        {
            panel.ContentType = ContentType.SCRIPT;
            panel.Script = "";
            sprites.Clear();
            Vector2 area = panel.SurfaceSize, tex = panel.TextureSize;
            if (area.X < 1f || area.Y < 1f) area = tex;
            if (tex.X < 1f || tex.Y < 1f) tex = area;
            sprites.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", tex * 0.5f, tex * 2f, Color.White));
            float ox = (tex.X - area.X) * 0.5f, oy = (tex.Y - area.Y) * 0.5f;
            sprites.Add(new MySprite(SpriteType.CLIP_RECT, null, new Vector2(ox, oy), area));
            float pad = Clamp(Math.Min(area.X, area.Y) * 0.01f, 2f, 6f), textPad = pad * 1.5f;

            int pitchRows = Math.Max(MinRows, Math.Min(MaxRows, list.Count));
            float rowPitch = area.Y / pitchRows, barH = rowPitch - pad;
            if (barH < 4f) barH = rowPitch * 0.85f;
            float scale = Math.Min(1.3f, barH * 0.7f / LineHeight);
            if (barH > scale * LineHeight / 0.7f) { barH = scale * LineHeight / 0.7f; rowPitch = barH + pad; }
            int fit = Math.Max(1, (int)(area.Y / rowPitch + 0.01f));
            int shown = Math.Min(list.Count, fit);

            int winStart = 1;
            if (list.Count > shown && shown >= 3)
            {
                int middle = shown - 1, s = sel < 1 ? 1 : sel;
                winStart = s - middle / 2;
                int maxStart = list.Count - middle;
                if (winStart > maxStart) winStart = maxStart;
                if (winStart < 1) winStart = 1;
            }
            float barX = ox + pad, barW = Math.Max(1f, area.X - 2f * pad);
            for (int i = 0; i < shown; i++)
            {
                int src = i == 0 || list.Count <= shown ? i : winStart + i - 1;
                if (src >= list.Count) break;
                var r = list[src];
                float cy = oy + i * rowPitch + rowPitch * 0.5f;
                Color bg = src == sel ? Selected(Color.Black) : Color.Black;
                if (r.Kind == Kind.Title) bg = new Color(30, 30, 30);
                sprites.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", new Vector2(barX + barW * 0.5f, cy), new Vector2(barW, barH), bg));
                float textMax = Math.Max(1f, barW - 2f * textPad);
                float sc = scale;
                Vector2 m = panel.MeasureStringInPixels(r.Text, "Debug", sc);
                if (m.X > textMax && m.X > 0.1f) sc = Math.Max(MinScale, sc * textMax / m.X);
                float lineH = sc * LineHeight, top = cy - barH * 0.5f;
                float textY = top + Math.Max(0f, barH - lineH) * 0.22f;
                sprites.Add(new MySprite(SpriteType.TEXT, r.Text, new Vector2(barX + textPad, textY), null, Color.White, "Debug", TextAlignment.LEFT, sc));
            }
            sprites.Add(new MySprite(SpriteType.CLIP_RECT));
            using (var frame = panel.DrawFrame())
                foreach (var sp in sprites) frame.Add(sp);
        }

        static Color Selected(Color c) { return c.R < 10 && c.G < 10 && c.B < 10 ? Color.Lighten(c, 0.2) : Color.Darken(c, 0.2); }
        static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }

        // ---- labels (explicit maps, no enum.ToString) ----
        string TargetLine(Target g)
        {
            return DispName(g) + "  " + Dist(g.Dist) + "  " + g.Vel.Length().ToString("0") + "m/s  " + SourceNames(g.Sources) + "  " + Age(g) + (g.Station ? "  STN" : "");
        }
        static string DispName(Target g)
        {
            string n = g.Name ?? "";
            if (n == "") n = TypeName(g.Type);
            return n.Length > 22 ? n.Substring(0, 21) + ".." : n;
        }
        static string CountText(int n) { return n == 0 ? "all" : n.ToString(); }
        static string Dist(double d) { return d >= 1000 ? (d / 1000).ToString("0.00") + "km" : d.ToString("0") + "m"; }
        string Age(Target g) { double a = t - g.LastSeen; return a < 60 ? a.ToString("0") + "s" : (a / 60).ToString("0") + "m"; }
        static string TypeName(MyDetectedEntityType t)
        {
            if (t == MyDetectedEntityType.SmallGrid) return "small grid";
            if (t == MyDetectedEntityType.LargeGrid) return "large grid";
            return "grid";
        }
        static string RelName(MyRelationsBetweenPlayerAndBlock r)
        {
            if (r == MyRelationsBetweenPlayerAndBlock.Enemies) return "enemy";
            if (r == MyRelationsBetweenPlayerAndBlock.Neutral) return "neutral";
            if (r == MyRelationsBetweenPlayerAndBlock.NoOwnership) return "unowned";
            if (r == MyRelationsBetweenPlayerAndBlock.Owner) return "owner";
            if (r == MyRelationsBetweenPlayerAndBlock.FactionShare) return "faction";
            if (r == MyRelationsBetweenPlayerAndBlock.Friends) return "friend";
            return "?";
        }
        static string SourceNames(int s)
        {
            string r = "";
            if ((s & SrcTurret) != 0) r += "Turret";
            if ((s & SrcCtc) != 0) r += (r == "" ? "" : "+") + "CTC";
            if ((s & SrcSensor) != 0) r += (r == "" ? "" : "+") + "Sensor";
            if ((s & SrcScan) != 0) r += (r == "" ? "" : "+") + "Scan";
            if ((s & SrcFlightAi) != 0) r += (r == "" ? "" : "+") + "FlightAI";
            return r;
        }
    }
}

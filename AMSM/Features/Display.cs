using System;
using System.Text;
using Sandbox.ModAPI.Ingame;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        readonly StringBuilder _sb = new StringBuilder(1024);
        readonly StringBuilder _sb2 = new StringBuilder(256);
        string _lastText = "";
        string _lastQuota = "";
        int _spriteBucket = -1;
        bool _displayDirty = true;

        void UpdateDisplay()
        {
            UpdateJobReadout();
            string text = _menuOpen ? BuildMenuText() : BuildInfoText();
            Echo(text);
            bool textChanged = text != _lastText;
            bool flush = !_cfg.TextPanels && (_tick / 180) != _spriteBucket;
            string quota = BuildQuotaText();
            bool quotaChanged = quota != _lastQuota;
            if (!textChanged && !flush && !quotaChanged) return;
            if (textChanged || flush)
            {
                _lastText = text;
                if (_menuOpen) PaintMenu(text, flush);
                else PaintInfo(text, flush);
                if (!_cfg.TextPanels)
                    _spriteBucket = _tick / 180;
            }
            if (quotaChanged)
            {
                _lastQuota = quota;
                PaintQuota(quota);
            }
        }

        string BuildInfoText()
        {
            _sb.Clear();
            if (_warnLevel == 2)
            {
                _sb.Ap("!!! COLLISION DANGER !!!\n  ");
                AppendWarn(_sb);
            }
            else if (_warnLevel == 1)
            {
                _sb.Ap("! COLLISION CAUTION !\n  ");
                AppendWarn(_sb);
            }

            _sb.Ap("=== AMSM (Mining Mother) ===\n");
            if (_cfg.BadCustomData)
                _sb.Ap("WARN: Bad custom data (using last good)\n");
            if (_alert != MotherAlert.None)
                _sb.Ap("ALERT: ").Ap(MotherLabels.AlertLabel(_alert)).Ap('\n');
            if (_blocks.Connectors.Cnt() == 0)
                _sb.Ap("WARN: NO JOB DOCK (set one on Connectors menu)\n");
            if (_motherCargoFull)
                _sb.Ap("WARN: MOTHER CARGO FULL\n");
            if (MotherTooClose())
                _sb.Ap("WARN: MOTHER TOO CLOSE (move mother away from mining area)\n");
            AppendHelp(_sb);

            if (_lidar.HasTarget)
                _sb.Ap("Surface Dist: ").Ap(_lidar.SurfaceDistance.ToString("0.0")).Ap(" m (").Ap(_lidar.HitLabel).Ap(")\n");
            else
                _sb.Ap("Surface Dist: -- (run: scan)\n");

            if (_jobOreMask != 0)
            {
                _sb.Ap("Ores:");
                for (int i = 0; i < AmsProtocol.OreCount; i++)
                {
                    if ((_jobOreMask & (1 << i)) == 0) continue;
                    _sb.Ap(' ').Ap(AmsProtocol.OreName(i));
                }
                _sb.Ap('\n');
            }
            if (_jobPct >= 0)
                _sb.Ap("Job ").Ap(JobPctText()).Ap('\n');

            _sb.Ap("Last: ").Ap(_lastAction).Ap('\n');
            if (_emergency)
                _sb.Ap("Emergency docks: on\n");
            if (_plan.Active)
            {
                _sb.Ap("Job #").Ap(_plan.JobId)
                   .Ap(" dug ").Ap(_plan.VisitedCount)
                   .Ap(" open ").Ap(_plan.OpenCount)
                   .Ap(ShareConnectors() ? " dock:shared\n" : " dock:keep\n");
                _sb.Ap("Spacing ").Ap(_plan.SpacingX.ToString("0.0#")).Ap("x").Ap(PlanRowPitch().ToString("0.0#"))
                   .Ap("m gap H").Ap(_plan.GapX.ToString("+0.0#;-0.0#;0")).Ap(" V").Ap(_plan.GapY.ToString("+0.0#;-0.0#;0")).Ap('\n');
            }
            else if (_jobClosing)
                _sb.Ap("Job: finishing\n");

            _sb.Ap("--- Workers (").Ap(_registry.Workers.Cnt()).Ap(") ---\n");
            if (_registry.Workers.Cnt() == 0)
            {
                _sb.Ap("  None registered yet\n");
            }
            else
            {
                for (int i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    WorkerEntry w = _registry.Workers[i];
                    _sb.Ap("  ").Ap(w.Name)
                       .Ap(" [").Ap(AmsProtocol.StateCodeLabel(w.StateCode)).Ap("]");
                    if (w.RtbCode != 0)
                        _sb.Ap(" (").Ap(AmsProtocol.RtbCodeLabel(w.RtbCode)).Ap(")");
                    if (w.HeadExcluded) _sb.Ap(" held");
                    if (w.HoverCommanded) _sb.Ap(" hover");
                    _sb.Ap("\n    S#").Ap(w.ShaftIdx)
                       .Ap(" D:").Ap(w.DepthM.ToString("0")).Ap("m")
                       .Ap(" Ore:").Ap(w.DrillPct).Ap("%")
                       .Ap(" Bat:").Ap(w.BattPct).Ap("%");
                    if (w.H2Pct >= 0)
                        _sb.Ap(" H2:").Ap(w.H2Pct).Ap("%");
                    _sb.Ap("\n    ").Ap(WorkerPlace(w)).Ap('\n');
                }
            }
            return _sb.ToString();
        }

        void AppendWarn(StringBuilder sb)
        {
            sb.Ap(_warnWorkerName)
              .Ap(' ').Ap(_warnDist.ToString("0")).Ap("m (Stop ")
              .Ap(_warnStopDist.ToString("0")).Ap("m, ")
              .Ap(_warnCloseSpeed.ToString("0.0")).Ap("m/s)\n");
        }

        string JobLine()
        {
            _sb2.Clear();
            if (_plan.Active)
            {
                _sb2.Ap("#").Ap(_plan.JobId)
                    .Ap(" dug ").Ap(_plan.VisitedCount)
                    .Ap(" open ").Ap(_plan.OpenCount)
                    .Ap(ShareConnectors() ? " shared" : " keep");
            }
            else if (_jobClosing)
                _sb2.Ap("Finishing");
            else
                _sb2.Ap("Idle");
            _sb2.Ap("  ").Ap(_registry.Workers.Cnt()).Ap(" miners");
            return _sb2.ToString();
        }

        string SurfaceLine()
        {
            _sb2.Clear();
            if (_lidar.HasTarget)
                _sb2.Ap(_lidar.SurfaceDistance.ToString("0.0")).Ap(" m ").Ap(_lidar.HitLabel);
            else
                _sb2.Ap("--  run scan");
            return _sb2.ToString();
        }

        string OreLine()
        {
            _sb2.Clear();
            bool any = false;
            for (int i = 0; i < AmsProtocol.OreCount; i++)
            {
                if ((_jobOreMask & (1 << i)) == 0) continue;
                if (any) _sb2.Ap(' ');
                _sb2.Ap(AmsProtocol.OreName(i));
                any = true;
            }
            if (!any) _sb2.Ap("--");
            return _sb2.ToString();
        }

        string JobPctText()
        {
            int pct = (int)Math.Floor(_jobPct);
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;
            _sb2.Clear();
            if (_jobLimit >= 0)
                _sb2.Ap(AmsProtocol.OreName(_jobLimit)).Ap(' ');
            _sb2.Ap(pct).Ap("%  theo. ETA ").Ap(_jobEta);
            return _sb2.ToString();
        }

        // Active job: mother's tight hull box (half extents + largest worker radius + 2 m) reaches the hit,
        // the standoff entry plane, or within worker radius + 4 m in front of the hit.
        bool MotherTooClose()
        {
            if (!_plan.Active || !_plan.HasFrame) return false;
            Vector3D c, half;
            double rad, wr = 5.0;
            _blocks.ComputeMotherBounds(Me.CubeGrid, out c, out half, out rad);
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                double r = w.ReportedRadius > 0.5 ? w.ReportedRadius : w.MinerRadius;
                if (r > wr) wr = r;
            }
            Vector3D h = half + new Vector3D(wr + 2.0);
            MatrixD wm = Me.CubeGrid.Wm();
            for (int k = 0; k < 3; k++)
            {
                Vector3D d = (k == 0 ? _plan.Origin : _plan.Origin - _plan.DigDir * (k == 1 ? _plan.SafeStandoff : wr + 4.0)) - c;
                if (Mx.Abs(Mx.Dot(d, wm.Right)) <= h.X && Mx.Abs(Mx.Dot(d, wm.Up)) <= h.Y && Mx.Abs(Mx.Dot(d, wm.Forward)) <= h.Z)
                    return true;
            }
            return false;
        }

        string AlertLine()
        {
            _sb2.Clear();
            bool any = false;
            if (_warnLevel > 0)
            {
                _sb2.Ap(_warnLevel == 2 ? "COLLISION " : "CAUTION ");
                _sb2.Ap(_warnWorkerName).Ap(' ').Ap(_warnDist.ToString("0")).Ap('m');
                any = true;
            }
            if (_cfg.BadCustomData)
            {
                if (any) _sb2.Ap(" | ");
                _sb2.Ap("Bad custom data");
                any = true;
            }
            if (_alert != MotherAlert.None)
            {
                if (any) _sb2.Ap(" | ");
                _sb2.Ap(MotherLabels.AlertLabel(_alert));
                any = true;
            }
            if (_blocks.Connectors.Cnt() == 0)
            {
                if (any) _sb2.Ap(" | ");
                _sb2.Ap("NO JOB DOCK");
                any = true;
            }
            if (_motherCargoFull)
            {
                if (any) _sb2.Ap(" | ");
                _sb2.Ap("MOTHER CARGO FULL");
                any = true;
            }
            if (MotherTooClose())
            {
                if (any) _sb2.Ap(" | ");
                _sb2.Ap("MOTHER TOO CLOSE");
                any = true;
            }
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!AmsProtocol.IsHelp(w.StateCode, w.RtbCode)) continue;
                if (any) _sb2.Ap(" | ");
                _sb2.Ap("HELP ").Ap(w.Name).Ap(" STUCK");
                any = true;
            }
            return _sb2.ToString();
        }

        bool AnyHelp()
        {
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
                if (AmsProtocol.IsHelp(_registry.Workers[i].StateCode, _registry.Workers[i].RtbCode)) return true;
            return false;
        }

        // Stuck workers calling for help, with a GPS to their last reported position.
        void AppendHelp(StringBuilder sb)
        {
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!AmsProtocol.IsHelp(w.StateCode, w.RtbCode)) continue;
                sb.Ap("HELP: ").Ap(w.Name).Ap(" STUCK");
                if (w.HasTelemetry)
                    sb.Ap(" GPS:").Ap(w.Name.Replace(':', ' ')).Ap(" STUCK:").Ap(AmsProtocol.FmtD(Math.Round(w.Pos.X, 1))).Ap(':')
                      .Ap(AmsProtocol.FmtD(Math.Round(w.Pos.Y, 1))).Ap(':').Ap(AmsProtocol.FmtD(Math.Round(w.Pos.Z, 1))).Ap(':');
                sb.Ap("\n  (dock / recall / stop / skip clears)\n");
            }
        }

        string WorkerStateLine(WorkerEntry w)
        {
            _sb2.Clear();
            _sb2.Ap(AmsProtocol.StateCodeLabel(w.StateCode));
            if (w.RtbCode != 0)
                _sb2.Ap(' ').Ap(AmsProtocol.RtbCodeLabel(w.RtbCode));
            if (w.HeadExcluded) _sb2.Ap(" held");
            if (w.HoverCommanded) _sb2.Ap(" hover");
            return _sb2.ToString();
        }

        string WorkerStatLine(WorkerEntry w)
        {
            _sb2.Clear();
            _sb2.Ap("S#").Ap(w.ShaftIdx)
                .Ap(" D").Ap(w.DepthM.ToString("0"))
                .Ap(" Ore").Ap(w.DrillPct)
                .Ap("% Bat").Ap(w.BattPct).Ap('%');
            if (w.H2Pct >= 0)
                _sb2.Ap(" H2").Ap(w.H2Pct).Ap('%');
            return _sb2.ToString();
        }

        string WorkerPlace(WorkerEntry w)
        {
            _sb2.Clear();
            if (w == null || !w.HasTelemetry)
            {
                _sb2.Ap("no pos");
                return _sb2.ToString();
            }
            IMyShipController c = _blocks.Controller;
            bool haveCtrl = c != null && !c.Cls();
            Vector3D origin = haveCtrl ? c.Pos() : Me.Pos();
            Vector3D delta = w.Pos - origin;
            double dist = delta.Length();
            if (dist >= 10000) _sb2.Ap((dist / 1000.0).ToString("0")).Ap("km");
            else if (dist >= 1000) _sb2.Ap((dist / 1000.0).ToString("0.00")).Ap("km");
            else _sb2.Ap(dist.ToString("0")).Ap('m');
            if (haveCtrl && dist > 1.0)
            {
                double fwd = Mx.Dot(delta, c.Wm().Forward);
                double right = Mx.Dot(delta, c.Wm().Right);
                double deg = Math.Atan2(right, fwd) * (180.0 / Math.PI);
                _sb2.Ap(deg < 0 ? " L" : " R").Ap(Mx.Abs(deg).ToString("0"));
            }
            double age = (_tick - w.TelemetryTick) / 60.0;
            if (age < 0) age = 0;
            _sb2.Ap(' ').Ap(age.ToString("0")).Ap('s');
            if (haveCtrl && w.Vel.Lsq() > 1.0)
            {
                double fd = Mx.Dot(w.Vel, c.Wm().Forward);
                double rd = Mx.Dot(w.Vel, c.Wm().Right);
                double hdg = Math.Atan2(rd, fd) * (180.0 / Math.PI);
                _sb2.Ap(" hdg ").Ap(hdg < 0 ? "L" : "R").Ap(Mx.Abs(hdg).ToString("0"));
            }
            return _sb2.ToString();
        }

        void PaintInfo(string text, bool flush)
        {
            if (Me.SurfaceCount > 0)
                PaintOne(Me.GetSurface(0), text, flush);
            for (int i = 0; i < _blocks.Lcds.Cnt(); i++)
            {
                IMyTextPanel lcd = _blocks.Lcds[i];
                if (lcd != null && !lcd.Cls())
                    PaintOne(lcd, text, flush);
            }
        }

        void PaintMenu(string text, bool flush)
        {
            PaintInfo(text, flush);
            if (_menuSurf < 0 || _menuSeatId == 0) return;
            IMyTerminalBlock block = GridTerminalSystem.GetBlockWithId(_menuSeatId);
            IMyTextSurfaceProvider sp = block as IMyTextSurfaceProvider;
            if (sp == null || _menuSurf < 0 || _menuSurf >= sp.SurfaceCount) return;
            PaintOne(sp.GetSurface(_menuSurf), text, flush);
        }

        void PaintOne(IMyTextSurface surf, string text, bool flush)
        {
            if (surf == null) return;
            if (_cfg.TextPanels)
            {
                if (surf.ContentType != ContentType.TEXT_AND_IMAGE)
                    surf.ContentType = ContentType.TEXT_AND_IMAGE;
                if (surf.Alignment != TextAlignment.LEFT)
                    surf.Alignment = TextAlignment.LEFT;
                surf.WriteText(text);
                return;
            }
            if (_menuOpen) DrawMenuSprites(surf, flush);
            else DrawInfoSprites(surf, flush);
        }

        void PaintQuota(string text)
        {
            for (int i = 0; i < _blocks.QuotaLcds.Cnt(); i++)
            {
                IMyTextPanel lcd = _blocks.QuotaLcds[i];
                if (lcd == null || lcd.Cls()) continue;
                if (lcd.ContentType != ContentType.TEXT_AND_IMAGE)
                    lcd.ContentType = ContentType.TEXT_AND_IMAGE;
                if (lcd.Alignment != TextAlignment.LEFT)
                    lcd.Alignment = TextAlignment.LEFT;
                lcd.WriteText(text);
            }
        }

        void DrawInfoSprites(IMyTextSurface surf, bool flush)
        {
            BeginScript(surf);
            Vector2 view;
            Vector2 area;
            Viewport(surf, out view, out area);
            float pad = Mx.Max(4f, Mx.Min(area.X, area.Y) * 0.02f);
            bool alert = _warnLevel > 0 || _cfg.BadCustomData || _alert != MotherAlert.None || _blocks.Connectors.Cnt() == 0 || _motherCargoFull || MotherTooClose() || AnyHelp();
            int cards = 2;
            if (_jobPct >= 0) cards++;
            if (alert) cards++;
            int cols = 1;
            if (area.X > area.Y * 1.6f) cols = 4;
            else if (area.X >= area.Y * 0.9f) cols = 2;
            if (cols > cards) cols = cards;
            int cRows = (cards + cols - 1) / cols;
            float topH = area.Y * (_registry.Workers.Cnt() == 0 ? 0.62f : 0.40f);
            float minTop = cRows * 36f + pad * (cRows + 1f);
            if (topH < minTop) topH = minTop;
            if (topH > area.Y * 0.72f) topH = area.Y * 0.72f;
            float tileW = (area.X - pad * (cols + 1f)) / cols;
            float tileH = (topH - pad * (cRows + 1f)) / cRows;
            if (tileW < 8f) tileW = 8f;
            if (tileH < 8f) tileH = 8f;

            string act = _lastAction ?? "";
            string job = JobLine();
            string surfLine = SurfaceLine();
            string ores = _jobOreMask != 0 ? OreLine() : "";
            string pct = _jobPct >= 0 ? JobPctText() : "";
            string alertText = alert ? AlertLine() : "";

            MySpriteDrawFrame frame = surf.DrawFrame();
            try
            {
                if (flush)
                    frame.Add(new MySprite());
                frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", view + area * 0.5f, area, Color.Black));
                int idx = 0;
                DrawAt(ref frame, surf, view, pad, cols, tileW, tileH, idx, Mx.Col(70, 140, 200), "AMSM", act, job, "");
                idx++;
                DrawAt(ref frame, surf, view, pad, cols, tileW, tileH, idx, Mx.Col(70, 140, 200), "Surface", surfLine, ores, "");
                idx++;
                if (_jobPct >= 0)
                {
                    DrawAt(ref frame, surf, view, pad, cols, tileW, tileH, idx, Mx.Col(50, 180, 90), "Quota", pct, "", "");
                    idx++;
                }
                if (alert)
                {
                    Color bar = _warnLevel == 2 ? Mx.Col(200, 60, 50) : Mx.Col(220, 140, 40);
                    DrawAt(ref frame, surf, view, pad, cols, tileW, tileH, idx, bar, "Alert", alertText, "", "");
                }
                DrawWorkers(ref frame, surf, view, area, pad, topH);
            }
            finally
            {
                frame.Dispose();
            }
        }

        void DrawWorkers(ref MySpriteDrawFrame frame, IMyTextSurface surf, Vector2 view, Vector2 area, float pad, float topH)
        {
            int n = _registry.Workers.Cnt();
            float bodyTop = topH;
            float bodyH = area.Y - topH;
            if (bodyH < 28f) bodyH = 28f;
            if (n == 0)
            {
                DrawCard(ref frame, surf, view + Mx.V2(pad, bodyTop + pad), area.X - pad * 2f, Mx.Max(28f, bodyH - pad * 2f), Mx.Col(120, 120, 120), "Workers", "None registered yet", "", "");
                return;
            }
            int cols = 1;
            if (area.X > area.Y * 1.6f) cols = 4;
            else if (area.X >= area.Y * 0.9f) cols = 2;
            if (cols > n) cols = n;
            float minH = 48f;
            int rowsFit = (int)((bodyH - pad) / (minH + pad));
            if (rowsFit < 1) rowsFit = 1;
            int fit = cols * rowsFit;
            if (fit > n) fit = n;
            int pages = (n + fit - 1) / fit;
            if (pages < 1) pages = 1;
            string pageLabel = "";
            if (pages > 1)
            {
                bodyTop += 18f;
                bodyH -= 18f;
                if (bodyH < 28f) bodyH = 28f;
                rowsFit = (int)((bodyH - pad) / (minH + pad));
                if (rowsFit < 1) rowsFit = 1;
                fit = cols * rowsFit;
                if (fit > n) fit = n;
                if (fit < 1) fit = 1;
                pages = (n + fit - 1) / fit;
                if (pages < 1) pages = 1;
                _sb2.Clear();
                _sb2.Ap("Miners ").Ap(((_tick / 300) % pages) + 1).Ap('/').Ap(pages);
                pageLabel = _sb2.ToString();
            }
            int page = pages <= 1 ? 0 : (int)((_tick / 300) % pages);
            int start = page * fit;
            if (start >= n) start = 0;
            int shown = n - start;
            if (shown > fit) shown = fit;
            int rows = (shown + cols - 1) / cols;
            if (rows < 1) rows = 1;
            float tileW = (area.X - pad * (cols + 1f)) / cols;
            float tileH = (bodyH - pad * (rows + 1f)) / rows;
            if (tileW < 8f) tileW = 8f;
            if (tileH < 8f) tileH = 8f;
            if (tileH > 120f) tileH = 120f;
            if (pageLabel.Length > 0)
            {
                float sc = FitText(surf, pageLabel, "Debug", area.X - pad * 2f, 16f, 0.7f);
                frame.Add(new MySprite(SpriteType.TEXT, pageLabel, view + Mx.V2(pad, topH), Mx.V2(area.X - pad * 2f, 16f), Mx.Col(180, 180, 190), "Debug", TextAlignment.LEFT, sc));
            }
            for (int i = 0; i < shown; i++)
            {
                WorkerEntry w = _registry.Workers[start + i];
                string state = WorkerStateLine(w);
                string stats = WorkerStatLine(w);
                string place = WorkerPlace(w);
                int col = i % cols;
                int row = i / cols;
                Vector2 tl = view + Mx.V2(pad + col * (tileW + pad), bodyTop + pad + row * (tileH + pad));
                DrawCard(ref frame, surf, tl, tileW, tileH, StateBar(w), w.Name, state, stats, place);
            }
        }

        void DrawAt(ref MySpriteDrawFrame frame, IMyTextSurface surf, Vector2 view, float pad, int cols, float tileW, float tileH, int index, Color bar, string a, string b, string c, string d)
        {
            int col = index % cols;
            int row = index / cols;
            Vector2 tl = view + Mx.V2(pad + col * (tileW + pad), pad + row * (tileH + pad));
            DrawCard(ref frame, surf, tl, tileW, tileH, bar, a, b, c, d);
        }

        static Color StateBar(WorkerEntry w)
        {
            if (w != null && w.HeadExcluded) return Mx.Col(200, 60, 50);
            int s = w == null ? 0 : w.StateCode;
            if (s <= AmsProtocol.StIdle) return Mx.Col(120, 120, 120);
            if (s == AmsProtocol.StDocked) return Mx.Col(70, 120, 210);
            if (s == AmsProtocol.StUndocking || s == AmsProtocol.StTransit) return Mx.Col(70, 190, 200);
            if (s >= AmsProtocol.StDigging && s <= AmsProtocol.StBackingOut) return Mx.Col(50, 180, 80);
            if (AmsProtocol.IsDockingState(s)) return Mx.Col(220, 190, 50);
            if (s == AmsProtocol.StStopped) return Mx.Col(220, 130, 40);
            return Mx.Col(140, 140, 140);
        }

        void BeginScript(IMyTextSurface surf)
        {
            if (surf.ContentType != ContentType.SCRIPT)
                surf.ContentType = ContentType.SCRIPT;
            if (!Mx.IsE(surf.Script))
                surf.Script = "";
            surf.ScriptBackgroundColor = Color.Black;
        }

        static void Viewport(IMyTextSurface surf, out Vector2 view, out Vector2 area)
        {
            Vector2 tex = surf.TextureSize;
            area = surf.SurfaceSize;
            if (area.X < 1f || area.Y < 1f) area = tex;
            if (tex.X < 1f || tex.Y < 1f) tex = area;
            view = (tex - area) * 0.5f;
        }

        void DrawCard(ref MySpriteDrawFrame frame, IMyTextSurface surf, Vector2 tl, float tw, float th, Color bar, string a, string b, string c, string d, float bCap = 0.9f)
        {
            if (a == null) a = "";
            if (b == null) b = "";
            if (c == null) c = "";
            if (d == null) d = "";
            frame.Add(new MySprite(SpriteType.CLIP_RECT, null, tl, Mx.V2(tw, th)));
            frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", tl + Mx.V2(tw * 0.5f, th * 0.5f), Mx.V2(tw, th), Mx.Col(20, 20, 24)));
            float barW = Mx.Max(4f, Mx.Min(tw * 0.07f, 12f));
            float inn = Mx.Max(2f, Mx.Min(th * 0.08f, 8f));
            float barH = th - inn * 2f;
            if (barH < 4f) barH = 4f;
            frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", tl + Mx.V2(inn + barW * 0.5f, th * 0.5f), Mx.V2(barW, barH), bar));
            float textW = tw - barW - inn * 3f;
            if (textW < 8f) textW = 8f;
            int n = 0;
            if (a.Length > 0) n++;
            if (b.Length > 0) n++;
            if (c.Length > 0) n++;
            if (d.Length > 0) n++;
            if (n < 1) n = 1;
            float lineH = (th - inn * 2f) / n;
            if (lineH < 1f) lineH = 1f;
            float x = inn * 2f + barW;
            float y = inn;
            y = DrawLine(ref frame, surf, tl, x, y, textW, lineH, a, Color.White, 1.05f);
            y = DrawLine(ref frame, surf, tl, x, y, textW, lineH, b, Mx.Col(190, 190, 200), bCap);
            y = DrawLine(ref frame, surf, tl, x, y, textW, lineH, c, Mx.Col(190, 190, 200), 0.85f);
            DrawLine(ref frame, surf, tl, x, y, textW, lineH, d, Mx.Col(170, 170, 185), 0.8f);
            frame.Add(new MySprite(SpriteType.CLIP_RECT));
        }

        float DrawLine(ref MySpriteDrawFrame frame, IMyTextSurface surf, Vector2 tl, float x, float y, float textW, float lineH, string text, Color color, float cap)
        {
            if (Mx.IsE(text)) return y;
            float sc = FitText(surf, text, "Debug", textW, lineH, cap);
            Vector2 sz = Measure(surf, text, "Debug", sc);
            frame.Add(new MySprite(SpriteType.TEXT, text, tl + Mx.V2(x, y), Mx.V2(textW, sz.Y), color, "Debug", TextAlignment.LEFT, sc));
            return y + lineH;
        }

        static Vector2 Measure(IMyTextSurface surf, string text, string font, float scale)
        {
            Vector2 m = surf.MeasureStringInPixels(text, font, scale);
            int len = text == null ? 1 : text.Length;
            if (len < 1) len = 1;
            if (m.X < 0.1f) m.X = len * 16f * scale;
            if (m.Y < 0.1f) m.Y = 28.8f * scale;
            return m;
        }

        static float FitText(IMyTextSurface surf, string text, string font, float maxW, float maxH, float cap)
        {
            if (Mx.IsE(text) || maxW < 1f || maxH < 1f) return 0.2f;
            Vector2 m = Measure(surf, text, font, 1f);
            float sc = cap;
            if (m.X > 0f) sc = Mx.Min(sc, maxW / m.X);
            if (m.Y > 0f) sc = Mx.Min(sc, maxH / m.Y);
            if (sc < 0.15f) sc = 0.15f;
            return sc;
        }
    }
}

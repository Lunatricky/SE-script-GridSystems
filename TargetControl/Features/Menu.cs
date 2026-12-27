using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        class Row
        {
            public Kind Kind;
            public string Text;
            public long Id;
        }
        bool menuOpen;
        SeatHold hold;
        View view = View.List;
        long selId;
        int cursor;                 // selected row index in rows (0 = title)
        long listSelId;             // target under the list cursor, so a re-sort keeps the same target selected
        bool listOnTarget;
        int fireCount = 1, salvoCount = 1;   // 0 = all
        readonly List<Row> rows = new List<Row>();
        readonly List<Target> listBuf = new List<Target>();
        bool wWas, sWas, aWas, dWas, spaceWas, cWas;
        double wRep, sRep, aRep, dRep;

        // Opens only from a seat a player sits in. Input stays on that seat. The menu draws on [TC_menu] LCDs,
        // on the cockpit surface chosen by Menu= (-1 = surface 0 of the occupied cockpit, borrowed while open and
        // restored on close), and on blocks with Menu=n set. Empty Menu= on a cockpit: not on that cockpit.
        // The first time the player runs menu from a seat with no [TargetControl] section, that section is written
        // (Menu=-1, Info empty). Other seats stay untouched. A missing section already behaves as Menu=-1.
        void OpenMenu()
        {
            if (!BindMenuCockpit()) return;
            // Shared seat hold: refuses when no other controller can fly the ship or another script holds a seat.
            if (!hold.Begin(menuCockpit, seats)) { msg = hold.Note; menuCockpit = null; return; }
            EnsureSection(menuCockpit, true, false, false);
            menuOpen = true; view = View.List; cursor = 1;
            wWas = sWas = aWas = dWas = false;
            spaceWas = false; cWas = true;   // C already held must not close the menu on the open tick
            CollectLcds();
            msg = menuSurfaces.Count + transientMenu.Count == 0
                    ? "menu open (no screen: set Menu= on the cockpit or name an LCD [TC_menu])"
                    : "menu open";
        }

        // Every close path (argument, C, seat left): the hold stays until the menu seat has no move or roll input.
        void CloseMenu()
        {
            menuOpen = false; view = View.List;
            markId = 0; markIdx = -1;
            hold.End();
            menuCockpit = null;
            CollectLcds();   // restores every borrowed surface
            msg = "menu closed";
        }

        void LockInputTick()
        {
            inputLock++;
            if (inputLock > InputLockTicks) { inputLock = 0; locked = false; }
        }
        void LockInput() { locked = true; inputLock = 0; }

        // Edge on press, then auto-repeat while held (first repeat after 0.45 s, then every 0.12 s).
        static bool Step(bool down, ref bool was, ref double next, double now)
        {
            if (!down) { was = false; return false; }
            if (!was) { was = true; next = now + 0.45; return true; }
            if (now >= next) { next = now + 0.12; return true; }
            return false;
        }

        void MenuInput()
        {
            var seat = menuCockpit;
            bool W = false, S = false, A = false, D = false, Sp = false, C = false;
            if (seat != null)
            {
                var mv = seat.MoveIndicator;
                W = mv.Z < -DeadZone; S = mv.Z > DeadZone; A = mv.X < -DeadZone; D = mv.X > DeadZone;
                Sp = mv.Y > DeadZone; C = mv.Y < -DeadZone;
            }
            bool spaceEdge = Sp && !spaceWas; spaceWas = Sp;
            bool cEdge = C && !cWas; cWas = C;
            bool wStep = Step(W, ref wWas, ref wRep, t), sStep = Step(S, ref sWas, ref sRep, t);
            bool aStep = Step(A, ref aWas, ref aRep, t), dStep = Step(D, ref dWas, ref dRep, t);
            if (locked) { wStep = sStep = aStep = dStep = false; }

            BuildRows();
            KeepListSelection();
            if (wStep) { LockInput(); MoveCursor(-1); }
            if (sStep) { LockInput(); MoveCursor(1); }

            if (cEdge)
            {
                if (view == View.List) { CloseMenu(); return; }
                Back();
                return;
            }
            if ((aStep || dStep) && cursor >= 0 && cursor < rows.Count)
            {
                var k = rows[cursor].Kind;
                if (k == Kind.Fire || k == Kind.Designate) { fireCount = NextCount(fireCount, dStep ? 1 : -1); LockInput(); }
                else if (k == Kind.Salvo) { salvoCount = NextCount(salvoCount, dStep ? 1 : -1); LockInput(); }
            }
            if (spaceEdge && !locked && cursor >= 0 && cursor < rows.Count) Activate(rows[cursor]);
            UpdateMarker();
            RememberListSelection();
        }

        void KeepListSelection()
        {
            if (view != View.List || !listOnTarget) return;
            for (int i = 1; i < rows.Count; i++) if (rows[i].Kind == Kind.Target && rows[i].Id == listSelId) { cursor = i; return; }
        }

        void RememberListSelection()
        {
            if (view != View.List) return;
            listOnTarget = cursor > 0 && cursor < rows.Count && rows[cursor].Kind == Kind.Target;
            if (listOnTarget) listSelId = rows[cursor].Id;
        }

        // 1..20, then all (0). A from all goes back to 20.
        static int NextCount(int n, int dir)
        {
            if (dir > 0) return n == 0 ? 0 : n >= 20 ? 0 : n + 1;
            return n == 0 ? 20 : Math.Max(1, n - 1);
        }

        void MoveCursor(int dir)
        {
            int n = rows.Count;
            if (n <= 1) { cursor = 0; return; }
            int c = cursor;
            for (int i = 0; i < n; i++)
            {
                c += dir;
                if (c >= n) c = 1;
                if (c < 1) c = n - 1;
                if (rows[c].Kind != Kind.Info) break;
            }
            cursor = c;
        }

        void Activate(Row r)
        {
            switch (r.Kind)
            {
                case Kind.Target:
                    selId = r.Id; view = View.Target; cursor = 1; break;
                case Kind.Fire:
                    Order("fire"); break;
                case Kind.Salvo:
                    Order("salvo"); break;
                case Kind.PaintClear:
                    SendMother("paint clear"); break;
                case Kind.Abort:
                    SendMother("abort"); break;
                case Kind.DeleteTarget:
                    DeleteTarget(selId); view = View.List; cursor = 1; break;
                case Kind.ClearOld:
                    ClearOldTargets(); break;
                case Kind.Designate:
                    Designate(); break;
                case Kind.Screens:
                    view = View.Slots; cursor = 1; break;
                case Kind.ScreenSlot:
                    screenSlot = (int)r.Id; view = View.Surfaces; cursor = 1; FillScreens(); break;
                case Kind.ScreenSurface:
                    ToggleScreen((int)r.Id); break;
                case Kind.Back:
                    if (view == View.List) CloseMenu(); else Back();
                    break;
            }
        }

        void Back()
        {
            if (view == View.Surfaces) { view = View.Slots; cursor = screenSlot + 1; return; }
            bool fromSlots = view == View.Slots;
            view = View.List; cursor = 1;
            BuildRows();
            for (int i = 1; i < rows.Count; i++)
                if (fromSlots ? rows[i].Kind == Kind.Screens : rows[i].Kind == Kind.Target && rows[i].Id == selId) { cursor = i; break; }
            RememberListSelection();
        }

        // fire / salvo with the target's current position (last seen + velocity * age, coast capped at 30 s).
        void Order(string cmd)
        {
            var g = Find(selId);
            if (g == null) { msg = "target lost"; view = View.List; cursor = 1; return; }
            int n = cmd == "salvo" ? salvoCount : fireCount;
            Vector3D p = g.Pos + (Vector3D)g.Vel * Math.Min(t - g.LastSeen, 30);
            string name = (g.Name ?? "").Replace(":", "_").Replace(" ", "_");
            if (name == "") name = "T";
            SendMother(cmd + " " + (n == 0 ? "all" : n.ToString()) + " GPS:" + name + ":" + F(p.X) + ":" + F(p.Y) + ":" + F(p.Z) + ":");
        }

        void SendMother(string arg)
        {
            if (mother == null || !mother.IsFunctional) FindBlocks();
            if (mother == null) { msg = "no mother PB ([Mother] in Custom Data)"; return; }
            msg = (mother.TryRun(arg) ? "sent: " : "mother refused: ") + arg;
        }

        void BuildRows()
        {
            rows.Clear();
            string tally = "Hits " + hits + " / " + launches;
            if (view == View.List)
            {
                listBuf.Clear();
                SortTargets(listBuf);
                rows.Add(new Row { Kind = Kind.Title, Text = "TARGETS " + listBuf.Count + "   " + tally });
                foreach (var g in listBuf) rows.Add(new Row { Kind = Kind.Target, Id = g.Id, Text = TargetLine(g) });
                if (listBuf.Count == 0) rows.Add(new Row { Kind = Kind.Info, Text = "No targets" });
                rows.Add(new Row { Kind = Kind.Designate, Text = "Designate " + CountText(fireCount) + "   <A  D>" });
                rows.Add(new Row { Kind = Kind.ClearOld, Text = "Clear old targets" });
                rows.Add(new Row { Kind = Kind.PaintClear, Text = "Paint clear" });
                rows.Add(new Row { Kind = Kind.Abort, Text = "Abort" });
                rows.Add(new Row { Kind = Kind.Screens, Text = "Screens" });
            }
            else if (view == View.Slots || view == View.Surfaces) BuildScreenRows();
            else
            {
                var g = Find(selId);
                string name = g != null ? DispName(g) : "target lost";
                rows.Add(new Row { Kind = Kind.Title, Text = name + (g != null ? "   " + Dist(g.Dist) : "") });
                if (g != null)
                {
                    rows.Add(new Row { Kind = Kind.Info, Text = TypeName(g.Type) + "  " + RelName(g.Rel) + "  " + g.Vel.Length().ToString("0") + " m/s  " + SourceNames(g.Sources) });
                    rows.Add(new Row { Kind = Kind.Info, Text = "seen " + Age(g) + " ago" + (g.Station ? "  station" : "") + (g.Size.LengthSquared() > 0 ? "  size " + g.Size.X.ToString("0") + "x" + g.Size.Y.ToString("0") + "x" + g.Size.Z.ToString("0") + " m" : "") });
                    rows.Add(new Row { Kind = Kind.Fire, Text = "Fire " + CountText(fireCount) + "   <A  D>" });
                    rows.Add(new Row { Kind = Kind.Salvo, Text = "Salvo " + CountText(salvoCount) + "   <A  D>" });
                }
                rows.Add(new Row { Kind = Kind.PaintClear, Text = "Paint clear" });
                rows.Add(new Row { Kind = Kind.Abort, Text = "Abort" });
                if (g != null) rows.Add(new Row { Kind = Kind.DeleteTarget, Text = "Delete target" });
                rows.Add(new Row { Kind = Kind.Back, Text = "Back (C)" });
            }
            if (msg != "") rows.Add(new Row { Kind = Kind.Info, Text = msg });
            if (cursor >= rows.Count) cursor = rows.Count - 1;
            if (cursor < 1) cursor = rows.Count > 1 ? 1 : 0;
            if (cursor > 0 && rows[cursor].Kind == Kind.Info) MoveCursor(1);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    // Shared menu seat hold for Flight Systems, AMSM and TargetControl (policy: GROK_SE_BUILD.md, "Menu seat hold").
    // While a menu owns a seat, every other empty controller on the construct that can fly (subgrids too, no passenger
    // seats) is made Main Cockpit: spare cockpits first, remotes only when there is no spare cockpit. Another controller
    // being main locks the seated player's flight input while scripts keep flying the ship. The menu seat itself is never
    // changed, and gyro or thruster overrides are never used.
    // Each controller's previous Main Cockpit and Control Thrusters are saved (Storage H| lines) and restored exactly.
    // The menu seat carries a [MenuHold] section (Owner = PB id, Script = name) so scripts on the same ship see the hold:
    // only one script holds a seat at a time, so none undoes another's hold or saves its temporary Main as the original.
    class SeatHold
    {
        const string Sec = "MenuHold";
        const double Dead = 0.1;

        // Main: -1 = not saved, 0/1 = MainCockpit before the hold. Ctl: Thr / Wheels were saved too.
        class Prev { public bool Ctl, Thr, Wheels; public int Main = -1; }

        readonly Dictionary<long, Prev> prev = new Dictionary<long, Prev>();
        readonly List<long> done = new List<long>();
        readonly List<IMyShipController> all = new List<IMyShipController>();
        readonly MyIni ini = new MyIni();
        readonly IMyGridTerminalSystem gts;
        readonly IMyProgrammableBlock me;
        readonly string name;
        IMyTerminalBlock flag;
        bool wait;
        int retry;

        // Menu seat while the menu is open or during the key wait after it closed; null otherwise.
        public IMyShipController Seat;
        // Why the last Begin refused.
        public string Note = "";
        // Saved state changed: the script writes its Storage.
        public bool Changed;

        public SeatHold(IMyGridTerminalSystem g, IMyProgrammableBlock pb, string script) { gts = g; me = pb; name = script; }

        public bool Active => Seat != null;
        public bool Busy => Seat != null || prev.Count > 0;

        // Keen's IsMainCockpit / ControlThrusters / ControlWheels setters silently no-op while another seat on the grid
        // is main. SetValueBool goes through the terminal properties, which write the private fields.
        static void Set(IMyShipController c, string p, bool on) { c.SetValueBool(p, on); }

        static bool CanFly(IMyShipController c)
        {
            var p = c as IMyCockpit;
            return c != null && !c.Closed && c.IsFunctional && (p == null || p.CanControlShip);
        }

        bool Free(IMyShipController c, IMyShipController seat) { return c != seat && CanFly(c) && !c.IsUnderControl; }

        static bool Occupied(IMyShipController s) { return s != null && !s.Closed && s.IsUnderControl; }

        // Movement or roll on the menu seat. Look (mouse) is not input here.
        static bool Input(IMyShipController s)
        {
            var m = s.MoveIndicator;
            return Math.Abs(m.X) > Dead || Math.Abs(m.Y) > Dead || Math.Abs(m.Z) > Dead || Math.Abs(s.RollIndicator) > Dead;
        }

        // Opens the hold on the seat (or resumes a key wait on the same seat). False with Note set when another script
        // holds a seat or no other controller can fly the ship.
        public bool Begin(IMyShipController seat, List<IMyShipController> ctl)
        {
            Note = "";
            if (Seat == seat && Occupied(seat)) { wait = false; return true; }
            if (Seat != null) Release();
            string who = Holder();
            if (who != null) { Note = who + " menu holds a seat. Close it first."; return false; }
            int n = 0;
            foreach (var c in ctl) if (Free(c, seat)) n++;
            if (n == 0) { Note = "No other cockpit or remote can fly the ship."; return false; }
            Seat = seat;
            wait = false;
            Flag(seat, true);
            Apply(ctl);
            return true;
        }

        // Close path (argument, C, Space, dock warning, seat left): keep the hold until the menu seat has no move or
        // roll input. An empty or removed seat releases at once; another seat is never checked.
        public void End()
        {
            if (Seat == null) return;
            if (Occupied(Seat) && Input(Seat)) wait = true;
            else Release();
        }

        // Every tick: reapply the hold while the menu is open or during the key wait, release when the wait ends or the
        // seat empties, and retry an incomplete restore every 10 calls.
        public void Tick(List<IMyShipController> ctl)
        {
            if (Seat != null)
            {
                if (!Occupied(Seat) || wait && !Input(Seat)) Release();
                else Apply(ctl);
            }
            else if (prev.Count > 0 && ++retry >= 10) { retry = 0; Release(); }
        }

        void Apply(List<IMyShipController> ctl)
        {
            bool spare = false;
            foreach (var c in ctl) if (c is IMyCockpit && Free(c, Seat)) spare = true;
            foreach (var c in ctl)
            {
                if (!Free(c, Seat)) continue;
                bool main = !spare || c is IMyCockpit;
                // A controller made main needs Control Thrusters on to keep flying the ship.
                bool thr = main && !c.ControlThrusters;
                if (c.IsMainCockpit == main && !thr) continue;
                Prev p;
                if (!prev.TryGetValue(c.EntityId, out p))
                {
                    p = new Prev { Ctl = true, Thr = c.ControlThrusters, Wheels = c.ControlWheels, Main = c.IsMainCockpit ? 1 : 0 };
                    prev[c.EntityId] = p;
                    Changed = true;
                }
                if (thr) Set(c, "ControlThrusters", true);
                if (c.IsMainCockpit != main) Set(c, "MainCockpit", main);
            }
        }

        // Restores the saved values: Main off first, then Main on, then controls. A removed block is dropped; anything
        // that did not take stays saved and is retried.
        public void Release()
        {
            Seat = null;
            wait = false;
            IMyShipController c;
            for (int on = 0; on < 2; on++)
                foreach (var kv in prev)
                {
                    c = gts.GetBlockWithId(kv.Key) as IMyShipController;
                    if (c != null && kv.Value.Main == on) Set(c, "MainCockpit", on == 1);
                }
            done.Clear();
            foreach (var kv in prev)
            {
                var p = kv.Value;
                c = gts.GetBlockWithId(kv.Key) as IMyShipController;
                if (c == null || c.Closed) { done.Add(kv.Key); continue; }
                if (p.Ctl)
                {
                    Set(c, "ControlThrusters", p.Thr);
                    Set(c, "ControlWheels", p.Wheels);
                }
                if ((!p.Ctl || c.ControlThrusters == p.Thr && c.ControlWheels == p.Wheels) && (p.Main < 0 || c.IsMainCockpit == (p.Main == 1)))
                    done.Add(kv.Key);
            }
            foreach (var id in done) prev.Remove(id);
            if (done.Count > 0) Changed = true;
            if (prev.Count == 0 && flag != null) Flag(flag, false);
        }

        // After a recompile the menu starts closed: restore the saved hold and drop this PB's leftover [MenuHold] flags.
        public void Start()
        {
            Release();
            Holder();
        }

        // Writes or removes this script's [MenuHold] section. Custom Data that MyIni cannot read is left untouched.
        bool Flag(IMyTerminalBlock b, bool on)
        {
            if (!on && b == flag) flag = null;
            if (!ini.TryParse(b.CustomData ?? "")) return false;
            if (on)
            {
                ini.Set(Sec, "Owner", me.EntityId);
                ini.Set(Sec, "Script", name);
                flag = b;
            }
            else ini.DeleteSection(Sec);
            b.CustomData = ini.ToString();
            return true;
        }

        // PB id in the block's [MenuHold] section, 0 when there is none or its Custom Data cannot be read.
        long Owner(IMyTerminalBlock b, out string script)
        {
            script = "";
            string cd = b.CustomData ?? "";
            if (cd.IndexOf("[" + Sec + "]") < 0 || !ini.TryParse(cd)) return 0;
            script = ini.Get(Sec, "Script").ToString();
            return ini.Get(Sec, "Owner").ToInt64();
        }

        // A flag is live while its PB still exists and works and its seat is occupied. Empty seats and removed or
        // stopped PBs leave stale flags, which anyone may remove.
        bool Live(IMyShipController s, long owner)
        {
            var pb = gts.GetBlockWithId(owner) as IMyProgrammableBlock;
            return pb != null && !pb.Closed && pb.IsWorking && Occupied(s);
        }

        // True while any script's live [MenuHold] flag is on this seat (own hold included).
        public bool Held(IMyShipController s)
        {
            if (s == null) return false;
            string script;
            long o = Owner(s, out script);
            return o != 0 && Live(s, o);
        }

        // Name of another script with a live hold on this construct, or null. Removes stale flags and this PB's own
        // flags that no longer belong to its hold.
        string Holder()
        {
            gts.GetBlocksOfType(all, c => c.IsSameConstructAs(me));
            string who = null, script;
            foreach (var c in all)
            {
                long o = Owner(c, out script);
                if (o == 0 || c == flag) continue;
                if (o != me.EntityId && Live(c, o)) { if (who == null) who = script == "" ? "Another" : script; }
                else Flag(c, false);
            }
            return who;
        }

        // Storage lines: H|controllerId|ctl|thr|wheels|main (also the TargetControl format). AMSM's older H|id lines held
        // Main Cockpit on that controller, and its release cleared it.
        public void Save(StringBuilder sb)
        {
            foreach (var kv in prev)
            {
                var p = kv.Value;
                sb.Append("\nH|").Append(kv.Key).Append('|').Append(p.Ctl ? 1 : 0).Append('|').Append(p.Thr ? 1 : 0)
                    .Append('|').Append(p.Wheels ? 1 : 0).Append('|').Append(p.Main);
            }
        }

        public bool Load(string line)
        {
            if (!line.StartsWith("H|")) return false;
            string[] p = line.Trim().Split('|');
            long id;
            int main = 0;
            if (!long.TryParse(p[1], out id) || p.Length >= 6 && !int.TryParse(p[5], out main)) return true;
            prev[id] = p.Length < 6 ? new Prev { Main = 0 } : new Prev { Ctl = p[2] == "1", Thr = p[3] == "1", Wheels = p[4] == "1", Main = main };
            return true;
        }
    }
}

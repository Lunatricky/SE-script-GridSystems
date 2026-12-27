using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;

namespace IngameScript
{
    partial class Program
    {
        // Seat state before the hold. Main: -1 = not touched, 0/1 = MainCockpit before we set it.
        class Held { public bool Thr, Wheels, HasCtl; public int Main = -1; }
        readonly Dictionary<long, Held> held = new Dictionary<long, Held>();
        readonly List<long> heldDone = new List<long>();
        bool releasePending, inputWait;
        IMyShipController waitSeat;

        // Keen's IMyShipController.ControlThrusters / ControlWheels / IsMainCockpit setters silently no-op
        // when another seat on the grid is main (IsMainCockpitFree). The terminal checkbox setters do not:
        // they write the private fields. SetValueBool goes through those terminal properties, so restores take.
        static void SetThrusters(IMyShipController c, bool on) { c.SetValueBool("ControlThrusters", on); }
        static void SetWheels(IMyShipController c, bool on) { c.SetValueBool("ControlWheels", on); }
        static void SetMain(IMyShipController c, bool on) { c.SetValueBool("MainCockpit", on); }

        Held HeldFor(long id)
        {
            Held h;
            if (!held.TryGetValue(id, out h)) { h = new Held(); held[id] = h; }
            return h;
        }

        // While the menu is open the occupied seat cannot fly (thrusters/wheels off). Every other seat becomes
        // main so scripts (FS GPS/cnav/dampeners) keep controlling the ship — same hold as Flight Systems.
        // Closes the menu when the player leaves the menu seat or it is gone.
        void HoldSeat()
        {
            if (menuCockpit == null || menuCockpit.Closed || !menuCockpit.IsUnderControl)
            {
                CloseMenu();
                return;
            }
            var occ = menuCockpit;
            // The seated menu cockpit keeps ControlThrusters on: off kills the dampeners. Its input is locked because
            // another controller is Main Cockpit. A spare cockpit is preferred over a remote.
            bool spare = false;
            foreach (var c in seats)
                if (c != occ && !c.IsUnderControl && c is IMyCockpit) spare = true;
            foreach (var c in seats)
            {
                if (c == occ || c.IsUnderControl) continue;
                bool main = !spare || c is IMyCockpit;
                var m = HeldFor(c.EntityId);
                if (m.Main < 0) { m.Main = c.IsMainCockpit ? 1 : 0; SaveStore(); }
                if (!c.ControlThrusters) SetThrusters(c, true);
                if (c.IsMainCockpit != main) SetMain(c, main);
            }
        }

        // True while the seated pilot still holds a movement or roll key. Main stays on the spare until it ends.
        static bool InputHeld(IMyShipController s)
        {
            if (s == null || s.Closed || !s.IsUnderControl) return false;
            var mv = s.MoveIndicator;
            return System.Math.Abs(mv.X) > DeadZone || System.Math.Abs(mv.Y) > DeadZone || System.Math.Abs(mv.Z) > DeadZone
                || System.Math.Abs(s.RollIndicator) > DeadZone;
        }
        // Main flags first, then controls. SetValueBool so a leftover main seat cannot block the write.
        // Anything that did not take is retried every 10 ticks; a seat that no longer exists is dropped.
        void ReleaseSeat()
        {
            IMyShipController c;
            foreach (var kv in held)
            {
                c = GridTerminalSystem.GetBlockWithId(kv.Key) as IMyShipController;
                if (c != null && kv.Value.Main >= 0) SetMain(c, kv.Value.Main == 1);
            }
            heldDone.Clear();
            foreach (var kv in held)
            {
                var h = kv.Value;
                c = GridTerminalSystem.GetBlockWithId(kv.Key) as IMyShipController;
                if (c == null || c.Closed) { heldDone.Add(kv.Key); continue; }
                if (h.HasCtl)
                {
                    SetThrusters(c, h.Thr);
                    SetWheels(c, h.Wheels);
                }
                bool ok = (!h.HasCtl || (c.ControlThrusters == h.Thr && c.ControlWheels == h.Wheels))
                    && (h.Main < 0 || c.IsMainCockpit == (h.Main == 1));
                if (ok) heldDone.Add(kv.Key);
            }
            foreach (var id in heldDone) held.Remove(id);
            releasePending = held.Count > 0;
            SaveStore();
        }

        // Storage lines: H|seatId|hasCtl|thr|wheels|main
        void SaveHeld(StringBuilder sb)
        {
            foreach (var kv in held)
            {
                var h = kv.Value;
                sb.Append("\nH|").Append(kv.Key).Append('|').Append(h.HasCtl ? 1 : 0).Append('|').Append(h.Thr ? 1 : 0)
                    .Append('|').Append(h.Wheels ? 1 : 0).Append('|').Append(h.Main);
            }
        }

        void LoadHeldLine(string line)
        {
            if (!line.StartsWith("H|")) return;
            string[] p = line.Split('|');
            long id; int main;
            if (p.Length < 6 || !long.TryParse(p[1], out id) || !int.TryParse(p[5], out main)) return;
            var h = HeldFor(id);
            h.HasCtl = p[2] == "1"; h.Thr = p[3] == "1"; h.Wheels = p[4] == "1"; h.Main = main;
            releasePending = true;
        }
    }
}

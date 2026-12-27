using Sandbox.ModAPI.Ingame;
using System.Collections.Generic;

namespace IngameScript
{
    partial class Program
    {
        IMyShipController cockpit, refCtrl;
        IMyTerminalBlock reference;
        readonly List<IMyGyro> gyros = new List<IMyGyro>();
        readonly List<IMyThrust> thrusters = new List<IMyThrust>();
        readonly List<IMyTextPanel> lcds = new List<IMyTextPanel>();
        readonly List<IMyTerminalBlock> scan = new List<IMyTerminalBlock>();
        readonly List<IMyTerminalBlock> grp = new List<IMyTerminalBlock>();

        bool Alive(IMyTerminalBlock b) { return b != null && !b.Closed && b.IsFunctional; }

        bool BlocksOk()
        {
            if (cockpit != null && !Alive(cockpit)) return false;
            if (refCtrl != null && !Alive(refCtrl)) return false;
            return true;
        }

        void Refresh()
        {
            ReleaseGyros(); ReleaseThrust();
            gyros.Clear(); thrusters.Clear(); lcds.Clear(); scan.Clear(); grp.Clear();
            cockpit = null; refCtrl = null;
            var g = GridTerminalSystem.GetBlockGroupWithName(groupName);
            if (g != null) g.GetBlocks(grp);
            GridTerminalSystem.GetBlocksOfType(scan, b => b.IsSameConstructAs(Me));

            IMyShipController refAny = null, refGrp = null, cpAny = null, cpGrp = null;
            for (int i = 0; i < scan.Count; i++)
            {
                var c = scan[i] as IMyShipController;
                if (c == null || !c.IsFunctional) continue;
                bool inGrp = grp.Contains(c);
                if (c.CubeGrid == Me.CubeGrid)
                {
                    if (c.CustomName.Contains(referenceTag)) refCtrl = c;
                    else if (inGrp && refGrp == null) refGrp = c;
                    else if (refAny == null) refAny = c;
                }
                else
                {
                    if (c.CustomName.Contains(cockpitTag)) cockpit = c;
                    else if (inGrp && cpGrp == null) cpGrp = c;
                    else if (cpAny == null && c.CanControlShip) cpAny = c;
                }
            }
            if (refCtrl == null) refCtrl = refGrp ?? refAny;
            if (cockpit == null) cockpit = cpGrp ?? cpAny;
            reference = refCtrl != null ? (IMyTerminalBlock)refCtrl : Me;

            for (int i = 0; i < scan.Count; i++)
            {
                var b = scan[i];
                if (b.CubeGrid == reference.CubeGrid)
                {
                    var gy = b as IMyGyro;
                    if (gy != null) { gyros.Add(gy); continue; }
                    var th = b as IMyThrust;
                    if (th != null) { thrusters.Add(th); continue; }
                }
                var p = b as IMyTextPanel;
                if (p != null && p.CustomName.Contains(lcdTag)) lcds.Add(p);
            }
            hasPrev = false;
        }
    }
}

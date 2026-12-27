using Sandbox.ModAPI.Ingame;
using System.Text;
using VRage.Game.GUI.TextPanel;

namespace IngameScript
{
    partial class Program
    {
        readonly StringBuilder sb = new StringBuilder();

        void DrawStatus(bool run)
        {
            sb.Clear();
            sb.AppendLine("Gimbal Cockpit " + (active ? (run ? "ACTIVE" : "STANDBY") : "OFF"));
            sb.AppendLine("Cockpit: " + (cockpit == null ? "MISSING" : cockpit.CustomName + (cockpit.IsUnderControl ? " (pilot)" : " (empty)")));
            sb.AppendLine("Reference: " + (refCtrl == null ? "PB only - no gravity/mass dampeners" : refCtrl.CustomName));
            sb.AppendLine(string.Format("Gyros {0} [{1}]  Thrusters {2} [{3}]  Frame {4}", gyros.Count, enableGyros ? "on" : "off", thrusters.Count, enableThrusters ? "on" : "off", thrustShipFrame ? "Ship" : "Cockpit"));
            sb.AppendLine(string.Format("Err P {0:F1}  Y {1:F1}  R {2:F1} deg", errDeg.X, errDeg.Y, errDeg.Z));
            sb.AppendLine(string.Format("Last run {0:F3} ms", Runtime.LastRunTimeMs));
            if (lastMsg != "") sb.AppendLine(lastMsg);
            string s = sb.ToString();
            Echo(s);
            for (int i = 0; i < lcds.Count; i++)
            {
                var p = lcds[i];
                if (p.Closed) continue;
                if (p.ContentType != ContentType.TEXT_AND_IMAGE) p.ContentType = ContentType.TEXT_AND_IMAGE;
                p.WriteText(s);
            }
        }
    }
}

using System.Text;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    sealed class MotherLidar
    {
        public bool HasTarget;
        public Vector3D HitPos;
        public Vector3D CameraPos;
        public Vector3D DigDir;
        public Vector3D ScanUp;
        public double SurfaceDistance;
        public string HitLabel = "";
        public string LastScanStatus = "Ready (run: scan)";

        // SE freezes AvailableScanRange while EnableRaycast is off (the PB setter resets the charge clock), so stop charging at the cap.
        public static double ChargeCap(MotherSettings cfg)
        {
            return cfg.MaxChargeDist > cfg.ScanRange ? cfg.MaxChargeDist : cfg.ScanRange;
        }

        public void TickCharge(MotherBlocks blocks, MotherSettings cfg)
        {
            IMyCameraBlock cam = blocks.LidarCamera;
            if (cam == null || cam.Closed) return;
            bool want = cam.AvailableScanRange < ChargeCap(cfg);
            if (cam.EnableRaycast != want) cam.EnableRaycast = want;
        }

        public bool Scan(MotherBlocks blocks, MotherSettings cfg, double rangeOverride)
        {
            IMyCameraBlock cam = blocks.LidarCamera;
            if (cam == null || cam.Closed || !cam.IsWorking)
            {
                LastScanStatus = "No working LIDAR camera";
                return false;
            }

            if (!cam.EnableRaycast)
                cam.EnableRaycast = true;

            double range = rangeOverride > 10.0 ? rangeOverride : cfg.ScanRange;
            if (cam.RaycastDistanceLimit >= 0 && range > cam.RaycastDistanceLimit)
                range = cam.RaycastDistanceLimit;

            if (!cam.CanScan(range))
            {
                double need = range - cam.AvailableScanRange;
                double rate = cam.RaycastTimeMultiplier;
                double sec = rate > 0 ? need / (rate * 1000.0) : 0;
                if (sec < 1.0 && need > 0) sec = 1.0;
                LastScanStatus = "Charging " + range.ToString("0") + "m: " + sec.ToString("0") + "s (avail " + cam.AvailableScanRange.ToString("0") + "m)";
                return false;
            }

            MyDetectedEntityInfo h = cam.Raycast(range);
            if (h.IsEmpty() || !h.HitPosition.HasValue)
            {
                LastScanStatus = "No hit within " + range.ToString("0") + "m";
                return false;
            }

            Vector3D camPos = cam.GetPosition();
            Vector3D hit = h.HitPosition.Value;
            Vector3D delta = hit - camPos;
            double dist = delta.Length();
            if (dist < 2.0)
            {
                LastScanStatus = "Hit too close (" + dist.ToString("0.0") + "m)";
                return false;
            }

            HasTarget = true;
            CameraPos = camPos;
            HitPos = hit;
            SurfaceDistance = dist;
            DigDir = delta / dist;
            IMyShipController ctrl = blocks.Controller;
            Vector3D up = (ctrl != null && !ctrl.Closed) ? ctrl.WorldMatrix.Up : cam.WorldMatrix.Up;
            ScanUp = up.LengthSquared() > 0.01 ? Vector3D.Normalize(up) : Vector3D.Up;
            HitLabel = DetectedTypeLabel(h.Type);
            LastScanStatus = "Hit " + HitLabel + " @ " + dist.ToString("0.0") + "m";
            return true;
        }

        public void Clear()
        {
            HasTarget = false;
            ScanUp = Vector3D.Zero;
            SurfaceDistance = 0;
            HitLabel = "";
            LastScanStatus = "Target cleared";
        }

        public void Serialize(StringBuilder sb)
        {
            if (!HasTarget) return;
            sb.Append("T|")
              .Append(AmsProtocol.FmtD(HitPos.X)).Append('|')
              .Append(AmsProtocol.FmtD(HitPos.Y)).Append('|')
              .Append(AmsProtocol.FmtD(HitPos.Z)).Append('|')
              .Append(AmsProtocol.FmtD(DigDir.X)).Append('|')
              .Append(AmsProtocol.FmtD(DigDir.Y)).Append('|')
              .Append(AmsProtocol.FmtD(DigDir.Z)).Append('|')
              .Append(AmsProtocol.FmtD(SurfaceDistance)).Append('|')
              .Append(HitLabel).Append('|')
              .Append(AmsProtocol.FmtD(ScanUp.X)).Append('|')
              .Append(AmsProtocol.FmtD(ScanUp.Y)).Append('|')
              .Append(AmsProtocol.FmtD(ScanUp.Z)).Append('\n');
        }

        public void DeserializeLine(string line)
        {
            string[] p = line.Split('|');
            if (p.Length < 9 || p[0] != "T") return;
            double hx, hy, hz, dx, dy, dz, sd;
            if (!AmsProtocol.TryParseDouble(p[1], out hx)) return;
            if (!AmsProtocol.TryParseDouble(p[2], out hy)) return;
            if (!AmsProtocol.TryParseDouble(p[3], out hz)) return;
            if (!AmsProtocol.TryParseDouble(p[4], out dx)) return;
            if (!AmsProtocol.TryParseDouble(p[5], out dy)) return;
            if (!AmsProtocol.TryParseDouble(p[6], out dz)) return;
            if (!AmsProtocol.TryParseDouble(p[7], out sd)) return;

            HitPos = new Vector3D(hx, hy, hz);
            DigDir = new Vector3D(dx, dy, dz);
            if (DigDir.LengthSquared() < 0.01) return;
            DigDir.Normalize();
            SurfaceDistance = sd;
            HitLabel = p[8];
            ScanUp = Vector3D.Zero;
            double ux, uy, uz;
            if (p.Length >= 12 && AmsProtocol.TryParseDouble(p[9], out ux) && AmsProtocol.TryParseDouble(p[10], out uy) && AmsProtocol.TryParseDouble(p[11], out uz))
            {
                Vector3D su = new Vector3D(ux, uy, uz);
                if (su.LengthSquared() > 0.01) ScanUp = Vector3D.Normalize(su);
            }
            HasTarget = true;
            LastScanStatus = "Restored " + HitLabel + " @ " + sd.ToString("0.0") + "m";
        }

        static string DetectedTypeLabel(MyDetectedEntityType t)
        {
            switch (t)
            {
                case MyDetectedEntityType.Asteroid: return "Asteroid";
                case MyDetectedEntityType.Planet: return "Planet";
                case MyDetectedEntityType.LargeGrid: return "LargeGrid";
                case MyDetectedEntityType.SmallGrid: return "SmallGrid";
                default: return "Target";
            }
        }
    }
}

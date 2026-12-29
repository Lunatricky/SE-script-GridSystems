using System.Text;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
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
                var cam = blocks.LidarCamera;
                if (cam == null || cam.Cls()) return;
                var want = cam.AvailableScanRange < ChargeCap(cfg);
                if (cam.EnableRaycast != want) cam.EnableRaycast = want;
            }

            public bool Scan(MotherBlocks blocks, MotherSettings cfg, double rangeOverride)
            {
                var cam = blocks.LidarCamera;
                if (cam == null || cam.Cls() || !cam.IsWorking)
                {
                    LastScanStatus = "No working LIDAR camera";
                    return false;
                }

                if (!cam.EnableRaycast)
                    cam.EnableRaycast = true;

                var range = rangeOverride > 10.0 ? rangeOverride : cfg.ScanRange;
                if (cam.RaycastDistanceLimit >= 0 && range > cam.RaycastDistanceLimit)
                    range = cam.RaycastDistanceLimit;

                if (!cam.CanScan(range))
                {
                    var need = range - cam.AvailableScanRange;
                    double rate = cam.RaycastTimeMultiplier;
                    var sec = rate > 0 ? need / (rate * 1000.0) : 0;
                    if (sec < 1.0 && need > 0) sec = 1.0;
                    LastScanStatus = "Charging " + range.ToString("0") + "m: " + sec.ToString("0") + "s (avail " + cam.AvailableScanRange.ToString("0") + "m)";
                    return false;
                }

                var h = cam.Raycast(range);
                if (h.IsEmpty() || !h.HitPosition.HasValue)
                {
                    LastScanStatus = "No hit within " + range.ToString("0") + "m";
                    return false;
                }

                var camPos = cam.Pos();
                var hit = h.HitPosition.Value;
                var delta = hit - camPos;
                var dist = delta.Length();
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
                var ctrl = blocks.Controller;
                var up = (ctrl != null && !ctrl.Cls()) ? ctrl.Wm().Up : cam.Wm().Up;
                ScanUp = up.Lsq() > 0.01 ? Nrm(up) : Vector3D.Up;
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
                sb.Ap("T|")
                  .Ap(FmtD(HitPos.X)).Ap('|')
                  .Ap(FmtD(HitPos.Y)).Ap('|')
                  .Ap(FmtD(HitPos.Z)).Ap('|')
                  .Ap(FmtD(DigDir.X)).Ap('|')
                  .Ap(FmtD(DigDir.Y)).Ap('|')
                  .Ap(FmtD(DigDir.Z)).Ap('|')
                  .Ap(FmtD(SurfaceDistance)).Ap('|')
                  .Ap(HitLabel).Ap('|')
                  .Ap(FmtD(ScanUp.X)).Ap('|')
                  .Ap(FmtD(ScanUp.Y)).Ap('|')
                  .Ap(FmtD(ScanUp.Z)).Ap('\n');
            }

            public void DeserializeLine(string line)
            {
                var p = line.Split('|');
                if (p.Length < 9 || p[0] != "T") return;
                double hx, hy, hz, dx, dy, dz, sd;
                if (!TryParseDouble(p[1], out hx)) return;
                if (!TryParseDouble(p[2], out hy)) return;
                if (!TryParseDouble(p[3], out hz)) return;
                if (!TryParseDouble(p[4], out dx)) return;
                if (!TryParseDouble(p[5], out dy)) return;
                if (!TryParseDouble(p[6], out dz)) return;
                if (!TryParseDouble(p[7], out sd)) return;

                HitPos = new Vector3D(hx, hy, hz);
                DigDir = new Vector3D(dx, dy, dz);
                if (DigDir.Lsq() < 0.01) return;
                DigDir.Normalize();
                SurfaceDistance = sd;
                HitLabel = p[8];
                ScanUp = Vector3D.Zero;
                double ux, uy, uz;
                if (p.Length >= 12 && TryParseDouble(p[9], out ux) && TryParseDouble(p[10], out uy) && TryParseDouble(p[11], out uz))
                {
                    var su = new Vector3D(ux, uy, uz);
                    if (su.Lsq() > 0.01) ScanUp = Nrm(su);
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
}

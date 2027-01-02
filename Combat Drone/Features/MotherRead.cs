using VRageMath;

namespace IngameScript
{
    // MSTA parse used by the Combat Drone receiver. VRageMath only, so GameTests can link this file.
    static class MotherRead
    {
        public static void Read(string[] p, out long grid, out Vector3D pos, out Vector3D vel, out double rad,
            out Vector3D pole, out int slot, out int slots, out bool recall,
            out bool hasBox, out Vector3D boxF, out Vector3D boxU, out Vector3D boxH)
        {
            grid = DockMsg.L(p, 3);
            pos = DockMsg.V(p, 4);
            vel = DockMsg.V(p, 7);
            rad = DockMsg.D(p, 10);
            pole = DockMsg.V(p, 11);
            slot = (int)DockMsg.D(p, 14);
            slots = (int)DockMsg.D(p, 15);
            recall = p.Length > 16 && p[16] == "R";
            hasBox = false;
            boxF = Vector3D.Forward;
            boxU = Vector3D.Up;
            boxH = Vector3D.Zero;
            if (p.Length >= EscMsg.MotherBoxFields)
            {
                var bf = DockMsg.V(p, 17);
                var bu = DockMsg.V(p, 20);
                if (bf.LengthSquared() > 0.5 && bu.LengthSquared() > 0.5)
                {
                    boxF = Vector3D.Normalize(bf);
                    boxU = Vector3D.Normalize(bu);
                    boxH = DockMsg.V(p, 23);
                    hasBox = true;
                }
            }
        }
    }
}

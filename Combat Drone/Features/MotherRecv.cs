using VRageMath;

namespace IngameScript
{
    // Combat Drone MSTA receive step used by OnMsg. GameTests link this file.
    static class MotherRecv
    {
        public static bool TryReceive(string[] p, bool uni, long src, long boundPb,
            out long grid, out Vector3D pos, out Vector3D vel, out double rad,
            out Vector3D pole, out int slot, out int slots, out bool recall,
            out bool hasBox, out Vector3D boxF, out Vector3D boxU, out Vector3D boxH)
        {
            grid = 0;
            pos = vel = pole = boxH = Vector3D.Zero;
            boxF = Vector3D.Forward;
            boxU = Vector3D.Up;
            rad = 0;
            slot = 0;
            slots = 1;
            recall = false;
            hasBox = false;
            if (!uni || src != boundPb) return false;
            if (!FleetMsg.Is(p, EscMsg.Mother, EscMsg.MotherFields)) return false;
            MotherRead.Read(p, out grid, out pos, out vel, out rad, out pole, out slot, out slots, out recall, out hasBox, out boxF, out boxU, out boxH);
            return true;
        }
    }
}

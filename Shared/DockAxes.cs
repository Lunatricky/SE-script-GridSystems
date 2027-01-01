using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    // Connector axes for Dock Control and Dock Pilot (copied from the AMS helpers in AmsProtocol.cs, which AMS keeps).
    // Cardinal axis index of a block matrix: 0 Forward, 1 Backward, 2 Up, 3 Down, 4 Right, 5 Left.
    partial class Program
    {
        public int SnapToCardinalAxis(MatrixD wm, Vector3D worldDir)
        {
            if (worldDir.Lsq() < 1e-6) return 0;
            var d = Nrm(worldDir);
            var best = -2.0;
            var bestAxis = 0;
            for (var i = 0; i < 6; i++)
            {
                var dot = Dot(GetCardinalAxis(wm, i), d);
                if (dot > best) { best = dot; bestAxis = i; }
            }
            return bestAxis;
        }

        public Vector3D GetCardinalAxis(MatrixD wm, int axis)
        {
            switch (axis)
            {
                case 1: return wm.Backward;
                case 2: return wm.Up;
                case 3: return wm.Down;
                case 4: return wm.Right;
                case 5: return wm.Left;
                default: return wm.Forward;
            }
        }

        public int OppositeCardinalAxis(int axis)
        {
            return axis < 0 || axis > 5 ? 1 : (axis % 2 == 0 ? axis + 1 : axis - 1);
        }

        public int GetPerpCardinalAxisIndex(int axis)
        {
            return (axis == 2 || axis == 3) ? 0 : 2;
        }

        public int SnapToPerpCardinalAxis(MatrixD wm, Vector3D worldDir, int excludeAxis)
        {
            var opp = OppositeCardinalAxis(excludeAxis);
            if (worldDir.Lsq() < 1e-6) return GetPerpCardinalAxisIndex(excludeAxis);
            var d = Nrm(worldDir);
            var best = -2.0;
            var bestAxis = GetPerpCardinalAxisIndex(excludeAxis);
            for (var i = 0; i < 6; i++)
            {
                if (i == excludeAxis || i == opp) continue;
                var dot = Dot(GetCardinalAxis(wm, i), d);
                if (dot > best) { best = dot; bestAxis = i; }
            }
            return bestAxis;
        }

        public MatrixD BuildAlignedMatrix(MatrixD wm, int fwdAxis, int upAxis)
        {
            if (upAxis == fwdAxis || upAxis == OppositeCardinalAxis(fwdAxis))
                upAxis = GetPerpCardinalAxisIndex(fwdAxis);
            return MatrixD.CreateWorld(wm.Translation, GetCardinalAxis(wm, fwdAxis), GetCardinalAxis(wm, upAxis));
        }

        // Fallback before a docked grid has shown the real axis: platform/pad/deck/flat connectors face Up, others Forward.
        public int GuessDefaultConnectorAxis(IMyCubeBlock conn)
        {
            if (conn != null)
            {
                var lo = (conn.BlockDefinition.SubtypeName ?? "").ToLowerInvariant();
                if (lo.Contains("platform") || lo.Contains("pad") || lo.Contains("deck") || lo.Contains("flat")) return 2;
            }
            return 0;
        }
    }
}

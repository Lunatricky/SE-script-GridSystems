using Sandbox.ModAPI.Ingame;
using System.Collections.Generic;
using VRage.Game.ModAPI.Ingame;

namespace IngameScript
{
    class RenameSubgrids
    {
        static public void GetSubgridsAndRename(List<IMyTerminalBlock> all, IMyCubeGrid mainGrid)
        {
            var baseName = mainGrid.CustomName;
            // Collect all connected grids (recursive)
            var connectedGrids = new HashSet<IMyCubeGrid>();

            var allBlocks = new List<IMyMechanicalConnectionBlock>();

            foreach (var b in all)
                if (b is IMyMechanicalConnectionBlock)
                    allBlocks.Add((IMyMechanicalConnectionBlock)b);

            // The main grid is the start even when it is static. Other static grids are never added.
            connectedGrids.Add(mainGrid);
            CollectConnectedGrids(mainGrid, connectedGrids, allBlocks);

            // Remove the main grid itself
            connectedGrids.Remove(mainGrid);

            // Rename each subgrid
            int counter = 1;
            foreach (var subGrid in connectedGrids)
            {
                if (subGrid == null || subGrid == mainGrid || subGrid.IsStatic)
                    continue;
                subGrid.CustomName = baseName + " - Sub " + counter;
                counter++;
            }
        }

        // Walks rotors, hinges and pistons both ways: base -> top and top -> base.
        // Wheel suspensions are skipped. A static grid is neither added nor walked through,
        // so a ship attached to a station by a rotor head does not rename the station or
        // other ships docked to it.
        static void CollectConnectedGrids(IMyCubeGrid current, HashSet<IMyCubeGrid> visited, List<IMyMechanicalConnectionBlock> allBlocks)
        {
            for (int i = 0; i < allBlocks.Count; i++)
            {
                var block = allBlocks[i];
                if (Hlp.D(block) || block is IMyMotorSuspension)
                    continue;

                IMyCubeGrid next;
                if (block.CubeGrid == current)
                    next = block.TopGrid;
                else if (block.TopGrid == current)
                    next = block.CubeGrid;
                else
                    continue;

                if (next == null || next.IsStatic || visited.Contains(next))
                    continue;

                visited.Add(next);
                CollectConnectedGrids(next, visited, allBlocks);
            }
        }
    }
}

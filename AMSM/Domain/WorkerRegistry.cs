using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    sealed class WorkerEntry
    {
        public long WorkerPbId;
        public long WorkerGridId;
        public long MotherConnId;
        public bool HasDockFrame;
        public int LocalApproachAxis;
        public double LocalOffX;
        public double LocalOffY;
        public double LocalOffZ;
        public string Name = "Miner";
        public int StateCode;
        public int RtbCode;
        public int ShaftIdx;
        public double DepthM;
        public int DrillPct;
        public int BattPct;
        public int H2Pct;
        public int LastSeenTick = -1;
        public bool WantsBeacon;
        public int LastBeaconTick;
        public int ActiveJobId;
        public bool HasTelemetry;
        public Vector3D Pos;
        public Vector3D Vel;
        public double MinerRadius;
        public int TelemetryTick;
    }

    sealed class WorkerRegistry
    {
        public readonly List<WorkerEntry> Workers = new List<WorkerEntry>(8);

        public WorkerEntry GetOrAdd(long workerPbId)
        {
            for (int i = 0; i < Workers.Count; i++)
            {
                if (Workers[i].WorkerPbId == workerPbId)
                    return Workers[i];
            }
            WorkerEntry w = new WorkerEntry();
            w.WorkerPbId = workerPbId;
            Workers.Add(w);
            return w;
        }

        public WorkerEntry FindByPb(long workerPbId)
        {
            for (int i = 0; i < Workers.Count; i++)
                if (Workers[i].WorkerPbId == workerPbId) return Workers[i];
            return null;
        }

        public WorkerEntry PickReadyWorker(MotherBlocks blocks, int nowTick)
        {
            // Prefer live Idle/Stopped undocked workers first (e.g. freshly recompiled at asteroid)
            for (int i = 0; i < Workers.Count; i++)
            {
                WorkerEntry w = Workers[i];
                if ((w.StateCode == 0 || w.StateCode == 14)
                    && w.LastSeenTick >= 0 && (nowTick - w.LastSeenTick) <= 600
                    && blocks.FindConnectorForGrid(w.WorkerGridId) == null)
                {
                    return w;
                }
            }
            // Otherwise pick a ready docked worker
            for (int i = 0; i < Workers.Count; i++)
            {
                WorkerEntry w = Workers[i];
                IMyShipConnector c = blocks.FindConnectorForGrid(w.WorkerGridId);
                if (c != null)
                {
                    w.MotherConnId = c.EntityId;
                    if (w.StateCode == 0 || w.StateCode == 1 || w.StateCode == 14)
                        return w;
                }
            }
            return null;
        }

        public bool AnyActiveOrReturning()
        {
            for (int i = 0; i < Workers.Count; i++)
            {
                int s = Workers[i].StateCode;
                if (Workers[i].WantsBeacon || (s >= 2 && s <= 13))
                    return true;
            }
            return false;
        }

        // Removes ghost entries that describe the same physical worker as 'live'
        // (same grid, or same dock connector/name while never or no longer heard from),
        // e.g. a persisted entry left behind after the worker PB was replaced/re-pasted.
        public void Dedupe(WorkerEntry live, int nowTick)
        {
            for (int i = Workers.Count - 1; i >= 0; i--)
            {
                WorkerEntry o = Workers[i];
                if (o == live) continue;
                bool stale = o.LastSeenTick < 0 || (nowTick - o.LastSeenTick) > 600;
                bool sameGrid = live.WorkerGridId != 0 && o.WorkerGridId == live.WorkerGridId;
                bool sameConn = stale && live.MotherConnId != 0 && o.MotherConnId == live.MotherConnId;
                bool sameName = stale && o.Name == live.Name;
                if (sameGrid || sameConn || sameName)
                {
                    if (!live.HasDockFrame && o.HasDockFrame)
                    {
                        live.HasDockFrame = true;
                        live.LocalApproachAxis = o.LocalApproachAxis;
                        live.LocalOffX = o.LocalOffX;
                        live.LocalOffY = o.LocalOffY;
                        live.LocalOffZ = o.LocalOffZ;
                        if (live.MotherConnId == 0) live.MotherConnId = o.MotherConnId;
                    }
                    Workers.RemoveAt(i);
                }
            }
        }

        public void Clear()
        {
            Workers.Clear();
        }

        public void Serialize(StringBuilder sb)
        {
            for (int i = 0; i < Workers.Count; i++)
            {
                WorkerEntry w = Workers[i];
                sb.Append("W|")
                  .Append(w.WorkerPbId).Append('|')
                  .Append(w.WorkerGridId).Append('|')
                  .Append(w.MotherConnId).Append('|')
                  .Append(AmsProtocol.SanitizeName(w.Name)).Append('|')
                  .Append(w.HasDockFrame ? 1 : 0).Append('|')
                  .Append(w.LocalApproachAxis).Append('|')
                  .Append(AmsProtocol.FmtD(w.LocalOffX)).Append('|')
                  .Append(AmsProtocol.FmtD(w.LocalOffY)).Append('|')
                  .Append(AmsProtocol.FmtD(w.LocalOffZ)).Append('\n');
            }
        }

        public void DeserializeLine(string line)
        {
            string[] p = line.Split('|');
            if (p.Length < 5 || p[0] != "W") return;
            long pbId, gridId, connId;
            if (!AmsProtocol.TryParseLong(p[1], out pbId)) return;
            if (!AmsProtocol.TryParseLong(p[2], out gridId)) return;
            if (!AmsProtocol.TryParseLong(p[3], out connId)) return;

            WorkerEntry w = GetOrAdd(pbId);
            w.WorkerGridId = gridId;
            w.MotherConnId = connId;
            w.Name = p[4];
            for (int i = Workers.Count - 1; i >= 0; i--)
                if (Workers[i] != w && gridId != 0 && Workers[i].WorkerGridId == gridId) Workers.RemoveAt(i);
            if (p.Length >= 10)
            {
                int hasF, axis;
                double ox, oy, oz;
                if (AmsProtocol.TryParseInt(p[5], out hasF)
                    && AmsProtocol.TryParseInt(p[6], out axis)
                    && AmsProtocol.TryParseDouble(p[7], out ox)
                    && AmsProtocol.TryParseDouble(p[8], out oy)
                    && AmsProtocol.TryParseDouble(p[9], out oz))
                {
                    w.HasDockFrame = (hasF != 0);
                    w.LocalApproachAxis = (axis >= 0 && axis <= 5) ? axis : 0;
                    w.LocalOffX = ox;
                    w.LocalOffY = oy;
                    w.LocalOffZ = oz;
                }
            }
        }
    }
}

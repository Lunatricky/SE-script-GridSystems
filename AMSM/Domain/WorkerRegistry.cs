using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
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
            public bool ShadowPhase;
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

            public int HoverSlot = -1;
            public double SpacingX;
            public double SpacingY;
            public bool HexHead = true;
            public double HoverClearance = 25.0;
            public double ReportedRadius;
            // Full hull size on the worker's Right/Up, from REG. 0 = not reported (older worker).
            public double HullW;
            public double HullH;
            // Hull reach from the drill center (left, right, down, up) and the row/column shifts this head needs. 0 = not reported.
            public double HullLeft, HullRight, HullDown, HullUp;
            public double RowShiftX, ColShiftY;
            // Drill-cut spacing data from REG: in-shaft reach (left, right, down, up), hull front/rear reach along the dig axis,
            // wide section [WideF, WideB] behind the drill center (none when WideB <= WideF) and half-block clearance. 0 = not reported.
            public double InL, InR, InD, InU, HullFwd, HullBack, WideF, WideB, Gap;
            // Drill-center depth from the job plane along the dig axis (STAT) and the neighbour stagger limits (LIM).
            public double PlaneDepth, NbMax, NbMin, SentNbMax, SentNbMin;
            public int PlaneTick = -9999, NbSentTick = -9999, NbActiveTick = -9999;

            // Shaft this worker was last given, kept after its result so it still blocks neighbours while backing out.
            public int HoldQ = -999;
            public int HoldR = -999;
            // Shaft the worker was backing out of when it was handed a different shaft.
            public int PrevHoldQ = -999;
            public int PrevHoldR = -999;
            public bool HasPrevHold;
            public bool HasHead;
            public bool HeadExcluded;
            public bool WantsDock;
            public int DockQueueTick = -1;
            public bool DockCleared;
            public int LastHoverTick = -9999;
            public int SentJob;
            public int SentQ = -999;
            public int SentR = -999;
            public int SentIdx;
            public double HovR;
            public double HovU;
            public double HovB;
            public Vector3D Lane;
            public bool HasSpot;
            public bool HoverCommanded;
            public bool HoverLatched;
        }

        sealed class WorkerRegistry
        {
            public readonly List<WorkerEntry> Workers = new List<WorkerEntry>(8);

            public WorkerEntry GetOrAdd(long workerPbId)
            {
                for (var i = 0; i < Workers.Cnt(); i++)
                {
                    if (Workers[i].WorkerPbId == workerPbId)
                        return Workers[i];
                }
                var w = new WorkerEntry();
                w.WorkerPbId = workerPbId;
                Workers.Add(w);
                return w;
            }

            public WorkerEntry FindByPb(long workerPbId)
            {
                for (var i = 0; i < Workers.Cnt(); i++)
                    if (Workers[i].WorkerPbId == workerPbId) return Workers[i];
                return null;
            }

            public bool Remove(long workerPbId)
            {
                if (workerPbId == 0) return false;
                for (var i = Workers.Cnt() - 1; i >= 0; i--)
                {
                    if (Workers[i].WorkerPbId != workerPbId) continue;
                    Workers.RemoveAt(i);
                    return true;
                }
                return false;
            }

            public bool AnyActiveOrReturning()
            {
                for (var i = 0; i < Workers.Cnt(); i++)
                {
                    var s = Workers[i].StateCode;
                    if (Workers[i].WantsBeacon || IsAirborneState(s))
                        return true;
                }
                return false;
            }

            // Removes ghost entries that describe the same physical worker as 'live'
            // (same grid, or same dock connector/name while never or no longer heard from),
            // e.g. a persisted entry left behind after the worker PB was replaced/re-pasted.
            public void Dedupe(WorkerEntry live, int nowTick)
            {
                for (var i = Workers.Cnt() - 1; i >= 0; i--)
                {
                    var o = Workers[i];
                    if (o == live) continue;
                    var stale = o.LastSeenTick < 0 || (nowTick - o.LastSeenTick) > 600;
                    var sameGrid = live.WorkerGridId != 0 && o.WorkerGridId == live.WorkerGridId;
                    var sameConn = stale && live.MotherConnId != 0 && o.MotherConnId == live.MotherConnId;
                    var sameName = stale && o.Name == live.Name;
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
                for (var i = 0; i < Workers.Cnt(); i++)
                {
                    var w = Workers[i];
                    sb.Ap("W|")
                      .Ap(w.WorkerPbId).Ap('|')
                      .Ap(w.WorkerGridId).Ap('|')
                      .Ap(w.MotherConnId).Ap('|')
                      .Ap(SanitizeName(w.Name)).Ap('|')
                      .Ap(w.HasDockFrame ? 1 : 0).Ap('|')
                      .Ap(w.LocalApproachAxis).Ap('|')
                      .Ap(FmtD(w.LocalOffX)).Ap('|')
                      .Ap(FmtD(w.LocalOffY)).Ap('|')
                      .Ap(FmtD(w.LocalOffZ)).Ap('|')
                      .Ap(w.HoverSlot).Ap('|')
                      .Ap(FmtD(w.SpacingX)).Ap('|')
                      .Ap(FmtD(w.SpacingY)).Ap('|')
                      .Ap(w.HexHead ? 1 : 0).Ap('|')
                      .Ap(FmtD(w.HoverClearance)).Ap('|')
                      .Ap(FmtD(w.ReportedRadius)).Ap('|')
                      .Ap(w.HasHead ? 1 : 0).Ap('|')
                      .Ap(FmtD(w.HullW)).Ap('|')
                      .Ap(FmtD(w.HullH)).Ap('\n');
                }
            }

            public void DeserializeLine(string line)
            {
                var p = line.Split('|');
                if (p.Length < 5 || p[0] != "W") return;
                long pbId, gridId, connId;
                if (!TryParseLong(p[1], out pbId)) return;
                if (!TryParseLong(p[2], out gridId)) return;
                if (!TryParseLong(p[3], out connId)) return;

                var w = GetOrAdd(pbId);
                w.WorkerGridId = gridId;
                w.MotherConnId = connId;
                w.Name = p[4];
                for (var i = Workers.Cnt() - 1; i >= 0; i--)
                    if (Workers[i] != w && gridId != 0 && Workers[i].WorkerGridId == gridId) Workers.RemoveAt(i);
                if (p.Length >= 10)
                {
                    int hasF, axis;
                    double ox, oy, oz;
                    if (TryParseInt(p[5], out hasF)
                        && TryParseInt(p[6], out axis)
                        && TryParseDouble(p[7], out ox)
                        && TryParseDouble(p[8], out oy)
                        && TryParseDouble(p[9], out oz))
                    {
                        w.HasDockFrame = (hasF != 0);
                        w.LocalApproachAxis = (axis >= 0 && axis <= 5) ? axis : 0;
                        w.LocalOffX = ox;
                        w.LocalOffY = oy;
                        w.LocalOffZ = oz;
                    }
                }
                if (p.Length >= 17)
                {
                    int slot, hex, head;
                    double sx, sy, hc, rad;
                    if (TryParseInt(p[10], out slot)
                        && TryParseDouble(p[11], out sx)
                        && TryParseDouble(p[12], out sy)
                        && TryParseInt(p[13], out hex)
                        && TryParseDouble(p[14], out hc)
                        && TryParseDouble(p[15], out rad)
                        && TryParseInt(p[16], out head))
                    {
                        w.HoverSlot = slot;
                        w.SpacingX = sx;
                        w.SpacingY = sy;
                        w.HexHead = hex != 0;
                        w.HoverClearance = hc >= 5.0 ? hc : 25.0;
                        w.ReportedRadius = rad;
                        w.HasHead = head != 0 && sx > 1.5 && sy > 1.5;
                    }
                }
                if (p.Length >= 19)
                {
                    double hw, hh;
                    if (TryParseDouble(p[17], out hw) && hw > 0.5) w.HullW = hw;
                    if (TryParseDouble(p[18], out hh) && hh > 0.5) w.HullH = hh;
                }
            }
        }
    }
}

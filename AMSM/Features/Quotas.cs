using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    sealed class VeinMark
    {
        // Non-stone ore bits of one 5 km cluster (bit order as AmsProtocol.OreName).
        public int OreMask;
        public double X;
        public double Y;
        public double Z;
        public bool Sent;
    }

    partial class Program
    {
        // Standard refinery, no modules. Stone also yields iron, nickel, and silicon.
        const int VeinCap = 40;
        // One catalog GPS per asteroid / cluster: marks within this distance merge.
        const double CatalogClusterRadius = 5000.0;
        const int StoneBit = 1;

        int _jobOreMask;
        int _oreArmTick = -1;
        int _jobLimit = -1;
        double _jobPct = -1;
        string _jobEta = "";
        bool _stopForQuota;
        bool _quotaHavePrev;
        int _quotaPrevTick = -1;
        int _nextQuotaTick;

        readonly double[] _have = new double[AmsProtocol.OreCount];
        readonly double[] _rate = new double[AmsProtocol.OreCount];
        readonly double[] _prevHave = new double[AmsProtocol.OreCount];
        readonly double[] _oreAmt = new double[AmsProtocol.OreCount];
        readonly double[] _ingAmt = new double[AmsProtocol.OreCount];
        readonly List<VeinMark> _veins = new List<VeinMark>(VeinCap);
        readonly List<IMyTerminalBlock> _invBlocks = new List<IMyTerminalBlock>(256);
        readonly List<MyInventoryItem> _invItems = new List<MyInventoryItem>(64);
        readonly StringBuilder _qsb = new StringBuilder(1024);

        static double YieldOf(int index)
        {
            switch (index)
            {
                case 0: return 0.014;
                case 1: return 0.70;
                case 2: return 0.40;
                case 3: return 0.30;
                case 4: return 0.007;
                case 5: return 0.70;
                case 6: return 0.10;
                case 7: return 0.01;
                case 8: return 0.005;
                case 9: return 0.01;
                default: return 0;
            }
        }

        void ClearJobOres()
        {
            _jobOreMask = 0;
            _jobPct = -1;
            _jobEta = "";
            _jobLimit = -1;
            _oreArmTick = _tick + 60;
            for (int i = 0; i < AmsProtocol.OreCount; i++)
                _rate[i] = 0;
        }

        void PrimeQuotas()
        {
            SampleInventories();
            for (int i = 0; i < AmsProtocol.OreCount; i++)
                _prevHave[i] = _have[i];
            _quotaPrevTick = _tick;
            _quotaHavePrev = true;
            _nextQuotaTick = 300;
        }

        void TickQuotas()
        {
            if (!_quotaHavePrev || _tick >= _nextQuotaTick)
            {
                SampleInventories();
                UpdateRates();
                _nextQuotaTick = _tick + 300;
            }
            UpdateJobReadout();
        }

        void SampleInventories()
        {
            for (int i = 0; i < AmsProtocol.OreCount; i++)
            {
                _oreAmt[i] = 0;
                _ingAmt[i] = 0;
            }
            if (GridTerminalSystem == null) return;
            _invBlocks.Clear();
            GridTerminalSystem.GetBlocksOfType<IMyTerminalBlock>(_invBlocks);
            for (int b = 0; b < _invBlocks.Count; b++)
            {
                IMyTerminalBlock block = _invBlocks[b];
                if (block == null || block.Closed || block.InventoryCount <= 0 || !block.IsSameConstructAs(Me))
                    continue;
                int n = block.InventoryCount;
                for (int k = 0; k < n; k++)
                {
                    IMyInventory inv = block.GetInventory(k);
                    if (inv == null) continue;
                    _invItems.Clear();
                    inv.GetItems(_invItems);
                    for (int t = 0; t < _invItems.Count; t++)
                    {
                        MyItemType type = _invItems[t].Type;
                        int idx = AmsProtocol.OreIndex(type.SubtypeId.ToString());
                        if (idx < 0) continue;
                        double amt = (double)_invItems[t].Amount;
                        if (type.TypeId == "MyObjectBuilder_Ore")
                            _oreAmt[idx] += amt;
                        else if (type.TypeId == "MyObjectBuilder_Ingot")
                            _ingAmt[idx] += amt;
                    }
                }
            }
            for (int i = 0; i < AmsProtocol.OreCount; i++)
                _have[i] = _ingAmt[i] + _oreAmt[i] * YieldOf(i);
            _have[1] += _oreAmt[0] * 0.03;
            _have[2] += _oreAmt[0] * 0.0024;
            _have[5] += _oreAmt[0] * 0.004;
        }

        void UpdateRates()
        {
            if (!_quotaHavePrev)
            {
                for (int i = 0; i < AmsProtocol.OreCount; i++)
                    _prevHave[i] = _have[i];
                _quotaPrevTick = _tick;
                _quotaHavePrev = true;
                return;
            }
            double dtMin = (_tick - _quotaPrevTick) / 3600.0;
            _quotaPrevTick = _tick;
            if (dtMin < 0.03 || dtMin > 2.0)
            {
                for (int i = 0; i < AmsProtocol.OreCount; i++)
                    _prevHave[i] = _have[i];
                return;
            }
            for (int i = 0; i < AmsProtocol.OreCount; i++)
            {
                double inst = (_have[i] - _prevHave[i]) / dtMin;
                if (inst < 0) inst = 0;
                _rate[i] = _rate[i] * 0.7 + inst * 0.3;
                _prevHave[i] = _have[i];
            }
        }

        void UpdateJobReadout()
        {
            _jobPct = -1;
            _jobEta = "";
            _jobLimit = -1;
            if (_jobOreMask == 0) return;
            double minPct = 2;
            double maxEta = -1;
            bool any = false;
            bool unmet = false;
            bool unknown = false;
            int limit = -1;
            for (int i = 0; i < AmsProtocol.OreCount; i++)
            {
                if ((_jobOreMask & (1 << i)) == 0) continue;
                double quota = _cfg.Quota[i];
                if (quota <= 0) continue;
                any = true;
                double pct = _have[i] / quota;
                if (pct < minPct)
                {
                    minPct = pct;
                    limit = i;
                }
                double need = quota - _have[i];
                if (need > 0.5)
                {
                    unmet = true;
                    if (_rate[i] <= 0.01)
                        unknown = true;
                    else
                    {
                        double mins = need / _rate[i];
                        if (mins > maxEta) maxEta = mins;
                    }
                }
            }
            if (!any) return;
            if (minPct < 0) minPct = 0;
            if (minPct > 1) minPct = 1;
            _jobPct = minPct * 100.0;
            _jobLimit = limit;
            if (!unmet) _jobEta = "0m";
            else if (unknown || maxEta < 0) _jobEta = "--";
            else _jobEta = FormatEta(maxEta);
        }

        bool QuotaReached()
        {
            if (_jobOreMask == 0) return false;
            bool any = false;
            for (int i = 0; i < AmsProtocol.OreCount; i++)
            {
                if ((_jobOreMask & (1 << i)) == 0) continue;
                double quota = _cfg.Quota[i];
                if (quota <= 0) continue;
                any = true;
                if (_have[i] + 0.5 < quota) return false;
            }
            return any;
        }

        void NoteReportedOre(WorkerEntry w, int mask)
        {
            if (w == null || mask == 0) return;
            // Repeated status from the previous job is still in flight for a short stretch.
            if (_tick < _oreArmTick) return;
            if (!_plan.Active && !_jobClosing) return;
            int neu = mask & ~_jobOreMask;
            // Catalog sees every non-stone report (not only new job bits), so a later job or an
            // already known ore at another asteroid still lands in its 5 km cluster.
            if (_cfg.Catalog && CatalogReport(mask & ~StoneBit, w))
                Save();
            if (neu == 0) return;
            _jobOreMask |= neu;
            _displayDirty = true;
            Save();
        }

        Vector3D VeinMarkPos(WorkerEntry w)
        {
            int q;
            int r;
            int idx;
            if (_plan.HasFrame && _plan.TryGetOwner(w.WorkerPbId, out q, out r, out idx))
                return _plan.CellWorld(q, r);
            if (_plan.HasFrame && w.SentQ != -999 && w.SentR != -999)
                return _plan.CellWorld(w.SentQ, w.SentR);
            if (_plan.HasFrame)
                return _plan.Origin;
            if (w.HasTelemetry)
                return w.Pos;
            return Me.GetPosition();
        }

        // Returns true when the catalog changed (new cluster or new ore bit in a cluster).
        bool CatalogReport(int cleanMask, WorkerEntry w)
        {
            cleanMask &= ((1 << AmsProtocol.OreCount) - 1) & ~StoneBit;
            if (cleanMask == 0) return false;
            Vector3D pos = VeinMarkPos(w);
            bool changed = AddCatalog(cleanMask, pos.X, pos.Y, pos.Z, false);
            SendPendingVeins();
            return changed;
        }

        int FindCluster(double x, double y, double z)
        {
            int best = -1;
            double bestD = CatalogClusterRadius * CatalogClusterRadius;
            for (int i = 0; i < _veins.Count; i++)
            {
                VeinMark v = _veins[i];
                double dx = v.X - x;
                double dy = v.Y - y;
                double dz = v.Z - z;
                double d = dx * dx + dy * dy + dz * dz;
                if (d <= bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            return best;
        }

        // Merges into the nearest cluster within 5 km, else starts a new cluster.
        // A merged cluster is re-broadcast only when it gains a brand-new non-stone ore bit.
        bool AddCatalog(int cleanMask, double x, double y, double z, bool sent)
        {
            int at = FindCluster(x, y, z);
            if (at >= 0)
            {
                VeinMark e = _veins[at];
                if ((cleanMask & ~e.OreMask) == 0) return false;
                e.OreMask |= cleanMask;
                e.Sent = false;
                return true;
            }
            VeinMark mark = new VeinMark();
            mark.OreMask = cleanMask;
            mark.X = x;
            mark.Y = y;
            mark.Z = z;
            mark.Sent = sent;
            _veins.Add(mark);
            if (_veins.Count > VeinCap)
                _veins.RemoveAt(0);
            return true;
        }

        // New saves: G|M|mask|x|y|z|sent. Old saves: G|ore|x|y|z|sent (one ore index per line).
        void LoadVeinLine(string line)
        {
            string[] p = line.Split('|');
            bool modern = p.Length > 1 && p[1] == "M";
            int k = modern ? 3 : 2;
            int ore;
            double x;
            double y;
            double z;
            if (p.Length < k + 3) return;
            if (!AmsProtocol.TryParseInt(p[k - 1], out ore)) return;
            if (!AmsProtocol.TryParseDouble(p[k], out x)) return;
            if (!AmsProtocol.TryParseDouble(p[k + 1], out y)) return;
            if (!AmsProtocol.TryParseDouble(p[k + 2], out z)) return;
            int mask;
            if (modern) mask = ore;
            else
            {
                if (ore < 0 || ore >= AmsProtocol.OreCount) return;
                mask = 1 << ore;
            }
            // Strip Stone; Stone-only entries disappear. Old nearby marks fold into 5 km clusters.
            mask &= ((1 << AmsProtocol.OreCount) - 1) & ~StoneBit;
            if (mask == 0) return;
            // Old saves without the sent flag count as sent, so a reload never re-broadcasts them.
            bool sent = p.Length < k + 4 || p[k + 3] != "0";
            int at = FindCluster(x, y, z);
            if (at < 0)
            {
                AddCatalog(mask, x, y, z, sent);
                return;
            }
            VeinMark e = _veins[at];
            int added = mask & ~e.OreMask;
            e.OreMask |= mask;
            // Never broadcast on load for ores that were already sent as their own old GPS.
            if (!sent && added != 0) e.Sent = false;
        }

        void AppendCatalogStorage(StringBuilder sb)
        {
            sb.Append("O|").Append(_jobOreMask).Append('\n');
            for (int i = 0; i < _veins.Count; i++)
            {
                VeinMark v = _veins[i];
                sb.Append("G|M|").Append(v.OreMask).Append('|')
                  .Append(AmsProtocol.FmtD(v.X)).Append('|')
                  .Append(AmsProtocol.FmtD(v.Y)).Append('|')
                  .Append(AmsProtocol.FmtD(v.Z)).Append('|').Append(v.Sent ? '1' : '0').Append('\n');
            }
        }

        // Real GPS in the game: a Broadcast Controller on the mother sends the GPS string to chat,
        // which puts it in the recipients' GPS list (grey until they save it). Without a Broadcast
        // Controller the mark stays unsent and is retried on the next slow tick.
        // First working Broadcast Controller with a chat component on the construct, or null.
        IMyChatBroadcastControllerComponent FindChatBroadcast()
        {
            IMyChatBroadcastControllerComponent chat = PickChatBroadcast();
            if (chat != null) return chat;
            // Nothing usable in the cached list (added later, or all damaged/off): rescan once and retry.
            _alert = _blocks.Scan(GridTerminalSystem, Me, _cfg);
            return PickChatBroadcast();
        }

        // First working Broadcast Controller with a chat component on the cached construct list, or null.
        IMyChatBroadcastControllerComponent PickChatBroadcast()
        {
            IMyChatBroadcastControllerComponent chat = null;
            for (int b = 0; b < _blocks.Broadcasts.Count && chat == null; b++)
            {
                IMyBroadcastController bc = _blocks.Broadcasts[b];
                if (bc == null || bc.Closed || !bc.IsWorking) continue;
                IMyChatBroadcastControllerComponent c;
                if (bc.Components.TryGet<IMyChatBroadcastControllerComponent>(out c))
                    chat = c;
            }
            return chat;
        }

        // Shared GPS sender for automatic pending broadcasts and the Catalog menu.
        // mode -1: every saved cluster; mode -2: only unsent clusters; mode >= 0: that one cluster.
        // Faction-only while sending so enemies never receive the ore GPS; the previous
        // BroadcastTarget is always restored right after, in the finally block.
        int SendCatalogGps(IMyChatBroadcastControllerComponent chat, int mode)
        {
            BroadcastTarget prevTarget = chat.BroadcastTarget;
            bool prevAntenna = chat.UseAntenna;
            int sent = 0;
            try
            {
                chat.BroadcastTarget = BroadcastTarget.Faction;
                // UseAntenna defaults to true: with an antenna on the grid the message only reaches
                // antenna receivers, which can skip the seated player. Local grid delivery reaches
                // everyone seated on the construct.
                chat.UseAntenna = false;
                for (int i = 0; i < _veins.Count; i++)
                {
                    if (mode == -2)
                    {
                        if (_veins[i].Sent) continue;
                    }
                    else if (mode >= 0 && i != mode) continue;
                    _qsb.Clear();
                    AppendGps(_qsb, i);
                    chat.SendMessage(_qsb.ToString());
                    _veins[i].Sent = true;
                    sent++;
                }
            }
            finally
            {
                chat.BroadcastTarget = prevTarget;
                chat.UseAntenna = prevAntenna;
            }
            return sent;
        }

        // Catalog menu: index < 0 broadcasts every saved cluster GPS, else just that cluster.
        void BroadcastCatalogGps(int index)
        {
            if (_veins.Count == 0)
            {
                _lastAction = "Catalog empty";
                return;
            }
            if (index >= _veins.Count) return;
            IMyChatBroadcastControllerComponent chat = FindChatBroadcast();
            if (chat == null)
            {
                _lastAction = "No Broadcast Controller";
                return;
            }
            int sent = SendCatalogGps(chat, index);
            if (sent > 0) Save();
            if (index < 0) _lastAction = "Broadcast " + sent.ToString() + " GPS(s)";
            else _lastAction = "Broadcast " + VeinLabel(index);
        }

        void SendPendingVeins()
        {
            IMyChatBroadcastControllerComponent chat = FindChatBroadcast();
            if (chat == null) return;
            // Only touch the block when something is waiting to be sent.
            bool pending = false;
            for (int i = 0; i < _veins.Count; i++)
            {
                if (!_veins[i].Sent) { pending = true; break; }
            }
            if (!pending) return;
            if (SendCatalogGps(chat, -2) > 0) Save();
        }

        // Periodic-table symbols; Uranium is Ur as Daniel writes it. Stone is never listed.
        static string OreSymbol(int index)
        {
            switch (index)
            {
                case 1: return "Fe";
                case 2: return "Ni";
                case 3: return "Co";
                case 4: return "Mg";
                case 5: return "Si";
                case 6: return "Ag";
                case 7: return "Au";
                case 8: return "Pt";
                case 9: return "Ur";
                default: return "";
            }
        }

        // e.g. "AMS Fe Ni Si"
        string VeinLabel(int index)
        {
            // Own builder: callers append the label into _qsb.
            StringBuilder sb = new StringBuilder(24);
            sb.Append("AMS");
            int mask = _veins[index].OreMask;
            for (int i = 1; i < AmsProtocol.OreCount; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                sb.Append(' ').Append(OreSymbol(i));
            }
            return sb.ToString();
        }

        // Catalog GPS coordinates are shown as whole meters.
        static string GpsMeter(double v)
        {
            return ((long)Math.Round(v, MidpointRounding.AwayFromZero)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        void AppendGpsCoords(StringBuilder sb, int index)
        {
            VeinMark v = _veins[index];
            sb.Append(GpsMeter(v.X)).Append(':').Append(GpsMeter(v.Y)).Append(':').Append(GpsMeter(v.Z));
        }

        void AppendGps(StringBuilder sb, int index)
        {
            sb.Append("GPS:").Append(VeinLabel(index)).Append(':');
            AppendGpsCoords(sb, index);
            sb.Append(':');
        }

        // Catalog menu tile value: just the rounded coordinates, so the line stays short and scales up.
        void AppendGpsTileCoords(StringBuilder sb, int index)
        {
            VeinMark v = _veins[index];
            sb.Append(GpsMeter(v.X)).Append(", ").Append(GpsMeter(v.Y)).Append(", ").Append(GpsMeter(v.Z));
        }
        string BuildQuotaText()
        {
            _qsb.Clear();
            for (int i = 0; i < AmsProtocol.OreCount; i++)
            {
                _qsb.Append(AmsProtocol.OreName(i)).Append("  ").Append(FormatQty(_have[i])).Append(" / ");
                if (_cfg.Quota[i] <= 0) _qsb.Append("--");
                else _qsb.Append(FormatQty(_cfg.Quota[i]));
                _qsb.Append('\n');
            }
            _qsb.Append("Catalog: ").Append(_cfg.Catalog ? "on" : "off").Append('\n');
            for (int i = 0; i < _veins.Count; i++)
            {
                AppendGps(_qsb, i);
                _qsb.Append('\n');
            }
            return _qsb.ToString();
        }

        static string FormatQty(double v)
        {
            if (v < 0) v = 0;
            return v.ToString("0");
        }

        static string FormatAmt(double v)
        {
            if (v < 0) v = 0;
            if (v >= 10000000) return (v / 1000000.0).ToString("0") + "M";
            if (v >= 1000000) return (v / 1000000.0).ToString("0.0") + "M";
            if (v >= 1000) return (v / 1000.0).ToString("0") + "k";
            return v.ToString("0");
        }

        static string FormatEta(double mins)
        {
            if (mins < 1) return "<1m";
            if (mins < 90) return mins.ToString("0") + "m";
            double hours = mins / 60.0;
            if (hours < 48) return hours.ToString("0.0") + "h";
            return (hours / 24.0).ToString("0.0") + "d";
        }
    }
}

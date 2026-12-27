using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        int salvoCount = 1, waveLaunched;
        double ringDist = 4000, engageDist = 2500, followDist = 4500, ringSpeed = 100, nextBcast = -99;
        // IGC tick burst: Keen only delivers a broadcast that is repeated on consecutive ticks, so every
        // mother transmission is queued and resent each tick (Update1) for TxTicks, then back to Update10.
        readonly List<string> txMsgs = new List<string>();
        int txLeft, txTicks = 12;
        bool silentGo;

        Vector3D tgt, tgtVel, ringCenter;
        readonly List<double> waveEta = new List<double>();

        readonly Dictionary<int, double> slotAccel = new Dictionary<int, double>();
        readonly Dictionary<int, double> slotBrake = new Dictionary<int, double>();
        readonly Dictionary<int, bool> slotRev = new Dictionary<int, bool>();



        // A salvo wave of 1 is a plain fire; natural gravity at the mother makes the ring fall back to Direct.
        bool SpreadWave()
        {
            return spread && salvoCount > 1 && !MotherGravity();
        }


        string WaveLabel()
        {
            if (!spread) return "Direct";
            if (MotherGravity()) return "Salvo->Direct (gravity) " + waveLaunched + "/" + salvoCount;
            if (salvoCount <= 1) return "Salvo 1";
            return "salvo " + waveLaunched + "/" + salvoCount + " launched, " + WaveReported() + " holding" + (waveGo ? " GO" : "");
        }


        void ResetWave()
        {
            spread = false; waveGo = false; waveWaitMore = false;
            waveLaunched = 0; waveEta.Clear(); queue = 0; salvoCount = 1;
            lcdDirty = true;
        }


        void CancelWave()
        {
            ResetWave();
            Save();
        }


        // Keep firing Ready missiles until the wave has launched N (salvo all does not wait).
        void SalvoFill()
        {
            if (!spread || waveGo || !waveWaitMore) return;
            if (waveLaunched >= salvoCount || queue > 0) return;
            if (!hasTgt) return;
            int left = salvoCount - waveLaunched;
            int now = ReadyCount();
            if (now <= 0) return;
            queue = Math.Min(now, left);
            queueGps = TargetGps();
            lcdDirty = true;
        }


        // Docked group: sum slim-block mass (not the whole connected construct) and classify thrusters like the missile does.
        void SamplePerf(IMyBlockGroup g, int n)
        {
            if (n < 0) return;
            g.GetBlocks(gblocks);
            IMyShipController rc = null;
            foreach (var b in gblocks)
            {
                var c = b as IMyShipController;
                if (c != null && c.IsFunctional && (rc == null || c is IMyRemoteControl)) rc = c;
            }
            double mass = 0, fwd = 0, rev = 0;
            Vector3D f = rc != null ? rc.WorldMatrix.Forward : Me.WorldMatrix.Forward;
            foreach (var b in gblocks)
            {
                var slim = b.CubeGrid.GetCubeBlock(b.Position);
                if (slim != null) mass += slim.Mass;
                var th = b as IMyThrust;
                if (th == null || !th.IsFunctional) continue;
                double d = Vector3D.Dot(th.WorldMatrix.Backward, f);
                if (d > 0.9) fwd += th.MaxEffectiveThrust;
                else if (d < -0.9) rev += th.MaxEffectiveThrust;
            }
            if (mass < 1 || fwd <= 0) { slotAccel.Remove(n); slotBrake.Remove(n); slotRev.Remove(n); return; }
            slotAccel[n] = fwd / mass;
            bool hasRev = rev > 0;
            slotRev[n] = hasRev;
            slotBrake[n] = (hasRev ? rev : fwd) / mass;
        }


        // Time to reach the ring slot from rest: boost, accelerate to RingSpeed, cruise, brake to a stop.
        // No rear thrust: add FlipTime for the flip-and-burn. Short trips use a triangular speed profile.
        double TravelTime(double dist, int n)
        {
            double aF = defAccel, aB = defBrake; bool rev = false;
            double v;
            if (n >= 0 && slotAccel.TryGetValue(n, out v) && v > 0) aF = v;
            if (n >= 0 && slotBrake.TryGetValue(n, out v) && v > 0) aB = v;
            if (n >= 0 && slotRev.TryGetValue(n, out rev)) { } else rev = false;
            aF = Math.Max(aF, 0.1); aB = Math.Max(aB, 0.1);
            double vmax = ringSpeed;
            double flip = rev ? 0 : flipTime;
            double tb = boostTime;
            double vb = Math.Min(vmax, aF * tb);
            double db = aF * tb <= vmax ? 0.5 * aF * tb * tb : vmax * tb - vmax * vmax / (2 * aF);
            double dAcc = (vmax * vmax - vb * vb) / (2 * aF);
            double tAcc = (vmax - vb) / aF;
            double dBr = vmax * vmax / (2 * aB);
            double tBr = vmax / aB + flip;
            double rest = dist - db - dAcc - dBr;
            if (rest >= 0) return tb + tAcc + rest / vmax + tBr;
            double peak2 = 2 * Math.Max(0, dist) / (1 / aF + 1 / aB);
            double peak = Math.Min(vmax, Math.Sqrt(peak2));
            return tb + peak / aF + peak / aB + flip;
        }


        string SalvoPayload(string gpsStr, IMyBlockGroup g)
        {
            if (waveGo) { waveGo = false; waveLaunched = 0; waveEta.Clear(); }
            string s = "";
            if (SpreadWave())
            {
                int slot = salvoCount > 0 ? waveLaunched % salvoCount : 0;
                // eta: s from this launch until every missile launched so far (this one included) is
                // estimated on the ring. The missile self-releases after eta + SelfGoMargin (stealth fallback).
                int n = g != null ? GroupNumber(g) : -1;
                if (g != null) SamplePerf(g, n);
                double end = t + TravelTime(hasTgt ? Vector3D.Distance(Me.GetPosition(), MotherSlot(slot)) : 0, n);
                for (int i = 0; i < waveEta.Count; i++) if (waveEta[i] > end) end = waveEta[i];
                s = "spread slot:" + slot + " slots:" + salvoCount
                    + " ring:" + F(ringDist) + " engage:" + F(engageDist) + " follow:" + F(followDist)
                    + " eta:" + (end - t).ToString("0.0").Replace(',', '.');
            }
            if (gpsStr != null && gpsStr != "") s += (s == "" ? "" : " ") + gpsStr;
            else if (hasTgt) s += (s == "" ? "" : " ") + TargetGps();
            return s;
        }


        Vector3D MotherSlot(int slot)
        {
            Vector3D axis = tgt - Me.GetPosition();
            if (axis.LengthSquared() < 1) axis = Vector3D.Up;
            axis = Vector3D.Normalize(axis);
            Vector3D u = Vector3D.Cross(axis, Vector3D.Up);
            if (u.LengthSquared() < 1e-4) u = Vector3D.Cross(axis, Vector3D.Right);
            u = Vector3D.Normalize(u);
            Vector3D v = Vector3D.Normalize(Vector3D.Cross(axis, u));
            double ang = 2 * Math.PI * slot / Math.Max(1, salvoCount);
            return ringCenter + (Math.Cos(ang) * u + Math.Sin(ang) * v) * ringDist;
        }


        void NoteLaunch(IMyBlockGroup g)
        {
            int slot = salvoCount > 0 ? waveLaunched % Math.Max(1, salvoCount) : 0;
            if (g != null) SamplePerf(g, GroupNumber(g));
            double dist = hasTgt ? Vector3D.Distance(Me.GetPosition(), MotherSlot(slot)) : 0;
            waveEta.Add(t + TravelTime(dist, g != null ? GroupNumber(g) : -1));
            waveLaunched++;
            lcdDirty = true;
            Save();
        }


        int WaveReported()
        {
            int n = 0;
            for (int i = 0; i < waveEta.Count; i++) if (t >= waveEta[i]) n++;
            return n;
        }


        // Queue a broadcast. The antenna is switched on first; the burst runs one extra tick so it can take effect.
        void Tx(string m)
        {
            TxReady();
            if (!txMsgs.Contains(m)) txMsgs.Add(m);
            txLeft = txTicks + 1;
            Runtime.UpdateFrequency = UpdateFrequency.Update1 | UpdateFrequency.Update10;
        }


        // Called every tick while a burst is pending (cheap path in Main).
        void TxTick()
        {
            if (txLeft <= 0) return;
            for (int i = 0; i < txMsgs.Count; i++) IGC.SendBroadcastMessage(tag, txMsgs[i], TransmissionDistance.AntennaRelay);
            if (--txLeft > 0) return;
            txMsgs.Clear();
            TxIdle();
            Runtime.UpdateFrequency = UpdateFrequency.Update10;
        }


        void SendGo() { Tx("SALVO|GO"); }


        void SalvoTick()
        {
            if (!SpreadWave() || !hasTgt) return;
            if (!hasRing) { ringCenter = tgt; hasRing = true; }
            double sep = Vector3D.Distance(tgt, ringCenter);
            double nearRing = Math.Abs(sep - ringDist);
            bool engage = nearRing < engageDist;
            bool fleeing = Vector3D.Dot(tgtVel, tgt - ringCenter) > 0;
            if (!engage && sep > followDist && (fleeing || tgtVel.LengthSquared() < 0.25))
            { ringCenter = tgt; }

            int reported = WaveReported();
            bool allIn = waveLaunched >= salvoCount && reported >= salvoCount;
            if (!waveGo && waveLaunched > 0 && (allIn || (engage && reported > 0)))
            {
                waveGo = true;
                if (!silentGo) SendGo(); // SilentGo: the missiles self-release on their eta
                msg = "salvo GO " + reported + "/" + salvoCount;
                lcdDirty = true;
                Save();
            }
            if (t >= nextBcast)
            {
                nextBcast = t + 1;
                // TGT replaces any older TGT still queued so a burst carries only the latest target.
                for (int i = txMsgs.Count - 1; i >= 0; i--) if (txMsgs[i].StartsWith("SALVO|TGT|")) txMsgs.RemoveAt(i);
                Tx("SALVO|TGT|" + F(tgt.X) + "|" + F(tgt.Y) + "|" + F(tgt.Z) + "|" + F(tgtVel.X) + "|" + F(tgtVel.Y) + "|" + F(tgtVel.Z));
                if (waveGo && !silentGo) SendGo();
            }
        }
    }
}

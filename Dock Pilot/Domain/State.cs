using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Run state. Storage: "I|<PB id>" stamp, "P|state|carrier PB|connector|frame|axis|up axis".
        int _st, _tick, _stTick, _reqStart, _lastGrant = -99999, _lastReq = -99999, _lastSta = -99999, _offAt = -1, _handTries, _scanAt;
        long _dcId, _conn;
        int _slot = -1;
        Vector3D _spot;
        string _note = "", _handArg;

        // Beacon (AMSW names)
        bool _hasBeacon, _bcnHasObb, _bcnHasMotherBounds;
        int _bcnTick = -99999, _bcnReady;
        long _bcnConn, _motherGridId;
        Vector3D _bcnPos, _bcnFwd = VFw, _bcnUp = VUp, _bcnVel, _bcnMotherCenter, _bcnObbF = VFw, _bcnObbU = VUp, _bcnObbH, _bcnRotVel, _mAccV;
        double _bcnAngSpeed, _bcnMotherRadius, _bcnClearDist, _mAcc, _beaconJumpErr;

        // Own connector frame, final descent, detour around the carrier, launch
        bool _hasDockFrame, _motherDetourActive, _motherTightTier, _hasMotherDetourWp, _motherDetourWpTight;
        int _dockAxis, _dockUpAxis, _fdHold, _dockStableTicks, _undockWarm, _sensorSettleUntil;
        Vector3D _fdRel, _motherDetourWpLocal, _undockStart, _undockAxis, _undockFwd = VFw, _undockUp = VUp, _motherDodgeDir;
        double _undockDist;
        // Way in (AMSW transit to mother), mother dodge, rock cooldown
        bool _transit, _noseFwd, _motherDodgeActive;
        int _lastClusterRockTick = -99999;
        int _progAt, _progStage;
        double _progBest = -1;
        Vector3D _progGoal;
        bool _progEcho;
        readonly TransitAvoidance _avoid = new TransitAvoidance();
        readonly List<MyDetectedEntityInfo> _rockBuf = new List<MyDetectedEntityInfo>();

        bool Active() { return _st != DockMsg.StIdle && _st != DockMsg.StDocked; }

        void SetState(int st)
        {
            if (_st == st) return;
            _st = st;
            _stTick = _tick;
            _dockStableTicks = 0;
            _fdHold = 0;
            _sensorSettleUntil = _tick + 12;
            _echoAt = 0;
            SendStatus();
        }

        string SaveState()
        {
            return StampLine() + "\nP|" + _st + "|" + _dcId + "|" + _conn + "|" + (_hasDockFrame ? 1 : 0) + "|" + _dockAxis + "|" + _dockUpAxis + "\n";
        }

        void LoadState()
        {
            if (CopiedStorage()) { Storage = ""; return; }
            foreach (var line in (Storage ?? "").Split('\n'))
            {
                var p = line.Trim().Split('|');
                if (p.Length < 7 || p[0] != "P") continue;
                int st, a, u;
                long dc, cn;
                if (int.TryParse(p[1], out st)) _st = st;
                if (long.TryParse(p[2], out dc)) _dcId = dc;
                if (long.TryParse(p[3], out cn)) _conn = cn;
                _hasDockFrame = p[4] == "1";
                if (int.TryParse(p[5], out a)) _dockAxis = a;
                if (int.TryParse(p[6], out u)) _dockUpAxis = u;
            }
            // A reload mid-flight asks again (the grant comes back); launch restarts as idle (the drone script flies).
            if (_st >= DockMsg.StWait && _st <= DockMsg.StFinal) _st = DockMsg.StRequest;
            if (_st == DockMsg.StLaunch) _st = DockMsg.StIdle;
            _reqStart = 0;
        }
    }
}

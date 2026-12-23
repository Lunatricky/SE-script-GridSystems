using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    sealed class WorkerSettings
    {
        const string HeaderPrefix = "AMSW: ";
        const string LegacySec = "AMSW";
        const string LegacyTagSec = "Tags";

        const string SecComms = "AMSW Comms";
        const string SecTransit = "AMSW Transit";
        const string SecMining = "AMSW Mining";
        const string SecSafety = "AMSW Safety & Resume";
        const string SecDock = "AMSW Docking";
        const string SecTags = "AMSW Tags";

        readonly MyIni _ini = new MyIni();
        readonly List<string> _snapSec = new List<string>(48);
        readonly List<string> _snapKey = new List<string>(48);
        readonly List<string> _snapVal = new List<string>(48);
        readonly List<string> _secBuf = new List<string>(16);
        readonly List<MyIniKey> _keyBuf = new List<MyIniKey>(48);

        public string ChannelTag = AmsProtocol.DefaultTag;
        public string ReferenceTag = "";
        public string SensorTag = "";
        public string DockConnectorTag = "";
        public string EjectorTag = "";
        public string DrillTag = "";
        public string CargoTag = "";
        public string LcdTag = "[AMS]";
        public string IgnoreTag = "ignore";
        public int TxTicks = 12;

        public double CruiseSpeed = 20.0;
        public double OpenSpaceSpeed = 80.0;
        public double InsideObbMaxSpeed = 3.5;
        public double MineSpeed = 0.3;
        public double RockApproachSpeed = 6.0;
        public double ClearSpeed = 1.2;
        public double ClearMargin = 0.0;
        public double BackoutSpeed = 3.0;
        public double ShaftThrustCapPct = 25.0;
        public double ShaftMaxAccel = 2.5;
        public double ApproachDist = 50.0;
        public double HoverClearance = 25.0;
        public double ShadowMinClearance = 40.0;
        public double ShadowMaxClearance = 150.0;
        public double AsteroidClearDist = 150.0;
        public double UndockDist = 14.0;
        public double DepleteDist = 3.0;
        public double StoneOnlyDist = 1.5;
        public double MaxStonePct = 70.0;
        public double StuckSec = 20.0;
        public double DrillFullPct = 95.0;
        public int StoneEmptyTicks = 20;
        public int StoneStallTicks = 180;
        public double LowBattPct = 20.0;
        public double LowH2Pct = 20.0;
        public double ResumeCargoPct = 5.0;
        public double ResumeBattPct = 80.0;
        public double ResumeH2Pct = 80.0;
        public int MaxShafts = 19;
        public double ShaftSpacingOverride = 0.0;

        // Moving-mothership docking safety thresholds
        public double MaxDockMotherSpeed = 12.0;
        public double MaxDockMotherAngSpeed = 0.06;
        public double MaxDockMotherAccel = 1.2;
        public double MaxBeaconJump = 2.5;
        public int DockSettleTicks = 120;
        public double MotherSafetyMargin = 5.0;
        public double SensorMargin = 4.0;

        public bool BadCustomData;

        void ResetDefaults()
        {
            ChannelTag = AmsProtocol.DefaultTag;
            ReferenceTag = "";
            SensorTag = "";
            DockConnectorTag = "";
            EjectorTag = "";
            DrillTag = "";
            CargoTag = "";
            LcdTag = "[AMS]";
            IgnoreTag = "ignore";
            TxTicks = 12;

            CruiseSpeed = 20.0;
            OpenSpaceSpeed = 80.0;
            InsideObbMaxSpeed = 3.5;
            MineSpeed = 0.3;
            RockApproachSpeed = 6.0;
            ClearSpeed = 1.2;
            ClearMargin = 0.0;
            BackoutSpeed = 3.0;
            ShaftThrustCapPct = 25.0;
            ShaftMaxAccel = 2.5;
            ApproachDist = 50.0;
            HoverClearance = 25.0;
            ShadowMinClearance = 40.0;
            ShadowMaxClearance = 150.0;
            AsteroidClearDist = 150.0;
            UndockDist = 14.0;
            DepleteDist = 3.0;
            StoneOnlyDist = 1.5;
            MaxStonePct = 70.0;
            StuckSec = 20.0;
            DrillFullPct = 95.0;
            StoneEmptyTicks = 20;
            StoneStallTicks = 180;
            LowBattPct = 20.0;
            LowH2Pct = 20.0;
            ResumeCargoPct = 5.0;
            ResumeBattPct = 80.0;
            ResumeH2Pct = 80.0;
            MaxShafts = 19;
            ShaftSpacingOverride = 0.0;

            MaxDockMotherSpeed = 12.0;
            MaxDockMotherAngSpeed = 0.06;
            MaxDockMotherAccel = 1.2;
            MaxBeaconJump = 2.5;
            DockSettleTicks = 120;
            MotherSafetyMargin = 5.0;
            SensorMargin = 4.0;
        }

        public void SyncCustomData(IMyProgrammableBlock me)
        {
            if (me == null) return;
            ResetDefaults();
            BadCustomData = false;

            string raw = me.CustomData ?? "";
            string trimmed = raw.Trim();
            string endContent = "";
            bool hasSnap = false;
            bool migrateLegacy = false;

            if (trimmed.Length > 0)
            {
                MyIniParseResult res;
                _ini.Clear();
                if (_ini.TryParse(raw, out res))
                {
                    SnapshotIni();
                    endContent = _ini.EndContent ?? "";
                    hasSnap = true;
                    migrateLegacy = _ini.ContainsSection(LegacySec);
                    ReadFromParsed(migrateLegacy);
                }
                else
                {
                    if (MentionsOwnedSection(raw))
                    {
                        BadCustomData = true;
                        return;
                    }
                    // Foreign non-INI content from another script: preserve verbatim after ---
                    endContent = raw;
                }
            }

            _ini.Clear();
            WriteOwned(hasSnap, migrateLegacy);
            if (hasSnap) WriteForeign(migrateLegacy);
            if (!string.IsNullOrEmpty(endContent)) _ini.EndContent = endContent;

            string body = _ini.ToString();
            if (body.Length == 0 || body[body.Length - 1] != '\n') body += "\n";
            string written = "[" + HeaderPrefix + me.EntityId + " ]\n\n" + body;
            if (raw != written) me.CustomData = written;
        }

        static bool MentionsOwnedSection(string raw)
        {
            return raw.IndexOf("[" + LegacySec + "]", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("[" + SecComms + "]", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("[" + SecTransit + "]", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("[" + SecMining + "]", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("[" + SecSafety + "]", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("[" + SecDock + "]", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("[" + SecTags + "]", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void ReadFromParsed(bool migrateLegacy)
        {
            // Legacy single-section fallback first, then logical sections override
            if (migrateLegacy)
            {
                ReadCommsSection(LegacySec);
                ReadTransitSection(LegacySec);
                ReadMiningSection(LegacySec);
                ReadSafetySection(LegacySec);
                ReadDockSection(LegacySec);
                if (_ini.ContainsKey(LegacySec, "LcdTag")) LcdTag = _ini.Get(LegacySec, "LcdTag").ToString(LcdTag).Trim();
                if (_ini.ContainsSection(LegacyTagSec)) ReadTagsSection(LegacyTagSec);
            }

            if (_ini.ContainsSection(SecComms)) ReadCommsSection(SecComms);
            if (_ini.ContainsSection(SecTransit)) ReadTransitSection(SecTransit);
            if (_ini.ContainsSection(SecMining)) ReadMiningSection(SecMining);
            if (_ini.ContainsSection(SecSafety)) ReadSafetySection(SecSafety);
            if (_ini.ContainsSection(SecDock)) ReadDockSection(SecDock);
            if (_ini.ContainsSection(SecTags)) ReadTagsSection(SecTags);
        }

        void ReadCommsSection(string sec)
        {
            string tag = _ini.Get(sec, "ChannelTag").ToString(ChannelTag).Trim();
            if (tag.Length > 0) ChannelTag = tag;
            int tx = _ini.Get(sec, "TxTicks").ToInt32(TxTicks);
            if (tx >= 4 && tx <= 40) TxTicks = tx;
        }

        void ReadTransitSection(string sec)
        {
            double cs = _ini.Get(sec, "CruiseSpeed").ToDouble(CruiseSpeed);
            if (cs >= 3 && cs <= 80) CruiseSpeed = cs;
            double oss = _ini.Get(sec, "OpenSpaceSpeed").ToDouble(OpenSpaceSpeed);
            if (oss >= 10 && oss <= 100) OpenSpaceSpeed = oss;
            double acd = _ini.Get(sec, "AsteroidClearDist").ToDouble(AsteroidClearDist);
            if (acd >= 30 && acd <= 600) AsteroidClearDist = acd;
            double iom = _ini.Get(sec, "InsideObbMaxSpeed").ToDouble(InsideObbMaxSpeed);
            if (iom >= 1.0 && iom <= 10.0) InsideObbMaxSpeed = iom;
            double sm = _ini.Get(sec, "SensorMargin").ToDouble(SensorMargin);
            if (sm >= 1 && sm <= 20) SensorMargin = sm;
            double msm = _ini.Get(sec, "HullMargin").ToDouble(MotherSafetyMargin);
            if (msm >= 2 && msm <= 50) MotherSafetyMargin = msm;
        }

        void ReadMiningSection(string sec)
        {
            double ms = _ini.Get(sec, "MineSpeed").ToDouble(MineSpeed);
            if (ms >= 0.1 && ms <= 4) MineSpeed = ms;
            double ra = _ini.Get(sec, "RockApproachSpeed").ToDouble(RockApproachSpeed);
            if (ra >= 0.5 && ra <= 15) RockApproachSpeed = ra;
            double clr = _ini.Get(sec, "ClearSpeed").ToDouble(ClearSpeed);
            if (clr >= 0.3 && clr <= 3.0) ClearSpeed = clr;
            double clm = _ini.Get(sec, "ClearMargin").ToDouble(ClearMargin);
            if (clm == 0.0 || (clm >= 2.0 && clm <= 20.0)) ClearMargin = clm;
            double bks = _ini.Get(sec, "BackoutSpeed").ToDouble(BackoutSpeed);
            if (bks >= 0.5 && bks <= 12) BackoutSpeed = bks;
            double stc = _ini.Get(sec, "ShaftThrustCapPct").ToDouble(ShaftThrustCapPct);
            if (stc >= 10 && stc <= 60) ShaftThrustCapPct = stc;
            double sma = _ini.Get(sec, "ShaftMaxAccel").ToDouble(ShaftMaxAccel);
            if (sma >= 0.8 && sma <= 8.0) ShaftMaxAccel = sma;
            double dd = _ini.Get(sec, "DepleteDist").ToDouble(DepleteDist);
            if (dd >= 1.5 && dd <= 30) DepleteDist = dd;
            double sod = _ini.Get(sec, "StoneOnlyDist").ToDouble(StoneOnlyDist);
            if (sod >= 0.5 && sod <= 15) StoneOnlyDist = sod;
            double msp = _ini.Get(sec, "MaxStonePct").ToDouble(MaxStonePct);
            if (msp >= 30 && msp <= 100) MaxStonePct = msp;
            int maxS = _ini.Get(sec, "MaxShafts").ToInt32(MaxShafts);
            if (maxS >= 1 && maxS <= 61) MaxShafts = maxS;
            double sp = _ini.Get(sec, "ShaftSpacing").ToDouble(ShaftSpacingOverride);
            if (sp >= 1.5 && sp <= 20) ShaftSpacingOverride = sp;
            double ss = _ini.Get(sec, "StuckSec").ToDouble(StuckSec);
            if (ss >= 5 && ss <= 120) StuckSec = ss;
        }

        void ReadSafetySection(string sec)
        {
            double df = _ini.Get(sec, "DrillFullPct").ToDouble(DrillFullPct);
            if (df >= 50 && df <= 99.5) DrillFullPct = df;
            double lb = _ini.Get(sec, "LowBattPct").ToDouble(LowBattPct);
            if (lb >= 5 && lb <= 60) LowBattPct = lb;
            double lh = _ini.Get(sec, "LowH2Pct").ToDouble(LowH2Pct);
            if (lh >= 5 && lh <= 60) LowH2Pct = lh;
            double rc = _ini.Get(sec, "ResumeCargoPct").ToDouble(ResumeCargoPct);
            if (rc >= 0 && rc <= 50) ResumeCargoPct = rc;
            double rb = _ini.Get(sec, "ResumeBattPct").ToDouble(ResumeBattPct);
            if (rb >= 10 && rb <= 100) ResumeBattPct = rb;
            double rh = _ini.Get(sec, "ResumeH2Pct").ToDouble(ResumeH2Pct);
            if (rh >= 10 && rh <= 100) ResumeH2Pct = rh;
        }

        void ReadDockSection(string sec)
        {
            double ad = _ini.Get(sec, "HoverDist").ToDouble(_ini.Get(sec, "ApproachDist").ToDouble(ApproachDist));
            if (ad >= 15 && ad <= 120) ApproachDist = ad;
            double hc = _ini.Get(sec, "HoverClearance").ToDouble(HoverClearance);
            if (hc >= 5 && hc <= 150) HoverClearance = hc;
            double smin = _ini.Get(sec, "ShadowMinClearance").ToDouble(ShadowMinClearance);
            if (smin >= 15 && smin <= 150) ShadowMinClearance = smin;
            double smax = _ini.Get(sec, "ShadowMaxClearance").ToDouble(ShadowMaxClearance);
            if (smax >= ShadowMinClearance && smax <= 300) ShadowMaxClearance = smax;
            double ud = _ini.Get(sec, "UndockDist").ToDouble(UndockDist);
            if (ud >= 5 && ud <= 40) UndockDist = ud;
            double mds = _ini.Get(sec, "MaxDockMotherSpeed").ToDouble(MaxDockMotherSpeed);
            if (mds >= 0.5 && mds <= 40) MaxDockMotherSpeed = mds;
            double mda = _ini.Get(sec, "MaxDockMotherAngSpeed").ToDouble(MaxDockMotherAngSpeed);
            if (mda >= 0.01 && mda <= 0.5) MaxDockMotherAngSpeed = mda;
            double mdc = _ini.Get(sec, "MaxDockMotherAccel").ToDouble(MaxDockMotherAccel);
            if (mdc >= 0.2 && mdc <= 10) MaxDockMotherAccel = mdc;
            int ds = _ini.Get(sec, "DockSettleTicks").ToInt32(DockSettleTicks);
            if (ds >= 30 && ds <= 360) DockSettleTicks = ds;
        }

        void ReadTagsSection(string sec)
        {
            if (_ini.ContainsKey(sec, "Reference")) ReferenceTag = _ini.Get(sec, "Reference").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Sensor")) SensorTag = _ini.Get(sec, "Sensor").ToString("").Trim();
            if (_ini.ContainsKey(sec, "DockConnector")) DockConnectorTag = _ini.Get(sec, "DockConnector").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Ejector")) EjectorTag = _ini.Get(sec, "Ejector").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Drill")) DrillTag = _ini.Get(sec, "Drill").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Cargo")) CargoTag = _ini.Get(sec, "Cargo").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Lcd")) LcdTag = _ini.Get(sec, "Lcd").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Ignore")) IgnoreTag = _ini.Get(sec, "Ignore").ToString("").Trim();
        }

        void WriteOwned(bool hasSnap, bool migrateLegacy)
        {
            string leg = migrateLegacy ? LegacySec : null;

            SetKept(SecComms, "ChannelTag", ChannelTag, hasSnap, leg);
            SetKept(SecComms, "TxTicks", TxTicks.ToString(), hasSnap, leg);

            SetKept(SecTransit, "CruiseSpeed", AmsProtocol.FmtD(CruiseSpeed), hasSnap, leg);
            SetKept(SecTransit, "OpenSpaceSpeed", AmsProtocol.FmtD(OpenSpaceSpeed), hasSnap, leg);
            SetKept(SecTransit, "AsteroidClearDist", AmsProtocol.FmtD(AsteroidClearDist), hasSnap, leg);
            _ini.SetComment(SecTransit, "AsteroidClearDist", "Distance from asteroid hit beyond which transit may use OpenSpaceSpeed");
            SetKept(SecTransit, "InsideObbMaxSpeed", AmsProtocol.FmtD(InsideObbMaxSpeed), hasSnap, leg);
            SetKept(SecTransit, "SensorMargin", AmsProtocol.FmtD(SensorMargin), hasSnap, leg);
            SetKept(SecTransit, "HullMargin", AmsProtocol.FmtD(MotherSafetyMargin), hasSnap, leg);

            SetKept(SecMining, "MineSpeed", AmsProtocol.FmtD(MineSpeed), hasSnap, leg);
            SetKept(SecMining, "RockApproachSpeed", AmsProtocol.FmtD(RockApproachSpeed), hasSnap, leg);
            SetKept(SecMining, "ClearSpeed", AmsProtocol.FmtD(ClearSpeed), hasSnap, leg);
            SetKept(SecMining, "ClearMargin", AmsProtocol.FmtD(ClearMargin), hasSnap, leg);
            _ini.SetComment(SecMining, "ClearMargin", "0 = auto (4m small / 7m large)");
            SetKept(SecMining, "BackoutSpeed", AmsProtocol.FmtD(BackoutSpeed), hasSnap, leg);
            SetKept(SecMining, "ShaftThrustCapPct", AmsProtocol.FmtD(ShaftThrustCapPct), hasSnap, leg);
            SetKept(SecMining, "ShaftMaxAccel", AmsProtocol.FmtD(ShaftMaxAccel), hasSnap, leg);
            SetKept(SecMining, "DepleteDist", AmsProtocol.FmtD(DepleteDist), hasSnap, leg);
            SetKept(SecMining, "StoneOnlyDist", AmsProtocol.FmtD(StoneOnlyDist), hasSnap, leg);
            SetKept(SecMining, "MaxStonePct", AmsProtocol.FmtD(MaxStonePct), hasSnap, leg);
            SetKept(SecMining, "MaxShafts", MaxShafts.ToString(), hasSnap, leg);
            SetKept(SecMining, "StuckSec", AmsProtocol.FmtD(StuckSec), hasSnap, leg);

            SetKept(SecSafety, "DrillFullPct", AmsProtocol.FmtD(DrillFullPct), hasSnap, leg);
            SetKept(SecSafety, "LowBattPct", AmsProtocol.FmtD(LowBattPct), hasSnap, leg);
            SetKept(SecSafety, "LowH2Pct", AmsProtocol.FmtD(LowH2Pct), hasSnap, leg);
            SetKept(SecSafety, "ResumeCargoPct", AmsProtocol.FmtD(ResumeCargoPct), hasSnap, leg);
            SetKept(SecSafety, "ResumeBattPct", AmsProtocol.FmtD(ResumeBattPct), hasSnap, leg);
            SetKept(SecSafety, "ResumeH2Pct", AmsProtocol.FmtD(ResumeH2Pct), hasSnap, leg);

            SetKept(SecDock, "HoverClearance", AmsProtocol.FmtD(HoverClearance), hasSnap, leg);
            SetKept(SecDock, "ShadowMinClearance", AmsProtocol.FmtD(ShadowMinClearance), hasSnap, leg);
            SetKept(SecDock, "ShadowMaxClearance", AmsProtocol.FmtD(ShadowMaxClearance), hasSnap, leg);

            string legTag = migrateLegacy ? LegacyTagSec : null;
            SetKept(SecTags, "Reference", ReferenceTag, hasSnap, legTag);
            SetKept(SecTags, "Sensor", SensorTag, hasSnap, legTag);
            SetKept(SecTags, "DockConnector", DockConnectorTag, hasSnap, legTag);
            SetKept(SecTags, "Ejector", EjectorTag, hasSnap, legTag);
            SetKept(SecTags, "Drill", DrillTag, hasSnap, legTag);
            SetKept(SecTags, "Cargo", CargoTag, hasSnap, legTag);
            SetKept(SecTags, "Lcd", LcdTag, hasSnap, legTag);
            SetKept(SecTags, "Ignore", IgnoreTag, hasSnap, legTag);
        }

        void SnapshotIni()
        {
            _snapSec.Clear();
            _snapKey.Clear();
            _snapVal.Clear();
            _secBuf.Clear();
            _ini.GetSections(_secBuf);
            for (int s = 0; s < _secBuf.Count; s++)
            {
                _keyBuf.Clear();
                _ini.GetKeys(_secBuf[s], _keyBuf);
                for (int k = 0; k < _keyBuf.Count; k++)
                {
                    MyIniKey item = _keyBuf[k];
                    _snapSec.Add(item.Section);
                    _snapKey.Add(item.Name);
                    _snapVal.Add(_ini.Get(item.Section, item.Name).ToString(""));
                }
            }
        }

        int FindSnap(string section, string key)
        {
            for (int i = 0; i < _snapKey.Count; i++)
            {
                if (string.Equals(_snapSec[i], section, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(_snapKey[i], key, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        void SetKept(string section, string key, string fallback, bool hasSnap, string legacySection)
        {
            if (hasSnap)
            {
                int at = FindSnap(section, key);
                if (at >= 0) { _ini.Set(section, key, _snapVal[at]); return; }
                if (legacySection != null)
                {
                    int leg = FindSnap(legacySection, key);
                    if (leg >= 0) { _ini.Set(section, key, _snapVal[leg]); return; }
                }
            }
            _ini.Set(section, key, fallback);
        }

        static bool IsOwnedSection(string sec)
        {
            return string.Equals(sec, LegacySec, StringComparison.OrdinalIgnoreCase)
                || string.Equals(sec, SecComms, StringComparison.OrdinalIgnoreCase)
                || string.Equals(sec, SecTransit, StringComparison.OrdinalIgnoreCase)
                || string.Equals(sec, SecMining, StringComparison.OrdinalIgnoreCase)
                || string.Equals(sec, SecSafety, StringComparison.OrdinalIgnoreCase)
                || string.Equals(sec, SecDock, StringComparison.OrdinalIgnoreCase)
                || string.Equals(sec, SecTags, StringComparison.OrdinalIgnoreCase)
                || sec.StartsWith(HeaderPrefix, StringComparison.OrdinalIgnoreCase);
        }

        static bool IsOwnedLegacyTagKey(string key)
        {
            return string.Equals(key, "Reference", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Sensor", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "DockConnector", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Ejector", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Drill", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Cargo", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Lcd", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Ignore", StringComparison.OrdinalIgnoreCase);
        }

        void WriteForeign(bool migrateLegacy)
        {
            for (int i = 0; i < _snapKey.Count; i++)
            {
                string sec = _snapSec[i];
                if (IsOwnedSection(sec)) continue;
                if (migrateLegacy
                    && string.Equals(sec, LegacyTagSec, StringComparison.OrdinalIgnoreCase)
                    && IsOwnedLegacyTagKey(_snapKey[i]))
                    continue;
                _ini.Set(sec, _snapKey[i], _snapVal[i]);
            }
        }
    }
}

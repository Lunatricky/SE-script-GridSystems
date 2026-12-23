using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    sealed class WorkerSettings
    {
        const string HeaderPrefix = "AMSW: ";
        const string Sec = "AMSW";
        const string TagSec = "AMSW Tags";
        const string LegacyTagSec = "Tags";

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
            bool migrateLegacyTags = false;

            if (trimmed.Length > 0)
            {
                MyIniParseResult res;
                _ini.Clear();
                if (_ini.TryParse(raw, out res))
                {
                    SnapshotIni();
                    endContent = _ini.EndContent ?? "";
                    hasSnap = true;
                    migrateLegacyTags = _ini.ContainsSection(Sec) && _ini.ContainsSection(LegacyTagSec);
                    ReadFromParsed(migrateLegacyTags);
                }
                else
                {
                    bool mentionsOwned = raw.IndexOf("[" + Sec + "]", StringComparison.OrdinalIgnoreCase) >= 0
                        || raw.IndexOf("[" + TagSec + "]", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (mentionsOwned)
                    {
                        BadCustomData = true;
                        return;
                    }
                    // Foreign non-INI content from another script: preserve verbatim after ---
                    endContent = raw;
                }
            }

            _ini.Clear();
            WriteOwned(hasSnap, migrateLegacyTags);
            if (hasSnap) WriteForeign(migrateLegacyTags);
            if (!string.IsNullOrEmpty(endContent)) _ini.EndContent = endContent;

            string body = _ini.ToString();
            if (body.Length == 0 || body[body.Length - 1] != '\n') body += "\n";
            string written = "[" + HeaderPrefix + me.EntityId + " ]\n\n" + body;
            if (raw != written) me.CustomData = written;
        }

        void ReadFromParsed(bool migrateLegacyTags)
        {
            if (_ini.ContainsSection(Sec))
            {
                string tag = _ini.Get(Sec, "ChannelTag").ToString(ChannelTag).Trim();
                if (tag.Length > 0) ChannelTag = tag;
                LcdTag = _ini.Get(Sec, "LcdTag").ToString(LcdTag).Trim();

                int tx = _ini.Get(Sec, "TxTicks").ToInt32(TxTicks);
                if (tx >= 4 && tx <= 40) TxTicks = tx;

                double cs = _ini.Get(Sec, "CruiseSpeed").ToDouble(CruiseSpeed);
                if (cs >= 3 && cs <= 80) CruiseSpeed = cs;

                double oss = _ini.Get(Sec, "OpenSpaceSpeed").ToDouble(OpenSpaceSpeed);
                if (oss >= 10 && oss <= 100) OpenSpaceSpeed = oss;

                double iom = _ini.Get(Sec, "InsideObbMaxSpeed").ToDouble(InsideObbMaxSpeed);
                if (iom >= 1.0 && iom <= 10.0) InsideObbMaxSpeed = iom;

                double ms = _ini.Get(Sec, "MineSpeed").ToDouble(MineSpeed);
                if (ms >= 0.1 && ms <= 4) MineSpeed = ms;
                double ra = _ini.Get(Sec, "RockApproachSpeed").ToDouble(RockApproachSpeed);
                if (ra >= 0.5 && ra <= 15) RockApproachSpeed = ra;
                double clr = _ini.Get(Sec, "ClearSpeed").ToDouble(ClearSpeed);
                if (clr >= 0.3 && clr <= 3.0) ClearSpeed = clr;
                double clm = _ini.Get(Sec, "ClearMargin").ToDouble(ClearMargin);
                if (clm == 0.0 || (clm >= 2.0 && clm <= 20.0)) ClearMargin = clm;

                double bks = _ini.Get(Sec, "BackoutSpeed").ToDouble(BackoutSpeed);
                if (bks >= 0.5 && bks <= 12) BackoutSpeed = bks;

                double stc = _ini.Get(Sec, "ShaftThrustCapPct").ToDouble(ShaftThrustCapPct);
                if (stc >= 10 && stc <= 60) ShaftThrustCapPct = stc;

                double sma = _ini.Get(Sec, "ShaftMaxAccel").ToDouble(ShaftMaxAccel);
                if (sma >= 0.8 && sma <= 8.0) ShaftMaxAccel = sma;

                double ad = _ini.Get(Sec, "HoverDist").ToDouble(_ini.Get(Sec, "ApproachDist").ToDouble(ApproachDist));
                if (ad >= 15 && ad <= 120) ApproachDist = ad;

                double hc = _ini.Get(Sec, "HoverClearance").ToDouble(HoverClearance);
                if (hc >= 5 && hc <= 150) HoverClearance = hc;

                double smin = _ini.Get(Sec, "ShadowMinClearance").ToDouble(ShadowMinClearance);
                if (smin >= 15 && smin <= 150) ShadowMinClearance = smin;

                double smax = _ini.Get(Sec, "ShadowMaxClearance").ToDouble(ShadowMaxClearance);
                if (smax >= ShadowMinClearance && smax <= 300) ShadowMaxClearance = smax;

                double acd = _ini.Get(Sec, "AsteroidClearDist").ToDouble(AsteroidClearDist);
                if (acd >= 30 && acd <= 600) AsteroidClearDist = acd;

                double ud = _ini.Get(Sec, "UndockDist").ToDouble(UndockDist);
                if (ud >= 5 && ud <= 40) UndockDist = ud;

                double dd = _ini.Get(Sec, "DepleteDist").ToDouble(DepleteDist);
                if (dd >= 1.5 && dd <= 30) DepleteDist = dd;
                double sod = _ini.Get(Sec, "StoneOnlyDist").ToDouble(StoneOnlyDist);
                if (sod >= 0.5 && sod <= 15) StoneOnlyDist = sod;
                double msp = _ini.Get(Sec, "MaxStonePct").ToDouble(MaxStonePct);
                if (msp >= 30 && msp <= 100) MaxStonePct = msp;
                double ss = _ini.Get(Sec, "StuckSec").ToDouble(StuckSec);
                if (ss >= 5 && ss <= 120) StuckSec = ss;

                double df = _ini.Get(Sec, "DrillFullPct").ToDouble(DrillFullPct);
                if (df >= 50 && df <= 99.5) DrillFullPct = df;

                double lb = _ini.Get(Sec, "LowBattPct").ToDouble(LowBattPct);
                if (lb >= 5 && lb <= 60) LowBattPct = lb;

                double lh = _ini.Get(Sec, "LowH2Pct").ToDouble(LowH2Pct);
                if (lh >= 5 && lh <= 60) LowH2Pct = lh;

                double rc = _ini.Get(Sec, "ResumeCargoPct").ToDouble(ResumeCargoPct);
                if (rc >= 0 && rc <= 50) ResumeCargoPct = rc;

                double rb = _ini.Get(Sec, "ResumeBattPct").ToDouble(ResumeBattPct);
                if (rb >= 10 && rb <= 100) ResumeBattPct = rb;

                double rh = _ini.Get(Sec, "ResumeH2Pct").ToDouble(ResumeH2Pct);
                if (rh >= 10 && rh <= 100) ResumeH2Pct = rh;

                int maxS = _ini.Get(Sec, "MaxShafts").ToInt32(MaxShafts);
                if (maxS >= 1 && maxS <= 61) MaxShafts = maxS;

                double sp = _ini.Get(Sec, "ShaftSpacing").ToDouble(ShaftSpacingOverride);
                if (sp >= 1.5 && sp <= 20) ShaftSpacingOverride = sp;

                double mds = _ini.Get(Sec, "MaxDockMotherSpeed").ToDouble(MaxDockMotherSpeed);
                if (mds >= 0.5 && mds <= 40) MaxDockMotherSpeed = mds;

                double mda = _ini.Get(Sec, "MaxDockMotherAngSpeed").ToDouble(MaxDockMotherAngSpeed);
                if (mda >= 0.01 && mda <= 0.5) MaxDockMotherAngSpeed = mda;

                double mdc = _ini.Get(Sec, "MaxDockMotherAccel").ToDouble(MaxDockMotherAccel);
                if (mdc >= 0.2 && mdc <= 10) MaxDockMotherAccel = mdc;

                int ds = _ini.Get(Sec, "DockSettleTicks").ToInt32(DockSettleTicks);
                if (ds >= 30 && ds <= 360) DockSettleTicks = ds;

                double msm = _ini.Get(Sec, "HullMargin").ToDouble(MotherSafetyMargin);
                if (msm >= 2 && msm <= 50) MotherSafetyMargin = msm;

                double sm = _ini.Get(Sec, "SensorMargin").ToDouble(SensorMargin);
                if (sm >= 1 && sm <= 20) SensorMargin = sm;
            }

            if (migrateLegacyTags) ReadTagsSection(LegacyTagSec);
            if (_ini.ContainsSection(TagSec)) ReadTagsSection(TagSec);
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

        void WriteOwned(bool hasSnap, bool migrateLegacyTags)
        {
            SetKept(Sec, "ChannelTag", ChannelTag, hasSnap, false);
            SetKept(Sec, "CruiseSpeed", AmsProtocol.FmtD(CruiseSpeed), hasSnap, false);
            SetKept(Sec, "OpenSpaceSpeed", AmsProtocol.FmtD(OpenSpaceSpeed), hasSnap, false);
            SetKept(Sec, "InsideObbMaxSpeed", AmsProtocol.FmtD(InsideObbMaxSpeed), hasSnap, false);
            SetKept(Sec, "MineSpeed", AmsProtocol.FmtD(MineSpeed), hasSnap, false);
            SetKept(Sec, "RockApproachSpeed", AmsProtocol.FmtD(RockApproachSpeed), hasSnap, false);
            SetKept(Sec, "ClearSpeed", AmsProtocol.FmtD(ClearSpeed), hasSnap, false);
            SetKept(Sec, "ClearMargin", AmsProtocol.FmtD(ClearMargin), hasSnap, false);
            SetKept(Sec, "BackoutSpeed", AmsProtocol.FmtD(BackoutSpeed), hasSnap, false);
            SetKept(Sec, "ShaftThrustCapPct", AmsProtocol.FmtD(ShaftThrustCapPct), hasSnap, false);
            SetKept(Sec, "ShaftMaxAccel", AmsProtocol.FmtD(ShaftMaxAccel), hasSnap, false);
            SetKept(Sec, "HoverClearance", AmsProtocol.FmtD(HoverClearance), hasSnap, false);
            SetKept(Sec, "ShadowMinClearance", AmsProtocol.FmtD(ShadowMinClearance), hasSnap, false);
            SetKept(Sec, "ShadowMaxClearance", AmsProtocol.FmtD(ShadowMaxClearance), hasSnap, false);
            SetKept(Sec, "AsteroidClearDist", AmsProtocol.FmtD(AsteroidClearDist), hasSnap, false);
            SetKept(Sec, "DepleteDist", AmsProtocol.FmtD(DepleteDist), hasSnap, false);
            SetKept(Sec, "StoneOnlyDist", AmsProtocol.FmtD(StoneOnlyDist), hasSnap, false);
            SetKept(Sec, "MaxStonePct", AmsProtocol.FmtD(MaxStonePct), hasSnap, false);
            SetKept(Sec, "StuckSec", AmsProtocol.FmtD(StuckSec), hasSnap, false);
            SetKept(Sec, "DrillFullPct", AmsProtocol.FmtD(DrillFullPct), hasSnap, false);
            SetKept(Sec, "LowBattPct", AmsProtocol.FmtD(LowBattPct), hasSnap, false);
            SetKept(Sec, "LowH2Pct", AmsProtocol.FmtD(LowH2Pct), hasSnap, false);
            SetKept(Sec, "ResumeCargoPct", AmsProtocol.FmtD(ResumeCargoPct), hasSnap, false);
            SetKept(Sec, "ResumeBattPct", AmsProtocol.FmtD(ResumeBattPct), hasSnap, false);
            SetKept(Sec, "ResumeH2Pct", AmsProtocol.FmtD(ResumeH2Pct), hasSnap, false);
            SetKept(Sec, "MaxShafts", MaxShafts.ToString(), hasSnap, false);
            SetKept(Sec, "SensorMargin", AmsProtocol.FmtD(SensorMargin), hasSnap, false);
            SetKept(Sec, "HullMargin", AmsProtocol.FmtD(MotherSafetyMargin), hasSnap, false);

            SetKept(TagSec, "Reference", ReferenceTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Sensor", SensorTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "DockConnector", DockConnectorTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Ejector", EjectorTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Drill", DrillTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Cargo", CargoTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Lcd", LcdTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Ignore", IgnoreTag, hasSnap, migrateLegacyTags);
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

        void SetKept(string section, string key, string fallback, bool hasSnap, bool allowLegacyTag)
        {
            if (hasSnap)
            {
                int at = FindSnap(section, key);
                if (at >= 0) { _ini.Set(section, key, _snapVal[at]); return; }
                if (allowLegacyTag)
                {
                    int leg = FindSnap(LegacyTagSec, key);
                    if (leg >= 0) { _ini.Set(section, key, _snapVal[leg]); return; }
                }
            }
            _ini.Set(section, key, fallback);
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

        void WriteForeign(bool migrateLegacyTags)
        {
            for (int i = 0; i < _snapKey.Count; i++)
            {
                string sec = _snapSec[i];
                if (string.Equals(sec, Sec, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(sec, TagSec, StringComparison.OrdinalIgnoreCase)
                    || sec.StartsWith(HeaderPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (migrateLegacyTags
                    && string.Equals(sec, LegacyTagSec, StringComparison.OrdinalIgnoreCase)
                    && IsOwnedLegacyTagKey(_snapKey[i]))
                    continue;
                _ini.Set(sec, _snapKey[i], _snapVal[i]);
            }
        }
    }
}
using System.Text;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    sealed class WorkerSettings
    {
        const string Sec = "AMSW";
        const string TagSec = "Tags";
        readonly MyIni _ini = new MyIni();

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

        public string LoadOrSeed(string customData)
        {
            if (string.IsNullOrEmpty(customData) || customData.Trim().Length == 0)
            {
                ResetDefaults();
                BadCustomData = false;
                return BuildDefaultIni();
            }
            Load(customData);
            return null;
        }

        public string BuildDefaultIni()
        {
            StringBuilder sb = new StringBuilder(640);
            sb.AppendLine("[AMSW]");
            sb.AppendLine("ChannelTag=" + AmsProtocol.DefaultTag);
            sb.AppendLine("CruiseSpeed=20");
            sb.AppendLine("OpenSpaceSpeed=80");
            sb.AppendLine("InsideObbMaxSpeed=3.5");
                        sb.AppendLine("MineSpeed=0.3");
                        sb.AppendLine("RockApproachSpeed=6");
            sb.AppendLine("ClearSpeed=1.2");
            sb.AppendLine("ClearMargin=0");
            sb.AppendLine("BackoutSpeed=3");
            sb.AppendLine("ShaftThrustCapPct=25");
            sb.AppendLine("ShaftMaxAccel=2.5");
            sb.AppendLine("HoverClearance=25");
            sb.AppendLine("ShadowMinClearance=40");
            sb.AppendLine("ShadowMaxClearance=150");
            sb.AppendLine("AsteroidClearDist=150");
            sb.AppendLine("DepleteDist=3");
            sb.AppendLine("StoneOnlyDist=1.5");
            sb.AppendLine("MaxStonePct=70");
            sb.AppendLine("StuckSec=20");
            sb.AppendLine("DrillFullPct=95");
            sb.AppendLine("LowBattPct=20");
            sb.AppendLine("LowH2Pct=20");
            sb.AppendLine("ResumeCargoPct=5");
            sb.AppendLine("ResumeBattPct=80");
            sb.AppendLine("ResumeH2Pct=80");
            sb.AppendLine("MaxShafts=19");
            sb.AppendLine("SensorMargin=4");
            sb.AppendLine("HullMargin=5");
            sb.AppendLine();
            sb.AppendLine("[Tags]");
            sb.AppendLine("Reference=");
            sb.AppendLine("Sensor=");
            sb.AppendLine("DockConnector=");
            sb.AppendLine("Ejector=");
            sb.AppendLine("Drill=");
            sb.AppendLine("Cargo=");
            sb.AppendLine("Lcd=[AMS]");
            sb.AppendLine("Ignore=ignore");
            return sb.ToString();
        }

        public void Load(string customData)
        {
            ResetDefaults();
            BadCustomData = false;
            if (string.IsNullOrEmpty(customData) || customData.Trim().Length == 0)
                return;

            MyIniParseResult res;
            _ini.Clear();
            if (!_ini.TryParse(customData, out res))
            {
                BadCustomData = true;
                return;
            }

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

            if (_ini.ContainsSection(TagSec))
            {
                if (_ini.ContainsKey(TagSec, "Reference"))
                    ReferenceTag = _ini.Get(TagSec, "Reference").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Sensor"))
                    SensorTag = _ini.Get(TagSec, "Sensor").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "DockConnector"))
                    DockConnectorTag = _ini.Get(TagSec, "DockConnector").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Ejector"))
                    EjectorTag = _ini.Get(TagSec, "Ejector").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Drill"))
                    DrillTag = _ini.Get(TagSec, "Drill").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Cargo"))
                    CargoTag = _ini.Get(TagSec, "Cargo").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Lcd"))
                    LcdTag = _ini.Get(TagSec, "Lcd").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Ignore"))
                    IgnoreTag = _ini.Get(TagSec, "Ignore").ToString("").Trim();
            }
        }
    }
}

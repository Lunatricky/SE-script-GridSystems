using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    sealed class WorkerSettings
    {
        const string Sec = "AMSW";
        readonly MyIni _ini = new MyIni();

        public string ChannelTag = AmsProtocol.DefaultTag;
        public string LcdTag = "[AMS]";
        public int TxTicks = 12;

        public double CruiseSpeed = 20.0;
        public double BoreSpeed = 1.6;
        public double MineSpeed = 1.1;
        public double BackoutSpeed = 3.0;
        public double ApproachDist = 18.0;
        public double UndockDist = 14.0;
        public double DepleteDist = 9.0;
        public double DrillFullPct = 95.0;
        public int StoneEmptyTicks = 20;
        public int StoneStallTicks = 180;
        public double LowBattPct = 20.0;
        public double LowH2Pct = 20.0;
        public int MaxShafts = 19;
        public double ShaftSpacingOverride = 0.0;

        // Moving-mothership docking safety thresholds
        public double MaxDockMotherSpeed = 12.0;
        public double MaxDockMotherAngSpeed = 0.06;
        public double MaxDockMotherAccel = 1.2;
        public double MaxBeaconJump = 2.5;
        public int DockSettleTicks = 120;
        public double MotherSafetyMargin = 15.0;
        public double SensorMargin = 4.0;

        public bool BadCustomData;

        public void Load(string customData)
        {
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
            if (!_ini.ContainsSection(Sec))
                return;

            string tag = _ini.Get(Sec, "ChannelTag").ToString(ChannelTag).Trim();
            if (tag.Length > 0) ChannelTag = tag;
            LcdTag = _ini.Get(Sec, "LcdTag").ToString(LcdTag).Trim();

            int tx = _ini.Get(Sec, "TxTicks").ToInt32(TxTicks);
            if (tx >= 4 && tx <= 40) TxTicks = tx;

            double cs = _ini.Get(Sec, "CruiseSpeed").ToDouble(CruiseSpeed);
            if (cs >= 3 && cs <= 80) CruiseSpeed = cs;

            double bs = _ini.Get(Sec, "BoreSpeed").ToDouble(BoreSpeed);
            if (bs >= 0.3 && bs <= 5) BoreSpeed = bs;

            double ms = _ini.Get(Sec, "MineSpeed").ToDouble(MineSpeed);
            if (ms >= 0.3 && ms <= 4) MineSpeed = ms;

            double bo = _ini.Get(Sec, "BackoutSpeed").ToDouble(BackoutSpeed);
            if (bo >= 0.5 && bo <= 10) BackoutSpeed = bo;

            double ad = _ini.Get(Sec, "ApproachDist").ToDouble(ApproachDist);
            if (ad >= 8 && ad <= 60) ApproachDist = ad;

            double dd = _ini.Get(Sec, "DepleteDist").ToDouble(DepleteDist);
            if (dd >= 3 && dd <= 40) DepleteDist = dd;

            double df = _ini.Get(Sec, "DrillFullPct").ToDouble(DrillFullPct);
            if (df >= 50 && df <= 99.5) DrillFullPct = df;

            int se = _ini.Get(Sec, "StoneEmptyTicks").ToInt32(StoneEmptyTicks);
            if (se >= 5 && se <= 120) StoneEmptyTicks = se;

            int ss = _ini.Get(Sec, "StoneStallTicks").ToInt32(StoneStallTicks);
            if (ss >= 60 && ss <= 600) StoneStallTicks = ss;

            double lb = _ini.Get(Sec, "LowBattPct").ToDouble(LowBattPct);
            if (lb >= 5 && lb <= 50) LowBattPct = lb;

            double lh = _ini.Get(Sec, "LowH2Pct").ToDouble(LowH2Pct);
            if (lh >= 5 && lh <= 50) LowH2Pct = lh;

            int sh = _ini.Get(Sec, "MaxShafts").ToInt32(MaxShafts);
            if (sh >= 1 && sh <= 61) MaxShafts = sh;

            double sp = _ini.Get(Sec, "ShaftSpacing").ToDouble(ShaftSpacingOverride);
            if (sp >= 1.5 && sp <= 30) ShaftSpacingOverride = sp;

            double mds = _ini.Get(Sec, "MaxDockMotherSpeed").ToDouble(MaxDockMotherSpeed);
            if (mds >= 0.5 && mds <= 50) MaxDockMotherSpeed = mds;

            double mda = _ini.Get(Sec, "MaxDockMotherAngSpeed").ToDouble(MaxDockMotherAngSpeed);
            if (mda >= 0.01 && mda <= 0.5) MaxDockMotherAngSpeed = mda;

            double mdc = _ini.Get(Sec, "MaxDockMotherAccel").ToDouble(MaxDockMotherAccel);
            if (mdc >= 0.2 && mdc <= 10) MaxDockMotherAccel = mdc;

            int ds = _ini.Get(Sec, "DockSettleTicks").ToInt32(DockSettleTicks);
            if (ds >= 30 && ds <= 360) DockSettleTicks = ds;

            double msm = _ini.Get(Sec, "MotherSafetyMargin").ToDouble(MotherSafetyMargin);
            if (msm >= 5 && msm <= 50) MotherSafetyMargin = msm;

            double sm = _ini.Get(Sec, "SensorMargin").ToDouble(SensorMargin);
            if (sm >= 1 && sm <= 20) SensorMargin = sm;
        }
    }
}

using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    sealed class MotherSettings
    {
        const string Sec = "AMSM";
        readonly MyIni _ini = new MyIni();

        public string ChannelTag = AmsProtocol.DefaultTag;
        public string CameraTag = "[AMS]";
        public string LcdTag = "[AMS]";
        public double ScanRange = 2000.0;
        public double MaxDepth = 60.0;
        public double StandoffDist = 16.0;
        public int TxTicks = 12;
        public int BeaconIntervalTicks = 75;
        public double MotherClearanceMargin = 18.0;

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
            CameraTag = _ini.Get(Sec, "CameraTag").ToString(CameraTag).Trim();
            LcdTag = _ini.Get(Sec, "LcdTag").ToString(LcdTag).Trim();

            double sr = _ini.Get(Sec, "ScanRange").ToDouble(ScanRange);
            if (sr >= 50 && sr <= 20000) ScanRange = sr;

            double md = _ini.Get(Sec, "MaxDepth").ToDouble(MaxDepth);
            if (md >= 5 && md <= 500) MaxDepth = md;

            double sd = _ini.Get(Sec, "StandoffDist").ToDouble(StandoffDist);
            if (sd >= 6 && sd <= 80) StandoffDist = sd;

            int tx = _ini.Get(Sec, "TxTicks").ToInt32(TxTicks);
            if (tx >= 4 && tx <= 40) TxTicks = tx;

            int bi = _ini.Get(Sec, "BeaconIntervalTicks").ToInt32(BeaconIntervalTicks);
            if (bi >= 30 && bi <= 240) BeaconIntervalTicks = bi;

            double mc = _ini.Get(Sec, "MotherClearanceMargin").ToDouble(MotherClearanceMargin);
            if (mc >= 5 && mc <= 60) MotherClearanceMargin = mc;
        }
    }
}

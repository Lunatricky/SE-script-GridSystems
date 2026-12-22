using System.Text;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    sealed class MotherSettings
    {
        const string Sec = "AMSM";
        const string TagSec = "Tags";
        readonly MyIni _ini = new MyIni();

        public string ChannelTag = AmsProtocol.DefaultTag;
        public string ReferenceTag = "";
        public string CameraTag = "[AMS]";
        public string ConnectorTag = "";
        public string LcdTag = "[AMS]";
        public string SoundTag = "[AMS]";
        public double ScanRange = 2000.0;
        public double MaxChargeDist = 5000.0;
        public double MaxDepth = 60.0;
        public double StandoffDist = 16.0;
        public int TxTicks = 12;
        public int BeaconIntervalTicks = 75;
        public double MotherClearanceMargin = 18.0;

        public bool BadCustomData;

        void ResetDefaults()
        {
            ChannelTag = AmsProtocol.DefaultTag;
            ReferenceTag = "";
            CameraTag = "[AMS]";
            ConnectorTag = "";
            LcdTag = "[AMS]";
            SoundTag = "[AMS]";
            ScanRange = 2000.0;
            MaxChargeDist = 5000.0;
            MaxDepth = 60.0;
            StandoffDist = 16.0;
            TxTicks = 12;
            BeaconIntervalTicks = 75;
            MotherClearanceMargin = 18.0;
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
            StringBuilder sb = new StringBuilder(384);
            sb.AppendLine("[AMSM]");
            sb.AppendLine("ChannelTag=" + AmsProtocol.DefaultTag);
            sb.AppendLine("ScanRange=2000");
            sb.AppendLine("MaxChargeDist=5000");
            sb.AppendLine("MaxDepth=60");
            sb.AppendLine("StandoffDist=16");
            sb.AppendLine("TxTicks=12");
            sb.AppendLine("BeaconIntervalTicks=75");
            sb.AppendLine("MotherClearanceMargin=18");
            sb.AppendLine();
            sb.AppendLine("[Tags]");
            sb.AppendLine("Reference=");
            sb.AppendLine("Camera=[AMS]");
            sb.AppendLine("Connector=");
            sb.AppendLine("Lcd=[AMS]");
            sb.AppendLine("Sound=[AMS]");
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
                CameraTag = _ini.Get(Sec, "CameraTag").ToString(CameraTag).Trim();
                LcdTag = _ini.Get(Sec, "LcdTag").ToString(LcdTag).Trim();

                double sr = _ini.Get(Sec, "ScanRange").ToDouble(ScanRange);
                if (sr >= 50 && sr <= 20000) ScanRange = sr;
                double mcd = _ini.Get(Sec, "MaxChargeDist").ToDouble(MaxChargeDist);
                if (mcd >= 100 && mcd <= 50000) MaxChargeDist = mcd;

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

            if (_ini.ContainsSection(TagSec))
            {
                if (_ini.ContainsKey(TagSec, "Reference"))
                    ReferenceTag = _ini.Get(TagSec, "Reference").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Camera"))
                    CameraTag = _ini.Get(TagSec, "Camera").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Connector"))
                    ConnectorTag = _ini.Get(TagSec, "Connector").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Lcd"))
                    LcdTag = _ini.Get(TagSec, "Lcd").ToString("").Trim();
                if (_ini.ContainsKey(TagSec, "Sound"))
                    SoundTag = _ini.Get(TagSec, "Sound").ToString("").Trim();
            }
        }
    }
}

using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    sealed class MotherSettings
    {
        const string HeaderPrefix = "AMSM: ";
        const string Sec = "AMSM";
        const string TagSec = "AMSM Tags";
        const string LegacyTagSec = "Tags";

        readonly MyIni _ini = new MyIni();
        readonly List<string> _snapSec = new List<string>(32);
        readonly List<string> _snapKey = new List<string>(32);
        readonly List<string> _snapVal = new List<string>(32);
        readonly List<string> _secBuf = new List<string>(16);
        readonly List<MyIniKey> _keyBuf = new List<MyIniKey>(32);

        public string ChannelTag = AmsProtocol.DefaultTag;
        public string ReferenceTag = "";
        public string CameraTag = "[AMS]";
        public string ConnectorTag = "";
        public string LcdTag = "[AMS]";
        public string SoundTag = "[AMS]";
        public double ScanRange = 2000.0;
        public double MaxChargeDist = 5000.0;
        public double MaxDepth = 10.0;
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
            MaxDepth = 10.0;
            StandoffDist = 16.0;
            TxTicks = 12;
            BeaconIntervalTicks = 75;
            MotherClearanceMargin = 18.0;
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

            if (migrateLegacyTags) ReadTagsSection(LegacyTagSec);
            if (_ini.ContainsSection(TagSec)) ReadTagsSection(TagSec);
        }

        void ReadTagsSection(string sec)
        {
            if (_ini.ContainsKey(sec, "Reference")) ReferenceTag = _ini.Get(sec, "Reference").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Camera")) CameraTag = _ini.Get(sec, "Camera").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Connector")) ConnectorTag = _ini.Get(sec, "Connector").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Lcd")) LcdTag = _ini.Get(sec, "Lcd").ToString("").Trim();
            if (_ini.ContainsKey(sec, "Sound")) SoundTag = _ini.Get(sec, "Sound").ToString("").Trim();
        }

        void WriteOwned(bool hasSnap, bool migrateLegacyTags)
        {
            SetKept(Sec, "ChannelTag", ChannelTag, hasSnap, false);
            SetKept(Sec, "ScanRange", AmsProtocol.FmtD(ScanRange), hasSnap, false);
            SetKept(Sec, "MaxChargeDist", AmsProtocol.FmtD(MaxChargeDist), hasSnap, false);
            SetKept(Sec, "MaxDepth", AmsProtocol.FmtD(MaxDepth), hasSnap, false);
            SetKept(Sec, "StandoffDist", AmsProtocol.FmtD(StandoffDist), hasSnap, false);
            SetKept(Sec, "TxTicks", TxTicks.ToString(), hasSnap, false);
            SetKept(Sec, "BeaconIntervalTicks", BeaconIntervalTicks.ToString(), hasSnap, false);
            SetKept(Sec, "MotherClearanceMargin", AmsProtocol.FmtD(MotherClearanceMargin), hasSnap, false);

            SetKept(TagSec, "Reference", ReferenceTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Camera", CameraTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Connector", ConnectorTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Lcd", LcdTag, hasSnap, migrateLegacyTags);
            SetKept(TagSec, "Sound", SoundTag, hasSnap, migrateLegacyTags);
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
                || string.Equals(key, "Camera", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Connector", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Lcd", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Sound", StringComparison.OrdinalIgnoreCase);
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
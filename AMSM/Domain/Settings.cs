using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    partial class Program
    {
        sealed class MotherSettings
        {
            const string HeaderPrefix = "AMSM: ";
            const string LegacySec = "AMSM";
            const string LegacyTagSec = "Tags";

            const string SecComms = "AMSM Comms";
            const string SecScan = "AMSM Scan & Job";
            const string SecDock = "AMSM Docking";
            const string SecTags = "AMSM Tags";
            const string SecDisplay = "AMSM Display";
            const string SecQuotas = "AMSM Quotas";
            const string SecCatalog = "AMSM Catalog";

            readonly MyIni _ini = new MyIni();
            readonly List<string> _snapSec = new List<string>(32);
            readonly List<string> _snapKey = new List<string>(32);
            readonly List<string> _snapVal = new List<string>(32);
            readonly List<string> _secBuf = new List<string>(16);
            readonly List<MyIniKey> _keyBuf = new List<MyIniKey>(32);

            public string ChannelTag = DefaultTag;
            public string ReferenceTag = "";
            public string CameraTag = "[AMS]";
            public string ConnectorTag = "[AMS Dock]";
            public string LcdTag = "[AMS]";
            public string SoundTag = "[AMS]";
            public double ScanRange = 2000.0;
            public double MaxChargeDist = 5000.0;
            public double MaxDepth = 10.0;
            public double StandoffDist = 16.0;
            // Added to the hull-based shaft pitch when a job is locked: sideways between shafts in a row / between rows (m).
            public double GapHorizontal = 0.0;
            public double GapVertical = 0.0;
            public int TxTicks = 12;
            public int BeaconIntervalTicks = 75;
            public double MotherClearanceMargin = 18.0;
            public double HoverDistance = 200.0;
            public bool AutoUnload = true;
            public bool TextPanels;
            public bool Catalog = true;
            public string QuotaTag = "[AMS Quota]";
            public string EmergencyTag = "[AMS Emergency]";
            public readonly double[] Quota = new double[OreCount];

            public bool BadCustomData;

            void ResetDefaults()
            {
                ChannelTag = DefaultTag;
                ReferenceTag = "";
                CameraTag = "[AMS]";
                ConnectorTag = "[AMS Dock]";
                LcdTag = "[AMS]";
                SoundTag = "[AMS]";
                ScanRange = 2000.0;
                MaxChargeDist = 5000.0;
                MaxDepth = 10.0;
                StandoffDist = 16.0;
                GapHorizontal = 0.0;
                GapVertical = 0.0;
                TxTicks = 12;
                BeaconIntervalTicks = 75;
                MotherClearanceMargin = 18.0;
                HoverDistance = 200.0;
                AutoUnload = true;
                TextPanels = false;
                Catalog = true;
                QuotaTag = "[AMS Quota]";
                EmergencyTag = "[AMS Emergency]";
                for (var i = 0; i < OreCount; i++)
                    Quota[i] = 0;
            }

            public void SyncCustomData(IMyProgrammableBlock me)
            {
                if (me == null) return;
                ResetDefaults();
                BadCustomData = false;

                var raw = me.CustomData ?? "";
                var trimmed = raw.Trim();
                var endContent = "";
                var hasSnap = false;
                var migrateLegacy = false;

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
                if (!IsE(endContent)) _ini.EndContent = endContent;

                var body = _ini.ToString();
                if (body.Length == 0 || body[body.Length - 1] != '\n') body += "\n";
                var written = "[" + HeaderPrefix + me.EntityId + " ]\n\n" + body;
                if (raw != written) me.CustomData = written;
            }

            static bool MentionsOwnedSection(string raw)
            {
                return raw.IxI("[" + LegacySec + "]") >= 0
                    || raw.IxI("[" + SecComms + "]") >= 0
                    || raw.IxI("[" + SecScan + "]") >= 0
                    || raw.IxI("[" + SecDock + "]") >= 0
                    || raw.IxI("[" + SecTags + "]") >= 0
                    || raw.IxI("[" + SecDisplay + "]") >= 0
                    || raw.IxI("[" + SecQuotas + "]") >= 0
                    || raw.IxI("[" + SecCatalog + "]") >= 0;
            }

            void ReadFromParsed(bool migrateLegacy)
            {
                // Legacy single-section fallback first, then logical sections override
                if (migrateLegacy)
                {
                    ReadCommsSection(LegacySec);
                    ReadScanSection(LegacySec);
                    ReadDockSection(LegacySec);
                    if (_ini.ContainsKey(LegacySec, "CameraTag")) CameraTag = _ini.Get(LegacySec, "CameraTag").ToString(CameraTag).Trim();
                    if (_ini.ContainsKey(LegacySec, "LcdTag")) LcdTag = _ini.Get(LegacySec, "LcdTag").ToString(LcdTag).Trim();
                    if (_ini.ContainsSection(LegacyTagSec)) ReadTagsSection(LegacyTagSec);
                }

                if (_ini.ContainsSection(SecComms)) ReadCommsSection(SecComms);
                if (_ini.ContainsSection(SecScan)) ReadScanSection(SecScan);
                if (_ini.ContainsSection(SecDock)) ReadDockSection(SecDock);
                if (_ini.ContainsSection(SecTags)) ReadTagsSection(SecTags);
                if (_ini.ContainsSection(SecDisplay)) ReadDisplaySection();
                if (_ini.ContainsSection(SecQuotas)) ReadQuotaSection();
                if (_ini.ContainsSection(SecCatalog)) ReadCatalogSection();
            }

            void ReadCommsSection(string sec)
            {
                var tag = _ini.Get(sec, "ChannelTag").ToString(ChannelTag).Trim();
                if (tag.Length > 0) ChannelTag = tag;
                var tx = _ini.Get(sec, "TxTicks").ToInt32(TxTicks);
                if (tx >= 4 && tx <= 40) TxTicks = tx;
                var bi = _ini.Get(sec, "BeaconIntervalTicks").ToInt32(BeaconIntervalTicks);
                if (bi >= 30 && bi <= 240) BeaconIntervalTicks = bi;
            }

            void ReadScanSection(string sec)
            {
                var sr = _ini.Get(sec, "ScanRange").ToDouble(ScanRange);
                if (sr >= 50 && sr <= 20000) ScanRange = sr;
                var mcd = _ini.Get(sec, "MaxChargeDist").ToDouble(MaxChargeDist);
                if (mcd >= 100 && mcd <= 50000) MaxChargeDist = mcd;
                var md = _ini.Get(sec, "MaxDepth").ToDouble(MaxDepth);
                if (md >= 5 && md <= 500) MaxDepth = md;
                var sd = _ini.Get(sec, "StandoffDist").ToDouble(StandoffDist);
                if (sd >= 6 && sd <= 80) StandoffDist = sd;
                var gh = _ini.Get(sec, "GapHorizontal").ToDouble(GapHorizontal);
                if (gh >= -10 && gh <= 20) GapHorizontal = gh;
                var gv = _ini.Get(sec, "GapVertical").ToDouble(GapVertical);
                if (gv >= -10 && gv <= 20) GapVertical = gv;
            }

            void ReadDockSection(string sec)
            {
                var mc = _ini.Get(sec, "MotherClearanceMargin").ToDouble(MotherClearanceMargin);
                if (mc >= 5 && mc <= 60) MotherClearanceMargin = mc;
                var hd = _ini.Get(sec, "HoverDistance").ToDouble(HoverDistance);
                if (hd >= 30 && hd <= 1000) HoverDistance = hd;
                if (_ini.ContainsKey(sec, "AutoUnload"))
                    AutoUnload = _ini.Get(sec, "AutoUnload").ToBoolean(true);
            }

            void ReadTagsSection(string sec)
            {
                if (_ini.ContainsKey(sec, "Reference")) ReferenceTag = IniS(_ini, sec, "Reference");
                if (_ini.ContainsKey(sec, "Camera")) CameraTag = IniS(_ini, sec, "Camera");
                if (_ini.ContainsKey(sec, "Connector")) ConnectorTag = IniS(_ini, sec, "Connector");
                // A blank Connector tag never means "every connector": fall back to the default job tag.
                if (ConnectorTag.Length == 0) ConnectorTag = "[AMS Dock]";
                if (_ini.ContainsKey(sec, "Lcd")) LcdTag = IniS(_ini, sec, "Lcd");
                if (_ini.ContainsKey(sec, "Sound")) SoundTag = IniS(_ini, sec, "Sound");
                if (_ini.ContainsKey(sec, "Quota")) QuotaTag = IniS(_ini, sec, "Quota");
                if (_ini.ContainsKey(sec, "Emergency")) EmergencyTag = IniS(_ini, sec, "Emergency");
            }

            void ReadDisplaySection()
            {
                if (_ini.ContainsKey(SecDisplay, "Text Panels"))
                    TextPanels = _ini.Get(SecDisplay, "Text Panels").ToBoolean(false);
            }

            void ReadQuotaSection()
            {
                for (var i = 0; i < OreCount; i++)
                {
                    var name = OreName(i);
                    if (!_ini.ContainsKey(SecQuotas, name)) continue;
                    var q = _ini.Get(SecQuotas, name).ToDouble(0);
                    if (q < 0) q = 0;
                    if (q > 1000000000000.0) q = 1000000000000.0;
                    Quota[i] = q;
                }
            }

            void ReadCatalogSection()
            {
                if (_ini.ContainsKey(SecCatalog, "Catalog"))
                    Catalog = _ini.Get(SecCatalog, "Catalog").ToBoolean(true);
            }

            void WriteOwned(bool hasSnap, bool migrateLegacy)
            {
                SetKept(SecComms, "ChannelTag", ChannelTag, hasSnap, migrateLegacy ? LegacySec : null);
                SetKept(SecComms, "TxTicks", TxTicks.ToString(), hasSnap, migrateLegacy ? LegacySec : null);
                SetKept(SecComms, "BeaconIntervalTicks", BeaconIntervalTicks.ToString(), hasSnap, migrateLegacy ? LegacySec : null);

                SetKept(SecScan, "ScanRange", FmtD(ScanRange), hasSnap, migrateLegacy ? LegacySec : null);
                SetKept(SecScan, "MaxChargeDist", FmtD(MaxChargeDist), hasSnap, migrateLegacy ? LegacySec : null);
                SetKept(SecScan, "MaxDepth", FmtD(MaxDepth), hasSnap, migrateLegacy ? LegacySec : null);
                SetKept(SecScan, "StandoffDist", FmtD(StandoffDist), hasSnap, migrateLegacy ? LegacySec : null);
                SetKept(SecScan, "GapHorizontal", FmtD(GapHorizontal), hasSnap, null);
                _ini.SetComment(SecScan, "GapHorizontal", "m added to shaft pitch on next mine: sideways in a row / between rows (+/-)");
                SetKept(SecScan, "GapVertical", FmtD(GapVertical), hasSnap, null);

                SetKept(SecDock, "MotherClearanceMargin", FmtD(MotherClearanceMargin), hasSnap, migrateLegacy ? LegacySec : null);
                SetKept(SecDock, "HoverDistance", FmtD(HoverDistance), hasSnap, null);
                SetKept(SecDock, "AutoUnload", AutoUnload ? "true" : "false", hasSnap, null);

                var legTag = migrateLegacy ? LegacyTagSec : null;
                SetKept(SecTags, "Reference", ReferenceTag, hasSnap, legTag);
                SetKept(SecTags, "Camera", CameraTag, hasSnap, legTag);
                SetKept(SecTags, "Connector", ConnectorTag, hasSnap, legTag);
                SetKept(SecTags, "Lcd", LcdTag, hasSnap, legTag);
                SetKept(SecTags, "Sound", SoundTag, hasSnap, legTag);
                SetKept(SecTags, "Quota", QuotaTag, hasSnap, null);
                SetKept(SecTags, "Emergency", EmergencyTag, hasSnap, legTag);

                SetKept(SecDisplay, "Text Panels", TextPanels ? "true" : "false", hasSnap, null);
                SetKept(SecCatalog, "Catalog", Catalog ? "true" : "false", hasSnap, null);
                for (var i = 0; i < OreCount; i++)
                    SetKept(SecQuotas, OreName(i), FmtD(Quota[i]), hasSnap, null);
            }

            // Writes the keys this session edits, then re-reads so other keys and foreign sections stay.
            public bool Store(IMyProgrammableBlock me)
            {
                if (me == null || BadCustomData) return false;
                var raw = me.CustomData ?? "";
                _ini.Clear();
                if (raw.Trim().Length > 0)
                {
                    MyIniParseResult res;
                    if (!_ini.TryParse(raw, out res)) return false;
                }
                _ini.Set(SecDisplay, "Text Panels", TextPanels);
                _ini.Set(SecCatalog, "Catalog", Catalog);
                _ini.Set(SecTags, "Quota", QuotaTag ?? "");
                for (var i = 0; i < OreCount; i++)
                    _ini.Set(SecQuotas, OreName(i), Quota[i]);
                _ini.Set(SecScan, "MaxDepth", MaxDepth);
                _ini.Set(SecScan, "StandoffDist", StandoffDist);
                _ini.Set(SecScan, "ScanRange", ScanRange);
                _ini.Set(SecComms, "TxTicks", TxTicks);
                _ini.Set(SecComms, "BeaconIntervalTicks", BeaconIntervalTicks);
                _ini.Set(SecDock, "MotherClearanceMargin", MotherClearanceMargin);
                _ini.Set(SecDock, "HoverDistance", HoverDistance);
                _ini.Set(SecDock, "AutoUnload", AutoUnload);
                me.CustomData = _ini.ToString();
                SyncCustomData(me);
                return !BadCustomData;
            }

            void SnapshotIni()
            {
                _snapSec.Clear();
                _snapKey.Clear();
                _snapVal.Clear();
                _secBuf.Clear();
                _ini.GetSections(_secBuf);
                for (var s = 0; s < _secBuf.Cnt(); s++)
                {
                    _keyBuf.Clear();
                    _ini.GetKeys(_secBuf[s], _keyBuf);
                    for (var k = 0; k < _keyBuf.Cnt(); k++)
                    {
                        var item = _keyBuf[k];
                        _snapSec.Add(item.Section);
                        _snapKey.Add(item.Name);
                        _snapVal.Add(_ini.Get(item.Section, item.Name).ToString(""));
                    }
                }
            }

            int FindSnap(string section, string key)
            {
                for (var i = 0; i < _snapKey.Cnt(); i++)
                {
                    if (EqI(_snapSec[i], section)
                        && EqI(_snapKey[i], key))
                        return i;
                }
                return -1;
            }

            void SetKept(string section, string key, string fallback, bool hasSnap, string legacySection)
            {
                if (hasSnap)
                {
                    var at = FindSnap(section, key);
                    if (at >= 0) { _ini.Set(section, key, _snapVal[at]); return; }
                    if (legacySection != null)
                    {
                        var leg = FindSnap(legacySection, key);
                        if (leg >= 0) { _ini.Set(section, key, _snapVal[leg]); return; }
                    }
                }
                _ini.Set(section, key, fallback);
            }

            static bool IsOwnedSection(string sec)
            {
                return EqI(sec, LegacySec)
                    || EqI(sec, SecComms)
                    || EqI(sec, SecScan)
                    || EqI(sec, SecDock)
                    || EqI(sec, SecTags)
                    || EqI(sec, SecDisplay)
                    || EqI(sec, SecQuotas)
                    || EqI(sec, SecCatalog)
                    || sec.StartsWith(HeaderPrefix, StringComparison.OrdinalIgnoreCase);
            }

            static bool IsOwnedLegacyTagKey(string key)
            {
                return EqI(key, "Reference")
                    || EqI(key, "Camera")
                    || EqI(key, "Connector")
                    || EqI(key, "Lcd")
                    || EqI(key, "Sound")
                    || EqI(key, "Emergency");
            }

            void WriteForeign(bool migrateLegacy)
            {
                for (var i = 0; i < _snapKey.Cnt(); i++)
                {
                    var sec = _snapSec[i];
                    if (IsOwnedSection(sec)) continue;
                    if (migrateLegacy
                        && EqI(sec, LegacyTagSec)
                        && IsOwnedLegacyTagKey(_snapKey[i]))
                        continue;
                    _ini.Set(sec, _snapKey[i], _snapVal[i]);
                }
            }
        }
    }
}

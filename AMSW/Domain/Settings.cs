using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    partial class Program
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

            public string ChannelTag = DefaultTag;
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
            public double ShaftSpacingOverride = 0.0;
            // Full hull width / height the shaft pitch uses instead of the measured hull (0 = measured, ladders ignored).
            public double HullWidthOverride = 0.0;
            public double HullHeightOverride = 0.0;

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
                ChannelTag = DefaultTag;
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
                ShaftSpacingOverride = 0.0;
                HullWidthOverride = 0.0;
                HullHeightOverride = 0.0;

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
                    || raw.IxI("[" + SecTransit + "]") >= 0
                    || raw.IxI("[" + SecMining + "]") >= 0
                    || raw.IxI("[" + SecSafety + "]") >= 0
                    || raw.IxI("[" + SecDock + "]") >= 0
                    || raw.IxI("[" + SecTags + "]") >= 0;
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
                    if (_ini.ContainsKey(LegacySec, "LcdTag")) LcdTag = IniS(_ini, LegacySec, "LcdTag", LcdTag);
                    if (_ini.ContainsSection(LegacyTagSec)) ReadTagsSection(LegacyTagSec);
                }

                if (_ini.ContainsSection(SecComms)) ReadCommsSection(SecComms);
                if (_ini.ContainsSection(SecTransit)) ReadTransitSection(SecTransit);
                if (_ini.ContainsSection(SecMining)) ReadMiningSection(SecMining);
                if (_ini.ContainsSection(SecSafety)) ReadSafetySection(SecSafety);
                if (_ini.ContainsSection(SecDock)) ReadDockSection(SecDock);
                if (_ini.ContainsSection(SecTags)) ReadTagsSection(SecTags);
            }

            // Reads a double key and keeps the current value unless the read value is inside [lo, hi] (IniRz also accepts 0 = auto).
            double IniR(string sec, string key, double cur, double lo, double hi) { var v = IniD(_ini, sec, key, cur); return v >= lo && v <= hi ? v : cur; }
            double IniRz(string sec, string key, double cur, double lo, double hi) { var v = IniD(_ini, sec, key, cur); return v == 0.0 || (v >= lo && v <= hi) ? v : cur; }

            void ReadCommsSection(string sec)
            {
                var tag = IniS(_ini, sec, "ChannelTag", ChannelTag);
                if (tag.Length > 0) ChannelTag = tag;
                var tx = _ini.Get(sec, "TxTicks").ToInt32(TxTicks);
                if (tx >= 4 && tx <= 40) TxTicks = tx;
            }

            void ReadTransitSection(string sec)
            {
                CruiseSpeed = IniR(sec, "CruiseSpeed", CruiseSpeed, 3, 80);
                OpenSpaceSpeed = IniR(sec, "OpenSpaceSpeed", OpenSpaceSpeed, 10, 100);
                AsteroidClearDist = IniR(sec, "AsteroidClearDist", AsteroidClearDist, 30, 600);
                InsideObbMaxSpeed = IniR(sec, "InsideObbMaxSpeed", InsideObbMaxSpeed, 1.0, 10.0);
                SensorMargin = IniR(sec, "SensorMargin", SensorMargin, 1, 20);
                MotherSafetyMargin = IniR(sec, "HullMargin", MotherSafetyMargin, 2, 50);
            }

            void ReadMiningSection(string sec)
            {
                MineSpeed = IniR(sec, "MineSpeed", MineSpeed, 0.1, 4);
                RockApproachSpeed = IniR(sec, "RockApproachSpeed", RockApproachSpeed, 0.5, 15);
                ClearSpeed = IniR(sec, "ClearSpeed", ClearSpeed, 0.3, 3.0);
                ClearMargin = IniRz(sec, "ClearMargin", ClearMargin, 2.0, 20.0);
                BackoutSpeed = IniR(sec, "BackoutSpeed", BackoutSpeed, 0.5, 12);
                ShaftThrustCapPct = IniR(sec, "ShaftThrustCapPct", ShaftThrustCapPct, 10, 60);
                ShaftMaxAccel = IniR(sec, "ShaftMaxAccel", ShaftMaxAccel, 0.8, 8.0);
                DepleteDist = IniR(sec, "DepleteDist", DepleteDist, 1.5, 30);
                StoneOnlyDist = IniR(sec, "StoneOnlyDist", StoneOnlyDist, 0.5, 15);
                MaxStonePct = IniR(sec, "MaxStonePct", MaxStonePct, 30, 100);
                ShaftSpacingOverride = IniRz(sec, "ShaftSpacing", ShaftSpacingOverride, 1.5, 20);
                HullWidthOverride = IniRz(sec, "HullWidth", HullWidthOverride, 1.0, 60);
                HullHeightOverride = IniRz(sec, "HullHeight", HullHeightOverride, 1.0, 60);
                StuckSec = IniR(sec, "StuckSec", StuckSec, 5, 120);
            }

            void ReadSafetySection(string sec)
            {
                DrillFullPct = IniR(sec, "DrillFullPct", DrillFullPct, 50, 99.5);
                LowBattPct = IniR(sec, "LowBattPct", LowBattPct, 5, 60);
                LowH2Pct = IniR(sec, "LowH2Pct", LowH2Pct, 5, 60);
                ResumeCargoPct = IniR(sec, "ResumeCargoPct", ResumeCargoPct, 0, 50);
                ResumeBattPct = IniR(sec, "ResumeBattPct", ResumeBattPct, 10, 100);
                ResumeH2Pct = IniR(sec, "ResumeH2Pct", ResumeH2Pct, 10, 100);
            }

            void ReadDockSection(string sec)
            {
                var ad = IniD(_ini, sec, "HoverDist", _ini.Get(sec, "ApproachDist").ToDouble(ApproachDist));
                if (ad >= 15 && ad <= 120) ApproachDist = ad;
                HoverClearance = IniR(sec, "HoverClearance", HoverClearance, 5, 150);
                ShadowMinClearance = IniR(sec, "ShadowMinClearance", ShadowMinClearance, 15, 150);
                ShadowMaxClearance = IniR(sec, "ShadowMaxClearance", ShadowMaxClearance, ShadowMinClearance, 300);
                UndockDist = IniR(sec, "UndockDist", UndockDist, 5, 40);
                MaxDockMotherSpeed = IniR(sec, "MaxDockMotherSpeed", MaxDockMotherSpeed, 0.5, 40);
                MaxDockMotherAngSpeed = IniR(sec, "MaxDockMotherAngSpeed", MaxDockMotherAngSpeed, 0.01, 0.5);
                MaxDockMotherAccel = IniR(sec, "MaxDockMotherAccel", MaxDockMotherAccel, 0.2, 10);
                var ds = _ini.Get(sec, "DockSettleTicks").ToInt32(DockSettleTicks);
                if (ds >= 30 && ds <= 360) DockSettleTicks = ds;
            }

            void ReadTagsSection(string sec)
            {
                if (_ini.ContainsKey(sec, "Reference")) ReferenceTag = IniS(_ini, sec, "Reference", "");
                if (_ini.ContainsKey(sec, "Sensor")) SensorTag = IniS(_ini, sec, "Sensor", "");
                if (_ini.ContainsKey(sec, "DockConnector")) DockConnectorTag = IniS(_ini, sec, "DockConnector", "");
                if (_ini.ContainsKey(sec, "Ejector")) EjectorTag = IniS(_ini, sec, "Ejector", "");
                if (_ini.ContainsKey(sec, "Drill")) DrillTag = IniS(_ini, sec, "Drill", "");
                if (_ini.ContainsKey(sec, "Cargo")) CargoTag = IniS(_ini, sec, "Cargo", "");
                if (_ini.ContainsKey(sec, "Lcd")) LcdTag = IniS(_ini, sec, "Lcd", "");
                if (_ini.ContainsKey(sec, "Ignore")) IgnoreTag = IniS(_ini, sec, "Ignore", "");
            }

            void WriteOwned(bool hasSnap, bool migrateLegacy)
            {
                var leg = migrateLegacy ? LegacySec : null;

                SetKept(SecComms, "ChannelTag", ChannelTag, hasSnap, leg);
                SetKept(SecComms, "TxTicks", TxTicks.ToString(), hasSnap, leg);

                SetKept(SecTransit, "CruiseSpeed", FmtD(CruiseSpeed), hasSnap, leg);
                SetKept(SecTransit, "OpenSpaceSpeed", FmtD(OpenSpaceSpeed), hasSnap, leg);
                SetKept(SecTransit, "AsteroidClearDist", FmtD(AsteroidClearDist), hasSnap, leg);
                _ini.SetComment(SecTransit, "AsteroidClearDist", "Distance from asteroid hit beyond which transit may use OpenSpaceSpeed");
                SetKept(SecTransit, "InsideObbMaxSpeed", FmtD(InsideObbMaxSpeed), hasSnap, leg);
                SetKept(SecTransit, "SensorMargin", FmtD(SensorMargin), hasSnap, leg);
                SetKept(SecTransit, "HullMargin", FmtD(MotherSafetyMargin), hasSnap, leg);

                SetKept(SecMining, "MineSpeed", FmtD(MineSpeed), hasSnap, leg);
                SetKept(SecMining, "RockApproachSpeed", FmtD(RockApproachSpeed), hasSnap, leg);
                SetKept(SecMining, "ClearSpeed", FmtD(ClearSpeed), hasSnap, leg);
                SetKept(SecMining, "ClearMargin", FmtD(ClearMargin), hasSnap, leg);
                _ini.SetComment(SecMining, "ClearMargin", "0 = auto (4m small / 7m large)");
                SetKept(SecMining, "BackoutSpeed", FmtD(BackoutSpeed), hasSnap, leg);
                SetKept(SecMining, "ShaftThrustCapPct", FmtD(ShaftThrustCapPct), hasSnap, leg);
                SetKept(SecMining, "ShaftMaxAccel", FmtD(ShaftMaxAccel), hasSnap, leg);
                SetKept(SecMining, "DepleteDist", FmtD(DepleteDist), hasSnap, leg);
                SetKept(SecMining, "StoneOnlyDist", FmtD(StoneOnlyDist), hasSnap, leg);
                SetKept(SecMining, "MaxStonePct", FmtD(MaxStonePct), hasSnap, leg);
                SetKept(SecMining, "StuckSec", FmtD(StuckSec), hasSnap, leg);
                SetKept(SecMining, "HullWidth", FmtD(HullWidthOverride), hasSnap, leg);
                _ini.SetComment(SecMining, "HullWidth", "0 = measured (ladders ignored). Hull width/height in m for shaft spacing");
                SetKept(SecMining, "HullHeight", FmtD(HullHeightOverride), hasSnap, leg);
                SetKept(SecMining, "ShaftSpacing", FmtD(ShaftSpacingOverride), hasSnap, leg);
                _ini.SetComment(SecMining, "ShaftSpacing", "0 = auto. Fixed pitch in m for both axes");

                SetKept(SecSafety, "DrillFullPct", FmtD(DrillFullPct), hasSnap, leg);
                SetKept(SecSafety, "LowBattPct", FmtD(LowBattPct), hasSnap, leg);
                SetKept(SecSafety, "LowH2Pct", FmtD(LowH2Pct), hasSnap, leg);
                SetKept(SecSafety, "ResumeCargoPct", FmtD(ResumeCargoPct), hasSnap, leg);
                SetKept(SecSafety, "ResumeBattPct", FmtD(ResumeBattPct), hasSnap, leg);
                SetKept(SecSafety, "ResumeH2Pct", FmtD(ResumeH2Pct), hasSnap, leg);

                SetKept(SecDock, "HoverClearance", FmtD(HoverClearance), hasSnap, leg);
                SetKept(SecDock, "ShadowMinClearance", FmtD(ShadowMinClearance), hasSnap, leg);
                SetKept(SecDock, "ShadowMaxClearance", FmtD(ShadowMaxClearance), hasSnap, leg);

                var legTag = migrateLegacy ? LegacyTagSec : null;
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
                    || EqI(sec, SecTransit)
                    || EqI(sec, SecMining)
                    || EqI(sec, SecSafety)
                    || EqI(sec, SecDock)
                    || EqI(sec, SecTags)
                    || sec.StartsWith(HeaderPrefix, StringComparison.OrdinalIgnoreCase);
            }

            static bool IsOwnedLegacyTagKey(string key)
            {
                return EqI(key, "Reference")
                    || EqI(key, "Sensor")
                    || EqI(key, "DockConnector")
                    || EqI(key, "Ejector")
                    || EqI(key, "Drill")
                    || EqI(key, "Cargo")
                    || EqI(key, "Lcd")
                    || EqI(key, "Ignore");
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

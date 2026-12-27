using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        const string SeatSec = "AMSM";
        const string MenuHint = "W/S row  A/D set  Space ok  Q/E page  C back";
        const string GridHint = "WASD move  Space ok  Space+A/D set  Q/E page  C back";

        struct MenuRow
        {
            public int Kind;
            public int Id;
            public string Label;
            public string Value;
        }

        readonly MyIni _seatIni = new MyIni();
        readonly List<string> _seatSecs = new List<string>(4);
        readonly List<MenuRow> _menuRows = new List<MenuRow>(24);
        readonly List<long> _heldIds = new List<long>(8);

        bool _menuOpen;
        bool _menuReleasePending;
        long _menuSeatId;
        long _releaseSeatId;
        int _menuSurf = -1;
        int _menuPage;
        int _menuRow;
        int _connTop; // first visible tile index of the menu grid (row aligned)

        bool _spaceSet; // Space+A/D adjusted a value, so the Space release must not apply
        int _quotaStep;
        int _inputLock;
        bool _menuIsLocked;
        bool _spaceWasDown;
        bool _cWasDown;
        bool _qWasDown;
        bool _eWasDown;

        bool _snapValid;
        long _snapId;
        int _snapIdx;
        int _snapCt;
        int _snapAlign;
        float _snapSize;
        Color _snapFontC;
        Color _snapBgC;
        Color _snapScriptFg;
        Color _snapScriptBg;
        string _snapFont = "";
        string _snapScript = "";
        string _snapText = "";

        void ToggleMenu()
        {
            if (_menuOpen)
            {
                CloseMenu();
                return;
            }
            _alert = _blocks.Scan(GridTerminalSystem, Me, _cfg);
            IMyShipController seat = FindOccupied();
            if (seat == null)
            {
                _lastAction = "Sit in a seat to open the menu";
                _displayDirty = true;
                return;
            }
            EnsureSeatMenu(seat);
            _menuSeatId = seat.EntityId;
            _menuSurf = MenuSurfaceIndex(seat);
            _connTop = 0;
            _spaceSet = false;
            _menuPage = 0;
            _menuRow = 0;
            _snapValid = false;
            if (_menuSurf >= 0)
                TakeSnap(seat, _menuSurf);
            _menuOpen = true;
            HoldMenuSeat();
            // C already held must not close the menu on the open tick.
            _inputLock = 0;
            _menuIsLocked = false;
            _spaceWasDown = false;
            _cWasDown = true;
            _qWasDown = false;
            _eWasDown = false;
            _lastAction = "Menu open";
            _lastText = "";
            _displayDirty = true;
            if (_snapValid) Save();
        }

        void CloseMenu()
        {
            _releaseSeatId = _menuSeatId;
            if (_snapValid)
                RestoreMenuSnap();
            _snapValid = false;
            _menuOpen = false;
            _menuSeatId = 0;
            _menuSurf = -1;
            if (MoveHeld())
                _menuReleasePending = true;
            else
            {
                ReleaseHeldMain();
                _menuReleasePending = false;
                _releaseSeatId = 0;
            }
            _lastAction = "Menu closed";
            _lastText = "";
            _displayDirty = true;
            Save();
        }

        void TickMenu()
        {
            if (_menuReleasePending)
            {
                if (MoveHeld())
                    HoldMenuSeat();
                else
                {
                    ReleaseHeldMain();
                    _menuReleasePending = false;
                    _releaseSeatId = 0;
                    Save();
                }
            }
            if (!_menuOpen) return;
            IMyTerminalBlock block = GridTerminalSystem.GetBlockWithId(_menuSeatId);
            IMyShipController seat = block as IMyShipController;
            if (seat == null || seat.Closed || !seat.IsUnderControl)
            {
                CloseMenu();
                return;
            }
            // Keep the hold every tick while the menu owns the seat (same as Flight Systems).
            HoldMenuSeat();
            ReadMenuKeys(seat);
        }

        // Seat keys on _menuSeatId. Edges sample every tick, including a locked tick.
        // W/S/A/D are level-triggered and repeat once the lock expires (about every 11 ticks).
        void ReadMenuKeys(IMyShipController seat)
        {
            _inputLock++;
            if (_inputLock > 10)
            {
                _inputLock = 0;
                _menuIsLocked = false;
            }

            double x = seat.MoveIndicator.X;
            double y = seat.MoveIndicator.Y;
            double z = seat.MoveIndicator.Z;
            double roll = seat.RollIndicator;
            bool w = z < -0.1;
            bool s = z > 0.1;
            bool a = x < -0.1;
            bool d = x > 0.1;
            bool spaceDown = y > 0.1;
            bool cDown = y < -0.1;
            bool qDown = roll < -0.1;
            bool eDown = roll > 0.1;
            bool spaceEdge = spaceDown && !_spaceWasDown;
            bool cEdge = cDown && !_cWasDown;
            bool qEdge = qDown && !_qWasDown;
            bool eEdge = eDown && !_eWasDown;
            bool spaceRelease = !spaceDown && _spaceWasDown;
            _spaceWasDown = spaceDown;
            _cWasDown = cDown;
            _qWasDown = qDown;
            _eWasDown = eDown;
            // Space applies on release, unless Space+A/D adjusted a value while it was held (grid layout).
            if (spaceRelease)
            {
                bool set = _spaceSet;
                _spaceSet = false;
                if (!set && _menuOpen)
                {
                    MenuCommand("apply");
                    LockMenuInput();
                }
            }
            if (_menuIsLocked) return;

            if (cEdge && _menuPage == 0)
            {
                LockMenuInput();
                MenuCommand("back");
                return;
            }

            if (w)
            {
                LockMenuInput();
                MenuCommand("up");
            }
            if (s)
            {
                LockMenuInput();
                MenuCommand("down");
            }

            bool backed = false;
            if (cEdge)
            {
                LockMenuInput();
                MenuCommand("back");
                backed = true;
            }
            else if (qEdge || eEdge)
            {
                LockMenuInput();
                if (qEdge)
                {
                    _menuPage--;
                    if (_menuPage < 0) _menuPage = 6;
                    _menuRow = 0;
                    _connTop = 0;
                    _lastText = "";
                    _displayDirty = true;
                }
                else
                    MenuCommand("page");
                backed = true;
            }
            if (!_menuOpen) return;

            if (!backed && spaceEdge)
            {
                LockMenuInput();
                backed = true;
            }
            if (backed || !_menuOpen) return;

            if (d || a)
            {
                LockMenuInput();
                if (spaceDown && MenuNavCols() > 1)
                {
                    BuildMenuRows();
                    AdjustRow(d ? 1 : -1);
                    _spaceSet = true;
                    _lastText = "";
                    _displayDirty = true;
                }
                else
                    MenuCommand(d ? "right" : "left");
            }
        }

        void LockMenuInput()
        {
            _menuIsLocked = true;
            _inputLock = 0;
        }

        void MenuCommand(string cmd)
        {
            if (!_menuOpen)
            {
                _lastAction = "Menu closed";
                _displayDirty = true;
                return;
            }
            BuildMenuRows();
            if (cmd == "up" || cmd == "down" || cmd == "left" || cmd == "right")
                MoveMenuSelection(cmd);
            else if (cmd == "apply")
                ApplyRow();
            else if (cmd == "back")
            {
                if (_menuPage > 0)
                {
                    _menuPage--;
                    _menuRow = 0;
                    _connTop = 0;
                }
                else
                {
                    CloseMenu();
                    return;
                }
            }
            else if (cmd == "page")
            {
                _menuPage++;
                if (_menuPage > 6) _menuPage = 0;
                _menuRow = 0;
                _connTop = 0;
            }
            _lastText = "";
            _displayDirty = true;
        }

        void ToggleTextPanels()
        {
            _cfg.TextPanels = !_cfg.TextPanels;
            _lastText = "";
            _spriteBucket = -1;
            if (!_cfg.Store(Me))
                _lastAction = "Bad custom data; not saved";
            else
                _lastAction = _cfg.TextPanels ? "Text" : "Sprites";
            _displayDirty = true;
        }

        void BuildMenuRows()
        {
            _menuRows.Clear();
            if (_menuPage == 0)
            {
                AddRow(1, 10, "Scan", "");
                AddRow(1, 11, "Mine", "");
                AddRow(1, 12, "Recall", "");
                AddRow(1, 13, "Stop", "");
                AddRow(1, 14, "Hover", "");
                AddRow(1, 15, "Emergency", "");
                AddRow(1, 16, "Reload blocks", "");
                AddRow(1, 17, "Reset job/workers", "");
                AddRow(2, 0, "Depth", _cfg.MaxDepth.ToString("0") + "m");
                AddRow(2, 1, "Standoff", _cfg.StandoffDist.ToString("0") + "m");
                AddRow(2, 2, "Scan range", _cfg.ScanRange.ToString("0") + "m");
            }
            else if (_menuPage == 1)
            {
                for (int i = 0; i < AmsProtocol.OreCount; i++)
                    AddRow(4, i, AmsProtocol.OreName(i), QuotaValue(i));
            }
            else if (_menuPage == 2)
            {
                AddRow(3, 20, "Catalog", _cfg.Catalog ? "on" : "off");
                AddRow(1, 18, "Broadcast all GPS", "");
                if (_veins.Count == 0)
                    AddRow(0, 0, "Marks", "none");
                else
                {
                    for (int i = 0; i < _veins.Count; i++)
                    {
                        _sb2.Clear();
                        AppendGpsTileCoords(_sb2, i);
                        AddRow(5, i, VeinLabel(i), _sb2.ToString());
                    }
                }
            }
            else if (_menuPage == 3)
            {
                AddRow(0, 0, "Channel", _cfg.ChannelTag);
                AddRow(2, 3, "Tx ticks", _cfg.TxTicks.ToString());
                AddRow(2, 4, "Beacon", _cfg.BeaconIntervalTicks.ToString());
            }
            else if (_menuPage == 4)
            {
                AddRow(2, 5, "Clearance", _cfg.MotherClearanceMargin.ToString("0") + "m");
                AddRow(2, 6, "Hover dist", _cfg.HoverDistance.ToString("0") + "m");
                AddRow(3, 23, "Auto-unload", _cfg.AutoUnload ? "on" : "off");
                AddRow(3, 22, "Emergency", _emergency ? "on" : "off");
            }
            else if (_menuPage == 5)
            {
                // Dedicated Connectors page: every main-grid connector by block name, with its dock role.
                if (_blocks.AllConnectors.Count == 0)
                    AddRow(0, 0, "Connectors", "none");
                else
                {
                    for (int i = 0; i < _blocks.AllConnectors.Count; i++)
                    {
                        IMyShipConnector conn = _blocks.AllConnectors[i];
                        string name = conn != null && conn.CustomName != null ? conn.CustomName : "Connector";
                        if (name.Length > 26) name = name.Substring(0, 26);
                        int role = MotherBlocks.RoleOf(conn, MotherBlocks.JobTag(_cfg), _cfg.EmergencyTag);
                        AddRow(6, i, name, MotherBlocks.RoleLabel(role));
                    }
                }
            }
            else
                AddRow(3, 21, "Text Panels", _cfg.TextPanels ? "text" : "sprites");

            if (_menuRows.Count == 0) _menuRow = 0;
            else if (_menuRow >= _menuRows.Count) _menuRow = _menuRows.Count - 1;
            else if (_menuRow < 0) _menuRow = 0;
        }

        void AddRow(int kind, int id, string label, string value)
        {
            MenuRow row = new MenuRow();
            row.Kind = kind;
            row.Id = id;
            row.Label = label;
            row.Value = value;
            _menuRows.Add(row);
        }

        string BuildMenuText()
        {
            BuildMenuRows();
            _sb.Clear();
            _sb.Append("AMSM ").Append(MenuPageName(_menuPage));
            if (_menuPage == 1)
                _sb.Append("  step ").Append(QuotaStepLabel());
            _sb.Append("  ").Append(_menuPage + 1).Append("/7\n");
            _sb.Append(_lastAction).Append('\n');
            int first = 0;
            int last = _menuRows.Count - 1;
            bool connPage = _menuPage == 5 && _blocks.AllConnectors.Count > 0;
            bool fallbackHint = connPage && _blocks.UsingFallbackJobDocks;
            // Text Panels mode is a 1-column list: a window of 8 tiles that keeps the selection visible.
            // Sprite mode keeps _connTop row aligned for DrawMenuGrid, so never move it here.
            if (_cfg.TextPanels && (_menuRows.Count > 8 || fallbackHint))
            {
                const int win = 8;
                int n = _menuRows.Count;
                if (_menuRow < _connTop) _connTop = _menuRow;
                if (_menuRow >= _connTop + win) _connTop = _menuRow - win + 1;
                if (_connTop > n - win) _connTop = n - win;
                if (_connTop < 0) _connTop = 0;
                first = _connTop;
                last = Math.Min(n - 1, first + win - 1);
                if (n > win || fallbackHint)
                {
                    if (n > win)
                        _sb.Append(first > 0 ? "^ " : "  ").Append(first + 1).Append('-').Append(last + 1).Append(" / ").Append(n)
                           .Append(last < n - 1 ? " v" : "");
                    if (fallbackHint) _sb.Append(n > win ? "  " : "").Append("No JOB set - using all");
                    _sb.Append('\n');
                }
            }
            for (int i = first; i <= last; i++)
            {
                MenuRow row = _menuRows[i];
                _sb.Append(i == _menuRow ? "> " : "  ");
                _sb.Append(row.Label);
                if (!string.IsNullOrEmpty(row.Value))
                    _sb.Append("  ").Append(row.Value);
                _sb.Append('\n');
            }
            _sb.Append(MenuNavCols() > 1 ? GridHint : MenuHint).Append('\n');
            return _sb.ToString();
        }

        static string MenuPageName(int page)
        {
            switch (page)
            {
                case 0: return "Job";
                case 1: return "Quotas";
                case 2: return "Catalog";
                case 3: return "Comms";
                case 4: return "Docking";
                case 5: return "Connectors";
                default: return "Display";
            }
        }

        void AdjustRow(int dir)
        {
            if (_menuRow < 0 || _menuRow >= _menuRows.Count) return;
            MenuRow row = _menuRows[_menuRow];
            if (row.Kind == 2) NudgeNumber(row.Id, dir);
            else if (row.Kind == 3) FlipToggle(row.Id);
            else if (row.Kind == 4) NudgeQuota(row.Id, dir);
            else if (row.Kind == 6) CycleConnectorRole(row.Id, dir);
        }

        void ApplyRow()
        {
            if (_menuRow < 0 || _menuRow >= _menuRows.Count) return;
            MenuRow row = _menuRows[_menuRow];
            if (row.Kind == 1)
            {
                if (row.Id == 10) HandleCommand("scan");
                else if (row.Id == 11) HandleCommand("mine");
                else if (row.Id == 12) HandleCommand("recall");
                else if (row.Id == 13) HandleCommand("stop");
                else if (row.Id == 14) HandleCommand("hover");
                else if (row.Id == 15) HandleCommand("emergency");
                else if (row.Id == 16) ReloadBlocks();
                else if (row.Id == 17) ResetJobWorkers();
                else if (row.Id == 18) BroadcastCatalogGps(-1);
                return;
            }
            if (row.Kind == 6)
            {
                CycleConnectorRole(row.Id, 1);
                return;
            }
            if (row.Kind == 3)
                FlipToggle(row.Id);
            else if (row.Kind == 4)
            {
                _quotaStep++;
                if (_quotaStep > 3) _quotaStep = 0;
                _lastAction = "Quota step " + QuotaStepLabel();
            }
            else if (row.Kind == 5)
                BroadcastCatalogGps(row.Id);
            else if (row.Kind == 0)
                _lastAction = "Edit in Custom Data";
        }

        void NudgeNumber(int id, int dir)
        {
            if (id == 0)
            {
                double d = _cfg.MaxDepth + dir;
                if (d < 5) d = 5;
                if (d > 500) d = 500;
                _cfg.MaxDepth = d;
                if (_plan.Active) _plan.MaxDepth = d;
                _lastAction = "Max bore depth set to " + d.ToString("0.0") + "m";
                if (!_cfg.Store(Me))
                    _lastAction = "Bad custom data; depth kept this session";
                Save();
                return;
            }
            if (id == 1)
            {
                double v = _cfg.StandoffDist + dir;
                if (v < 6) v = 6;
                if (v > 80) v = 80;
                _cfg.StandoffDist = v;
                _lastAction = "Standoff " + v.ToString("0") + "m";
            }
            else if (id == 2)
            {
                double v = _cfg.ScanRange + (dir * 100);
                if (v < 50) v = 50;
                if (v > 20000) v = 20000;
                _cfg.ScanRange = v;
                _lastAction = "Scan range " + v.ToString("0") + "m";
            }
            else if (id == 3)
            {
                _cfg.TxTicks = NudgeInt(_cfg.TxTicks, 1, 4, 40, dir);
                _tx.DefaultTicks = _cfg.TxTicks;
                _lastAction = "Tx ticks " + _cfg.TxTicks.ToString();
            }
            else if (id == 4)
            {
                _cfg.BeaconIntervalTicks = NudgeInt(_cfg.BeaconIntervalTicks, 5, 30, 240, dir);
                _lastAction = "Beacon " + _cfg.BeaconIntervalTicks.ToString();
            }
            else if (id == 6)
            {
                double v = _cfg.HoverDistance + dir * 10;
                if (v < 30) v = 30;
                if (v > 1000) v = 1000;
                _cfg.HoverDistance = v;
                _lastAction = "Hover dist " + v.ToString("0") + "m";
            }
            else if (id == 5)
            {
                double v = _cfg.MotherClearanceMargin + dir;
                if (v < 5) v = 5;
                if (v > 60) v = 60;
                _cfg.MotherClearanceMargin = v;
                _lastAction = "Clearance " + v.ToString("0") + "m";
            }
            else
                return;
            if (!_cfg.Store(Me))
                _lastAction = "Bad custom data; not saved";
        }

        void NudgeQuota(int index, int dir)
        {
            if (index < 0 || index >= AmsProtocol.OreCount) return;
            double q = _cfg.Quota[index] + (dir * QuotaStepValue());
            if (q < 0) q = 0;
            if (q > 1000000000000.0) q = 1000000000000.0;
            _cfg.Quota[index] = q;
            if (!_cfg.Store(Me))
                _lastAction = "Bad custom data; not saved";
            else
                _lastAction = AmsProtocol.OreName(index) + " quota " + (q <= 0 ? "off" : FormatAmt(q));
        }

        void FlipToggle(int id)
        {
            if (id == 20)
            {
                _cfg.Catalog = !_cfg.Catalog;
                if (!_cfg.Store(Me))
                    _lastAction = "Bad custom data; not saved";
                else
                    _lastAction = _cfg.Catalog ? "Catalog on" : "Catalog off";
            }
            else if (id == 21)
                ToggleTextPanels();
            else if (id == 22)
            {
                if (_emergency) ClearEmergency();
                else HandleCommand("emergency");
            }
            else if (id == 23)
            {
                _cfg.AutoUnload = !_cfg.AutoUnload;
                if (!_cfg.AutoUnload) SetMotherCargoFull(false);
                if (!_cfg.Store(Me))
                    _lastAction = "Bad custom data; not saved";
                else
                    _lastAction = _cfg.AutoUnload ? "Auto-unload on" : "Auto-unload off";
                _displayDirty = true;
            }
        }

        // Cycles a connector role: right/apply off -> job -> emerg -> off, left the other way.
        // Only the role lines in the connector's Custom Data change; other content is kept.
        void CycleConnectorRole(int index, int dir)
        {
            if (index < 0 || index >= _blocks.AllConnectors.Count)
            {
                _lastAction = "Connector missing";
                return;
            }
            IMyShipConnector conn = _blocks.AllConnectors[index];
            if (conn == null || conn.Closed)
            {
                _lastAction = "Connector missing";
                return;
            }
            _cfg.SyncCustomData(Me);
            if (_cfg.BadCustomData)
            {
                _lastAction = "Bad custom data";
                return;
            }
            string jobTag = MotherBlocks.JobTag(_cfg);
            string emTag = _cfg.EmergencyTag;
            int role = MotherBlocks.RoleOf(conn, jobTag, emTag);
            int next = dir < 0 ? role - 1 : role + 1;
            if (next > 2) next = 0;
            if (next < 0) next = 2;
            if (next == 2 && string.IsNullOrEmpty(emTag)) next = dir < 0 ? 1 : 0;

            ConnectorStamp.RemoveLine(conn, jobTag);
            if (!string.IsNullOrEmpty(emTag)) ConnectorStamp.RemoveLine(conn, emTag);
            if (next == 1) ConnectorStamp.AppendLine(conn, jobTag);
            else if (next == 2) ConnectorStamp.AppendLine(conn, emTag);

            _alert = _blocks.Scan(GridTerminalSystem, Me, _cfg);
            string name = conn.CustomName != null ? conn.CustomName : "Connector";
            _lastAction = name + " " + MotherBlocks.RoleLabel(next);
        }

        string QuotaValue(int index)
        {
            string have = FormatAmt(_have[index]);
            if (_cfg.Quota[index] <= 0)
                return have + " / off";
            return have + " / " + FormatAmt(_cfg.Quota[index]);
        }

        string QuotaStepLabel()
        {
            switch (_quotaStep)
            {
                case 1: return "10k";
                case 2: return "100k";
                case 3: return "1M";
                default: return "1k";
            }
        }

        double QuotaStepValue()
        {
            switch (_quotaStep)
            {
                case 1: return 10000;
                case 2: return 100000;
                case 3: return 1000000;
                default: return 1000;
            }
        }

        static int NudgeInt(int value, int step, int min, int max, int dir)
        {
            long n = (long)value + (long)step * dir;
            if (n < min) n = min;
            if (n > max) n = max;
            return (int)n;
        }


        IMyShipController FindOccupied()
        {
            IMyShipController any = null;
            IMyShipController pit = null;
            for (int i = 0; i < _blocks.Controllers.Count; i++)
            {
                IMyShipController c = _blocks.Controllers[i];
                if (c == null || c.Closed || !c.IsUnderControl) continue;
                if (any == null) any = c;
                if (pit == null && (c is IMyCockpit)) pit = c;
            }
            if (pit != null) return pit;
            return any;
        }

        // Keen's ControlThrusters / IsMainCockpit setters silently no-op when another seat on the grid is main.
        // SetValueBool uses the terminal property path, which writes the private fields (same as Flight Systems).
        static void SetThrusters(IMyShipController c, bool on) { c.SetValueBool("ControlThrusters", on); }
        static void SetWheels(IMyShipController c, bool on) { c.SetValueBool("ControlWheels", on); }
        static void SetMain(IMyShipController c, bool on) { c.SetValueBool("MainCockpit", on); }

        // Passenger seats cannot fly the ship, so they can neither lock the seated player nor keep scripts flying.
        static bool CanDriveShip(IMyShipController c)
        {
            IMyCockpit pit = c as IMyCockpit;
            return pit == null || pit.CanControlShip;
        }

        void RememberHeld(long id)
        {
            for (int i = 0; i < _heldIds.Count; i++)
                if (_heldIds[i] == id) return;
            _heldIds.Add(id);
        }

        // Flight Systems hold: every empty controller that can drive becomes main so scripts keep flying the ship
        // while the occupied seat only drives the menu. A spare cockpit is preferred as main; a remote is main only
        // when no spare cockpit exists. The seated cockpit keeps ControlThrusters on (off kills dampeners);
        // another controller being main locks its input. Never gyro or thruster overrides.
        void HoldMenuSeat()
        {
            List<IMyShipController> list = _blocks.Controllers;
            bool spareCockpit = false;
            for (int i = 0; i < list.Count; i++)
            {
                IMyShipController c = list[i];
                if (c == null || c.Closed || !CanDriveShip(c)) continue;
                if (!c.IsUnderControl && c is IMyCockpit) spareCockpit = true;
            }
            bool changed = false;
            for (int i = 0; i < list.Count; i++)
            {
                IMyShipController c = list[i];
                if (c == null || c.Closed || !CanDriveShip(c) || c.IsUnderControl) continue;
                if (!c.ControlThrusters) SetThrusters(c, true);
                bool main = !spareCockpit || c is IMyCockpit;
                if (c.IsMainCockpit != main) SetMain(c, main);
                if (main && !_heldIds.Contains(c.EntityId))
                {
                    RememberHeld(c.EntityId);
                    changed = true;
                }
            }
            if (changed) Save();
        }

        // Same as Flight Systems ResetControllers: clear Main Cockpit on the held controllers and give the
        // menu seat its thruster/wheel control back through the terminal properties.
        void ReleaseHeldMain()
        {
            for (int i = 0; i < _heldIds.Count; i++)
            {
                IMyShipController c = GridTerminalSystem.GetBlockWithId(_heldIds[i]) as IMyShipController;
                if (c != null && !c.Closed) SetMain(c, false);
            }
            _heldIds.Clear();
            long id = _releaseSeatId != 0 ? _releaseSeatId : _menuSeatId;
            IMyShipController seat = id != 0 ? GridTerminalSystem.GetBlockWithId(id) as IMyShipController : null;
            if (seat == null || seat.Closed) seat = FindOccupied();
            if (seat == null) return;
            SetThrusters(seat, true);
            SetWheels(seat, true);
        }

        // Recompile while the menu was open: the menu starts closed, so hand Main Cockpit back (Storage H| lines).
        void RestoreHeldAfterRecompile()
        {
            if (_heldIds.Count == 0) return;
            _releaseSeatId = _snapId;
            ReleaseHeldMain();
            _releaseSeatId = 0;
        }

        void AppendHeldStorage(StringBuilder sb)
        {
            for (int i = 0; i < _heldIds.Count; i++)
                sb.Append("H|").Append(_heldIds[i]).Append('\n');
        }

        void LoadHeldLine(string line)
        {
            long id;
            if (AmsProtocol.TryParseLong(line.Substring(2), out id) && id != 0)
                RememberHeld(id);
        }
        bool MoveHeld()
        {
            long id = _releaseSeatId != 0 ? _releaseSeatId : _menuSeatId;
            IMyShipController c = null;
            if (id != 0)
            {
                IMyTerminalBlock block = GridTerminalSystem.GetBlockWithId(id);
                c = block as IMyShipController;
                if (c != null && (c.Closed || !c.IsUnderControl))
                    c = null;
            }
            if (c == null)
                c = FindOccupied();
            if (c == null) return false;
            double mx = c.MoveIndicator.X;
            double my = c.MoveIndicator.Y;
            double mz = c.MoveIndicator.Z;
            double roll = c.RollIndicator;
            if (mx < 0) mx = -mx;
            if (my < 0) my = -my;
            if (mz < 0) mz = -mz;
            if (roll < 0) roll = -roll;
            return mx > 0.1 || my > 0.1 || mz > 0.1 || roll > 0.1;
        }

        void EnsureSeatMenu(IMyTerminalBlock seat)
        {
            if (seat == null) return;
            string data = seat.CustomData ?? "";
            _seatIni.Clear();
            if (data.Trim().Length > 0)
            {
                MyIniParseResult res;
                if (!_seatIni.TryParse(data, out res)) return;
            }
            if (_seatIni.ContainsKey(SeatSec, "Menu")) return;
            _seatIni.Set(SeatSec, "Menu", "-1");
            seat.CustomData = _seatIni.ToString();
        }

        int MenuSurfaceIndex(IMyTerminalBlock seat)
        {
            IMyTextSurfaceProvider sp = seat as IMyTextSurfaceProvider;
            if (sp == null || sp.SurfaceCount <= 0) return -1;
            int count = sp.SurfaceCount;
            int slot = ReadMenuSlot(seat.CustomData, count);
            if (slot == -2) return -1;
            if (slot >= 0) return slot;
            if (count <= 1) return 0;
            int lcd1 = ReadLcd1(seat.CustomData, count, true);
            if (lcd1 < 0) lcd1 = ReadLcd1(seat.CustomData, count, false);
            if (lcd1 >= 0) return lcd1;
            return 0;
        }

        int ReadMenuSlot(string data, int count)
        {
            _seatIni.Clear();
            MyIniParseResult res;
            if (string.IsNullOrEmpty(data) || !_seatIni.TryParse(data, out res)) return -1;
            if (!_seatIni.ContainsKey(SeatSec, "Menu")) return -1;
            string v = _seatIni.Get(SeatSec, "Menu").ToString("").Trim();
            int n;
            if (v.Length == 0 || !int.TryParse(v, out n)) return -2;
            if (n == -1) return -1;
            if (n < 0 || n >= count) return -2;
            return n;
        }

        // ownSectionOnly: [AMSM] LCD1. Otherwise the first LCD1 key in any other section (e.g. [Flight Systems]).
        int ReadLcd1(string data, int count, bool ownSectionOnly)
        {
            _seatIni.Clear();
            MyIniParseResult res;
            if (string.IsNullOrEmpty(data) || !_seatIni.TryParse(data, out res)) return -1;
            if (ownSectionOnly)
                return ParseLcd1(_seatIni, SeatSec, count);
            _seatSecs.Clear();
            _seatIni.GetSections(_seatSecs);
            for (int i = 0; i < _seatSecs.Count; i++)
            {
                if (string.Equals(_seatSecs[i], SeatSec, StringComparison.OrdinalIgnoreCase)) continue;
                int n = ParseLcd1(_seatIni, _seatSecs[i], count);
                if (n >= 0) return n;
            }
            return -1;
        }

        static int ParseLcd1(MyIni ini, string sec, int count)
        {
            if (!ini.ContainsKey(sec, "LCD1")) return -1;
            string v = ini.Get(sec, "LCD1").ToString("").Trim();
            int n;
            if (v.Length == 0 || !int.TryParse(v, out n)) return -1;
            if (n < 0 || n >= count) return -1;
            return n;
        }

        void TakeSnap(IMyTerminalBlock seat, int index)
        {
            IMyTextSurfaceProvider sp = seat as IMyTextSurfaceProvider;
            if (sp == null || index < 0 || index >= sp.SurfaceCount) return;
            IMyTextSurface s = sp.GetSurface(index);
            if (s == null) return;
            _snapId = seat.EntityId;
            _snapIdx = index;
            _snapCt = (int)s.ContentType;
            _snapAlign = (int)s.Alignment;
            _snapSize = s.FontSize;
            _snapFontC = s.FontColor;
            _snapBgC = s.BackgroundColor;
            _snapScriptFg = s.ScriptForegroundColor;
            _snapScriptBg = s.ScriptBackgroundColor;
            string font = s.Font ?? "";
            if (font.Length > 64) font = font.Substring(0, 64);
            _snapFont = font;
            string script = s.Script ?? "";
            if (script.Length > 80) script = script.Substring(0, 80);
            _snapScript = script;
            string text = s.GetText() ?? "";
            if (text.Length > 1500) text = text.Substring(0, 1500);
            _snapText = text;
            _snapValid = true;
        }

        void RestoreMenuSnap()
        {
            if (!_snapValid) return;
            IMyTerminalBlock block = GridTerminalSystem.GetBlockWithId(_snapId);
            IMyTextSurfaceProvider sp = block as IMyTextSurfaceProvider;
            if (sp == null || _snapIdx < 0 || _snapIdx >= sp.SurfaceCount) return;
            IMyTextSurface s = sp.GetSurface(_snapIdx);
            if (s == null) return;
            if (_snapFont.Length > 0) s.Font = _snapFont;
            s.FontSize = _snapSize > 0.01f ? _snapSize : 1f;
            s.FontColor = _snapFontC;
            s.BackgroundColor = _snapBgC;
            int align = _snapAlign;
            if (align < 0 || align > 2) align = 0;
            s.Alignment = (TextAlignment)align;
            s.ScriptForegroundColor = _snapScriptFg;
            s.ScriptBackgroundColor = _snapScriptBg;
            s.Script = _snapScript ?? "";
            s.WriteText(_snapText ?? "");
            int ct = _snapCt;
            if (ct < 0 || ct > 2) ct = 0;
            s.ContentType = (ContentType)ct;
            if (ct == (int)ContentType.SCRIPT && (_snapScript == null || _snapScript.Length == 0))
            {
                MySpriteDrawFrame frame = s.DrawFrame();
                frame.Dispose();
            }
        }

        bool LoadSnapLine(string line)
        {
            string[] p = line.Split('|');
            if (p.Length < 24) return false;
            long id;
            int idx;
            int ct;
            int align;
            double size;
            if (!AmsProtocol.TryParseLong(p[1], out id)) return false;
            if (!AmsProtocol.TryParseInt(p[2], out idx)) return false;
            if (!AmsProtocol.TryParseInt(p[3], out ct)) return false;
            if (!AmsProtocol.TryParseInt(p[4], out align)) return false;
            if (!AmsProtocol.TryParseDouble(p[5], out size)) return false;
            Color font;
            Color bg;
            Color scriptFg;
            Color scriptBg;
            if (!ParseColor(p, 6, out font)) return false;
            if (!ParseColor(p, 10, out bg)) return false;
            if (!ParseColor(p, 14, out scriptFg)) return false;
            if (!ParseColor(p, 18, out scriptBg)) return false;
            _snapId = id;
            _snapIdx = idx;
            _snapCt = ct;
            _snapAlign = align;
            _snapSize = (float)size;
            _snapFontC = font;
            _snapBgC = bg;
            _snapScriptFg = scriptFg;
            _snapScriptBg = scriptBg;
            _snapFont = Unesc(p[22]);
            _snapScript = Unesc(p[23]);
            _snapValid = true;
            return true;
        }

        void AppendMenuSnap(StringBuilder sb)
        {
            if (!_snapValid) return;
            sb.Append("N|").Append(_snapId).Append('|').Append(_snapIdx).Append('|')
              .Append(_snapCt).Append('|').Append(_snapAlign).Append('|')
              .Append(AmsProtocol.FmtD(_snapSize)).Append('|');
            AppendColor(sb, _snapFontC);
            sb.Append('|');
            AppendColor(sb, _snapBgC);
            sb.Append('|');
            AppendColor(sb, _snapScriptFg);
            sb.Append('|');
            AppendColor(sb, _snapScriptBg);
            sb.Append('|').Append(Esc(_snapFont)).Append('|').Append(Esc(_snapScript)).Append('\n');
            sb.Append("Z|").Append(Esc(_snapText)).Append('\n');
        }

        static void AppendColor(StringBuilder sb, Color c)
        {
            sb.Append(c.R).Append('|').Append(c.G).Append('|').Append(c.B).Append('|').Append(c.A);
        }

        static bool ParseColor(string[] p, int i, out Color c)
        {
            c = Color.Black;
            int r;
            int g;
            int b;
            int a;
            if (p.Length < i + 4) return false;
            if (!AmsProtocol.TryParseInt(p[i], out r)) return false;
            if (!AmsProtocol.TryParseInt(p[i + 1], out g)) return false;
            if (!AmsProtocol.TryParseInt(p[i + 2], out b)) return false;
            if (!AmsProtocol.TryParseInt(p[i + 3], out a)) return false;
            if (r < 0) r = 0;
            if (g < 0) g = 0;
            if (b < 0) b = 0;
            if (a < 0) a = 0;
            if (r > 255) r = 255;
            if (g > 255) g = 255;
            if (b > 255) b = 255;
            if (a > 255) a = 255;
            c = new Color(r, g, b, a);
            return true;
        }

        static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '~') sb.Append("~t");
                else if (c == '|') sb.Append("~p");
                else if (c == '\n') sb.Append("~n");
                else if (c == '\r') sb.Append("~r");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static string Unesc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '~' || i + 1 >= s.Length)
                {
                    sb.Append(c);
                    continue;
                }
                char d = s[++i];
                if (d == 't') sb.Append('~');
                else if (d == 'p') sb.Append('|');
                else if (d == 'n') sb.Append('\n');
                else if (d == 'r') sb.Append('\r');
                else
                {
                    sb.Append('~');
                    sb.Append(d);
                }
            }
            return sb.ToString();
        }

        // Connectors page: worker-style cards in a grid, a few at a time, scrolling by row.
        // Columns of the Connectors card grid from the surface width: about one column per 240 px
        // (512 px screens 2, wide 1024 px screens 4), 1 to 4. Text mode is a 1-column list.
        int ConnectorCols(Vector2 area, int n)
        {
            int cols = (int)(area.X / 240f);
            if (cols > 4) cols = 4;
            if (cols > n) cols = n;
            if (cols < 1) cols = 1;
            return cols;
        }

        IMyTextSurface MenuSurface()
        {
            if (_menuSeatId == 0 || _menuSurf < 0) return null;
            IMyTerminalBlock block = GridTerminalSystem.GetBlockWithId(_menuSeatId);
            IMyTextSurfaceProvider sp = block as IMyTextSurfaceProvider;
            if (sp == null || _menuSurf >= sp.SurfaceCount) return null;
            return sp.GetSurface(_menuSurf);
        }

        // Surface whose grid every menu screen copies: the menu seat surface, else the PB screen, else the first info LCD.
        IMyTextSurface MenuLayoutSurface()
        {
            IMyTextSurface surf = MenuSurface();
            if (surf != null) return surf;
            if (Me.SurfaceCount > 0) return Me.GetSurface(0);
            for (int i = 0; i < _blocks.Lcds.Count; i++)
            {
                IMyTextPanel lcd = _blocks.Lcds[i];
                if (lcd != null && !lcd.Closed) return lcd;
            }
            return null;
        }

        // Columns used by navigation and by every drawn menu surface, computed live from the layout surface width.
        int MenuNavCols()
        {
            int n = _menuRows.Count;
            if (_cfg.TextPanels || n <= 0) return 1;
            IMyTextSurface surf = MenuLayoutSurface();
            if (surf == null) return n < 2 ? n : 2;
            Vector2 view;
            Vector2 area;
            Viewport(surf, out view, out area);
            return ConnectorCols(area, n);
        }

        // Grid navigation for every menu page: W/S move one row (same column), A/D one column (same row).
        // Edges wrap. With one column (narrow LCD or Text Panels mode) W/S move up/down and A/D adjust the value.
        void MoveMenuSelection(string cmd)
        {
            int n = _menuRows.Count;
            if (n <= 0) return;
            int cols = MenuNavCols();
            if (cols <= 1 && (cmd == "left" || cmd == "right"))
            {
                AdjustRow(cmd == "left" ? -1 : 1);
                return;
            }
            if (_menuRow >= n) _menuRow = n - 1;
            if (_menuRow < 0) _menuRow = 0;
            int rows = (n + cols - 1) / cols;
            int row = _menuRow / cols;
            int col = _menuRow % cols;
            int next;
            if (cmd == "up" || cmd == "down")
            {
                row += cmd == "up" ? -1 : 1;
                if (row < 0) row = rows - 1;
                if (row >= rows) row = 0;
                next = row * cols + col;
                // Partial last row: land on the last tile.
                if (next >= n) next = n - 1;
            }
            else
            {
                int rowStart = row * cols;
                int rowLen = Math.Min(cols, n - rowStart);
                col += cmd == "left" ? -1 : 1;
                if (col < 0) col = rowLen - 1;
                if (col >= rowLen) col = 0;
                next = rowStart + col;
            }
            _menuRow = next;
        }
        // Every menu page: worker-style cards in a grid sized from the surface, scrolling by row.
        void DrawMenuGrid(ref MySpriteDrawFrame frame, IMyTextSurface surf, Vector2 view, Vector2 area, float pad, float top, float bodyH)
        {
            int n = _menuRows.Count;
            bool connPage = _menuPage == 5;
            if (connPage && _blocks.AllConnectors.Count == 0)
            {
                DrawCard(ref frame, surf, view + new Vector2(pad, top), area.X - pad * 2f, Math.Min(bodyH, 110f), new Color(120, 120, 120), "Connectors", "None on this grid", "", "");
                return;
            }
            if (n == 0) return;
            // Same column count on every menu screen and in navigation, so movement always matches the drawn grid.
            int cols = MenuNavCols();
            if (cols > n) cols = n;
            if (cols < 1) cols = 1;
            int rows = (n + cols - 1) / cols;
            // Visible rows from the available height: cards about 100 px tall, 1 to 6 rows.
            int visRows = (int)((bodyH + pad) / (100f + pad));
            if (visRows < 1) visRows = 1;
            if (visRows > 6) visRows = 6;
            if (visRows > rows) visRows = rows;
            // The range line also carries the fallback hint while no connector is marked JOB.
            bool fallbackHint = connPage && _blocks.UsingFallbackJobDocks;
            float labelH = (rows > visRows || fallbackHint) ? 18f : 0f;
            float gridTop = top + labelH;
            float gridH = bodyH - labelH;

            int selRow = _menuRow / cols;
            int topRow = _connTop / cols;
            if (selRow < topRow) topRow = selRow;
            if (selRow >= topRow + visRows) topRow = selRow - visRows + 1;
            if (topRow > rows - visRows) topRow = rows - visRows;
            if (topRow < 0) topRow = 0;
            _connTop = topRow * cols;

            int start = _connTop;
            int end = Math.Min(n, start + visRows * cols);
            if (labelH > 0f)
            {
                _sb2.Clear();
                if (rows > visRows)
                {
                    if (start > 0) _sb2.Append("^ ");
                    _sb2.Append(start + 1).Append('-').Append(end).Append(" / ").Append(n);
                    if (end < n) _sb2.Append(" v");
                }
                if (fallbackHint)
                {
                    if (_sb2.Length > 0) _sb2.Append("   ");
                    _sb2.Append("No JOB set - using all");
                }
                string label = _sb2.ToString();
                float lsc = FitText(surf, label, "Debug", area.X - pad * 2f, 16f, 0.7f);
                frame.Add(new MySprite(SpriteType.TEXT, label, view + new Vector2(pad, top), new Vector2(area.X - pad * 2f, 16f), new Color(180, 180, 190), "Debug", TextAlignment.LEFT, lsc));
            }

            float tileW = (area.X - pad * (cols + 1f)) / cols;
            float tileH = (gridH - pad * (visRows + 1f)) / visRows;
            if (tileW < 8f) tileW = 8f;
            if (tileH < 8f) tileH = 8f;
            if (tileH > 120f) tileH = 120f;
            string jobTag = connPage ? MotherBlocks.JobTag(_cfg) : null;
            for (int i = start; i < end; i++)
            {
                MenuRow mr = _menuRows[i];
                string name = mr.Label ?? "";
                string val = mr.Value ?? "";
                Color bar = new Color(70, 80, 96);
                Color vc = new Color(190, 190, 200);
                bool roleTile = false;
                int role = 0;
                if (mr.Kind == 6 && i < _blocks.AllConnectors.Count)
                {
                    roleTile = true;
                    IMyShipConnector conn = _blocks.AllConnectors[i];
                    if (conn != null && conn.CustomName != null) name = conn.CustomName;
                    role = MotherBlocks.RoleOf(conn, jobTag, _cfg.EmergencyTag);
                    bar = role == 2 ? new Color(220, 130, 40) : role == 1 ? new Color(50, 180, 80) : new Color(120, 120, 120);
                    val = role == 2 ? "EMERG" : role == 1 ? "JOB" : "OFF";
                    vc = role == 2 ? new Color(240, 160, 60) : role == 1 ? new Color(90, 220, 110) : new Color(150, 150, 160);
                }
                int k = i - start;
                Vector2 tl = view + new Vector2(pad + (k % cols) * (tileW + pad), gridTop + pad + (k / cols) * (tileH + pad));
                bool sel = i == _menuRow;
                Color cyan = new Color(80, 200, 220);
                if (sel)
                {
                    float b = Math.Max(2f, pad * 0.5f);
                    frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", tl + new Vector2(tileW * 0.5f, tileH * 0.5f), new Vector2(tileW + b * 2f, tileH + b * 2f), cyan));
                }
                // Catalog cluster tiles: the short coordinate line may grow up to the title size when the tile has room.
                DrawCard(ref frame, surf, tl, tileW, tileH, sel ? cyan : bar, name, val, "", "", mr.Kind == 5 ? 1.05f : 0.9f);
                if (roleTile)
                {
                    // Role line in its role colour, over the card's grey second line.
                    float inn = Math.Max(2f, Math.Min(tileH * 0.08f, 8f));
                    float barW = Math.Max(4f, Math.Min(tileW * 0.07f, 12f));
                    float lineH = (tileH - inn * 2f) / 2f;
                    float textW = tileW - barW - inn * 3f;
                    if (textW < 8f) textW = 8f;
                    DrawLine(ref frame, surf, tl, inn * 2f + barW, inn + lineH, textW, lineH, val, vc, 0.9f);
                }
            }
        }
        void DrawMenuSprites(IMyTextSurface surf, bool flush)
        {
            BeginScript(surf);
            BuildMenuRows();
            Vector2 view;
            Vector2 area;
            Viewport(surf, out view, out area);
            _sb2.Clear();
            _sb2.Append("AMSM  ").Append(MenuPageName(_menuPage));
            if (_menuPage == 1)
                _sb2.Append("  step ").Append(QuotaStepLabel());
            string head = _sb2.ToString();
            float pad = Math.Max(4f, Math.Min(area.X, area.Y) * 0.02f);
            float headMax = Math.Min(area.Y * 0.1f, 32f);
            float headSc = FitText(surf, head, "Debug", area.X - pad * 2f, headMax, 1.1f);
            Vector2 headSz = Measure(surf, head, "Debug", headSc);
            string hint = MenuNavCols() > 1 ? GridHint : MenuHint;
            float hintSc = FitText(surf, hint, "Debug", area.X - pad * 2f, 22f, 0.7f);
            Vector2 hintSz = Measure(surf, hint, "Debug", hintSc);
            MySpriteDrawFrame frame = surf.DrawFrame();
            try
            {
                if (flush)
                    frame.Add(new MySprite());
                frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", view + area * 0.5f, area, Color.Black));
                frame.Add(new MySprite(SpriteType.TEXT, head, view + new Vector2(pad, pad * 0.4f), new Vector2(area.X - pad * 2f, headSz.Y), Color.White, "Debug", TextAlignment.LEFT, headSc));
                float hintY = area.Y - hintSz.Y - pad * 0.4f;
                frame.Add(new MySprite(SpriteType.TEXT, hint, view + new Vector2(pad, hintY), new Vector2(area.X - pad * 2f, hintSz.Y), new Color(160, 160, 170), "Debug", TextAlignment.LEFT, hintSc));
                float top = pad * 0.4f + headSz.Y + pad * 0.5f;
            if (!string.IsNullOrEmpty(_lastAction))
            {
                float actSc = FitText(surf, _lastAction, "Debug", area.X - pad * 2f, 20f, 0.65f);
                Vector2 actSz = Measure(surf, _lastAction, "Debug", actSc);
                frame.Add(new MySprite(SpriteType.TEXT, _lastAction, view + new Vector2(pad, top), new Vector2(area.X - pad * 2f, actSz.Y), new Color(200, 200, 140), "Debug", TextAlignment.LEFT, actSc));
                top += actSz.Y + pad * 0.3f;
            }
                float bodyH = hintY - top - pad;
                if (bodyH < 24f) bodyH = 24f;
                DrawMenuGrid(ref frame, surf, view, area, pad, top, bodyH);
            }
            finally
            {
                frame.Dispose();
            }
        }
    }
}

# Grid Systems

Space Engineers in-game automation scripts (MDK2 / C# 6).

## Scripts

### Automated Mining Systems (`AMSM` + `AMSW`)
A two-script autonomous mining system for small-grid miners docked to a mothership:

- **`AMSM` (Automated Mining Systems Mother)** — Runs on the mothership. Performs camera LIDAR scans of asteroids, reports the exact surface distance, tracks each worker's original docking connector, dispatches mining jobs, and sends low-frequency live docking beacons (supporting a gently moving mothership).
- **`AMSW` (Automated Mining Systems Worker)** — Runs on small-grid miners with zero Custom Data setup required. Undocks, flies to the LIDAR standoff, bores along the mothership-to-LIDAR line until non-stone ore is detected, ejects stone while mining (waiting for the stone ejector to drain when full, with a stall guard), steps automatically across concentric parallel shafts until the vein is exhausted, backs out cleanly, and docks back to its original mothership connector (aborting to standoff shadow if the mothership moves or turns too fast).

## Quick Start

1. Build `GridSystems.sln` in `Release | x64` — MDK2 deploys minified scripts directly to Space Engineers' local IngameScripts folder (`%APPDATA%\SpaceEngineers\IngameScripts\local\AMSM` and `AMSW`).
2. Load **`AMSM`** into a Programmable Block on the mothership (needs a forward camera or a camera with `[AMS]` or `LIDAR` in its name, a cockpit/remote control, and at least one connector).
3. Load **`AMSW`** into a Programmable Block on each docked small-grid miner (auto-detects cockpit/remote control, drills, cargo, connected docking connector, optional stone-ejecting sorter/connector, thrusters, gyros, batteries, and H2 tanks).
4. Aim the mothership camera at the asteroid above an ore deposit and run:
   - `scan` — displays **Surface Dist** (in meters).
   - Subtract Surface Dist from your ore detector signal distance to estimate bore depth.
   - `mine <depth>` (for example `mine 35`) — dispatches a docked worker to bore up to that depth and mine the entire vein.

## Commands

### AMSM (Mother)
- `scan [range]` — LIDAR raycast (default 2000 m); prints surface distance or charge ETA.
- `depth <meters>` — Set default max bore depth (default 60 m).
- `mine [depth]` — Dispatch stored LIDAR target to a ready docked worker.
- `recall` — Recall all active workers back to their original connectors.
- `stop` — Halt all active workers in place.
- `status` — Refresh status display.
- `reload` — Rescan mothership blocks.
- `reset` — Clear stored target and worker registry.

### AMSW (Worker)
- `status` — Refresh status display.
- `recall` — Back out safely and return to original mothership connector.
- `dock` — Request docking immediately.
- `stop` — Halt movement and turn drills off.
- `reload` — Rescan miner blocks.
- `reset` — Reset state to Docked / Idle.

## Optional Custom Data (`MyIni`)

Both scripts work out of the box with empty Custom Data. Optional overrides:
- **AMSM** `[AMSM]`: `ChannelTag`, `CameraTag`, `LcdTag`, `ScanRange`, `MaxDepth`, `StandoffDist`, `TxTicks`, `BeaconIntervalTicks`
- **AMSW** `[AMSW]`: `ChannelTag`, `LcdTag`, `TxTicks`, `CruiseSpeed`, `BoreSpeed`, `MineSpeed`, `BackoutSpeed`, `HoverDist` (default 50 m above the dock connector), `HullMargin` (default 5 m), `DepleteDist`, `DrillFullPct`, `StoneEmptyTicks`, `StoneStallTicks`, `LowBattPct`, `LowH2Pct`, `MaxShafts`, `ShaftSpacing`, `MaxDockMotherSpeed`, `MaxDockMotherAngSpeed`, `MaxDockMotherAccel`, `DockSettleTicks`

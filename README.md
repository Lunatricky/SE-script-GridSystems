# Grid Systems

Space Engineers in-game automation scripts (MDK2 / C# 6).

## Scripts

### Automated Mining Systems (`AMSM` + `AMSW`)
A two-script autonomous mining system for small-grid miners docked to a mothership:

- **`AMSM` (Automated Mining Systems Mother)** — Runs on the mothership. Performs camera LIDAR scans of asteroids, reports the exact surface distance, tracks each worker's original docking connector, dispatches mining jobs, sends live docking beacons with mothership OBB dimensions, and displays Flight Systems-style worker collision warnings (orange caution at `< 4x` stopping distance, red danger at `< 2x` stopping distance, optional tagged `[AMS]` sound block; never overrides pilot controls).
- **`AMSW` (Automated Mining Systems Worker)** — Runs on small-grid miners with zero Custom Data setup required. Undocks along the connector axis to `25 m + minerRadius` outside the mothership OBB (capped to `3.5 m/s` while inside the OBB), flies straight to the LIDAR standoff (only hopping a hull face if the line clips the OBB), bores along the mothership-to-LIDAR line until non-stone ore is detected, ejects stone while mining, steps across concentric parallel shafts until the vein is exhausted, backs out cleanly, lifts the near-asteroid speed cap to open-space speed once `> 150 m` clear of the asteroid and outside the OBB, dodges perpendicularly if a faster mothership closes on its corridor, dynamically scales shadowing standoff from live braking acceleration if the mothership moves or turns too fast, and powers down like Flight Systems when docked.

### Flight Systems

Copied from Lunatricky/FlightSystems (branch size-cleanup-dock-gps, commit f146108) and laid out like AMSM/AMSW: Domain, Enums, Features, UseCases, and Program.cs for wiring. Namespaces are IngameScript, matching the mining scripts. Behavior is unchanged. The original repository is left as it was.

Folders:
- Domain: grid, ini, GPS, physics, and helpers.
- Enums: states and label maps.
- Features: LCD and menu drawing, plus the flight, dock, climb, landing, reload, and menu-hold logic that used to live in Program.cs.
- UseCases: commands, subgrid rename, and connector stamps.

No Flight Systems class was moved into Shared. Shared still holds only the AMS classes (AmsProtocol, RepeatIgcSender, FlightMath), which Flight Systems does not use.

### Combat Systems

Copied from Lunatricky/CombatSystems (master, commit 4b231d6). The old MDK1 project file was replaced with an MDK2 SDK project like AMSM/AMSW. Program.cs now keeps the fields, constructor, and Main. Nested target state is in Domain/TargetingState.cs. Reload and targeting are in Features. No Combat Systems class was moved into Shared.

Aiming keeps the `AIM REFERENCE` turret under vanilla control. Other turrets on the same grid are given a scripted intercept through `SetTarget`. The intercept uses each turret's weapon speed, shooter velocity, filtered target acceleration, the detected hit position when the reference turret provides one, and natural gravity for projectile weapons. Rocket turrets use rocket or missile speed and skip gravity compensation. When the reference lock is lost, controlled turrets are returned to vanilla targeting.

### Missiles, Gimbal Cockpit, Railgun GAU

- MissileGuidance, MotherShip and TargetControl were copied from Lunatricky/Missiles master (49eeab2). They were already split into Domain, Enums and Features. LCDInfo/Draw.cs moved into Features.
- GimbalCockpit was copied from Lunatricky/SE-script-GimbalCockpit main (166c175). LCDInfo/Status.cs moved into Features.
- Railgun GAU was copied from Lunatricky/Railgun-GAU gausplit (a2dae83). The MDK1 project became an MDK2 SDK project with minify none. Utils moved to Domain and Enums. Sub-namespaces became IngameScript. A tracked deployed script under a literal $(APPDATA) folder was not copied.
- No class from these scripts was moved into Shared. IniSnapshot in Railgun GAU is close to Flight Systems but not identical (namespace and readonly), so both copies stay.

### Hive, relays, and small scripts

Also on this branch: SmartGridAI (Hive Systems), Auto CTC Setup, IGC Radar Relay, IGCRelay, BB receiver, BB sender, BurstBroadcast, Sensor Detection, Where's Waldo, RotorSkid, and Ship manager. Each old MDK1 project is an MDK2 SDK project with minify none. Small scripts stay as Program.cs. BB receiver, BB sender and BurstBroadcast were copied from SmartGridAI branch radar_logic (cae23ad), because master no longer has their source.

## Script version stamp

Every build writes a git stamp into the packed programmable-block script. The stamp is the short hash of the last commit that touched that script, not a manual release number.

`Directory.Build.targets` at the repo root generates `Version.cs` in the project folder before compile:

```csharp
partial class Program { const string GsStamp = "GS:a1b2c3d"; }
```

Each script calls `Echo(GsStamp);` at the start of `Main`, so the programmable block shows the stamp and MDK minify (including `full`) keeps the string. The source name is `GsStamp` because some scripts already use `V`. `Version.cs` is gitignored.

Per-folder hash: the stamp uses the last commit that touched the script's own project folder, plus any shared-code folder that project compiles. Today that is `Shared/` for every script that links a file from it, including AMSM, AMSW, Flight Systems, TargetControl, Combat Drone, Dock Control, Dock Pilot, and Raycast Test. A commit that only changes Combat Systems does not change Flight Systems' stamp.

Dirty marker: the stamp ends with `*`, for example `GS:a1b2c3d*`, only when those same folders have an uncommitted change that can alter the packed script. That means `.cs` sources, the `.csproj`, the project `.mdk.ini`, and `Instructions.readme` (MDK injects that file at the top of the packed script). Untracked or edited `blueprint-organizer.json`, `recipe.json`, `thumb.png`, and other metadata do not set `*`, because they are not packed into `script.cs`. A committed `recipe.json` change still updates the hash, so SE Blueprint Organizer can look up the recipe at that commit.

No git: if `git` is missing, the folder is not a git repo (zip download), or a git command waits longer than 10 seconds, the build still succeeds and stamps `GS:nogit`. The stamp step closes git stdin and disables git prompts so `mdk pack` cannot hang on an open build-host pipe.

Packed format: after minify the identifier `GsStamp` may be renamed, but the string literal stays. Find it with:

```text
GS:(?:[0-9a-f]{7,40}\*?|nogit)
```

SE Blueprint Organizer can later read that token from a blueprint's programmable-block code and look up the matching `recipe.json` in git history.

## Quick Start

1. Build `GridSystems.sln` in `Release | x64` — MDK2 deploys minified scripts directly to Space Engineers' local IngameScripts folder (`%APPDATA%\SpaceEngineers\IngameScripts\local\AMSM` and `AMSW`). Each packed script includes the git stamp described above.
2. Load **`AMSM`** into a Programmable Block on the mothership (needs a forward camera or a camera with `[AMS]` or `LIDAR` in its name, a cockpit/remote control, and at least one connector).
3. Load **`AMSW`** into a Programmable Block on each docked small-grid miner (auto-detects cockpit/remote control, drills, cargo, connected docking connector, optional stone-ejecting sorter/connector, thrusters, gyros, batteries, and H2 tanks).
4. Aim the mothership camera at the asteroid above an ore deposit and run:
   - `scan` — displays **Surface Dist** (in meters).
   - Subtract Surface Dist from your ore detector signal distance to estimate bore depth.
   - `mine <depth>` (for example `mine 35`) — dispatches a docked worker to bore up to that depth and mine the entire vein.

## Commands

### AMSM (Mother)
- `scan [range]` - LIDAR raycast (default 2000 m); prints surface distance or charge ETA.
- `mine [depth]` - Dispatch stored LIDAR target to ready workers (depth 5-500 m; depth can also be set on the Job menu page). Clears emergency mode.
- `recall` - Recall all active workers back to their original connectors. Clears emergency mode.
- `hover [name]` - Hold workers at their hover spots beside the mother. Clears emergency mode.
- `emergency` - Turn emergency (overflow) docks on and recall all workers. Emergency mode ends on mine, hover, recall, or the Docking menu toggle.
- `stop` - Halt all active workers in place.
- `skip [name]` - Skip the current shaft of mining workers.
- `menu` - Open or close the seat menu. The first open from a seat writes `[AMSM] Menu=-1` on that seat when the key is missing. Navigate with seat keys (W/S row, A/D adjust, Space apply, Q/E page, C back). The Job page has Reload blocks and Reset job/workers.

### AMSW (Worker)
- `status` — Refresh status display.
- `recall` — Back out safely and return to original mothership connector.
- `dock` — Request docking immediately.
- `stop` — Halt movement and turn drills off.
- `reload` — Rescan miner blocks.
- `reset` — Reset state to Docked / Idle.

## Optional Custom Data (`MyIni`)

Both scripts work out of the box with empty Custom Data (and seed defaults automatically). Optional overrides:
- **AMSM** `[AMSM Comms]`: `ChannelTag`, `TxTicks` (default `12`), `BeaconIntervalTicks` (default `75`)
- **AMSM** `[AMSM Scan & Job]`: `ScanRange` (default `2000`), `MaxChargeDist`, `MaxDepth`, `StandoffDist`
- **AMSM** `[AMSM Docking]`: `MotherClearanceMargin` (default `18`)
- **AMSM** `[AMSM Tags]`: `Reference`, `Camera` (default `[AMS]`), `Connector`, `Lcd` (tagged-only, default `[AMS]`), `Sound` (tagged-only, default `[AMS]`), `Quota` (tagged-only, default `[AMS Quota]`)
- **AMSM** `[AMSM Display]`: `Text Panels` (default `false`; false draws sprites, true draws one left-aligned text column)
- **AMSM** `[AMSM Quotas]`: `Stone`, `Iron`, `Nickel`, `Cobalt`, `Magnesium`, `Silicon`, `Silver`, `Gold`, `Platinum`, `Uranium` (ingots, default `0` = no quota)
- **AMSM** `[AMSM Catalog]`: `Catalog` (default `true`; vein GPS marks are stored in the program Storage, not Custom Data)
- **AMSW** `[AMSW]`: `ChannelTag`, `TxTicks`, `CruiseSpeed` (default `20` m/s near asteroid), `OpenSpaceSpeed` (default `80` m/s when `> AsteroidClearDist` from asteroid and outside mothership OBB), `InsideObbMaxSpeed` (default `3.5` m/s inside mothership OBB), `MineSpeed` (default `0.3` m/s, range `0.1`-`4`; single dig speed for boring and mining), `BackoutSpeed`, `HoverClearance` (default `25` m + miner radius outside mothership OBB face; falls back to `HoverDist` = `50` m without OBB), `ShadowMinClearance` (default `40` m), `ShadowMaxClearance` (default `150` m), `AsteroidClearDist` (default `150` m), `HullMargin` (default `5` m), `SensorMargin` (default `4` m), `DepleteDist`, `DrillFullPct`, `LowBattPct`, `LowH2Pct`, `ResumeCargoPct` (default `5` %), `ResumeBattPct` (default `80` %), `ResumeH2Pct` (default `80` %), `ShaftSpacing`, `MaxDockMotherSpeed`, `MaxDockMotherAngSpeed`, `MaxDockMotherAccel`, `DockSettleTicks`
- **AMSW** `[Tags]`: `Reference`, `Sensor`, `DockConnector`, `Ejector`, `Drill`, `Cargo`, `Lcd` (tagged-only, default `[AMS]`), `Ignore` (default `ignore`)

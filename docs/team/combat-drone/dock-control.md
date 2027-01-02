# Grid Systems — Dock Control logic reference

- MDK2 project, branch `refactor/consolidate-system-scripts`. Deploy folder `Dock Control`.
- Mother side of docking. Partner: `dock-pilot.md`. Escorts: Combat Drone.
- Last verified against the phase 02 branch `fix/combat-drone-recall-docking`. Canonical copy also lives in SE-Policies `projects/grid-systems/logic/dock-control.md`.

## Setup
Put it on a PB on the carrier. Every connector on the construct takes ships, except ejectors and names containing `[NoDock]`.

## Arguments
1. `launch` / `launch <name>`
2. `scan`
3. `forget`
4. `call`
5. `recall` / `recall <name>`
6. `patrol` / `patrol <name>`

## Custom Data (`[Dock Control: <PB id> ]`, read on compile)
- **Comms**: `ChannelTag` (DOCK), `TxTicks` (12), `BeaconTicks` (10).
- **Connectors**: `Tag` (empty = all), `ClearanceMargin` (5 m).
- **Traffic**: `HoverClearance` (25 m), `ShipTimeoutSec` (30), `LaunchLockSec` (60), `EntryExpireSec` (120), `ClearanceProgressSec` (60).
- **Sharing**: `Share` (true), `ReadyPct` (95), `FuelPct` (10).

## Behavior
1. **Registry**: one entry per drone grid EntityId. DREQ and DSTA carry the grid id. A new Dock Pilot PB on a known grid updates that entry and records the new PB id. Replies go to the current PB. Storage still saves bound ships; load merges by grid.
2. **Expiry**: unbound offers drop after 10 s. A flying ship silent for ShipTimeoutSec loses its request and clearance. A bound ship that is not docked and is silent for EntryExpireSec is removed. On load, `Seen` is set to the current tick so a restored bound entry keeps the EntryExpireSec window. A docked entry is removed when its grid is no longer connected and it is not launching. `forget` stays.
3. **Display**: when two or more listed ships share a name, each line gets a suffix. Default separator is ` #` plus the last 4 digits of the grid id. If the name already contains `#`, the separator is ` /` instead, so a second `#` is not added. If two current entries share those last digits, the suffix grows by one digit at a time until the suffixes differ. Same for escort `*` lines.
4. **Bookings**: released when the ship is lost, when DREL `B` arrives (gave booking back), or when a cleared ship has not got 5 m closer to its connector for ClearanceProgressSec while still sending status. After a give-back or stuck release, that ship waits one grant cycle (`DeferGrant`). DREL `D` is still docked; `A`/`L` stay Idle.
5. **Sharing**: launches a docked ship only when a waiting uncleared docking ship has escort fuel below FuelPct (same grid). If the escort is not reporting, that waiter is not treated as needing fuel. Sharing calls `LaunchOne` on the chosen connector, never a name match. The `launch` command with a name part still launches every docked match.
6. Grants, waiting spots, beacons, launch corridor: otherwise unchanged.
**Escorts** (`Features/Escorts.cs`): Combat Drones broadcast ESTA; silent escorts drop after ShipTimeoutSec. A new Combat Drone PB on a known escort grid updates that escort in place. Once a second each escort gets an MSTA unicast: her box centre, velocity, box radius, patrol pole, slot, slot count, mode (P/R), then box forward (`_wm.Forward`), box up (`_wm.Up`) and box half-extents (`_boxH`) from `MotherBox()`. `MotherFields` stays 17 so an old Combat Drone still accepts the message; the new fields are appended (`MotherBoxFields` = 26). Protocol version is unchanged. The pole rules are unchanged. MSTA layout is unchanged from phase 01.

## Not built yet
Hangars; escort registry move to the TargetControl hub; drone LCD panel (deferred to that hub, not Dock Control).

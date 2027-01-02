# Grid Systems — Dock Control logic reference

- MDK2 project, branch `refactor/consolidate-system-scripts`. Deploy folder `Dock Control`.
- Mother side of docking. Partner: `dock-pilot.md`. Escorts: Combat Drone.
- Last verified against the phase 01 branch `fix/combat-drone-slot-route`. Canonical copy also lives in SE-Policies `projects/grid-systems/logic/dock-control.md`.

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
- **Traffic**: `HoverClearance` (25 m), `ShipTimeoutSec` (30), `LaunchLockSec` (60).
- **Sharing**: `Share` (true), `ReadyPct` (95).

## Behavior
Docking, grants, waiting spots, beacons, launch, connector sharing: unchanged from the previous Dock Control logic.
**Escorts** (`Features/Escorts.cs`): Combat Drones broadcast ESTA; silent escorts drop after ShipTimeoutSec. Once a second each escort gets an MSTA unicast: her box centre, velocity, box radius, patrol pole, slot, slot count, mode (P/R), then box forward (`_wm.Forward`), box up (`_wm.Up`) and box half-extents (`_boxH`) from `MotherBox()`. `MotherFields` stays 17 so an old Combat Drone still accepts the message; the new fields are appended (`MotherBoxFields` = 26). Protocol version is unchanged. The pole rules are unchanged.

## Not built yet
Hangars; escort registry move to the TargetControl hub; drone LCD panel (deferred to that hub, not Dock Control).

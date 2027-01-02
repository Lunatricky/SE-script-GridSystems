# Grid Systems — Combat Drone logic reference

- MDK2 project, branch `refactor/consolidate-system-scripts`. Deploy folder `Combat Drone`, full minify. Escort role v1.
- Partners: `dock-pilot.md` (docking and launch on this ship), `dock-control.md` (carrier: docking, escort registry, commands).
- Shared: `Common`, `Mini`, `ScriptIni`, `RepeatIgcSender`, `CopyStamp`, `FleetMsg`, `GridGeom`, `CappedLidar`, `DockProtocol`, `EscortProtocol`, `FlightMath`, `RunStats`.
- Layout: `Program.cs` wires; `Domain/` Settings, Blocks, State; `Features/` Comms, MotherRead, Targets, Supply, Flight, SlotRoute, LookAhead, DockHandoff, StatusEcho; `UseCases/EscortMission.cs`.
- Last verified against the phase 02 branch `fix/combat-drone-recall-docking`. Canonical copy also lives in SE-Policies `projects/grid-systems/logic/combat-drone.md`.

## Setup
One PB on the drone with this script, one PB with Dock Pilot, a connector, thrusters on all six sides, gyros, a remote control (else any controller), power. Optional: Offensive AI + Flight AI blocks, turrets / custom turret controllers, forward cameras (look-ahead). Routing and the near-mother speed cap use only the carrier box from MSTA. No sensor or camera is required.

## Arguments (plain)
1. `dock` / `recall` — go dock now (Dock Pilot flies).
2. `patrol` — clear a local recall and return to the slot.
3. `forget` — unbind from the carrier. `scan` — rescan blocks and the hull.
4. `launched [carrier PB id]` / `dockfail` — sent by Dock Pilot when it hands the ship back.

## Custom Data (`[Combat Drone: <PB id> ]`, read on compile)
- **Comms**: `ChannelTag` (DOCK), `TxTicks` (12), `StatusSec` (2).
- **Escort**: `PatrolDist` (1000 m), `Leash` (3000 m), `PatrolSpeed` (40 m/s), `DeadBand` (40 m), `LostSec` (10), `HullMargin` (5 m), `MotherSafeMargin` (20 m), `MotherSafeSpeed` (10 m/s).
- **Supply**: `FuelPct` (10), `AmmoPct` (10; 0 = never).
- **Targets**: `TargetTag` (MSL; empty = off).
- **LookAhead**: `Camera` (name part; empty = every forward camera), `ScanRange` (3000 m), `SpeedLimit` (100 m/s).

## States (Echo)
Unbound → Patrol (on station, coasting) / Intercept / Engage / To last known / Docking; No controller.

## Behavior
1. **Clock and rates**: ticks follow game time. Update1 while our own flight is active or a message repeats; Update10 otherwise.
2. **Binding**: `launched <Dock Control PB id>` from Dock Pilot, or the first carrier call (ECAL) heard while unbound. Bound: only that Dock Control's MSTA unicasts are read. Storage: `I|` copy stamp + `B|carrier PB|carrier grid|last known position`, plus `H|1` while Dock Pilot flies.
3. **Fleet status**: ESTA broadcast every StatusSec.
4. **Targets**: own locks, other escorts' EENY, the carrier's target broadcasts. Never this ship or the carrier.
5. **Patrol**: slot = carrier position (extrapolated) + Fibonacci sphere direction × PatrolDist. Fly to the slot at up to PatrolSpeed relative to her, around the padded carrier box when MSTA carried the box. Coast inside DeadBand.
6. **Engage / Intercept / Leash / Supply / recall**: unchanged from escort v1. Intercept still flies toward the target; look-ahead treats a mother hit as blocked unless a planned slot-route detour is active.
7. **Carrier lost / To last known**: no MSTA for LostSec (or none since a reload) → fly to last known position + own slot offset, with the same mother route and speed cap when a box is known. The cap uses the last known mother velocity (`_mVel`); if that velocity is unknown (Zero after a reload), the cap is world speed.
8. **Mother box route** (`SlotRoute`, `FlyTo`): padded half-extents = mother half-extents + drone bounding radius (`_bh.Length()`, half diagonal of the hull box) + HullMargin. If the straight segment to the slot misses the padded box, fly straight. Otherwise take a face waypoint 3 m outside the padded box (`SlotRoute.NextWaypoint`, same face-hop idea as `ComputeBoxAvoidWaypoint`) and keep that side until the straight leg is clear. Rock detours run after the mother waypoint. Every planned leg stays outside the padded box once the drone is outside it. A start inside the padded box first exits to a face point.
9. **Speed cap**: inside the padded box expanded by MotherSafeMargin, or while the straight leg to the slot still hits the padded box, cap relative speed at MotherSafeSpeed. Applies to Patrol and To last known.
10. **No box known**: if MSTA has no box fields (or none has arrived) and the drone is within mother radius + drone radius + MotherSafeMargin of the carrier (`_mRad` if known, else 250 m after a reload, centre = MSTA position or last known), brake and Echo `Waiting for carrier box`. The 250 m unknown-radius default is accepted. Far from the mother, fly as before.
11. **Look-ahead**: forward cameras, one raycast per tick. Empty hits and hits on this grid stay clear. A hit on the mother is clear only while `_slotDetour` is set (planned route around the padded box). On a straight leg a mother hit shortens the clear distance (blocked) and can brake via LookCap. Other grid hits still only shorten the clear distance. Voxel hits stay rocks.
12. **Echo**: `No forward camera: look-ahead off` when there is no camera; always `Mother routing uses the carrier box`; `Waiting for carrier box` while holding.
13. **Hull**: construct bounding box per axis. Echo `Hull box W x H x L m`.
14. **Dock hand-off**: `GoDock` / `dock` turns Dock Pilot on, clears every thruster and gyro override on the ship (not only when `_ovr` is set), and Combat Drone does not fly. Storage keeps `H|1` while handed, so a restart or recompile stays yielded. If Dock Pilot is enabled and a heartbeat reports a docking state (Request through Final), Combat Drone yields even without the saved flag. Echo: `Dock Pilot flies` or `Combat Drone flies`.

## Not built yet
Rock list from TargetControl; avoiding AMSM's job volume; better target choice than nearest; offensive and S&D roles; planets/gravity; hangars; drone LCD panel (TargetControl hub, not this script).

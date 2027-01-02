# Grid Systems — Dock Pilot logic reference

- MDK2 project, branch `fix/combat-drone-recall-docking`. Deploy folder `Dock Pilot`.
- Drone side of docking and launch. Partner: `dock-control.md`. Drone script hand-off: `combat-drone.md`.
- Last verified against the phase 02 branch. Canonical copy also lives in SE-Policies `projects/grid-systems/logic/dock-pilot.md`.

## Setup
Put it on a PB on the drone. Blocks come from the drone's own construct. Sensor optional.

## Arguments
1. `dock` — ask for a connector and dock.
2. `launch` — undock and back out.
3. `stop` — abort and hand the ship back.

## Custom Data (`[Dock Pilot: <PB id> ]`)
- **Docking**: `NoProgressSec` (20). Other keys unchanged from the previous Dock Pilot logic.

## Behavior
Waiting, transit, approach, final descent, launch and hand-back: as before, with these additions.

1. **Progress**: Dock Pilot watches distance to the current goal (waiting spot, high approach point in transit, hover point). Progress means the distance drops by at least 5 m, or the goal is reached (within 6 m). Geometry only; no sensor.
2. **No progress for `NoProgressSec`**: first time, clear the kept detour waypoint and tier, recompute the route, Echo `No progress: re-planning`. After another `NoProgressSec` without progress: a cleared ship stops, sends DREL `B` (gave booking back, not docked), Echo `No progress: booking released`, and asks again. A waiting ship Echoes `No progress to spot`, asks Dock Control again, and holds.
3. **Detour side**: a kept waypoint is held while the leg to it is clear, even if the outbound leg is still blocked, so the side is not re-picked until that leg fails.
4. DREL `B` is a new reason on the existing release field. Old Dock Control treats any non-`D` release as Idle and drops clearance.

## Not built yet
Hangars; LCD.

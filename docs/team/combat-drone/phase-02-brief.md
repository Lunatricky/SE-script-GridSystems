# Phase brief

Draft by the analyst, 2027-01-02. Dev works only from this file once it is agreed. Not committed.

## Phase

- Number: 02
- Name: Recall docking stalls (Dock Control registry, bookings, sharing; Dock Pilot approach progress; Combat Drone yield)

## Goal

On recall, every free connector is filled, extra drones hold at their waiting spots, and no drone circles the carrier without making progress. Today, with 5 fighters all named "Assault Craft Fighter" and 3 tagged connectors, only 2 docked. The 3rd connector stayed booked by a cleared drone that orbited the stationary carrier for at least 7 minutes ("To high approach 648 m", then "649 m"). Dock Control listed 18 drone entries for 5 drones, and sharing queued both docked drones for launch while the waiting drones were at 100% fuel.

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. Branch from `fix/combat-drone-slot-route` (phase 01), or from `refactor/consolidate-system-scripts` after phase 01 merges. Suggested name `fix/recall-docking-stalls`.
- Plan: draft `/workspace/sso57/plan.md`, section "Phase 02".
- Code (at `0fc8840`; line numbers may move after phase 01):
  - Registry: `Dock Control/Domain/Ships.cs:9`, `:38-49`, `:51-66`, `:68-89`. `Dock Control/Features/Comms.cs:43-55` DREQ, `:57-71` DSTA (grid id at `:66`), `:72-82` DREL.
  - Expiry: `Dock Control/UseCases/DockTraffic.cs:61-75`. Grants and clearance: `:80-119`, clearance kept unless connector stolen or corridor blocked `:86-90`.
  - Bookings: `Dock Control/Features/Connectors.cs:51-57`, `:117-121`.
  - Echo: `Dock Control/Features/Status.cs:17-28`; `forget` `:43`.
  - Escorts: `Dock Control/Features/Escorts.cs:33-37`, `:55-62`, `:72`. Escort fuel and ammo `:42-43`.
  - Sharing and launch: `Dock Control/Features/Launch.cs:23-47`, name match `:33`; `TickShare` `:88-107`; `Fill` `:110-124`. `Shared/Mini.cs:16` substring match.
  - Dock Pilot transit: `Dock Pilot/Features/Approach.cs:232-258`; distance shown `:245`, `:256`; transit ends `:258`. Waiting detour `:15-40`, note `:39`. Route `:403-468`.
  - Hover point: `Dock Pilot/Features/Beacon.cs:112-121`.
  - Dock Pilot timeout and reload: `Dock Pilot/UseCases/DockRun.cs:21`, `:59-63`; `Dock Pilot/Domain/State.cs:69-71`. Hand-back `Dock Pilot/Features/Handoff.cs:9-37`.
  - Combat Drone: `Combat Drone/Features/DockHandoff.cs:19`, `:35-56`, `:61-73`; `Combat Drone/Domain/State.cs:25-28`, `:61-69`; `Combat Drone/Features/Flight.cs:13-19`; `Combat Drone/UseCases/EscortMission.cs:25`, `:39`; `Combat Drone/Features/Comms.cs:96`.
- Tests: `tests/`, `tests/run-size-report.ps1`, `tests/size-baseline.txt`.

## Required behaviour

1. **One entry per drone.** Dock Control keys a drone by its grid EntityId (already sent in DREQ and DSTA, `Comms.cs:46`, `:66`). A message from a new Dock Pilot PB on a grid that already has an entry updates that entry in place and records the new PB id, so replies still go to the current PB. Two entries are never kept for the same grid.
2. **Lost entries are removed.** A bound entry that is not docked and has been silent for `EntryExpireSec` (new Custom Data key, default 120 s, longer than `ShipTimeoutSec` 30) is removed, and any booking it holds is released. A docked entry is removed when its grid is no longer connected to any of our connectors. Saved Storage keeps only entries that still exist. `forget` stays.
3. **Display suffix.** When two or more listed drones share a name, each gets a short id suffix (last 4 digits of the grid id), for example `Assault Craft Fighter #4821`. Same for the "*" escort lines if names repeat there.
4. **Bookings are not held by a stuck or lost drone.** A booking is released when its drone is lost (item 2), when the drone reports it gave the booking back (item 6), or when the cleared drone has not got closer to its connector for `ClearanceProgressSec` (new key, default 60 s) while still sending status. After release, the connector goes to the next waiting drone. A drone that gave a booking back is not cleared again straight away; it waits one grant cycle behind the others, so two drones do not swap forever.
5. **Sharing only when a waiting drone needs fuel.** Sharing may launch a docked drone only if at least one waiting (uncleared, docking) drone needs fuel: its battery or hydrogen is below the escort `FuelPct` threshold, read from the escort status of the same grid (`Escorts.cs:42`), or from a fuel field if the escort is not reporting. If no waiting drone needs fuel, no docked drone is launched; extras stay at their waiting spots. Ammo is not part of today's sharing check (`Launch.cs:110-124` uses battery and hydrogen); do not add ammo unless the owner asks. Launch one docked drone at a time, chosen by its own entry, never by a name match that hits every drone with the same name (`Launch.cs:33`). The `launch` command with a name part may still launch all matches if that is the documented command behaviour; report which you kept.
6. **The approach must converge.** Dock Pilot watches progress toward its current goal (high approach point in transit, hover point, waiting spot). Progress means the distance to the goal drops by at least 5 m, or the goal is reached. If there is no progress for `NoProgressSec` (new Custom Data key, default 20 s):
   - First time: re-plan. Clear the kept detour waypoint and tier, recompute the route around the mother, and show `No progress: re-planning` in Echo.
   - If there is still no progress for another `NoProgressSec`: stop, release the booking back to Dock Control (a release that Dock Control treats as "gave booking back", not as docked), and show `No progress: booking released` in Echo. A waiting drone that cannot reach its spot shows `No progress to spot` and asks Dock Control for a new spot or holds where it is, clear of the hull.
   - Never circle or hold indefinitely while cleared.
   - This uses geometry only. No sensor is required.
7. **Combat Drone yields fully while Dock Pilot docks.** While Dock Pilot is enabled and active on the ship, Combat Drone does not write thruster or gyro overrides and does not turn the AI flight block on, including after a Combat Drone restart or recompile. Persist the handed state, or detect that Dock Pilot is enabled and running a docking state from its heartbeat. When handing over, clear all thruster and gyro overrides on the ship, not only when Combat Drone's own `_ovr` is set (`Combat Drone/Features/Flight.cs:13-19`). Combat Drone Echo says who flies.
8. **Waiting detour.** A waiting drone must not stay on "Clearing mother hull" indefinitely. The progress rule in item 6 covers it. If the detour keeps re-picking waypoints (`Approach.cs:451-457`), keep one side until the leg is clear.

## Carry-over from the phase 01 test report (Low items, do in this phase)

- T1: `tests/GridSystems.GameTests/SlotRouteTests.cs:51-66`. Make the `Old_straight_line_*` facts exercise route behaviour (call `NextWaypoint` and assert it is not the slot), so reverting `NextWaypoint` to return the slot directly makes them fail.
- T2: `SlotRouteTests.cs:129-134`. Make the sticky-side test assert unconditionally, and cover a case where a fresh choice would pick the other side but the kept side is held.
- T3: add a test that feeds 17-field and 26-field MSTA lines through the Combat Drone receiver (`Comms.cs:86-112`) and checks `_hasBox` and the box values.
- B4: `Combat Drone/UseCases/EscortMission.cs:57`. In "To last known" the cap must limit speed relative to the mother (use the last known mother velocity) rather than world speed with goal velocity Zero. Keep behaviour when the mother velocity is unknown (cap world speed).
- B5: the unknown-radius 250 m default for the no-box hold is accepted. Document it in the logic doc.

## Constraints

- Touch only `Dock Control/`, `Dock Pilot/`, `Combat Drone/`, `tests/`, and the logic docs. Do not edit `Shared/FlightMath.cs`, `Shared/GridGeom.cs`, `Shared/AmsProtocol.cs`, `Shared/RepeatIgcSender.cs`, `Shared/SeatHold.cs` or any file compiled into AMSW, AMSM or Flight Systems. Their deployed output must stay byte-identical (D-13).
- Phase 01 overlap: phase 01 edits `Dock Control/Features/Escorts.cs`, `Shared/EscortProtocol.cs` and Combat Drone flight and look-ahead. Keep changes in `Escorts.cs` minimal. Do not change the MSTA layout from phase 01. If a new message field is needed between Dock Pilot and Dock Control, append it and keep old readers working. No protocol version bump.
- Each deployed script under 100,000 characters. Report sizes before and after.
- C# 6. No `System.Globalization`. No per-tick allocations beyond what exists. Small diffs, no style reformatting. Delete replaced code in the same change.
- LCD/menu consistency (owner standing rule, SE-Policies scripts/lcd.md and menu.md): this phase adds no LCD or menu. If any new or changed LCD output or menu becomes necessary, reuse the AMSM sprite layout and the existing menu style and page organization, or ask the analyst first. Echo text changes are fine.
- New git branch. Grok Build cloud agents do the coding. Do not commit, push or open a PR unless asked.
- No personal names or usernames in repo files; use `C:\Users\[UserName]`.

## Acceptance criteria

- [ ] Rebuilding or replacing a Dock Pilot PB on the same grid does not add a second entry.
- [ ] A bound entry that is not docked and is silent for `EntryExpireSec` is removed, and its booking is released. Docked entries disappear when the grid undocks and is gone.
- [ ] After repeated recall/relaunch cycles and PB recompiles, Dock Control lists one entry per live drone.
- [ ] Repeated names show a short id suffix.
- [ ] A cleared drone that makes no progress toward its connector for `ClearanceProgressSec` loses its booking, and the connector goes to a waiting drone.
- [ ] Sharing launches a docked drone only when a waiting drone needs fuel, and launches only one docked drone even when all names are identical.
- [ ] With all waiting drones fuelled, recall fills every free connector and extras hold at waiting spots; no docked drone is queued for launch.
- [ ] Dock Pilot re-plans after `NoProgressSec` without progress, and after a second `NoProgressSec` releases the booking and says so in Echo. `NoProgressSec` is configurable, default 20 s.
- [ ] No waiting drone stays on "Clearing mother hull" indefinitely.
- [ ] After a Combat Drone restart while Dock Pilot is docking, Combat Drone does not fly and leftover overrides are cleared at hand-over.
- [ ] Offline tests cover registry merge by grid, expiry, stuck-booking release, sharing only when fuel is low, and the progress rule.
- [ ] CI `logic-tests` green.
- [ ] Sizes reported for Dock Control, Dock Pilot, Combat Drone; all under 100,000.
- [ ] D-13: AMSW, AMSM, Flight Systems hashes unchanged.
- [ ] Logic docs updated: `dock-control.md`, `dock-pilot.md`, `combat-drone.md`.

## In-game checklist (tester)

One setup: carrier with 3 tagged connectors, 5 fighters, all named "Assault Craft Fighter", no sensors required.

1. Launch all 5, then recall. Pass: 3 dock, 2 hold at waiting spots. Dock Control lists 5 drone entries with id suffixes. No "launch queued" on docked drones while the waiting ones are fuelled.
2. Repeat launch and recall 3 times, recompiling the drone PBs between cycles. Pass: the entry count stays equal to the live drones.
3. Destroy a waiting or approaching drone, or fly it out of range. Pass: its entry is removed after the timeout and any booking it held is released.
4. Drain one waiting drone below the fuel threshold. Pass: sharing launches one charged docked drone, only one.
5. Watch any approach that does not close in. Pass: after about 20 s Dock Pilot shows `No progress: re-planning`; if still stuck, `No progress: booking released`, and another waiting drone gets the connector. No endless orbit.
6. Recompile Combat Drone while a drone is approaching. Pass: Combat Drone Echo says Dock Pilot flies, and the drone keeps closing in.
7. Watch waiting drones. Pass: none stays on "Clearing mother hull" for more than about 40 s.

## Rules to follow

- SE-Policies `universal/` (safety-and-privacy, communication, work-style), `roles/dev.md`, `teams.md`.
- `categories/coding/`: workflow, git, testing, definition-of-done, logic-docs.
- `categories/coding/domains/space-engineers/`: common-rules, testing, and `scripts/` (language, layout, performance, workflow, settled).

## Report back

- Dev writes `docs/team/combat-drone/phase-02-dev-report.md` on the branch: what changed, with file:line; registry key and expiry; booking release rules; sharing rule; progress rule and defaults; hand-over override clearing; test names and results; sizes before and after; D-13 proof; anything unclear.
- The tester writes `docs/team/combat-drone/phase-02-test-report.md` from `templates/test-report.md`: offline checks first, then the in-game checklist above.

# Phase 02 fix round 2 (addendum)

Draft by the analyst, 2027-01-02. Analysis only. Not committed. Dev works from this only once it is agreed.

## Why

Owner data from the original test, which ran code before PR #15 (refactor at `0fc8840`):
- Fighter (c), orbiting: Combat Drone Echo "State: Docking / Carrier: <id>, 591 m, slot 1/2 / Docking: Dock Pilot flies". Fuel 100%, ammo 0%.
- Terminal: the LEFT, DOWN and FORWARD thrusters have overrides ON.
- Dock Pilot Echo: "Approaching / To high approach 648-649 m / bound, cleared".

## Findings

### 1. Who set the overrides at `0fc8840`

- Both scripts drive every thruster and gyro on the construct (`Combat Drone/Domain/Blocks.cs:44-45`, `Dock Pilot/Domain/Blocks.cs:53-54`). Neither uses direction groups.
- `ApplyVelocityControl` writes every functional thruster in the list each tick. Thrusters that should not push get 0.00001, not 0, "so dampeners don't fight override" (`Shared/FlightMath.cs:125-146`, floor at `:142-143`). So while either script flies, every working thruster has a non-zero override. A terminal that lists only LEFT, DOWN and FORWARD as ON is then showing the thrusters with a real override value, and the others are at the tiny floor. This reading should be confirmed: were the other thrusters at 0, or at a tiny value?
- Dock Pilot, on a fresh "dock" command, clears every thruster and gyro override on the construct (`Dock Pilot/UseCases/DockRun.cs:26`, `Dock Pilot/Features/Flight.cs:96-99`, `Shared/FlightMath.cs:149-157`). It skips that only if it is already active (`DockRun.cs:21`).
- While Dock Pilot is in transit it calls `FlyPointTo` every tick (`Dock Pilot/Features/Approach.cs:257`), which rewrites every functional thruster (`Dock Pilot/Features/Flight.cs:68`). A leftover override on a working thruster cannot survive that.
- Combat Drone had handed over ("Dock Pilot flies"), so it was not writing. Its conditional clear (`Combat Drone/Features/Flight.cs:13-19`) matters only before Dock Pilot starts.

Conclusion: the overrides seen while (c) was "To high approach" are most plausibly Dock Pilot's own current thrust, not stale Combat Drone overrides. LEFT, DOWN and FORWARD are the directions Dock Pilot was pushing at that moment. A steady radius then means Dock Pilot's commanded motion was not closing the distance, for example because the hover point it computed was moving around the carrier, or the thrust directions do not match the controller axes. That is not settled by this data.

Most likely sequence at `0fc8840`:
1. Combat Drone patrols and writes overrides on all thrusters (`Combat Drone/Features/Flight.cs:45`, `:53`).
2. Recall: `GoDock` releases its overrides if `_ovr` is set (`Combat Drone/Domain/State.cs:63-64`) and hands to Dock Pilot.
3. Dock Pilot "dock" clears all overrides (`DockRun.cs:26`) and later flies transit, writing all thrusters.
4. The overrides seen are from step 3.

A leftover path exists only if Dock Pilot never flew after taking over, or skipped the clear because it was already active, and then did not fly. The Echo shows it was in transit, so that path does not fit this reading.

### 2. PR #15 head (`a71ba1e`)

Covered:
- Combat Drone clears every thruster and gyro on hand-over, even when `_ovr` is false: `ClearAllOverrides` (`Combat Drone/Features/Flight.cs:21-29`), called from `GoDock` (`Combat Drone/Domain/State.cs:66`) and from the "dock" hand-off (`Combat Drone/Features/DockHandoff.cs:44`).
- After a Combat Drone restart, the handed state is saved (`Combat Drone/Domain/State.cs:28`, `:42`). If Dock Pilot reports a docking state, Combat Drone yields (`DockHandoff.cs:54-64`) and clears all overrides once (`:67`).
- Combat Drone take-back when Dock Pilot goes quiet clears all overrides (`DockHandoff.cs:83-86`).
- Dock Pilot clears all overrides on a fresh "dock" (`Dock Pilot/UseCases/DockRun.cs:26`), on launch (`Dock Pilot/Features/Launch.cs:38`, `Flight.cs:82-93`), on hand-back (`Dock Pilot/Features/Handoff.cs:11`), when docked (`Dock Pilot/Features/Approach.cs:167`), and when it gives up a stuck approach (`Approach.cs:501`).

Gaps against the vision (handover clears all thruster and gyro overrides unconditionally in both directions in both scripts; Dock Pilot owns and zeroes overrides it did not set when it takes control):
- G1. Dock Pilot reload mid-dock restores the state as Request (`Dock Pilot/Domain/State.cs:74`). Request is active (`State.cs:38`), so the next "dock" from Combat Drone returns early (`DockRun.cs:21`) and does not clear. The reload itself clears nothing. Overrides stay until Dock Pilot flies again.
- G2. Dock Pilot "dock" while already active does not clear (`DockRun.cs:21`). Usually harmless, but it is not unconditional.
- G3. Combat Drone does not clear overrides when it gets "launched" or "dockfail" (`DockHandoff.cs:48-49`). Dock Pilot clears before it sends those (`Handoff.cs:11`), so this is covered only by the other script. The vision asks both scripts to clear in both directions.
- G4. Combat Drone `ReleaseFlight` is still conditional (`Flight.cs:13-19`) for coast and brake. That is fine for its own flight, as long as hand-over uses `ClearAllOverrides`.

### 3. Stale registry entries

At `0fc8840`:
- The key is the IGC source address of the message, which is the sending Dock Pilot PB's EntityId (`Dock Control/Features/Comms.cs:45`, `:59`; `Dock Control/Domain/Ships.cs:9`, `:44-49`). DREQ carries the grid id as data (`Dock Pilot/Features/Comms.cs:65`, `:73`), not as the key. There is no random or per-run id.
- Recompiling, re-running, or loading the script from the in-game list keeps the PB EntityId, so it updates the same entry. A Dock Pilot re-bind to a carrier also keeps its PB id.
- New entries come from a new PB EntityId: a pasted, projected or blueprinted fighter, a re-spawned fighter, or a replaced PB block. Bound entries were saved (`Ships.cs:51-66`) and never removed (`DockTraffic.cs:61-75`), so entries from earlier spawns stayed as Idle.
- The "*" lines are the escort list, keyed by Combat Drone PB id, and expire (`Escorts.cs:72`). They are not part of the 18.
- Docked Dock Pilots turn off, so they do not keep sending. A docked ship is tracked by its connector.
- 13 stale entries for 5 drones fits repeated spawns or copies of the fighters across earlier tests, not recompiles.

PR #15:
- Keyed by grid id, and a new PB on a known grid updates that entry (`Dock Control/Domain/Ships.cs:58-74`, `Dock Control/Domain/Registry.cs:33-37`). DREQ and DSTA use it (`Comms.cs:45`, `:59`), and launch uses the docked connector's grid (`Launch.cs:34`).
- Recompile or re-run: same entry, as before.
- Replaced PB on the same grid: merged. Handled.
- Pasted or re-spawned fighter: new grid id, so a new entry. The old one is removed after EntryExpireSec if not docked (`DockTraffic.cs:71-75`), or when a docked entry's grid is no longer connected (`DockTraffic.cs:58`). Handled, with a delay.
- Loaded entries start with Seen = now (`Registry.cs:28-31`, `Ships.cs:123`), so old entries expire EntryExpireSec after the reload if silent. Handled.
- Gap R1: Dock Pilot's grid id is its dock connector's grid, or its own grid if it has no connector (`Dock Pilot/Features/Comms.cs:65`). If the dock connector is on a subgrid, the id is the subgrid. Launch uses the grid of the connector on the docked side (`Launch.cs:34`), which matches. If the connector is missing for a while, the id falls back to the PB grid and can create a second entry for the same fighter. Low risk; worth a test.
- Gap R2: release messages are found by PB id (`Comms.cs:74`). If the PB was replaced after the entry was merged, a release from the old PB id is ignored. Low risk.

## Required changes

1. Dock Pilot, whenever it takes control, zeroes every thruster and gyro override on its construct, including ones it did not set:
   - fresh "dock" (already done);
   - "dock" while already active (`DockRun.cs:21`), before returning;
   - reload into Request (`State.cs:74`), on the first run after load;
   - launch start (already done).
   Clear by scanning the construct, not only the cached list, so a stale list cannot skip a thruster.
2. Dock Pilot hand-back and docked completion keep clearing all overrides (already done). Add a test that fails if the clear is removed.
3. Combat Drone clears all overrides on "launched" and "dockfail" as well (`DockHandoff.cs:48-49`), so both directions are cleared by both scripts.
4. Registry: if Dock Pilot has no dock connector, keep the last grid id it reported instead of falling back to the PB grid, or have Dock Control match a fallback id to an existing entry by PB. Optional if tests show R1 cannot happen on the fighters.
5. Do not change sharing. Fuel-only stays.

## Constraints

- Branch `fix/combat-drone-recall-docking`. Do not commit, push or open a PR unless asked.
- Do not edit files compiled into AMSW, AMSM or Flight Systems. Their deployed output stays byte-identical (D-13). `Shared/FlightMath.cs` is read only.
- Each deployed script under 100,000 characters. Report sizes before and after.
- C# 6. Small diffs. No personal names or usernames in repo files.
- LCD/menu consistency: this round adds no LCD or menu. Echo text changes are fine.

## Tests

- Offline: a helper or rule that decides "clear all on takeover" is tested for fresh dock, dock while active, and reload into Request. The test fails if the clear is skipped.
- Offline: Combat Drone hand-back clear on "launched" and "dockfail" is covered, and fails if removed.
- Offline: registry merge when the grid id falls back to the PB grid, if item 4 is done.
- In game: recall 5 fighters. While one approaches, recompile Dock Pilot. Pass: no thruster keeps an override Dock Pilot is not commanding, and the approach closes in.
- In game: after launch hand-back, check that no thruster or gyro override is left on before Combat Drone flies.

## Report back

- Dev adds the changes and results to `docs/team/combat-drone/phase-02-dev-report.md`, with file:line.
- Tester checks the tests fail when the clears are removed, then runs the in-game checks.

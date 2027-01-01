# Status: Flight Systems

## Current state

Parked

Flight Systems was copied into `Flight Systems/` in this repo from the FlightSystems repo (branch `size-cleanup-dock-gps`, f146108), with behavior unchanged. It was about 99.3k chars on 2026-12-29. Roadmap: SE-Policies `projects/flight-systems/roadmap.md` (A to do, B waiting on an in-game test, C to decide, E parked ideas). Test plan: `projects/flight-systems/tests/dock-gps.md`.

Considered and set aside: moving the config INI to Storage with menu-only edits. It would save about 5–6k chars, which is not worth losing Custom Data editing for now. It is recorded in `ideas/space-engineers.md`.

Branches in the original FlightSystems repo (none deleted; none merged to `master`; the local clone is on `size-cleanup-dock-gps` with a clean working copy):
- `size-cleanup-dock-gps` (f146108, 2026-12-27): copied into this repo.
- `Menus` (d205d56, 2026-09-24).
- `UseCases` (cb8ecac, 2026-06-15).
- `multiSpritesWideLcd` (33cb08a, 2026-11-12).

## Next step

When it is resumed, the user tests the oldest item in roadmap section B in game. One item per session, about 20 minutes.

## Open decisions

- Whether `Menus`, `UseCases` and `multiSpritesWideLcd` hold anything the copy lacks. This is a technical check for Dev before anyone deletes them.

## Waiting on

Nothing.

## How to resume

Read roadmap sections A and B, rebuild Flight Systems from this repo, and test the oldest item in B in game.

## Last updated

2027-01-01

# Status: Combat Drone

## Current state

Active

Dock Control, Dock Pilot and Combat Drone (Escort role v1) are built in this repo. Plan build steps 1–4 are done (last commit 1a88cc2, 2026-12-31, per-axis hull box). Nothing has been tested in game yet. Plan, decisions and test guide: SE-Policies `projects/combat-drone/` (`plan.md`, `test-guide.md`). Logic docs: SE-Policies `projects/grid-systems/logic/` (combat-drone, dock-control, dock-pilot, raycast-test).

Branches (none deleted):
- `refactor/consolidate-system-scripts` (this repo, pushed, 93 commits ahead of `main`, no PR to `main` yet). Shared with the Grid Systems consolidation project.
- SE-Policies `refactor/consolidate-system-scripts` (0dfb7cc, 2026-12-31, 8 commits ahead of `main`). The Combat Drone docs were moved to `main` in the new layout (073cc72). Check that it is fully superseded before anyone deletes it.

Later plan steps: 5 TargetControl hub (full minify, drone registry, rock list), 6 designators, 7 AMS v2 on the dock scripts, 8 hangars and the offensive and search-and-destroy roles.

## Next step

The user runs test guide sections 3.1 (Raycast Test, single player), 3.3 (basic dock) and 3.4 (launch) with one carrier and one drone, and captures failures as described in section 2.4. This takes about 20 minutes, in game.

## Open decisions

- Where the shared rock list lives: Dock Control or the TargetControl hub. The plan leans toward the hub (step 5). This is a technical call for the analyst when step 5 starts.
- When to merge `refactor/consolidate-system-scripts` into `main`: before or after the first in-game pass. Technical call for the analyst.

## Waiting on

The user's first in-game test pass (test guide section 3).

## How to resume

Not parked. Read `plan.md` section E and `test-guide.md` section 1.5, then continue from the first failing test.

## Last updated

2027-01-01

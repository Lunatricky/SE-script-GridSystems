# Status: AMS (Automated Mining Systems: AMSM + AMSW)

## Current state

Parked

AMSM and AMSW live in this repo on `refactor/consolidate-system-scripts`. The current AMS stays as is and is maintained. A later AMS v2 is to be built on Dock Pilot and Dock Control (Combat Drone plan, step 7).

Size: after the 2026-12-29 cleanup, AMSW was 97,570 chars and AMSM 94,930. Later commits may have changed that. Going over 100k was allowed only temporarily during testing, on worlds with the character-limit plugin. Any overage still needs a cleanup.

Branches (none deleted; all fully merged into `refactor/consolidate-system-scripts` here and into `main` in SE-Policies, so they are safe to delete once the user agrees):
- `feature/ams-feature-creep` (e83e8ac, 2026-12-24); SE-Policies f6aec23.
- `experiment/ams-minimal-row-offset` (90cc15f, 2026-12-27); SE-Policies 72994db.
- `refactor/ams-simplify-states-args` (976bfae, 2026-12-27); SE-Policies 4b0f82b.

The working copy has uncommitted AMSM and AMSW files; see the Grid Systems status.

## Next step

When it is resumed, rebuild AMSM and AMSW and record their minified sizes. If either is over 100,000 chars, the first phase is a size cleanup. This needs no time from the user.

## Open decisions

- None open. AMS v2 timing follows the Combat Drone plan.

## Waiting on

Nothing.

## How to resume

Rebuild both scripts and check their sizes, then read section B (Open) of SE-Policies `projects/grid-systems/roadmaps/amsm.md` and `amsw.md` and pick the next slice.

## Last updated

2027-01-01

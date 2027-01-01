# Status: AMS (Automated Mining Systems: AMSM + AMSW)

## Current state

Parked

AMSM and AMSW live in this repo on `refactor/consolidate-system-scripts`. The current AMS stays as is and is maintained. A later AMS v2 is to be built on Dock Pilot and Dock Control (Combat Drone plan, step 7).

Size: the logic-tests size report (phase 09, MDK2 Release pack on CI) counts AMSW 97,998 chars (2,002 spare) and AMSM 95,570 (4,430 spare). A Windows checkout adds 3 (AMSW) and 26 (AMSM) characters from CRLF in `Instructions.readme`; the LF counts are 97,995 and 95,544. After the 2026-12-29 cleanup they were 97,570 and 94,930. Going over 100k was allowed only temporarily during testing, on worlds with the character-limit plugin. Any overage still needs a cleanup.

Branches (none deleted; all fully merged into `refactor/consolidate-system-scripts` here and into `main` in SE-Policies, so they are safe to delete once the user agrees):
- `feature/ams-feature-creep` (e83e8ac, 2026-12-24); SE-Policies f6aec23.
- `experiment/ams-minimal-row-offset` (90cc15f, 2026-12-27); SE-Policies 72994db.
- `refactor/ams-simplify-states-args` (976bfae, 2026-12-27); SE-Policies 4b0f82b.

The working copy has uncommitted AMSM and AMSW files; see the Grid Systems status.

## Next step

When it is resumed, rebuild AMSM and AMSW and record their minified sizes. If either is over 100,000 chars, the first phase is a size cleanup. This needs no time from the user.

## Open decisions

- AMS v2 timing follows the Combat Drone plan.
- **Dead fields (size cleanup candidate, user decides):** four fields are written but never read:
  1. JOB index 50 `slow` (`Shared/AmsProtocol.cs` line 443, always 0 from AMSM `Features/MiningCoord.cs` line 692). Its reader was removed in `4f96685`.
  2. SHF index 10 `slow` (`AmsProtocol.cs` line 449). Its reader was removed in `4f96685`.
  3. AMSW `VeinPlanner.HexPacking` (Storage `S|` index 9).
  4. AMSM `ShaftPlan` `P|` index 11 `hex` (written as `0`, parsed, never used).
  - Caveat for 3 and 4: a non-integer value there still rejects the whole `S|` / `P|` line, so a removal must keep old saves loading.
  - Removing them saves a few characters in both scripts (AMSW has 2,002 spare, phase 09). Items 1–2 are a message-format change on both sides, so AMSM and AMSW must be updated and deployed together. Items 3–4 are a Storage-format change. The offline logic tests change with them. It's listed with the AMS bug fix candidates in `docs/team/logic-tests/status.md`.

## Waiting on

Nothing.

## How to resume

Rebuild both scripts and check their sizes, then read section B (Open) of SE-Policies `projects/grid-systems/roadmaps/amsm.md` and `amsw.md` and pick the next slice.

## Last updated

2027-01-01

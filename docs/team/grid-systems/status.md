# Status: Grid Systems consolidation and version stamp

## Current state

Waiting

All the user's Space Engineers scripts were copied into this repo as MDK2 projects (Domain, Enums, Features, UseCases) on `refactor/consolidate-system-scripts` (1a88cc2, 2026-12-31). The original repos were left as they were. Phase 1 of the Blueprint Organizer recipe automation (a git commit hash version stamp per script, shown as `GS:<hash>`) is built in PR #2 and was deployed from the working copy.

Open PRs (both target `refactor/consolidate-system-scripts`):
- #1 Combat Systems turret intercept aiming, `cursor/fix-turret-aim-0cd7` (6323ec1, 2026-12-28). Mergeable. Not tested in game yet.
- #2 Automatic per-script git version stamps, `cursor/script-version-stamp-adb2` (8b16b17, 2026-12-30). It now has merge conflicts with its base, because the base moved on 2026-12-31.

Working copy (not committed; leave it alone):
- PR #1's changes are staged so they can be deployed: 6 files under `Combat Systems/` plus `README.md`.
- Unstaged changes to `AMSM/Domain/WorkerRegistry.cs`, `AMSM/Enums/Kinds.cs` and `AMSW/Enums/Kinds.cs`. `git diff --stat` shows no content change, so this is probably line endings.
- Untracked Blueprint Organizer files: `blueprint-organizer.json`, `recipe.json` and `recipe.scan.json` under `AMSM/` and `AMSW/`, and `recipe.scan.json` under `MissileGuidance/` and `MotherShip/`.

Other branches (none deleted):
- SE-Policies `policy/script-version-stamp` (7783ce6, 2026-12-30): version stamp policy. Local only, not pushed.
- Original repos: SmartGridAI (Hive Systems) has `Drone_Distribution` (48b9595, 2026-04-07) and `radar_logic` (cae23ad, 2026-04-10), both unmerged. SE-script-GimbalCockpit has `origin/Functional` (05638ea, 2023-09-28); its local clone also has an untracked `Gimball Cockpit/` folder and `New Script/MDK/MDK.path.props`. The Flight Systems and Railgun-GAU branches are recorded in their own status files.

Not tested in game: the Combat Systems aim fix and the Gimbal Cockpit gyro sign.

## Next step

The user tests the Combat Systems aim fix in game: one ship with the `AIM REFERENCE` turret and one other turret, firing at a moving target. This takes about 20 minutes. Dev can resolve PR #2's conflicts in parallel; that needs no time from the user.

## Open decisions

- How to resolve PR #2's conflicts: technical, for Dev.
- When to merge `refactor/consolidate-system-scripts` into `main`: technical, for the analyst. It also carries Combat Drone.

## Waiting on

- The user: in-game tests of the Combat Systems aim fix and the Gimbal Cockpit gyro sign.
- The user: merging PR #1 and PR #2, once #2 is conflict-free.

## How to resume

Resolve PR #2's conflicts, then ask the user to merge #1 and #2 after the aim test.

## Last updated

2027-01-01

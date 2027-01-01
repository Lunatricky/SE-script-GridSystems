# Phase 03 Dev report

Phase: 03 — Custom Data / `MyIni` safety against the real `MyIni` (AMSW, AMSM, rule-level `ScriptIni`).
Branch: `cursor/logic-tests-03-d86b`
Base: `cursor/logic-tests-02-ce8c` at `7a6affe` (PR #4 still open; PR #3 still open; D-28)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/5

This phase is not marked done. Phase 04 was not started. No script code was changed.

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

## What changed

Code and config:

- `tests/AMSM.LogicTests/` (whole AMSM compile list, linked, plus Custom Data / `Store` tests)
- `tests/AMSW.LogicTests/CustomDataTests.cs`
- `tests/AMSW.LogicTests/CopiedStoreTests.cs` (IGC setup now fails the suite)
- `tests/GridSystems.GameTests/ScriptIniRuleTests.cs` and `GridSystems.GameTests.csproj` (links `Shared/ScriptIni.cs`)
- `tests/IdentifyGameTypes/Program.cs`
- `tests/run-game-tests.ps1`
- `tests/README.md`
- `.github/workflows/logic-tests.yml`

Docs allowed by the brief's report-back:

- `docs/team/logic-tests/decisions.md` (D-29, D-30)
- `docs/team/logic-tests/phase-03-dev-report.md` (this file)

`tests/AMSM.LogicTests` links all 20 `<Compile>` entries of `AMSM/AMSM.csproj`. No file under `tests/` has the same content hash as a script source file. No `.dll`, `.exe` or `.pdb` is in the diff. `upload-artifact` paths are still only `TestResults`.

D-13 holds by scope: the diff touches nothing compiled into AMSW, AMSM or Flight Systems.

## How the tests were checked before skips

Each `bug:` skip below was first run without `Skip`. The run failed. Then the skip was added. Local runs used the Dedicated Server DLLs (`SE_BIN` pointing at `DedicatedServer64`) under Mono on this Linux agent. CI on `windows-latest` later showed the same pass/skip counts.

Unskipped failing runs (local, before the skip commit):

- AMSW `R3_ForeignByteForByte`, `R3_EmptyForeignSectionKept`, `R4_BrokenHeaderOnlyText`
- AMSM the same three
- `ScriptIni` `R3_ForeignByteForByte`

The analyst expected some R1 edge-case failures. `R1_PlayerValueKept` (including decimal `2.5`) and `R1_OutOfRangeKeptAsText` passed under both `en-US` and `de-DE` for AMSW, AMSM and `ScriptIni`. No R1 test is skipped.

## Rule × script

| Rule | AMSW | AMSM | ScriptIni |
|---|---|---|---|
| R1 player values kept | holds (`R1_PlayerValueKept`, `R1_OutOfRangeKeptAsText`, `R1_KeyCaseNormalized`; `R1_PlayerCommentOnOwnKey` records that the player comment is lost) | holds (same tests) | holds (`R1_StrKeepsPlayerString`; `R1_NumClampsAndRewritesText` records that `Num` rewrites the text) |
| R2 only own sections rewritten | holds (`R2_UnknownKeyInOwnedSectionDropped`, `R2_HeaderReplaced`, `R2_LegacyMigration`) | holds (same tests) | holds (`R2_OnlyOwnedSectionsRewritten`) |
| R3 foreign byte-for-byte | partly: semantic keys and `---` end content hold (`R3_ForeignKeysKept`, `R3_EndContentKept`); comments, blank lines and empty sections break | partly: same, plus `R3_StoreKeepsForeign` holds | partly: semantic keys, empty foreign section and end content hold; comments and blank lines break |
| R4 never rewrite text that fails `TryParse` | partly: broken own topic text holds (`R4_BrokenOwnTextNotRewritten`); broken foreign text is kept after `---` (`R4_BrokenForeignTextKeptAfterSeparator`); header-only broken text breaks | partly: same, plus `R4_StoreRefusesBrokenText` holds | holds (`R4_BrokenOwnTextNotRewritten`, `R4_BrokenForeignTextKeptAfterSeparator`) |

`R1_PlayerCommentOnOwnKey`: today's rewrite drops `; player comment on cruise` (AMSW) and `; player comment on depth` (AMSM). The value itself is kept.

## Bug skips

Every skip has a `bug:` reason. No other skips.

### AMSW `R3_ForeignByteForByte`

Skip: `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`

Expected excerpt:

```text
[Other Script]
; section comment
; key comment
Keep=yes

Also=2
```

Actual excerpt (foreign block after the owned sections):

```text
[Other Script]
Keep=yes
Also=2
```

Keys and values survive. Comments, the blank line, and the original position are lost.

### AMSW `R3_EmptyForeignSectionKept`

Skip: `bug: empty foreign section dropped because the snapshot is per key`

Expected: output contains `[EmptyForeign]`.
Actual: `[EmptyForeign]` is absent. The rewritten text ends at the owned `[AMSW Tags]` keys.

### AMSW `R4_BrokenHeaderOnlyText`

Skip: `bug: header not treated as own section in MentionsOwnedSection`

Input: `[AMSW: 111 ]` plus a broken line `[broken`.
Expected: `BadCustomData == true` and Custom Data unchanged.
Actual: `BadCustomData` is false. The script writes a fresh INI and keeps the broken text after `---`:

```text
[AMSW: 111 ]
...owned sections at defaults...
---
[AMSW: 111 ]
[broken
```

### AMSM

The same three skips, with the same reasons. Actual AMSM `R3_ForeignByteForByte` foreign block:

```text
[Other Script]
Keep=yes
Also=2
```

Actual AMSM `R4_BrokenHeaderOnlyText`: `BadCustomData` false; broken header text kept after `---`.

### ScriptIni `R3_ForeignByteForByte`

Skip: `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`

Expected: the foreign block with comments and a blank line, unchanged.
Actual:

```text
[Test: 111 ]
[Test Main]
Name=player-name
[Other Script]
Keep=yes
Also=2
```

`ScriptIni` `R3_EmptyForeignSectionKept` passed: `End` keeps an empty foreign section.

## Follow-ups from the phase 02 test report

- IGC: `Igc_setup_succeeds` no longer catches and passes. CI printed `IGC setup: yes`.
- `IdentifyGameTypes` default type is `Sandbox.ModAPI.IMyGridProgram`. Local run: `Sandbox.ModAPI.IMyGridProgram -> Sandbox.Common.dll`.
- `run-game-tests.ps1` and the CI game job print size in bytes and SHA-256 next to `FileVersion`. CI also prints the Dedicated Server build id.
- Weekly cache fallback removed (D-30). Cache key is `se-ds-dlls-298740-<buildid>-n19`. No `restore-keys`. If the build id cannot be read, the workflow downloads fresh and prints `WARNING: build id unavailable, cache not used`.
- `skip_game_dlls`: this agent cannot trigger `workflow_dispatch` (`gh workflow run` returned HTTP 403, resource not accessible). The user needs to run it on branch `cursor/logic-tests-03-d86b` with `skip_game_dlls` true. Local skip without `SE_BIN` printed `SKIPPED: game DLLs unavailable (SE_BIN is not set).` and exited 0 for GameTests, AMSW.LogicTests and AMSM.LogicTests.

## Local commands and results

Linux agent. Game projects are `net48`. They compiled against Dedicated Server DLLs and ran under Mono.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
```

```text
Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 36 ms - GridSystems.LogicTests.dll (net8.0)
```

```text
SE_BIN=<DedicatedServer64> dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release --nologo
```

```text
Passed!  - Failed:     0, Passed:    14, Skipped:     1, Total:    15 - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    17, Skipped:     3, Total:    20 - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    16, Skipped:     3, Total:    19 - AMSM.LogicTests.dll (net48)
```

Without `SE_BIN`, each game project printed `SKIPPED: game DLLs unavailable (SE_BIN is not set).` and exited 0.

## CI on head X

X = `b8b7b409d8e99d40976769600cd5b00e5a23cfe9`

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53088556241 — success, wall time 173 s (`created_at` 2027-01-01T04:29:00Z to `updated_at` 2027-01-01T04:31:53Z)
- Push run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53088552836 — success, wall time 153 s (`created_at` 2027-01-01T04:28:58Z to `updated_at` 2027-01-01T04:31:31Z)

Both game jobs were cold for the new `-n19` key (`Cache not found for input keys: se-ds-dlls-298740-26815074-n19`). Each copied 19 DLLs, `se-bin` size 26821304 bytes, build id `26815074`, and saved cache key `se-ds-dlls-298740-26815074-n19`.

PR run counts:

- Game-free `net48`: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 165 ms - GridSystems.LogicTests.dll (net48)`
- Game-free `net8.0`: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 43 ms - GridSystems.LogicTests.dll (net8.0)`
- `GridSystems.GameTests`: Total tests: 15, Passed: 14, Skipped: 1
- `AMSW.LogicTests`: Total tests: 20, Passed: 17, Skipped: 3 (`IGC setup: yes`)
- `AMSM.LogicTests`: Total tests: 19, Passed: 16, Skipped: 3

Push run counts: same, game-free `net48` 24/24 in 129 ms, `net8.0` 24/24 in 29 ms.

Culture cases on the PR run all passed: `R1_PlayerValueKept` and `R1_OutOfRangeKeptAsText` for AMSW and AMSM, and `R1_StrKeepsPlayerString` and `R1_NumClampsAndRewritesText` for `ScriptIni`, each under `en-US` and `de-DE`.

Skip list on X (PR and push, same):

- `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` — `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`
- `IngameScript.CustomDataDiscoveryTests.R3_ForeignByteForByte` (AMSW and AMSM) — same reason
- `IngameScript.CustomDataDiscoveryTests.R3_EmptyForeignSectionKept` (AMSW and AMSM) — `bug: empty foreign section dropped because the snapshot is per key`
- `IngameScript.CustomDataDiscoveryTests.R4_BrokenHeaderOnlyText` (AMSW and AMSM) — `bug: header not treated as own section in MentionsOwnedSection`

CI DLL identity (PR run):

```text
HavokWrapper.dll FileVersion=0.1.1 Size=221184 SHA256=55F32E453A921005AA6EDB1D1AC9FD2713ED452E58F7C5A07D0F39F8545E126A
ProtoBuf.Net.Core.dll FileVersion=1.0.0.0 Size=114688 SHA256=FEAABE31D3EF5FB01B83E4C39DFECEA0AAB168F611406844952CF98666C81563
Sandbox.Common.dll FileVersion=1.0.0.0 Size=110592 SHA256=0195389A150BE466D1A7F87B14090FEE5EB3629CC7514C63183D099F81ED0389
Sandbox.Game.dll FileVersion=0.1.1 Size=11003904 SHA256=BB2966FCD557FFEFA9AB061B8971DBD8129E3244AA29C1FEDA0F750D9D41D6F2
Sandbox.Graphics.dll FileVersion=0.1.1 Size=522240 SHA256=9B052D46FC55F942AE0DB283FA84F951AED287B411D6C9444D71660896F3A290
SpaceEngineers.Game.dll FileVersion=1.0.0.0 Size=2984448 SHA256=18C60DDC6DB1AECF4AC3FAA1C78A92AA951654ABDA725A8F44DFAEDAF6FF7A43
SpaceEngineers.ObjectBuilders.dll FileVersion=1.0.0.0 Size=4594176 SHA256=6EA315C736571DA0101432E88FB8F85EEF306EAE87B455153F24F6229EFA9113
System.Collections.Immutable.dll FileVersion=4.6.26515.06 Size=302216 SHA256=2F05A2C489C2D30A6CCA346D4CE184323D70EB4F5AFA6BED34D5800274444E57
System.ComponentModel.Annotations.dll FileVersion=4.6.26515.06 Size=43152 SHA256=04113C8549185519F3202790CEB23DF609644872B9C249A56D2BCF59566102C4
System.Memory.dll FileVersion=4.6.31308.01 Size=142240 SHA256=BF3FB84664F4097F1A8A9BC71A51DCF8CF1A905D4080A4D290DA1730866E856F
VRage.dll FileVersion=1.0.0.0 Size=637952 SHA256=B92CB88C4BBAC80BBC217E7676D409D32FD2498E0EF1FD2542E6D2D7A697FBE9
VRage.Game.dll FileVersion=1.0.0.0 Size=4421120 SHA256=1A05E5BB47EA3DD19830D6A7FDA1FB880C7B3E471DF6163D7DAB4E5472222456
VRage.Input.dll FileVersion=1.0.0.0 Size=130560 SHA256=4DA17EA1445A7D3CA628D9510DA32C050B49064D009878F1053D4A9538FB7CCF
VRage.Library.dll FileVersion=1.0.0.0 Size=552960 SHA256=74D11162D88B53F4ED7D8A001EDF69F48AC79C8CE4D209C382E63828649EC37C
VRage.Math.dll FileVersion=1.0.0.0 Size=583680 SHA256=D5BB21CF1A2DF85F1C3EA1C628E13C2D19C5BF7BDEB84ECF78BF0995E30C9282
VRage.NativeWrapper.dll FileVersion=0.1.1 Size=17408 SHA256=8F3F24CD4FC7DE3B4304A55BE41832844FB371DCEA51FA945D3B552C57EE144A
VRage.Network.dll FileVersion=1.0.53.0 Size=10752 SHA256=C99B3D263D4E0E9EEC9B582E3CE99089B3915805086B6C879880E5A4D813C39B
VRage.Render.dll FileVersion=1.0.0.0 Size=411136 SHA256=98A2C3F8B13E0FC7D0277BEF7C942E2028DDB0D7F6FEFC5093DFE23406EF105F
VRage.UserInterface.dll FileVersion=1.0.0.0 Size=16896 SHA256=15DD1417CE82FD6DC8FADEA8A1722B3DFB13DCC1D1E73315EDBC58C5E8E3F0B4
Dedicated Server build id: 26815074
```

## Diff stat

Before this report file:

```text
git diff --stat origin/cursor/logic-tests-02-ce8c...HEAD
 .github/workflows/logic-tests.yml                  |  89 ++--
 docs/team/logic-tests/decisions.md                 |  12 +
 tests/AMSM.LogicTests/AMSM.LogicTests.csproj       |  95 ++++
 tests/AMSM.LogicTests/CustomDataTests.cs           | 507 +++++++++++++++++++++
 tests/AMSW.LogicTests/CopiedStoreTests.cs          |  20 +-
 tests/AMSW.LogicTests/CustomDataTests.cs           | 459 +++++++++++++++++++
 .../GridSystems.GameTests.csproj                   |   3 +
 tests/GridSystems.GameTests/ScriptIniRuleTests.cs  | 252 ++++++++++
 tests/IdentifyGameTypes/Program.cs                 |   2 +-
 tests/README.md                                    |   9 +-
 tests/run-game-tests.ps1                           |  12 +-
 11 files changed, 1409 insertions(+), 51 deletions(-)
```

## Unclear, skipped, or partly done

- `workflow_dispatch` with `skip_game_dlls` was not run. The user needs to trigger it on `cursor/logic-tests-03-d86b`.
- The tester still needs to run `tests/run-game-tests.ps1` on a PC with the game and write `phase-03-test-report.md`.
- Phase 03 is not marked done. Phase 04 was not started.

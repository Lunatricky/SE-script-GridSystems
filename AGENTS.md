# AGENTS.md — Grid Systems

Space Engineers in-game scripts (MDK2, C# 6): AMSM (mining mothership) and AMSW (mining worker), plus Shared/ files linked into both projects.

## Repo-only boundary
- Never create, edit, move, or delete any file outside this repository folder.
- External policy and docs repos are read-only references:
  - ..\MD files\domains\space-engineers\scripts\00-guidelines.md and GROK_SE_BUILD.md (SE script rules)
  - ..\MD files\policies\ (general policies)
  - ..\MD files\docs\Grid Systems\AMSM.md and AMSW.md (logic docs of these scripts)
  - ..\MD files\domains\space-engineers\scripts\Roadmaps\AMSM.md and AMSW.md
  - Other script repos (for example ..\SE-script-Missiles, ..\SE-script-FlightSystems) may be read for patterns, never edited.
- Do not modify external app or tool configs. Do not git push.

## SE script rules (summary; the MD files are authoritative)
- C# 6 only. No Enum.Parse / enum.ToString() on player, LCD, Echo, Custom Data or GPS text: use explicit label maps.
- TryParse, never Parse. No LINQ in per-tick code. Reuse lists.
- Program.cs only wires things; logic goes in Domain/ and Features/ (UseCases/ if needed).
- Each script must stay under 100,000 characters after MDK full minify.
- Plain PB arguments (no script-initial prefixes).
- Every IGC send repeats on back-to-back ticks for a continuous stretch (use RepeatIgcSender).
- Call the cached Echo text every tick.
- Cap any charge (lidar etc.) at a task-appropriate max.
- Keep player setup minimal; Custom Data rewrite preserves player values and foreign sections and is organized by logic topic.
- Never hardcode a personal Windows username in committed files; use %APPDATA% / %USERPROFILE% or C:\Users\[UserName].

## Build gate
- Build once at the end of a work pass, not after every edit: dotnet build GridSystems.sln -c Release (MDK2 deploys minified scripts to %APPDATA%\SpaceEngineers\IngameScripts\local\AMSM and AMSW). interactive=DoNothing in mdk ini files.
- Each build generates gitignored Version.cs (`const string GsStamp = "GS:<short-hash>"`, optional trailing `*`, or `GS:nogit`) from the last commit that touched that script folder plus any shared folders it compiles. `*` is set only by uncommitted packed-script inputs (`.cs`, `.csproj`, `.mdk.ini`, `Instructions.readme`); `blueprint-organizer.json` and `recipe.json` do not dirty the stamp. Keep `Echo(GsStamp);` so minify=full does not strip the stamp. Packed scripts must still stay under 100,000 characters.
- A pass is done only with 0 build errors and both deployed script.cs files under 100,000 characters.

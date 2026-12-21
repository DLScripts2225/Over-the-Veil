@AGENTS.md

# Over the Veil — Claude guide

Supernatural WWI Western Front strategy game. Turn-based campaign map + real-time-with-pause trench battles.
Godot 4.8 .NET (C#, net10.0). Zero external assets: all visuals procedural.

## Read only what the task needs
- `docs/PROGRESS.md` — current phase + latest entries. Read first, update at end of each task.
- `docs/CODEMAP.md` — which file holds which feature, plus grep anchors for the big files.
- `docs/DESIGN.md` — game loop, magic, architecture rules. Read sections on demand.
- `docs/ROSTER.md` — 20-unit stat tables. Only for roster/combat work.
- `docs/prompts/` — open task briefs. Finished ones are in `docs/archive/` (do not read).
Do NOT read: `.godot/`, `bin/`, `obj/`, `*.import`, `*.uid`.

## Layout
- `Scripts/Core` pure C# (no Godot types): UnitRoster, GameState, math, morale, data records.
- `Scripts/Campaign`, `Scripts/Battle`, `Scripts/Magic` — simulation (pure C#) + `*View`/`*Node` presentation classes.
- `Scripts/App` — autoload `Game` (GameStateNode) + SceneRouter (all scene paths).
- `Scripts/UI` — Godot Control code. `Scenes/` — minimal `.tscn` (root node + script); build geometry in C#.

## Rules
- Simulation classes never reference `Godot.*`; presentation reads simulation state, not the reverse.
- Namespaces `OverTheVeil.<Folder>`; file-scoped namespaces; records for immutable data.
- Keep `.tscn` hand-editable; no imported assets.
- Build check: `dotnet build --nologo -v q` in repo root (must be 0 errors before a phase is done; add `--no-restore` when packages didn't change).
- Pure C# tests: `dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q` before running Godot.
- Godot exe: check `PATH` first, then `C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe` (DL102), or `C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe` (laptop). Do not search the disk for Godot.
  Headless smoke test: `<exe> --headless --path . --quit-after 120`

## Quota discipline
- Don't re-read files you just wrote; use Grep/offset reads for big files.
- Keep new files small and single-purpose (~100–250 lines) so future edits need minimal context.
- Don't open the whole roster/design doc unless needed; don't explore with broad globs.
- Prefer small targeted edits over rewriting files. Run `dotnet build --nologo -v q` once per batch of changes, not per file.
- Summarize build errors; don't paste full logs.
- One phase per session; end by updating `docs/PROGRESS.md` and committing.

# Over the Veil — Claude guide

Supernatural WWI Western Front strategy game. Turn-based campaign map + real-time-with-pause trench battles.
Godot 4.8 .NET (C#, net10.0). Zero external assets: all visuals procedural.

## Read only what the task needs
- `docs/PROGRESS.md` — current phase + what's done. Read first, update at end of each task.
- `docs/DESIGN.md` — game loop, magic, architecture rules. Read sections on demand.
- `docs/ROSTER.md` — 20-unit stat tables. Only for roster/combat work.
- `docs/prompts/phaseN.md` — task brief for each build phase.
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
- Build check: `dotnet build` in repo root (must be 0 errors before a phase is done).
- Godot exe: `C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe`
  Headless smoke test: `<exe> --headless --path . --quit-after 120`

## Quota discipline
- Don't re-read files you just wrote; use Grep/offset reads for big files.
- Don't open the whole roster/design doc unless needed; don't explore with broad globs.
- Prefer small targeted edits over rewriting files. Run `dotnet build` once per batch of changes, not per file.
- Summarize build errors; don't paste full logs.
- One phase per session; end by updating `docs/PROGRESS.md` and committing.

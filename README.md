# Over the Veil

Supernatural WWI Western Front strategy prototype — turn-based campaign + real-time-with-pause trench battles. Godot 4.8 .NET (C#), fully procedural visuals.

## Requirements
- Godot 4.8 .NET (mono)
- .NET 8 SDK or newer

## Build
```
dotnet build
```
Open `project.godot` in Godot to run.

## Working with Claude Code (quota-friendly)
1. Start a **new session per phase** (or per sub-task). Paste: `Do docs/prompts/phase1.md`.
2. `CLAUDE.md` is kept short on purpose — it loads every turn. Design detail lives in `docs/` and is read only when needed.
3. Each session ends by updating `docs/PROGRESS.md`, so the next session doesn't re-explore the code.
4. Use Sonnet for routine coding; switch to Opus only for tricky design/debugging. Use `/compact` when a session gets long.
5. `.claude/settings.json` blocks reads of build/cache folders and pre-approves `dotnet build` and git basics.

See `docs/DESIGN.md`, `docs/ROSTER.md`, `docs/PROGRESS.md`.

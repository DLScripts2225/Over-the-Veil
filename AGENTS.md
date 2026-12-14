# Over the Veil — Agent Quota Rules

Godot 4.8 .NET (C#, `net10.0`). Procedural visuals; pure C# simulation in `Scripts/Core`, `Campaign`, `Battle`, `Magic`.

## Context & Read Discipline
- Read `docs/PROGRESS.md` first; update it and commit at the end of each phase/task.
- Read `docs/DESIGN.md`, `docs/ROSTER.md`, and `docs/prompts/phaseN.md` only for the specific section/task needed.
- NEVER read or search `.godot/`, `bin/`, `obj/`, `*.uid`, or `*.import`.
- Keep new C# files small and single-purpose (~100–250 lines) so edits don't require reading large files.
- Don't re-read files just written; use line-range reads or grep on larger files.

## Build & Test (Low-Output)
- Build: `dotnet build --nologo -v q` (add `--no-restore` when packages didn't change). Summarize errors; never paste full logs.
- Pure C# tests: `dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q` before launching Godot.
- Godot executable: check `PATH` first, then `C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe` (DL102), or `C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe` (laptop). Don't scan the disk for Godot.
- Headless smoke test: `<godot_console_exe> --headless --path . --quit-after 120` (inspect only errors/tail).

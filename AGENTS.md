# Over the Veil — Agent Rules

Godot 4.8 .NET (C#, `net10.0`). Procedural visuals; strict simulation/presentation separation.

## Architecture & Guardrails
- **Pure C# boundary:** `Scripts/Core` and all simulation classes in `Scripts/Campaign`, `Scripts/Battle` and `Scripts/Magic` must NEVER reference `Godot.*`. Presentation classes in those folders (views, builders, VFX, controllers) and `Scripts/UI` may use Godot; they read sim state, never the reverse.
- **Minimal scenes:** Keep `.tscn` diffs surgical; prefer `.gdshader` (`res://shaders/`), `.tres` (`res://materials/`, `res://ui/`), and typed C# builders.
- **Resources & batching:** Use `res://` paths exclusively, preload shared materials/textures, and batch repeated props with `MultiMeshInstance3D`.
- **Save compatibility:** New `CampaignPersistence` fields must include safe defaults for older saves.
- **File size:** Keep new C# files single-purpose (~100–250 lines).

## Context & Read Discipline
- Read `docs/PROGRESS.md` first for live implementation status; update it and commit after each phase/task.
- Read `docs/DESIGN.md`, `docs/ROSTER.md`, and `docs/prompts/phaseN.md` only for the specific section needed.
- NEVER read or search `.godot/`, `bin/`, `obj/`, `artifacts/`, `Playtests/`, `verify_shots/`, `*.uid`, or `*.import`.
- Don't re-read files just written; use line-range reads or grep on larger files.

## Build & Verification (Low-Output)
- **Build:** `dotnet build --nologo -v q` (add `--no-restore` if packages unchanged). Resolve all errors; summarize instead of pasting full logs.
- **Tests:** `dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q` before launching Godot.
- **Godot exe:** Check `PATH` first, then `C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe` (DL102), or `C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe` (laptop). Never scan the disk.
- **Smoke test:** `<godot_console_exe> --headless --path . --quit-after 120` (inspect errors/tail only).
- **Done gate:** Require passing `dotnet build` and `dotnet test` (plus headless smoke or `--capture-shots` for visual/scene changes).
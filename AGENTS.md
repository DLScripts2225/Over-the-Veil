# Over the Veil — Agent Rules

Godot 4.8 .NET (C#, `net10.0`). Procedural visuals; strict simulation/presentation separation.

## Architecture & Guardrails
- **Pure C# boundary:** `Scripts/Core` and all simulation classes in `Scripts/Campaign`, `Scripts/Battle` and `Scripts/Magic` must NEVER reference `Godot.*`. Presentation classes in those folders (views, builders, VFX, controllers) and `Scripts/UI` may use Godot; they read sim state, never the reverse.
- **Minimal scenes:** Keep `.tscn` diffs surgical; prefer `.gdshader` (`res://shaders/`), `.tres` (`res://materials/`, `res://ui/`), and typed C# builders.
- **Resources & batching:** Use `res://` paths exclusively, preload shared materials/textures, and batch repeated props with `MultiMeshInstance3D`.
- **Save compatibility:** New `CampaignPersistence` fields must include safe defaults for older saves.
- **File size:** Keep new C# files single-purpose (~100–250 lines). `Tests/OverTheVeil.Tests.csproj` lists simulation files one by one: add new ones there.

## Context & Read Discipline
- Start with `docs/PROGRESS.md` (short status), then find files with `docs/CODEMAP.md`. Don't list folders or search the whole repo.
- After each task add one `docs/PROGRESS.md` entry of at most 300 characters and commit. Keep the newest 5 entries; move older ones to the top of `docs/archive/PROGRESS_LOG.md`.
- Read `docs/DESIGN.md` or `docs/ROSTER.md` only when the task needs them. Move a brief from `docs/prompts/` to `docs/archive/` once it is done.
- NEVER read or search `docs/archive/`, `.godot/`, `bin/`, `obj/`, `artifacts/`, `Playtests/`, `verify_shots/`, `Build/`, `.tmp.drive*/`, `*.uid`, or `*.import`. Don't open images unless the task is visual.
- Files over 400 lines: grep for the method, then read only that range. Never read them whole.
- Don't re-read files just written. Edit in place; don't rewrite whole files.
- One task per conversation. Don't write separate plan or walkthrough documents unless asked.

## Build & Verification (Low-Output)
- **Build:** `dotnet build --nologo -v q` (add `--no-restore` if packages unchanged). Resolve all errors; summarize instead of pasting full logs.
- **Tests:** `dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q` before launching Godot.
- **How often:** While iterating, build once per batch of edits and run only related tests (`--filter FullyQualifiedName~EconomyTests`). Run the full suite once, at the end. Film or screenshot only for visual changes.
- **Godot exe:** Check `PATH` first, then `C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe` (DL102), or `C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe` (laptop). Never scan the disk.
- **Smoke test:** `<godot_console_exe> --headless --path . --quit-after 120` (inspect errors/tail only).
- **Done gate:** Require passing `dotnet build` and `dotnet test` (plus headless smoke or `--capture-shots` for visual/scene changes).
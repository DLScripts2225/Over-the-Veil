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

## Godot 4 .NET Guardrails (Visual Overhaul)
- Keep `.tscn` diffs minimal and surgical; prefer standalone `.gdshader` files (`res://shaders/`), `.tres` resources (`res://materials/`, `res://ui/`), and typed C# helper scripts so serialized node paths never break.
- Run `dotnet build` after every C# change and resolve all compiler errors before finishing.
- Use `res://` paths exclusively, preload shared materials/textures, and batch repeated props (barbed wire, sandbags, splintered trees, debris) with `MultiMeshInstance3D`.
- Never mark a phase complete until `dotnet build` passes, `--capture-shots` succeeds, and `docs/VISUAL_OVERHAUL_PLAN.md` is updated with checked boxes and a Handoff Log entry.

## Live Implementation Status
| Area | Implemented (Active) | Active Roadmap |
|---|---|---|
| **Core & Data** | `Enums`, `Resources` (6 resources), `UnitDefinition`, `UnitRoster` (20 units, 4 nations), `GameState`, `BattleHandoff`, `GraphicsQuality` | `SettlementTier` (`Capital`/`MajorCity`/`Town`) & garrison templates |
| **Campaign Map** | `EuropeMapData` (SDF coastlines, 9 provinces, rivers, relief), `EuropeTerrainBuilder` (Voronoi political/border masks), `europe_campaign_map.gdshader`, `CampaignView`, `CampaignCityClusters`, `CampaignRailAndFrontBuilder`, `CampaignMinimap` | 9 strategic cities/towns (29 → 38), vivid color-coded border ribbons at tactical & strategic zoom |
| **Campaign Sim & Economy** | `CampaignSim`, `FreeRoamNav` (A*), `FreeRoamStepper`, `CampaignArmyController`, `CampaignAIManager`, `ProvinceManager`, `EconomyManager`, `AutoResolve`, `CampaignPersistence` (v3 JSON) | Tiered settlement economy/slots/recruitment, automatic city garrisons, conquest unrest & garrison stabilization, hostile-territory upkeep |
| **Trench Battle Sim & AI** | `BattleSim`, `BattleModels`, `BattlefieldLayout` (procedural trenches/pillboxes/wire/craters), `TerrainField`, `TerrainMovement`, `ArtillerySystem`, `BattleAi`, `AetherPool`, `SpellBook` (8 spells) | Rebalanced suppression & braced trench fire, wire-band traversal, wave-paced cover/fallback AI, velocity-blended steering |
| **Battle View & UI** | `BattleScreen`, `RegimentView`, `FormationLayout`, `UnitController`, `BattleSelectionManager`, `ArtilleryController`, `CombatVfx`, `SpellVfx`, `AetherRiftSceneBuilder`, `WarRoomTheme`, `ProvincePanelHud`, `FieldManualModal`, `UnitBadgeOverlay` | Smooth per-soldier trench-formation lerping, damped root positions, settlement tier/garrison/unrest HUD |

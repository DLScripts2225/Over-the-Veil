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
| **Core & Data** | `Enums`, `Resources` (6 resources), `UnitDefinition`, `UnitRoster` (20 units, 4 nations; `de_ironhex` armor 62), `GameState`, `BattleHandoff`, `GraphicsQuality` | Post-playtest tuning |
| **Campaign Map** | `EuropeMapData` (SDF coastlines, 9 provinces, 38 settlements w/ `SettlementTier`, rivers, relief), `EuropeTerrainBuilder` (Voronoi political/border masks), `europe_campaign_map.gdshader` (vivid color-coded borders at tactical & strategic zoom), `CampaignView`, `CampaignCityClusters`, `CampaignRailAndFrontBuilder`, `CampaignMinimap` | Polish & expansion events |
| **Campaign Sim & Economy** | `CampaignSim` (`CitiesToWin: 25`, automatic city garrisons, capture unrest), `FreeRoamNav` (A*), `FreeRoamStepper`, `CampaignArmyController`, `CampaignAIManager`, `ProvinceManager` (tiered slots/recruit caps, garrison stabilization, tax, edicts, Public Order), `EconomyManager` (Coal→Munitions, +25% hostile upkeep, resupply), `AutoResolve`, `CampaignPersistence` (v4 JSON, v3-compat) | Naval / siege escalation polish |
| **Trench Battle Sim & AI** | `BattleSim` (rebalanced suppression 14/28 vs 5/7/9 decay, braced trench fire, parapet melee 0.65x, moving fire 0.72x, wire-band exposure, velocity-blended steering & pillbox avoidance), `BattleModels`, `BattlefieldLayout` (procedural trenches/pillboxes/wire gaps/craters), `TerrainField`, `TerrainMovement`, `ArtillerySystem`, `BattleAi` (wave-paced cover/dig-in/fallback), `AetherPool`, `SpellBook` (8 spells) | Post-playtest balance |
| **Battle View & UI** | `BattleScreen`, `RegimentView` (smooth per-soldier trench-formation lerping & damped root), `FormationLayout`, `UnitController`, `BattleSelectionManager`, `ArtilleryController`, `CombatVfx`, `SpellVfx`, `AetherRiftSceneBuilder`, `WarRoomTheme`, `ProvincePanelHud` (tier/garrison/recruit cap/unrest/stabilization), `FieldManualModal`, `UnitBadgeOverlay` | Further VFX/audio polish |

# Phase 1 — Scaffold, Roster & State Flow

Read: `CLAUDE.md` (auto), `docs/PROGRESS.md`, `docs/ROSTER.md`, DESIGN §5.

Build:
1. `Scripts/Core/Enums.cs` — `Nation` (France, Britain, Germany, AustriaHungary), `Alliance` (Entente, CentralPowers), `UnitTrait` flags/enum.
2. `Scripts/Core/UnitDefinition.cs` — immutable record (fields per DESIGN §5). Use `float? Range`/`0` for no ranged; `bool Unbreakable` or Morale sentinel.
3. `Scripts/Core/UnitRoster.cs` — static registry of all 20 units from ROSTER.md; `Get(id)`, `ForNation(n)`, `ForAlliance(a)`.
4. `Scripts/Core/GameState.cs` (pure C#) — chosen alliance, turn number, Requisition, Aether, armies placeholder.
5. `Scripts/Core/GameStateNode.cs` — Godot autoload holding the `GameState` instance; `SceneRouter` with `GoToMainMenu/Campaign/Battle`.
6. `Scenes/MainMenu.tscn` + `Scripts/UI/MainMenu.cs` — title "Over the Veil", buttons Entente / Central Powers / Quit, built in code.
7. `Scenes/Campaign.tscn` + placeholder script showing chosen alliance and a Back button.
8. Register autoload + `run/main_scene` in `project.godot`.

Done when: `dotnet build` = 0 errors, headless smoke test runs, PROGRESS.md updated, committed.

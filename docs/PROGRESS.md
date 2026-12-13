# Progress

Current phase: **Phase 2 — not started** (Phase 1 done)

| Phase | Status | Notes |
|---|---|---|
| 0 Repo + skeleton | done | Folders, csproj, project.godot, docs, Claude settings |
| 1 Scaffold, Roster & State Flow | done | `docs/prompts/phase1.md` |
| 2 Western Front Campaign Map | todo | `docs/prompts/phase2.md` |
| 3 Tactical Trench Battle Core | todo | `docs/prompts/phase3.md` |
| 4 Spells, Traits & Polish | todo | `docs/prompts/phase4.md` |

## Log
<!-- Newest first. One or two lines per session: what changed, what's next, known issues. -->
- 2026-12-13: Retargeted to net10.0 (.NET 8 EOL). `dotnet build` clean (0 warn); headless run of MainMenu + Campaign OK. Note: Godot needs `C:\Program Files\dotnet` on PATH for editor/import. Next: Phase 2.
- 2026-12-13: Phase 1 code: Core (Enums, UnitDefinition, UnitRoster x20 + Validate, GameState), App (GameStateNode autoload "Game", SceneRouter), UI (UiKit, MainMenu), Campaign placeholder (CampaignScreen). Next: `dotnet build` + headless smoke test, then Phase 2.
- 2026-12-13: Repo skeleton created. .NET SDK must be installed before `dotnet build` works.

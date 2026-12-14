# Progress

Current phase: **All 4 Prototype Phases Complete** (Asset Pipeline Ready)

| Phase | Status | Notes |
|---|---|---|
| 0 Repo + skeleton | done | Folders, csproj, project.godot, docs, Claude settings |
| 1 Scaffold, Roster & State Flow | done | `docs/prompts/phase1.md` |
| 2 Western Front Campaign Map | done | `docs/prompts/phase2.md` |
| 3 Tactical Trench Battle Core | done | `docs/prompts/phase3.md` |
| 4 Spells, Traits & Polish | done | `docs/prompts/phase4.md` |

## Log
<!-- Newest first. One or two lines per session: what changed, what's next, known issues. -->
- 2026-12-14: Verdun battlefield visual overhaul. `BattlefieldGenerator` is now an orchestrator over: `BattleAtmosphere` (ACES, SSAO, subtle SSIL, SSR, glow HDR threshold 1.25, volumetric haze + `ground_mist.gdshader` FogVolume, overcast procedural sky w/ cloud cover, low sun with 4-split PSSM + soft shadows), `TerrainField`/`TrenchLines` (pure C#: craters, churn, zigzag fire-bay/traverse trenches, splat weights; tested), `TerrainMeshBuilder` (adaptive indexed heightmap to the horizon) + rewritten `battlefield_terrain.gdshader` (triplanar, height-blended wet mud / dry earth / dead grass, puddles), `TrenchKit`/`TrenchBuilder` (corrugated iron, sandbags, duckboards, pickets via MultiMesh), `ScatterBuilder` (shattered trees, concertina wire, ruins), `BattleParticles` (drifting smoke, debris columns, Aether motes), `ObjectiveMarkers` (decal ring + `flag_cloth.gdshader` flag that climbs the pole with capture progress), decal-based `SpellVfx` + selection rings (regiments on visual layer 2 so decals skip them). Tests 11/11, build 0 err, screenshots 01-06 in `C:\Game Screenshots`. Known: no muzzle-flash VFX yet (glow is tuned for it).
- 2026-12-14: Phase 4 complete (`AetherPool`, `SpellBook` x8 spells, `SpellVfx`, spell bar HUD + reticle, supernatural traits, spell-casting AI, `MagicTests` 8/8 pass) + AI-illustrated 1916 Western Front map (`Assets/Maps/western_front_1916.jpg`), custom PBR/puddle terrain shader (`battlefield_terrain.gdshader`) with SSAO, volumetric fog, glow, smoke, 2K CC0 Poly Haven mud/grass textures, runtime `.glb` loader (`UnitAssetLoader`), and free asset automation scripts (`Tools/AssetPipeline/`). Build 0 err; screenshots updated in `C:\Game Screenshots`.
- 2026-12-14: Graphics overhaul: 3D relief Western Front cartographic campaign map (`CampaignMapTexture`), multi-material historical WWI soldier/tank/artillery meshes (`MeshPartBuilder`, `UnitMeshBuilder`), displaced mud/grass Total War battlefield (`TerrainTextures`, sandbag trenches, wire frames, ruins, shattered trees, procedural sky). Tests 5/5 pass, build 0 err, screenshots updated in `C:\Game Screenshots`. Next: Phase 4.
- 2026-12-14: Phase 3 tactical battle (`BattleModels`, `BattleSim`, `UnitMeshBuilder`, `BattlefieldGenerator`, `RtsCamera`, `RegimentView`, `BattleScreen`, `Scenes/Battle.tscn`) + Phase 2 war-room campaign (`SectorGraph`, `Army`, `AutoResolve`, `CampaignSim`, `CampaignView`, `CampaignScreen`) + `Tests/` xUnit suite (5/5 pass). `dotnet build` clean (0 warn/0 err); screenshots captured to `C:\Game Screenshots`. Next: Phase 4.
- 2026-12-13: Retargeted to net10.0 (.NET 8 EOL). `dotnet build` clean (0 warn); headless run of MainMenu + Campaign OK. Note: Godot needs `C:\Program Files\dotnet` on PATH for editor/import. Next: Phase 2.
- 2026-12-13: Phase 1 code: Core (Enums, UnitDefinition, UnitRoster x20 + Validate, GameState), App (GameStateNode autoload "Game", SceneRouter), UI (UiKit, MainMenu), Campaign placeholder (CampaignScreen). Next: `dotnet build` + headless smoke test, then Phase 2.
- 2026-12-13: Repo skeleton created. .NET SDK must be installed before `dotnet build` works.

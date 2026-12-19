# Over the Veil — AAA Visual Overhaul Plan

> Sequential execution plan (one phase per session/thread) for upgrading **Over the Veil** ("Europe, 1914 — where the trenches bleed Aether") in Godot 4.8 .NET (C#, `net10.0`) while preserving gameplay logic, controls, and 60 FPS performance.

---

## Art Direction Bible ("Grimdark WWI Meets Cosmic Aether")
- **Visual Pillars:** *Battlefield 1* (wet mud, overcast atmosphere, industrial grit, fire/smoke) + *Victoria 3* (tactile war-room relief cartography) + *Total War: Warhammer III* (crisp unit silhouettes and luminous arcane VFX).
- **Color Palette:** Desaturated burnt umber, wet slate mud, weathered concrete, cold overcast fog, horizon-blue (Entente), field-gray & antique brass (Central Powers). Reserve high saturation and HDR emissive glow **exclusively** for Aether energy (electric violet/indigo/cyan) and combat heat (artillery orange, muzzle flash yellow).
- **Readability Rule:** Units, trench edges, capture flags, and Aether danger zones must remain instantly readable at zoomed-out tactical camera angles.

## Godot 4 .NET Guardrails
- Keep `.tscn` diffs minimal and surgical; prefer standalone `.gdshader` files (`res://shaders/`), `.tres` resources (`res://materials/`, `res://ui/`), and typed C# helper scripts so serialized node paths never break.
- Run `dotnet build` after every C# change and resolve all compiler errors before finishing.
- Use `res://` paths exclusively, preload shared materials/textures, and batch repeated props (barbed wire, sandbags, splintered trees, debris) with `MultiMeshInstance3D`.
- Never mark a phase complete until `dotnet build` passes, `--capture-shots` succeeds, and `docs/VISUAL_OVERHAUL_PLAN.md` is updated with checked boxes and a Handoff Log entry.

---

## Phase 1: Foundation, Shaders, Lighting & Screenshot Verification Hook

- [x] Mirror this plan to `docs/VISUAL_OVERHAUL_PLAN.md` with checkboxes and `## Handoff Log`
- [x] Append Godot 4 .NET Guardrails to `AGENTS.md` (preserving existing rules)
- [x] Prepend `@AGENTS.md` to `CLAUDE.md` (preserving existing lines)
- [x] Add `verify_shots/` to `.gitignore`
- [x] Create `res://shaders/passchendaele_mud_water.gdshader` (exact GLSL spec)
- [x] Create `res://shaders/aether_rift_ground.gdshader` (exact GLSL spec)
- [x] Explicitly lock `renderer/rendering_method="forward_plus"` in `project.godot`
- [x] Create pure C# `Scripts/Core/GraphicsQuality.cs` (`Low / Medium / High / Ultra`) + `Scripts/App/GraphicsSettings.cs` persistence + `Tests/GraphicsQualityTests.cs`
- [x] Create `Scripts/Battle/ScreenVignetteOverlay.cs` procedural radial vignette
- [x] Upgrade `Scripts/Battle/BattleAtmosphere.cs` (AgX/ACES, overcast `ProceduralSkyMaterial` IBL, conservative `SSAO` with elevated `SsaoLightAffect`, exponential height/distance fog, HDR `Glow` > 1.0, tuned PCF/CSM shadow bias, quality preset wiring)
- [x] Scale `Scripts/Battle/BattleParticles.cs` particle budgets with `GraphicsSettings.CurrentConfig`
- [x] Add `Graphics: Low/Medium/High/Ultra` cycle button in `Scripts/UI/GameOverlayModals.cs` (`PauseMenuModal`)
- [x] Create `Scripts/App/VerifyShotsRunner.cs` implementing `--capture-shots` (plus 3-frame shader compile probe for both new shaders) and wire into `GameStateNode.cs` and `CampaignScreen.cs`
- [x] Verify `dotnet build`, `dotnet test`, `--capture-shots` (5 PNGs, zero shader errors), headless smoke test, and visual inspection

**Visual Defects Fixed:** Explicit Forward+ renderer lock; deepened trench crevice AO via tuned SSAO (`LightAffect`), cohesive overcast sky IBL, tuned CSM shadow bias, vignette framing, HDR-only bloom (`hdr_threshold > 1.0`), 4 runtime quality presets, and deterministic 5-scene `verify_shots/` baseline.

**`verify_shots/` Criteria:** `title_screen.png`, `campaign_map.png`, `vimy_ridge.png`, `passchendaele_bog.png`, `verdun_redoubt.png` — all non-empty 1600×900 PNGs, zero shader compile errors, clean shadows, deep trench AO, subtle vignette, no non-HDR white bloom.

---

## Phase 2: Title Screen & Unified 1914 War-Room UI (`res://ui/`)

- [ ] Create `res://ui/war_room_theme.tres` with 9-slice `StyleBoxTexture` assets (riveted iron, antique brass trim, aged parchment, glowing Aether glass)
- [ ] Create `res://ui/textures/` assets: 9-slice frames, sculpted faction crests (`Entente`, `Central Powers`), thematic icons/portraits (`Aether Sanctum`, `Munitions Plant`, `Rail Hub`, `Poilu Line Infantry`, `Templars of the Marne`, `Mark IV Landship`, `Iron Hex Hounds`, `Mud-Dead Revenants`), and moody WWI-occult Title Screen key art (`title_backdrop_1914.png`)
- [ ] Create `Scripts/UI/TitleBackdropView.cs` (layered backdrop, drifting ash/ember particles, embossed gunmetal/brass title lockup, sculpted faction crests)
- [ ] Create `Scripts/UI/UnitBadgeOverlay.cs` (compact, zoom-scaled diegetic unit badges replacing raw floating text walls)
- [ ] Update `MainMenu.cs`, `WarRoomTheme.cs`, `UiKit.cs`, `IconFactory.cs`, `CampaignScreen.cs`, `ProvincePanelHud.cs`, `CampaignMinimap.cs`, `BattleScreen.cs`, `FieldManualModal.cs`, `RegimentView.cs`, `RegimentBars.cs`
- [ ] Verify `dotnet build`, `dotnet test`, and `--capture-shots`

**Visual Defects Fixed:** Plain black title screen → WWI-occult key art with embers & sculpted crests; flat dark UI boxes → 9-slice riveted iron/brass/parchment/Aether glass war-room chrome; cluttered `Label3D` walls → zoom-scaled diegetic unit badges.

**`verify_shots/` Criteria:** `title_screen.png` shows silhouetted trenches + violet Aether storm, particles, embossed lockup, crests; `campaign_map.png` shows unified 9-slice Top Bar, Minimap frame, and bottom bar with crisp icons; `vimy_ridge.png` shows Tactical Pause bar, portrait unit cards, and clean zoom-scaled badges.

---

## Phase 3: Strategic Campaign Map Cartography (`res://campaign/`)

- [ ] Create `res://materials/europe_campaign_map.tres` shared `ShaderMaterial`
- [ ] Create `Scripts/Campaign/CampaignCityClusters.cs` (multi-building rooftops, smokestacks, spires, chimney smoke, warm window lights)
- [ ] Create `Scripts/Campaign/CampaignRailAndFrontBuilder.cs` (`MultiMeshInstance3D` railroad splines & ties + pulsing violet Aether mist along active fronts)
- [ ] Update `Assets/Shaders/europe_campaign_map.gdshader` (height-blended PBR relief, paper grain, contour lines, normal-mapped Alps, forest clusters, ocean bathymetry + wave normals + coastal foam, recessed reflective rivers, inked hatched faction borders)
- [ ] Update `EuropeTerrainBuilder.cs`, `EuropeMapData.cs`, `CampaignView.cs`, `TabletopPieces.cs` (carve river channels, ground army miniatures with brass rings, remove floating bob, warm war-room directional + overcast IBL lighting)
- [ ] Verify `dotnet build`, `dotnet test`, and `--capture-shots`

**Visual Defects Fixed:** Painted rivers → recessed reflective channels; flat oceans → bathymetry, wave normals, coastal foam; single-mesh cities/floating armies → 3D city clusters & grounded army miniatures with brass rings; paper grain, contours, railroads, frontline violet Aether mist.

**`verify_shots/` Criteria:** `campaign_map.png` (and optional `campaign_closeup.png`) shows crisp inked hatched borders, sculpted Alps, reflective recessed rivers, coastal foam, visible railroads, living city clusters, grounded armies with brass rings, and pulsing violet Aether mist.

---

## Phase 4: Tactical Terrain, Passchendaele Water & Verdun Bunkers (`res://tactical/env/`)

- [ ] Create `res://materials/terrain_vimy.tres`, `res://materials/terrain_passchendaele.tres`, `res://materials/terrain_verdun.tres` using `res://shaders/passchendaele_mud_water.gdshader` (tuned `world_scale`, `puddle_level`, `rain_intensity` per map)
- [ ] Create `res://materials/verdun_concrete_orm.tres` (packed ORM + normal weathered poured concrete with rebar rust)
- [ ] Create `Scripts/Battle/PillboxMeshBuilder.cs` (beveled walls, recessed firing slits, angled blast roof, steel door, sandbag apron, blast-scorch `Decal` overlays)
- [ ] Update `TerrainMeshBuilder.cs` (wire archetype `.tres` materials + trench crevice darkening/AO)
- [ ] Update `TrenchBuilder.cs` & `TrenchKit.cs` (replace gray box pillboxes with `PillboxMeshBuilder`; enrich duckboards, corrugated iron, sandbags)
- [ ] Update `ScatterBuilder.cs` (enrich `MultiMeshInstance3D` barbed wire, splintered trees, debris respecting wire breach lanes)
- [ ] Verify `dotnet build`, `dotnet test`, and `--capture-shots`

**Visual Defects Fixed:** Mud tiling and stark white puddle blotches on `Passchendaele Bog`; gray `BoxMesh` pillbox placeholders on `Verdun Redoubt`; improved trench crevice readability.

**`verify_shots/` Criteria:** `passchendaele_bog.png` shows natural dark reflective puddles with wet mud rims and rain ripples; `verdun_redoubt.png` shows concrete casemates with recessed slits, angled roofs, sandbags, and scorch decals; `vimy_ridge.png` shows dark trenches, duckboards, corrugated iron, wire, and splintered trees.

---

## Phase 5: Units, Vehicles & Grounding (`res://tactical/units/`)

- [ ] Create `res://materials/unit_tank_steel.tres` (riveted, mud-splattered steel PBR for `Mark IV Landship`)
- [ ] Create `Scripts/Battle/UnitGroundShadowPool.cs` (pooled terrain-culled `CullMask = 1` contact shadow `Decal`s)
- [ ] Create `Scripts/Battle/MarkIvTankVisuals.cs` (riveted rhomboid hull, sponsons, exhaust smoke `GPUParticles3D`, terrain pitch/roll, tread decals)
- [ ] Update `UnitMaterials.cs` & `Assets/Shaders/uniform_wool.gdshader` (matte wool vs metallic helmets, brass/Aether accents on `Templars of the Marne`, dark silhouettes + faint rune/eye glow on `Mud-Dead Revenants`)
- [ ] Update `UnitMeshBuilder.cs`, `AetherUnitBuilder.cs`, `SoldierStyle.cs`, `RegimentView.cs`, `FormationLayout.cs` (contact shadows, chassis pitch/roll, tread decals, trench crouch, aim/recoil, hit flinch micro-animations)
- [ ] Verify `dotnet build`, `dotnet test`, and `--capture-shots`

**Visual Defects Fixed:** Ungrounded floating units; flat/boxy `Mark IV Landship`; weak cloth/metal PBR contrast; stiff unit poses.

**`verify_shots/` Criteria:** `vimy_ridge.png` (plus close-up if added) shows grounded contact shadows, matte wool vs metallic helmets, brass/Aether highlights on `Templars of the Marne`, glowing eyes/runes on `Mud-Dead Revenants`, and riveted sloped `Mark IV Landship` with exhaust smoke.

---

## Phase 6: Combat & Aether Spell VFX (`res://tactical/vfx/`)

- [ ] Create `res://materials/aether_rift_ground.tres` referencing `res://shaders/aether_rift_ground.gdshader`
- [ ] Create `Scripts/Magic/AetherRiftSceneBuilder.cs` (4-layer native composite: ground rune `PlaneMesh` `y + 0.04` or `CullMask = 1` `Decal`, swirling purple `FogVolume`, rising HDR violet ember `GPUParticles3D`, pooled violet `OmniLight3D`)
- [ ] Create `Scripts/Battle/CombatLightPool.cs` (pooled `OmniLight3D` manager for muzzle flashes, explosions, and rifts)
- [ ] Update `CombatVfx.cs` (fast ballistic tracers, directional muzzle flashes + pooled light flickers + gunsmoke wisps, multi-stage explosions with core flash, orange light, dirt plume, crater `Decal`, lingering smoke)
- [ ] Update `ArtilleryController.cs`, `BattleOrderOverlay.cs`, `BattleScreen.cs` (replace neon `TorusMesh` targeting rings with crisp brass/glowing tactical ground reticle decals)
- [ ] Update `SpellVfx.cs` (wire `AetherRiftSceneBuilder` 4-layer rifts & pooled violet lights)
- [ ] Verify `dotnet build`, `dotnet test`, and `--capture-shots` (with live combat + active Aether Rift)

**Visual Defects Fixed:** Solid salmon firing lines; neon torus targeting rings; flat single-sphere explosions; simple spell decals lacking volumetric/illuminated presence.

**`verify_shots/` Criteria:** Live combat frame shows ballistic tracers, muzzle flashes + gunsmoke wisps, multi-stage artillery blast + crater decal, brass ground reticles, and 4-layer Aether Rift illuminating wet mud and metallic helmets at 60 FPS.

---

## Handoff Log
<!-- Append one entry per completed phase: date, agent, summary, verification status, next phase. -->
- **2026-12-19 — Phase 1 Complete (Antigravity):** Locked `renderer/rendering_method="forward_plus"` in `project.godot`; added Godot 4 .NET guardrails to `AGENTS.md`, prepended `@AGENTS.md` to `CLAUDE.md`, ignored `verify_shots/`; created exact `res://shaders/passchendaele_mud_water.gdshader` and `res://shaders/aether_rift_ground.gdshader`; added `GraphicsQuality`/`GraphicsPresets` (`Low/Medium/High/Ultra`), `GraphicsSettings` persistence, `ScreenVignetteOverlay`, upgraded `BattleAtmosphere` (AgX tonemapping, overcast `ProceduralSkyMaterial` IBL, `SsaoLightAffect=0.38`, exponential height+distance fog, HDR glow threshold `1.25`, tuned CSM shadows), scaled `BattleParticles` budgets, added Pause Menu `Graphics` preset cycle button, and added `VerifyShotsRunner` (`--capture-shots`) with live Forward+ shader compile probes. Verified: `dotnet build` 0 warn/0 err, `dotnet test` 87/87 pass, headless smoke test exit 0, `--capture-shots` exit 0 with zero shader errors and all 5 PNGs inspected in `verify_shots/`. **Next:** Phase 2 (Title Screen & Unified 1914 War-Room UI).

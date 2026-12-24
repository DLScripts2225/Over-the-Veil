# Code map

Go straight to the file for a task instead of listing or searching folders. Paths are under `Scripts/`.
**Bold** = over ~20 KB: never read whole. Grep a method name listed below, then read only that range.

## Feature → files
| Task | Simulation (pure C#) | Presentation (Godot) |
|---|---|---|
| Unit stats | Core/UnitRoster, UnitDefinition, Enums | |
| Economy, cities, recruiting | Campaign/EconomyManager, ProvinceManager (`BuildCost`), EdictCatalog, ProvinceModels, Core/Resources (`Shortfall`) | Campaign/ProvincePanelHud (header), ProvincePanelHud.Cards (columns), CityBadges (signs on the map) |
| Campaign turns, victory, armies | Campaign/**CampaignSim**, CampaignSim.Advice (odds, obstacles, the victory rule and battle Aether shown to the player), CampaignSim.Report + TurnReport (news of the turn), Army, ArmySize, UnitText | Campaign/**CampaignScreen** (CampaignScreen.Hud builds it, CampaignScreen.Turn has keys and End turn), ArmyStrip, TurnReportPanel, ArmyPanelHud, BattleWindow, AttackOddsCard, CampaignEndModal |
| War dates, year, phase | Core/WarCalendar | Campaign/CampaignScreen (badge), Battle/BattleScreen.HudBuild |
| Campaign AI | Campaign/CampaignAIManager, CampaignAiOdds (attack and defence judgement) | |
| Auto-resolve and odds | Campaign/AutoResolve (fitted to playtests under Core/BattleHandoff `BattleRulesConfig`), CityDefence (army and garrison as one force) | |
| Fort damage carried over from battles, repair | Campaign/FortWorks, BattleSim.Objectives `DefenderWorksDamage` | Campaign/ProvincePanelHud.Cards `FortRepairCard`, CampaignView (ruined city) |
| Save/load | Campaign/CampaignPersistence, SaveSlots (files, autosave), Core/GameState | App/**GameStateNode** (`Autosave`), Campaign/CampaignScreen.Saves (save, load, leave, End turn), Battle/BattleScreen.Leaving, UI/SaveSlotsModal, ModalCard (+ ConfirmModal) |
| Campaign movement | Campaign/FreeRoamNav, FreeRoamStepper | Campaign/CampaignArmyController |
| Map geography | Campaign/**EuropeMapData** | Campaign/**EuropeTerrainBuilder**, **CampaignView**, Campaign*Builder, CampaignCityClusters, MapRelief (drawn heights), MapModels, ArmyMarker, ArmyHeavyPiece, ArmyPlate (sign over an army), MapLabels, MapTerritory (owners and front, painted for the ground shader), MapReachOverlay (movement area, enemy reach), NationalFlags |
| Campaign ↔ battle handoff | Core/BattleHandoff | App/SceneRouter |
| Battle rules | Battle/BattleSim (state, tick) + BattleSim.*.cs parts below, BattleModels, SquadText (a squad's state in words) | Battle/BattleScreen + BattleScreen.*.cs parts below, BattleUnitCard, UnitController (stance buttons) |
| Selecting and ordering | Battle/**OrderPlanner** (what a right-click does; preview and order share it), OrderRoute (drawn route), BattleSim.CoverFigures (what cover is worth: combat, texts, preview), BattleSim.AttackMove (Shift+right-click) | Battle/BattleScreen.Pointer (cursor, hover), BattleScreen.Input, BattleSelectionManager, RegimentView.Picking, **OrderMarks** (lines and markers), OrderReticles (decal pool), OrderStyle (colours, textures), OrderPreview (route and men before the order), OrderHintOverlay (words, cover %), BattleOrderOverlay (queued mortar and gun fire), App/OrderShotRunner (`--capture-orders`) |
| Smoke grenades | Battle/BattleSim.SquadSmoke (tuning: `SquadSmoke*` in Core/BattleHandoff), AiSquadSmoke | Battle/BattleScreen.SquadSmoke (button, aiming), SquadSmokeVfx, SmokeVisualConfig |
| Flanking | Battle/BattleSim.Flanking (angles, who cannot turn; tuning: `Flank*` and next lines in Core/BattleHandoff), AiFlanking (flankers, guarding a flank) | OrderHintOverlay ("Flanks..."), UI/UnitBadgeOverlay |
| Two armies in one attack | Campaign/AttackSupport (who joins, 12 regiments, handing losses back), CampaignSim.Support (the waiting attack), CampaignAiSupport (AI brings two armies together) | BattleWindow (switch), AttackOddsCard, App/AttackShotRunner (`--capture-attack`) |
| Guide to a first battle | Battle/BattleCoach (steps, texts) | Battle/BattleCoachPanel, BattleScreen.Coach, App/BattleGuideMemory (seen once per player) |
| Battle AI | Battle/**AiSquadDirector** (sector assignments), **BattleAi** (targets, artillery), SpellJudge (what each spell is worth now), BattleSim.GunCover (gun escorts), BattleSim.CounterBattery (when a battery is spotted, gun pits) | |
| Artillery | Battle/**ArtillerySystem**, ArtilleryDispersion (accuracy by war year) | Battle/**ArtilleryController** |
| Routes and spacing | Battle/BattlePathfinder, RouteBarriers, SquadMarch, SquadSlotPlanner, SquadSpacing, SectorSpots | |
| Individual soldiers | Battle/SquadSoldiers, ShellHole (places round the rim), **SoldierLocomotion**, SoldierGround, FormationLayout | Battle/**RegimentView** |
| Human soldiers (motion capture) | Battle/BattleSim.GoToGround (prone and kneeling rule) | Battle/**SkinnedSoldiers**, Assets/Shaders/soldier_skinned.gdshader, App/SoldierModelImporter, Tools/AssetPipeline/soldiers (Blender) |
| Guns, crews, machines | | Battle/RegimentView.Guns, GunBatteryView, MachineGunView, SupplyCartView, MachineModels, Assets/Shaders/machine.gdshader, App/MachineModelImporter |
| Unit models | Battle/SoldierGear | Battle/UnitMeshBuilder, SoldierMeshBuilder, AetherUnitBuilder, MarkIvTankVisuals, MarkIvTrack, GolemRig, HeavyUnitMotion, UnitMaterials |
| Battlefield | Battle/BattlefieldLayout, BattleTrees + BattleSim.Trees (woods cover, felling), BattleSim.Wire (cuttable wire), StructurePlacer + BattleSim.Structures (pillboxes and buildings: garrison, damage, collapse), BattleSim.TrenchRepair (empty-trench damage, repair), PillboxInterior, TrenchLines, TrenchCrossings, TerrainField, TerrainMovement | Battle/BattlefieldGenerator, WireView, TerrainMeshBuilder, TrenchBuilder, TrenchKit, TrenchWreckage (damage and repair shown from trench Integrity), WreckPose, TreeView, ScatterBuilder, StructureView + StructureModels, BlastVfx (shell bursts, dust) on PuffPool, App/StructureModelImporter, Assets/Shaders/masonry.gdshader, Tools/AssetPipeline/structures (Blender), GroundTiles, App/GroundTileImporter, shaders/passchendaele_mud_water.gdshader (all ground), Tools/AssetPipeline/ground (Blender), BattleAtmosphere |
| Combat effects | | Battle/**CombatVfx**, CombatLightPool, BattleParticles, DynamicCraterPool |
| Magic | Magic/AetherPool, SpellBook (casting is in Battle/BattleSim.MortarsAndSpells) | Magic/SpellVfx (reticle, active spells), SpellEffect, SpellLook (colours, light), SpellPuffs, SpellShapes, Assets/Shaders/spell_ground + spell_glow.gdshader |
| UI, menus | | UI/WarRoomTheme, UiKit, IconFactory, MainMenu, GameOverlayModals (pause menu), FieldManualModal, UnitBadgeOverlay, UiParts |
| Audio, music | Audio/AudioSettings (ids, volumes), Score (written cues and music), SynthTrack (instruments) | Audio/AudioManager, AudioManager.Music (moods, fades), ProceduralAudioFactory |
| When a cue sounds | Battle/BattleCues, Campaign/CampaignCues | Battle/BattleScreen.Result, Campaign/CampaignScreen (`RefreshAll`) |
| Result and ending screens | Battle/BattleReport, CampaignSim.Advice (`EndingReason`) | Battle/BattleResultModal, Campaign/CampaignEndModal |
| Player settings | Core/DisplayChoices | App/**PlayerSettings** (`user://settings.cfg`), GraphicsSettings, UI/SettingsModal |
| Balance playtests | Battle/Playtest/PlaytestRunner, ArmyPresets, PlaytestCommander | Battle/Playtest/PlaytestScreen |
| Battle speed | Battle/BattleRehearsal (first seconds played on a copy while loading) | Battle/HudMask (nothing drawn behind the bottom panel), GroundNoise (ground shader noise as a texture), SkinnedSoldiers + soldier_skinned.gdshaderinc |
| Performance capture | Core/PerfProbe (timers, off in normal play) | App/PerfCaptureRunner (`--capture-perf-battle`), PerfRecorder, PerfCamera, PerfAblation (GPU cost per effect). Run: Tools/Perf/run_perf_capture.ps1, analyse.py |
| Trailer, capture | App/FrontAdvancePlan, SectorAssaultPlan | App/TrailerShotRunner, TrailerBattleShots, TrailerCamera, TrailerConquestShot, TrailerCampaignUiShot, TrailerBattleUiShot, VerifyShotsRunner, MotionProbe, PortraitStudio (`--bake-portraits`: unit portraits from the models). Videos: Tools/Trailer, Tools/build_tutorial_video.py |

## Grep anchors in the big files
- BattleSim is one partial class in small files; open only the part you need:
  - `BattleSim.cs` state, events, `Step` `StepInternal`
  - `.Setup` `BuildLayout` `SpawnSide` `TryDeployReserve`
  - `.Orders` `IssueMove` `IssueAttack` `IssueGarrison` `IssueAssault` `PlanRoute`
  - `.Trenches` `TryOrderDigHastyTrench` `DamageTrench` `DestroyTrench`
  - `.MortarsAndSpells` `TryOrderSquadMortar` `TryCastSpell` `UpdateSpellsAndTimers`
  - `.Movement` `UpdateMovement` `FollowRoute` `MoveToward`
  - `.Combat` `UpdateCombat` `EvaluateCover` `DefenseMult`
  - `.Morale` `OnModelsLost` `UpdateMoraleAndSuppression`
  - `.Objectives` `UpdateObjectives` `CheckVictory` `BuildOutcome`
- BattleScreen is one partial class too:
  - `BattleScreen.cs` fields, `_Ready` `_Process` `OpenBattleModal`
  - `.Result` `PlayDueCues` `ShowResult` `FinishBattle`
  - `.HudBuild` `BuildHud` (one long method: grep the control name)
  - `.HudUpdate` `UpdateHud` `MakeUnitCardButton` `DescribeSquadTip`
  - `.Input` `_UnhandledInput` `BoxSelectOverlay`
  - `.Placement` `ArmArtilleryMode` `ArmFrontlineMortar` `ToggleHastyTrenchPlacement` `OpenOrdnancePicker`
- **GameStateNode**: `EnsureCampaign` `SaveCurrentCampaign` `LoadSavedCampaign`; the rest is mostly `Capture*Async` screenshot tooling
- **AiSquadDirector**: `UpdateSide` `DetectUrgentEvents` `AssignInitialAttackerGroups` `StepAttacker` `StepDefender`
- **BattleAi**: `UpdateDefenderAi` `UpdateAttackerAi` `UpdateArtillery` `SelectBestTarget` `CastBestSpell`
- **RegimentView**: `Sync` `SyncAnimatedInfantry` `SyncRigged`
- **CampaignScreen**: `BuildHud` `RefreshAll` `RefreshArmyPanel` `OnEndTurn`
- **CampaignSim**: `EndTurn` `TryMoveFreeRoam` `TryRecruit` `TryReinforceRegiment` `BuildGarrisonArmy` `CreateBattleSetup` `ApplyBattleOutcome` `FinalizeClash` `CheckCampaignVictory`
- **ArtillerySystem**: `TryOrderFire` `ExecuteOrderFire` `StepSupplyCrews` `ResolveShellImpact`
- **EuropeMapData**: `MakeCity` (city table) `SampleHeight` `SampleTerrainKind` `IsLand`

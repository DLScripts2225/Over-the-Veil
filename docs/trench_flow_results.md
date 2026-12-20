# Trench Flow Results

All four phases of `docs/prompts/trench_flow.md` are implemented, tested, verified, and committed separately on `visual-overhaul`:

- **Phase 1 (`af9d621`):** Stable time and no flicker (`BattleClock`, `SoldierMotionFeedback`, dynamic `UnitGroundShadowPool`, `BadgeStackSolver`).
- **Phase 2 (`51a89cb`):** Squad footprints, `SquadSlotPlanner`, `BattlePathfinder`, arrival-based `IsInTrench`, and crowd yielding.
- **Phase 3 (`37d1ad7`):** Individual `SoldierLocomotion`, `SoldierSpatialGrid`, contextual formations, zigzag trench floor slots, and vertex-shader limb animation (`soldier_anim.gdshaderinc`, `soldier_part.gdshader`, `uniform_wool.gdshader`).
- **Phase 4 (`4e83aff`):** Stateful `AiSquadDirector`, staggered 0.5 s cadence with urgent interrupts, lasting squad-bound assignments, crater cover hysteresis, coordinated Assault/Support/Reserve waves capped at <= 3 per sector, single defender gap-plugger, bounded counter-attacks, and comm-trench withdrawal.

## Video Output

- **New trailer:** `C:\Game Screenshots\over_the_veil_trench_flow.mp4` (1920x1080, 60 s, Piper narration, all 5 shots filmed cleanly with verified battle outcomes).
- **Kept earlier trailers:** `C:\Game Screenshots\over_the_veil_trailer_v2.mp4` and `C:\Game Screenshots\over_the_veil_trailer_phase1.mp4`.
- **Raw captures:** `artifacts/trailer/raw/` (including `conquest.log`).

## Before & After Metrics

### Simulation Playtests (Headless, Fixed Seeds)

| Matchup & Settings | Metric | Phase 1 Baseline | After Phases 2–4 | Report |
|---|---|---:|---:|---|
| `france` vs `germany`, Doctrine, 10 runs, seed 1 | Win rate (A / B) | 0% / 100% | 0% / 100% | `Playtests/france_Doctrine_vs_germany_Doctrine_20261220_102242.md` |
| `france` vs `germany`, Doctrine, 10 runs, seed 1 | Avg battle length | 117 s | 117 s | (Phase 1: `Playtests/france_Doctrine_vs_germany_Doctrine_20261220_094905.md`) |
| `france` vs `germany`, Doctrine, 10 runs, seed 1 | Avg strength left (A / B) | 43% / 93% | 40% / 93% | |
| `france` vs `germany`, Doctrine, 10 runs, seed 1 | Avg objectives held (A / B) | 0.0 / 4.0 | 0.0 / 4.0 | |
| `france` vs `germany`, Doctrine, 10 runs, seed 1 | Draws / errors | 0% / 0 | 0% / 0 | |
| `entente` vs `central`, Doctrine, 20 runs, seed 1916 | Win rate (A / B) | n/a | 5% / 95% | `Playtests/entente_Doctrine_vs_central_Doctrine_20261220_102244.md` |
| `entente` vs `central`, Doctrine, 20 runs, seed 1916 | Avg battle length | n/a | 167 s | |
| `entente` vs `central`, Doctrine, 20 runs, seed 1916 | Avg strength left (A / B) | n/a | 51% / 86% | |
| `entente` vs `central`, Doctrine, 20 runs, seed 1916 | Avg objectives held (A / B) | n/a | 0.3 / 3.8 | |
| `france` vs `germany`, 5x5 Matrix, 10 runs/cell, seed 1916 | Results (250 battles) | n/a | 0/100/0 all cells (0 draws, 0 errors) | `Playtests/matrix_france_vs_germany_20261220_102250.md` |

### `conquest` Performance

| Run | Resolution | Battle Time | Wall-Clock / Recording | CPU Render | GPU Render | Outcome |
|---|---|---:|---|---:|---:|---|
| Phase 1 baseline (`docs/PROGRESS.md`) | 1600x900 | 227.1 s | — | 5.48 ms/f | 16.54 ms/f | Entente victory |
| Final unlocked run (GTX 1080 Ti) | 1600x900 | 196 s | 1m 21s unlocked | n/a (not printed unlocked) | n/a | Entente victory, campaign won turn 4 (25 cities) |
| Final 1080p `--write-movie` (`conquest.log`) | 1920x1080 (1.44x pixels) | 196 s | 2m 31s (1888 frames @ 30 FPS) | 1.63 ms/f | 21.48 ms/f | Entente victory ("Trench Sectors Captured"), campaign won turn 4 (25 cities) |

*Note:* CPU frame time is significantly lower (`1.63 ms/f` vs `5.48 ms/f`), while GPU time at 1080p movie capture is `21.48 ms/f` (reflecting 1.44x pixel count + per-soldier limb vertex animation + full ground shadow decals for all 215+ men; encoding took `20.67 ms/f` separately). No separate 1600x900 GPU timing flag was printed during the unlocked run.

## Automated Verification Summary

- `dotnet build --nologo -v q`: **0 warnings, 0 errors** across all phases.
- `dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q`: **127/127 passed** (`Phase1StabilityTests`, `Phase2MovementTests`, `Phase3SoldierTests`, `Phase4AiTests`, plus all existing suites unchanged).
- Headless Godot smoke tests (`Main` & `Scenes/Battle.tscn`): exit 0, zero shader compile errors.
- Live non-headless `--watch` run (`Playtest.tscn --watch --quit-after 300`): exit 0 on Vulkan Forward+ (GTX 1080 Ti), zero errors.

## Evaluation of the 13 Root Causes

| # | Symptom / Cause | Status | Evidence |
|---|---|---|---|
| 1 | Squads overlap (fixed 4.6 m / 3.5 m sep vs 6–9 m formations) | **fixed** | Oriented footprint separation (`RequiredPairSeparation`) + `FormationLayout.ComputeFootprint`. Tested in `Phase2MovementTests.SevenSquadsOrderedToOneSector_SettleWithoutOverlappingFootprints_AndStop`. Visually verified in `flow_cap_41_01/04` and `flow_cap_43_01/04`: squads are distinctly spaced around Timber Strongpoint vs the 7-squad heap in `v2_cap_42` / `p1_cap_42`. |
| 2 | Everyone heads for one point (`objTarget.Position`) | **fixed** | `SquadSlotPlanner` reserves non-overlapping frontage/rear-line slots; wired into `UnitController` (group orders), `SectorAssaultPlan`, and `AiSquadDirector`. Verified in `Phase2MovementTests` and capture frames (`flow_cap_41` / `flow_cap_43`). |
| 3 | Enemy squads change their minds (`targets[pushIdx++ % targets.Count]` every tick) | **fixed** | `AiSquadDirector` runs staggered 0.5 s decisions per squad with urgent interrupts and lasting `AiSquadAssignment` bound to `squad.Id`. Tested in `Phase4AiTests.StableBattlefield_AiSquadsKeepAssignmentFor10Seconds_AndSuppressionDoesNotShiftOthers` and `AttackerDirector_CapsEachFrontSectorAtThreeSquads`. |
| 4 | Squads bounce in and out of craters | **fixed** | Explicit crater cover hysteresis in `AiSquadDirector` (enter >= 42 suppression, stay until <= 18 or <= 25 under smoke). Tested in `Phase4AiTests.SuppressedSquad_EntersCraterOnce_AndDoesNotBounce`. |
| 5 | Straight lines through obstacles (no path planning) | **fixed** | `BattlePathfinder.PlanPath` performs order-time pillbox tangent bypass, wire-gap detours, and safe corner smoothing. Tested in `Phase2MovementTests.SquadOrderedAcrossPillboxAndWireBelt_AvoidsPillboxAndUsesGap`. Visible in `flow_assault_21_01/04` and `flow_cap_41_01` (Poilu routing through wire breach gap / parapet break). |
| 6 | Men glide to trenches without walking (`IsInTrench` true on order) | **fixed** | Separated `HasGarrisonOrder` from `IsGarrisoned` (`IsInTrench` true only upon arrival). Tested in `Phase2MovementTests.GarrisonOrder_NotInTrenchWhileWalking_TrueOnArrival`. |
| 7 | Garrisons clip through trench walls (straight line on zigzag) | **fixed** | `FormationLayout.BuildTrenchSlotsOnLine` seats men along `TrenchLine.CenterZ(x)` strictly within `±(FloorHalfWidth - 0.20 m)`. Tested in `Phase3SoldierTests.GarrisonedSoldiers_SettleStrictlyInsideZigzagTrenchFloorWidth`. Verified visually on defenders inside zigzag trenches in `flow_cap_41` / `flow_cap_43`. |
| 8 | Whole formation swings like a plank | **fixed** | Pure C# `SoldierLocomotion` with per-soldier heading, limited turn rate, acceleration, reaction delay, pace variance, 1 m `SoldierSpatialGrid`, and greedy+2-opt slot reassignment. Tested in `Phase3SoldierTests` (`NoSoldierExceedsMaxSpeed`, `SpatialGrid_SeparatesOverlappingSoldiersAcrossSquads`, `Casualties_SpreadBeyondRearRank`). Visually verified in `flow_assault_21_01/04` and `flow_cap_41_01/04`. |
| 9 | Animation runs at wrong speed on film (`Time.GetTicksMsec()`) | **fixed** | Phase 1 (`af9d621`): `BattleClock` 30 Hz fixed-tick accumulator + `BattleSim.StepFixed`/interpolation; wall-clock reads removed from battle views. Verified in `Phase1StabilityTests` and 1080p `--fixed-fps 30 --write-movie` trailer capture. |
| 10 | Whole squad jerks together when firing | **fixed** | Phase 1 (`af9d621`) + Phase 3 fix: `SoldierMotionFeedback` drives distinct alive soldiers matching `CombatVfx` muzzles (`PickFiringMuzzles` updated to pick only `sol.Alive` indices oriented by `sol.Heading`). Visible individual muzzle flashes in `flow_cap_43_04` bottom-right trench and tracers in `flow_cap_41_01/04`. |
| 11 | Ground shadows vanish (200-decal cap vs 215+ men) | **fixed** | Phase 1 (`af9d621`): `UnitGroundShadowPool.EnsureCapacity(totalModels + 32)` + permanent per-soldier shadow blocks and MultiMesh indices. |
| 12 | Badges jump / swap places | **fixed** | Phase 1 (`af9d621`): `BadgeStackSolver` with rank memory, reorder/LOD hysteresis, and easing. Consecutive frames `flow_assault_21_01→04`, `flow_cap_41_01→04`, and `flow_cap_43_01→04` show completely stationary badges with zero swapping or `CRATER` pill collision. |
| 13 | Legs never move (static MultiMesh bodies) | **fixed** | Vertex-shader procedural limb & posture animation (`Assets/Shaders/soldier_anim.gdshaderinc`, `soldier_part.gdshader`, `uniform_wool.gdshader`) driven by `INSTANCE_CUSTOM` (`StridePhase` locked to real ground travel distance, `moveW`, `crouchW`, `aimW`). Verified in `Phase3SoldierTests.Casualties_SpreadBeyondRearRank_AndStridePhaseMatchesDistance` and clearly visible mid-stride legs and forward lean in `flow_assault_21_01/04` and `flow_cap_41_01/04`. |

## Visual Review Notes & Remaining / Unchecked Items

- **Consecutive frame comparison (`v2` vs `phase1` vs `trench_flow`):**
  - *Assault (21–24 s):* Distinct squads advance with visible leg strides, arm swing, and staggered pace toward wire breaches instead of sliding as rigid blocks. Badges stay anchored cleanly with zero swap.
  - *Sector capture (41–43 s):* The 7-squad heap over `Timber Strongpoint` seen in `v2_cap_42` and `p1_cap_42` is gone. `Poilu` form an ordered column at the capture point, `Chasseurs Al` flank cleanly to the left, `Iron Hex` hold pinned inside the rear trench, and `Timber Strongpoint` text is unobstructed.
- **Minor visual polish item noticed in trailer:** In `flow_cap_43_01` and `flow_cap_43_04`, the trailer's centered `"CAPTURE A SECTOR"` overlay card slightly overlaps the in-game `"BREAKTHROUGH! Timber Strongpoint captured"` toast banner. This is only a trailer-title placement overlap in `build.js`, not a game UI issue.
- **Pre-existing exit warning:** Godot logs `WARNING: 2 ObjectDB instances were leaked at exit` on each filmed shot (unchanged from earlier trailer shoots).
- **Balance observation:** `france` vs `germany` Doctrine remained `0% / 100%` (matching Phase 1 baseline); `entente` vs `central` Doctrine won `5%` for Entente (1/20). Unit stat balance was intentionally left untouched per brief scope.
- **Not checked interactively:** The live `--watch` AI-vs-AI battle window opened and ran cleanly (`--quit-after 300`, exit 0), but full interactive human-controlled attacker and defender battles could not be played automatically in this environment and are left for manual user verification.

# Handoff: make trench movement fluid

For a new thread with no earlier context. Project: `C:\Over the Veil`, branch `visual-overhaul`, Godot 4.8 .NET (C#). Follow `AGENTS.md`.

## Goal

Infantry in trench battles should move like a polished real-time strategy game: squads flow around obstacles and each other, soldiers walk naturally, and nobody jitters, piles up or freezes in odd shapes. This is a movement pass. Do not add units, spells, UI or new art.

## Where things stand

A four-phase pass (`docs/prompts/trench_flow.md`, commits `af9d621` to `673b4dc`) is finished. Build is clean and 127 tests passed in its final report, `docs/trench_flow_results.md`.

Working, so build on it and do not rewrite it:

- Fixed 30 Hz simulation with smooth interpolation (`BattleClock`)
- Individual firing recoil, full ground shadows, stable unit badges
- Squads reserve separate spots, so the old seven-squad heap is gone (`SquadSlotPlanner`)
- Each soldier has his own position and walks with moving legs (`SoldierLocomotion`, `Assets/Shaders/soldier_anim.gdshaderinc`)
- Enemy squads keep lasting assignments (`AiSquadDirector`)

That report marks all 13 original problems "fixed". A later review of the footage and code found that several are only partly fixed. Trust the findings below over the report.

## What still looks wrong

Video: `C:\Game Screenshots\over_the_veil_trench_flow.mp4`

- **20-22 s:** the Poilu squad squeezes into a dense clump at a trench gap, with bodies and legs overlapping.
- **22-25 s:** two Templar squads bunch up at a trench and barely advance. Some men stand on the parapet while others are on the floor.
- **41-43 s:** the Poilu hold the captured sector in a long two-file column in the open, then shuffle into a loose ring.

## Causes found

"Measured" means run against the current code in a temporary test program. "Read" means found by reading the code and not measured.

| # | Problem | Evidence | Where |
|---|---|---|---|
| 1 | **Men in trenches twitch.** At 30 fps, garrisoned soldiers who should be still keep stepping and turning. | Measured: 97 degrees of turning per man per second, and 16% of samples moving faster than 0.25 m/s. At 60 fps turning almost stops, but men still drift 0.09 m/s. Men holding in the open are still at both rates. | `SoldierLocomotion.Step`: separation keeps pushing against tightly packed trench slots, the minimum arrival speed is high for the 4 cm stop zone, and men face their travel direction above 0.25 m/s. It also steps at the frame rate, not a fixed rate. |
| 2 | **Squads keep changing shape.** | Measured: 4.6 line/column switches per squad in a 45 s advance. 17% of holding time was spent in column. | `BattlePathfinder.IsInNarrowCorridor` checks only whether the squad centre is near any gap or small trench. There is no hysteresis, and it ignores whether the squad is travelling through it. |
| 3 | **Columns do not follow the route.** The column is a straight bar that rotates around the squad centre, so its ends swing sideways. | Measured: men fall up to 11 m from their places. Average is 0.41 m. | `FormationLayout.BuildColumn`, `SoldierLocomotion.UpdateLocalTargets` |
| 4 | **Squads stall.** | Measured: 313 squad-seconds standing still while ordered to move, about 17% of the test. Some may be reasonable waiting; separate that from deadlock. | `BattleSim.ComputeCrowdYieldFactor` can reduce speed to zero when footprints touch, and nothing then breaks the tie. |
| 5 | **Feet slide.** Stride timing follows distance, but leg swing does not match step length. | Calculated from the shader: each step moves the body 0.65 m, but the foot sweeps 0.31 m at 1 m/s, 0.79 m at 2.6 m/s and 1.04 m at 4.2 m/s. | `soldier_anim.gdshaderinc`, `StrideRadiansPerMeter` |
| 6 | **Gaps never close after casualties.** | Measured: after a 28-man squad lost 12 men, all nine front-rank places stayed empty. | `RegimentView.SyncAnimatedInfantry` ignores the result of `SyncAliveCount` and never asks for new places. |
| 7 | **Paths ignore trenches.** Routes handle pillboxes and wire gaps only, so squads cross trench walls anywhere. Routes are planned when an order is given and never again. Attack orders use a straight line. | Read | `BattlePathfinder.PlanPath`, `BattleSim.IssueAttack` |
| 8 | **Soldiers ignore walls.** Only the squad follows the route; each man walks straight to his place. | Read | `SoldierLocomotion.Step` |
| 9 | **Most of an assault stands outside the sector it is capturing.** | Measured on four maps: of seven squads sent to one sector, one was given a spot inside the 8.5 m capture radius. The next nearest was 10.4 m away. | `SquadSlotPlanner.ReserveSpot` |

Number 9 affects gameplay as well as looks, because only squads inside the radius count. The filmed Metz attack ended with 71 of 152 attackers alive, against 113 of 152 in the older trailer. Other changes may have contributed.

One test proves nothing: `Tests/Phase2MovementTests.cs` line 124 ends in `|| true`. Replace it with a real check.

## Suggested order

1. **Write failing tests first** for numbers 1, 2, 3, 4, 6 and 9, using fixed seeds. Measure soldiers at both 30 and 60 fps.
2. **Calm the soldiers (1, 5, 6).** Step soldier motion at a fixed rate and interpolate. Match the squad's velocity while moving, settle without a minimum speed, and turn to face the enemy once stopped. Tie leg swing to step length and speed. Close gaps after losses.
3. **Fix formations (2, 3).** Use a column only while actually travelling through a narrow place, and commit to it until the whole squad is through. Have men follow the leader's path like a snake, then spread back into line. Never hold ground in a column.
4. **Fix routes and crowding (4, 7, 8).** Give trenches proper crossing points with a visible climb in and out. Replan when a route is blocked. Queue at gaps in turn, with a rule that always lets one squad go first. Keep individual men out of walls.
5. **Fix sector spots (9).** Fit enough squads inside the capture radius to win it, and place the rest in useful support positions without overlap.
6. **Film and review,** then adjust.

Commit each step separately. Do not push.

## Rules

- Simulation code never uses `Godot.*`. Individual soldiers are visual only; combat and capture use squad positions.
- Put new logic in small files. Do not loosen existing tests to make them pass.
- `.claude/settings.json`, `.claude/settings.json.bak` and `.tmp.driveupload/` have unrelated uncommitted changes. Leave them out of commits.

## How to check it

```powershell
dotnet build --nologo -v q
dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q
.\Tools\Trailer\reshoot.ps1 -Shots conquest -OutFile "C:\Game Screenshots\over_the_veil_fluid.mp4"
```

Keep the earlier videos. Review consecutive frames at 20-26 s and 41-44 s, not single stills. Then play one battle attacking and one defending; nobody has done that since these changes.

Suggested targets:

- Settled soldiers do not move or turn, in trenches or in the open, at 30 and 60 fps.
- No line/column switching except when passing through a narrow place.
- Foot travel within about 10% of ground travel at walking and running speed.
- No squad stands still for more than a few seconds while its way is clear.
- Frame time no worse than the figures in `docs/trench_flow_results.md`, measured at the same resolution.

## Separate issue: balance

In AI-against-AI playtests, France attacking Germany lost all 10 standard battles and all 250 battles in the strategy matrix. Entente won 1 of 20 against Central. Fixing number 9 may help. Do not tune unit stats during this pass; rerun the playtests afterwards and report the result.

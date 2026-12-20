# Fluid trench battles: movement, flicker and enemy AI

You are working in `C:\Over the Veil` (Godot 4.8 .NET, C#, net10.0). Read `AGENTS.md` and the top of `docs/PROGRESS.md` first and follow their rules. Simulation classes stay free of `Godot.*`, and visuals stay procedural with no imported assets.

## Status: start at Phase 2

Phase 1 is finished and committed as `af9d621`. Do not redo, rewrite or revert it. Read its entry in `docs/PROGRESS.md`, then build on what it added: `BattleClock`, `SoldierMotionFeedback`, `BadgeStackSolver`, the block-based `UnitGroundShadowPool` and `Tests/Phase1StabilityTests.cs`. Later phases may extend these files where needed, but their behaviour and tests must keep working. If you find a Phase 1 bug, make the smallest fix and report it.

Phase 0 was only partly done. Before starting Phase 2, run the full playtest once on the current code and use it as the baseline for Phases 2-4. Label it "after Phase 1". For frame time, use the before and after figures already recorded in the Phase 1 entry, and repeat that same `conquest` measurement at the end.

If `docs/PROGRESS.md` shows that later phases are also complete, skip those too and continue from the first unfinished one.

## Goal

Make trench battles read like a polished real-time strategy game. Squads should advance as distinct formations, soldiers should walk as individuals, trenches should be manned along their real shape, and the enemy should look like it has a plan. Nothing should flicker, snap, slide or pile up.

This is a movement and behaviour pass. Do not add units, spells, UI features or new art styles.

## What is wrong now

This comes from `C:\Game Screenshots\over_the_veil_trailer_v2.mp4` and from reading the code. Confirm each cause before fixing it. If one turns out to be wrong, say so and fix the real cause.

On screen:

- **20-26 s, the assault:** squads slide forward as rigid blocks. One squad straddles a trench, with some men on the parapet and others on the floor.
- **40-44 s, sector capture:** seven squads stand inside each other in one heap. Unit badges swap places from frame to frame.

In the code:

| # | Symptom | Cause |
|---|---|---|
| 1 | Squads overlap | `BattleSim.ComputeSteeringForce` separates squads at 4.6 m or 3.5 m, but `FormationLayout.Build` makes a 28-man squad about 9 m wide and a 12-man squad about 6 m wide. |
| 2 | Everyone heads for one point | `BattleAi.UpdateAttackerAi` sends squads to the exact `objTarget.Position`. `SectorAssaultPlan` (the trailer's attacker) does the same. |
| 3 | Enemy squads change their minds | `BattleAi.Update` runs on every `BattleSim.Step`. Targets come from `targets[pushIdx++ % targets.Count]`, so when one squad skips its turn (digging, suppressed) every later squad can get a different sector. |
| 4 | Squads bounce in and out of craters | The attacker's "take cover" rule only applies while `CurrentCover == Open`. On reaching the crater it stops applying, and the squad is ordered out again while still suppressed. |
| 5 | Straight lines through obstacles | `MoveToward` has no path planning. Wire gaps and pillboxes only nudge the steering. |
| 6 | Men glide to trenches without walking | `SquadState.IsInTrench` becomes true when the order is given, not on arrival. `RegimentView.Sync` then forces `speedRatio` to 0, and separation is switched off. |
| 7 | Garrisons clip through trench walls | `BuildTrenchLine` is a straight line, but the trenches zigzag. |
| 8 | Whole formation swings like a plank | Soldiers are fixed offsets rotated with the squad, so a turn sweeps the outer men sideways. |
| 9 | Animation runs at the wrong speed on film | `RegimentView.Sync` uses `Time.GetTicksMsec()`. Under `--write-movie --fixed-fps 30` wall-clock time does not match film time. It also ignores pause and battle speed. `ObjectiveMarkers` and `ArtilleryController` use the same clock. |
| 10 | Whole squad jerks together when firing | One `_recoilTimer` and one `_flinchTimer` drive every man. Continuous fire keeps `FireFlashTimer` above 0, so the recoil restarts about every 0.2 s. |
| 11 | Ground shadows vanish | `UnitGroundShadowPool` holds 200 decals. The filmed Metz battle starts with 215 men. |
| 12 | Badges jump | `UnitBadgeOverlay._Draw` re-solves overlaps from scratch each frame, based on which badge is higher, so near-ties flip. |
| 13 | Legs never move | Soldiers are static MultiMesh bodies that only bob and lean. |

## How to work

Complete the missing baseline runs, Phases 2-4 and the final playtest in one run, in order. For this task, that replaces the project's "one phase per session" rule. Do not stop for review between phases.

Put new logic in small files instead of growing `BattleSim.cs` or `RegimentView.cs`.

At the end of every phase, run this checkpoint:

1. Build, run all tests (including the new ones for that phase), and run the headless smoke test.
2. Run the quick playtest below and compare it with the baseline.
3. Fix anything the phase broke before moving on. Every battle must finish, with no errors in the log.
4. Add a line to `docs/PROGRESS.md` and commit locally, so each phase can be reviewed or undone on its own. Commit only your own files. Do not push.

Stop early only if a checkpoint still fails after a real attempt to fix it, or if continuing would need a decision that changes the game's design. Commit nothing broken, and report where you stopped and why.

### Playtest commands

`<godot>` is the console executable listed in `AGENTS.md`. Build first. Reports are saved in `Playtests/` with a timestamp, so earlier ones are kept. Note which reports are the baseline.

Quick playtest (each checkpoint):

```powershell
& <godot> --headless --path . res://Scenes/Playtest.tscn -- --a=france --b=germany --sa=Doctrine --sb=Doctrine --runs=20 --seed=1916
```

Full playtest (baseline and final) is the quick playtest plus these two:

```powershell
& <godot> --headless --path . res://Scenes/Playtest.tscn -- --a=entente --b=central --sa=Doctrine --sb=Doctrine --runs=20 --seed=1916
& <godot> --headless --path . res://Scenes/Playtest.tscn -- --a=france --b=germany --matrix --runs=10 --seed=1916
```

`Doctrine` runs the shipping battle AI. These headless runs measure results and balance only. They cannot show flicker or soldier animation, so the final playtest also includes filmed battles.

### Phase 0: Baseline (partly done, see Status)

Run the full playtest before changing more code, and keep the reports. Use `over_the_veil_trailer_v2.mp4` as the "before" footage and `over_the_veil_trailer_phase1.mp4` as the "after Phase 1" footage.

### Phase 1: Stable time and no flicker (causes 9, 10, 11, 12) - DONE, do not redo

Kept for reference only:


- Drive battle visuals from the frame `delta` and the battle speed, not the wall clock. Soldiers freeze while paused.
- In `BattleScreen`, advance the sim in fixed ticks through an accumulator and interpolate squad position and facing between the last two ticks. Faster battle speeds run more ticks, not longer ones. Keep `BattleSim.Step` callable directly, because the tests, playtests and trailer shots use it.
- Give each soldier their own firing rhythm and flinch. Only a few men in a squad should recoil at any moment, and their timing should match the visible muzzle flashes.
- Size the shadow pool to the battle, and keep each soldier on the same shadow and the same MultiMesh index for the whole battle.
- Keep badge placement stable: remember each badge's offset, ease toward the new one, and only reorder badges when the difference is clear.

### Phase 2: Squads that keep their own ground (causes 1, 2, 5, 6)

- Give every squad a footprint (half-width and half-depth) taken from its actual formation slots. Use it for separation, so friendly footprints do not overlap once squads settle.
- Add a destination planner in pure C#. When several squads are sent to one place, it gives each its own spot across the objective's frontage, with later squads in a second line behind. A spot stays reserved until the squad gets a new order or dies. Use it for player group orders, the AI and `SectorAssaultPlan`. When the player gives one squad an exact destination, respect it.
- Add lightweight path planning around pillboxes, through wire gaps, and across trenches at sensible crossing points. Plan when an order is given or the route becomes blocked, not every tick. Smooth the route so squads follow curves.
- When a lane is crowded, the squad behind slows or waits. It must not push through or vibrate in place.
- Separate "ordered to garrison" from "has arrived in the trench". Check every use of `IsInTrench` and decide which meaning it needs. Squads walk, animate and avoid others until they arrive.

### Phase 3: Soldiers who move as individuals (causes 7, 8, 13)

- Add a pure C# per-soldier motion class. Each man has a world position, velocity and heading, and walks to his own slot with limited speed, acceleration and turn rate. Vary reaction time and pace slightly so the line ripples into motion.
- Keep soldiers from overlapping neighbours in their own or nearby squads, using a spatial grid instead of checking every pair.
- When the formation changes or turns, assign men to nearby slots so paths do not cross. When men die, survivors walk in to close gaps. Casualties should not always come from the rear rank.
- Let formations fit the situation: a loose line in the open, a narrow column through wire gaps and communication trenches, and men spread along the trench when garrisoned.
- Build garrison slots along the real trench centreline (`TrenchLines`), on the floor, facing the enemy. No man should stand in a wall or on the parapet after settling. Getting in and out should be a short climb, not a height snap.
- Animate legs and arms in the vertex shader with per-instance data. Match stride to the distance each man really covers so feet do not slide. Blend smoothly between idle, walk, run, crouch and aim. Keep the MultiMesh rendering.

Individual soldier positions are visual only. Combat, cover and capture continue to use squad state.

### Phase 4: An enemy that looks like it has a plan (causes 3, 4)

- Have the AI decide about twice per second of battle time, with squads staggered, instead of every tick. Urgent events such as a rout, a destroyed trench or a lost sector may trigger an immediate decision.
- Give each squad a lasting assignment: role, sector, reserved spot and the time it was given. Change it only when the assignment becomes impossible, the squad is in danger, or another option is clearly better. Use different thresholds for entering and leaving a state.
- **Attacking:** organise squads into assault, support and reserve groups. Support squads fire from cover while assault squads move, then they swap. Send enough squads to outnumber the defenders in a sector, normally no more than three, and hold the rest back or use them on a second sector. Start a wave together after the barrage or smoke.
- **Under fire:** a suppressed squad stays in its crater until suppression drops well below the level that sent it there, then rejoins its group.
- **Defending:** garrisons stay put and fire. One nearby reserve squad plugs a gap. Counter-attacks go in as a group with a clear end, then return to the trench. Damaged squads withdraw through communication trenches when one is available.
- The AI must follow the same rules as the player, with no hidden bonuses.

## Tests to add

Use fixed seeds and pure C#:

1. Seven squads ordered to one sector settle with no overlapping friendly footprints, and they stop moving.
2. A squad ordered across a pillbox and a wire belt reaches its goal without entering the pillbox, and uses a gap when one is reasonably close.
3. With no change in the battlefield, AI squads keep the same assignment for 10 s of battle time. One squad becoming suppressed does not change another squad's sector.
4. A suppressed squad enters a crater once and does not bounce.
5. Garrisoned soldiers settle inside the trench floor width along its zigzag.
6. No soldier exceeds his maximum speed in a tick, including when formations change or men die.
7. The same seed and orders give the same result.

Keep the existing tests passing. If a balance test fails because movement is now realistic, report the before and after numbers and tune values. Do not loosen the test just to make it pass.

## Final playtest

After Phase 4 passes its checkpoint:

1. **Simulation:** run the full playtest with the same commands and seed as the baseline. Compare win rates, battle length and losses.
2. **Performance:** repeat the baseline frame-time measurement with nothing else running. It should be no worse than before; report it if it is.
3. **Live battle:** open the real battle scene with both sides under AI command, using the playtest command with `--watch` and without `--headless`. Watch at least one battle to the end. Also play a battle with the player attacking and one with the player defending, so the enemy AI is seen in both roles. If you cannot control the game window, say so and leave those two for the user.
4. **Footage:** film everything in the new build:

   ```powershell
   .\Tools\Trailer\reshoot.ps1 -OutFile "C:\Game Screenshots\over_the_veil_trench_flow.mp4"
   ```

   Keep `over_the_veil_trailer_v2.mp4`. The edit refuses footage whose battle results contradict the trailer text. If that happens, adjust the scripted attack plan under normal game rules, never the check. Raw clips stay in `artifacts/trailer/raw`.
5. **Review:** extract consecutive frames from the assault and sector-capture moments, and look for overlap, sliding feet, snapping, flickering shadows or badges, and men inside trench walls. Compare them with the old trailer. Fix what you find, then repeat the affected checks.

## Done means

- `dotnet build --nologo -v q` has 0 errors, all tests pass, and the headless smoke test is clean.
- All four phases are committed separately, and the final playtest is complete.
- `docs/trench_flow_results.md` holds the final report:
  - the location of the new video
  - a before-and-after table covering win rates, battle length, losses and frame time
  - each of the 13 causes marked fixed, partly fixed or not fixed, with the evidence
  - anything that still looks wrong or was not checked

Do not call a visual problem fixed unless you have seen it fixed in footage.

Start with the missing baseline runs, then Phase 2, and continue through the final playtest.

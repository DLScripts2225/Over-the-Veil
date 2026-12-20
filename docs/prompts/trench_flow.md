# Fluid trench battles: movement, flicker and enemy AI

You are working in `C:\Over the Veil` (Godot 4.8 .NET, C#, net10.0). Read `AGENTS.md` and the top of `docs/PROGRESS.md` first and follow their rules. Simulation classes stay free of `Godot.*`, and visuals stay procedural with no imported assets.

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

Do one phase at a time. After each phase, build, run the tests, update `docs/PROGRESS.md`, commit, and stop for review. Put new logic in small files instead of growing `BattleSim.cs` or `RegimentView.cs`.

### Phase 1: Stable time and no flicker (causes 9, 10, 11, 12)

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

## Done means

- `dotnet build --nologo -v q` has 0 errors, all tests pass, and the headless smoke test is clean.
- AI-against-AI playtests (`Scenes/Playtest.tscn`) still finish, and win rates are reported before and after.
- Frame time in a battle of 200 or more soldiers is measured before and after on the same scene and settings. It should be no worse than before; report it if it is.
- For Phase 1 and later, film a battle with `Tools/Trailer/reshoot.ps1` (see its README) and check consecutive frames, not just stills. Compare the assault and sector-capture moments with the old trailer. Write to a new file and keep `over_the_veil_trailer_v2.mp4`.
- Your report says what changed, what you measured, and anything that still looks wrong. Do not call something fixed if you have not seen it in footage.

Start with Phase 1 only.

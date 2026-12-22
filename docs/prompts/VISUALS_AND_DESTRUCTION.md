# Better visuals and destruction: plan

Status: approved; steps 1 (ground), 2 (trench kit, visible trench damage) 3 (trees, woods cover) and 4 (cuttable wire) done 2026-12-22, plus the campaign map (ruined city models are baked as NAME_ruined, not shown yet), and 5 (buildings and pillboxes), and 6 (light, smoke and spells); next is the campaign carry-over below, then step 7. Written 2026-12-22 after all units got human or baked models.
Do one numbered step per conversation, in the order at the bottom.

## Can Blender and Mixamo make ground and building textures?
- **Blender: yes.** The method already used for uniforms and guns works for ground and buildings: model it in
  detail, bake colour, normal and roughness/occlusion onto a tileable texture or a simple mesh. It is free, offline and scripted.
- **Mixamo: no.** It only has human characters and movements.

## Where things stand (checked in the code)
| Thing | Looks | Rules today |
|---|---|---|
| Ground | Done: four baked tiles (mud, trampled, rubble, grass) blended by height, water fills the boot prints | - |
| Trenches | Coarse sandbags and flat boards | Have hidden `Integrity`; can be destroyed, but **nothing changes on screen**. Only shells near an *occupying* squad damage them |
| Craters | Decal and rim; at most 160, then the oldest go | Real cover (-50% shell damage) and slower movement |
| Trees | Done: baked stump and trunk, topple away from the blast | Woods give -15% rifle damage until shelled; still no obstacle |
| Pillboxes | Fair concrete | Solid obstacles; nobody can use them and nothing can damage them |
| Wire | Thick tubes | Routes go through fixed gaps; shells never cut it |

## Part A: visual quality
1. **Ground (largest gain).** Bake four tileable 2K sets in Blender: churned mud, trampled earth with boot and wheel
   marks, rubble, dead grass. Blend them by height and wetness in the terrain shader, with a second scale to hide tiling.
2. **Trench kit.** Bake sandbag, duckboard, revetment, ladder and dugout frame; swap them into the existing batches.
3. **Trees and wire.** Three to five shattered trees with bark, splinters and roots; thinner wire with barbs near the
   camera and a flat textured strip far away.
4. **Buildings.** Broken brick walls, a farm and a church stump, and pillboxes. Build each in 2-3 damage states now, so Part B can use them.
5. **Light and effects.** Lift the grey Central battle, stronger sun direction, layered smoke and dust, and a distinct
   look for each of the eight spells (on film they are all purple haze).

Limits: keep at least 60 fps at 1080p, and about 40 MB of new textures. Judge everything from the player's camera first.

## Part B: destruction
Principle: the pure C# simulation owns health and state; views only show it. Damage uses states
(intact, damaged, destroyed), not physics, so battles stay repeatable for balance tests.

1. **Show what the rules already do.** When a trench segment loses integrity: bags scatter, boards break, then the
   segment slumps. No balance change. Best value for the effort.
2. **Shared damage model.** `BattleSim.Destructibles`: position, size, health, state and a `StateChanged` event. Each
   shell damages everything in its blast. Starting values to tune: tree 1 hit, wire section 2, ruin wall 3,
   pillbox 6-8 heavy hits (field guns barely scratch concrete). Trenches keep today's values: 4 heavy or 10 light hits,
   more with forts.
3. **Trees.** Fall away from the blast, leaving a stump and a log. Standing woods give light cover (about -15% rifle
   damage), so shelling a wood removes it.
4. **Wire.** A cut section opens a route and forces a new path for nearby squads. This rewards preparing an attack with guns.
5. **Fortifications.** First let a squad garrison a pillbox (strong cover, wide field of fire); then cracked, breached and
   collapsed states, with casualties for the garrison. Collapsed ones become rubble: weaker cover, no longer an obstacle.
6. **Empty trenches** take damage too, and engineers or a halted squad can slowly repair a damaged segment.

Risks:
- **Balance.** Steps 3-6 make artillery stronger. Rerun the balance playtests (`--match-power=1`) after each and refit gun worths.
- **Routes.** Paths are planned around fixed pillboxes and wire gaps, so steps 4 and 5 need replanning; hardest part of the plan.
- **AI.** It must learn to shell wire and pillboxes before attacking, or only the player benefits.
- **Frame rate.** Falling pieces need a fixed pool; settled pieces go back into the batches.

## Recommended order
1. A1 ground
2. B1 visible trench damage, together with A2 trench kit
3. B2 and B3 damage model and trees, with the trees from A3
4. B4 wire
5. A4 buildings and B5 fortifications
6. A5 light, smoke and spells
7. B6 repair, only if playtests show that defenders need it

## Decided by the user (2026-12-22)
- Woods give light cover, and lose it when the trees are shelled.
- Battle damage carries over to the campaign map: a shelled city keeps a weaker fort. Do this after step 5 (needs a
  save field with a safe default, a repair cost or time, and a campaign balance run).

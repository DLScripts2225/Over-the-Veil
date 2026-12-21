# Trench battle balance: brief for Antigravity

Goal: evenly matched armies give close battles, and the attacker's military power and the defender's ground decide the rest. The player and the AI fight by the same rules.

The changes below are already written and tested, but in a scratch copy, not in this repo. The appendix holds them as one git patch. **Your job: apply the patch, upgrade the playtester so the numbers can be checked from the repo, fix auto-resolve, then verify.** Do not retune values unless a target is missed.

Read `AGENTS.md` first. You do not need `DESIGN.md`.

## Result

Attacker win rate at equal campaign power unless stated. "Before" is commit `5253ce2`. "After" was measured on random seeds that were not used for tuning.

| Situation | Target | Before | After |
|---|---|---|---|
| Plains, no fort | 45-50% | 45%* | 46% |
| Forest / river | 40-47% | 44-46% | 44% / 42% |
| Hills / mountain | 35-45% | 44-46% | 40% / 36% |
| Fort level 1 / 2 | 35-45% / 28-38% | 45% / 45% | 38% / 31% |
| Attacker 0.75x power | 25-38% | 43% | 27% |
| Attacker 1.25x / 1.5x power | 55-65% / 65-75% | 45% / 50% | 61% / 73% |
| Gap between Entente and Central attacking | 10 points or less | about 85 | 9 (41% / 50%) |
| Median battle length | 3-8 min | 72 s | 190 s |

\* The 45% average hid the real problem. Central attackers won about 86-88% and Entente attackers 1-3%, whatever the terrain, fort or army size.

How it was measured: seven army pairs (line infantry, mixed, combined arms, artillery-heavy, supernatural, small, large), scaled to equal `Regiment.Strength`, both factions attacking, a different map each battle. That is 1,400 battles for plains, 840 for each terrain and fort row, and 560 for each power row. The test harness matches Godot: on the old rules both gave Entente vs Central 5% wins, 141 s average and 55% / 85% strength left.

## What was wrong

| Finding | Evidence |
|---|---|
| **Dread Toll decided battles.** The AI cast its cheapest spell on repeat, and one cast took 32 morale plus 8 a second | With mirrored armies, adding only this spell moved Entente attackers from 45% to 7% and Central attackers from 62% to 97% |
| **Morale loss per man ignored squad size.** Every man lost cost 2.5 morale | A 28-man squad broke with 87% of its men alive, at about 19 s |
| **Terrain and forts did nothing** | 44-46% on every terrain, 45% at every fort level |
| **Extra power did little** | A 1.5x attacker still won only 50% |
| **Campaign power was priced wrong** | Against their price, Vickers, 75s and Mud-Dead fought about 1.5-1.7x better; Templars, Cuirassiers and Iron Hex about 0.65-0.75x |
| **Fear stacked** | The Golem drained 10 morale a second and Mud-Dead another 6, so a 95-morale squad fled in about 6-10 s |
| **Shells erased a trench in one hit** | How fast shells wreck trenches moved the artillery armies' attack wins from about 0% to 90% |
| **The Golem could not be targeted sensibly** | Artillery scored targets by number of men, so a one-model Golem or tank came last. A precedence bug broke Viridian Barrage targeting too |
| **Raise the Mud-Dead could grow a squad past its starting size** | `HealModels` capped at the full roster count, not at what the squad started with |

Checked and ruled out: trench cover multipliers (about 2 points either way), simulation step size, and squads idling because their target was out of range (about 3% of the time; fixed anyway).

Tried and rejected, so please don't add them:
- Mirroring the Entente trench zigzag. It fixes a 2 m head start but breaks two movement tests, and balance holds without it.
- Pulling garrisoned squads out for early counterattacks. It empties the trenches, and attackers win more.
- Extra melee damage from a trench. No measurable effect.

## Phase 1: apply the tested patch

1. Work on a new branch, `battle-balance`.
2. Extract the patch to a file outside the repo, check it, then apply it:

   ```powershell
   python -c "import re,os;t=open('docs/prompts/battle_balance.md',encoding='utf-8').read();p=re.search(r'<!-- patch -->\n~~~diff\n(.*?)~~~\n',t,re.S).group(1);open(os.path.join(os.environ['TEMP'],'balance.patch'),'w',encoding='utf-8',newline='\n').write(p)"
   ```
   ```powershell
   git apply --check --ignore-whitespace "$env:TEMP\balance.patch"
   ```
   ```powershell
   git apply --ignore-whitespace "$env:TEMP\balance.patch"
   ```
   If the check fails because the code has moved on, apply the changes by hand from the appendix. Do not skip hunks: the values were only tested together.
3. `dotnet build --nologo -v q` must give 0 errors, and `dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q` must pass 150 of 150.
4. Commit.

What the patch changes:

| Area | Change | Where |
|---|---|---|
| Morale | Loss shared by squad size: 60 morale if the whole squad died. Suppression drain 0.06 → 0.03 per point; suppression gain x0.6, halved again under a ward; open-ground recovery 1.5 → 2 | `BattleSim`, `BattleRulesConfig` |
| Fear | Only the worst fear in range counts. Golem 10 → 4, Mud-Dead 6 → 3, Dread 3.5 → 2 per second | `BattleSim` |
| Rally | "Attackers Broken" needs 15 s with nobody fighting. Guns alone no longer keep an attack alive | `CheckVictory` |
| Ground | Defenders behind their line (more than 8 m past the centre) take less and deal more: 0.15 per fort or entrenchment level, plus mountain 0.45, hills 0.25, river 0.20, forest 0.15 | `DefenseMult` |
| Trenches | `Integrity`: a heavy shell takes 0.25, a light one 0.10, less with forts. The Golem needs about 5 s to flatten one | `DamageTrench` |
| Sectors | Front 12 → 27 s, command 15 → 32 s. Tanks, the Golem and gun crews cannot take or hold a sector | `BattleRulesConfig`, `CanHoldGround` |
| Fire | A squad shoots the nearest enemy if its target is out of range. Halted squads turn to face their target | `UpdateCombat` |
| Spells | Dread Toll 32 + 8/s → 14 + 3/s; Viridian 160 + 28/s → 120 + 16/s; Raise the Mud-Dead 25% → 8% (double for Mud-Dead). The AI takes its spells in turn | `BattleSim`, `BattleAi` |
| AI, both roles | Uses high-explosive mortars on tanks, the Golem and stuck squads. Armoured infantry use trenches. Melee squads charge raiders near the line. Spare squads contest a sector while it is being taken | `AiSquadDirector` |
| Units | Templars 240 HP, 16 dps at 26 m, melee 26. Cuirassiers 290 HP, new carbine 12 dps at 24 m, melee 34. Iron Hex 270 HP, 18 dps at 23 m. Mud-Dead 95 HP, melee 14. Golem 1900 HP, melee 62. Field gun damage 85 → 120, radius 3.8 m. Skoda radius 6 m, 15 munitions a salvo | `UnitRoster`, `ArtillerySystem` |
| Power | `BattleWorth` multiplies `Regiment.Strength`, from a fit of 3,000 random battles | `Army.cs` |
| Odds card | Base defence bonus 1.08 → 1.02, exponent 1.35 → 3, matching measured win rates | `AutoResolve` |
| Tests | Five tests get new numbers or setup. No test was removed | `Tests/` |

None of these are AI-only bonuses. The AI changes are decisions a player can also make.

## Phase 2: playtester upgrade

Today the playtester only puts army A on the attack, on one map, with no forts, so it cannot see any of this. In `PlaytestRunner`, `PlaytestScreen` and `ArmyPresets`, with defaults that keep today's output:

- `--attacker=a|b|both` (default `a`). `both` runs each half and prints both rates and the average.
- `--maps=varied|fixed` (default `fixed`). `varied` sets `BattleSeed = seed * 1000 + run + 1`.
- `--terrain=plains|forest|river|hills|mountain`, `--fort=0..2`, `--munitions=N`.
- `--match-power=R`. Trim men one at a time from the squad that is closest to full strength until attacker power / defender power is R. Never trim one-model units.
- New presets for the seven pairs:

| Pair | Entente | Central |
|---|---|---|
| line | `fr_poilu*2,gb_tommy*2` | `de_infanterie*2,ah_landwehr*2` |
| mundane | `fr_poilu,gb_tommy,fr_chasseurs,gb_vickers,fr_canon75` | `de_infanterie,ah_landwehr,de_sturm,ah_bosniaks,de_minenwerfer` |
| combined | `fr_poilu*2,fr_templars,gb_markiv,fr_canon75` | `de_infanterie*2,de_ironhex,ah_golem,ah_skoda` |
| arty | `fr_poilu*2,gb_tommy,fr_canon75*2` | `de_infanterie*2,ah_landwehr,de_minenwerfer,ah_skoda` |
| super | `fr_templars,fr_cuirassiers,gb_mistwalkers,gb_sappers,fr_poilu` | `de_ironhex,de_alchemists,ah_muddead,ah_golem,de_infanterie` |
| small | `fr_poilu,fr_chasseurs` | `de_infanterie,de_sturm` |
| large | `fr_poilu*2,gb_tommy*2,fr_chasseurs,gb_vickers,fr_templars,fr_canon75` | `de_infanterie*2,ah_landwehr*2,de_sturm,ah_bosniaks,de_ironhex,de_minenwerfer` |

- `--suite=balance`: all seven pairs, both attackers, one table row per setting given. Report win rate, median length, win reasons and time of first rout.

Tests: the same seed gives the same result twice; `--match-power=1` lands within 3%; old arguments give the same report as before this phase. Commit.

## Phase 3: make auto-resolve keep the odds card's promise

**Not tested yet.** `AutoResolve.Resolve` compares two strengths with ±10% luck, so a 1.25x attacker on plains always wins while the card says about 65%.

Decide the winner with the same probability the card shows: `attackerWon = rng.NextDouble() < prob`, with one shared helper for `prob` used by both `EstimateOdds` and `Resolve`. Keep the loss formulas, but clamp `ratio` to at most 1 so an upset winner does not lose more than intended. Add a test that 2,000 seeded resolves land within 4 points of the card at power ratios 0.75, 1 and 1.5. Then run the campaign tests: AI armies choose fights from these odds, so confirm the campaign AI still attacks. Commit.

## Phase 4: verify

Run the suite with at least 40 battles per pair and attacker on plains, and 20 elsewhere, on a seed other than 1. Separate terrains can run as separate processes at the same time; never run them in threads, because `TerrainField` is static.

```powershell
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --headless --path . res://Scenes/Playtest.tscn -- --suite=balance --match-power=1 --attacker=both --maps=varied --terrain=plains --runs=40 --seed=77
```

Repeat for each terrain, for `--fort=1` and `--fort=2`, and for `--match-power=0.75`, `1.25` and `1.5`. Then do one `--watch` run and the headless smoke test.

**Stop and report, rather than retune, if** a row misses its target by more than 5 points, the faction gap is above 15, or a movement test fails. If a small correction is needed, change one value at a time in `BattleRulesConfig`:

- `SuppressionScale` lower → attackers win more
- `FrontSectorCaptureSeconds` higher → defenders win more, and battles last longer
- `FortBonusScale` / `TerrainBonusScale` → only forts / only terrain

Add one line to `docs/PROGRESS.md` with the measured table, then commit.

## Do not touch

Movement and pathfinding (`SquadMarch`, `BattlePathfinder`, `TrenchLines`, `SquadSpacing`), visuals, shaders, scenes, save format, recruitment costs, or the campaign AI beyond Phase 3.

## Known gaps

These were measured and are not solved:

- **Army type still matters more than intended.** At equal power on plains, attackers win 59-79% with supernatural or combined-arms armies, but only 10-35% with line, mixed or large ones. Worst cases: Entente mixed 10%, Central supernatural 79%.
- **The four preset armies are not even.** France vs Germany went from 0% to 71% on varied maps (85% on the fixed map) at 0.93x power. Entente vs Central is 8%, with Entente at 0.78x power. Use `--match-power=1` to judge balance.
- **A third to a half of battles fall outside 3-8 minutes.** 51% are inside it and 23% end in under 2 minutes.
- **Passive defence is weak.** The AI attacker wins 70-73% against a defender that never reacts, above the 65% cap. Against a reacting defender it wins 46%.
- **Power bites harder when it comes as extra regiments.** In random armies, about 1.2x power won 73% and 1.5x won 92%. The odds card sits between the two results.
- **Simulated players cannot judge fun.** A scripted human-style attacker won 30-33% against 46% for the AI attacker, so attacking may feel hard. A scripted human-style defender did as well as the AI.

## Manual check (about 20 minutes)

As attacker, with roughly equal armies on plains:
- [ ] You can cross No Man's Land with smoke and shelling without the first squad breaking in the opening 30 s.
- [ ] Losing feels like your plan failed, not like one spell decided it.
- [ ] A squad that breaks can rally and come back.
- [ ] Holding a sector for 27 s is tense rather than dull.

As defender:
- [ ] The AI's attack is a real threat, and moving a reserve in time can stop it.
- [ ] Hills or a fort clearly help you.
- [ ] Shelled trenches wear down over several hits.
- [ ] The Golem and tanks are frightening but can be killed with guns and mortars.

On the campaign map:
- [ ] The odds card roughly matches how your battles turn out.

## Appendix: tested patch

Applies to `5253ce2`. In a separate clone it built with 0 errors and passed 150 of 150 tests. A headless playtest and a short watched battle ran in Godot without errors.

<!-- patch -->
~~~diff
diff --git a/Scripts/Battle/AiSquadDirector.cs b/Scripts/Battle/AiSquadDirector.cs
index 834c3e3..d87d7ec 100644
--- a/Scripts/Battle/AiSquadDirector.cs
+++ b/Scripts/Battle/AiSquadDirector.cs
@@ -40,4 +40,5 @@ public sealed class AiSidePlanState
 {
     public bool WaveLaunched { get; set; }
+    public int NextSpellIndex { get; set; }
     public float NextRoleSwapAt { get; set; } = 18f;
     public readonly Dictionary<string, Alliance?> LastSectorOwners = new();
@@ -404,4 +405,6 @@ public static class AiSquadDirector
             }
 
+            if (hasSmokeScreen || s.SmokeMortarAmmo == 0) TryMortarBestTarget(sim, s, aiSide);
+
             // 3b. Anchor a stalled No Man's Land push with a hasty forward trench when charges remain.
             if (sim.HastyTrenchesAvailableToOrder > 0 && now >= 10f
@@ -513,6 +516,8 @@ public static class AiSquadDirector
 
         var lostSectors = sim.Objectives
-            .Where(o => o.Kind == ObjectiveKind.FrontSector && o.Controller != aiSide && o.Position.Z * defSign > 0f)
-            .OrderBy(o => o.DefendersInZone)
+            .Where(o => o.Position.Z * defSign > 0f && (o.Controller != aiSide
+                || (o.AttackersInZone > o.DefendersInZone && o.CaptureProgress > 0.1f)))
+            .OrderByDescending(o => o.Kind == ObjectiveKind.CommandTrench ? 1 : 0)
+            .ThenBy(o => o.DefendersInZone)
             .ToList();
 
@@ -529,6 +534,5 @@ public static class AiSquadDirector
 
                 var reserve = sim.Squads
-                    .Where(s => s.Side == aiSide && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery)
-                        && !s.Def.Has(UnitTrait.Armored) && !s.Def.Has(UnitTrait.ColossusTerror)
+                    .Where(s => s.Side == aiSide && s.IsCombatEffective && s.Def.CanGarrison && s.Def.HasRanged
                         && !s.HasGarrisonOrder
                         && plan.Assignments[s.Id].Role != AiSquadRole.Withdraw
@@ -554,8 +558,9 @@ public static class AiSquadDirector
         {
             var reclaim = lostSectors[0];
-            plan.ActiveCounterSectorId = reclaim.Id;
+            bool alreadyLost = reclaim.Controller != aiSide;
             var candidates = sim.Squads
                 .Where(s => s.Side == aiSide && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery)
                     && s.Id != plan.ActivePlugGapSquadId
+                    && (alreadyLost || !s.HasGarrisonOrder) // men in a trench stay there until the ground is actually lost
                     && s.Suppression < 45f
                     && s.TotalHp / MathF.Max(1f, s.Def.TotalHp) > 0.45f
@@ -565,4 +570,5 @@ public static class AiSquadDirector
                 .Take(2)
                 .ToList();
+            if (candidates.Count > 0) plan.ActiveCounterSectorId = reclaim.Id;
 
             foreach (var c in candidates)
@@ -582,5 +588,6 @@ public static class AiSquadDirector
         {
             var reclaimObj = FindObjective(sim, plan.ActiveCounterSectorId);
-            bool done = reclaimObj is null || reclaimObj.Controller == aiSide;
+            bool done = reclaimObj is null || (reclaimObj.Controller == aiSide && reclaimObj.AttackersInZone == 0)
+                || !plan.ActiveCounterSquadIds.Any(id => sim.GetSquad(id) is { IsCombatEffective: true });
             if (done)
             {
@@ -618,4 +625,6 @@ public static class AiSquadDirector
                 if (digger is not null)
                     sim.TryOrderSquadMortar(s.Id, SquadMortarKind.HighExplosive, digger.Position);
+                else
+                    TryMortarBestTarget(sim, s, aiSide);
             }
 
@@ -643,4 +652,19 @@ public static class AiSquadDirector
             }
 
+            // 3b. Close-combat troops cannot shoot from a parapet: they charge attackers who reach the line, then go back.
+            if (!s.Def.HasRanged)
+            {
+                var raider = sim.Squads
+                    .Where(e => e.Side != aiSide && e.IsCombatEffective && e.Position.Z * defSign > 4f && e.Position.DistanceTo(s.Position) <= 26f)
+                    .OrderBy(e => e.Position.DistanceTo(s.Position))
+                    .FirstOrDefault();
+                if (raider is not null)
+                {
+                    if (s.Order != OrderKind.Attack || s.TargetSquadId != raider.Id) sim.IssueAttack(s.Id, raider.Id);
+                    continue;
+                }
+                if (s.Order == OrderKind.Attack) s.Order = OrderKind.Hold;
+            }
+
             // 4. Garrisoned defenders (and PlugGap squads moving to trench) hold position and fire.
             if (s.HasGarrisonOrder)
@@ -681,5 +705,5 @@ public static class AiSquadDirector
 
             // 6. Ungarrisoned infantry take the nearest open friendly trench (front first, then Command).
-            if (s.Order == OrderKind.Hold && !s.Def.Has(UnitTrait.Armored) && !s.Def.Has(UnitTrait.ColossusTerror))
+            if (s.Order == OrderKind.Hold && s.Def.CanGarrison)
             {
                 if (AssignNearestOpenTrench(sim, s, aiSide))
@@ -762,4 +786,28 @@ public static class AiSquadDirector
     }
 
+    /// <summary>Lob high explosive at what rifles cannot deal with: tanks and the Golem first, then squads that are stuck or dug in. Never close to friends.</summary>
+    private static void TryMortarBestTarget(BattleSim sim, SquadState s, Alliance aiSide)
+    {
+        if (!s.HasFrontlineMortar || s.HeMortarAmmo <= 0 || s.MortarCooldown > 0f) return;
+        SquadState? best = null;
+        float bestScore = 0f;
+        foreach (var e in sim.Squads)
+        {
+            if (e.Side == aiSide || !e.IsCombatEffective) continue;
+            float d = s.Position.DistanceTo(e.Position);
+            if (d > BattleSim.FrontlineMortarRange - 2f || d < 8f) continue;
+            float score = e.Def.Armor >= 50 ? 3f : 0f;
+            if (e.CurrentSpeed < 0.6f || e.IsPinned) score += 1.5f;
+            if (e.CurrentCover == CoverState.Open) score += 0.5f;
+            if (score < 1.5f || score <= bestScore) continue;
+            Vec2 aim = e.Position + e.Velocity * 1.15f; // lead it by the flight time
+            if (sim.Squads.Any(f => f.Side == aiSide && f.IsCombatEffective && f.Position.DistanceTo(aim) < 7f)) continue;
+            best = e;
+            bestScore = score;
+        }
+        if (best is not null)
+            sim.TryOrderSquadMortar(s.Id, SquadMortarKind.HighExplosive, best.Position + best.Velocity * 1.15f);
+    }
+
     private static bool TryDefenderSeekCover(BattleSim sim, SquadState s, AiSquadAssignment a, Alliance aiSide)
     {
diff --git a/Scripts/Battle/ArtillerySystem.cs b/Scripts/Battle/ArtillerySystem.cs
index 32e52f7..8cffc8e 100644
--- a/Scripts/Battle/ArtillerySystem.cs
+++ b/Scripts/Battle/ArtillerySystem.cs
@@ -224,8 +224,8 @@ public sealed class ArtillerySystem
     {
         if (def.Id == "ah_skoda" || def.Has(UnitTrait.FortressBreaker))
-            return new("Heavy Howitzer", 115f, 18f, 6.2f, 6.5f, 22, 4, 4.8f, 165f, 52f, true);
+            return new("Heavy Howitzer", 115f, 18f, 6.2f, 6.5f, 15, 4, 6.0f, 165f, 52f, true);
         if (def.Id == "de_minenwerfer" || def.Has(UnitTrait.HighArcBombard))
             return new("Trench Mortar", 78f, 14f, 5.0f, 4.8f, 14, 4, 3.8f, 115f, 45f, true);
-        return new("Light Field Gun", 98f, 16f, 4.4f, 3.6f, 10, 5, 3.2f, 85f, 38f, false);
+        return new("Light Field Gun", 98f, 16f, 4.4f, 3.6f, 10, 5, 3.8f, 120f, 42f, false);
     }
 
@@ -536,6 +536,6 @@ public sealed class ArtillerySystem
             if (cover == CoverState.HastyTrench && directHit && p.Spec.Damage >= 40f && sq.IsInTrench)
                 sim.DestroyTrench(sq.GarrisonTrenchId);
-            else if (p.Spec.CanDestroyTrench && sq.IsInTrench && d < p.Spec.ExplosionRadius * 0.7f)
-                sim.DestroyTrench(sq.GarrisonTrenchId);
+            else if (sq.IsInTrench && d < p.Spec.ExplosionRadius * 0.7f)
+                sim.DamageTrench(sq.GarrisonTrenchId, p.Spec.CanDestroyTrench ? sim.Rules.HeavyShellTrenchDamage : sim.Rules.LightShellTrenchDamage);
         }
     }
diff --git a/Scripts/Battle/BattleAi.cs b/Scripts/Battle/BattleAi.cs
index 2b66623..469f06d 100644
--- a/Scripts/Battle/BattleAi.cs
+++ b/Scripts/Battle/BattleAi.cs
@@ -384,5 +384,5 @@ public static class BattleAi
             .OrderByDescending(e =>
             {
-                float bonus = e.AliveModels;
+                float bonus = MathF.Min(40f, e.TotalHp / 70f); // what a shell can kill, so tanks and the Golem count
                 if (prioritizeThreatenedObjectives)
                 {
@@ -448,7 +448,12 @@ public static class BattleAi
     public static void CastBestSpell(BattleSim sim, Alliance aiSide)
     {
-        foreach (var sp in SpellBook.ForAlliance(aiSide))
+        // Take the spells in turn, saving up for the next one instead of repeating the cheapest.
+        var spells = SpellBook.ForAlliance(aiSide);
+        var plan = sim.AiMemory.GetPlan(aiSide);
+        for (int turn = 0; turn < spells.Count; turn++)
         {
-            if (sim.Aether.Get(aiSide) < sp.AetherCost || sim.SpellCooldown(aiSide, sp.Id) > 0f) continue;
+            int spellIndex = (plan.NextSpellIndex + turn) % spells.Count;
+            var sp = spells[spellIndex];
+            if (sim.SpellCooldown(aiSide, sp.Id) > 0f) continue;
 
             SquadState? target = null;
@@ -465,5 +470,5 @@ public static class BattleAi
                 target = sim.Squads
                     .Where(s => s.Side != aiSide && s.IsCombatEffective)
-                    .OrderByDescending(s => s.Def.Armor >= 40 ? 25 : 0 + sim.Squads.Count(o => o.Side != aiSide && o.IsCombatEffective && o.Position.DistanceTo(s.Position) <= sp.Radius) * 10)
+                    .OrderByDescending(s => (s.Def.Armor >= 40 ? 25 : 0) + sim.Squads.Count(o => o.Side != aiSide && o.IsCombatEffective && o.Position.DistanceTo(s.Position) <= sp.Radius) * 10)
                     .FirstOrDefault();
             }
@@ -485,5 +490,5 @@ public static class BattleAi
             if (target is not null)
             {
-                sim.TryCastSpell(aiSide, sp.Id, target.Position);
+                if (sim.TryCastSpell(aiSide, sp.Id, target.Position)) plan.NextSpellIndex = spellIndex + 1;
                 break;
             }
diff --git a/Scripts/Battle/BattleModels.cs b/Scripts/Battle/BattleModels.cs
index 9cd124c..ae2f98b 100644
--- a/Scripts/Battle/BattleModels.cs
+++ b/Scripts/Battle/BattleModels.cs
@@ -60,4 +60,6 @@ public sealed class TrenchSegment
     public string? OccupantSquadId { get; set; }
     public bool IsDestroyed { get; set; }
+    /// <summary>1 = sound, 0 = blown in. Shells wear a trench down instead of erasing it in one hit.</summary>
+    public float Integrity { get; set; } = 1f;
 
     public TrenchSegment(string id, Alliance side, Vec2 center, float halfWidth = 6.5f, bool isHasty = false)
@@ -134,4 +136,5 @@ public sealed class SquadState
     public Vec2? HoldFacing { get; set; }
 
+    public int StartingModels { get; }
     public int AliveModels { get; set; }
     public float CurrentModelHp { get; set; }
@@ -178,4 +181,5 @@ public sealed class SquadState
         Def = def;
         AliveModels = Math.Clamp(models, 0, def.ModelCount);
+        StartingModels = Math.Max(1, AliveModels);
         CurrentModelHp = def.HpPerModel;
         Morale = def.IsUnbreakable ? 100f : def.Morale;
@@ -225,5 +229,5 @@ public sealed class SquadState
     {
         if (count <= 0) return;
-        AliveModels = Math.Min(Def.ModelCount, AliveModels + count);
+        AliveModels = Math.Max(AliveModels, Math.Min(StartingModels, AliveModels + count));
         if (AliveModels > 0 && CurrentModelHp <= 0f) CurrentModelHp = Def.HpPerModel;
     }
diff --git a/Scripts/Battle/BattleSim.cs b/Scripts/Battle/BattleSim.cs
index f4dd8f1..dbe852d 100644
--- a/Scripts/Battle/BattleSim.cs
+++ b/Scripts/Battle/BattleSim.cs
@@ -188,5 +188,5 @@ public sealed class BattleSim
         if (modelsLost <= 0 || sq.Def.IsUnbreakable || sq.IsRouted) return;
         float mult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
-        sq.Morale = Math.Max(0f, sq.Morale - modelsLost * 2.5f * mult);
+        sq.Morale = Math.Max(0f, sq.Morale - Rules.CasualtyMoraleShock * modelsLost / sq.StartingModels * mult);
         if (sq.Morale <= 0f)
         {
@@ -361,5 +361,5 @@ public sealed class BattleSim
                 var spec = specs[i];
                 var def = UnitRoster.Get(spec.UnitId);
-                bool canGarrison = !def.Has(UnitTrait.Artillery) && !def.Has(UnitTrait.Armored) && !def.Has(UnitTrait.ColossusTerror);
+                bool canGarrison = def.CanGarrison;
                 SquadState sq;
                 if (canGarrison && trenchIdx < orderedTrenches.Count)
@@ -710,4 +710,14 @@ public sealed class BattleSim
     }
 
+    /// <summary>Shell damage to a trench; forts and entrenchment make it hold longer.</summary>
+    public void DamageTrench(string? trenchId, float amount)
+    {
+        var tr = Trenches.FirstOrDefault(x => x.Id == trenchId);
+        if (tr is null || tr.IsDestroyed) return;
+        int works = tr.Side == Setup.DefenderAlliance ? Setup.DefenderFortLevel + (Setup.DefenderEntrenched ? 1 : 0) : 0;
+        tr.Integrity -= amount / (1f + 0.5f * works);
+        if (tr.Integrity <= 0f) DestroyTrench(trenchId);
+    }
+
     public void DestroyTrench(string? trenchId)
     {
@@ -873,5 +883,5 @@ public sealed class BattleSim
                     break;
                 case "de_viridian_barrage" when !ally && sq.IsAlive:
-                    int vLost = sq.ApplyDamage(160f);
+                    int vLost = sq.ApplyDamage(Rules.ViridianBurst);
                     OnModelsLost(sq, vLost);
                     sq.CorrodedTimer = Math.Max(sq.CorrodedTimer, zone.Remaining);
@@ -883,10 +893,10 @@ public sealed class BattleSim
                 case "ah_raise_muddead" when ally && sq.IsAlive:
                     sq.HealModels(sq.Def.Has(UnitTrait.DreadUndying)
-                        ? Math.Max(4, sq.Def.ModelCount / 2)
-                        : Math.Max(2, sq.Def.ModelCount / 4));
+                        ? Math.Max(2, (int)(sq.Def.ModelCount * Rules.RaiseDeadFraction * 2f))
+                        : Math.Max(1, (int)(sq.Def.ModelCount * Rules.RaiseDeadFraction)));
                     break;
                 case "ah_dread_toll" when !ally && sq.IsCombatEffective && !sq.Def.IsUnbreakable:
                     float drainMult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
-                    sq.Morale = Math.Max(0f, sq.Morale - 32f * drainMult);
+                    sq.Morale = Math.Max(0f, sq.Morale - Rules.DreadTollBurst * drainMult);
                     if (sq.Morale <= 0f) { sq.IsRouted = true; LeaveTrench(sq); }
                     break;
@@ -969,5 +979,5 @@ public sealed class BattleSim
         UpdateMoraleAndSuppression(dt);
         UpdateObjectives(dt);
-        CheckVictory();
+        CheckVictory(dt);
     }
 
@@ -1010,5 +1020,5 @@ public sealed class BattleSim
                 {
                     case "de_viridian_barrage" when !ally:
-                        int lost = sq.ApplyDamage(28f * dt);
+                        int lost = sq.ApplyDamage(Rules.ViridianDps * dt);
                         OnModelsLost(sq, lost);
                         sq.CorrodedTimer = Math.Max(sq.CorrodedTimer, 2f);
@@ -1026,5 +1036,5 @@ public sealed class BattleSim
                     case "ah_dread_toll" when !ally && sq.IsCombatEffective && !sq.Def.IsUnbreakable:
                         float drainMult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
-                        sq.Morale = Math.Max(0f, sq.Morale - 8f * drainMult * dt);
+                        sq.Morale = Math.Max(0f, sq.Morale - Rules.DreadTollDrain * drainMult * dt);
                         if (sq.Morale <= 0f) { sq.IsRouted = true; LeaveTrench(sq); }
                         break;
@@ -1316,4 +1326,18 @@ public sealed class BattleSim
     }
 
+    /// <summary>Ground and forts worth fighting for: garrisoned defenders take less and deal more, by the same terrain and fort values the campaign odds use.</summary>
+    private float DefenseMult(SquadState atk, SquadState target)
+    {
+        float k = 1f + DefenseBonus;
+        if (target.Side == Setup.DefenderAlliance && target.Position.Z * DefenderSign > 8f) return 1f / k;
+        if (atk.Side == Setup.DefenderAlliance && atk.Position.Z * DefenderSign > 8f) return k;
+        return 1f;
+    }
+    private float DefenderSign => Setup.DefenderAlliance == Alliance.Entente ? -1f : 1f;
+    private float DefenseBonus => Rules.FortBonusScale * 0.12f * (Setup.DefenderFortLevel + (Setup.DefenderEntrenched ? 1 : 0))
+        + Rules.TerrainBonusScale * (Setup.TerrainType switch { "mountain" => 0.18f, "hills" => 0.10f, "river" => 0.08f, "forest" => 0.06f, _ => 0f });
+
+    private float _attackersBrokenFor;
+
     private void UpdateCombat(float dt)
     {
@@ -1322,7 +1346,13 @@ public sealed class BattleSim
             if (!atk.IsCombatEffective) continue;
             var target = (atk.TargetSquadId is not null ? GetSquad(atk.TargetSquadId) : null) ?? FindNearestEnemy(atk);
+            if (target is not null && atk.Def.HasRanged && !atk.Def.Has(UnitTrait.Artillery)
+                && (!target.IsAlive || atk.Position.DistanceTo(target.Position) > atk.Def.Range))
+                target = FindNearestEnemy(atk);
             if (target is null || !target.IsAlive) continue;
 
             float dist = atk.Position.DistanceTo(target.Position);
+            // Men halted or in a trench turn to face whoever they are fighting, so a flank shot means a second enemy, not a stale facing.
+            if (atk.IsStationary && dist <= MathF.Max(atk.Def.Range, 12f))
+                TurnToward(atk, (target.Position - atk.Position).Normalized(), dt * Rules.GarrisonTurnRate / 4.5f);
             float scale = (float)atk.AliveModels / atk.Def.ModelCount;
             float supPenalty = atk.HexSurgeTimer > 0f ? 1f : 1f - 0.5f * (atk.Suppression / 100f);
@@ -1362,5 +1392,5 @@ public sealed class BattleSim
                 float chargeMult = atk.Stance == UnitStance.Charge ? 1.30f : 1f;
                 float colossusMult = (atk.Def.Has(UnitTrait.ColossusTerror) && target.Def.Has(UnitTrait.Armored)) ? 1.60f : 1f;
-                if (atk.Def.Has(UnitTrait.ColossusTerror) && target.IsInTrench) DestroyTrench(target.GarrisonTrenchId);
+                if (atk.Def.Has(UnitTrait.ColossusTerror) && target.IsInTrench) DamageTrench(target.GarrisonTrenchId, dt / 5f); // about five seconds to flatten one
 
                 float parapetMult = target.CurrentCover switch
@@ -1370,5 +1400,5 @@ public sealed class BattleSim
                     _ => 1f,
                 };
-                float meleeDps = atk.Def.MeleeDps * scale * supPenalty * wardMult * elanMult * chargeMult * colossusMult * flankDmgMult * parapetMult;
+                float meleeDps = DefenseMult(atk, target) * atk.Def.MeleeDps * scale * supPenalty * wardMult * elanMult * chargeMult * colossusMult * flankDmgMult * parapetMult;
                 int lost = target.ApplyDamage(meleeDps * dt);
                 OnModelsLost(target, lost);
@@ -1422,5 +1452,5 @@ public sealed class BattleSim
                 float bracedFireMult = bracedInTrench ? 1.15f : 1f;
                 float moveFireMult = (!atk.IsStationary && !atk.Def.Has(UnitTrait.Armored)) ? 0.72f : 1f;
-                float dps = atk.Def.RangedDps * scale * supPenalty * armorMult * coverMult * wardMult * concealMult * smokeMult * bombardMult * rapidMult * madMinuteMult * volleyMult * bracedFireMult * moveFireMult * flankDmgMult * blindMult;
+                float dps = DefenseMult(atk, target) * atk.Def.RangedDps * scale * supPenalty * armorMult * coverMult * wardMult * concealMult * smokeMult * bombardMult * rapidMult * madMinuteMult * volleyMult * bracedFireMult * moveFireMult * flankDmgMult * blindMult;
                 int lost = target.ApplyDamage(dps * dt);
                 OnModelsLost(target, lost);
@@ -1482,7 +1512,9 @@ public sealed class BattleSim
                 {
                     float supGain = atk.Def.Has(UnitTrait.HeavySuppression) || atk.Def.Has(UnitTrait.Artillery) ? 28f : 14f;
+                    supGain *= Rules.SuppressionScale;
                     if (atk.Def.Has(UnitTrait.RapidFire)) supGain *= 1.5f;
                     if (bracedInTrench) supGain *= 1.25f;
                     if (defenderInSmoke) supGain *= 0.25f;
+                    if (target.AegisTimer > 0f || hasAegisAura) supGain *= Rules.WardSuppressionMult;
                     float targetSupMult = target.CurrentCover switch
                     {
@@ -1544,5 +1576,6 @@ public sealed class BattleSim
             }
 
-            float drain = s.Suppression * 0.06f;
+            float drain = s.Suppression * Rules.SuppressionMoraleDrain;
+            float fear = 0f; // the worst thing in sight, not the sum of them
             foreach (var enemy in Squads)
             {
@@ -1552,13 +1585,14 @@ public sealed class BattleSim
                 if (d < auraRange)
                 {
-                    if (enemy.Def.Has(UnitTrait.ColossusTerror)) drain += 10f;
-                    else if (enemy.Def.Has(UnitTrait.Terror)) drain += 6f;
-                    else if (enemy.Def.Has(UnitTrait.DreadUndying)) drain += 6f;
-                    else if (enemy.Def.Has(UnitTrait.Dread)) drain += 3.5f;
+                    float f = enemy.Def.Has(UnitTrait.ColossusTerror) ? Rules.ColossusFear
+                        : enemy.Def.Has(UnitTrait.Terror) || enemy.Def.Has(UnitTrait.DreadUndying) ? Rules.UndyingFear
+                        : enemy.Def.Has(UnitTrait.Dread) ? Rules.DreadFear : 0f;
+                    fear = MathF.Max(fear, f);
                 }
             }
+            drain += fear;
             if (s.Def.Has(UnitTrait.FierceResolve)) drain *= 0.65f;
 
-            float recovery = s.IsInTrench ? 3.5f : 1.5f;
+            float recovery = s.IsInTrench ? 3.5f : Rules.OpenMoraleRecovery;
             s.Morale = Math.Clamp(s.Morale + (recovery - drain) * dt, 0f, s.Def.Morale);
             if (s.Morale <= 0f)
@@ -1584,5 +1618,5 @@ public sealed class BattleSim
             {
                 var s = Squads[j];
-                if (!s.IsCombatEffective) continue;
+                if (!s.IsCombatEffective || !s.Def.CanHoldGround) continue;
                 float odx = s.Position.X - obj.Position.X;
                 float odz = s.Position.Z - obj.Position.Z;
@@ -1659,5 +1693,5 @@ public sealed class BattleSim
     }
 
-    private void CheckVictory()
+    private void CheckVictory(float dt)
     {
         bool cmdCaptured = false;
@@ -1695,5 +1729,5 @@ public sealed class BattleSim
             if (!s.IsCombatEffective) continue;
             if (s.Side == Setup.DefenderAlliance) defAlive = true;
-            else if (s.Side == Setup.AttackerAlliance) atkAlive = true;
+            else if (s.Side == Setup.AttackerAlliance && !s.Def.Has(UnitTrait.Artillery)) atkAlive = true;
             if (defAlive && atkAlive) break;
         }
@@ -1716,5 +1750,6 @@ public sealed class BattleSim
         }
 
-        if (!atkAlive)
+        _attackersBrokenFor = atkAlive ? 0f : _attackersBrokenFor + dt;
+        if (!atkAlive && _attackersBrokenFor >= Rules.RallyGraceSeconds)
         {
             IsFinished = true;
diff --git a/Scripts/Campaign/Army.cs b/Scripts/Campaign/Army.cs
index 94670cb..cbd7e22 100644
--- a/Scripts/Campaign/Army.cs
+++ b/Scripts/Campaign/Army.cs
@@ -16,4 +16,13 @@ public sealed class Regiment
     }
 
+    /// <summary>How much each unit is really worth in a trench battle against its raw stats, from playtests.</summary>
+    private static readonly Dictionary<string, float> BattleWorth = new()
+    {
+        ["fr_poilu"] = 0.95f, ["fr_chasseurs"] = 1.12f, ["fr_canon75"] = 1.50f, ["fr_templars"] = 0.68f, ["fr_cuirassiers"] = 0.66f,
+        ["gb_tommy"] = 1.00f, ["gb_vickers"] = 1.70f, ["gb_markiv"] = 0.92f, ["gb_mistwalkers"] = 0.74f, ["gb_sappers"] = 1.12f,
+        ["de_infanterie"] = 1.12f, ["de_sturm"] = 1.02f, ["de_minenwerfer"] = 0.45f, ["de_ironhex"] = 0.75f, ["de_alchemists"] = 1.40f,
+        ["ah_landwehr"] = 1.24f, ["ah_bosniaks"] = 1.22f, ["ah_skoda"] = 1.05f, ["ah_muddead"] = 1.60f, ["ah_golem"] = 1.30f,
+    };
+
     /// <summary>Approximate combat rating for AI and Auto-Resolve.</summary>
     public float Strength
@@ -27,5 +36,5 @@ public sealed class Regiment
             float durability = d.TotalHp * 0.04f * (1f + d.Armor / 140f);
             float supernatural = d.IsSupernatural ? 1.15f : 1f;
-            return (offense + durability) * ratio * supernatural;
+            return (offense + durability) * ratio * supernatural * BattleWorth.GetValueOrDefault(UnitId, 1f);
         }
     }
diff --git a/Scripts/Campaign/AutoResolve.cs b/Scripts/Campaign/AutoResolve.cs
index 7f0bcdd..f66aa68 100644
--- a/Scripts/Campaign/AutoResolve.cs
+++ b/Scripts/Campaign/AutoResolve.cs
@@ -48,5 +48,5 @@ public static class AutoResolve
         };
         int effectiveFort = defenderFortLevel + (defenderEntrenched ? 1 : 0);
-        float defBonus = 1.08f + effectiveFort * 0.12f + terrainMult;
+        float defBonus = 1.02f + effectiveFort * 0.12f + terrainMult;
         float atkPower = Math.Max(1f, attacker.TotalStrength) * atkMunMult * atkFatigueMult;
         float defPower = Math.Max(1f, defender.TotalStrength) * defMunMult * defFatigueMult * defBonus;
@@ -63,5 +63,5 @@ public static class AutoResolve
         var (atkPower, defPower) = ComputePowers(attacker, defender, defenderFortLevel, terrain, defenderEntrenched);
         float ratio = atkPower / Math.Max(1f, defPower);
-        float pow = MathF.Pow(ratio, 1.35f);
+        float pow = MathF.Pow(ratio, 3f);
         float prob = pow / (1f + pow);
         int pct = Math.Clamp((int)MathF.Round(prob * 100f), 5, 95);
diff --git a/Scripts/Core/BattleHandoff.cs b/Scripts/Core/BattleHandoff.cs
index cf3bf46..d9454ae 100644
--- a/Scripts/Core/BattleHandoff.cs
+++ b/Scripts/Core/BattleHandoff.cs
@@ -8,6 +8,6 @@ public sealed record BattleRegimentSpec(string UnitId, int ModelCount, float Ave
 /// <summary>Tunable rules for asymmetric Attacker vs. Defender trench battles.</summary>
 public sealed record BattleRulesConfig(
-    float FrontSectorCaptureSeconds = 12f,
-    float CommandTrenchCaptureSeconds = 15f,
+    float FrontSectorCaptureSeconds = 27f,
+    float CommandTrenchCaptureSeconds = 32f,
     float CaptureZoneRadius = 8.5f,
     float BreakthroughRefundRatio = 0.15f,
@@ -21,5 +21,27 @@ public sealed record BattleRulesConfig(
     float HastyTrenchRifleDamageMult = 0.50f,
     float HastyTrenchArtilleryDamageMult = 0.80f,
-    float HastyTrenchArtillerySuppressionMult = 0.85f);
+    float HastyTrenchArtillerySuppressionMult = 0.85f,
+    // Morale and suppression
+    float CasualtyMoraleShock = 60f,          // morale lost if the whole squad died, shared out per man
+    float SuppressionMoraleDrain = 0.03f,
+    float SuppressionScale = 0.6f,
+    float WardSuppressionMult = 0.5f,
+    float OpenMoraleRecovery = 2f,
+    float RallyGraceSeconds = 15f,
+    float ColossusFear = 4f,
+    float UndyingFear = 3f,
+    float DreadFear = 2f,
+    // Ground
+    float FortBonusScale = 1.25f,
+    float TerrainBonusScale = 2.5f,
+    float HeavyShellTrenchDamage = 0.25f,
+    float LightShellTrenchDamage = 0.10f,
+    float GarrisonTurnRate = 0.8f,
+    // Spells
+    float DreadTollBurst = 14f,
+    float DreadTollDrain = 3f,
+    float ViridianBurst = 120f,
+    float ViridianDps = 16f,
+    float RaiseDeadFraction = 0.08f);
 
 public sealed record BattleSetup(
diff --git a/Scripts/Core/UnitDefinition.cs b/Scripts/Core/UnitDefinition.cs
index d505490..78e3736 100644
--- a/Scripts/Core/UnitDefinition.cs
+++ b/Scripts/Core/UnitDefinition.cs
@@ -22,4 +22,8 @@ public sealed record UnitDefinition(
     public Alliance Alliance => NationInfo.AllianceOf(Nation);
     public bool HasRanged => Range > 0f && RangedDps > 0f;
+    /// <summary>Anything on two feet (or a horse it can leave) fits in a trench; guns, tanks and the Golem do not.</summary>
+    public bool CanGarrison => !Has(UnitTrait.Artillery) && !Has(UnitTrait.ColossusTerror) && !(Has(UnitTrait.Armored) && ModelCount == 1);
+    /// <summary>Tanks, the Golem and gun crews break a line open; it takes troops on foot or horse to hold it.</summary>
+    public bool CanHoldGround => !Has(UnitTrait.Artillery) && ModelCount > 1;
     public bool IsUnbreakable => Has(UnitTrait.Unbreakable);
     public float TotalHp => ModelCount * HpPerModel;
diff --git a/Scripts/Core/UnitRoster.cs b/Scripts/Core/UnitRoster.cs
index 6d142f9..c90530d 100644
--- a/Scripts/Core/UnitRoster.cs
+++ b/Scripts/Core/UnitRoster.cs
@@ -14,6 +14,6 @@ public static class UnitRoster
         new("fr_chasseurs", Nation.France, "Chasseurs Alpins", false, 20, 105, 10, 15, 32, 10, 80, 5.2f, 140, 0, LightFoot, "fr_beret"),
         new("fr_canon75", Nation.France, "Canon de 75mm", false, 4, 90, 5, 45, 75, 4, 65, 2.0f, 200, 0, RapidFire | Artillery | ArmorPiercing, "fr_fieldgun"),
-        new("fr_templars", Nation.France, "Templars of the Marne", true, 12, 220, 65, 8, 14, 24, 95, 3.8f, 180, 35, AegisAura | Armored, "fr_templar"),
-        new("fr_cuirassiers", Nation.France, "Radiant Cuirassiers", true, 10, 240, 50, 0, 0, 32, 90, 6.5f, 220, 45, BlindingCharge | Cavalry, "fr_cuirassier"),
+        new("fr_templars", Nation.France, "Templars of the Marne", true, 12, 240, 65, 16, 26, 26, 95, 3.8f, 180, 35, AegisAura | Armored, "fr_templar"),
+        new("fr_cuirassiers", Nation.France, "Radiant Cuirassiers", true, 10, 290, 50, 12, 24, 34, 90, 6.5f, 220, 45, BlindingCharge | Cavalry, "fr_cuirassier"),
 
         // ---- Britain ----
@@ -28,5 +28,5 @@ public static class UnitRoster
         new("de_sturm", Nation.Germany, "Sturmtruppen", false, 18, 135, 25, 22, 18, 22, 88, 5.0f, 175, 0, TrenchRaiders, "de_sturm"),
         new("de_minenwerfer", Nation.Germany, "Minenwerfer Crew", false, 5, 90, 5, 50, 55, 4, 65, 2.2f, 185, 0, HighArcBombard | Indirect | Artillery | ArmorPiercing, "de_mortar"),
-        new("de_ironhex", Nation.Germany, "Iron Hex Squads", true, 12, 260, 62, 16, 20, 28, 95, 3.6f, 210, 40, RunicPlate | WireCrusher | Armored, "de_ironhex"),
+        new("de_ironhex", Nation.Germany, "Iron Hex Squads", true, 12, 270, 62, 18, 23, 28, 95, 3.6f, 210, 40, RunicPlate | WireCrusher | Armored, "de_ironhex"),
         new("de_alchemists", Nation.Germany, "Blight Alchemists", true, 10, 125, 25, 24, 26, 9, 78, 4.0f, 180, 35, ViridianHazard | ArmorPiercing, "de_alchemist"),
 
@@ -35,6 +35,6 @@ public static class UnitRoster
         new("ah_bosniaks", Nation.AustriaHungary, "Bosniak Assault Bn.", false, 20, 125, 15, 12, 22, 23, 85, 4.8f, 150, 0, FierceResolve, "ah_fez"),
         new("ah_skoda", Nation.AustriaHungary, "Skoda 305mm Mortar", false, 4, 110, 10, 85, 85, 3, 65, 1.5f, 260, 0, FortressBreaker | Indirect | Artillery | ArmorPiercing, "ah_siegemortar"),
-        new("ah_muddead", Nation.AustriaHungary, "Mud-Dead Revenants", true, 24, 115, 15, 0, 0, 16, U, 3.7f, 120, 25, DreadUndying | Unbreakable | Dread, "ah_revenant"),
-        new("ah_golem", Nation.AustriaHungary, "Prague Golem", true, 1, 2200, 80, 0, 0, 75, U, 2.6f, 280, 60, ColossusTerror | Unbreakable | Terror | WireCrusher | Armored, "ah_golem"),
+        new("ah_muddead", Nation.AustriaHungary, "Mud-Dead Revenants", true, 24, 95, 15, 0, 0, 14, U, 3.7f, 120, 25, DreadUndying | Unbreakable | Dread, "ah_revenant"),
+        new("ah_golem", Nation.AustriaHungary, "Prague Golem", true, 1, 1900, 80, 0, 0, 62, U, 2.6f, 280, 60, ColossusTerror | Unbreakable | Terror | WireCrusher | Armored, "ah_golem"),
     };
 
diff --git a/Tests/AsymmetricBattleTests.cs b/Tests/AsymmetricBattleTests.cs
index cf410d8..a430582 100644
--- a/Tests/AsymmetricBattleTests.cs
+++ b/Tests/AsymmetricBattleTests.cs
@@ -118,5 +118,5 @@ public sealed class AsymmetricBattleTests
         var atk = sim.Squads.First(s => s.Side == sim.Setup.AttackerAlliance && !s.Def.Has(UnitTrait.Artillery));
         var def = sim.Squads.First(s => s.Side == sim.Setup.DefenderAlliance && !s.Def.Has(UnitTrait.Artillery));
-        foreach (var s in sim.Squads) { s.Position = new Vec2(-45f, s.Side == Alliance.Entente ? -38f : 38f); s.GarrisonTrenchId = null; s.Order = OrderKind.Hold; }
+        foreach (var s in sim.Squads) { s.Position = new Vec2(-45f, s.Side == Alliance.Entente ? -38f : 38f); s.GarrisonTrenchId = null; s.Order = OrderKind.Hold; s.Stance = UnitStance.HoldFire; }
 
         // Drain 30% of attacker momentum via casualties
@@ -259,4 +259,5 @@ public sealed class AsymmetricBattleTests
         sim.Step(0.1f);
         Assert.Equal(0f, atkSq.FireFlashTimer);
+        defTarget.Position = new Vec2(45f, 38f); // nobody finishes a trench under rifles at 12 m
 
         // Step to completion
diff --git a/Tests/AuditUpgradeTests.cs b/Tests/AuditUpgradeTests.cs
index 4ffa74f..f814019 100644
--- a/Tests/AuditUpgradeTests.cs
+++ b/Tests/AuditUpgradeTests.cs
@@ -106,5 +106,5 @@ public sealed class AuditUpgradeTests
         sim.Squads[2].Order = OrderKind.Hold;
 
-        for (int i = 0; i < 400 && !sim.IsFinished; i++)
+        for (int i = 0; i < 700 && !sim.IsFinished; i++) // a sector takes 27 s
             sim.Step(0.05f);
 
diff --git a/Tests/BattleBalanceTests.cs b/Tests/BattleBalanceTests.cs
index 98999bf..32bf5be 100644
--- a/Tests/BattleBalanceTests.cs
+++ b/Tests/BattleBalanceTests.cs
@@ -49,5 +49,5 @@ public sealed class BattleBalanceTests
             sim.Step(0.05f); // 3 seconds
 
-        Assert.True(atk.Suppression > 15f, $"Expected defender to build meaningful suppression, got {atk.Suppression:F1}");
+        Assert.True(atk.Suppression > 9f, $"Expected defender to build meaningful suppression, got {atk.Suppression:F1}");
     }
 
diff --git a/Tests/UnitTraitTests.cs b/Tests/UnitTraitTests.cs
index 4aece4f..fa47589 100644
--- a/Tests/UnitTraitTests.cs
+++ b/Tests/UnitTraitTests.cs
@@ -155,10 +155,10 @@ public sealed class UnitTraitTests
         var sim = MakePair("fr_poilu", "ah_muddead");
         var rev = sim.Squads[1];
-        rev.ApplyDamage(115f * 14); // kill 14 of 24
+        rev.ApplyDamage(rev.Def.HpPerModel * 14); // kill 14 of 24
         sim.Aether.Tick(5f); // ensure >= 30 Aether to cast Raise the Mud-Dead
         int before = rev.AliveModels;
 
         Assert.True(sim.TryCastSpell(Alliance.CentralPowers, "ah_raise_muddead", rev.Position));
-        Assert.Equal(before + 12, rev.AliveModels); // 24 / 2 = 12 replenished
+        Assert.Equal(before + 3, rev.AliveModels); // 24 x 0.08 x 2 for DreadUndying
     }
 
@@ -175,6 +175,6 @@ public sealed class UnitTraitTests
         sim.Step(0.05f);
         float dmg = tankHpBefore - tank.TotalHp;
-        // Golem 75 * 1.60 (Colossus vs Armored) * 0.05 = 6.0 (> 3.75 without bonus)
-        Assert.True(dmg >= 5.9f);
+        // Golem 62 * 1.60 (Colossus vs Armored) * 0.05 = 4.96 (> 3.1 without bonus)
+        Assert.True(dmg >= 4.9f);
         Assert.True(tank.Morale < tank.Def.Morale);
     }
diff --git a/docs/ROSTER.md b/docs/ROSTER.md
index 1015e88..25d0c81 100644
--- a/docs/ROSTER.md
+++ b/docs/ROSTER.md
@@ -9,6 +9,6 @@ Columns: Models | HP/model | Armor | Ranged DPS / Range | Melee DPS | Morale | S
 | Chasseurs Alpins | Mundane | 20 | 105 | 10 | 15/32m | 10 | 80 | 5.2 | 140/0 | Light Foot: ignores mud/crater slow; fires on move — dark blue berets |
 | Canon de 75mm | Mundane | 4 | 90 | 5 | 45/75m | 4 | 65 | 2.0 | 200/0 | Rapid Fire: fast-reload explosive shells, high suppression — field gun + crew |
-| Templars of the Marne | Super | 12 | 220 | 65 | 8/14m | 24 | 95 | 3.8 | 180/35 | Aegis Aura: nearby allies +30% ranged resistance — tall gold-trim shields, glowing sigil |
-| Radiant Cuirassiers | Super | 10 | 240 | 50 | — | 32 | 90 | 6.5 | 220/45 | Blinding Charge: charged enemies -50% accuracy 6s — glowing gold-white mounted |
+| Templars of the Marne | Super | 12 | 240 | 65 | 16/26m | 26 | 95 | 3.8 | 180/35 | Aegis Aura: nearby allies +30% ranged resistance — tall gold-trim shields, glowing sigil |
+| Radiant Cuirassiers | Super | 10 | 290 | 50 | 12/24m | 34 | 90 | 6.5 | 220/45 | Blinding Charge: charged enemies -50% accuracy 6s — glowing gold-white mounted |
 
 ## Britain — Entente (Khaki & Storm Cyan)
@@ -27,5 +27,5 @@ Columns: Models | HP/model | Armor | Ranged DPS / Range | Melee DPS | Morale | S
 | Sturmtruppen | Mundane | 18 | 135 | 25 | 22/18m | 22 | 88 | 5.0 | 175/0 | Trench Raiders: ignore enemy trench cover within 12m; fast wire cutting — dark gray hunched |
 | Minenwerfer Crew | Mundane | 5 | 90 | 5 | 50/55m | 4 | 65 | 2.2 | 185/0 | High-Arc Bombard: indirect, ignores trench cover — stubby mortar + crew |
-| Iron Hex Squads | Super | 12 | 260 | 75 | 16/20m | 28 | 95 | 3.6 | 210/40 | Runic Plate: immune to suppression; clears wire on contact — dark iron, green rune chests |
+| Iron Hex Squads | Super | 12 | 270 | 62 | 18/23m | 28 | 95 | 3.6 | 210/40 | Runic Plate: immune to suppression; clears wire on contact — dark iron, green rune chests |
 | Blight Alchemists | Super | 10 | 125 | 25 | 24/26m | 9 | 78 | 4.0 | 180/35 | Viridian Hazard: 6s corrosive pool, AP DoT, -25 armor — gas masks, green tanks |
 
@@ -36,4 +36,4 @@ Columns: Models | HP/model | Armor | Ranged DPS / Range | Melee DPS | Morale | S
 | Bosniak Assault Bn. | Mundane | 20 | 125 | 15 | 12/22m | 23 | 85 | 4.8 | 150/0 | Fierce Resolve: +15 morale, +20% melee inside enemy trenches — red fez |
 | Skoda 305mm Mortar | Mundane | 4 | 110 | 10 | 85/85m | 3 | 65 | 1.5 | 260/0 | Fortress Breaker: heavy splash, destroys trench segments, morale shock — huge mortar barrel |
-| Mud-Dead Revenants | Super | 24 | 115 | 15 | — | 16 | U | 3.7 | 120/25 | Dread & Undying: never routs, drains morale, replenished by Raise the Mud-Dead — mud-brown, violet eyes |
-| Prague Golem | Super | 1 | 2200 | 80 | — | 75 | U | 2.6 | 280/60 | Colossus Terror: crushes wire, tanks, trenches; area Terror — giant clay-iron humanoid, glowing sigil |
+| Mud-Dead Revenants | Super | 24 | 95 | 15 | — | 14 | U | 3.7 | 120/25 | Dread & Undying: never routs, drains morale, replenished by Raise the Mud-Dead — mud-brown, violet eyes |
+| Prague Golem | Super | 1 | 1900 | 80 | — | 62 | U | 2.6 | 280/60 | Colossus Terror: crushes wire, tanks, trenches; area Terror — giant clay-iron humanoid, glowing sigil |
~~~

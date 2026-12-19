namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

/// <summary>
/// Tactical battle AI: trench defense, artillery/smoke preparation before advancing,
/// crater cover when suppressed, tactical retreat when pinned, flanking, and reserve deployment.
/// </summary>
public static class BattleAi
{
    public static void Update(BattleSim sim, Alliance aiSide, bool castSpells = true)
    {
        int aiEffectiveCount = sim.Squads.Count(s => s.Side == aiSide && s.IsCombatEffective);
        sim.AiMemory.RecordInitialCount(aiSide, aiEffectiveCount);

        int friendlyModels = sim.Squads.Where(s => s.Side == aiSide && s.IsCombatEffective).Sum(s => s.AliveModels);
        int enemyModels = sim.Squads.Where(s => s.Side != aiSide && s.IsCombatEffective).Sum(s => s.AliveModels);
        bool hasNumericalAdvantage = friendlyModels >= Math.Max(1, enemyModels) * 1.25f;
        bool hasSmokeScreen = sim.Artillery.SmokeClouds.Any(c => MathF.Abs(c.Center.Z) < 16f && (c.Owner is null || c.Owner == aiSide));
        bool hasPrep = sim.AiMemory.HasRecentPrep(aiSide, sim.ElapsedTime) || hasSmokeScreen;
        bool assaultPrepared = hasPrep || (sim.ElapsedTime >= 16f && hasNumericalAdvantage);

        // Count how many squads are already holding defensive trenches
        int garrisonedCount = sim.Squads.Count(s => s.Side == aiSide && s.IsCombatEffective && s.IsInTrench);

        foreach (var s in sim.Squads)
        {
            if (s.Side != aiSide || !s.IsCombatEffective) continue;

            // 1. Tactical retreat to rear trench/baseline when HP or morale drops critically
            if (!s.Def.IsUnbreakable)
            {
                float hpRatio = s.TotalHp / Math.Max(1f, s.Def.TotalHp);
                if (hpRatio < 0.30f || s.Morale < 26f)
                {
                    if (s.IsInTrench && MathF.Abs(s.Position.Z) >= 24f) continue;
                    var rearTrench = sim.Trenches.FirstOrDefault(t =>
                        t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null && MathF.Abs(t.Center.Z) >= 24f);
                    if (rearTrench is not null)
                        sim.IssueGarrison(s.Id, rearTrench.Id);
                    else
                    {
                        float rearZ = aiSide == Alliance.Entente ? -38f : 38f;
                        if (MathF.Abs(s.Position.Z) < 35f)
                            sim.IssueMove(s.Id, new Vec2(s.Position.X, rearZ));
                    }
                    continue;
                }
            }

            // 2. If suppressed or taking heavy casualties in open ground, seek crater, dig in, or fall back
            if (!s.Def.Has(UnitTrait.Artillery) && !s.IsInTrench && s.CurrentCover == CoverState.Open)
            {
                float hpRatioOpen = s.TotalHp / Math.Max(1f, s.Def.TotalHp);
                if (!s.Def.IsUnbreakable && (s.Suppression >= 78f || hpRatioOpen < 0.38f))
                {
                    var fallbackTrench = sim.Trenches
                        .Where(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null)
                        .OrderBy(t => s.Position.DistanceTo(t.Center))
                        .FirstOrDefault();
                    if (fallbackTrench is not null)
                        sim.IssueGarrison(s.Id, fallbackTrench.Id);
                    else
                        sim.IssueStance(s.Id, UnitStance.FallBack);
                    continue;
                }
                if (s.Suppression >= 38f)
                {
                    var crater = TerrainField.FindNearestCrater(s.Position.X, s.Position.Z, 12f);
                    if (crater is { } c)
                    {
                        sim.IssueMove(s.Id, new Vec2(c.X, c.Z));
                        sim.IssueStance(s.Id, UnitStance.DugIn);
                        continue;
                    }
                    if (!s.Def.IsUnbreakable && (s.Suppression >= 65f || hpRatioOpen < 0.45f))
                    {
                        sim.IssueStance(s.Id, UnitStance.DugIn);
                        continue;
                    }
                }
            }
            if (s.Stance == UnitStance.DugIn && s.Suppression < 28f && !s.IsInTrench && s.Order == OrderKind.Hold)
                s.Stance = UnitStance.Standard;

            var best = SelectBestTarget(sim, s);
            if (best is null) continue;

            // 3. Artillery stays in the rear and fires barrages (never charges forward)
            if (s.Def.Has(UnitTrait.Artillery))
            {
                var spec = ArtillerySystem.SpecFor(s.Def);
                if (sim.Artillery.GetBatteryState(s.Id) == ArtilleryBatteryState.Ready)
                {
                    var artTarget = sim.Squads
                        .Where(e => e.Side != aiSide && e.IsCombatEffective)
                        .Where(e =>
                        {
                            float d = s.Position.DistanceTo(e.Position);
                            return d >= spec.MinRange && d <= spec.MaxRange;
                        })
                        .OrderByDescending(e => e.IsInTrench ? 20f : 0f)
                        .ThenByDescending(e => e.AliveModels)
                        .FirstOrDefault();

                    if (artTarget is not null)
                    {
                        float dCenter = artTarget.Position.DistanceTo(artTarget.Position);
                        bool friendlyNearTarget = sim.Squads.Any(f => f.Side == aiSide && f.IsCombatEffective && f.Position.DistanceTo(artTarget.Position) <= spec.DispersionRadius + spec.ExplosionRadius);
                        if (!friendlyNearTarget)
                        {
                            var mode = artTarget.IsInTrench && sim.Artillery.GetMunitions(aiSide) >= spec.MunitionsPerSalvo * 2
                                ? ArtilleryFireMode.CreepingBarrage
                                : ArtilleryFireMode.PointBombardment;
                            var endPos = mode == ArtilleryFireMode.CreepingBarrage
                                ? new Vec2(artTarget.Position.X, artTarget.Position.Z + (aiSide == Alliance.Entente ? 8f : -8f))
                                : artTarget.Position;
                            if (sim.Artillery.TryOrderFire(sim, s.Id, mode, artTarget.Position, endPos))
                                sim.AiMemory.MarkPrepFired(aiSide, sim.ElapsedTime);
                        }
                    }
                }
                continue;
            }

            // 4. Fast / flanking units sweep wide before collapsing onto enemy flanks
            bool isFlanker = s.Def.Has(UnitTrait.Cavalry)
                || s.Def.Speed >= 4.8f
                || s.Def.Has(UnitTrait.TrenchRaiders)
                || s.Def.Has(UnitTrait.ShroudStep);

            if (isFlanker && s.Order == OrderKind.Hold)
            {
                if (!s.FlankAssigned)
                {
                    s.FlankAssigned = true;
                    float leftEnemies = sim.Squads.Count(e => e.Side != aiSide && e.IsCombatEffective && e.Position.DistanceTo(new Vec2(-34f, 0f)) < 18f);
                    float rightEnemies = sim.Squads.Count(e => e.Side != aiSide && e.IsCombatEffective && e.Position.DistanceTo(new Vec2(34f, 0f)) < 18f);
                    float flankX = leftEnemies <= rightEnemies ? -34f : 34f;
                    sim.IssueMove(s.Id, new Vec2(flankX, best.Position.Z * 0.5f));
                }
                else if (assaultPrepared)
                {
                    sim.IssueAttack(s.Id, best.Id);
                }
                continue;
            }

            // 5. Line infantry & tanks: Hold & defend trenches by default; advance only after prep
            if (s.Order == OrderKind.Hold)
            {
                // Prefer garrisoning open forward trenches first, then any open friendly trench
                var openTrench = sim.Trenches
                    .Where(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null)
                    .OrderBy(t => MathF.Abs(t.Center.Z) < 20f ? 0 : 1)
                    .ThenBy(t => s.Position.DistanceTo(t.Center))
                    .FirstOrDefault();

                if (openTrench is not null && s.Def.HasRanged && !s.Def.Has(UnitTrait.Armored))
                {
                    sim.IssueGarrison(s.Id, openTrench.Id);
                    garrisonedCount++;
                    continue;
                }

                // Armored spearheads and shock/undead units wait for smoke/prep or staged push instead of rushing at 4s
                bool isSpearhead = s.Def.Has(UnitTrait.Armored) || s.Def.Has(UnitTrait.ColossusTerror) || !s.Def.HasRanged;
                if (isSpearhead && (hasSmokeScreen || assaultPrepared || sim.ElapsedTime >= 12f))
                {
                    sim.IssueAttack(s.Id, best.Id);
                    continue;
                }

                // If we have smoke mortar and no smoke screen yet, deploy smoke before advancing
                if (!hasSmokeScreen && s.HasFrontlineMortar && s.SmokeMortarAmmo > 0 && s.MortarCooldown <= 0f)
                {
                    Vec2 smokePos = new(best.Position.X * 0.5f, 0f);
                    if (s.Position.DistanceTo(smokePos) <= BattleSim.FrontlineMortarRange)
                        sim.TryOrderSquadMortar(s.Id, SquadMortarKind.Smoke, smokePos);
                }

                // Only advance across No Man's Land when prepared, and keep at least 1 squad in trenches unless ahead
                bool mustHoldLine = s.IsInTrench && garrisonedCount <= 1 && !hasNumericalAdvantage;
                if (assaultPrepared && !mustHoldLine)
                    sim.IssueAttack(s.Id, best.Id);
            }
            else if (s.Order == OrderKind.Garrison && !s.Def.Has(UnitTrait.Artillery))
            {
                // Allow garrisoned squads to pop smoke ahead of advancing allies
                if (!hasSmokeScreen && s.HasFrontlineMortar && s.SmokeMortarAmmo > 0 && s.MortarCooldown <= 0f)
                {
                    Vec2 smokePos = new(best.Position.X * 0.5f, 0f);
                    if (s.Position.DistanceTo(smokePos) <= BattleSim.FrontlineMortarRange)
                        sim.TryOrderSquadMortar(s.Id, SquadMortarKind.Smoke, smokePos);
                }

                if (assaultPrepared && hasNumericalAdvantage && garrisonedCount > 1)
                {
                    if (s.HasFrontlineMortar && s.HeMortarAmmo > 0 && s.MortarCooldown <= 0f && s.Position.DistanceTo(best.Position) <= BattleSim.FrontlineMortarRange)
                        sim.TryOrderSquadMortar(s.Id, SquadMortarKind.HighExplosive, best.Position);
                    sim.IssueAttack(s.Id, best.Id);
                    garrisonedCount--;
                }
            }
        }

        // 6. Deploy AI reserves intelligently when frontline takes losses or enemy threatens trenches
        if (sim.ElapsedTime >= 8f && sim.GetReserveCooldown(aiSide) <= 0f)
        {
            var nextRes = sim.Reserves.FirstOrDefault(r => r.Side == aiSide && !r.Deployed);
            if (nextRes is not null)
            {
                int init = Math.Max(1, sim.AiMemory.GetInitialCount(aiSide));
                bool tookLosses = aiEffectiveCount < init;
                bool trenchThreatened = sim.Squads.Any(e => e.Side != aiSide && e.IsCombatEffective && MathF.Abs(e.Position.Z) >= 12f && (aiSide == Alliance.CentralPowers ? e.Position.Z > 0f : e.Position.Z < 0f));
                if (tookLosses || trenchThreatened || assaultPrepared)
                {
                    var openTrench = sim.Trenches.FirstOrDefault(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null);
                    Vec2 rally = openTrench?.Center ?? new Vec2(0f, aiSide == Alliance.Entente ? -20f : 20f);
                    sim.TryDeployReserve(aiSide, nextRes.Id, rally);
                }
            }
        }

        if (castSpells) CastBestSpell(sim, aiSide);
    }

    public static SquadState? SelectBestTarget(BattleSim sim, SquadState attacker)
    {
        bool hasAntiArmor = attacker.Def.Has(UnitTrait.ArmorPiercing)
            || attacker.Def.Has(UnitTrait.Artillery)
            || attacker.Def.Has(UnitTrait.ColossusTerror)
            || attacker.Def.Has(UnitTrait.ArcConduit);
        bool isFlanker = attacker.Def.Has(UnitTrait.Cavalry) || attacker.Def.Speed >= 4.8f;

        SquadState? best = null;
        float bestScore = float.NegativeInfinity;

        foreach (var e in sim.Squads)
        {
            if (e.Side == attacker.Side || !e.IsAlive) continue;
            float score = -attacker.Position.DistanceTo(e.Position) * 0.4f;

            bool targetArmored = e.Def.Has(UnitTrait.Armored) || e.Def.Armor >= 50;
            if (hasAntiArmor && targetArmored) score += 35f;
            else if (!hasAntiArmor && e.Def.Armor >= 60) score -= 40f;

            if (isFlanker && e.Def.Has(UnitTrait.Artillery)) score += 20f;
            if (!e.IsCombatEffective) score -= 25f;

            if (score > bestScore)
            {
                bestScore = score;
                best = e;
            }
        }
        return best;
    }

    public static void CastBestSpell(BattleSim sim, Alliance aiSide)
    {
        foreach (var sp in SpellBook.ForAlliance(aiSide))
        {
            if (sim.Aether.Get(aiSide) < sp.AetherCost || sim.SpellCooldown(aiSide, sp.Id) > 0f) continue;

            SquadState? target = null;
            if (sp.Id == "ah_raise_muddead")
            {
                target = sim.Squads
                    .Where(s => s.Side == aiSide && s.IsCombatEffective && s.AliveModels < s.Def.ModelCount)
                    .OrderByDescending(s => s.Def.Has(UnitTrait.DreadUndying) ? 1 : 0)
                    .ThenBy(s => (float)s.AliveModels / s.Def.ModelCount)
                    .FirstOrDefault();
            }
            else if (sp.Id == "de_viridian_barrage")
            {
                target = sim.Squads
                    .Where(s => s.Side != aiSide && s.IsCombatEffective)
                    .OrderByDescending(s => s.Def.Armor >= 40 ? 25 : 0 + sim.Squads.Count(o => o.Side != aiSide && o.IsCombatEffective && o.Position.DistanceTo(s.Position) <= sp.Radius) * 10)
                    .FirstOrDefault();
            }
            else if (sp.TargetKind == SpellTargetKind.FriendlyArea)
            {
                target = sim.Squads
                    .Where(s => s.Side == aiSide && s.IsCombatEffective && (s.TotalHp < s.Def.TotalHp * 0.9f || s.Suppression >= 25f))
                    .OrderByDescending(s => sim.Squads.Count(o => o.Side == aiSide && o.IsCombatEffective && o.Position.DistanceTo(s.Position) <= sp.Radius))
                    .FirstOrDefault();
            }
            else
            {
                target = sim.Squads
                    .Where(s => s.Side != aiSide && s.IsCombatEffective)
                    .OrderByDescending(s => sim.Squads.Count(o => o.Side != aiSide && o.IsCombatEffective && o.Position.DistanceTo(s.Position) <= sp.Radius) * 10 + s.AliveModels)
                    .FirstOrDefault();
            }

            if (target is not null)
            {
                sim.TryCastSpell(aiSide, sp.Id, target.Position);
                break;
            }
        }
    }
}

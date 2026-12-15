namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

/// <summary>Tactical battle AI: target prioritization, flanking maneuvers, tactical retreat, and spell casting.</summary>
public static class BattleAi
{
    public static void Update(BattleSim sim, Alliance aiSide, bool castSpells = true)
    {
        foreach (var s in sim.Squads)
        {
            if (s.Side != aiSide || !s.IsCombatEffective) continue;

            // 1. Tactical retreat to rear trench/baseline when HP or morale drops critically
            if (!s.Def.IsUnbreakable)
            {
                float hpRatio = s.TotalHp / Math.Max(1f, s.Def.TotalHp);
                if (hpRatio < 0.28f || s.Morale < 22f)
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

            var best = SelectBestTarget(sim, s);
            if (best is null) continue;

            // 2. Artillery prioritizes highest-value targets
            if (s.Def.Has(UnitTrait.Artillery))
            {
                if (s.Order == OrderKind.Hold || s.TargetSquadId != best.Id)
                    sim.IssueAttack(s.Id, best.Id);
                continue;
            }

            // 3. Fast / flanking units sweep wide before collapsing onto enemy flanks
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
                else
                {
                    sim.IssueAttack(s.Id, best.Id);
                }
                continue;
            }

            // 4. Line infantry: garrison open forward trenches or press attack
            if (s.Order == OrderKind.Hold)
            {
                var openTrench = sim.Trenches.FirstOrDefault(t =>
                    t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null && MathF.Abs(t.Center.Z) < 20f);
                if (openTrench is not null && s.Def.HasRanged && s.Position.DistanceTo(openTrench.Center) < 18f)
                    sim.IssueGarrison(s.Id, openTrench.Id);
                else
                    sim.IssueAttack(s.Id, best.Id);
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
            var target = sp.TargetKind == SpellTargetKind.FriendlyArea
                ? sim.Squads.Where(s => s.Side == aiSide && s.IsCombatEffective).OrderBy(s => s.TotalHp / s.Def.TotalHp).FirstOrDefault()
                : sim.Squads.Where(s => s.Side != aiSide && s.IsCombatEffective).OrderByDescending(s => s.AliveModels).FirstOrDefault();
            if (target is not null)
            {
                sim.TryCastSpell(aiSide, sp.Id, target.Position);
                break;
            }
        }
    }
}

using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Flanking by the battle AI. Attacking: one squad of each group goes round to an empty stretch of the trench beside the
/// garrison while the others keep it busy from the front. Defending: squads go for whoever is on a friend's flank. Pure C#.
/// </summary>
public static class AiFlanking
{
    private const float NearestBeside = 6.5f, FarthestBeside = 14f, GuardReach = 28f;

    /// <summary>Quick men with firearms; machine guns and armour pin from the front.</summary>
    public static bool Suits(UnitDefinition def) =>
        def.HasRanged && def.Speed >= 4f && !def.Has(UnitTrait.Artillery) && !def.Has(UnitTrait.Armored) && !def.Has(UnitTrait.HeavySuppression);

    /// <summary>The garrison that holds a sector's trench, if it can be flanked at all.</summary>
    public static SquadState? GarrisonOf(BattleSim sim, BattleObjective sector, Alliance attacker)
    {
        SquadState? best = null;
        float nearest = sim.Rules.CaptureZoneRadius;
        foreach (var e in sim.Squads)
        {
            if (e.Side == attacker || !e.IsCombatEffective || !e.IsInTrench || BattleSim.IsInPillbox(e)) continue;
            float away = e.Position.DistanceTo(sector.Position);
            if (away < nearest) (best, nearest) = (e, away);
        }
        return best;
    }

    /// <summary>Sends the flankers to their spot, then has them fire on the garrison. False once there is nobody left to flank.</summary>
    public static bool Step(BattleSim sim, SquadState s, AiSquadAssignment a, BattleObjective sector)
    {
        if (GarrisonOf(sim, sector, s.Side) is not { } garrison) return false;
        if (a.FlankTargetId != garrison.Id)
        {
            if (FindSpot(sim, s, garrison) is not { } spot) return false;
            a.FlankTargetId = garrison.Id;
            a.ReservedSpot = spot;
            sim.SlotPlanner.Pin(s, spot, spot);
        }
        s.TargetSquadId = garrison.Id;
        if (s.Position.DistanceTo(a.ReservedSpot) > 1.8f)
        {
            if (s.Order == OrderKind.Hold || s.TargetPos.DistanceTo(a.ReservedSpot) > 1.5f)
                sim.IssueMove(s.Id, a.ReservedSpot, keepSlotReservation: true);
            s.TargetSquadId = garrison.Id; // the order clears it
        }
        return true;
    }

    /// <summary>Ground beside the garrison on the line of its trench, away from other enemies.</summary>
    public static Vec2? FindSpot(BattleSim sim, SquadState s, SquadState garrison)
    {
        var trench = sim.Trenches.FirstOrDefault(t => t.Id == garrison.GarrisonTrenchId);
        var line = trench is null ? null : FormationLayout.FindFireLineFor(trench, sim.Layout.FireLines);
        Vec2? best = null;
        float bestCost = 40f;
        for (int side = -1; side <= 1; side += 2)
            for (float off = NearestBeside; off <= FarthestBeside; off += 1.5f)
            {
                float x = garrison.Position.X + side * off;
                if (MathF.Abs(x) > TrenchLines.HalfLength - 2f) continue;
                var at = new Vec2(x, line?.CenterZ(x) ?? garrison.Position.Z);
                if (sim.Layout.Structures.Any(b => b.DistanceTo(at) < s.FootprintHalfDepth + 1f)) continue;
                // Close enough in to count for the capture as well, if possible.
                float cost = off * 0.5f + (off > 8f ? 6f : 0f) + s.Position.DistanceTo(at) * 0.2f;
                foreach (var o in sim.Squads)
                {
                    if (o == s || o == garrison || !o.IsCombatEffective) continue;
                    if (o.Side != s.Side) { if (o.Position.DistanceTo(at) < 14f) cost += o.IsInTrench ? 14f : 7f; }
                    else if (o.TargetPos.DistanceTo(at) < 6f) cost += 12f;
                }
                if (cost < bestCost) (best, bestCost) = (at, cost);
            }
        return best;
    }

    /// <summary>The nearest enemy who is hitting a friend from the side.</summary>
    public static SquadState? EnemyOnAFlank(BattleSim sim, SquadState s, float reach)
    {
        SquadState? best = null;
        foreach (var friend in sim.Squads)
        {
            if (friend.Side != s.Side || !friend.IsFlanked || !friend.IsCombatEffective) continue;
            if (friend.FlankedById is not { } id || sim.GetSquad(id) is not { IsCombatEffective: true } enemy) continue;
            float away = enemy.Position.DistanceTo(s.Position);
            if (away < reach) (best, reach) = (enemy, away);
        }
        return best;
    }

    /// <summary>Defenders not tied to a trench attack an enemy on a friend's flank.</summary>
    public static bool TryGuardFlank(BattleSim sim, SquadState s)
    {
        if (s.HasGarrisonOrder || s.Suppression >= AiSquadDirector.EnterCoverSuppression || EnemyOnAFlank(sim, s, GuardReach) is not { } enemy) return false;
        if (s.Order != OrderKind.Attack || s.TargetSquadId != enemy.Id) sim.IssueAttack(s.Id, enemy.Id);
        return true;
    }
}

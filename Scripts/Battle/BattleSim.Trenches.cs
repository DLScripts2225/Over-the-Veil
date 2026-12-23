namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

// Hasty trench digging, trench damage and collapse.
public sealed partial class BattleSim
{
    public bool TryResolveHastyTrenchSpot(Vec2 requested, out Vec2 resolved, out string reason)
    {
        float x = Math.Clamp(requested.X, -40f, 40f);
        float zMin = Setup.AttackerAlliance == Alliance.Entente ? -13.5f : -8.5f;
        float zMax = Setup.AttackerAlliance == Alliance.Entente ? 8.5f : 13.5f;
        if (requested.Z < zMin || requested.Z > zMax)
        {
            resolved = new Vec2(x, Math.Clamp(requested.Z, zMin, zMax));
            reason = "Must dig in No Man's Land";
            return false;
        }

        Vec2 candidate = new(x, requested.Z);
        var crater = TerrainField.FindNearestCrater(candidate.X, candidate.Z, 3.5f);
        if (crater is { } c && c.Z >= zMin && c.Z <= zMax)
            candidate = new Vec2(Math.Clamp(c.X, -40f, 40f), c.Z);

        if (Layout.IsInWire(candidate.X, candidate.Z, 2.2f))
        {
            resolved = candidate;
            reason = "Blocked by barbed wire";
            return false;
        }
        foreach (var pb in Layout.Structures)
        {
            if (candidate.DistanceTo(new Vec2(pb.X, pb.Z)) < 4.5f)
            {
                resolved = candidate;
                reason = "Too close to pillbox";
                return false;
            }
        }
        foreach (var tr in Trenches)
        {
            if (tr.IsDestroyed) continue;
            if (candidate.DistanceTo(tr.Center) < 6.5f)
            {
                resolved = candidate;
                reason = "Too close to existing trench";
                return false;
            }
        }
        foreach (var sq in Squads)
        {
            if (!sq.IsCombatEffective || !sq.IsDiggingHastyTrench) continue;
            if (candidate.DistanceTo(sq.DigTargetPos) < 6.5f)
            {
                resolved = candidate;
                reason = "Another squad is digging nearby";
                return false;
            }
        }
        foreach (var obj in Objectives)
        {
            if (candidate.DistanceTo(obj.Position) < 5.5f)
            {
                resolved = candidate;
                reason = "Too close to capture objective";
                return false;
            }
        }

        resolved = candidate;
        reason = "";
        return true;
    }

    public bool TryOrderDigHastyTrench(string squadId, Vec2 requestedPos, out string reason)
    {
        if (IsFinished) { reason = "Battle is finished"; return false; }
        var sq = GetSquad(squadId);
        if (sq is null || !sq.IsCombatEffective) { reason = "Squad unavailable"; return false; }
        if (sq.Side != Setup.AttackerAlliance) { reason = "Only attackers can dig hasty trenches"; return false; }
        if (!sq.CanDigHastyTrench) { reason = "Unit cannot dig trenches"; return false; }
        if (sq.IsDiggingHastyTrench) { reason = "Already digging"; return false; }
        if (HastyTrenchesAvailableToOrder <= 0) { reason = "No hasty trench charges left"; return false; }
        if (!TryResolveHastyTrenchSpot(requestedPos, out var spot, out reason)) return false;

        DropOldOrder(sq);
        SlotPlanner.Release(sq.Id);
        LeaveTrench(sq);
        sq.IsDiggingHastyTrench = true;
        sq.DigTargetPos = spot;
        sq.DigElapsed = 0f;
        sq.DigDuration = Math.Max(1f, Rules.HastyTrenchDigSeconds);
        sq.Order = OrderKind.Move;
        sq.TargetPos = spot;
        PlanSquadPath(sq);
        sq.TargetSquadId = null;
        sq.Stance = UnitStance.Standard;
        sq.CurrentCover = EvaluateCoverFor(sq);
        return true;
    }

    public void CancelDigHastyTrench(SquadState sq)
    {
        if (!sq.IsDiggingHastyTrench) return;
        sq.IsDiggingHastyTrench = false;
        sq.DigElapsed = 0f;
        sq.DigDuration = 0f;
    }

    private void UpdateHastyDigging(float dt)
    {
        foreach (var sq in Squads)
        {
            if (!sq.IsDiggingHastyTrench) continue;
            if (!sq.IsCombatEffective)
            {
                CancelDigHastyTrench(sq);
                continue;
            }
            if (sq.Position.DistanceTo(sq.DigTargetPos) > 1.6f) continue;

            sq.Order = OrderKind.Hold;
            sq.TargetPos = sq.DigTargetPos;
            sq.Velocity = default;
            sq.CurrentSpeed = 0f;
            sq.DigElapsed += dt;
            if (sq.DigElapsed >= sq.DigDuration)
            {
                Vec2 digPos = sq.DigTargetPos;
                sq.IsDiggingHastyTrench = false;
                sq.DigElapsed = 0f;
                sq.DigDuration = 0f;
                HastyTrenchesUsed++;

                var tr = new TrenchSegment($"tr_hasty_{HastyTrenchesUsed}", Setup.AttackerAlliance, digPos, halfWidth: 4.5f, isHasty: true)
                {
                    OccupantSquadId = sq.Id,
                };
                Trenches.Add(tr);
                sq.GarrisonTrenchId = tr.Id;
                sq.IsGarrisoned = true;
                sq.Order = OrderKind.Garrison;
                sq.TargetPos = tr.Center;
                sq.Position = tr.Center;
                sq.Waypoints.Clear();
                sq.WaypointIndex = 0;
                sq.Facing = Setup.AttackerAlliance == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
                sq.CurrentCover = CoverState.HastyTrench;
                HastyTrenchConstructed?.Invoke(tr);
            }
        }
    }

    /// <summary>What flattens a trench in five seconds needs over ten for concrete.</summary>
    private const float PillboxToughness = 0.45f;

    /// <summary>Damage to a trench; forts and entrenchment make it hold longer.</summary>
    public void DamageTrench(string? trenchId, float amount)
    {
        var tr = Trenches.FirstOrDefault(x => x.Id == trenchId);
        if (tr is null || tr.IsDestroyed) return;
        if (tr.Pillbox is { } box)
        {
            DamageStructure(box, amount * PillboxToughness);
            return;
        }
        int works = tr.Side == Setup.DefenderAlliance ? Setup.DefenderFortLevel + (Setup.DefenderEntrenched ? 1 : 0) : 0;
        tr.Integrity -= amount / (1f + 0.5f * works);
        if (tr.Integrity <= 0f) DestroyTrench(trenchId);
    }

    public void DestroyTrench(string? trenchId)
    {
        if (trenchId is null) return;
        var tr = Trenches.FirstOrDefault(x => x.Id == trenchId);
        if (tr is null || tr.IsDestroyed) return;
        if (tr.Pillbox is { IsCollapsed: false } box)
        {
            DamageStructure(box, 1f); // which comes back here once it is down
            return;
        }
        tr.IsDestroyed = true;
        AiMemory.GetPlan(tr.Side).HasAnyUrgent = true;
        if (tr.OccupantSquadId is not null)
        {
            var occ = GetSquad(tr.OccupantSquadId);
            if (occ is not null && occ.GarrisonTrenchId == trenchId)
            {
                occ.GarrisonTrenchId = null;
                occ.IsGarrisoned = false;
                if (occ.Order == OrderKind.Garrison) occ.Order = OrderKind.Hold;
                occ.CurrentCover = EvaluateCoverFor(occ);
            }
            tr.OccupantSquadId = null;
        }
    }

    private void LeaveTrench(SquadState s)
    {
        if (s.GarrisonTrenchId is null) return;
        var tr = Trenches.FirstOrDefault(x => x.Id == s.GarrisonTrenchId);
        if (tr is not null && tr.OccupantSquadId == s.Id) tr.OccupantSquadId = null;
        s.GarrisonTrenchId = null;
        s.IsGarrisoned = false;
        s.CurrentCover = EvaluateCoverFor(s);
    }
}

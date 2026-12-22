namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

// Squad orders and the routes they plan.
public sealed partial class BattleSim
{
    public void IssueMove(string squadId, Vec2 pos, Vec2? facing = null, bool keepSlotReservation = false)
    {
        var s = GetSquad(squadId);
        if (s is null || !s.IsCombatEffective) return;
        if (!keepSlotReservation) SlotPlanner.Release(s.Id);
        CancelDigHastyTrench(s);
        LeaveTrench(s);
        s.Order = OrderKind.Move;
        s.TargetSquadId = null;
        s.TargetPos = ClampToField(pos);
        PlanSquadPath(s);
        s.HoldFacing = facing?.Normalized();
        if (facing is not null) s.Facing = facing.Value.Normalized();
    }

    public void IssueAttack(string squadId, string targetId)
    {
        var s = GetSquad(squadId);
        var t = GetSquad(targetId);
        if (s is null || t is null || !s.IsCombatEffective || s.Side == t.Side) return;
        SlotPlanner.Release(s.Id);
        CancelDigHastyTrench(s);
        // Keep garrisoned ranged squads in cover if target is already within firing range
        bool keepCover = s.IsInTrench && s.Def.HasRanged && s.Position.DistanceTo(t.Position) <= s.Def.Range;
        if (!keepCover)
        {
            LeaveTrench(s);
            s.Order = OrderKind.Attack;
            s.Waypoints.Clear();
            s.WaypointIndex = 0;
            s.March.ClearRoute(); // planned on the next tick, and again as the target moves
        }
        s.TargetSquadId = targetId;
    }

    public void IssueGarrison(string squadId, string trenchId)
    {
        var s = GetSquad(squadId);
        var tr = Trenches.FirstOrDefault(x => x.Id == trenchId);
        if (s is null || tr is null || tr.IsDestroyed || !s.IsCombatEffective) return;
        if (tr.OccupantSquadId is not null && tr.OccupantSquadId != s.Id || !tr.Suits(s.Def)) return;
        SlotPlanner.Release(s.Id);
        CancelDigHastyTrench(s);
        LeaveTrench(s);
        s.Order = OrderKind.Garrison;
        s.GarrisonTrenchId = trenchId;
        s.TargetPos = tr.Center;
        s.IsGarrisoned = s.Position.DistanceTo(tr.Center) <= 1.2f;
        tr.OccupantSquadId = s.Id;
        if (!s.IsGarrisoned) PlanSquadPath(s);
        else { s.Waypoints.Clear(); s.WaypointIndex = 0; }
        s.CurrentCover = EvaluateCoverFor(s);
    }

    public void IssueGarrisonGroup(IEnumerable<string> squadIds, TrenchSegment primaryTrench)
    {
        var ids = squadIds.ToList();
        if (ids.Count == 0) return;

        var available = Trenches
            .Where(t => !t.IsDestroyed && t.Side == primaryTrench.Side && (t.OccupantSquadId is null || ids.Contains(t.OccupantSquadId)))
            .OrderBy(t => t.Center.DistanceTo(primaryTrench.Center))
            .ToList();

        foreach (var id in ids)
        {
            if (GetSquad(id) is { } man && available.Find(t => t.Suits(man.Def)) is { } free)
            {
                available.Remove(free);
                IssueGarrison(id, free.Id);
            }
            else
            {
                var sq = GetSquad(id);
                if (sq is null) continue;
                var facing = primaryTrench.Side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
                var spot = SlotPlanner.ReserveSpot(id, primaryTrench.Center, facing, sq.FootprintHalfWidth, sq.FootprintHalfDepth, this, $"garrison_{primaryTrench.Id}");
                IssueMove(id, spot, keepSlotReservation: true);
            }
        }
    }

    public void IssueAssault(string squadId, Vec2 targetPos, bool keepSlotReservation = false)
    {
        var s = GetSquad(squadId);
        if (s is null || !s.IsCombatEffective) return;
        if (!keepSlotReservation) SlotPlanner.Release(s.Id);
        CancelDigHastyTrench(s);
        LeaveTrench(s);
        s.Stance = UnitStance.Charge;
        s.Order = OrderKind.Assault;
        s.TargetSquadId = null;
        s.TargetPos = ClampToField(targetPos);
        PlanSquadPath(s);
        var dir = s.TargetPos - s.Position;
        if (dir.Length > 0.1f) s.Facing = dir.Normalized();
    }

    public void IssueStance(string squadId, UnitStance stance)
    {
        var s = GetSquad(squadId);
        if (s is null || !s.IsCombatEffective) return;
        s.Stance = stance;
        if (stance == UnitStance.FallBack)
        {
            SlotPlanner.Release(s.Id);
            CancelDigHastyTrench(s);
            LeaveTrench(s);
            s.Order = OrderKind.Move;
            s.TargetSquadId = null;
            s.TargetPos = new Vec2(s.Position.X, s.Side == Alliance.Entente ? -FieldHalfDepth + 6f : FieldHalfDepth - 6f);
            PlanSquadPath(s);
        }
    }

    private void PlanSquadPath(SquadState s)
    {
        s.March.Via = null;
        PlanRoute(s, s.TargetPos);
    }

    private void PlanRoute(SquadState s, Vec2 goal)
    {
        int SquadsUsing(int key)
        {
            int n = 0;
            foreach (var o in Squads)
                if (o.Id != s.Id && o.Side == s.Side && o.IsAlive && o.March.RouteGoal is not null && o.March.IsHeadingFor(key)) n++;
            return n;
        }
        BattlePathfinder.PlanPath(s.Position, goal, s, Layout, s.Waypoints, s.March.Passages, s.March.Via, SquadsUsing);
        s.WaypointIndex = 0;
        TrenchLine? startsIn = null, endsIn = null;
        if (!s.Def.Has(UnitTrait.WireCrusher) && !s.Def.Has(UnitTrait.ColossusTerror))
            foreach (var line in Layout.FireLines)
            {
                if (RouteBarriers.Region(line, s.Position) == 0) startsIn = line;
                if (RouteBarriers.Region(line, goal) == 0) endsIn = line;
            }
        s.March.StartRoute(s, goal, startsIn, endsIn);
    }

    /// <summary>Sends a squad already ordered to a trench there by way of a communication trench.</summary>
    public void RouteThrough(string squadId, TrenchLine communicationTrench)
    {
        var s = GetSquad(squadId);
        if (s is null || s.IsInTrench || s.Waypoints.Count == 0) return;
        s.March.Via = communicationTrench;
        PlanRoute(s, s.TargetPos);
    }
}

using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>AttackMove: go there, halting to fight whoever comes within good range.</summary>
public enum OrderIntent { None, Move, Attack, Garrison, Assault, AttackMove }

/// <summary>Move: open ground. Cover: a trench or shell hole. Stage: attack-move. Focus: fire on a squad. Charge: hand to hand.</summary>
public enum OrderMark { Move, Cover, Stage, Focus, Charge }

/// <summary>Where one squad would go, the trench it would man there, and the cover it would have.</summary>
public sealed record PlannedSpot(string SquadId, Vec2 At, string? TrenchId, CoverEstimate Cover);

/// <summary>What a right-click would do, worked out before it is given.</summary>
public sealed record OrderPlan(OrderIntent Intent, Vec2 At, IReadOnlyList<PlannedSpot> Spots, string? EnemyId = null, Vec2? Facing = null)
{
    public static readonly OrderPlan Nothing = new(OrderIntent.None, default, Array.Empty<PlannedSpot>());
}

/// <summary>
/// Works out what the selected squads would do on a right-click, and gives the order. The preview at the cursor and the
/// click share one plan, so what is shown is what happens. Pure C#.
/// </summary>
public static class OrderPlanner
{
    private const float TrenchReach = 1.7f, HoleSlack = 0.4f, HoleDetour = 1.6f, BehindTrench = 6f;

    /// <param name="enemyId">The enemy squad under the cursor, if any. It wins over the ground, trench or hole it stands on.</param>
    /// <param name="attackMove">Shift is held: fight on the way there.</param>
    public static OrderPlan Plan(BattleSim sim, Alliance side, IEnumerable<string> selected, Vec2 at, string? enemyId, bool attackMove = false)
    {
        var squads = Usable(sim, side, selected);
        if (squads.Count == 0) return OrderPlan.Nothing;
        // Guns fire only on a fire order; they do not run at the enemy.
        var fighters = squads.Where(s => !s.Def.Has(UnitTrait.Artillery)).ToList();
        if (enemyId is not null && sim.GetSquad(enemyId) is { IsAlive: true } enemy && enemy.Side != side)
            return fighters.Count == 0 ? OrderPlan.Nothing
                : new OrderPlan(OrderIntent.Attack, enemy.Position, fighters.Select(s => new PlannedSpot(s.Id, s.Position, null, default)).ToList(), enemyId);

        var trench = TrenchAt(sim, at);
        if (trench is not null && trench.Side == side) return Garrison(sim, side, squads, trench, at);
        if (attackMove && fighters.Count > 0) return Move(sim, side, squads, at) with { Intent = OrderIntent.AttackMove };
        if (trench is not null && fighters.Count > 0) return Assault(sim, side, fighters, trench);
        return Move(sim, side, squads, at);
    }

    /// <summary>A line dragged out on the ground: the squads side by side across it, looking along the drag.</summary>
    public static OrderPlan PlanLine(BattleSim sim, Alliance side, IEnumerable<string> selected, Vec2 from, Vec2 to, bool attackMove = false)
    {
        var squads = Usable(sim, side, selected);
        if (squads.Count == 0 || from.DistanceTo(to) < 0.1f) return OrderPlan.Nothing;
        var facing = (to - from).Normalized();
        var right = new Vec2(facing.Z, -facing.X);
        float spacing = LineSpacing(from.DistanceTo(to), squads.Count);
        squads = squads.OrderBy(s => s.Position.X * right.X + s.Position.Z * right.Z).ToList(); // nobody crosses over
        var spots = squads.Select((s, i) => Spot(sim, s, from + right * ((i - (squads.Count - 1) * 0.5f) * spacing))).ToList();
        bool fights = attackMove && squads.Any(s => !s.Def.Has(UnitTrait.Artillery));
        return new OrderPlan(fights ? OrderIntent.AttackMove : OrderIntent.Move, from, spots, Facing: facing);
    }

    /// <summary>The squad goes in hand to hand: it storms a trench, or has nothing to shoot with.</summary>
    public static bool IsCharge(OrderIntent intent, UnitDefinition def) =>
        intent == OrderIntent.Assault || (intent == OrderIntent.Attack && !def.HasRanged);

    /// <summary>The order a squad is carrying out, in the same terms as a plan.</summary>
    public static OrderIntent IntentOf(SquadState s) => s.Order switch
    {
        OrderKind.Move => s.IsAttackMove ? OrderIntent.AttackMove : OrderIntent.Move,
        OrderKind.Attack => OrderIntent.Attack,
        OrderKind.Garrison => OrderIntent.Garrison,
        OrderKind.Assault => OrderIntent.Assault,
        _ => OrderIntent.None,
    };

    /// <summary>The marker that stands for an order on the ground.</summary>
    public static OrderMark MarkOf(BattleSim sim, OrderIntent intent, UnitDefinition def, PlannedSpot spot) =>
        IsCharge(intent, def) ? OrderMark.Charge
        : intent == OrderIntent.Attack ? OrderMark.Focus
        : intent == OrderIntent.AttackMove ? OrderMark.Stage
        : IsCoverSpot(sim, def, spot) ? OrderMark.Cover : OrderMark.Move;

    /// <summary>The place is a trench, a pillbox or a shell hole the squad would settle in.</summary>
    public static bool IsCoverSpot(BattleSim sim, UnitDefinition def, PlannedSpot spot) =>
        spot.TrenchId is not null || (ShellHole.Suits(def) && ShellHole.At(sim, spot.At) is not null);

    public static float LineSpacing(float dragLength, int count) => Math.Clamp(dragLength / Math.Max(1, count), 5.5f, 11f);

    public static void Issue(BattleSim sim, OrderPlan plan)
    {
        switch (plan.Intent)
        {
            case OrderIntent.Attack:
                foreach (var s in plan.Spots) sim.IssueAttack(s.SquadId, plan.EnemyId!);
                break;
            case OrderIntent.Assault:
                Reserve(sim, plan);
                foreach (var s in plan.Spots) sim.IssueAssault(s.SquadId, s.At, keepSlotReservation: true);
                break;
            case OrderIntent.Move or OrderIntent.Garrison or OrderIntent.AttackMove:
                Reserve(sim, plan);
                sim.IssueGarrisons(plan.Spots.Where(s => s.TrenchId is not null).Select(s => (s.SquadId, s.TrenchId!)).ToList());
                foreach (var s in plan.Spots)
                    if (s.TrenchId is null)
                        sim.IssueMove(s.SquadId, s.At, plan.Facing, keepSlotReservation: true, attackMove: plan.Intent == OrderIntent.AttackMove
                            && sim.GetSquad(s.SquadId)?.Def.Has(UnitTrait.Artillery) == false);
                break;
        }
    }

    /// <summary>The trench or pillbox under a point, measured from where the trench really runs.</summary>
    public static TrenchSegment? TrenchAt(BattleSim sim, Vec2 at)
    {
        TrenchSegment? best = null;
        float nearest = float.MaxValue;
        foreach (var t in sim.Trenches)
        {
            if (t.IsDestroyed) continue;
            float off;
            if (t.Pillbox is { } box) off = box.Def.DistanceTo(at) - 1f; // before a trench running past it
            else
            {
                if (MathF.Abs(t.Center.X - at.X) > t.HalfWidth) continue;
                float centre = FormationLayout.FindFireLineFor(t, sim.Layout.FireLines)?.CenterZ(at.X) ?? t.Center.Z;
                off = MathF.Abs(at.Z - centre);
            }
            if (off > (t.IsPillbox ? -0.4f : TrenchReach) || off >= nearest) continue;
            (best, nearest) = (t, off);
        }
        return best;
    }

    private static List<SquadState> Usable(BattleSim sim, Alliance side, IEnumerable<string> selected) =>
        selected.Select(sim.GetSquad).OfType<SquadState>().Where(s => s.Side == side && s.IsCombatEffective)
            .OrderBy(s => s.Id, StringComparer.Ordinal).ToList();

    private static Vec2 FrontOf(Alliance side) => new(0f, side == Alliance.Entente ? 1f : -1f);

    private static PlannedSpot Spot(BattleSim sim, SquadState s, Vec2 at) => new(s.Id, at, null, sim.EstimateCover(s, at));

    private static OrderPlan Move(BattleSim sim, Alliance side, List<SquadState> squads, Vec2 at) =>
        new(OrderIntent.Move, at, OpenSpots(sim, side, squads, at));

    /// <summary>Places on open ground. Riflemen sent into a shell hole, or just beside one, settle in the middle of it.</summary>
    private static List<PlannedSpot> OpenSpots(BattleSim sim, Alliance side, List<SquadState> squads, Vec2 at)
    {
        var places = squads.Count == 1 ? new[] { at } : sim.SlotPlanner.PlanGroup(squads, at, FrontOf(side), sim);
        var ids = squads.Select(s => s.Id).ToHashSet();
        var used = new List<Vec2>();
        var spots = new List<PlannedSpot>();
        for (int i = 0; i < squads.Count; i++)
        {
            var place = places[i];
            if (ShellHole.Suits(squads[i].Def) && ShellHole.At(sim, place, HoleSlack) is { } hole)
            {
                var middle = new Vec2(hole.X, hole.Z);
                bool near = squads.Count == 1 || middle.DistanceTo(place) <= HoleDetour; // a group keeps its spacing
                if (near && !used.Contains(middle) && !IsTaken(sim, side, ids, middle)) place = middle;
            }
            used.Add(place);
            spots.Add(Spot(sim, squads[i], place));
        }
        return spots;
    }

    private static bool IsTaken(BattleSim sim, Alliance side, HashSet<string> moving, Vec2 at)
    {
        foreach (var s in sim.Squads)
        {
            if (s.Side != side || !s.IsCombatEffective || moving.Contains(s.Id)) continue;
            var goal = s.Order is OrderKind.Move or OrderKind.Garrison or OrderKind.Assault ? s.TargetPos : s.Position;
            if (goal.DistanceTo(at) < 2.5f) return true;
        }
        return false;
    }

    /// <summary>The trench clicked and then its free neighbours, each to the nearest squad; guns, tanks and whoever is left over halt behind it.</summary>
    private static OrderPlan Garrison(BattleSim sim, Alliance side, List<SquadState> squads, TrenchSegment trench, Vec2 at)
    {
        var ids = squads.Select(s => s.Id).ToHashSet();
        var waiting = squads.Where(s => s.Def.CanGarrison).ToList();
        var manned = new List<(SquadState Squad, TrenchSegment Trench)>();
        foreach (var t in sim.Trenches
            .Where(t => !t.IsDestroyed && t.Side == side && (t.OccupantSquadId is null || ids.Contains(t.OccupantSquadId)))
            .OrderBy(t => t == trench ? -1f : t.Center.DistanceTo(trench.Center)))
        {
            if (waiting.Where(s => t.Suits(s.Def)).MinBy(s => s.Position.DistanceTo(t.Center)) is not { } squad) continue;
            waiting.Remove(squad);
            manned.Add((squad, t));
            if (waiting.Count == 0) break;
        }
        for (bool changed = true; changed;)
        {
            changed = false;
            for (int a = 0; a < manned.Count; a++)
                for (int b = a + 1; b < manned.Count; b++)
                {
                    var (sa, ta) = manned[a];
                    var (sb, tb) = manned[b];
                    if (!tb.Suits(sa.Def) || !ta.Suits(sb.Def) || Walk(sa, tb) + Walk(sb, ta) + 0.05f >= Walk(sa, ta) + Walk(sb, tb)) continue;
                    (manned[a], manned[b]) = ((sb, ta), (sa, tb));
                    changed = true;
                }
        }
        var spots = manned.Select(m => new PlannedSpot(m.Squad.Id, m.Trench.Center, m.Trench.Id, sim.EstimateCover(m.Squad, m.Trench.Center, m.Trench))).ToList();
        var rest = squads.Where(s => manned.All(m => m.Squad != s)).ToList();
        if (rest.Count > 0) spots.AddRange(OpenSpots(sim, side, rest, at - FrontOf(side) * BehindTrench));
        return new OrderPlan(manned.Count > 0 ? OrderIntent.Garrison : OrderIntent.Move, at, spots);
    }

    private static float Walk(SquadState s, TrenchSegment t) => s.Position.DistanceTo(t.Center);

    private static OrderPlan Assault(BattleSim sim, Alliance side, List<SquadState> squads, TrenchSegment trench)
    {
        // An empty enemy pillbox is stormed up to its walls.
        var goal = trench.Center - FrontOf(side) * (trench.IsPillbox ? 5f : 0f);
        var places = squads.Count == 1 ? new[] { goal } : sim.SlotPlanner.PlanGroup(squads, goal, FrontOf(side), sim);
        return new OrderPlan(OrderIntent.Assault, goal, squads.Select((s, i) => Spot(sim, s, places[i])).ToList());
    }

    private static void Reserve(BattleSim sim, OrderPlan plan)
    {
        foreach (var s in plan.Spots) sim.SlotPlanner.Release(s.SquadId);
        foreach (var s in plan.Spots)
            if (s.TrenchId is null && sim.GetSquad(s.SquadId) is { } squad) sim.SlotPlanner.Pin(squad, plan.At, s.At);
    }
}

using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>The way and the places shown for an order not yet given, worked out again only when the plan really changes.</summary>
public sealed class OrderPreview
{
    private const int MaxRoutes = 6; // for a larger group the lines would only be a tangle
    private const float WorthReplanning = 0.6f;

    private sealed class Entry
    {
        public Vec2 Goal, From;
        public string? TrenchId;
        public OrderIntent Intent;
        public readonly List<Vec2> Route = new();
        public WorldSoldierSlot[] Men = Array.Empty<WorldSoldierSlot>();
    }

    private readonly Dictionary<string, Entry> _entries = new();

    public IReadOnlyList<Vec2>? RouteOf(BattleSim sim, OrderPlan plan, PlannedSpot spot) =>
        plan.Spots.Count <= MaxRoutes ? Get(sim, plan, spot)?.Route : null;

    public WorldSoldierSlot[] MenAt(BattleSim sim, OrderPlan plan, PlannedSpot spot) =>
        Get(sim, plan, spot)?.Men ?? Array.Empty<WorldSoldierSlot>();

    public void Clear() => _entries.Clear();

    private Entry? Get(BattleSim sim, OrderPlan plan, PlannedSpot spot)
    {
        if (sim.GetSquad(spot.SquadId) is not { } squad) return null;
        var goal = plan.Intent == OrderIntent.Attack ? plan.At : spot.At;
        if (_entries.TryGetValue(spot.SquadId, out var known) && known.TrenchId == spot.TrenchId && known.Intent == plan.Intent
            && known.Goal.DistanceTo(goal) < WorthReplanning && known.From.DistanceTo(squad.Position) < 1.5f) return known;

        var entry = new Entry { Goal = goal, From = squad.Position, TrenchId = spot.TrenchId, Intent = plan.Intent };
        _entries[spot.SquadId] = entry;
        if (plan.Spots.Count <= MaxRoutes) sim.PreviewRoute(squad, goal, entry.Route);
        if (plan.Intent is OrderIntent.Move or OrderIntent.Garrison) entry.Men = Places(sim, squad, spot);
        return entry;
    }

    /// <summary>Where the men would line up in the trench or lie in the hole; none on open ground.</summary>
    private static WorldSoldierSlot[] Places(BattleSim sim, SquadState squad, PlannedSpot spot)
    {
        uint seed = FormationLayout.Seed(squad.Id);
        if (spot.TrenchId is not null)
        {
            var trench = sim.Trenches.FirstOrDefault(t => t.Id == spot.TrenchId);
            return trench is null || trench.IsPillbox ? Array.Empty<WorldSoldierSlot>()
                : FormationLayout.BuildTrenchSlotsOnLine(squad.AliveModels, seed, trench, FormationLayout.FindFireLineFor(trench, sim.Layout.FireLines));
        }
        if (!ShellHole.Suits(squad.Def) || ShellHole.At(sim, spot.At) is not { } hole) return Array.Empty<WorldSoldierSlot>();
        return ShellHole.Places(hole, new Vec2(0f, squad.Side == Alliance.Entente ? 1f : -1f), squad.AliveModels, seed).Places;
    }
}

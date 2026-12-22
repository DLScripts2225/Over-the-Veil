namespace OverTheVeil.Battle;

/// <summary>
/// Picks where squads sent to an objective stand: as many as fit inside the capture radius, the rest in support
/// on their own side of it. Spots stay clear of wire, trench walls, structures and each other. Pure C#.
/// </summary>
public static class SectorSpots
{
    public readonly record struct Taken(Vec2 Spot, float HalfWidth, float HalfDepth);

    private const float RadiusMargin = 0.6f;   // squads settle up to about half a metre off their spot
    private const float SupportReach = 25f;
    private const float Spacing = 0.7f;
    private const float FloorSpacing = 0.15f;  // shoulder to shoulder along the floor
    private const float WallReach= 1.8f;      // centreline to the outside of the sandbags
    private const float Step = 0.5f;

    /// <summary>The ground a squad fills at a spot: its line in the open, or a thin row along a trench floor.</summary>
    public static Taken GroundAt(Vec2 spot, float halfWidth, float halfDepth) => SquadMarch.OnAnyFloor(spot)
        ? new Taken(spot, SquadMarch.FloorHalfWidth(halfWidth), SquadMarch.FloorHalfDepth)
        : new Taken(spot, halfWidth, halfDepth);

    /// <summary>The objective this spot is for, or null when the order is for somewhere else.</summary>
    public static Vec2? ObjectiveAt(BattleSim sim, Vec2 anchor)
    {
        foreach (var o in sim.Objectives)
            if (o.Position.DistanceTo(anchor) < 1.5f) return o.Position;
        return null;
    }

    public static Vec2? Find(Vec2 objective, Vec2 forward, float halfWidth, float halfDepth, IReadOnlyList<Taken> taken, BattleSim sim)
    {
        if (sim.Layout is not { } layout) return null;
        var middle = GroundAt(objective, halfWidth, halfDepth);
        if (IsFree(objective, middle.HalfWidth, middle.HalfDepth, taken, FloorSpacing)
            && ClearOfStructures(objective, middle.HalfWidth, middle.HalfDepth, layout)) return objective;

        float radius = sim.Rules.CaptureZoneRadius - RadiusMargin;
        if (AlongFloor(objective, radius, SquadMarch.FloorHalfWidth(halfWidth), taken, layout) is { } beside) return beside;
        // Fill the corners of the circle first, so that the middle does not use up the room for two.
        return Search(objective, radius, halfWidth, halfDepth, taken, layout, p => -MathF.Abs(p.X - objective.X))
            ?? Search(objective, SupportReach, halfWidth, halfDepth, taken, layout, p =>
            {
                float ahead = (p.X - objective.X) * forward.X + (p.Z - objective.Z) * forward.Z;
                return p.DistanceTo(objective) + (ahead > 0f ? 12f : 0f); // support from this side of the trench if there is room
            });
    }

    /// <summary>The nearest free stretch of the objective's own trench floor, to either side.</summary>
    private static Vec2? AlongFloor(Vec2 centre, float reach, float half, IReadOnlyList<Taken> taken, BattlefieldLayout layout)
    {
        foreach (var line in layout.FireLines)
        {
            if (!line.IsOnFloor(centre.X, centre.Z, 0.95f)) continue;
            for (float d = 0.1f; d <= reach; d += 0.1f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = centre.X + side * d;
                    var p = new Vec2(x, line.CenterZ(x));
                    if (p.DistanceTo(centre) > reach || MathF.Abs(x) + half > TrenchLines.HalfLength) continue;
                    bool floorAllAlong = line.IsOnFloor(x - half, line.CenterZ(x - half), 0.1f) && line.IsOnFloor(p.X, p.Z, 0.1f)
                        && line.IsOnFloor(x + half, line.CenterZ(x + half), 0.1f);
                    if (floorAllAlong && IsFree(p, half, SquadMarch.FloorHalfDepth, taken, FloorSpacing)) return p;
                }
        }
        return null;
    }

    private static Vec2? Search(Vec2 centre, float reach, float hw, float hd, IReadOnlyList<Taken> taken, BattlefieldLayout layout, Func<Vec2, float> cost)
    {
        Vec2? best = null;
        float bestCost = float.MaxValue;
        int n = (int)(reach / Step);
        for (int i = -n; i <= n; i++)
            for (int j = -n; j <= n; j++)
            {
                var p = new Vec2(centre.X + i * Step, centre.Z + j * Step);
                if (p.DistanceTo(centre) > reach) continue;
                float c = cost(p) + p.DistanceTo(centre) * 0.01f;
                if (c >= bestCost) continue;
                if (MathF.Abs(p.X) > BattleSim.FieldHalfWidth - hw || MathF.Abs(p.Z) > BattleSim.FieldHalfDepth - hd) continue;
                if (!IsFree(p, hw, hd, taken, Spacing) || !IsOpenGround(p, hw, hd, layout) || !ClearOfStructures(p, hw, hd, layout)) continue;
                best = p;
                bestCost = c;
            }
        return best;
    }

    private static bool IsFree(Vec2 p, float hw, float hd, IReadOnlyList<Taken> taken, float spacing)
    {
        foreach (var t in taken)
            if (SquadSlotPlanner.FootprintsOverlap(p, hw, hd, t.Spot, t.HalfWidth, t.HalfDepth, new Vec2(0f, 1f), new Vec2(1f, 0f), spacing)) return false;
        return true;
    }

    /// <summary>The whole footprint lies on one side of every fire trench, out of the wire and not blocking a gap in it.</summary>
    private static bool IsOpenGround(Vec2 p, float hw, float hd, BattlefieldLayout layout)
    {
        foreach (var gap in layout.WireGaps)
            if (MathF.Abs(p.X - gap.X) < hw + gap.HalfWidth && MathF.Abs(p.Z - gap.Z) < hd + 2.5f) return false;
        const int samples = 4;
        foreach (var line in layout.FireLines)
            for (int i = 0; i <= samples; i++)
            {
                float x = p.X - hw + 2f * hw * i / samples;
                if (MathF.Abs(x) <= TrenchLines.HalfLength && MathF.Abs(p.Z - line.CenterZ(x)) < hd + WallReach) return false;
            }
        for (int i = 0; i <= samples; i++)
            for (int j = -1; j <= 1; j++)
                if (layout.IsInWire(p.X - hw + 2f * hw * i / samples, p.Z + j * hd)) return false;
        return true;
    }

    private static bool ClearOfStructures(Vec2 p, float hw, float hd, BattlefieldLayout layout)
    {
        foreach (var pb in layout.Structures)
        {
            float r = MathF.Max(pb.Width, pb.Depth) * 0.5f + 0.6f;
            float dx = MathF.Max(0f, MathF.Abs(p.X - pb.X) - hw), dz = MathF.Max(0f, MathF.Abs(p.Z - pb.Z) - hd);
            if (dx * dx + dz * dz < r * r) return false;
        }
        return true;
    }
}

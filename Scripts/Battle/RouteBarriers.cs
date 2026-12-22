namespace OverTheVeil.Battle;

/// <summary>One way through a wire belt or fire trench. Key is negative when squads need not queue for it.</summary>
internal readonly record struct RoutePortal(Vec2 In, Vec2 Middle, Vec2 Out, int Key, float ExtraCost);

/// <summary>Something a route has to get through, with every way through it.</summary>
internal sealed record RouteBarrier(float OrderZ, RoutePortal[] Portals, TrenchLine Line, TrenchLine? StartsIn = null, TrenchLine? EndsIn = null);

/// <summary>
/// Lists the wire belts and fire trenches between two points in the order they are met, and picks the shortest
/// sequence of gaps and crossings through them. Pure C#.
/// </summary>
internal static class RouteBarriers
{
    public const int TrenchKeys = 100;      // portal keys from here up are trench crossings, below are wire gaps
    private const float WireOffset = BattlefieldLayout.WireOffset;
    private const float WireReach = 2.6f;
    private const float CutWireCost = 22f;  // metres of detour a squad accepts before it cuts its own way through
    private const float CrowdCost = 5f;     // per friendly squad already heading for the same gap
    private const float FlankCost = 25f;    // the edge of the field is a last resort
    private const float FloorCost = 1.8f;   // walking along a trench floor is that much slower than open ground
    private const float OpenFlankX = 49.5f; // the lines end short of here

    /// <summary>-1 or +1 = which side of the trench the point is on, 0 = on its floor.</summary>
    public static int Region(TrenchLine line, Vec2 p)
    {
        if (p.Z > line.MaxZ + 2f) return 1;
        if (p.Z < line.MinZ - 2f) return -1;
        if (line.IsOnFloor(p.X, p.Z, 0.95f)) return 0;
        return p.Z >= line.CenterZ(p.X) ? 1 : -1;
    }

    public static List<RouteBarrier> Between(Vec2 start, Vec2 goal, BattlefieldLayout layout, bool ignoreTrenches)
    {
        var barriers = new List<RouteBarrier>();
        float midX = (start.X + goal.X) * 0.5f;
        for (int i = 0; i < layout.FireLines.Length; i++)
        {
            var line = layout.FireLines[i];
            float StraightX(float z)
            {
                float dz = goal.Z - start.Z;
                return MathF.Abs(dz) < 0.1f ? midX : start.X + (goal.X - start.X) * Math.Clamp((z - start.Z) / dz, 0f, 1f);
            }

            int from = Region(line, start), to = Region(line, goal);
            if (from != to && !ignoreTrenches)
                barriers.Add(Trench(line, i, from, to, midX));

            float offset = line.FrontDir * WireOffset;
            bool fromFar = start.Z > line.CenterZ(start.X) + offset, toFar = goal.Z > line.CenterZ(goal.X) + offset;
            if (fromFar != toFar)
            {
                float x = StraightX(line.CenterZ(midX) + offset);
                bool insideBelt = layout.IsInWire(start.X, start.Z) || layout.IsInWire(goal.X, goal.Z);
                barriers.Add(Wire(line, layout, toFar ? 1f : -1f, x, offset, midX, insideBelt ? 3f : CutWireCost));
            }
        }
        float travel = goal.Z >= start.Z ? 1f : -1f;
        barriers.Sort((a, b) => ((a.OrderZ - b.OrderZ) * travel).CompareTo(0f));
        return barriers;
    }

    private static RouteBarrier Trench(TrenchLine line, int lineIndex, int from, int to, float midX)
    {
        float d = to > from ? 1f : -1f;
        var portals = new List<RoutePortal>();
        for (int c = 0; c < line.Crossings.Length; c++)
        {
            var x = line.Crossings[c];
            if (x.Side != 0) continue;
            var middle = new Vec2(x.X, x.Z);
            var reach = new Vec2(0f, d * TrenchCrossings.RampReach);
            portals.Add(new RoutePortal(from == 0 ? middle : middle - reach, middle, to == 0 ? middle : middle + reach, TrenchKeys + lineIndex * 20 + c, 0f));
        }
        if (from != 0 && to != 0) AddFlanks(portals, line, 0f);
        return new RouteBarrier(line.CenterZ(midX), portals.ToArray(), line, from == 0 ? line : null, to == 0 ? line : null);
    }

    private static RouteBarrier Wire(TrenchLine line, BattlefieldLayout layout, float d, float straightX, float offset, float midX, float cutCost)
    {
        var portals = new List<RoutePortal>();
        for (int g = 0; g < layout.WireGaps.Length; g++)
        {
            var gap = layout.WireGaps[g];
            if (MathF.Abs(gap.Z - line.CenterZ(gap.X) - offset) > 1f) continue;
            var middle = new Vec2(gap.X, gap.Z);
            var reach = new Vec2(0f, d * WireReach);
            portals.Add(new RoutePortal(middle - reach, middle, middle + reach, g, 0f));
        }
        var cut = new Vec2(straightX, line.CenterZ(straightX) + offset);
        portals.Add(new RoutePortal(cut, cut, cut, -1, cutCost));
        AddFlanks(portals, line, offset);
        return new RouteBarrier(line.CenterZ(midX) + offset, portals.ToArray(), line);
    }

    private static void AddFlanks(List<RoutePortal> portals, TrenchLine line, float offset)
    {
        foreach (float x in new[] { -OpenFlankX, OpenFlankX })
        {
            var p = new Vec2(x, line.CenterZ(x) + offset);
            portals.Add(new RoutePortal(p, p, p, -2, FlankCost));
        }
    }

    /// <summary>Shortest way through all barriers, counting other squads already using a gap as extra distance.</summary>
    public static RoutePortal[] Choose(Vec2 start, Vec2 goal, List<RouteBarrier> barriers, Func<int, int>? squadsUsing)
    {
        int n = barriers.Count;
        var chosen = new RoutePortal[n];
        if (n == 0) return chosen;
        var cost = new float[n][];
        var cameFrom = new int[n][];
        for (int b = 0; b < n; b++)
        {
            var portals = barriers[b].Portals;
            cost[b] = new float[portals.Length];
            cameFrom[b] = new int[portals.Length];
            for (int p = 0; p < portals.Length; p++)
            {
                float best = float.MaxValue;
                if (b == 0) best = start.DistanceTo(portals[p].In) * (barriers[0].StartsIn is null ? 1f : FloorCost);
                else
                    for (int q = 0; q < cost[b - 1].Length; q++)
                    {
                        float via = cost[b - 1][q] + barriers[b - 1].Portals[q].Out.DistanceTo(portals[p].In);
                        if (via < best) (best, cameFrom[b][p]) = (via, q);
                    }
                int crowd = portals[p].Key >= 0 && squadsUsing is not null ? squadsUsing(portals[p].Key) : 0;
                cost[b][p] = best + portals[p].In.DistanceTo(portals[p].Out) + portals[p].ExtraCost + crowd * CrowdCost;
            }
        }
        int last = 0;
        float toGoal = barriers[n - 1].EndsIn is null ? 1f : FloorCost;
        float Total(int p) => cost[n - 1][p] + barriers[n - 1].Portals[p].Out.DistanceTo(goal) * toGoal;
        for (int p = 1; p < cost[n - 1].Length; p++)
            if (Total(p) < Total(last)) last = p;
        for (int b = n - 1; b >= 0; b--)
        {
            chosen[b] = barriers[b].Portals[last];
            last = cameFrom[b][last];
        }
        return chosen;
    }
}

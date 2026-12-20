namespace OverTheVeil.Battle;

using OverTheVeil.Core;

/// <summary>
/// Lightweight order-time path planner around pillboxes and through barbed-wire breach gaps.
/// Called when an order is issued (or a route becomes blocked), never every simulation tick. Pure C#.
/// </summary>
public static class BattlePathfinder
{
    private const float WireBandHalfDepth = 1.9f;
    private const float MaxGapDetourDist = 20f;

    public static void PlanPath(Vec2 start, Vec2 goal, SquadState squad, BattlefieldLayout? layout, List<Vec2> outWaypoints)
    {
        outWaypoints.Clear();
        if (layout is null || start.DistanceTo(goal) < 1.5f)
        {
            outWaypoints.Add(goal);
            return;
        }

        var raw = new List<Vec2>(8) { start };

        // 1. Route through nearby barbed-wire breach gaps when crossing a fire line's wire belt.
        bool heavyCrusher = squad.Def.Has(UnitTrait.WireCrusher) || squad.Def.Has(UnitTrait.ColossusTerror);
        if (!heavyCrusher && layout.FireLines.Length > 0 && layout.WireGaps.Length > 0)
        {
            InsertWireGapDetours(start, goal, layout, raw);
        }
        raw.Add(goal);

        // 2. Bypass pillboxes along each segment using the shorter clear tangent side.
        float clearance = MathF.Min(squad.FootprintHalfWidth, 2.2f) + 0.9f;
        var detoured = new List<Vec2>(raw.Count + 6);
        for (int i = 0; i < raw.Count - 1; i++)
        {
            Vec2 a = raw[i];
            Vec2 b = raw[i + 1];
            if (detoured.Count == 0) detoured.Add(a);
            BypassPillboxes(a, b, layout.Pillboxes, clearance, detoured);
            detoured.Add(b);
        }

        // 3. Smooth sharp corners with one safe corner-cutting pass (preserving pillbox clearance).
        var smoothed = SmoothPath(detoured, layout.Pillboxes, clearance);

        // Omit start point so waypoint[0] is always the first steering target ahead.
        for (int i = 1; i < smoothed.Count; i++)
            outWaypoints.Add(smoothed[i]);
        if (outWaypoints.Count == 0)
            outWaypoints.Add(goal);
    }

    public static bool IsInNarrowCorridor(Vec2 pos, BattlefieldLayout? layout)
    {
        if (layout is null) return false;

        // Near a barbed-wire breach gap
        for (int i = 0; i < layout.WireGaps.Length; i++)
        {
            var gap = layout.WireGaps[i];
            if (MathF.Abs(pos.X - gap.X) <= gap.HalfWidth + 1.2f && MathF.Abs(pos.Z - gap.Z) <= 3.8f)
                return true;
        }

        // Inside a communication or sap trench
        for (int i = 0; i < layout.AuxLines.Length; i++)
        {
            var aux = layout.AuxLines[i];
            if (pos.X < aux.MinX - 2f || pos.X > aux.MaxX + 2f || pos.Z < aux.MinZ - 2f || pos.Z > aux.MaxZ + 2f)
                continue;
            var (d, _) = aux.Query(pos.X, pos.Z);
            if (d <= TrenchLines.TopHalfWidth + 0.8f)
                return true;
        }
        return false;
    }

    public static bool SegmentHitsPillbox(Vec2 a, Vec2 b, PillboxDef pb, float extraClearance)
    {
        float r = MathF.Max(pb.Width, pb.Depth) * 0.52f + extraClearance;
        float dx = b.X - a.X;
        float dz = b.Z - a.Z;
        float lenSq = dx * dx + dz * dz;
        if (lenSq < 1e-6f) return a.DistanceTo(new Vec2(pb.X, pb.Z)) < r;
        float t = Math.Clamp(((pb.X - a.X) * dx + (pb.Z - a.Z) * dz) / lenSq, 0f, 1f);
        float px = a.X + dx * t;
        float pz = a.Z + dz * t;
        float ex = pb.X - px;
        float ez = pb.Z - pz;
        return ex * ex + ez * ez < r * r;
    }

    private static void InsertWireGapDetours(Vec2 start, Vec2 goal, BattlefieldLayout layout, List<Vec2> raw)
    {
        // Collect fire-line wire bands crossed between start.Z and goal.Z, ordered along travel direction.
        float travelDir = goal.Z >= start.Z ? 1f : -1f;
        var crossings = new List<(float WireZ, WireGap Gap, float ApproachZ, float ExitZ)>();

        for (int i = 0; i < layout.FireLines.Length; i++)
        {
            var line = layout.FireLines[i];
            float crossZStart = line.CenterZ(start.X) + line.FrontDir * 5.6f;
            float crossZGoal = line.CenterZ(goal.X) + line.FrontDir * 5.6f;
            float minBand = MathF.Min(crossZStart, crossZGoal);
            float maxBand = MathF.Max(crossZStart, crossZGoal);

            float loZ = MathF.Min(start.Z, goal.Z);
            float hiZ = MathF.Max(start.Z, goal.Z);
            if (hiZ < minBand - WireBandHalfDepth || loZ > maxBand + WireBandHalfDepth) continue;

            // Approximate X where straight line crosses the wire band.
            float approxWireZ = (crossZStart + crossZGoal) * 0.5f;
            float dz = goal.Z - start.Z;
            float t = MathF.Abs(dz) > 1e-4f ? Math.Clamp((approxWireZ - start.Z) / dz, 0f, 1f) : 0.5f;
            float crossX = start.X + (goal.X - start.X) * t;

            // Only detour if straight crossing actually hits wire (not already through a gap).
            if (!layout.IsInWire(crossX, line.CenterZ(crossX) + line.FrontDir * 5.6f, WireBandHalfDepth))
                continue;

            WireGap? bestGap = null;
            float bestScore = float.MaxValue;
            for (int g = 0; g < layout.WireGaps.Length; g++)
            {
                var gap = layout.WireGaps[g];
                float expectedZ = line.CenterZ(gap.X) + line.FrontDir * 5.6f;
                if (MathF.Abs(gap.Z - expectedZ) > 3.5f) continue;
                float latDist = MathF.Abs(gap.X - crossX);
                if (latDist > MaxGapDetourDist) continue;
                float detourCost = latDist + MathF.Abs(gap.X - start.X) * 0.2f;
                if (detourCost < bestScore)
                {
                    bestScore = detourCost;
                    bestGap = gap;
                }
            }

            if (bestGap is { } bg)
            {
                float approachZ = bg.Z - travelDir * 2.4f;
                float exitZ = bg.Z + travelDir * 2.4f;
                // Only add waypoints that lie ahead of start and before goal.
                if ((bg.Z - start.Z) * travelDir > 0.5f && (goal.Z - bg.Z) * travelDir > 0.5f)
                    crossings.Add((bg.Z, bg, approachZ, exitZ));
            }
        }

        crossings.Sort((a, b) => ((a.WireZ - b.WireZ) * travelDir).CompareTo(0f));
        for (int i = 0; i < crossings.Count; i++)
        {
            var c = crossings[i];
            if ((c.ApproachZ - start.Z) * travelDir > 0.8f)
                raw.Add(new Vec2(c.Gap.X, c.ApproachZ));
            raw.Add(new Vec2(c.Gap.X, c.Gap.Z));
            if ((goal.Z - c.ExitZ) * travelDir > 0.8f)
                raw.Add(new Vec2(c.Gap.X, c.ExitZ));
        }
    }

    private static void BypassPillboxes(Vec2 a, Vec2 b, PillboxDef[]? pillboxes, float extraClearance, List<Vec2> outPts, int depth = 0)
    {
        if (pillboxes is null || pillboxes.Length == 0 || depth > 2) return;

        PillboxDef? closestHit = null;
        float closestT = float.MaxValue;
        float dx = b.X - a.X;
        float dz = b.Z - a.Z;
        float lenSq = dx * dx + dz * dz;
        if (lenSq < 1e-4f) return;

        for (int i = 0; i < pillboxes.Length; i++)
        {
            var pb = pillboxes[i];
            if (!SegmentHitsPillbox(a, b, pb, extraClearance)) continue;
            float t = Math.Clamp(((pb.X - a.X) * dx + (pb.Z - a.Z) * dz) / lenSq, 0f, 1f);
            if (t < closestT)
            {
                closestT = t;
                closestHit = pb;
            }
        }

        if (closestHit is not { } hit) return;

        float len = MathF.Sqrt(lenSq);
        float dirX = dx / len, dirZ = dz / len;
        float perpX = -dirZ, perpZ = dirX;
        float r = MathF.Max(hit.Width, hit.Depth) * 0.58f + extraClearance + 1.0f;

        Vec2 left = new(hit.X + perpX * r, hit.Z + perpZ * r);
        Vec2 right = new(hit.X - perpX * r, hit.Z - perpZ * r);

        // Choose side with shorter total detour that stays within field bounds and clear of other pillboxes.
        float leftScore = a.DistanceTo(left) + left.DistanceTo(b) + OutOfBoundsPenalty(left);
        float rightScore = a.DistanceTo(right) + right.DistanceTo(b) + OutOfBoundsPenalty(right);
        Vec2 chosen = leftScore <= rightScore ? left : right;
        chosen = new Vec2(
            Math.Clamp(chosen.X, -BattleSim.FieldHalfWidth + 2f, BattleSim.FieldHalfWidth - 2f),
            Math.Clamp(chosen.Z, -BattleSim.FieldHalfDepth + 2f, BattleSim.FieldHalfDepth - 2f));

        BypassPillboxes(a, chosen, pillboxes, extraClearance, outPts, depth + 1);
        outPts.Add(chosen);
        BypassPillboxes(chosen, b, pillboxes, extraClearance, outPts, depth + 1);
    }

    private static float OutOfBoundsPenalty(Vec2 p) =>
        (MathF.Abs(p.X) > BattleSim.FieldHalfWidth - 2f || MathF.Abs(p.Z) > BattleSim.FieldHalfDepth - 2f) ? 40f : 0f;

    private static List<Vec2> SmoothPath(List<Vec2> pts, PillboxDef[]? pillboxes, float extraClearance)
    {
        if (pts.Count <= 2) return pts;
        var res = new List<Vec2>(pts.Count * 2) { pts[0] };
        for (int i = 1; i < pts.Count - 1; i++)
        {
            Vec2 prev = pts[i - 1];
            Vec2 curr = pts[i];
            Vec2 next = pts[i + 1];
            Vec2 q1 = prev + (curr - prev) * 0.72f;
            Vec2 q2 = curr + (next - curr) * 0.28f;

            bool blocked = false;
            if (pillboxes is { Length: > 0 })
            {
                for (int p = 0; p < pillboxes.Length; p++)
                {
                    if (SegmentHitsPillbox(q1, q2, pillboxes[p], extraClearance * 0.85f))
                    {
                        blocked = true;
                        break;
                    }
                }
            }
            if (blocked)
            {
                res.Add(curr);
            }
            else
            {
                res.Add(q1);
                res.Add(q2);
            }
        }
        res.Add(pts[^1]);
        return res;
    }
}

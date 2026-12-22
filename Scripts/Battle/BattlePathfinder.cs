namespace OverTheVeil.Battle;

using OverTheVeil.Core;

/// <summary>
/// Plans a squad's route through wire gaps and trench crossings and around structures. Called when an order is given,
/// when its target moves, or when the squad is pushed off its route; never every tick. Pure C#.
/// </summary>
public static class BattlePathfinder
{
    /// <summary>A route under construction. Pinned points lie in a narrow place and are never smoothed away.</summary>
    private sealed class Draft
    {
        public readonly List<Vec2> Points = new();
        public readonly List<bool> Pinned = new();
        public readonly List<(int First, int Last, int Key, float GateX)> Narrow = new();

        public void Add(Vec2 p, bool pinned)
        {
            if (Points.Count > 0 && Points[^1].DistanceTo(p) < 0.05f) { Pinned[^1] |= pinned; return; }
            Points.Add(p);
            Pinned.Add(pinned);
        }
    }

    /// <param name="via">A communication trench to walk through on the way, if any.</param>
    /// <param name="squadsUsing">How many friendly squads are already heading for the gap with this key.</param>
    public static void PlanPath(Vec2 start, Vec2 goal, SquadState squad, BattlefieldLayout? layout, List<Vec2> outWaypoints,
        List<RoutePassage>? outPassages = null, TrenchLine? via = null, Func<int, int>? squadsUsing = null)
    {
        outWaypoints.Clear();
        outPassages?.Clear();
        if (layout is null || start.DistanceTo(goal) < 1.5f)
        {
            outWaypoints.Add(goal);
            return;
        }

        bool heavyCrusher = squad.Def.Has(UnitTrait.WireCrusher) || squad.Def.Has(UnitTrait.ColossusTerror);
        bool ignoreTrenches = squad.Def.Has(UnitTrait.TrenchCrosser);
        var draft = new Draft();
        draft.Add(start, false);
        if (heavyCrusher) draft.Add(goal, false);
        else if (via is not null && via.Segments.Count > 0)
        {
            var points = new List<Vec2> { new(via.Segments[0].AX, via.Segments[0].AZ) };
            foreach (var seg in via.Segments) points.Add(new Vec2(seg.BX, seg.BZ));
            if (start.DistanceTo(points[^1]) < start.DistanceTo(points[0])) points.Reverse();
            AddLeg(draft, start, points[0], layout, ignoreTrenches, squadsUsing);
            int first = draft.Points.Count - 1;
            foreach (var p in points) draft.Add(p, true);
            draft.Narrow.Add((first, draft.Points.Count - 1, -3, goal.X));
            AddLeg(draft, points[^1], goal, layout, ignoreTrenches, squadsUsing);
        }
        else AddLeg(draft, start, goal, layout, ignoreTrenches, squadsUsing);

        float clearance = MathF.Min(squad.FootprintHalfWidth, 2.2f) + 0.9f;
        // The pillbox a squad leaves, mans or storms does not stand in its own way.
        var solid = layout.Structures.Where(p => !p.Contains(start) && !p.Contains(goal)).ToArray();
        draft = Smooth(AvoidStructures(draft, solid, clearance), solid, clearance);

        // Waypoint 0 is the first point ahead, not the start.
        for (int i = 1; i < draft.Points.Count; i++) outWaypoints.Add(draft.Points[i]);
        if (outWaypoints.Count == 0) outWaypoints.Add(goal);
        if (outPassages is null) return;

        var left = new float[draft.Points.Count];
        for (int i = left.Length - 2; i >= 0; i--) left[i] = left[i + 1] + draft.Points[i].DistanceTo(draft.Points[i + 1]);
        foreach (var (first, last, key, gateX) in draft.Narrow)
            outPassages.Add(new RoutePassage(draft.Points[first], draft.Points[last], key, left[first], left[last], gateX));
    }

    private static void AddLeg(Draft draft, Vec2 start, Vec2 goal, BattlefieldLayout layout, bool ignoreTrenches, Func<int, int>? squadsUsing)
    {
        if (!ignoreTrenches)
            foreach (var line in layout.FireLines)
            {
                if (RouteBarriers.Region(line, start) != 0 || RouteBarriers.Region(line, goal) != 0) continue;
                int first = draft.Points.Count - 1;
                WalkFloor(draft, line, start.X, goal.X);
                draft.Add(goal, true);
                draft.Narrow.Add((first, draft.Points.Count - 1, -3, goal.X));
                return;
            }

        var barriers = RouteBarriers.Between(start, goal, layout, ignoreTrenches);
        var chosen = RouteBarriers.Choose(start, goal, barriers, squadsUsing);
        for (int i = 0; i < chosen.Length; i++)
        {
            var portal = chosen[i];
            if (portal.Key < 0) { draft.Add(portal.Middle, false); continue; }
            int first;
            if (barriers[i].StartsIn is { } startLine)
            {
                first = draft.Points.Count - 1;
                WalkFloor(draft, startLine, start.X, portal.Middle.X);
            }
            else
            {
                // Already in the mouth of the gap: do not walk back to its entrance.
                bool insideMouth = i == 0 && MathF.Abs(start.X - portal.Middle.X) < 1.3f
                    && MathF.Abs(start.Z - portal.Middle.Z) < MathF.Abs(portal.In.Z - portal.Middle.Z);
                // Between a trench and its own wire there is only room for a column, so stay in one from gap to gap.
                var line = barriers[i].Line;
                bool fromSameLine = i > 0
                    ? chosen[i - 1].Key >= 0 && ReferenceEquals(barriers[i - 1].Line, line)
                    : MathF.Abs(start.X) < TrenchLines.HalfLength && (start.Z - line.CenterZ(start.X)) * line.FrontDir is > 0f and < 5f;
                first = draft.Points.Count - 1;
                if (fromSameLine) WalkAlongside(draft, line, i > 0 ? chosen[i - 1].Out : start, portal.In);
                if (!insideMouth) draft.Add(portal.In, true);
                if (!fromSameLine) first = draft.Points.Count - 1;
            }
            draft.Add(portal.Middle, true);
            if (barriers[i].EndsIn is { } endLine)
            {
                WalkFloor(draft, endLine, portal.Middle.X, goal.X);
                draft.Add(goal, true);
            }
            else draft.Add(portal.Out, true);
            draft.Narrow.Add((first, draft.Points.Count - 1, portal.Key, portal.Middle.X));
        }
        draft.Add(goal, false);
    }

    /// <summary>Adds the bends of the trench floor between two x positions.</summary>
    private static void WalkFloor(Draft draft, TrenchLine line, float fromX, float toX)
    {
        var bends = new List<Vec2>();
        foreach (var s in line.Segments)
            if (s.AX > MathF.Min(fromX, toX) + 0.3f && s.AX < MathF.Max(fromX, toX) - 0.3f) bends.Add(new Vec2(s.AX, s.AZ));
        if (toX < fromX) bends.Reverse();
        foreach (var b in bends) draft.Add(b, true);
    }

    /// <summary>Follows the bends of a trench from one point beside it to another.</summary>
    private static void WalkAlongside(Draft draft, TrenchLine line, Vec2 from, Vec2 to)
    {
        const float step = 2.5f;
        int n = (int)(MathF.Abs(to.X - from.X) / step);
        float offFrom = from.Z - line.CenterZ(from.X), offTo = to.Z - line.CenterZ(to.X);
        if (MathF.Abs(offFrom) < 2.4f) offFrom = MathF.CopySign(2.4f, offTo); // step clear of the sandbags first
        for (int i = 1; i < n; i++)
        {
            float t = i / (float)n, x = from.X + (to.X - from.X) * t;
            draft.Add(new Vec2(x, line.CenterZ(x) + offFrom + (offTo - offFrom) * t), true);
        }
    }

    private static Draft AvoidStructures(Draft from, StructureDef[]? structures, float clearance)
    {
        var to = new Draft();
        var moved = new int[from.Points.Count];
        for (int i = 0; i < from.Points.Count; i++)
        {
            if (i > 0 && !from.Narrow.Exists(n => n.First < i && i <= n.Last))
            {
                var around = new List<Vec2>();
                BypassStructures(from.Points[i - 1], from.Points[i], structures, clearance, around);
                foreach (var p in around) to.Add(p, false);
            }
            to.Add(from.Points[i], from.Pinned[i]);
            moved[i] = to.Points.Count - 1;
        }
        foreach (var (first, last, key, gateX) in from.Narrow) to.Narrow.Add((moved[first], moved[last], key, gateX));
        return to;
    }

    public static bool SegmentHitsStructure(Vec2 a, Vec2 b, StructureDef pb, float extraClearance)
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

    private static void BypassStructures(Vec2 a, Vec2 b, StructureDef[]? structures, float extraClearance, List<Vec2> outPts, int depth = 0)
    {
        if (structures is null || structures.Length == 0 || depth > 2) return;

        StructureDef? closestHit = null;
        float closestT = float.MaxValue;
        float dx = b.X - a.X;
        float dz = b.Z - a.Z;
        float lenSq = dx * dx + dz * dz;
        if (lenSq < 1e-4f) return;

        for (int i = 0; i < structures.Length; i++)
        {
            var pb = structures[i];
            if (!SegmentHitsStructure(a, b, pb, extraClearance)) continue;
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

        // Choose side with shorter total detour that stays within field bounds and clear of other structures.
        float leftScore = a.DistanceTo(left) + left.DistanceTo(b) + OutOfBoundsPenalty(left);
        float rightScore = a.DistanceTo(right) + right.DistanceTo(b) + OutOfBoundsPenalty(right);
        Vec2 chosen = leftScore <= rightScore ? left : right;
        chosen = new Vec2(
            Math.Clamp(chosen.X, -BattleSim.FieldHalfWidth + 2f, BattleSim.FieldHalfWidth - 2f),
            Math.Clamp(chosen.Z, -BattleSim.FieldHalfDepth + 2f, BattleSim.FieldHalfDepth - 2f));

        BypassStructures(a, chosen, structures, extraClearance, outPts, depth + 1);
        outPts.Add(chosen);
        BypassStructures(chosen, b, structures, extraClearance, outPts, depth + 1);
    }

    private static float OutOfBoundsPenalty(Vec2 p) =>
        (MathF.Abs(p.X) > BattleSim.FieldHalfWidth - 2f || MathF.Abs(p.Z) > BattleSim.FieldHalfDepth - 2f) ? 40f : 0f;

    /// <summary>Rounds off the corners of the open parts of a route, keeping clear of structures.</summary>
    private static Draft Smooth(Draft from, StructureDef[]? structures, float clearance)
    {
        var to = new Draft();
        var moved = new int[from.Points.Count];
        for (int i = 0; i < from.Points.Count; i++)
        {
            var here = from.Points[i];
            bool corner = i > 0 && i < from.Points.Count - 1 && !from.Pinned[i];
            if (corner)
            {
                Vec2 q1 = from.Points[i - 1] + (here - from.Points[i - 1]) * 0.72f;
                Vec2 q2 = here + (from.Points[i + 1] - here) * 0.28f;
                if (structures is not null)
                    foreach (var pb in structures) corner &= !SegmentHitsStructure(q1, q2, pb, clearance * 0.85f);
                if (corner)
                {
                    to.Add(q1, false);
                    to.Add(q2, false);
                }
            }
            if (!corner) to.Add(here, from.Pinned[i]);
            moved[i] = to.Points.Count - 1;
        }
        foreach (var (first, last, key, gateX) in from.Narrow) to.Narrow.Add((moved[first], moved[last], key, gateX));
        return to;
    }
}

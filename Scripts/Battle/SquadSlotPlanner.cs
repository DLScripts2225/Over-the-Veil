namespace OverTheVeil.Battle;

/// <summary>
/// Reserves non-overlapping destination spots across an objective's frontage (wrapping overflow
/// into staggered rear lines) so multiple squads sent to one place keep their own ground. Pure C#.
/// </summary>
public sealed class SquadSlotPlanner
{
    private sealed class Reservation
    {
        public string SquadId = "";
        public string GroupKey = "";
        public Vec2 Anchor;
        public Vec2 Spot;
        public float HalfWidth;
        public float HalfDepth;
        public int LineIndex;
        public int SlotIndex;
    }

    private readonly Dictionary<string, Reservation> _bySquad = new();
    private const float LateralGap = 1.2f;
    private const float DepthGap = 1.6f;

    public bool TryGetReserved(string squadId, out Vec2 spot)
    {
        if (_bySquad.TryGetValue(squadId, out var r))
        {
            spot = r.Spot;
            return true;
        }
        spot = default;
        return false;
    }

    public void Release(string squadId) => _bySquad.Remove(squadId);

    public void ReleaseGroup(string groupKey)
    {
        if (string.IsNullOrEmpty(groupKey)) return;
        var toRemove = new List<string>();
        foreach (var (id, r) in _bySquad)
            if (r.GroupKey == groupKey) toRemove.Add(id);
        foreach (var id in toRemove) _bySquad.Remove(id);
    }

    public void Clear() => _bySquad.Clear();

    /// <summary>
    /// Reserves or returns the existing non-overlapping spot for <paramref name="squadId"/> near
    /// <paramref name="anchor"/>. A reservation stays pinned until the squad is released or changes group.
    /// </summary>
    public Vec2 ReserveSpot(
        string squadId,
        Vec2 anchor,
        Vec2 facing,
        float halfWidth,
        float halfDepth,
        BattleSim sim,
        string groupKey = "")
    {
        if (_bySquad.TryGetValue(squadId, out var existing)
            && existing.GroupKey == groupKey
            && existing.Anchor.DistanceTo(anchor) < 1.5f)
        {
            return existing.Spot;
        }

        _bySquad.Remove(squadId);

        var fwd = facing.LengthSq > 1e-4f ? facing.Normalized() : new Vec2(0f, 1f);
        var right = new Vec2(fwd.Z, -fwd.X);

        // At an objective, what counts is who stands inside the capture radius.
        if (SectorSpots.ObjectiveAt(sim, anchor) is { } objective)
        {
            var taken = new List<SectorSpots.Taken>();
            foreach (var r in _bySquad.Values)
                if (sim.GetSquad(r.SquadId) is { IsCombatEffective: true }) taken.Add(SectorSpots.GroundAt(r.Spot, r.HalfWidth, r.HalfDepth));
            if (SectorSpots.Find(objective, fwd, halfWidth, halfDepth, taken, sim) is { } spot)
            {
                _bySquad[squadId] = new Reservation
                {
                    SquadId = squadId, GroupKey = groupKey, Anchor = anchor, Spot = spot, HalfWidth = halfWidth, HalfDepth = halfDepth,
                };
                return spot;
            }
        }

        // Compute cell spacing large enough for this squad and typical active neighbors.
        float maxNeighborW = halfWidth;
        float maxNeighborD = halfDepth;
        foreach (var r in _bySquad.Values)
        {
            if (r.Anchor.DistanceTo(anchor) < 18f)
            {
                maxNeighborW = MathF.Max(maxNeighborW, r.HalfWidth);
                maxNeighborD = MathF.Max(maxNeighborD, r.HalfDepth);
            }
        }
        float stepX = halfWidth + maxNeighborW + LateralGap;
        float stepZ = halfDepth + maxNeighborD + DepthGap;

        // First line fits up to 3 squads wide across objective frontage; overflow wraps to rear lines.
        const int maxPerLine = 3;
        int[] colOrder = { 0, -1, 1 };

        Vec2 bestSpot = ClampAndNudge(anchor, halfWidth, halfDepth, sim);
        int chosenLine = 0, chosenSlot = 0;
        bool found = false;

        for (int line = 0; line < 5 && !found; line++)
        {
            // Slight alternating stagger on rear lines keeps clear sightlines and avoids rigid blocks.
            float stagger = (line & 1) == 1 ? stepX * 0.18f : 0f;
            int slotsInLine = line < 3 ? maxPerLine : 4;
            for (int k = 0; k < slotsInLine; k++)
            {
                int col = k < colOrder.Length ? colOrder[k] : (k % 2 == 0 ? k / 2 : -(k / 2 + 1));
                Vec2 candidate = anchor + right * (col * stepX + stagger) - fwd * (line * stepZ);
                candidate = ClampAndNudge(candidate, halfWidth, halfDepth, sim);

                if (IsClear(candidate, halfWidth, halfDepth, fwd, right, squadId, sim))
                {
                    bestSpot = candidate;
                    chosenLine = line;
                    chosenSlot = k;
                    found = true;
                    break;
                }
            }
        }

        if (!found)
        {
            // Fallback spiral search with guaranteed unique offset.
            for (int i = 1; i <= 24; i++)
            {
                float angle = i * 2.39996f; // golden angle
                float radius = (halfWidth + halfDepth) * 0.65f + i * 1.4f;
                Vec2 candidate = ClampAndNudge(anchor + new Vec2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius), halfWidth, halfDepth, sim);
                if (IsClear(candidate, halfWidth, halfDepth, fwd, right, squadId, sim))
                {
                    bestSpot = candidate;
                    break;
                }
            }
        }

        _bySquad[squadId] = new Reservation
        {
            SquadId = squadId,
            GroupKey = groupKey,
            Anchor = anchor,
            Spot = bestSpot,
            HalfWidth = halfWidth,
            HalfDepth = halfDepth,
            LineIndex = chosenLine,
            SlotIndex = chosenSlot,
        };
        return bestSpot;
    }

    /// <summary>Holds a planned spot for a squad, so later groups keep clear of it.</summary>
    public void Pin(SquadState s, Vec2 anchor, Vec2 spot) => _bySquad[s.Id] = new Reservation
    {
        SquadId = s.Id, GroupKey = "order", Anchor = anchor, Spot = spot, HalfWidth = s.FootprintHalfWidth, HalfDepth = s.FootprintHalfDepth,
    };

    /// <summary>
    /// Spots for squads sent somewhere together, in the order given: rows centred on the anchor, or the capture ground of
    /// an objective, each spot going to the squad nearest to it. Only a plan; nothing stays reserved.
    /// </summary>
    public Vec2[] PlanGroup(IReadOnlyList<SquadState> squads, Vec2 anchor, Vec2 facing, BattleSim sim)
    {
        var before = _bySquad.ToArray();
        foreach (var s in squads) _bySquad.Remove(s.Id);
        var fwd = facing.Normalized();
        var right = new Vec2(fwd.Z, -fwd.X);
        var order = Enumerable.Range(0, squads.Count).OrderBy(i => squads[i].Position.X * right.X + squads[i].Position.Z * right.Z).ToArray();
        var spots = new Vec2[squads.Count];
        float halfWidth = squads.Max(s => s.FootprintHalfWidth), halfDepth = squads.Max(s => s.FootprintHalfDepth);
        bool atObjective = SectorSpots.ObjectiveAt(sim, anchor) is not null;
        int perRow = squads.Count <= 6 ? 3 : 4, rows = (squads.Count + perRow - 1) / perRow;
        for (int n = 0; n < squads.Count; n++)
        {
            var s = squads[order[n]];
            Vec2 at = anchor;
            if (!atObjective)
            {
                int row = n / perRow, inRow = Math.Min(perRow, squads.Count - row * perRow);
                at = anchor + right * ((n % perRow - (inRow - 1) * 0.5f) * (halfWidth * 2f + LateralGap))
                    + fwd * (((rows - 1) * 0.5f - row) * (halfDepth * 2f + DepthGap));
                at = ClampAndNudge(at, halfWidth, halfDepth, sim);
            }
            if (!atObjective) at = NearestClear(s, at, fwd, right, sim) ?? at;
            else at = ReserveSpot(s.Id, at, fwd, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, "order");
            spots[order[n]] = at;
            Pin(s, anchor, at);
        }
        _bySquad.Clear();
        foreach (var (id, r) in before) _bySquad[id] = r;

        // Swap places wherever that saves walking, between squads that take up about the same ground.
        for (bool changed = true; changed;)
        {
            changed = false;
            for (int a = 0; a < spots.Length; a++)
                for (int b = a + 1; b < spots.Length; b++)
                {
                    Vec2 pa = squads[a].Position, pb = squads[b].Position;
                    if (MathF.Abs(squads[a].FootprintHalfWidth - squads[b].FootprintHalfWidth) > 0.5f
                        || MathF.Abs(squads[a].FootprintHalfDepth - squads[b].FootprintHalfDepth) > 0.5f
                        || pa.DistanceTo(spots[b]) + pb.DistanceTo(spots[a]) + 0.05f >= pa.DistanceTo(spots[a]) + pb.DistanceTo(spots[b])) continue;
                    (spots[a], spots[b]) = (spots[b], spots[a]);
                    changed = true;
                }
        }
        return spots;
    }

    /// <summary>The spot itself if nobody else holds it, or else the free ground nearest to it.</summary>
    private Vec2? NearestClear(SquadState s, Vec2 wanted, Vec2 fwd, Vec2 right, BattleSim sim)
    {
        if (IsClear(wanted, s.FootprintHalfWidth, s.FootprintHalfDepth, fwd, right, s.Id, sim)) return wanted;
        for (float r = 1.5f; r <= 24f; r += 1.5f)
            for (int i = 0; i < 16; i++)
            {
                var (sin, cos) = MathF.SinCos(i * MathF.Tau / 16f);
                var at = ClampAndNudge(wanted + right * (cos * r) + fwd * (sin * r), s.FootprintHalfWidth, s.FootprintHalfDepth, sim);
                if (IsClear(at, s.FootprintHalfWidth, s.FootprintHalfDepth, fwd, right, s.Id, sim)) return at;
            }
        return null;
    }

    private bool IsClear(Vec2 candidate, float hw, float hd, Vec2 fwd, Vec2 right, string selfId, BattleSim sim)
    {
        // Reject overlaps with structures
        if (sim.Layout?.Structures is { Length: > 0 } pbs)
        {
            for (int i = 0; i < pbs.Length; i++)
            {
                var pb = pbs[i];
                float minR = MathF.Max(pb.Width, pb.Depth) * 0.55f + MathF.Max(hw, hd) * 0.45f + 0.6f;
                float dx = candidate.X - pb.X;
                float dz = candidate.Z - pb.Z;
                if (dx * dx + dz * dz < minR * minR) return false;
            }
        }

        // Reject overlaps with other active reservations using oriented footprint extent.
        foreach (var (otherId, r) in _bySquad)
        {
            if (otherId == selfId) continue;
            var otherSq = sim.GetSquad(otherId);
            if (otherSq is null || !otherSq.IsCombatEffective) continue;
            if (FootprintsOverlap(candidate, hw, hd, r.Spot, r.HalfWidth, r.HalfDepth, fwd, right, 1.0f))
                return false;
            Vec2 delta = candidate - r.Spot;
            float dist = delta.Length;
            if (dist < 1e-4f) return false;
            Vec2 dir = delta * (1f / dist);
            float dR = MathF.Abs(dir.X * right.X + dir.Z * right.Z);
            float dF = MathF.Abs(dir.X * fwd.X + dir.Z * fwd.Z);
            float minDiag = dR * (hw + r.HalfWidth) + dF * (hd + r.HalfDepth) + 1.0f;
            if (dist < minDiag) return false;
        }
        return true;
    }

    public static bool FootprintsOverlap(
        Vec2 aPos, float aHw, float aHd,
        Vec2 bPos, float bHw, float bHd,
        Vec2 fwd, Vec2 right, float extraGap = 0f)
    {
        Vec2 delta = aPos - bPos;
        float distLat = MathF.Abs(delta.X * right.X + delta.Z * right.Z);
        float distFwd = MathF.Abs(delta.X * fwd.X + delta.Z * fwd.Z);
        return distLat < (aHw + bHw + extraGap) && distFwd < (aHd + bHd + extraGap);
    }

    private static Vec2 ClampAndNudge(Vec2 p, float hw, float hd, BattleSim sim)
    {
        float x = p.X, z = p.Z;
        if (sim.Layout?.Structures is { Length: > 0 } pbs)
        {
            for (int i = 0; i < pbs.Length; i++)
            {
                var pb = pbs[i];
                float minR = MathF.Max(pb.Width, pb.Depth) * 0.6f + MathF.Max(hw, hd) * 0.45f + 0.8f;
                float dx = x - pb.X;
                float dz = z - pb.Z;
                float dSq = dx * dx + dz * dz;
                if (dSq < minR * minR)
                {
                    float d = MathF.Sqrt(MathF.Max(dSq, 1e-4f));
                    x = pb.X + (dx / d) * minR;
                    z = pb.Z + (dz / d) * minR;
                }
            }
        }
        float maxX = MathF.Max(1f, BattleSim.FieldHalfWidth - hw * 0.5f);
        float maxZ = MathF.Max(1f, BattleSim.FieldHalfDepth - hd * 0.5f);
        return new Vec2(Math.Clamp(x, -maxX, maxX), Math.Clamp(z, -maxZ, maxZ));
    }
}

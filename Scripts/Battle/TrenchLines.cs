namespace OverTheVeil.Battle;

/// <summary>One straight piece of a zigzag trench centreline (XZ plane).</summary>
public readonly record struct TrenchSeg(float AX, float AZ, float BX, float BZ, bool IsBay)
{
    public float Length => MathF.Sqrt((BX - AX) * (BX - AX) + (BZ - AZ) * (BZ - AZ));
}

/// <summary>
/// A WWI fire trench: crenellated plan of fire bays joined by angled traverses, so a shell
/// burst or enfilading fire can't sweep the whole line. Pure C# geometry, shared by terrain carve,
/// revetment placement and tests.
/// </summary>
public sealed class TrenchLine
{
    public float BaseZ { get; }
    /// <summary>+1 when the enemy lies toward +Z (parapet on the +Z lip), -1 otherwise.</summary>
    public float FrontDir { get; }
    public IReadOnlyList<TrenchSeg> Segments => _segs;

    private readonly TrenchSeg[] _segs;

    public TrenchLine(float baseZ, float frontDir)
    {
        BaseZ = baseZ;
        FrontDir = frontDir;
        _segs = BuildSegments(baseZ);
    }

    private static TrenchSeg[] BuildSegments(float baseZ)
    {
        const float a = TrenchLines.Amplitude, bay = TrenchLines.BayLength, trav = TrenchLines.TraverseLength;
        float period = 2f * (bay + trav);
        float lo = -TrenchLines.HalfLength, hi = TrenchLines.HalfLength;

        // One period starting at x0: bay(+A), traverse down, bay(-A), traverse up. x = 0 sits mid-bay.
        var pts = new List<(float X, float Z, bool BayAfter)>();
        float x0 = -bay * 0.5f - period * MathF.Ceiling((hi + bay) / period);
        while (x0 < hi + period)
        {
            pts.Add((x0, baseZ + a, true));
            pts.Add((x0 + bay, baseZ + a, false));
            pts.Add((x0 + bay + trav, baseZ - a, true));
            pts.Add((x0 + 2f * bay + trav, baseZ - a, false));
            x0 += period;
        }

        var segs = new List<TrenchSeg>();
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            var (ax, az, isBay) = pts[i];
            var (bx, bz, _) = pts[i + 1];
            if (bx <= lo || ax >= hi) continue;
            // Clip to the line's extent (x is monotonic along the polyline).
            if (ax < lo) { az += (bz - az) * (lo - ax) / (bx - ax); ax = lo; }
            if (bx > hi) { bz = az + (bz - az) * (hi - ax) / (bx - ax); bx = hi; }
            segs.Add(new TrenchSeg(ax, az, bx, bz, isBay));
        }
        return segs.ToArray();
    }

    /// <summary>Distance from (x,z) to the centreline, and which side (+1 = +Z side) the point is on.</summary>
    public (float Dist, float Side) Query(float x, float z)
    {
        // Segments are sorted by x; binary search the one under x, then check neighbours.
        int lo = 0, hi = _segs.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (_segs[mid].BX < x) lo = mid + 1; else hi = mid;
        }

        float best = float.MaxValue, side = 1f;
        for (int i = Math.Max(0, lo - 2); i <= Math.Min(_segs.Length - 1, lo + 2); i++)
        {
            var s = _segs[i];
            float dx = s.BX - s.AX, dz = s.BZ - s.AZ;
            float t = Math.Clamp(((x - s.AX) * dx + (z - s.AZ) * dz) / (dx * dx + dz * dz), 0f, 1f);
            float px = s.AX + dx * t, pz = s.AZ + dz * t;
            float d = MathF.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
            if (d < best)
            {
                best = d;
                // Cross product sign: which side of the segment direction (+X-ish) the point lies.
                float cross = dx * (z - s.AZ) - dz * (x - s.AX);
                side = cross >= 0f ? 1f : -1f;
            }
        }
        return (best, side);
    }

    /// <summary>Centreline Z at x (for placing things on the trench floor).</summary>
    public float CenterZ(float x)
    {
        foreach (var s in _segs)
            if (x <= s.BX)
            {
                float t = s.BX > s.AX ? Math.Clamp((x - s.AX) / (s.BX - s.AX), 0f, 1f) : 0f;
                return s.AZ + (s.BZ - s.AZ) * t;
            }
        return BaseZ;
    }
}

/// <summary>Cross-section constants and the four Verdun fire-trench lines (matches BattleSim layout).</summary>
public static class TrenchLines
{
    public const float FloorHalfWidth = 0.72f;
    public const float TopHalfWidth = 1.12f;
    public const float Depth = 1.35f;
    public const float Amplitude = 0.85f;
    public const float BayLength = 3.5f;
    public const float TraverseLength = 2.0f; // period = 11 m, so x = -22, 0, 22 are all mid-bay
    public const float HalfLength = 47f;

    public static readonly TrenchLine[] All =
    {
        new(-28f, 1f), new(-15f, 1f), // Entente: enemy to the north (+Z)
        new(15f, -1f), new(28f, -1f), // Central Powers: enemy to the south (-Z)
    };
}

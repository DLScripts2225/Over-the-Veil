namespace OverTheVeil.Battle;

public enum TrenchKind { FireTrench, Communication, Sap }

/// <summary>One straight piece of a zigzag trench centreline (XZ plane).</summary>
public readonly record struct TrenchSeg(float AX, float AZ, float BX, float BZ, bool IsBay)
{
    public float Length => MathF.Sqrt((BX - AX) * (BX - AX) + (BZ - AZ) * (BZ - AZ));
}

/// <summary>
/// A WWI trench polyline: crenellated fire bays joined by angled traverses, or zigzag communication
/// and sap trenches. Pure C# geometry shared by terrain carve, revetment placement, minimap, and tests.
/// </summary>
public sealed class TrenchLine
{
    public float BaseZ { get; }
    /// <summary>+1 when the enemy lies toward +Z (parapet on the +Z lip), -1 otherwise.</summary>
    public float FrontDir { get; }
    public TrenchKind Kind { get; }
    public float MinX { get; }
    public float MaxX { get; }
    public float MinZ { get; }
    public float MaxZ { get; }
    public float? GapStartX { get; }
    public float? GapEndX { get; }
    public IReadOnlyList<TrenchSeg> Segments => _segs;
    /// <summary>Ramps, breaks and side-trench mouths where men can get in and out (fire trenches only).</summary>
    public TrenchCrossing[] Crossings { get; internal set; } = Array.Empty<TrenchCrossing>();

    private readonly TrenchSeg[] _segs;
    private readonly bool _monotonicX;
    private readonly bool _hasBreak;

    public TrenchLine(float baseZ, float frontDir)
        : this(baseZ, frontDir, TrenchKind.FireTrench, BuildDefaultSegments(baseZ), true, null, null)
    {
    }

    public TrenchLine(
        float baseZ,
        float frontDir,
        TrenchKind kind,
        TrenchSeg[] segs,
        bool monotonicX = false,
        float? gapStartX = null,
        float? gapEndX = null)
    {
        BaseZ = baseZ;
        FrontDir = frontDir;
        Kind = kind;
        _segs = segs;
        _monotonicX = monotonicX;
        GapStartX = gapStartX;
        GapEndX = gapEndX;
        _hasBreak = gapStartX.HasValue;
        if (kind == TrenchKind.FireTrench) Crossings = TrenchCrossings.Find(segs);

        if (segs.Length == 0)
        {
            MinX = MaxX = 0f;
            MinZ = MaxZ = baseZ;
            return;
        }

        float minX = float.MaxValue, maxX = float.MinValue;
        float minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var s in segs)
        {
            minX = MathF.Min(minX, MathF.Min(s.AX, s.BX));
            maxX = MathF.Max(maxX, MathF.Max(s.AX, s.BX));
            minZ = MathF.Min(minZ, MathF.Min(s.AZ, s.BZ));
            maxZ = MathF.Max(maxZ, MathF.Max(s.AZ, s.BZ));
        }
        MinX = minX;
        MaxX = maxX;
        MinZ = minZ;
        MaxZ = maxZ;
    }

    private static TrenchSeg[] BuildDefaultSegments(float baseZ)
    {
        const float a = TrenchLines.Amplitude, bay = TrenchLines.BayLength, trav = TrenchLines.TraverseLength;
        float period = 2f * (bay + trav);
        float lo = -TrenchLines.HalfLength, hi = TrenchLines.HalfLength;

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
            if (ax < lo) { az += (bz - az) * (lo - ax) / (bx - ax); ax = lo; }
            if (bx > hi) { bz = az + (bz - az) * (hi - ax) / (bx - ax); bx = hi; }
            segs.Add(new TrenchSeg(ax, az, bx, bz, isBay));
        }
        return segs.ToArray();
    }

    /// <summary>Builds a crenellated zigzag fire trench following a smooth curve/salient in Z.</summary>
    public static TrenchLine BuildCurvedFireLine(
        float baseZ,
        float frontDir,
        float halfLen,
        float bayLen,
        float travLen,
        float amp,
        float phaseOffset,
        Func<float, float> curveZ,
        float? gapStartX = null,
        float? gapEndX = null)
    {
        float period = 2f * (bayLen + travLen);
        float lo = -halfLen, hi = halfLen;

        var pts = new List<(float X, float Z, bool BayAfter)>();
        float x0 = -bayLen * 0.5f + phaseOffset - period * MathF.Ceiling((hi + bayLen + MathF.Abs(phaseOffset)) / period);
        while (x0 < hi + period)
        {
            pts.Add((x0, baseZ + curveZ(x0) + amp, true));
            pts.Add((x0 + bayLen, baseZ + curveZ(x0 + bayLen) + amp, false));
            pts.Add((x0 + bayLen + travLen, baseZ + curveZ(x0 + bayLen + travLen) - amp, true));
            pts.Add((x0 + 2f * bayLen + travLen, baseZ + curveZ(x0 + 2f * bayLen + travLen) - amp, false));
            x0 += period;
        }

        var segs = new List<TrenchSeg>();
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            var (ax, az, isBay) = pts[i];
            var (bx, bz, _) = pts[i + 1];
            if (bx <= lo || ax >= hi) continue;
            if (ax < lo) { az += (bz - az) * (lo - ax) / (bx - ax); ax = lo; }
            if (bx > hi) { bz = az + (bz - az) * (hi - ax) / (bx - ax); bx = hi; }

            if (gapStartX.HasValue && gapEndX.HasValue)
            {
                float midX = (ax + bx) * 0.5f;
                if (midX > gapStartX.Value && midX < gapEndX.Value) continue;
            }
            segs.Add(new TrenchSeg(ax, az, bx, bz, isBay));
        }

        return new TrenchLine(baseZ, frontDir, TrenchKind.FireTrench, segs.ToArray(), monotonicX: true, gapStartX, gapEndX);
    }

    /// <summary>Builds a zigzag communication or forward sap trench between two points.</summary>
    public static TrenchLine BuildConnectorLine(
        float x0, float z0, float x1, float z1,
        TrenchKind kind, float zigzagAmp, float segLen)
    {
        float dx = x1 - x0, dz = z1 - z0;
        float dist = MathF.Sqrt(dx * dx + dz * dz);
        int steps = Math.Max(2, (int)MathF.Round(dist / Math.Max(1.5f, segLen)));
        float nx = dist > 1e-4f ? -dz / dist : 1f;
        float nz = dist > 1e-4f ? dx / dist : 0f;

        var pts = new (float X, float Z)[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            float side = (i == 0 || i == steps) ? 0f : (i % 2 == 0 ? zigzagAmp : -zigzagAmp);
            pts[i] = (x0 + dx * t + nx * side, z0 + dz * t + nz * side);
        }

        var segs = new TrenchSeg[steps];
        for (int i = 0; i < steps; i++)
            segs[i] = new TrenchSeg(pts[i].X, pts[i].Z, pts[i + 1].X, pts[i + 1].Z, IsBay: false);

        float frontDir = dz >= 0f ? 1f : -1f;
        return new TrenchLine((z0 + z1) * 0.5f, frontDir, kind, segs, monotonicX: false);
    }

    /// <summary>Distance from (x,z) to the centreline, and which side (+1 = +Z side) the point is on.</summary>
    public (float Dist, float Side) Query(float x, float z)
    {
        var (dist, side, _) = Nearest(x, z);
        return (dist, side);
    }

    /// <summary>As <see cref="Query"/>, with the nearest point on the centreline.</summary>
    public (float Dist, float Side, Vec2 Point) Nearest(float x, float z)
    {
        if (_segs.Length == 0) return (float.MaxValue, 1f, default);

        int startIdx = 0;
        int endIdx = _segs.Length - 1;
        if (_monotonicX && _segs.Length > 6)
        {
            int lo = 0, hi = _segs.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (_segs[mid].BX < x) lo = mid + 1; else hi = mid;
            }
            startIdx = Math.Max(0, lo - 2);
            endIdx = Math.Min(_segs.Length - 1, lo + 2);
        }

        float best = float.MaxValue, side = 1f;
        Vec2 point = default;
        for (int i = startIdx; i <= endIdx; i++)
        {
            var s = _segs[i];
            float dx = s.BX - s.AX, dz = s.BZ - s.AZ;
            float lenSq = dx * dx + dz * dz;
            if (lenSq < 1e-6f) continue;
            float t = Math.Clamp(((x - s.AX) * dx + (z - s.AZ) * dz) / lenSq, 0f, 1f);
            float px = s.AX + dx * t, pz = s.AZ + dz * t;
            float d = MathF.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
            if (d < best)
            {
                best = d;
                point = new Vec2(px, pz);
                float cross = dx * (z - s.AZ) - dz * (x - s.AX);
                side = cross >= 0f ? 1f : -1f;
            }
        }
        return (best, side, point);
    }

    /// <summary>How much the trench walls are laid back into a ramp at x: 1 inside a crossing, 0 away from one.</summary>
    public float RampAt(float x)
    {
        float ramp = 0f;
        foreach (var c in Crossings)
            if (c.IsRamp) ramp = MathF.Max(ramp, 1f - Math.Clamp((MathF.Abs(x - c.X) - c.HalfWidth) / 0.5f, 0f, 1f));
        return ramp;
    }

    /// <summary>True where men can walk through the lip on the given side (+1 = +Z side).</summary>
    public bool IsOpenAt(float x, float side)
    {
        foreach (var c in Crossings)
            if (MathF.Abs(x - c.X) <= c.HalfWidth && (c.Side == 0 || c.Side == (int)side)) return true;
        return _hasBreak && x > MinX && x < MaxX && !HasFloorAt(x);
    }

    /// <summary>
    /// True when the point is within <paramref name="reach"/> of the centreline, counting a natural break in the trench
    /// as part of it.
    /// </summary>
    public bool IsOnFloor(float x, float z, float reach)
    {
        if (_segs.Length == 0 || z > MaxZ + reach || z < MinZ - reach) return false;
        if (Query(x, z).Dist < reach) return true;
        return _hasBreak && x > MinX && x < MaxX && MathF.Abs(z - CenterZ(x)) < reach && !HasFloorAt(x);
    }

    private bool HasFloorAt(float x)
    {
        foreach (var s in _segs)
            if (x >= s.AX && x <= s.BX) return true;
        return false;
    }

    /// <summary>Centreline Z at x (for placing things on the trench floor). Runs straight across a break in the trench.</summary>
    public float CenterZ(float x)
    {
        for (int i = 0; _monotonicX && i + 1 < _segs.Length; i++)
        {
            var (a, b) = (_segs[i], _segs[i + 1]);
            if (x > a.BX && x < b.AX) return a.BZ + (b.AZ - a.BZ) * (x - a.BX) / (b.AX - a.BX);
        }
        foreach (var s in _segs)
        {
            if (x >= s.AX && x <= s.BX)
            {
                float t = s.BX > s.AX ? Math.Clamp((x - s.AX) / (s.BX - s.AX), 0f, 1f) : 0f;
                return s.AZ + (s.BZ - s.AZ) * t;
            }
        }
        if (_segs.Length > 0)
        {
            if (x < _segs[0].AX) return _segs[0].AZ;
            return _segs[^1].BZ;
        }
        return BaseZ;
    }
}

/// <summary>Cross-section constants and active battlefield fire/communication/sap trench lines.</summary>
public static class TrenchLines
{
    public const float FloorHalfWidth = 0.72f;
    public const float TopHalfWidth = 1.12f;
    public const float Depth = 1.35f;
    public const float Amplitude = 0.85f;
    public const float BayLength = 3.5f;
    public const float TraverseLength = 2.0f;
    public const float HalfLength = 47f;

    public static readonly TrenchLine[] DefaultAll =
    {
        new(-28f, 1f), new(-15f, 1f),
        new(15f, -1f), new(28f, -1f),
    };

    public static TrenchLine[] All { get; private set; } = DefaultAll;
    public static TrenchLine[] AuxLines { get; private set; } = Array.Empty<TrenchLine>();

    public static void SetLines(TrenchLine[] fireLines, TrenchLine[] auxLines)
    {
        All = fireLines;
        AuxLines = auxLines;
    }

    public static void ResetDefault()
    {
        All = DefaultAll;
        AuxLines = Array.Empty<TrenchLine>();
    }
}

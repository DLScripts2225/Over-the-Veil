namespace OverTheVeil.Battle;

/// <summary>
/// A place where men can get in and out of a fire trench. Side 0 is a ramp on both lips (or a natural break in the
/// trench); +1/-1 is the mouth of a communication or sap trench on that side only.
/// </summary>
public readonly record struct TrenchCrossing(float X, float Z, float HalfWidth, int Side = 0, bool IsRamp = true)
{
    /// <summary>True when the crossing joins region <paramref name="a"/> to region <paramref name="b"/> (-1, 0 = floor, +1).</summary>
    public bool Joins(int a, int b) => Side == 0 || (a == 0 ? b == Side : b == 0 && a == Side);
}

/// <summary>Finds the crossing points of a fire trench: a ramp every 11 m at the middle of a straight bay. Pure C#.</summary>
public static class TrenchCrossings
{
    public const float Spacing = 11f;
    public const float RampHalfWidth = 1.5f;
    public const float RampReach = 2.7f;      // distance from the centreline where the ramp meets open ground
    private const float MouthHalfWidth = 0.95f;

    public static TrenchCrossing[] Find(IReadOnlyList<TrenchSeg> segs)
    {
        var found = new List<TrenchCrossing>();
        if (segs.Count == 0) return Array.Empty<TrenchCrossing>();
        for (int i = 0; i + 1 < segs.Count; i++)
        {
            float from = segs[i].BX, to = segs[i + 1].AX;
            float half = (to - from) * 0.5f - 1.8f;
            if (half >= 0.8f)
                found.Add(new TrenchCrossing((from + to) * 0.5f, (segs[i].BZ + segs[i + 1].AZ) * 0.5f, half, IsRamp: false));
        }
        for (float x = Spacing * -4.5f; x < Spacing * 5f; x += Spacing)
        {
            TrenchSeg? bay = null;
            float best = 2.2f;
            foreach (var s in segs)
            {
                float off = MathF.Abs((s.AX + s.BX) * 0.5f - x);
                if (s.IsBay && s.Length >= 3f && off < best) (best, bay) = (off, s);
            }
            if (bay is { } b) found.Add(new TrenchCrossing((b.AX + b.BX) * 0.5f, (b.AZ + b.BZ) * 0.5f, RampHalfWidth));
        }
        return found.ToArray();
    }

    /// <summary>Adds the mouths of communication and sap trenches that start or end on this fire trench.</summary>
    public static void AddMouths(TrenchLine line, IEnumerable<TrenchLine> auxLines)
    {
        var all = line.Crossings.ToList();
        foreach (var aux in auxLines)
        {
            if (aux.Segments.Count == 0) continue;
            var first = aux.Segments[0];
            var last = aux.Segments[^1];
            TryAdd(first.AX, first.AZ, first.BZ);
            TryAdd(last.BX, last.BZ, last.AZ);
        }
        line.Crossings = all.ToArray();

        void TryAdd(float x, float z, float towardZ)
        {
            if (MathF.Abs(line.CenterZ(x) - z) < 0.3f)
                all.Add(new TrenchCrossing(x, z, MouthHalfWidth, towardZ > z ? 1 : -1, IsRamp: false));
        }
    }
}

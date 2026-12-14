namespace OverTheVeil.Battle;

/// <summary>Per-vertex splat weights: wet mud, dry torn earth, dead grass (sum 1) + puddle mask.</summary>
public readonly record struct TerrainSplat(float Wet, float Earth, float Grass, float Puddle);

/// <summary>
/// Verdun heightfield: rolling chalk hills, churned shell craters with lips, and carved zigzag fire trenches
/// with sandbag parapets. Pure C# so terrain, units, VFX and tests all agree on the ground height.
/// </summary>
public static class TerrainField
{
    public readonly record struct Crater(float X, float Z, float Radius, float Depth);

    public static readonly Crater[] Craters = BuildCraters();

    private static Crater[] BuildCraters()
    {
        var rng = new Random(1917);
        // The "West Crater" objective: a great mine crater the flag stands on the lip of.
        var list = new List<Crater> { new(-23.5f, 5.2f, 4.6f, 1.3f) };

        bool ClearOfTrenches(float z, float r)
        {
            foreach (var l in TrenchLines.All)
                if (MathF.Abs(z - l.BaseZ) < r * 1.5f + TrenchLines.TopHalfWidth + 1.6f) return false;
            return true;
        }

        // Dense, overlapping heavy-shell craters across No Man's Land.
        while (list.Count < 70)
        {
            float x = (float)(rng.NextDouble() * 100.0 - 50.0);
            float z = (float)(rng.NextDouble() * 24.0 - 12.0);
            float r = (float)(1.1 + rng.NextDouble() * rng.NextDouble() * 3.6);
            if (!ClearOfTrenches(z, r)) continue;
            list.Add(new Crater(x, z, r, r * (0.22f + (float)rng.NextDouble() * 0.16f)));
        }
        // Sparser counter-battery hits behind the lines.
        int guard = 0;
        while (list.Count < 120 && guard++ < 2000)
        {
            float x = (float)(rng.NextDouble() * 120.0 - 60.0);
            float z = (float)(rng.NextDouble() * 110.0 - 55.0);
            float r = (float)(0.8 + rng.NextDouble() * 2.0);
            if (!ClearOfTrenches(z, r)) continue;
            list.Add(new Crater(x, z, r, r * (0.18f + (float)rng.NextDouble() * 0.12f)));
        }
        return list.ToArray();
    }

    /// <summary>World-space ground height at (x, z).</summary>
    public static float SampleHeight(float x, float z) => Sample(x, z, out _);

    public static float Sample(float x, float z, out TerrainSplat splat)
    {
        float az = MathF.Abs(z);
        float nml = Math.Clamp(1f - az / 13f, 0f, 1f);      // No Man's Land core
        float front = Math.Clamp(1f - az / 34f, 0f, 1f);    // whole fought-over zone
        float rear = SmoothStep(30f, 46f, az);

        // Rolling hills, damped near trench lines so the lines sit level.
        float hills = 0.6f * MathF.Sin(x * 0.05f + 0.6f) * MathF.Cos(z * 0.055f)
                    + 0.35f * MathF.Sin(x * 0.11f - z * 0.08f)
                    + MathF.Max(0f, (az - 34f) * 0.05f);
        float flat = 1f;
        foreach (var l in TrenchLines.All) flat = MathF.Min(flat, SmoothStep(2f, 7f, MathF.Abs(z - l.BaseZ)));
        float h = hills * (0.3f + 0.7f * flat);

        // Churned, shell-ploughed earth: high-frequency lumps strongest in No Man's Land.
        float churn = Fbm(x * 0.55f, z * 0.55f) - 0.5f;
        h += churn * (0.06f + 0.32f * front * front) * (0.4f + 0.6f * flat);

        float wet = 0.12f + 0.35f * nml * Fbm(x * 0.09f + 13f, z * 0.09f);
        float earth = 0.35f + 0.65f * front;
        float grass = (0.05f + 0.95f * rear) * SmoothStep(0.35f, 0.65f, Fbm(x * 0.07f - 7f, z * 0.07f + 3f) + rear * 0.3f);
        float puddle = 0f;

        foreach (var c in Craters)
        {
            float dx = x - c.X, dz = z - c.Z;
            float d2 = dx * dx + dz * dz, reach = c.Radius * 1.6f;
            if (d2 > reach * reach) continue;
            float t = MathF.Sqrt(d2) / c.Radius;
            if (t < 1f)
            {
                h -= c.Depth * (1f - t * t);
                wet += (1f - t) * 1.6f;
                grass *= t;
                puddle = MathF.Max(puddle, Math.Clamp((0.55f - t) * 2.4f, 0f, 1f) * Math.Clamp(c.Depth * 1.8f, 0f, 1f));
            }
            else
            {
                float rim = 1f - (t - 1f) / 0.6f;
                h += c.Depth * 0.32f * rim * rim;          // thrown-up lip
                earth += rim * 0.9f;
                grass *= 1f - rim * 0.8f;
            }
        }

        foreach (var l in TrenchLines.All)
        {
            if (MathF.Abs(z - l.BaseZ) > 4.5f || MathF.Abs(x) > TrenchLines.HalfLength + 4f) continue;
            var (dist, side) = l.Query(x, z);
            // Linear (planar) walls so the revetment sheets sit flush on them.
            float carve = 1f - Math.Clamp((dist - TrenchLines.FloorHalfWidth) / (TrenchLines.TopHalfWidth - TrenchLines.FloorHalfWidth), 0f, 1f);
            bool frontSide = side == l.FrontDir;
            float mound = frontSide ? 0.55f * Bump(dist, TrenchLines.TopHalfWidth + 0.75f, 0.85f)
                                    : 0.32f * Bump(dist, TrenchLines.TopHalfWidth + 0.6f, 0.7f);
            h += mound - TrenchLines.Depth * carve;
            wet += carve * 2.2f;
            earth += mound * 2.5f + (dist < 3.5f ? 0.6f : 0f);
            grass *= Math.Clamp(dist / 3.5f, 0f, 1f);
        }

        float sum = wet + earth + grass;
        splat = new TerrainSplat(wet / sum, earth / sum, grass / sum, Math.Clamp(puddle, 0f, 1f));
        return h;
    }

    private static float Bump(float d, float center, float halfWidth)
    {
        float u = (d - center) / halfWidth;
        return u * u >= 1f ? 0f : (1f - u * u) * (1f - u * u);
    }

    public static float SmoothStep(float e0, float e1, float x)
    {
        float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>3-octave value-noise fBm in [0,1].</summary>
    public static float Fbm(float x, float z)
        => (ValueNoise(x, z) + 0.5f * ValueNoise(x * 2.03f + 17f, z * 2.03f - 9f) + 0.25f * ValueNoise(x * 4.1f - 31f, z * 4.1f + 5f)) / 1.75f;

    private static float ValueNoise(float x, float z)
    {
        int xi = (int)MathF.Floor(x), zi = (int)MathF.Floor(z);
        float xf = x - xi, zf = z - zi;
        float u = xf * xf * (3f - 2f * xf), v = zf * zf * (3f - 2f * zf);
        float a = Hash(xi, zi), b = Hash(xi + 1, zi), c = Hash(xi, zi + 1), d = Hash(xi + 1, zi + 1);
        return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0xFFFF) / 65535f;
        }
    }
}

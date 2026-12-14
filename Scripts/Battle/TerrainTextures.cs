using Godot;

namespace OverTheVeil.Battle;

/// <summary>Procedural PBR mud/earth/grass terrain textures and heightfield for Total War-style battlefields.</summary>
public static class TerrainTextures
{
    public readonly record struct Crater(float X, float Z, float Radius, float Depth);

    public static readonly Crater[] Craters = BuildCraters();

    private static Crater[] BuildCraters()
    {
        var rng = new Random(1917);
        var list = new Crater[38];
        for (int i = 0; i < list.Length; i++)
        {
            float x = (float)(rng.NextDouble() * 96.0 - 48.0);
            float z = (float)(rng.NextDouble() * 34.0 - 17.0);
            float r = (float)(1.3 + rng.NextDouble() * 2.4);
            float d = (float)(0.28 + rng.NextDouble() * 0.42);
            list[i] = new Crater(x, z, r, d);
        }
        return list;
    }

    /// <summary>World-space terrain height at (x, z), shared by terrain mesh, trenches, and grounded units.</summary>
    public static float SampleHeight(float x, float z)
    {
        // Gentle rolling WWI hills rising subtly on flanks and behind rear lines
        float hills = 0.55f * MathF.Sin(x * 0.055f + 0.6f) * MathF.Cos(z * 0.06f)
                    + 0.35f * MathF.Sin(x * 0.11f - z * 0.08f)
                    + Math.Max(0f, (MathF.Abs(z) - 24f) * 0.045f);

        // Flatten slightly along trench lines
        float trenchFlat = 1f;
        foreach (float tz in new[] { -28f, -15f, 15f, 28f })
        {
            float dz = MathF.Abs(z - tz);
            if (dz < 3.5f) trenchFlat = Math.Min(trenchFlat, dz / 3.5f);
        }

        float h = hills * (0.35f + 0.65f * trenchFlat);

        // Sculpt shell craters with raised earthen rims
        foreach (var c in Craters)
        {
            float dx = x - c.X, dz = z - c.Z;
            float dist = MathF.Sqrt(dx * dx + dz * dz);
            if (dist < c.Radius * 1.45f)
            {
                float t = dist / c.Radius;
                if (t < 1f)
                    h -= c.Depth * (1f - t * t);
                else
                {
                    float rim = 1f - (t - 1f) / 0.45f;
                    h += c.Depth * 0.28f * rim * rim;
                }
            }
        }
        return h;
    }

    public static Color SampleVertexColor(float x, float z, float h)
    {
        float nmlBlend = Math.Clamp(1f - MathF.Abs(z) / 26f, 0f, 1f);
        Color rearGrass = new(0.14f, 0.17f, 0.09f);
        Color earthMud = new(0.14f, 0.10f, 0.07f);
        Color churnedMud = new(0.09f, 0.07f, 0.05f);

        Color baseCol = rearGrass.Lerp(earthMud, Math.Clamp(nmlBlend * 1.25f, 0f, 1f));
        baseCol = baseCol.Lerp(churnedMud, Math.Clamp(nmlBlend * 0.85f, 0f, 1f));

        // Darken waterlogged crater floors
        foreach (var c in Craters)
        {
            float dx = x - c.X, dz = z - c.Z;
            float dist = MathF.Sqrt(dx * dx + dz * dz);
            if (dist < c.Radius)
                baseCol = baseCol.Lerp(new Color(0.04f, 0.045f, 0.04f), (1f - dist / c.Radius) * 0.85f);
        }

        if (h > 0.35f) baseCol = baseCol.Lightened(Math.Clamp((h - 0.35f) * 0.08f, 0f, 0.10f));
        return baseCol;
    }

    public static (ImageTexture Albedo, ImageTexture Normal) BuildMudDetailTextures(int size = 256)
    {
        var albedo = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        var normal = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        var heights = new float[size, size];

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float n1 = PeriodicNoise(u * 8f, v * 8f, 8);
                float n2 = PeriodicNoise(u * 16f, v * 16f, 16) * 0.5f;
                float n3 = PeriodicNoise(u * 32f, v * 32f, 32) * 0.25f;
                float h = (n1 + n2 + n3) / 1.75f;
                heights[x, y] = h;
                float c = 0.65f + h * 0.35f;
                albedo.SetPixel(x, y, new Color(c, c * 0.94f, c * 0.86f));
            }

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float hl = heights[(x - 1 + size) % size, y];
                float hr = heights[(x + 1) % size, y];
                float hd = heights[x, (y - 1 + size) % size];
                float hu = heights[x, (y + 1) % size];
                var n = new Vector3((hl - hr) * 2.5f, (hd - hu) * 2.5f, 1f).Normalized();
                normal.SetPixel(x, y, new Color(n.X * 0.5f + 0.5f, n.Y * 0.5f + 0.5f, n.Z * 0.5f + 0.5f));
            }

        albedo.GenerateMipmaps();
        normal.GenerateMipmaps();
        return (ImageTexture.CreateFromImage(albedo), ImageTexture.CreateFromImage(normal));
    }

    private static float PeriodicNoise(float x, float y, int period)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float xf = x - xi, yf = y - yi;
        float u = xf * xf * (3f - 2f * xf);
        float v = yf * yf * (3f - 2f * yf);
        int x0 = ((xi % period) + period) % period, x1 = (x0 + 1) % period;
        int y0 = ((yi % period) + period) % period, y1 = (y0 + 1) % period;
        float a = Hash(x0, y0), b = Hash(x1, y0), c = Hash(x0, y1), d = Hash(x1, y1);
        return (a + (b - a) * u) + ((c + (d - c) * u) - (a + (b - a) * u)) * v;
    }

    private static float Hash(int x, int y)
    {
        int n = x * 374761393 + y * 668265263;
        n = (n ^ (n >> 13)) * 1274126177;
        return ((n ^ (n >> 16)) & 0xFFFF) / 65535f;
    }
}

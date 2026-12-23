using Godot;

namespace OverTheVeil.Battle;

/// <summary>Procedural RGBA textures for ground decals and particles (no imported assets).</summary>
public static class DecalTextures
{
    private static readonly Dictionary<string, Texture2D> Cache = new();

    internal static Texture2D Make(string key, int size, Func<float, float, Color> pixel)
    {
        if (Cache.TryGetValue(key, out var t)) return t;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Centred coords in [-1,1]
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                img.SetPixel(x, y, pixel(u, v));
            }
        img.GenerateMipmaps();
        t = ImageTexture.CreateFromImage(img);
        Cache[key] = t;
        return t;
    }

    private static float N(float u, float v, float freq) => TerrainTextures.PeriodicNoise((u + 1f) * freq, (v + 1f) * freq, 1024);

    internal static float Band(float r, float center, float halfWidth, float soft)
        => 1f - TerrainField.SmoothStep(halfWidth - soft, halfWidth, MathF.Abs(r - center));

    /// <summary>Trampled, lime-chalked ring of stakes marking a capture point; tint with Decal.Modulate.</summary>
    public static Texture2D ObjectiveRing() => Make("objective", 256, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v), a = MathF.Atan2(v, u);
        float n = N(u, v, 9f), n2 = N(u, v, 30f);
        float trodden = Band(r, 0.86f + (n - 0.5f) * 0.05f, 0.07f, 0.04f) * (0.45f + 0.55f * n2);
        float dash = MathF.Max(0f, MathF.Sin(a * 12f)) > 0.35f ? 1f : 0.25f;   // broken chalk line
        float alpha = Math.Clamp(trodden * dash * (n > 0.32f ? 1f : 0.3f), 0f, 1f) * 0.75f;
        float stake = 0f;                                                       // 8 marker stakes
        for (int i = 0; i < 8; i++)
        {
            float sa = i * MathF.Tau / 8f;
            float dx = u - MathF.Cos(sa) * 0.86f, dy = v - MathF.Sin(sa) * 0.86f;
            stake = MathF.Max(stake, 1f - TerrainField.SmoothStep(0.015f, 0.035f, MathF.Sqrt(dx * dx + dy * dy)));
        }
        float c = 0.78f * (0.85f + 0.15f * n2);
        return new Color(c, c * 0.97f, c * 0.9f, MathF.Max(alpha, stake * 0.9f));
    });

    /// <summary>Burnt, blackened earth for spell impacts.</summary>
    public static Texture2D Scorch() => Make("scorch", 256, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v);
        float n = N(u, v, 6f), n2 = N(u, v, 24f);
        float a = 1f - TerrainField.SmoothStep(0.45f + n * 0.35f, 0.95f, r);
        float c = 0.04f + 0.06f * n2;
        return new Color(c, c * 0.92f, c * 0.85f, a * (0.6f + 0.4f * n2));
    });

    /// <summary>Thin arcane sigil (ring, inner ring, runic ticks) for the emission channel of a spell decal.</summary>
    public static Texture2D Sigil() => Make("sigil", 512, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v), a = MathF.Atan2(v, u);
        float n = N(u, v, 40f);
        float lines = Band(r, 0.9f, 0.012f, 0.008f) + Band(r, 0.72f, 0.008f, 0.006f);
        float ticks = Band(r, 0.81f, 0.05f, 0.01f) * (MathF.Abs(MathF.Sin(a * 18f)) > 0.94f ? 1f : 0f);
        float star = 0f;                       // five-pointed chord pattern inside the inner ring
        for (int i = 0; i < 5; i++)
        {
            float a0 = i * MathF.Tau / 5f, a1 = (i + 2) * MathF.Tau / 5f;
            float ax = MathF.Cos(a0) * 0.72f, ay = MathF.Sin(a0) * 0.72f;
            float bx = MathF.Cos(a1) * 0.72f, by = MathF.Sin(a1) * 0.72f;
            float dx = bx - ax, dy = by - ay;
            float t = Math.Clamp(((u - ax) * dx + (v - ay) * dy) / (dx * dx + dy * dy), 0f, 1f);
            float px = ax + dx * t - u, py = ay + dy * t - v;
            star = MathF.Max(star, 1f - TerrainField.SmoothStep(0.004f, 0.011f, MathF.Sqrt(px * px + py * py)));
        }
        float i0 = Math.Clamp(lines + ticks + star * 0.7f, 0f, 1f) * (0.65f + 0.35f * n);
        return new Color(i0, i0, i0, i0);
    });

    /// <summary>Faint targeting circle painted on the ground while aiming a spell.</summary>
    public static Texture2D Reticle() => Make("reticle", 256, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v), a = MathF.Atan2(v, u);
        float ring = Band(r, 0.93f, 0.018f, 0.012f) * (MathF.Sin(a * 24f) > -0.3f ? 1f : 0f);
        float inner = Band(r, 0.93f, 0.08f, 0.07f) * 0.18f;
        float alpha = Math.Clamp(ring + inner, 0f, 1f);
        return new Color(alpha, alpha, alpha, alpha);
    });

    /// <summary>Soft, lumpy smoke puff for billboard particles.</summary>
    public static Texture2D SmokePuff() => Make("smoke", 128, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v);
        float n = N(u, v, 4f) * 0.6f + N(u, v, 11f) * 0.4f;
        float a = (1f - TerrainField.SmoothStep(0.18f, 0.92f, r + (n - 0.5f) * 0.48f)) * (0.42f + 0.58f * n);
        return new Color(1f, 1f, 1f, Math.Clamp(a, 0f, 1f));
    });

    /// <summary>Tiny radial glow for embers.</summary>
    public static Texture2D Ember() => Make("ember", 32, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v);
        float a = MathF.Pow(Math.Clamp(1f - r, 0f, 1f), 2.2f);
        return new Color(1f, 1f, 1f, a);
    });

    /// <summary>Scorched mud pit and torn earth rim for dynamic artillery shell craters.</summary>
    public static Texture2D CraterAlbedo() => Make("crater_albedo", 256, (u, v) =>
    {
        float r = MathF.Sqrt(u * u + v * v);
        float n1 = N(u, v, 5.5f), n2 = N(u, v, 19f);
        float rn = r + (n1 - 0.5f) * 0.14f + (n2 - 0.5f) * 0.05f;
        float alpha = (1f - TerrainField.SmoothStep(0.62f, 0.98f, rn)) * (0.78f + 0.22f * n2);
        float pit = 1f - TerrainField.SmoothStep(0.18f, 0.52f, rn);
        float rim = Band(rn, 0.56f, 0.16f, 0.10f);
        float shade = 0.045f + 0.09f * (1f - pit) + rim * 0.055f + (n2 - 0.5f) * 0.04f;
        return new Color(shade * 1.15f, shade * 0.94f, shade * 0.76f, Math.Clamp(alpha, 0f, 1f));
    });

    /// <summary>Tangent-space normal map for a concave shell crater bowl and raised lip.</summary>
    public static Texture2D CraterNormal() => Make("crater_normal", 256, (u, v) =>
    {
        static float H(float x, float y)
        {
            float r = MathF.Sqrt(x * x + y * y);
            float n = N(x, y, 7f) * 0.06f + N(x, y, 22f) * 0.025f;
            float bowl = -0.55f * (1f - TerrainField.SmoothStep(0.05f, 0.52f, r));
            float lip = 0.22f * Band(r, 0.56f, 0.16f, 0.12f);
            return bowl + lip + n * (1f - TerrainField.SmoothStep(0.65f, 0.98f, r));
        }

        const float eps = 0.015f;
        float dhdu = (H(u + eps, v) - H(u - eps, v)) / (2f * eps);
        float dhdv = (H(u, v + eps) - H(u, v - eps)) / (2f * eps);
        var nrm = new Vector3(-dhdu * 0.75f, -dhdv * 0.75f, 1f).Normalized();
        float r0 = MathF.Sqrt(u * u + v * v);
        float alpha = 1f - TerrainField.SmoothStep(0.68f, 0.98f, r0);
        return new Color(nrm.X * 0.5f + 0.5f, nrm.Y * 0.5f + 0.5f, nrm.Z * 0.5f + 0.5f, alpha);
    });
}

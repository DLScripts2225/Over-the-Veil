using Godot;

namespace OverTheVeil.Campaign;

/// <summary>Generates a procedural 1916 Western Front historical cartographic map texture + heightfield.</summary>
public static class CampaignMapTexture
{
    public const float MapWidth = 32f;
    public const float MapDepth = 20f;

    public static float SampleHeight(float wx, float wz)
    {
        if (IsSea(wx, wz)) return 0.0f;
        float h = 0.05f;
        // Ardennes: broad, dissected wooded plateau (ridged detail)
        float ard = Gaussian(wx, wz, 3.0f, -4.5f, 3.6f);
        h += ard * (0.55f + 0.25f * Ridged(wx * 0.9f, wz * 0.9f));
        // Vosges: long N-S crest along the Alsace edge
        h += 0.85f * MathF.Exp(-((wx - 10.6f) * (wx - 10.6f)) / (2f * 1.5f * 1.5f)) * Smooth(1.5f, 6.5f, wz) * (0.8f + 0.2f * Ridged(wx * 1.3f, wz * 1.3f));
        // Eifel / Hunsrück uplands east of the Ardennes
        h += 0.35f * Gaussian(wx, wz, 9.5f, -4.0f, 3.6f);
        // Côtes de Meuse heights around Verdun
        h += 0.22f * Gaussian(wx, wz, 6.8f, 2.4f, 1.6f);
        // Gentle rolling country elsewhere
        h += 0.06f * (MathF.Sin(wx * 0.45f) * MathF.Cos(wz * 0.55f) + 0.5f * MathF.Sin(wx * 0.9f + wz * 0.7f));
        // Recessed river valleys: deep, broad Meuse and Marne, shallower elsewhere
        var (major, minor) = RiverDistances(wx, wz);
        if (major < 1.1f) h -= (1f - Smooth(0f, 1.1f, major)) * (0.18f + h * 0.35f);
        if (minor < 0.6f) h -= (1f - Smooth(0f, 0.6f, minor)) * 0.08f;
        return Math.Max(0.015f, h);
    }

    private static float Ridged(float x, float z)
        => 1f - MathF.Abs(MathF.Sin(x * 1.7f + MathF.Sin(z * 1.3f)) * MathF.Cos(z * 1.9f - MathF.Sin(x * 0.8f)));

    private static float Smooth(float e0, float e1, float x)
    {
        float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Distance to the Meuse/Marne (major valleys) and to the Somme/Rhine (minor).</summary>
    private static (float Major, float Minor) RiverDistances(float x, float z)
    {
        float major = 99f, minor = 99f;
        major = Math.Min(major, SegDist(x, z, -13.0f, 6.2f, -4.0f, 4.8f));
        major = Math.Min(major, SegDist(x, z, -4.0f, 4.8f, 2.5f, 5.2f));
        major = Math.Min(major, SegDist(x, z, 5.5f, 8.5f, 6.0f, 1.5f));
        major = Math.Min(major, SegDist(x, z, 6.0f, 1.5f, 2.2f, -5.0f));
        major = Math.Min(major, SegDist(x, z, 2.2f, -5.0f, 3.0f, -9.8f));
        minor = Math.Min(minor, SegDist(x, z, -12.5f, -2.6f, -3.0f, -1.6f));
        minor = Math.Min(minor, SegDist(x, z, 11.5f, 9.5f, 11.8f, 1.0f));
        minor = Math.Min(minor, SegDist(x, z, 11.8f, 1.0f, 10.2f, -9.5f));
        return (major, minor);
    }

    public static bool IsSea(float wx, float wz)
    {
        // English Channel / North Sea in NW corner
        float coastX = -11.5f + (wz + 10f) * -0.55f + MathF.Sin(wz * 0.6f) * 0.7f;
        return wx < coastX && wz < -1.5f;
    }

    public static ImageTexture BuildAlbedoTexture(int w = 1024, int h = 640)
    {
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);

        for (int py = 0; py < h; py++)
        {
            float v = (float)py / (h - 1);
            float wz = (v - 0.5f) * MapDepth;

            for (int px = 0; px < w; px++)
            {
                float u = (float)px / (w - 1);
                float wx = (u - 0.5f) * MapWidth;

                float grain = Hash(px, py) * 0.04f - 0.02f;
                Color col;

                if (IsSea(wx, wz))
                {
                    float coastFade = Math.Clamp((wz + 10f) * 0.04f, 0f, 0.15f);
                    col = new Color(0.27f + coastFade, 0.36f + coastFade, 0.42f + coastFade);
                }
                else
                {
                    float elev = SampleHeight(wx, wz) * 0.6f;
                    // Aged parchment / olive-sepia military map base
                    col = new Color(0.72f, 0.65f, 0.50f).Lerp(new Color(0.50f, 0.44f, 0.32f), Math.Clamp(elev * 1.45f, 0f, 1f));

                    // Subtle forest tint in Ardennes / Argonne / Vosges
                    float forest = Gaussian(wx, wz, 2.5f, -4.2f, 3.2f) + Gaussian(wx, wz, 9.8f, 5.8f, 3.4f);
                    if (forest > 0.25f)
                        col = col.Lerp(new Color(0.36f, 0.41f, 0.28f), Math.Clamp((forest - 0.25f) * 0.85f, 0f, 0.55f));

                    // Topographic contour rings
                    float contour = MathF.Abs((elev * 14f) - MathF.Round(elev * 14f));
                    if (contour < 0.045f && elev > 0.08f)
                        col = col.Darkened(0.14f);

                    // Rivers (Somme, Marne, Meuse, Rhine)
                    float rDist = MinRiverDistance(wx, wz);
                    if (rDist < 0.24f)
                        col = col.Lerp(new Color(0.24f, 0.39f, 0.49f), 1f - rDist / 0.24f);

                    // Historical 1916 Western Front trench line (dashed red/blue demarcation)
                    float flDist = FrontLineDistance(wx, wz);
                    if (flDist < 0.18f && ((int)((wx + wz) * 3.5f) & 1) == 0)
                        col = col.Lerp(new Color(0.62f, 0.16f, 0.14f), 0.85f);
                }

                // Cartographic lat/lon graticule grid
                if (px % 128 == 0 || py % 128 == 0)
                    col = col.Darkened(0.10f);

                // Dark aged map border & vignette
                float edge = Math.Min(Math.Min(u, 1f - u), Math.Min(v, 1f - v));
                if (edge < 0.018f)
                    col = new Color(0.22f, 0.17f, 0.12f);
                else if (edge < 0.025f)
                    col = new Color(0.55f, 0.46f, 0.30f);
                else if (edge < 0.08f)
                    col = col.Darkened((0.08f - edge) * 3.0f);

                col = new Color(
                    Math.Clamp(col.R + grain, 0f, 1f),
                    Math.Clamp(col.G + grain, 0f, 1f),
                    Math.Clamp(col.B + grain, 0f, 1f));
                img.SetPixel(px, py, col);
            }
        }

        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private static float MinRiverDistance(float x, float z)
    {
        float d = 99f;
        // Somme (west-east across Picardy)
        d = Math.Min(d, SegDist(x, z, -12.5f, -2.6f, -3.0f, -1.6f));
        // Marne (SW to Champagne)
        d = Math.Min(d, SegDist(x, z, -13.0f, 6.2f, -4.0f, 4.8f));
        d = Math.Min(d, SegDist(x, z, -4.0f, 4.8f, 2.5f, 5.2f));
        // Meuse (Verdun -> Ardennes -> north)
        d = Math.Min(d, SegDist(x, z, 5.5f, 8.5f, 6.0f, 1.5f));
        d = Math.Min(d, SegDist(x, z, 6.0f, 1.5f, 2.2f, -5.0f));
        d = Math.Min(d, SegDist(x, z, 2.2f, -5.0f, 3.0f, -9.8f));
        // Rhine (east edge)
        d = Math.Min(d, SegDist(x, z, 11.5f, 9.5f, 11.8f, 1.0f));
        d = Math.Min(d, SegDist(x, z, 11.8f, 1.0f, 10.2f, -9.5f));
        return d;
    }

    private static float FrontLineDistance(float x, float z)
    {
        float d = 99f;
        d = Math.Min(d, SegDist(x, z, -9.0f, -9.2f, -5.5f, -4.5f));
        d = Math.Min(d, SegDist(x, z, -5.5f, -4.5f, -2.0f, -0.5f));
        d = Math.Min(d, SegDist(x, z, -2.0f, -0.5f, 3.2f, 2.8f));
        d = Math.Min(d, SegDist(x, z, 3.2f, 2.8f, 7.2f, 6.8f));
        d = Math.Min(d, SegDist(x, z, 7.2f, 6.8f, 8.8f, 9.5f));
        return d;
    }

    private static float SegDist(float px, float pz, float ax, float az, float bx, float bz)
    {
        float abx = bx - ax, abz = bz - az;
        float apx = px - ax, apz = pz - az;
        float t = Math.Clamp((apx * abx + apz * abz) / (abx * abx + abz * abz + 1e-5f), 0f, 1f);
        float dx = px - (ax + abx * t), dz = pz - (az + abz * t);
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    private static float Gaussian(float x, float z, float cx, float cz, float r)
    {
        float dx = x - cx, dz = z - cz;
        return MathF.Exp(-(dx * dx + dz * dz) / (2f * r * r));
    }

    private static float Hash(int x, int y)
    {
        int n = x * 374761393 + y * 668265263;
        n = (n ^ (n >> 13)) * 1274126177;
        return ((n ^ (n >> 16)) & 0xFFFF) / 65535f;
    }
}

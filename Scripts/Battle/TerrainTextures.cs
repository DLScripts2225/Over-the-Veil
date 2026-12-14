using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Terrain texture sets for the splat shader. Uses the CC0 PBR PNGs from Tools/AssetPipeline when present,
/// otherwise generates tileable procedural albedo/normal pairs so the game has zero required assets.
/// </summary>
public static class TerrainTextures
{
    /// <summary>Ground height; kept here for existing callers (units, VFX).</summary>
    public static float SampleHeight(float x, float z) => TerrainField.SampleHeight(x, z);

    public enum Layer { WetMud, DryEarth, DeadGrass }

    private static readonly Dictionary<Layer, (Texture2D Albedo, Texture2D Normal)> Cache = new();

    public static (Texture2D Albedo, Texture2D Normal) Get(Layer layer)
    {
        if (Cache.TryGetValue(layer, out var hit)) return hit;
        (Texture2D, Texture2D)? pbr = layer switch
        {
            Layer.WetMud => TryLoadPair("mud"),
            Layer.DeadGrass => TryLoadPair("grass"),
            // Dry earth: same photo as the mud, re-tinted/rescaled and rough in the shader.
            _ => HasPair("mud") ? Get(Layer.WetMud) : null,
        };
        var result = pbr ?? BuildProcedural(layer, 256);
        Cache[layer] = result;
        return result;
    }

    /// <summary>Seamless low-frequency noise for breaking up splat borders in the shader.</summary>
    public static Texture2D BreakupNoise() => new NoiseTexture2D
    {
        Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
        Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.02f, FractalOctaves = 4, Seed = 1916 },
    };

    private static bool HasPair(string name)
        => System.IO.File.Exists(ProjectSettings.GlobalizePath($"res://Assets/Textures/Terrain/{name}_albedo.png"))
        && System.IO.File.Exists(ProjectSettings.GlobalizePath($"res://Assets/Textures/Terrain/{name}_normal.png"));

    private static (Texture2D, Texture2D)? TryLoadPair(string name)
    {
        var a = TryLoadPng($"Assets/Textures/Terrain/{name}_albedo.png");
        var n = TryLoadPng($"Assets/Textures/Terrain/{name}_normal.png");
        return a is not null && n is not null ? (a, n) : null;
    }

    private static ImageTexture? TryLoadPng(string relPath)
    {
        string abs = ProjectSettings.GlobalizePath("res://" + relPath);
        if (!System.IO.File.Exists(abs)) return null;
        var img = new Image();
        if (img.Load(abs) != Error.Ok) return null;
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private static (Texture2D, Texture2D) BuildProcedural(Layer layer, int size)
    {
        var albedo = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        var normal = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        var heights = new float[size, size];

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float n1 = PeriodicNoise(u * 8f, v * 8f, 8);
                float n2 = PeriodicNoise(u * 16f, v * 16f, 16);
                float n3 = PeriodicNoise(u * 32f, v * 32f, 32);
                float h; Color c;
                switch (layer)
                {
                    case Layer.WetMud: // smooth, slick, dark
                        h = (n1 + 0.35f * n2) / 1.35f;
                        c = new Color(0.20f, 0.16f, 0.12f).Lerp(new Color(0.13f, 0.11f, 0.09f), n2);
                        break;
                    case Layer.DryEarth: // broken clods with dark cracks
                        float clod = MathF.Pow(1f - MathF.Abs(n2 * 2f - 1f), 3f);
                        h = (n1 * 0.5f + clod + 0.3f * n3) / 1.8f;
                        c = new Color(0.36f, 0.29f, 0.22f).Lerp(new Color(0.18f, 0.14f, 0.11f), 1f - h);
                        break;
                    default: // flattened straw-coloured dead grass streaks
                        float streak = PeriodicNoise(u * 64f, v * 64f, 64) * 0.6f + n3 * 0.4f;
                        h = streak;
                        c = new Color(0.40f, 0.35f, 0.22f).Lerp(new Color(0.22f, 0.20f, 0.13f), 1f - streak);
                        break;
                }
                heights[x, y] = h;
                albedo.SetPixel(x, y, c);
            }

        float strength = layer == Layer.WetMud ? 1.2f : 3.0f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float hl = heights[(x - 1 + size) % size, y], hr = heights[(x + 1) % size, y];
                float hd = heights[x, (y - 1 + size) % size], hu = heights[x, (y + 1) % size];
                var n = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).Normalized();
                normal.SetPixel(x, y, new Color(n.X * 0.5f + 0.5f, n.Y * 0.5f + 0.5f, n.Z * 0.5f + 0.5f));
            }

        albedo.GenerateMipmaps();
        normal.GenerateMipmaps();
        return (ImageTexture.CreateFromImage(albedo), ImageTexture.CreateFromImage(normal));
    }

    public static float PeriodicNoise(float x, float y, int period)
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

using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Trench pieces baked by Tools/AssetPipeline/soldiers/trench.py. All are centred on their origin; X runs along the trench,
/// Y up and +Z towards the men. Also holds the noise materials that other battlefield props share.
/// </summary>
public static class TrenchKit
{
    public const float PanelWidth = 1.9f, PanelHeight = 1.55f;
    public const float BagLength = 0.62f, BagHeight = 0.2f;
    public const float DuckLength = 1.9f;

    public static readonly string[] Bags = { "bag_a", "bag_b", "bag_c" };
    public static readonly string[] Walls = { "iron", "planks", "wattle" };
    private static ArrayMesh? _earth;

    public static Mesh Piece(string model) =>
        MachineModels.Piece("trench", model) ?? throw new InvalidOperationException($"The trench piece '{model}' was never imported.");

    public static bool IsBag(string model) => model.StartsWith("bag_", StringComparison.Ordinal);

    /// <summary>The splintered version of a piece, or null if it only falls over.</summary>
    public static string? BrokenModel(string model) => model switch
    {
        "iron" or "planks" or "duckboard" => model + "_broken",
        _ => IsBag(model) ? "bag_burst" : null,
    };

    /// <summary>Loose earth, one metre in radius before scaling.</summary>
    public static ArrayMesh EarthHeap()
    {
        if (_earth is not null) return _earth;
        _earth = ShapeKit.Lump(Vector3.One, 12, 0.3f, 16, 9);
        _earth.SurfaceSetMaterial(0, GroundTiles.Earth());
        return _earth;
    }

    // Materials ---------------------------------------------------------------------------------

    public static StandardMaterial3D WetTimber() => new()
    {
        AlbedoTexture = NoiseRamp(0.08f, new Color(0.11f, 0.085f, 0.06f), new Color(0.25f, 0.19f, 0.13f)),
        NormalEnabled = true,
        NormalScale = 0.8f,
        NormalTexture = NormalNoise(0.12f, 2.8f),
        Roughness = 0.48f,
        Uv1Triplanar = true,
        Uv1WorldTriplanar = true,
        Uv1Scale = new Vector3(0.6f, 3f, 0.6f),
    };

    public static NoiseTexture2D NormalNoise(float freq, float bumpStrength = 2.5f) => new()
    {
        Width = 256,
        Height = 256,
        Seamless = true,
        AsNormalMap = true,
        BumpStrength = bumpStrength,
        GenerateMipmaps = true,
        Noise = new FastNoiseLite { Frequency = freq, FractalOctaves = 4, Seed = (int)(freq * 1337f) },
    };

    public static NoiseTexture2D NoiseRamp(float freq, Color a, Color b)
    {
        var g = new Gradient();
        g.SetColor(0, a);
        g.SetColor(1, b);
        return new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, ColorRamp = g,
            Noise = new FastNoiseLite { Frequency = freq, FractalOctaves = 4, Seed = (int)(freq * 1000f) },
        };
    }
}

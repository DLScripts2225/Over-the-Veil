using Godot;

namespace OverTheVeil.Battle;

/// <summary>The baked ground: texture arrays with one layer each for mud, trampled earth, rubble and dead grass.</summary>
public static class GroundTiles
{
    public static readonly string[] Layers = { "mud", "trampled", "rubble", "grass" };
    private static Texture2DArray? _colour, _normal;
    private static StandardMaterial3D? _earth;

    /// <summary>Tint around middle grey; height in alpha.</summary>
    public static Texture2DArray Colour => _colour ??= Stack(Layers.Select(l => PathOf(l, "colour")));

    /// <summary>Slope along world x and z in red and green; roughness in blue.</summary>
    public static Texture2DArray Normal => _normal ??= Stack(Layers.Select(l => PathOf(l, "normal")));

    public static string PathOf(string layer, string kind) => $"res://Assets/Textures/Ground/{layer}_{kind}.res";

    /// <summary>Thrown-up earth in the colour of the ground, for craters and collapsed trenches.</summary>
    public static StandardMaterial3D Earth() => _earth ??= new StandardMaterial3D
    {
        AlbedoColor = new Color(0.38f, 0.32f, 0.26f), // the tile averages 0.42, so this matches the ground
        AlbedoTexture = ImageTexture.CreateFromImage(GD.Load<Image>(PathOf("mud", "colour"))),
        Uv1Triplanar = true,
        Uv1WorldTriplanar = true,
        Uv1Scale = Vector3.One * 0.4f,
        Roughness = 0.95f,
    };

    // Kept as images: Godot cannot save a texture array from a headless import.
    internal static Texture2DArray Stack(IEnumerable<string> images)
    {
        var array = new Texture2DArray();
        array.CreateFromImages(new Godot.Collections.Array<Image>(images.Select(path => GD.Load<Image>(path))));
        return array;
    }
}

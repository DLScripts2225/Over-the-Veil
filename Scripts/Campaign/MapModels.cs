using Godot;

namespace OverTheVeil.Campaign;

/// <summary>Miniature cities and trees made by Tools/AssetPipeline/map/cities.py.</summary>
public static class MapModels
{
    public const string Folder = "res://Assets/Models/Map/";
    private static readonly Dictionary<string, Mesh> Cache = new();
    private static ShaderMaterial? _material;

    /// <summary>A city as it stands, or shelled to ruins.</summary>
    public static Mesh City(string id, bool ruined = false) => Load(ruined ? id + "_ruined" : id);

    public static Mesh Load(string name)
    {
        if (Cache.TryGetValue(name, out var cached)) return cached;
        var mesh = GD.Load<ArrayMesh>($"{Folder}{name}.res") ?? throw new InvalidOperationException($"The map model '{name}' was never imported.");
        mesh.SurfaceSetMaterial(0, _material ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/map_model.gdshader") });
        return Cache[name] = mesh;
    }
}

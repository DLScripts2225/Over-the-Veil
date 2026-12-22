using Godot;

namespace OverTheVeil.Battle;

/// <summary>Pillboxes, farms, churches and garden walls in four stages of ruin, made by Tools/AssetPipeline/structures.</summary>
public static class StructureModels
{
    public const string Folder = "res://Assets/Models/Structures/";
    /// <summary>Surface order in the texture arrays; the same as LAYERS in solid.py, which adds plain rust and black after these.</summary>
    public static readonly string[] Surfaces = { "brick", "stone", "tiles", "concrete", "timber", "core" };
    private static readonly Dictionary<string, Mesh> Meshes = new();
    private static ShaderMaterial? _material;

    public static string SurfacePath(string surface, string kind) => $"res://Assets/Textures/Masonry/{surface}_{kind}.res";

    public static Mesh Piece(StructureKind kind, StructureStage stage)
    {
        string name = $"{kind.ToString().ToLowerInvariant()}_{(int)stage}";
        if (Meshes.TryGetValue(name, out var mesh)) return mesh;
        var loaded = GD.Load<ArrayMesh>($"{Folder}{name}.res");
        loaded.SurfaceSetMaterial(0, Material());
        return Meshes[name] = loaded;
    }

    private static ShaderMaterial Material()
    {
        if (_material is not null) return _material;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/masonry.gdshader") };
        foreach (string kind in new[] { "colour", "normal" })
            _material.SetShaderParameter(kind + "_map", GroundTiles.Stack(Surfaces.Select(s => SurfacePath(s, kind))));
        return _material;
    }
}

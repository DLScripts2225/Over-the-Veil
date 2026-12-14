using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Loads custom .glb unit models from Assets/Models/Units/{VisualTag}.glb at runtime, with procedural fallback.</summary>
public static class UnitAssetLoader
{
    private static readonly Dictionary<string, Mesh?> Cache = new();

    public static Mesh GetUnitMesh(UnitDefinition def)
    {
        if (Cache.TryGetValue(def.VisualTag, out var cached))
            return cached ?? UnitMeshBuilder.GetMesh(def);

        Mesh? loaded = TryLoadGlbMesh($"Assets/Models/Units/{def.VisualTag}.glb");
        Cache[def.VisualTag] = loaded;
        return loaded ?? UnitMeshBuilder.GetMesh(def);
    }

    private static Mesh? TryLoadGlbMesh(string relPath)
    {
        string abs = ProjectSettings.GlobalizePath("res://" + relPath);
        if (!System.IO.File.Exists(abs)) return null;

        var doc = new GltfDocument();
        var state = new GltfState();
        if (doc.AppendFromFile(abs, state) != Error.Ok) return null;

        var sceneRoot = doc.GenerateScene(state);
        if (sceneRoot is null) return null;

        Mesh? mesh = FindFirstMesh(sceneRoot);
        sceneRoot.QueueFree();
        return mesh;
    }

    private static Mesh? FindFirstMesh(Node node)
    {
        if (node is MeshInstance3D mi && mi.Mesh is not null)
            return mi.Mesh;
        foreach (Node child in node.GetChildren())
        {
            var found = FindFirstMesh(child);
            if (found is not null) return found;
        }
        return null;
    }
}

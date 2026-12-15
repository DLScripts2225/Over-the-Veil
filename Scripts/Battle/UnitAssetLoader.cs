using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Loads custom .glb unit models from Assets/Models/Units/{VisualTag}.glb:
/// - Rigged (.glb with AnimationPlayer or Skeleton3D) -> PackedScene for animated instances
/// - Static (.glb without rig) -> merged ArrayMesh for fast MultiMeshInstance3D rendering
/// - Absent -> clean procedural UnitMeshBuilder fallback
/// </summary>
public static class UnitAssetLoader
{
    private enum AssetKind { Procedural, StaticMesh, RiggedScene }
    private sealed record CachedUnitAsset(AssetKind Kind, Mesh? StaticMesh, PackedScene? RiggedScene);

    private static readonly Dictionary<string, CachedUnitAsset> Cache = new();

    public static bool HasCustomModel(UnitDefinition def) => GetOrLoad(def).Kind != AssetKind.Procedural;
    public static bool IsRiggedScene(UnitDefinition def) => GetOrLoad(def).Kind == AssetKind.RiggedScene;
    public static int VariantCount(UnitDefinition def) => HasCustomModel(def) ? 1 : UnitMeshBuilder.VariantCount(def);

    public static Mesh GetUnitMesh(UnitDefinition def, int variant = 0)
    {
        var entry = GetOrLoad(def);
        return entry.Kind == AssetKind.StaticMesh && entry.StaticMesh is not null
            ? entry.StaticMesh
            : UnitMeshBuilder.GetMesh(def, variant);
    }

    public static Node3D? InstantiateRigged(UnitDefinition def)
    {
        var entry = GetOrLoad(def);
        return entry.Kind == AssetKind.RiggedScene && entry.RiggedScene is not null
            ? entry.RiggedScene.Instantiate<Node3D>()
            : null;
    }

    private static CachedUnitAsset GetOrLoad(UnitDefinition def)
    {
        if (Cache.TryGetValue(def.VisualTag, out var cached)) return cached;
        cached = LoadFromDisk($"Assets/Models/Units/{def.VisualTag}.glb");
        Cache[def.VisualTag] = cached;
        return cached;
    }

    private static CachedUnitAsset LoadFromDisk(string relPath)
    {
        string abs = ProjectSettings.GlobalizePath("res://" + relPath);
        if (!System.IO.File.Exists(abs))
            return new(AssetKind.Procedural, null, null);

        var doc = new GltfDocument();
        var state = new GltfState();
        if (doc.AppendFromFile(abs, state) != Error.Ok)
            return new(AssetKind.Procedural, null, null);

        var root = doc.GenerateScene(state);
        if (root is null)
            return new(AssetKind.Procedural, null, null);

        bool hasRig = HasNode<Skeleton3D>(root) || HasActiveAnimationPlayer(root);
        if (hasRig)
        {
            PrepareRiggedHierarchy(root, root);
            var packed = new PackedScene();
            if (packed.Pack(root) == Error.Ok)
            {
                root.QueueFree();
                return new(AssetKind.RiggedScene, null, packed);
            }
        }

        var merged = MergeStaticMeshes(root);
        root.QueueFree();
        return merged is not null
            ? new(AssetKind.StaticMesh, merged, null)
            : new(AssetKind.Procedural, null, null);
    }

    private static bool HasNode<T>(Node node) where T : Node
    {
        if (node is T) return true;
        foreach (Node c in node.GetChildren())
            if (HasNode<T>(c)) return true;
        return false;
    }

    private static bool HasActiveAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer ap && ap.GetAnimationList().Length > 0) return true;
        foreach (Node c in node.GetChildren())
            if (HasActiveAnimationPlayer(c)) return true;
        return false;
    }

    private static void PrepareRiggedHierarchy(Node node, Node owner)
    {
        if (node != owner) node.Owner = owner;
        if (node is VisualInstance3D vi) vi.Layers = 2; // decals (cull mask 1) skip soldiers
        foreach (Node c in node.GetChildren())
            PrepareRiggedHierarchy(c, owner);
    }

    private static ArrayMesh? MergeStaticMeshes(Node root)
    {
        var items = new List<(Mesh Mesh, int Surface, Material? Mat, Transform3D Transform)>();
        CollectMeshes(root, Transform3D.Identity, items);
        if (items.Count == 0) return null;

        var outMesh = new ArrayMesh();
        int idx = 0;
        foreach (var (mesh, surf, mat, xf) in items)
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            st.AppendFrom(mesh, surf, xf);
            st.Commit(outMesh);
            if (mat is not null) outMesh.SurfaceSetMaterial(idx, mat);
            idx++;
        }
        return outMesh;
    }

    private static void CollectMeshes(Node node, Transform3D parentXf, List<(Mesh, int, Material?, Transform3D)> list)
    {
        var xf = node is Node3D n3 ? parentXf * n3.Transform : parentXf;
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                list.Add((mi.Mesh, s, mi.GetActiveMaterial(s), xf));
        }
        foreach (Node c in node.GetChildren())
            CollectMeshes(c, xf, list);
    }
}

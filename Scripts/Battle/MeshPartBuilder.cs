using Godot;

namespace OverTheVeil.Battle;

/// <summary>Accumulates primitive geometry into material-grouped surfaces and commits one multi-material ArrayMesh.</summary>
public sealed class MeshPartBuilder
{
    private readonly Dictionary<StandardMaterial3D, SurfaceTool> _buckets = new();

    private SurfaceTool Bucket(StandardMaterial3D mat)
    {
        if (!_buckets.TryGetValue(mat, out var st))
        {
            st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            _buckets[mat] = st;
        }
        return st;
    }

    public void AddBox(StandardMaterial3D mat, Vector3 size, Vector3 pos, Vector3? rotEuler = null)
    {
        var basis = rotEuler is null ? Basis.Identity : Basis.FromEuler(rotEuler.Value);
        Bucket(mat).AppendFrom(new BoxMesh { Size = size }, 0, new Transform3D(basis, pos));
    }

    public void AddCapsule(StandardMaterial3D mat, float radius, float height, Vector3 pos, Vector3? rotEuler = null)
    {
        var basis = rotEuler is null ? Basis.Identity : Basis.FromEuler(rotEuler.Value);
        var cap = new CapsuleMesh { Radius = radius, Height = height, RadialSegments = 10, Rings = 4 };
        Bucket(mat).AppendFrom(cap, 0, new Transform3D(basis, pos));
    }

    public void AddCylinder(StandardMaterial3D mat, float bottomR, float topR, float height, Vector3 pos, Vector3? rotEuler = null, int segs = 12)
    {
        var basis = rotEuler is null ? Basis.Identity : Basis.FromEuler(rotEuler.Value);
        var cyl = new CylinderMesh { BottomRadius = bottomR, TopRadius = topR, Height = height, RadialSegments = segs };
        Bucket(mat).AppendFrom(cyl, 0, new Transform3D(basis, pos));
    }

    public void AddSphere(StandardMaterial3D mat, float radius, Vector3 pos, Vector3? scale = null)
    {
        var basis = scale is null ? Basis.Identity : Basis.FromScale(scale.Value);
        var sph = new SphereMesh { Radius = radius, Height = radius * 2f, RadialSegments = 12, Rings = 6 };
        Bucket(mat).AppendFrom(sph, 0, new Transform3D(basis, pos));
    }

    public ArrayMesh Commit()
    {
        var mesh = new ArrayMesh();
        int surfaceIdx = 0;
        foreach (var (mat, st) in _buckets)
        {
            st.GenerateNormals();
            st.Commit(mesh);
            mesh.SurfaceSetMaterial(surfaceIdx++, mat);
        }
        return mesh;
    }

    public static StandardMaterial3D Mat(Color color, float roughness = 0.78f, float metallic = 0f, bool emit = false, float emitEnergy = 1.1f) => new()
    {
        AlbedoColor = color,
        Roughness = roughness,
        Metallic = metallic,
        EmissionEnabled = emit,
        Emission = emit ? color : Colors.Black,
        EmissionEnergyMultiplier = emit ? emitEnergy : 0f,
    };
}

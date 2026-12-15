using Godot;

namespace OverTheVeil.Battle;

/// <summary>Accumulates geometry into material-grouped surfaces and commits one multi-material ArrayMesh.</summary>
public sealed class MeshPartBuilder
{
    private readonly Dictionary<Material, SurfaceTool> _buckets = new();

    private SurfaceTool Bucket(Material mat)
    {
        if (!_buckets.TryGetValue(mat, out var st))
        {
            st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            _buckets[mat] = st;
        }
        return st;
    }

    private static Basis Rot(Vector3? euler) => euler is null ? Basis.Identity : Basis.FromEuler(euler.Value);

    public void AddMesh(Material mat, Mesh mesh, Transform3D xf) => Bucket(mat).AppendFrom(mesh, 0, xf);

    public void AddBox(Material mat, Vector3 size, Vector3 pos, Vector3? rotEuler = null) =>
        AddMesh(mat, new BoxMesh { Size = size }, new Transform3D(Rot(rotEuler), pos));

    public void AddCapsule(Material mat, float radius, float height, Vector3 pos, Vector3? rotEuler = null) =>
        AddMesh(mat, new CapsuleMesh { Radius = radius, Height = height, RadialSegments = 10, Rings = 4 }, new Transform3D(Rot(rotEuler), pos));

    public void AddCylinder(Material mat, float bottomR, float topR, float height, Vector3 pos, Vector3? rotEuler = null, int segs = 12) =>
        AddMesh(mat, new CylinderMesh { BottomRadius = bottomR, TopRadius = topR, Height = height, RadialSegments = segs }, new Transform3D(Rot(rotEuler), pos));

    public void AddSphere(Material mat, float radius, Vector3 pos, Vector3? scale = null)
    {
        var basis = scale is null ? Basis.Identity : Basis.FromScale(scale.Value);
        AddMesh(mat, new SphereMesh { Radius = radius, Height = radius * 2f, RadialSegments = 12, Rings = 6 }, new Transform3D(basis, pos));
    }

    /// <summary>Elliptical lathe (see <see cref="ShapeKit.Lathe"/>) placed at pos with optional rotation.</summary>
    public void AddLathe(Material mat, IReadOnlyList<Ring> rings, Vector3 pos, Vector3? rotEuler = null, int segs = 14) =>
        AddMesh(mat, ShapeKit.Lathe(rings, segs), new Transform3D(Rot(rotEuler), pos));

    /// <summary>Tapered, round-ended limb spanning joint a to joint b.</summary>
    public void AddLimb(Material mat, Vector3 a, Vector3 b, float ra, float rb, float flatten = 1f, int segs = 9)
    {
        var d = b - a;
        AddMesh(mat, ShapeKit.Limb(d.Length(), ra, rb, flatten, segs), new Transform3D(ShapeKit.AlignY(d), a));
    }

    /// <summary>Thin straight rod (barrel, strap, grate bar) from a to b.</summary>
    public void AddRod(Material mat, Vector3 a, Vector3 b, float radius, int segs = 6)
    {
        var d = b - a;
        AddMesh(mat, new CylinderMesh { BottomRadius = radius, TopRadius = radius, Height = d.Length(), RadialSegments = segs, Rings = 1 },
            new Transform3D(ShapeKit.AlignY(d), (a + b) * 0.5f));
    }

    /// <summary>
    /// Box whose length runs from a to b; its height axis points along <paramref name="up"/> (e.g. a surface
    /// normal for straps and rune grooves, the underside for rifle stocks), width is the remaining axis.
    /// </summary>
    public void AddBeam(Material mat, Vector3 a, Vector3 b, float width, float height, Vector3? up = null)
    {
        var z = (b - a).Normalized();
        var u = up ?? Vector3.Up;
        if (MathF.Abs(u.Normalized().Dot(z)) > 0.98f) u = MathF.Abs(z.Dot(Vector3.Forward)) > 0.9f ? Vector3.Right : Vector3.Forward;
        var y = (u - z * u.Dot(z)).Normalized();
        var x = y.Cross(z);
        AddMesh(mat, new BoxMesh { Size = new Vector3(width, height, (b - a).Length()) }, new Transform3D(new Basis(x, y, z), (a + b) * 0.5f));
    }

    public void AddLump(Material mat, Vector3 radii, Vector3 pos, int seed, float bumpiness = 0.18f, Vector3? rotEuler = null) =>
        AddMesh(mat, ShapeKit.Lump(radii, seed, bumpiness), new Transform3D(Rot(rotEuler), pos));

    public ArrayMesh Commit()
    {
        var mesh = new ArrayMesh();
        int surfaceIdx = 0;
        foreach (var (mat, st) in _buckets)
        {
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

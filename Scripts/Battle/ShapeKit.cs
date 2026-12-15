using Godot;

namespace OverTheVeil.Battle;

/// <summary>One cross-section of a lathe: elliptical ring at height Y with half-widths Rx/Rz, centre shifted by Oz.</summary>
public readonly record struct Ring(float Y, float Rx, float Rz, float Oz = 0f);

/// <summary>
/// Procedural organic geometry for unit meshes: elliptical lathes (torsos, helmets, coats),
/// tapered limbs between joints, and noise-displaced lumps (clay, stone). Seam-free indexed meshes
/// with analytic or smoothed normals; materials are triplanar or shader based so UVs are approximate.
/// </summary>
public static class ShapeKit
{
    /// <summary>Elliptical lathe around local +Y. Rings must be in ascending Y order.</summary>
    public static ArrayMesh Lathe(IReadOnlyList<Ring> rings, int segs = 14)
    {
        int n = rings.Count;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < n; i++)
        {
            var r = rings[i];
            var prev = rings[Math.Max(0, i - 1)];
            var next = rings[Math.Min(n - 1, i + 1)];
            float dy = next.Y - prev.Y, drx = next.Rx - prev.Rx, drz = next.Rz - prev.Rz, doz = next.Oz - prev.Oz;
            for (int j = 0; j < segs; j++)
            {
                float t = j * Mathf.Tau / segs;
                float c = MathF.Cos(t), s = MathF.Sin(t);
                var tp = new Vector3(drx * c, dy, drz * s + doz);
                var tt = new Vector3(-r.Rx * s, 0f, r.Rz * c);
                var nrm = tp.Cross(tt);
                if (nrm.LengthSquared() < 1e-10f) nrm = new Vector3(0f, i == 0 ? -1f : 1f, 0f);
                st.SetNormal(nrm.Normalized());
                st.SetUV(new Vector2((float)j / segs, (float)i / (n - 1)));
                st.AddVertex(new Vector3(r.Rx * c, r.Y, r.Rz * s + r.Oz));
            }
        }
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < segs; j++)
            {
                int a = i * segs + j, b = i * segs + (j + 1) % segs;
                int c = a + segs, d = b + segs;
                // Godot front faces are clockwise as seen from outside.
                st.AddIndex(a); st.AddIndex(b); st.AddIndex(c);
                st.AddIndex(b); st.AddIndex(d); st.AddIndex(c);
            }
        return st.Commit();
    }

    /// <summary>Capsule-like tapered tube of length len along +Y, starting at the origin, with rounded ends.</summary>
    public static ArrayMesh Limb(float len, float r0, float r1, float flatten = 1f, int segs = 9)
    {
        var rings = new List<Ring>
        {
            new(-r0 * 0.75f, 0f, 0f),
            new(-r0 * 0.55f, r0 * 0.68f, r0 * 0.68f * flatten),
            new(-r0 * 0.15f, r0 * 0.97f, r0 * 0.97f * flatten),
            new(len * 0.30f, Mathf.Lerp(r0, r1, 0.15f) * 1.04f, Mathf.Lerp(r0, r1, 0.15f) * 1.04f * flatten),
            new(len * 0.70f, Mathf.Lerp(r0, r1, 0.70f), Mathf.Lerp(r0, r1, 0.70f) * flatten),
            new(len + r1 * 0.15f, r1 * 0.97f, r1 * 0.97f * flatten),
            new(len + r1 * 0.55f, r1 * 0.68f, r1 * 0.68f * flatten),
            new(len + r1 * 0.75f, 0f, 0f),
        };
        return Lathe(rings, segs);
    }

    /// <summary>Ellipsoid displaced by deterministic value noise: chiselled clay, stone, rubble.</summary>
    public static ArrayMesh Lump(Vector3 radii, int seed, float bumpiness = 0.18f, int segs = 14, int rings = 9)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // Pole vertices + ring grid, wrapped in longitude so the mesh is seamless.
        for (int i = 0; i <= rings; i++)
        {
            float phi = Mathf.Pi * i / rings;
            int count = (i == 0 || i == rings) ? 1 : segs;
            for (int j = 0; j < count; j++)
            {
                float th = Mathf.Tau * j / segs;
                var dir = new Vector3(MathF.Sin(phi) * MathF.Cos(th), MathF.Cos(phi), MathF.Sin(phi) * MathF.Sin(th));
                float k = 1f + bumpiness * (Noise3(dir * 2.3f, seed) - 0.5f) * 2f
                             + bumpiness * 0.45f * (Noise3(dir * 5.1f, seed + 7) - 0.5f) * 2f;
                st.SetUV(new Vector2((float)j / segs, (float)i / rings));
                st.AddVertex(new Vector3(dir.X * radii.X, dir.Y * radii.Y, dir.Z * radii.Z) * k);
            }
        }
        int Idx(int ring, int j) => ring == 0 ? 0 : ring == rings ? 1 + (rings - 1) * segs : 1 + (ring - 1) * segs + (j % segs);
        for (int j = 0; j < segs; j++)
        {
            // Latitude runs downward here, so winding is mirrored relative to Lathe (still clockwise outside).
            st.AddIndex(Idx(0, 0)); st.AddIndex(Idx(1, j)); st.AddIndex(Idx(1, j + 1));
            st.AddIndex(Idx(rings, 0)); st.AddIndex(Idx(rings - 1, j + 1)); st.AddIndex(Idx(rings - 1, j));
        }
        for (int i = 1; i < rings - 1; i++)
            for (int j = 0; j < segs; j++)
            {
                int a = Idx(i, j), b = Idx(i, j + 1), c = Idx(i + 1, j), d = Idx(i + 1, j + 1);
                st.AddIndex(a); st.AddIndex(c); st.AddIndex(b);
                st.AddIndex(b); st.AddIndex(c); st.AddIndex(d);
            }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>Basis whose +Y axis points along dir (for limbs, rifles, straps).</summary>
    public static Basis AlignY(Vector3 dir)
    {
        dir = dir.Normalized();
        if (dir.Dot(Vector3.Up) < -0.9999f) return Basis.FromEuler(new Vector3(Mathf.Pi, 0f, 0f));
        if (dir.Dot(Vector3.Up) > 0.9999f) return Basis.Identity;
        return new Basis(new Quaternion(Vector3.Up, dir));
    }

    private static float Noise3(Vector3 p, int seed)
    {
        int xi = Mathf.FloorToInt(p.X), yi = Mathf.FloorToInt(p.Y), zi = Mathf.FloorToInt(p.Z);
        float fx = p.X - xi, fy = p.Y - yi, fz = p.Z - zi;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
        float L(int x, int y, int z) => Hash(x + xi, y + yi, z + zi, seed);
        float x00 = Mathf.Lerp(L(0, 0, 0), L(1, 0, 0), fx), x10 = Mathf.Lerp(L(0, 1, 0), L(1, 1, 0), fx);
        float x01 = Mathf.Lerp(L(0, 0, 1), L(1, 0, 1), fx), x11 = Mathf.Lerp(L(0, 1, 1), L(1, 1, 1), fx);
        return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz);
    }

    private static float Hash(int x, int y, int z, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 144665);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }
}

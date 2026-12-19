using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Builds the battlefield heightmap as an indexed ArrayMesh. The grid is adaptive: ~0.16 m rows across
/// trench lines (so walls are crisp), ~0.35 m columns over the fought-over zone, coarse beyond.
/// Vertex COLOR carries splat weights (R wet mud, G dry earth, B dead grass, A puddle) for the shader.
/// </summary>
public static class TerrainMeshBuilder
{
    public const float HalfWidth = 260f, HalfDepth = 240f; // far skirt reaches the horizon

    public static MeshInstance3D Build()
    {
        float[] xs = Axis(-HalfWidth, HalfWidth, x => MathF.Abs(x) < 52f ? 0.35f : MathF.Abs(x) < 95f ? 1.1f : 4f);
        float[] zs = Axis(-HalfDepth, HalfDepth, z =>
        {
            foreach (var l in TrenchLines.All)
                if (z >= l.MinZ - 2.0f && z <= l.MaxZ + 2.0f) return 0.22f;
                else if (z >= l.MinZ - 3.2f && z <= l.MaxZ + 3.2f) return 0.30f;
            return MathF.Abs(z) < 46f ? 0.45f : MathF.Abs(z) < 85f ? 1.1f : 4f;
        });

        int nx = xs.Length, nz = zs.Length, count = nx * nz;
        var verts = new Vector3[count];
        var colors = new Color[count];
        var uvs = new Vector2[count];

        System.Threading.Tasks.Parallel.For(0, nz, iz =>
        {
            for (int ix = 0; ix < nx; ix++)
            {
                int i = iz * nx + ix;
                float x = xs[ix], z = zs[iz];
                float h = TerrainField.Sample(x, z, out var s);
                verts[i] = new Vector3(x, h, z);
                colors[i] = new Color(s.Wet, s.Earth, s.Grass, s.Puddle);
                uvs[i] = new Vector2(x, z);
            }
        });

        // Normals from central differences on the (non-uniform) grid.
        var normals = new Vector3[count];
        for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                int x0 = Math.Max(ix - 1, 0), x1 = Math.Min(ix + 1, nx - 1);
                int z0 = Math.Max(iz - 1, 0), z1 = Math.Min(iz + 1, nz - 1);
                float dhdx = (verts[iz * nx + x1].Y - verts[iz * nx + x0].Y) / (xs[x1] - xs[x0]);
                float dhdz = (verts[z1 * nx + ix].Y - verts[z0 * nx + ix].Y) / (zs[z1] - zs[z0]);
                normals[iz * nx + ix] = new Vector3(-dhdx, 1f, -dhdz).Normalized();
            }

        var indices = new int[(nx - 1) * (nz - 1) * 6];
        int k = 0;
        for (int iz = 0; iz < nz - 1; iz++)
            for (int ix = 0; ix < nx - 1; ix++)
            {
                int a = iz * nx + ix, b = a + 1, c = a + nx, d = c + 1;
                // Godot front faces are clockwise seen from the front (above).
                indices[k++] = a; indices[k++] = b; indices[k++] = d;
                indices[k++] = a; indices[k++] = d; indices[k++] = c;
            }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return new MeshInstance3D { Mesh = mesh, MaterialOverride = BuildMaterial(), Name = "Terrain" };
    }

    private static float[] Axis(float min, float max, Func<float, float> step)
    {
        var list = new List<float>();
        for (float v = min; v < max; v += step(v)) list.Add(v);
        list.Add(max);
        return list.ToArray();
    }

    private static ShaderMaterial BuildMaterial()
    {
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/battlefield_terrain.gdshader") };
        var wet = TerrainTextures.Get(TerrainTextures.Layer.WetMud);
        var earth = TerrainTextures.Get(TerrainTextures.Layer.DryEarth);
        var grass = TerrainTextures.Get(TerrainTextures.Layer.DeadGrass);
        mat.SetShaderParameter("wet_albedo", wet.Albedo);
        mat.SetShaderParameter("wet_normal", wet.Normal);
        mat.SetShaderParameter("earth_albedo", earth.Albedo);
        mat.SetShaderParameter("earth_normal", earth.Normal);
        mat.SetShaderParameter("grass_albedo", grass.Albedo);
        mat.SetShaderParameter("grass_normal", grass.Normal);
        mat.SetShaderParameter("breakup_noise", TerrainTextures.BreakupNoise());
        return mat;
    }
}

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
                float creviceAo = ComputeCreviceAo(x, z, s.Puddle, out float trample);
                // R = trench/crater crevice AO, G = 1 - trampling, B = 1 - puddle hint, A = 1 - grass (defaults clean on probe quads)
                colors[i] = new Color(creviceAo, 1f - trample, 1f - Math.Clamp(s.Puddle, 0f, 1f), 1f - Math.Clamp(s.Grass, 0f, 1f));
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

    private const float TrampledReach = 6f;

    private static float ComputeCreviceAo(float x, float z, float puddle, out float trample)
    {
        float minD = 99f;
        foreach (var l in TrenchLines.All)
        {
            if (z < l.MinZ - TrampledReach || z > l.MaxZ + TrampledReach) continue;
            minD = MathF.Min(minD, l.Query(x, z).Dist);
        }
        foreach (var l in TrenchLines.AuxLines)
        {
            if (z < l.MinZ - TrampledReach || z > l.MaxZ + TrampledReach || x < l.MinX - TrampledReach || x > l.MaxX + TrampledReach) continue;
            minD = MathF.Min(minD, l.Query(x, z).Dist);
        }

        trample = 1f - Math.Clamp((minD - TrenchLines.TopHalfWidth) / (TrampledReach - TrenchLines.TopHalfWidth), 0f, 1f);
        float ao = 1.0f;
        float outer = TrenchLines.TopHalfWidth + 0.65f;
        if (minD < outer)
        {
            float t = Math.Clamp(minD / outer, 0f, 1f);
            ao = 0.34f + 0.66f * (t * t * (3f - 2f * t));
        }
        if (puddle > 0.08f)
            ao = MathF.Min(ao, 1.0f - Math.Clamp(puddle, 0f, 1f) * 0.38f);
        return ao;
    }

    private static ShaderMaterial BuildMaterial()
    {
        var archetype = TerrainField.ActiveLayout?.Archetype ?? BattlefieldArchetype.ContestedRidge;
        string matPath = archetype switch
        {
            BattlefieldArchetype.ShellHoleBog => "res://materials/terrain_passchendaele.tres",
            BattlefieldArchetype.FortifiedRedoubt => "res://materials/terrain_verdun.tres",
            _ => "res://materials/terrain_vimy.tres",
        };
        if (ResourceLoader.Exists(matPath))
        {
            var res = GD.Load<ShaderMaterial>(matPath);
            if (res is not null) return WithTiles((ShaderMaterial)res.Duplicate());
        }
        var fallback = GD.Load<Shader>("res://shaders/passchendaele_mud_water.gdshader");
        return WithTiles(new ShaderMaterial { Shader = fallback });
    }

    private static ShaderMaterial WithTiles(ShaderMaterial material)
    {
        material.SetShaderParameter("ground_colour", GroundTiles.Colour);
        material.SetShaderParameter("ground_normal", GroundTiles.Normal);
        var scale = material.GetShaderParameter("world_scale");
        material.SetShaderParameter("ground_noise", GroundNoise.For(scale.VariantType == Variant.Type.Float ? scale.AsSingle() : 0.28f)); // the shader's own default
        material.SetShaderParameter("ground_noise_half", GroundNoise.HalfSize);
        return material;
    }
}

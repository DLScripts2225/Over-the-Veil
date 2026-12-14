using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Modular trench pieces, built procedurally once and instanced via MultiMesh:
/// corrugated-iron revetment sheet, burlap sandbag, wooden duckboard, revetment picket.
/// All meshes are centred on their origin; X runs along the trench.
/// </summary>
public static class TrenchKit
{
    public const float PanelWidth = 1.9f, PanelHeight = 1.55f;
    public const float BagLength = 0.62f, BagHeight = 0.2f, BagDepth = 0.36f;
    public const float DuckLength = 1.9f;

    public static ArrayMesh CorrugatedPanel()
    {
        const int cols = 64, rows = 3;
        const float pitch = 0.135f, depth = 0.032f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= cols; c++)
            {
                float x = (c / (float)cols - 0.5f) * PanelWidth;
                float y = (r / (float)rows - 0.5f) * PanelHeight;
                float ph = x / pitch * MathF.Tau;
                // Slight bow and a dent so tiles don't look stamped.
                float z = MathF.Sin(ph) * depth + 0.03f * MathF.Sin(y * 1.7f + 0.5f) * MathF.Cos(x * 1.3f);
                float dz = MathF.Cos(ph) * depth * MathF.Tau / pitch;
                st.SetNormal(new Vector3(-dz, 0f, 1f).Normalized());
                st.SetUV(new Vector2(c / (float)cols, r / (float)rows));
                st.AddVertex(new Vector3(x, y, z));
            }
        Grid(st, cols, rows);
        return st.Commit();
    }

    /// <summary>Pillow-shaped sack: a UV sphere pushed toward a superellipsoid, slumped and pinched at the tied ends.</summary>
    public static ArrayMesh Sandbag()
    {
        var src = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 18, Rings = 9 }.GetMeshArrays();
        var verts = (Vector3[])src[(int)Mesh.ArrayType.Vertex];
        var indices = (int[])src[(int)Mesh.ArrayType.Index];
        for (int i = 0; i < verts.Length; i++)
        {
            var p = verts[i] * 2f; // unit sphere
            float x = SPow(p.X, 0.55f), y = SPow(p.Y, 0.7f), z = SPow(p.Z, 0.55f);
            float pinch = 1f - 0.25f * MathF.Pow(MathF.Abs(x), 6f);   // tied ends taper
            float slump = 1f - 0.18f * MathF.Max(0f, y);               // sags flat under its weight
            verts[i] = new Vector3(x * BagLength * 0.5f, y * BagHeight * 0.5f * slump * pinch, z * BagDepth * 0.5f * pinch);
        }
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var v in verts) st.AddVertex(v);
        foreach (int i in indices) st.AddIndex(i);
        st.GenerateNormals();
        return st.Commit();
    }

    public static ArrayMesh Duckboard()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (float z in new[] { -0.2f, 0.2f })
            st.AppendFrom(new BoxMesh { Size = new Vector3(DuckLength, 0.07f, 0.08f) }, 0, new Transform3D(Basis.Identity, new Vector3(0f, -0.04f, z)));
        var rng = new Random(7);
        for (float x = -DuckLength * 0.5f + 0.08f; x < DuckLength * 0.5f; x += 0.19f)
        {
            float yaw = (float)(rng.NextDouble() - 0.5) * 0.08f;
            st.AppendFrom(new BoxMesh { Size = new Vector3(0.12f, 0.03f, 0.62f) }, 0,
                new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)), new Vector3(x, 0.01f, 0f)));
        }
        return st.Commit();
    }

    public static ArrayMesh Picket()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.AppendFrom(new BoxMesh { Size = new Vector3(0.09f, PanelHeight + 0.25f, 0.09f) }, 0, Transform3D.Identity);
        return st.Commit();
    }

    // Materials ---------------------------------------------------------------------------------

    public static StandardMaterial3D RustyIron() => new()
    {
        AlbedoTexture = NoiseRamp(0.04f, new Color(0.26f, 0.24f, 0.21f), new Color(0.47f, 0.29f, 0.17f)),
        Metallic = 0.25f,
        Roughness = 0.75f,
        Uv1Triplanar = true,
        Uv1WorldTriplanar = true,
        Uv1Scale = new Vector3(0.7f, 0.7f, 0.7f),
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    public static StandardMaterial3D Burlap() => new()
    {
        AlbedoTexture = NoiseRamp(0.35f, new Color(0.36f, 0.31f, 0.24f), new Color(0.58f, 0.51f, 0.40f)),
        VertexColorUseAsAlbedo = true,   // per-instance tint from MultiMesh colours
        Roughness = 1.0f,
        Uv1Triplanar = true,
        Uv1WorldTriplanar = true,
        Uv1Scale = new Vector3(2f, 2f, 2f),
    };

    public static StandardMaterial3D WetTimber() => new()
    {
        AlbedoTexture = NoiseRamp(0.08f, new Color(0.13f, 0.10f, 0.07f), new Color(0.27f, 0.21f, 0.15f)),
        Roughness = 0.62f,
        Uv1Triplanar = true,
        Uv1WorldTriplanar = true,
        Uv1Scale = new Vector3(0.6f, 3f, 0.6f),
    };

    public static NoiseTexture2D NoiseRamp(float freq, Color a, Color b)
    {
        var g = new Gradient();
        g.SetColor(0, a);
        g.SetColor(1, b);
        return new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true, ColorRamp = g,
            Noise = new FastNoiseLite { Frequency = freq, FractalOctaves = 4, Seed = (int)(freq * 1000f) },
        };
    }

    private static float SPow(float v, float e) => MathF.Sign(v) * MathF.Pow(MathF.Abs(v), e);

    private static void Grid(SurfaceTool st, int cols, int rows)
    {
        int stride = cols + 1;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int a = r * stride + c, b = a + 1, d = a + stride, e = d + 1;
                st.AddIndex(a); st.AddIndex(b); st.AddIndex(d);
                st.AddIndex(b); st.AddIndex(e); st.AddIndex(d);
            }
    }
}

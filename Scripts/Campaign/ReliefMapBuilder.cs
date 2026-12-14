using Godot;

namespace OverTheVeil.Campaign;

/// <summary>
/// Moulded topographic relief map of the Western Front (raised Ardennes/Vosges, recessed Meuse/Marne
/// valleys) with the parchment shader, plus a plaster-board skirt so it sits on the table as a slab.
/// </summary>
public static class ReliefMapBuilder
{
    public const float TableTop = -0.095f;

    public static Node3D Build()
    {
        var root = new Node3D { Name = "ReliefMap" };
        root.AddChild(new MeshInstance3D { Mesh = BuildRelief(), MaterialOverride = BuildParchment(), Name = "Relief" });
        root.AddChild(new MeshInstance3D
        {
            Mesh = BuildSkirt(),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.24f, 0.17f), Roughness = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
            Name = "Board",
        });
        return root;
    }

    private static ArrayMesh BuildRelief()
    {
        const int nx = 224, nz = 140;
        float w = CampaignMapTexture.MapWidth, d = CampaignMapTexture.MapDepth;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int iz = 0; iz <= nz; iz++)
            for (int ix = 0; ix <= nx; ix++)
            {
                float u = (float)ix / nx, v = (float)iz / nz;
                float x = (u - 0.5f) * w, z = (v - 0.5f) * d;
                st.SetUV(new Vector2(u, v));
                st.AddVertex(new Vector3(x, CampaignMapTexture.SampleHeight(x, z), z));
            }
        int stride = nx + 1;
        for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                int a = iz * stride + ix, b = a + 1, c = a + stride, e = c + 1;
                st.AddIndex(a); st.AddIndex(b); st.AddIndex(e);
                st.AddIndex(a); st.AddIndex(e); st.AddIndex(c);
            }
        st.GenerateNormals();
        st.GenerateTangents();
        return st.Commit();
    }

    /// <summary>Vertical edge strips from the relief rim down to the tabletop.</summary>
    private static ArrayMesh BuildSkirt()
    {
        float hw = CampaignMapTexture.MapWidth * 0.5f, hd = CampaignMapTexture.MapDepth * 0.5f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int n = 96;

        void Edge(Func<float, Vector2> at)
        {
            for (int i = 0; i < n; i++)
            {
                var p0 = at((float)i / n); var p1 = at((float)(i + 1) / n);
                var t0 = new Vector3(p0.X, CampaignMapTexture.SampleHeight(p0.X, p0.Y), p0.Y);
                var t1 = new Vector3(p1.X, CampaignMapTexture.SampleHeight(p1.X, p1.Y), p1.Y);
                var b0 = new Vector3(p0.X, TableTop, p0.Y);
                var b1 = new Vector3(p1.X, TableTop, p1.Y);
                st.AddVertex(t0); st.AddVertex(t1); st.AddVertex(b1);
                st.AddVertex(t0); st.AddVertex(b1); st.AddVertex(b0);
            }
        }

        // Walk the rim so each strip faces outward.
        Edge(t => new Vector2(-hw + t * 2f * hw, -hd)); // north, facing -Z
        Edge(t => new Vector2(hw, -hd + t * 2f * hd));  // east
        Edge(t => new Vector2(hw - t * 2f * hw, hd));   // south
        Edge(t => new Vector2(-hw, hd - t * 2f * hd));  // west
        st.GenerateNormals();
        return st.Commit();
    }

    private static ShaderMaterial BuildParchment()
    {
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/parchment_map.gdshader") };
        var mapTex = TryLoadMapImage("Assets/Maps/western_front_1916.png")
                     ?? TryLoadMapImage("Assets/Maps/western_front_1916.jpg")
                     ?? CampaignMapTexture.BuildAlbedoTexture(1024, 640);
        mat.SetShaderParameter("map_albedo", mapTex);
        mat.SetShaderParameter("paper_grain", new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, AsNormalMap = true, BumpStrength = 4f, GenerateMipmaps = true,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular, Frequency = 0.09f, FractalOctaves = 2, Seed = 1914 },
        });
        mat.SetShaderParameter("stain_noise", new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.012f, FractalOctaves = 5, Seed = 1918 },
        });
        return mat;
    }

    private static ImageTexture? TryLoadMapImage(string relPath)
    {
        string abs = ProjectSettings.GlobalizePath("res://" + relPath);
        if (!System.IO.File.Exists(abs)) return null;
        var img = new Image();
        if (img.Load(abs) != Error.Ok) return null;
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
}

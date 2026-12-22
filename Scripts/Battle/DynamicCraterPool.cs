using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Pooled, terrain-conforming artillery shell craters: combines ground-projected scorched mud
/// decals with a MultiMesh pool of torn-earth rim meshes, capped at MaxCraters for steady FPS.
/// </summary>
public partial class DynamicCraterPool : Node3D
{
    public const int MaxCraters = TerrainField.MaxDynamicCraters;

    private readonly Decal?[] _decals = new Decal?[MaxCraters];
    private MultiMesh _rimMm = null!;
    private int _cursor;
    private int _activeCount;
    private readonly Random _rng = new(1918);

    public override void _Ready()
    {
        _rimMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = BuildRimMesh(),
            InstanceCount = MaxCraters,
            VisibleInstanceCount = 0,
        };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.38f, 0.32f, 0.26f), // the tile averages 0.42, so this matches the ground
            AlbedoTexture = ImageTexture.CreateFromImage(GD.Load<Image>(GroundTiles.PathOf("mud", "colour"))),
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = Vector3.One * 0.4f,
            Roughness = 0.95f,
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _rimMm,
            MaterialOverride = mat,
            Layers = 1,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    public void SpawnCrater(Vector3 worldPos, float radius)
    {
        radius = Math.Clamp(radius, 1.1f, 3.0f);
        TerrainField.AddDynamicCrater(worldPos.X, worldPos.Z, radius, radius * 0.25f);

        int slot = _cursor++ % MaxCraters;
        _activeCount = Math.Min(MaxCraters, _activeCount + 1);

        float y = TerrainField.SampleHeight(worldPos.X, worldPos.Z);
        Vector3 normal = SampleTerrainNormal(worldPos.X, worldPos.Z);
        float yaw = (float)(_rng.NextDouble() * Math.PI * 2.0);

        var decal = _decals[slot];
        if (decal is null)
        {
            decal = new Decal
            {
                CullMask = 1,
                TextureAlbedo = DecalTextures.CraterAlbedo(),
                TextureNormal = DecalTextures.CraterNormal(),
                AlbedoMix = 0.92f,
                NormalFade = 0.6f,
            };
            AddChild(decal);
            _decals[slot] = decal;
        }
        decal.Size = new Vector3(radius * 2.7f, 4.5f, radius * 2.7f);
        decal.Position = new Vector3(worldPos.X, y, worldPos.Z);
        decal.Rotation = new Vector3(0f, yaw, 0f);

        Vector3 right = normal.Cross(Vector3.Forward);
        if (right.LengthSquared() < 1e-4f) right = normal.Cross(Vector3.Right);
        right = right.Normalized();
        Vector3 fwd = right.Cross(normal).Normalized();
        var align = new Basis(right, normal, fwd) * Basis.FromEuler(new Vector3(0f, yaw, 0f));
        float rimY = Math.Clamp(radius * 0.55f, 0.6f, 1.5f);
        var xf = new Transform3D(align.Scaled(new Vector3(radius, rimY, radius)), new Vector3(worldPos.X, y - 0.03f, worldPos.Z));

        _rimMm.SetInstanceTransform(slot, xf);
        _rimMm.VisibleInstanceCount = _activeCount;
    }

    private static Vector3 SampleTerrainNormal(float x, float z)
    {
        const float e = 0.45f;
        float dhdx = (TerrainField.SampleHeight(x + e, z) - TerrainField.SampleHeight(x - e, z)) / (2f * e);
        float dhdz = (TerrainField.SampleHeight(x, z + e) - TerrainField.SampleHeight(x, z - e)) / (2f * e);
        return new Vector3(-dhdx, 1f, -dhdz).Normalized();
    }

    private static ArrayMesh BuildRimMesh()
    {
        const int segs = 24;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var ringPts = new Vector3[segs, 3];
        for (int i = 0; i < segs; i++)
        {
            float a = i * MathF.Tau / segs;
            float lump = 1f + 0.14f * MathF.Sin(a * 5f + 0.7f) + 0.09f * MathF.Cos(a * 3f - 1.1f);
            float hLump = 1f + 0.28f * MathF.Sin(a * 7f + 1.3f);
            float ca = MathF.Cos(a), sa = MathF.Sin(a);
            ringPts[i, 0] = new Vector3(ca * 0.72f * lump, -0.04f, sa * 0.72f * lump);
            ringPts[i, 1] = new Vector3(ca * 0.96f * lump, 0.18f * hLump, sa * 0.96f * lump);
            ringPts[i, 2] = new Vector3(ca * 1.25f * lump, -0.02f, sa * 1.25f * lump);
        }

        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            for (int r = 0; r < 2; r++)
            {
                Vector3 a = ringPts[i, r], b = ringPts[next, r], c = ringPts[i, r + 1], d = ringPts[next, r + 1];
                st.AddVertex(a); st.AddVertex(c); st.AddVertex(d);
                st.AddVertex(a); st.AddVertex(d); st.AddVertex(b);
            }
        }

        st.GenerateNormals();
        return st.Commit();
    }
}

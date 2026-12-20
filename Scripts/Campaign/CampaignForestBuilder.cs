using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.Campaign;

/// <summary>
/// Scatters Europe's deciduous and evergreen woodland canopy tufts via a single
/// MultiMeshInstance3D draw call with per-instance color variation and real shadows,
/// giving forested hills (Vosges, Ardennes, Black Forest, Bavaria, Massif Central)
/// tangible 3D depth without cluttering cities or rivers.
/// </summary>
public partial class CampaignForestBuilder : Node3D
{
    private const float GridStep = 0.54f;
    private const int MaxTrees = 3600;

    public void Build(Func<float, float, float> sampleMeshHeight)
    {
        foreach (Node c in GetChildren()) c.QueueFree();

        var cities = EuropeMapData.Cities;
        var transforms = new List<Transform3D>(MaxTrees);
        var colors = new List<Color>(MaxTrees);

        // Precompute woodland focus centers in world space (Vosges, Ardennes, Black Forest, Bavaria, Harz, Brandenburg, Massif Central, Brittany, Carpathian foothills)
        var regions = new (float X, float Z, float Rx, float Rz, float W)[]
        {
            MakeRegion(6.9f,  48.1f, 1.5f, 1.5f, 0.45f), // Vosges
            MakeRegion(5.5f,  50.1f, 2.0f, 1.2f, 0.42f), // Ardennes / Eifel
            MakeRegion(8.3f,  48.2f, 1.6f, 1.8f, 0.48f), // Black Forest
            MakeRegion(11.6f, 49.0f, 3.2f, 1.6f, 0.36f), // Bavaria / Franconia
            MakeRegion(10.6f, 51.7f, 2.0f, 1.2f, 0.38f), // Harz / Thuringia
            MakeRegion(13.8f, 52.8f, 2.8f, 1.6f, 0.28f), // Brandenburg
            MakeRegion(3.2f,  45.2f, 2.6f, 1.8f, 0.38f), // Massif Central
            MakeRegion(-2.8f, 48.2f, 2.0f, 1.0f, 0.26f), // Brittany
            MakeRegion(21.5f, 49.2f, 3.5f, 1.6f, 0.36f), // Carpathian foothills
            MakeRegion(15.2f, 47.0f, 2.2f, 1.2f, 0.32f), // Styria
        };

        var rng = new Random(191408);
        float minX = -EuropeMapData.HalfW + 1.5f;
        float maxX = EuropeMapData.HalfW - 1.5f;
        float minZ = -EuropeMapData.HalfD + 1.5f;
        float maxZ = EuropeMapData.HalfD - 1.5f;

        for (float gz = minZ; gz <= maxZ && transforms.Count < MaxTrees; gz += GridStep)
        {
            for (float gx = minX; gx <= maxX && transforms.Count < MaxTrees; gx += GridStep)
            {
                float x = gx + ((float)rng.NextDouble() - 0.5f) * GridStep * 0.85f;
                float z = gz + ((float)rng.NextDouble() - 0.5f) * GridStep * 0.85f;

                if (EuropeMapData.SampleCoastSignedDist(x, z) <= 0.38f) continue;

                float h = sampleMeshHeight(x, z);
                if (h < 0.17f || h > 1.08f) continue;

                float n = MathF.Sin(x * 0.48f + 1.9f) * MathF.Cos(z * 0.44f - 1.1f) * 0.5f + 0.5f;
                float boost = 0f;
                for (int r = 0; r < regions.Length; r++)
                {
                    var reg = regions[r];
                    float dx = (x - reg.X) / reg.Rx;
                    float dz = (z - reg.Z) / reg.Rz;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < 1.8f) boost += reg.W * MathF.Exp(-d2);
                }

                float density = n + boost;
                if (density < 0.66f) continue;

                // Skip inside rivers
                if (EuropeMapData.SampleRiverDist(x, z) < 0.34f) continue;

                // Skip near cities so gold plinths & labels stay unobstructed
                bool nearCity = false;
                for (int i = 0; i < cities.Count; i++)
                {
                    float dx = x - cities[i].X;
                    float dz = z - cities[i].Z;
                    if (dx * dx + dz * dz < 1.12f * 1.12f)
                    {
                        nearCity = true;
                        break;
                    }
                }
                if (nearCity) continue;

                // Thin slightly for natural glades
                if (rng.NextDouble() > Math.Clamp((density - 0.56f) * 1.35f, 0.25f, 0.92f)) continue;

                float scaleXZ = 0.16f + (float)rng.NextDouble() * 0.13f;
                float scaleY = 0.18f + (float)rng.NextDouble() * 0.18f;
                float yaw = (float)rng.NextDouble() * MathF.Tau;
                var basis = Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(new Vector3(scaleXZ, scaleY, scaleXZ));
                transforms.Add(new Transform3D(basis, new Vector3(x, h - 0.02f, z)));

                // Vary between deep evergreen pine (high/east) and rich deciduous green
                bool evergreen = h > 0.42f || rng.NextDouble() < 0.52;
                float tint = 0.85f + (float)rng.NextDouble() * 0.30f;
                var col = evergreen
                    ? new Color(0.08f * tint, 0.16f * tint, 0.075f * tint)
                    : new Color(0.14f * tint, 0.24f * tint, 0.105f * tint);
                colors.Add(col);
            }
        }

        if (transforms.Count == 0) return;

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.93f,
            Metallic = 0.0f,
        };
        var mesh = BuildCanopyClusterMesh(mat);

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
            mm.SetInstanceColor(i, colors[i]);
        }

        AddChild(new MultiMeshInstance3D
        {
            Name = "ForestCanopyMultiMesh",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static (float X, float Z, float Rx, float Rz, float W) MakeRegion(float lon, float lat, float sLon, float sLat, float w)
    {
        var (x, z) = EuropeMapData.Geo(lon, lat);
        return (x, z, sLon * EuropeMapData.DegLonToX, sLat * EuropeMapData.DegLatToZ, w);
    }

    private static Mesh BuildCanopyClusterMesh(Material mat)
    {
        var b = new MeshPartBuilder();
        // Compact 3-crown conifer/broadleaf cluster for organic silhouette in 1 draw call
        b.AddCylinder(mat, 0.08f, 0.62f, 1.05f, new Vector3(0f, 0.52f, 0f), segs: 6);
        b.AddCylinder(mat, 0.06f, 0.48f, 0.80f, new Vector3(0.32f, 0.40f, 0.18f), segs: 6);
        b.AddCylinder(mat, 0.06f, 0.46f, 0.76f, new Vector3(-0.28f, 0.38f, -0.22f), segs: 6);
        return b.Commit();
    }
}

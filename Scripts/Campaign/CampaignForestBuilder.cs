using Godot;

namespace OverTheVeil.Campaign;

/// <summary>
/// Scatters Europe's broadleaf and pine woods as baked clumps (MapModels), one MultiMesh per clump shape,
/// giving forested hills (Vosges, Ardennes, Black Forest, Bavaria, Massif Central)
/// tangible 3D depth without cluttering cities or rivers.
/// </summary>
public partial class CampaignForestBuilder : Node3D
{
    private const float GridStep = 0.54f;
    private const int MaxTrees = 3600;
    private static readonly string[] Shapes = { "pines_0", "pines_1", "leaves_0", "leaves_1" };

    public void Build(Func<float, float, float> sampleMeshHeight)
    {
        foreach (Node c in GetChildren()) c.QueueFree();

        var cities = EuropeMapData.Cities;
        var clumps = Shapes.Select(_ => new List<(Transform3D At, Color Tint)>()).ToArray();
        int planted = 0;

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

        for (float gz = minZ; gz <= maxZ && planted < MaxTrees; gz += GridStep)
        {
            for (float gx = minX; gx <= maxX && planted < MaxTrees; gx += GridStep)
            {
                float x = gx + ((float)rng.NextDouble() - 0.5f) * GridStep * 0.85f;
                float z = gz + ((float)rng.NextDouble() - 0.5f) * GridStep * 0.85f;

                if (MapRelief.CoastAt(x, z) <= 0.30f) continue;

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

                float size = 0.72f + (float)rng.NextDouble() * 0.42f;
                float tall = size * (0.85f + (float)rng.NextDouble() * 0.35f);
                float yaw = (float)rng.NextDouble() * MathF.Tau;
                var basis = Basis.FromEuler(new Vector3(0f, yaw, 0f)) * Basis.FromScale(new Vector3(size, tall, size));
                bool evergreen = h > 0.42f || rng.NextDouble() < 0.38;
                float tint = 0.82f + (float)rng.NextDouble() * 0.18f;
                clumps[(evergreen ? 0 : 2) + rng.Next(2)].Add((new Transform3D(basis, new Vector3(x, h - 0.02f, z)), new Color(tint, tint, tint)));
                planted++;
            }
        }

        for (int shape = 0; shape < Shapes.Length; shape++)
        {
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = MapModels.Load(Shapes[shape]),
                InstanceCount = clumps[shape].Count,
            };
            for (int i = 0; i < clumps[shape].Count; i++)
            {
                mm.SetInstanceTransform(i, clumps[shape][i].At);
                mm.SetInstanceColor(i, clumps[shape][i].Tint);
            }
            AddChild(new MultiMeshInstance3D { Name = $"Woods_{Shapes[shape]}", Multimesh = mm });
        }
    }

    private static (float X, float Z, float Rx, float Rz, float W) MakeRegion(float lon, float lat, float sLon, float sLat, float w)
    {
        var (x, z) = EuropeMapData.Geo(lon, lat);
        return (x, z, sLon * EuropeMapData.DegLonToX, sLat * EuropeMapData.DegLatToZ, w);
    }
}

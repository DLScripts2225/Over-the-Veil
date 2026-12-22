using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// MultiMesh scatter of battlefield debris: ruined masonry, planks and rubble.
/// </summary>
public static class ScatterBuilder
{
    public static void Build(Node3D parent, IReadOnlyList<BattleObjective> objectives)
    {
        BuildRuins(parent, objectives);
        BuildBattleDebris(parent);
    }

    // Ruins -----------------------------------------------------------------------------------

    private static void BuildRuins(Node3D parent, IReadOnlyList<BattleObjective> objectives)
    {
        var layout = TerrainField.ActiveLayout;
        var rng = new Random((layout?.Seed ?? 1871) + 31);
        float density = layout?.RuinDensity ?? 1.0f;
        int perObj = Math.Max(10, (int)MathF.Round(24 * density));
        var walls = new List<Transform3D>();
        var stones = new List<Transform3D>();
        foreach (var obj in objectives)
        {
            for (int i = 0; i < perObj; i++)
            {
                float ang = (float)rng.NextDouble() * MathF.Tau;
                float dist = 4.6f + (float)rng.NextDouble() * 4.2f;
                float x = obj.Position.X + MathF.Cos(ang) * dist, z = obj.Position.Z + MathF.Sin(ang) * dist;
                if (BattleTrees.InCrater(x, z)) continue;
                bool wall = i < (int)(4 * density);
                var size = wall
                    ? new Vector3(1.4f + (float)rng.NextDouble() * 2.2f, 0.6f + (float)rng.NextDouble() * 1.3f, 0.42f)
                    : new Vector3(0.25f + (float)rng.NextDouble() * 0.5f, 0.18f + (float)rng.NextDouble() * 0.3f, 0.25f + (float)rng.NextDouble() * 0.45f);
                var basis = Basis.FromEuler(new Vector3(wall ? 0.03f : (float)rng.NextDouble(), (float)rng.NextDouble() * MathF.Tau, wall ? 0.02f : (float)rng.NextDouble())).Scaled(size);
                float y = TerrainField.SampleHeight(x, z);
                (wall ? walls : stones).Add(new Transform3D(basis, new Vector3(x, y + size.Y * (wall ? 0.4f : 0.15f), z)));
            }
        }
        var stone = new StandardMaterial3D
        {
            AlbedoTexture = TrenchKit.NoiseRamp(0.6f, new Color(0.16f, 0.15f, 0.13f), new Color(0.40f, 0.37f, 0.33f)),
            Roughness = 0.9f,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
        };
        const int shapes = 4;
        for (int k = 0; k < shapes; k++)
        {
            var some = walls.Where((_, i) => i % shapes == k).ToList();
            if (some.Count > 0) parent.AddChild(TrenchBuilder.Instance(RuinMeshes.BrokenWall(k + 5), stone, some, $"RuinWalls{k}"));
        }
        if (stones.Count > 0) parent.AddChild(TrenchBuilder.Instance(RuinMeshes.Stone(3), stone, stones, "RuinStones"));
    }

    // No Man's Land debris --------------------------------------------------------------------

    private static void BuildBattleDebris(Node3D parent)
    {
        var layout = TerrainField.ActiveLayout;
        var rng = new Random((layout?.Seed ?? 1917) + 73);
        var planks = new List<Transform3D>();
        var rubble = new List<Transform3D>();

        bool InWireGap(float x, float z)
        {
            if (layout is null) return false;
            foreach (var g in layout.WireGaps)
                if (MathF.Abs(x - g.X) <= g.HalfWidth && MathF.Abs(z - g.Z) <= 4.0f) return true;
            return false;
        }

        int guard = 0;
        while ((planks.Count < 75 || rubble.Count < 110) && guard++ < 2200)
        {
            float x = (float)(rng.NextDouble() * 88.0 - 44.0);
            float z = (float)(rng.NextDouble() * 44.0 - 22.0);
            if (BattleTrees.NearTrench(x, z, 2.2f) || BattleTrees.InCrater(x, z) || InWireGap(x, z)) continue;
            float y = TerrainField.SampleHeight(x, z);

            if (planks.Count < 75 && rng.NextDouble() < 0.42)
            {
                float len = 0.9f + (float)rng.NextDouble() * 1.4f;
                var basis = Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.25f, (float)rng.NextDouble() * MathF.Tau, (float)(rng.NextDouble() - 0.5) * 0.22f))
                    .Scaled(new Vector3(len, 0.06f, 0.14f + (float)rng.NextDouble() * 0.10f));
                planks.Add(new Transform3D(basis, new Vector3(x, y + 0.03f, z)));
            }
            else if (rubble.Count < 110)
            {
                float s = 0.16f + (float)rng.NextDouble() * 0.34f;
                var basis = Basis.FromEuler(new Vector3((float)rng.NextDouble(), (float)rng.NextDouble() * MathF.Tau, (float)rng.NextDouble()))
                    .Scaled(new Vector3(s * 1.2f, s * 0.65f, s));
                rubble.Add(new Transform3D(basis, new Vector3(x, y + s * 0.22f, z)));
            }
        }

        if (planks.Count > 0)
            parent.AddChild(TrenchBuilder.Instance(new BoxMesh { Size = Vector3.One }, TrenchKit.WetTimber(), planks, "DebrisPlanks"));
        if (rubble.Count > 0)
        {
            var rMat = new StandardMaterial3D
            {
                AlbedoTexture = TrenchKit.NoiseRamp(0.55f, new Color(0.11f, 0.10f, 0.09f), new Color(0.30f, 0.28f, 0.25f)),
                Roughness = 0.95f,
                Uv1Triplanar = true,
                Uv1WorldTriplanar = true,
            };
            parent.AddChild(TrenchBuilder.Instance(RuinMeshes.Stone(9), rMat, rubble, "DebrisRubble"));
        }
    }
}

using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// MultiMesh scatter of battlefield debris: shell-shattered tree stumps (3 procedural variants),
/// concertina barbed-wire coils on screw pickets in front of each fire trench, and ruined masonry.
/// </summary>
public static class ScatterBuilder
{
    public static void Build(Node3D parent, IReadOnlyList<BattleObjective> objectives)
    {
        BuildTrees(parent);
        BuildWire(parent);
        BuildRuins(parent, objectives);
        BuildBattleDebris(parent);
    }

    private static bool NearTrench(float x, float z, float margin)
    {
        foreach (var l in TrenchLines.All)
        {
            if (z < l.MinZ - margin || z > l.MaxZ + margin) continue;
            if (l.Query(x, z).Dist < margin) return true;
        }
        foreach (var l in TrenchLines.AuxLines)
        {
            if (z < l.MinZ - margin || z > l.MaxZ + margin || x < l.MinX - margin || x > l.MaxX + margin) continue;
            if (l.Query(x, z).Dist < margin) return true;
        }
        return false;
    }

    private static bool InCrater(float x, float z)
    {
        foreach (var c in TerrainField.Craters)
            if ((x - c.X) * (x - c.X) + (z - c.Z) * (z - c.Z) < c.Radius * c.Radius * 0.8f) return true;
        return false;
    }

    // Trees ----------------------------------------------------------------------------------

    private static void BuildTrees(Node3D parent)
    {
        var layout = TerrainField.ActiveLayout;
        var rng = new Random(layout?.Seed ?? 1916);
        var bark = new StandardMaterial3D
        {
            AlbedoTexture = TrenchKit.NoiseRamp(0.12f, new Color(0.09f, 0.08f, 0.07f), new Color(0.28f, 0.24f, 0.20f)),
            NormalEnabled = true,
            NormalScale = 0.9f,
            NormalTexture = TrenchKit.NormalNoise(0.16f, 3.2f),
            Roughness = 0.94f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = new Vector3(1.5f, 0.3f, 1.5f),
        };
        var buckets = new List<Transform3D>[3] { new(), new(), new() };
        var logs = new List<Transform3D>();

        if (layout is not null && layout.WoodClusters.Length > 0)
        {
            foreach (var wc in layout.WoodClusters)
            {
                int placed = 0, guard = 0;
                while (placed < wc.TreeCount && guard++ < wc.TreeCount * 12)
                {
                    float ang = (float)(rng.NextDouble() * MathF.Tau);
                    float rad = MathF.Sqrt((float)rng.NextDouble()) * wc.Radius;
                    float x = wc.X + MathF.Cos(ang) * rad;
                    float z = wc.Z + MathF.Sin(ang) * rad;
                    if (NearTrench(x, z, 3.6f) || InCrater(x, z)) continue;

                    float y = TerrainField.SampleHeight(x, z);
                    float scale = 0.65f + (float)rng.NextDouble() * 0.85f;
                    var basis = Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.32f, (float)rng.NextDouble() * MathF.Tau, (float)(rng.NextDouble() - 0.5) * 0.32f))
                        .Scaled(new Vector3(scale, scale * (0.65f + (float)rng.NextDouble() * 0.7f), scale));
                    buckets[rng.Next(3)].Add(new Transform3D(basis, new Vector3(x, y - 0.2f, z)));
                    placed++;
                }
                for (int l = 0; l < wc.LogCount; l++)
                {
                    float ang = (float)(rng.NextDouble() * MathF.Tau);
                    float rad = MathF.Sqrt((float)rng.NextDouble()) * wc.Radius * 0.9f;
                    float x = wc.X + MathF.Cos(ang) * rad;
                    float z = wc.Z + MathF.Sin(ang) * rad;
                    if (NearTrench(x, z, 3.2f) || InCrater(x, z)) continue;
                    float y = TerrainField.SampleHeight(x, z);
                    float len = 2.2f + (float)rng.NextDouble() * 2.4f;
                    var basis = Basis.FromEuler(new Vector3(0.05f, (float)rng.NextDouble() * MathF.Tau, MathF.PI * 0.5f))
                        .Scaled(new Vector3(0.22f, len, 0.22f));
                    logs.Add(new Transform3D(basis, new Vector3(x, y + 0.14f, z)));
                }
            }
        }
        else
        {
            int placed = 0, guard = 0;
            while (placed < 130 && guard++ < 4000)
            {
                float x, z;
                if (rng.NextDouble() < 0.7)
                {
                    float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                    x = side * (40f + (float)rng.NextDouble() * 34f);
                    z = (float)(rng.NextDouble() * 120.0 - 60.0);
                }
                else
                {
                    x = (float)(rng.NextDouble() * 100.0 - 50.0);
                    z = (float)(rng.NextDouble() * 120.0 - 60.0);
                }
                if (NearTrench(x, z, 4f) || InCrater(x, z)) continue;

                float y = TerrainField.SampleHeight(x, z);
                float scale = 0.7f + (float)rng.NextDouble() * 0.8f;
                var basis = Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.3f, (float)rng.NextDouble() * MathF.Tau, (float)(rng.NextDouble() - 0.5) * 0.3f))
                    .Scaled(new Vector3(scale, scale * (0.8f + (float)rng.NextDouble() * 0.6f), scale));
                buckets[rng.Next(3)].Add(new Transform3D(basis, new Vector3(x, y - 0.2f, z)));
                placed++;
            }
        }

        for (int v = 0; v < 3; v++)
            parent.AddChild(TrenchBuilder.Instance(ShatteredTree(v), bark, buckets[v], $"Trees{v}"));
        if (logs.Count > 0)
            parent.AddChild(TrenchBuilder.Instance(new CylinderMesh { TopRadius = 0.85f, BottomRadius = 1.0f, Height = 1.0f, RadialSegments = 7 }, bark, logs, "FallenLogs"));
    }

    /// <summary>Tapered trunk with a splintered top and a few snapped branch stubs.</summary>
    private static ArrayMesh ShatteredTree(int variant)
    {
        var rng = new Random(300 + variant);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float height = 2.6f + variant * 1.4f;
        Tube(st, rng, Vector3.Zero, Vector3.Up * height, 0.3f, 0.12f, 9, splinter: 0.8f);
        int stubs = 1 + variant;
        for (int i = 0; i < stubs; i++)
        {
            float h = height * (0.45f + 0.45f * (float)rng.NextDouble());
            float ang = (float)rng.NextDouble() * MathF.Tau;
            var dir = new Vector3(MathF.Cos(ang), 0.5f + (float)rng.NextDouble() * 0.6f, MathF.Sin(ang)).Normalized();
            float len = 0.5f + (float)rng.NextDouble() * 1.1f;
            Tube(st, rng, new Vector3(0f, h, 0f), new Vector3(0f, h, 0f) + dir * len, 0.08f, 0.03f, 5, splinter: 0.2f);
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private static void Tube(SurfaceTool st, Random rng, Vector3 from, Vector3 to, float r0, float r1, int sides, float splinter)
    {
        var axis = (to - from).Normalized();
        var side = MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        var u = axis.Cross(side).Normalized();
        var w = axis.Cross(u).Normalized();
        var bottom = new Vector3[sides];
        var top = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * MathF.Tau / sides;
            var radial = u * MathF.Cos(a) + w * MathF.Sin(a);
            float jag = (float)rng.NextDouble() * splinter;               // ragged splintered tip
            bottom[i] = from + radial * r0 * (0.85f + 0.3f * (float)rng.NextDouble());
            top[i] = to + axis * jag + radial * r1 * (0.6f + 0.8f * (float)rng.NextDouble());
        }
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            st.AddVertex(bottom[i]); st.AddVertex(top[j]); st.AddVertex(top[i]);
            st.AddVertex(bottom[i]); st.AddVertex(bottom[j]); st.AddVertex(top[j]);
        }
    }

    // Barbed wire -----------------------------------------------------------------------------

    private static void BuildWire(Node3D parent)
    {
        var layout = TerrainField.ActiveLayout;
        var rng = new Random((layout?.Seed ?? 1918) + 17);
        var coils = new List<Transform3D>();
        var pickets = new List<Transform3D>();
        const float coilLen = 3.2f;

        bool InWireGap(float x, float z)
        {
            if (layout is null) return false;
            foreach (var g in layout.WireGaps)
            {
                if (MathF.Abs(x - g.X) <= g.HalfWidth && MathF.Abs(z - g.Z) <= 4.5f) return true;
            }
            return false;
        }

        foreach (var line in TrenchLines.All)
        {
            bool fireTrench = MathF.Abs(line.BaseZ) < 20f;
            int rows = fireTrench ? 2 : 1;
            for (int r = 0; r < rows; r++)
            {
                for (float x = -45f + r * coilLen * 0.5f; x < 45f; x += coilLen * 0.95f)
                {
                    if (rng.NextDouble() < 0.08) continue;
                    float jx = x + (float)(rng.NextDouble() - 0.5) * 0.5f;
                    float baseZ = line.CenterZ(jx) + line.FrontDir * (5.0f + r * 1.5f);
                    float jz = baseZ + (float)(rng.NextDouble() - 0.5) * 0.6f;
                    if (InWireGap(jx, jz)) continue;
                    float y = TerrainField.SampleHeight(jx, jz);
                    var basis = Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.15f, (float)(rng.NextDouble() - 0.5) * 0.35f, (float)(rng.NextDouble() - 0.5) * 0.1f))
                        .Scaled(new Vector3(1f, 0.85f + (float)rng.NextDouble() * 0.25f, 1f));
                    coils.Add(new Transform3D(basis, new Vector3(jx, y + 0.36f, jz)));
                    float py = TerrainField.SampleHeight(jx - coilLen * 0.5f, jz);
                    pickets.Add(new Transform3D(Basis.FromEuler(new Vector3(0.08f, 0f, 0.05f)), new Vector3(jx - coilLen * 0.5f, py + 0.55f, jz)));
                }
            }
        }

        var wireMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.22f, 0.19f, 0.17f),
            Metallic = 0.75f,
            Roughness = 0.55f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var picketMat = new StandardMaterial3D { AlbedoColor = new Color(0.17f, 0.15f, 0.13f), Metallic = 0.6f, Roughness = 0.7f };
        parent.AddChild(TrenchBuilder.Instance(ConcertinaCoil(coilLen), wireMat, coils, "WireCoils"));
        parent.AddChild(TrenchBuilder.Instance(new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.025f, Height = 1.2f, RadialSegments = 5 }, picketMat, pickets, "WirePickets"));
    }

    /// <summary>Helical concertina coil along X, built as a thin 4-sided tube with barb ticks.</summary>
    private static ArrayMesh ConcertinaCoil(float length)
    {
        const int turns = 16, perTurn = 14;
        const float radius = 0.42f, wire = 0.013f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int count = turns * perTurn;
        Vector3 P(int i)
        {
            float t = (float)i / count;
            float a = i * MathF.Tau / perTurn;
            float wobble = 1f + 0.08f * MathF.Sin(i * 0.37f);
            return new Vector3((t - 0.5f) * length, MathF.Sin(a) * radius * wobble, MathF.Cos(a) * radius * wobble);
        }
        for (int i = 0; i < count; i++)
        {
            var p0 = P(i);
            var p1 = P(i + 1);
            var tdir = (p1 - p0).Normalized();
            var n1 = tdir.Cross(Vector3.Right).Normalized() * wire;
            var n2 = tdir.Cross(n1).Normalized() * wire;
            // Two crossed ribbons are enough at RTS distance and stay cheap.
            Quad(st, p0 - n1, p0 + n1, p1 + n1, p1 - n1);
            Quad(st, p0 - n2, p0 + n2, p1 + n2, p1 - n2);
            if (i % 3 == 0)
            {
                var barb = (n1 + n2).Normalized() * 0.04f;
                Quad(st, p0 - barb - n2 * 0.6f, p0 - barb + n2 * 0.6f, p0 + barb + n2 * 0.6f, p0 + barb - n2 * 0.6f);
            }
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        st.AddVertex(a); st.AddVertex(b); st.AddVertex(c);
        st.AddVertex(a); st.AddVertex(c); st.AddVertex(d);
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
                if (InCrater(x, z)) continue;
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
            if (NearTrench(x, z, 2.2f) || InCrater(x, z) || InWireGap(x, z)) continue;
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

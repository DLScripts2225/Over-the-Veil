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
    }

    private static bool NearTrench(float z, float margin)
    {
        foreach (var l in TrenchLines.All)
            if (MathF.Abs(z - l.BaseZ) < margin) return true;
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
        var rng = new Random(1916);
        var bark = new StandardMaterial3D
        {
            AlbedoTexture = TrenchKit.NoiseRamp(0.12f, new Color(0.10f, 0.09f, 0.08f), new Color(0.30f, 0.27f, 0.24f)),
            Roughness = 0.95f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = new Vector3(1.5f, 0.3f, 1.5f),
        };
        var buckets = new List<Transform3D>[3] { new(), new(), new() };

        int placed = 0, guard = 0;
        while (placed < 130 && guard++ < 4000)
        {
            // Remnants of woods on both flanks, a few lone stumps in No Man's Land and the rear.
            float x, z;
            double roll = rng.NextDouble();
            if (roll < 0.7)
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
            if (NearTrench(z, 4f) || InCrater(x, z)) continue;

            float y = TerrainField.SampleHeight(x, z);
            float scale = 0.7f + (float)rng.NextDouble() * 0.8f;
            var basis = Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.3f, (float)rng.NextDouble() * MathF.Tau, (float)(rng.NextDouble() - 0.5) * 0.3f))
                .Scaled(new Vector3(scale, scale * (0.8f + (float)rng.NextDouble() * 0.6f), scale));
            buckets[rng.Next(3)].Add(new Transform3D(basis, new Vector3(x, y - 0.2f, z)));
            placed++;
        }

        for (int v = 0; v < 3; v++)
            parent.AddChild(TrenchBuilder.Instance(ShatteredTree(v), bark, buckets[v], $"Trees{v}"));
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
        var rng = new Random(1918);
        var coils = new List<Transform3D>();
        var pickets = new List<Transform3D>();
        const float coilLen = 3.2f;

        foreach (var line in TrenchLines.All)
        {
            // Belt ~5 m in front of each line, two staggered rows; front lines get the thicker belt.
            bool fireTrench = MathF.Abs(line.BaseZ) < 20f;
            int rows = fireTrench ? 2 : 1;
            for (int r = 0; r < rows; r++)
            {
                float z = line.BaseZ + line.FrontDir * (5.2f + r * 1.5f);
                for (float x = -46f + r * coilLen * 0.5f; x < 46f; x += coilLen * 0.95f)
                {
                    if (rng.NextDouble() < 0.12) continue; // cut lanes and shell gaps
                    float jx = x + (float)(rng.NextDouble() - 0.5) * 0.6f;
                    float jz = z + (float)(rng.NextDouble() - 0.5) * 0.8f;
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
        const float radius = 0.4f, wire = 0.009f;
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
        var rng = new Random(1871);
        var blocks = new List<Transform3D>();
        foreach (var obj in objectives)
        {
            // A few broken wall stubs plus tumbled masonry around each objective.
            for (int i = 0; i < 26; i++)
            {
                float ang = (float)rng.NextDouble() * MathF.Tau;
                float dist = 4.6f + (float)rng.NextDouble() * 3.5f;
                float x = obj.Position.X + MathF.Cos(ang) * dist, z = obj.Position.Z + MathF.Sin(ang) * dist;
                if (InCrater(x, z)) continue;
                bool wall = i < 4;
                var size = wall
                    ? new Vector3(1.4f + (float)rng.NextDouble() * 2.2f, 0.6f + (float)rng.NextDouble() * 1.3f, 0.42f)
                    : new Vector3(0.25f + (float)rng.NextDouble() * 0.5f, 0.18f + (float)rng.NextDouble() * 0.3f, 0.25f + (float)rng.NextDouble() * 0.45f);
                var basis = Basis.FromEuler(new Vector3(wall ? 0.03f : (float)rng.NextDouble(), (float)rng.NextDouble() * MathF.Tau, wall ? 0.02f : (float)rng.NextDouble())).Scaled(size);
                float y = TerrainField.SampleHeight(x, z);
                blocks.Add(new Transform3D(basis, new Vector3(x, y + size.Y * 0.4f, z)));
            }
        }
        var stone = new StandardMaterial3D
        {
            AlbedoTexture = TrenchKit.NoiseRamp(0.6f, new Color(0.16f, 0.15f, 0.13f), new Color(0.40f, 0.37f, 0.33f)),
            Roughness = 0.9f,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
        };
        parent.AddChild(TrenchBuilder.Instance(new BoxMesh { Size = Vector3.One }, stone, blocks, "Ruins"));
    }
}

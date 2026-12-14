using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>
/// Supply/front links as wool string pinned to the map with brass tacks. Each link is a Path3D whose
/// Curve3D hugs the relief and sags slightly between tacks; a twisted tube mesh is extruded along it.
/// Blue wool = Entente-held link, red = Central Powers, red+blue twisted pair = contested front.
/// </summary>
public static class FrontlineStrings
{
    private const float Radius = 0.035f, TackSpacing = 2.6f, RingClear = 1.3f;
    private static readonly Color EntenteWool = new(0.16f, 0.25f, 0.55f);
    private static readonly Color CentralWool = new(0.62f, 0.09f, 0.07f);

    public static void Build(Node3D parent, SectorGraph sectors)
    {
        var tacks = new List<Transform3D>();
        foreach (var (a, b) in sectors.Edges())
        {
            var pa = new Vector3(a.Position.X, 0f, a.Position.Z);
            var pb = new Vector3(b.Position.X, 0f, b.Position.Z);
            var dir = (pb - pa).Normalized();
            var side = new Vector3(-dir.Z, 0f, dir.X);
            var start = pa + dir * RingClear;
            var end = pb - dir * RingClear;
            if (start.DistanceTo(pa) >= end.DistanceTo(pa)) continue;

            if (a.Owner == b.Owner)
                AddString(parent, start, end, Vector3.Zero, a.Owner == Alliance.Entente ? EntenteWool : CentralWool, tacks);
            else
            {
                AddString(parent, start, end, side * 0.05f, EntenteWool, tacks);
                AddString(parent, start, end, -side * 0.05f, CentralWool, null);
            }
        }
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = TabletopPieces.Tack(), InstanceCount = tacks.Count };
        for (int i = 0; i < tacks.Count; i++) mm.SetInstanceTransform(i, tacks[i]);
        parent.AddChild(new MultiMeshInstance3D { Multimesh = mm, Name = "Tacks" });
    }

    private static void AddString(Node3D parent, Vector3 start, Vector3 end, Vector3 offset, Color wool, List<Transform3D>? tacks)
    {
        float len = start.DistanceTo(end);
        int spans = Math.Max(1, (int)MathF.Round(len / TackSpacing));
        var curve = new Curve3D { BakeInterval = 0.08f };
        const int perSpan = 8;
        for (int s = 0; s < spans; s++)
            for (int k = 0; k < perSpan; k++)
            {
                float t = (s + (float)k / perSpan) / spans;
                curve.AddPoint(OnMap(start.Lerp(end, t) + offset, Sag(k / (float)perSpan)));
            }
        curve.AddPoint(OnMap(end + offset, 0f));

        if (tacks is not null)
            for (int s = 0; s <= spans; s++)
            {
                var p = start.Lerp(end, (float)s / spans);
                tacks.Add(new Transform3D(Basis.FromEuler(new Vector3(0.12f, s * 1.3f, -0.08f)), OnMap(p, -0.02f)));
            }

        var path = new Path3D { Curve = curve, Name = "WoolString" };
        parent.AddChild(path);
        path.AddChild(new MeshInstance3D { Mesh = Extrude(curve), MaterialOverride = WoolMaterial(wool) });
    }

    /// <summary>Pinned at each tack (lift 0), bowing up slightly mid-span where the wool is taut over relief.</summary>
    private static float Sag(float u) => 0.06f * MathF.Sin(u * MathF.PI);

    private static Vector3 OnMap(Vector3 p, float lift)
        => new(p.X, CampaignMapTexture.SampleHeight(p.X, p.Z) + Radius + 0.03f + lift, p.Z);

    private static ArrayMesh Extrude(Curve3D curve)
    {
        var pts = curve.GetBakedPoints();
        const int sides = 6;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float along = 0f;
        for (int i = 0; i < pts.Length; i++)
        {
            var tangent = (pts[Math.Min(i + 1, pts.Length - 1)] - pts[Math.Max(i - 1, 0)]).Normalized();
            var n1 = tangent.Cross(Vector3.Up).Normalized();
            var n2 = n1.Cross(tangent).Normalized();
            if (i > 0) along += pts[i].DistanceTo(pts[i - 1]);
            for (int j = 0; j <= sides; j++)
            {
                float a = j * MathF.Tau / sides;
                var radial = n1 * MathF.Cos(a) + n2 * MathF.Sin(a);
                st.SetNormal(radial);
                // UV.x twists with length so the noise ramp reads as plied yarn.
                st.SetUV(new Vector2(along * 6f + (float)j / sides, (float)j / sides));
                st.AddVertex(pts[i] + radial * Radius);
            }
        }
        int stride = sides + 1;
        for (int i = 0; i < pts.Length - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * stride + j, b = a + 1, c = a + stride, d = c + 1;
                st.AddIndex(a); st.AddIndex(c); st.AddIndex(b);
                st.AddIndex(b); st.AddIndex(c); st.AddIndex(d);
            }
        return st.Commit();
    }

    private static readonly Dictionary<Color, StandardMaterial3D> Mats = new();

    private static StandardMaterial3D WoolMaterial(Color wool)
    {
        if (Mats.TryGetValue(wool, out var m)) return m;
        var g = new Gradient();
        g.SetColor(0, wool.Darkened(0.45f));
        g.SetColor(1, wool.Lightened(0.15f));
        m = new StandardMaterial3D
        {
            AlbedoTexture = new NoiseTexture2D
            {
                Width = 128, Height = 32, Seamless = true, ColorRamp = g,
                Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular, Frequency = 0.15f, Seed = 7 },
            },
            Roughness = 1f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            RimEnabled = true,       // fuzzy fibre halo
            Rim = 0.5f,
            RimTint = 0.8f,
        };
        Mats[wool] = m;
        return m;
    }
}

using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// The Mark IV's rhomboid track: one closed loop around a riveted side frame, high at the nose so it can climb out
/// of a trench. The frame is part of the tank mesh; the track plates are drawn per frame so they roll all the way round.
/// </summary>
public static class MarkIvTrack
{
    /// <summary>Distance of each track's centre line from the middle of the tank.</summary>
    public const float X = 1.24f;
    private const float Width = 0.56f, FrameWidth = 0.50f, FrameInset = 0.075f;

    // Side view (z forward, y up), going forwards along the ground, up the nose and back over the top.
    private static readonly Vector2[] Corners =
    {
        new(-1.30f, 0.05f), new(1.05f, 0.05f), new(1.75f, 0.36f), new(2.36f, 0.98f), new(2.40f, 1.22f), new(2.20f, 1.42f),
        new(1.70f, 1.50f), new(-0.40f, 1.40f), new(-1.75f, 1.12f), new(-2.26f, 0.86f), new(-2.34f, 0.66f), new(-2.18f, 0.44f),
    };

    private static readonly float[] Lengths = MeasureLengths();
    public static float LoopLength => Lengths[^1];
    public static int PlateCount => 46;
    private static float Pitch => LoopLength / PlateCount;

    /// <summary>One track plate: a flat shoe with a raised grouser along its leading edge.</summary>
    public static Mesh PlateMesh()
    {
        var b = new MeshPartBuilder();
        var steel = UnitMaterials.Plain(new Color(0.17f, 0.15f, 0.13f), 0.55f, 0.6f);
        b.AddBox(steel, new Vector3(Width, 0.035f, Pitch * 0.9f), Vector3.Zero);
        b.AddBox(UnitMaterials.RustIron(), new Vector3(Width, 0.045f, 0.035f), new Vector3(0f, 0.035f, Pitch * 0.33f));
        return b.Commit();
    }

    /// <summary>Where plate <paramref name="index"/> lies, in tank space, once the tracks have rolled <paramref name="travel"/> metres.</summary>
    public static Transform3D Plate(int index, float side, float travel)
    {
        // Plates on the ground stay put while the tank drives over them, so the loop runs backwards along the bottom.
        float at = Mathf.PosMod(index * Pitch - travel, LoopLength);
        int k = 0;
        while (k < Corners.Length - 1 && Lengths[k + 1] < at) k++;
        Vector2 a = Corners[k], b = Corners[(k + 1) % Corners.Length];
        Vector2 dir = (b - a).Normalized();
        Vector2 p = a + dir * (at - Lengths[k]);
        var forward = new Vector3(0f, dir.Y, dir.X);
        var outward = new Vector3(0f, -dir.X, dir.Y);
        return new Transform3D(new Basis(outward.Cross(forward), outward, forward), new Vector3(side * X, p.Y, p.X));
    }

    /// <summary>Adds both armoured side frames, each a solid plate just inside its track.</summary>
    public static void AddFrames(MeshPartBuilder b, Material armor)
    {
        var frame = FrameMesh();
        foreach (float side in new[] { -X, X })
            b.AddMesh(armor, frame, new Transform3D(Basis.Identity, new Vector3(side, 0f, 0f)));
    }

    private static ArrayMesh FrameMesh()
    {
        var centre = Vector2.Zero;
        foreach (var c in Corners) centre += c / Corners.Length;
        var rim = Array.ConvertAll(Corners, c => c + (centre - c).Normalized() * FrameInset);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < rim.Length; i++)
        {
            Vector2 a = rim[i], c = rim[(i + 1) % rim.Length];
            Vector3 At(Vector2 p, float x) => new(x, p.Y, p.X);
            float h = FrameWidth * 0.5f;
            Triangle(st, At(centre, h), At(a, h), At(c, h), Vector3.Right);
            Triangle(st, At(centre, -h), At(a, -h), At(c, -h), Vector3.Left);
            var edge = (c - a).Normalized();
            var n = new Vector3(0f, -edge.X, edge.Y);
            Triangle(st, At(a, -h), At(a, h), At(c, h), n);
            Triangle(st, At(a, -h), At(c, h), At(c, -h), n);
        }
        st.GenerateTangents();
        return st.Commit();
    }

    /// <summary>Adds one flat triangle, wound so that it faces along <paramref name="normal"/>.</summary>
    private static void Triangle(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        if ((b - a).Cross(c - a).Dot(normal) > 0f) (b, c) = (c, b); // Godot's front faces are clockwise
        foreach (var v in new[] { a, b, c })
        {
            st.SetNormal(normal);
            st.SetUV(new Vector2(v.Z, v.Y));
            st.AddVertex(v);
        }
    }

    private static float[] MeasureLengths()
    {
        var at = new float[Corners.Length + 1];
        for (int i = 0; i < Corners.Length; i++)
            at[i + 1] = at[i] + Corners[i].DistanceTo(Corners[(i + 1) % Corners.Length]);
        return at;
    }
}

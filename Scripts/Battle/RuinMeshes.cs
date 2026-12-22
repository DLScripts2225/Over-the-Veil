using Godot;

namespace OverTheVeil.Battle;

/// <summary>Broken masonry for the battlefield: a wall stump with a ragged top and an angular stone, both one unit in size.</summary>
public static class RuinMeshes
{
    /// <summary>One unit wide and thick. The top is broken; the foot goes deep, so it never hangs over a slope.</summary>
    public static ArrayMesh BrokenWall(int seed)
    {
        const int columns = 9;
        const float foot = -1.2f, half = 0.5f;
        var rng = new Random(seed);
        var tops = new float[columns + 1];
        float peak = 0.25f + (float)rng.NextDouble() * 0.5f;
        for (int i = 0; i <= columns; i++)
        {
            float away = MathF.Abs(i / (float)columns - peak);
            tops[i] = Math.Clamp(0.5f - away * 0.9f + ((float)rng.NextDouble() - 0.5f) * 0.34f, -0.3f, 0.5f);
        }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < columns; i++)
        {
            float x0 = i / (float)columns - half, x1 = (i + 1) / (float)columns - half;
            float a = tops[i], b = tops[i + 1];
            float backA = a - 0.08f, backB = b - 0.08f;
            Quad(st, new(x0, foot, half), new(x1, foot, half), new(x1, b, half), new(x0, a, half));
            Quad(st, new(x1, foot, -half), new(x0, foot, -half), new(x0, backA, -half), new(x1, backB, -half));
            Quad(st, new(x0, a, half), new(x1, b, half), new(x1, backB, -half), new(x0, backA, -half));
        }
        Quad(st, new(-half, foot, -half), new(-half, foot, half), new(-half, tops[0], half), new(-half, tops[0] - 0.08f, -half));
        Quad(st, new(half, foot, half), new(half, foot, -half), new(half, tops[columns] - 0.08f, -half), new(half, tops[columns], half));
        return st.Commit();
    }

    public static ArrayMesh Stone(int seed) => ShapeKit.Lump(new Vector3(0.55f, 0.5f, 0.55f), seed, 0.5f, 7, 5);

    // a, b, c, d run counter-clockwise as seen from outside; Godot's front faces are clockwise.
    private static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var normal = (b - a).Cross(c - a).Normalized();
        foreach (var v in new[] { a, c, b, a, d, c })
        {
            st.SetNormal(normal);
            st.AddVertex(v);
        }
    }
}

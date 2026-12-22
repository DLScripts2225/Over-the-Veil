using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.Magic;

/// <summary>Meshes and materials for spells: a cloth of ground that follows the terrain, a bell, a dome and forked lightning.</summary>
public static class SpellShapes
{
    private const float GroundClearance = 0.09f, CellSize = 0.6f;

    /// <summary>A square of ground around a point that follows every bank and hollow.</summary>
    public static ArrayMesh Ground(Vector3 centre, float radius)
    {
        int n = Math.Max(8, (int)(2f * radius / CellSize));
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float x = (2f * i / n - 1f) * radius, z = (2f * j / n - 1f) * radius;
                st.SetUV(new Vector2((float)i / n, (float)j / n));
                st.AddVertex(new Vector3(x, TerrainField.SampleHeight(centre.X + x, centre.Z + z) - centre.Y + GroundClearance, z));
            }
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * (n + 1) + i;
                foreach (int v in (ReadOnlySpan<int>)[k, k + 1, k + n + 1, k + 1, k + n + 2, k + n + 1]) st.AddIndex(v);
            }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>A church bell with its mouth at the origin, one unit across the mouth.</summary>
    public static ArrayMesh Bell()
    {
        ReadOnlySpan<Vector2> outline = [new(0.42f, 0.06f), new(0.50f, 0f), new(0.47f, 0.10f), new(0.37f, 0.28f), new(0.31f, 0.52f), new(0.28f, 0.72f), new(0.20f, 0.84f), new(0.07f, 0.88f), new(0.06f, 1.0f), new(0f, 1.0f)];
        const int sides = 28;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int j = 0; j < outline.Length; j++)
            for (int i = 0; i <= sides; i++)
            {
                float a = Mathf.Tau * i / sides;
                st.SetUV(new Vector2((float)i / sides, outline[j].Y));
                st.AddVertex(new Vector3(MathF.Cos(a) * outline[j].X, outline[j].Y, MathF.Sin(a) * outline[j].X));
            }
        for (int j = 0; j < outline.Length - 1; j++)
            for (int i = 0; i < sides; i++)
            {
                int k = j * (sides + 1) + i;
                foreach (int v in (ReadOnlySpan<int>)[k, k + 1, k + sides + 1, k + 1, k + sides + 2, k + sides + 1]) st.AddIndex(v);
            }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>Adds one fork of lightning, as ribbons that face the camera.</summary>
    public static void AddBolt(ImmediateMesh mesh, Vector3 from, Vector3 to, Vector3 eye, float width, Random rng, int forks = 3)
    {
        const int joints = 13;
        Vector3 last = from;
        float jag = from.DistanceTo(to) * 0.055f;
        for (int i = 1; i <= joints; i++)
        {
            float t = (float)i / joints;
            Vector3 next = from.Lerp(to, t);
            if (i < joints) next += new Vector3(Jitter(rng), Jitter(rng) * 0.4f, Jitter(rng)) * jag;
            Vector3 side = (next - last).Cross(eye - last).Normalized() * width * 0.5f;
            foreach (var v in (ReadOnlySpan<Vector3>)[last - side, last + side, next + side, last - side, next + side, next - side]) mesh.SurfaceAddVertex(v);
            if (forks > 0 && i is > 3 and < joints - 1 && rng.NextDouble() < 0.3)
            {
                forks--;
                Vector3 off = new Vector3(Jitter(rng) * 3.5f, -Mathf.Lerp(1.5f, 4f, (float)rng.NextDouble()), Jitter(rng) * 3.5f);
                AddBolt(mesh, next, next + off, eye, width * 0.5f, rng, 0);
            }
            last = next;
        }
    }

    private static float Jitter(Random rng) => (float)rng.NextDouble() * 2f - 1f;

    public static ShaderMaterial Glow(Color color, float energy, float body, float rim = 0f, float rimPower = 3f, float flow = 0f)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/spell_glow.gdshader") };
        m.SetShaderParameter("color", color);
        m.SetShaderParameter("energy", energy);
        m.SetShaderParameter("body", body);
        m.SetShaderParameter("rim", rim);
        m.SetShaderParameter("rim_power", rimPower);
        m.SetShaderParameter("flow", flow);
        m.SetShaderParameter("noise", PuffPool.Noise);
        return m;
    }
}

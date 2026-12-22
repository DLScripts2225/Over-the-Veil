using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Draws the simulation's wire belts: screw pickets, sagging strands and loose coils that follow the ground. A few stretches
/// share one mesh, which is built again when a shell tears or cuts one of them.
/// </summary>
public partial class WireView : Node3D
{
    private const int SectionsPerCell = 4;
    private const float Strand = 0.006f, Picket = 0.016f;
    private static readonly Color Rust = new(0.10f, 0.060f, 0.038f), Steel = new(0.135f, 0.122f, 0.108f), Iron = new(0.045f, 0.038f, 0.032f);

    private readonly Dictionary<WireSection, (MeshInstance3D Node, WireSection[] Cell)> _cells = new();
    private readonly HashSet<MeshInstance3D> _changed = new();
    private readonly List<Vector3> _points = new(), _along = new();
    private readonly List<Vector2> _sides = new();
    private readonly List<Color> _colours = new();
    private readonly List<int> _corners = new();
    private BattlefieldLayout _layout = null!;
    private ShaderMaterial _material = null!;

    public void Build(IReadOnlyList<WireSection> wire, BattlefieldLayout layout)
    {
        _layout = layout;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/wire.gdshader") };
        foreach (var line in wire.GroupBy(w => w.Line))
            foreach (var cell in line.Chunk(SectionsPerCell))
            {
                var node = new MeshInstance3D { Name = $"Wire{line.Key}_{cell[0].Position.X:F0}", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(node);
                foreach (var w in cell) _cells[w] = (node, cell);
                node.Mesh = Weave(cell);
            }
    }

    public void OnHit(WireSection wire)
    {
        if (_cells.TryGetValue(wire, out var cell)) _changed.Add(cell.Node);
    }

    public void Sync()
    {
        if (_changed.Count == 0) return;
        foreach (var (node, cell) in _cells.Values)
            if (_changed.Remove(node)) node.Mesh = Weave(cell);
    }

    private ArrayMesh Weave(WireSection[] cell)
    {
        _points.Clear(); _along.Clear(); _sides.Clear(); _colours.Clear(); _corners.Clear();
        foreach (var w in cell) new Stretch(this, w).Weave();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _along.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _sides.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _corners.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, _material);
        return mesh;
    }

    private void Ribbon(Vector3 a, Vector3 b, float radius, Color colour)
    {
        if (a.DistanceSquaredTo(b) < 1e-6f) return;
        var along = (b - a).Normalized();
        int first = _points.Count;
        for (int i = 0; i < 4; i++)
        {
            _points.Add(i < 2 ? a : b);
            _along.Add(along);
            _sides.Add(new Vector2(i % 2 == 0 ? -1f : 1f, radius));
            _colours.Add(colour);
        }
        foreach (int i in new[] { 0, 1, 2, 2, 1, 3 }) _corners.Add(first + i);
    }

    /// <summary>One stretch of the belt, woven for the damage it has taken.</summary>
    private sealed class Stretch(WireView view, WireSection wire)
    {
        private readonly Random _rng = new(wire.Line * 977 + (int)(wire.Position.X * 10f));
        private readonly TrenchLine _line = view._layout.FireLines[wire.Line];

        public void Weave()
        {
            float half = wire.HalfWidth;
            foreach (float row in new[] { -0.85f, 0.85f })
            {
                foreach (float x in new[] { -half * 0.5f, half * 0.5f }) ScrewPicket(x, row);
                foreach (float height in new[] { 0.28f, 0.62f, 0.95f })
                    Run(0.31f, x => (row, height - Sag(x) * 0.16f), Strand, Rust, barbs: true);
            }
            // Strands crossing from row to row, and the apron that slopes to the ground on both sides.
            Run(0.42f, x => (MathF.Sin(x * 2.4f) * 0.85f, 0.75f + 0.12f * MathF.Sin(x * 5f)), Strand, Rust, barbs: true);
            Run(0.35f, x => (0.85f + 0.8f * Zigzag(x), 0.95f * (1f - Zigzag(x)) + 0.03f), Strand, Rust, barbs: true);
            Run(0.35f, x => (-0.85f - 0.8f * Zigzag(x), 0.95f * (1f - Zigzag(x)) + 0.03f), Strand, Rust, barbs: true);
            // Two loose coils lying between the rows.
            foreach (float middle in new[] { -0.4f, 0.45f })
            {
                float phase = Next(0f, 6f);
                Run(0.045f, x => (middle + 0.4f * MathF.Cos(x * 14f + phase) * (1f + 0.15f * MathF.Sin(x * 3f)), 0.4f + 0.39f * MathF.Sin(x * 14f + phase)), Strand, Steel, barbs: false);
            }
        }

        /// <summary>0 at a picket, 1 halfway to the next.</summary>
        private float Sag(float x) => MathF.Abs(MathF.Abs(x) / (wire.HalfWidth * 0.5f) - 1f);

        private float Zigzag(float x) => MathF.Abs(x / wire.HalfWidth * 2f - MathF.Floor(x / wire.HalfWidth * 2f + 0.5f)) * 2f;

        private void Run(float step, Func<float, (float Across, float Height)> shape, float radius, Color colour, bool barbs)
        {
            int n = Math.Max(2, (int)MathF.Ceiling(wire.HalfWidth * 2f / step));
            Vector3? last = null;
            for (int i = 0; i <= n; i++)
            {
                float x = -wire.HalfWidth + wire.HalfWidth * 2f * i / n;
                var (across, height) = shape(x);
                bool broken = Damage(x, ref across, ref height);
                var at = Ground(x, across, height);
                if (last is { } from && !broken)
                {
                    float shade = Next(0.75f, 1.2f);
                    view.Ribbon(from, at, radius, new Color(colour.R * shade, colour.G * shade, colour.B * shade));
                    if (barbs) Barb(from.Lerp(at, 0.5f));
                }
                last = at;
            }
        }

        private void Barb(Vector3 at)
        {
            var spike = new Vector3(Next(-1f, 1f), Next(-1f, 1f), Next(-1f, 1f)).Normalized() * 0.035f;
            view.Ribbon(at - spike, at + spike, Strand * 0.8f, Steel);
        }

        /// <summary>Pulls wire down where shells hit it. True when the strand is gone here.</summary>
        private bool Damage(float x, ref float across, ref float height)
        {
            if (wire.Hits == 0) return false;
            float edge = MathF.Abs(x) / wire.HalfWidth; // 0 in the middle, 1 at the neighbours
            float jolt = Next(-1f, 1f);
            if (!wire.IsCut)
            {
                height *= 0.35f + 0.65f * edge * edge;
                across += jolt * 0.22f * (1f - edge);
                return _rng.NextDouble() < 0.35f * (1f - edge);
            }
            // The way through is bare but for scraps trodden into the mud; the torn ends curl back at the sides.
            if (edge < 0.72f)
            {
                height = 0.02f + 0.05f * MathF.Abs(jolt);
                across *= 1.4f;
                return _rng.NextDouble() < 0.86f;
            }
            float left = (edge - 0.72f) / 0.28f;
            height = height * left + 0.22f * (1f - left) * MathF.Abs(jolt);
            across += jolt * 0.3f * (1f - left);
            return _rng.NextDouble() < 0.2f;
        }

        private void ScrewPicket(float x, float row)
        {
            x += Next(-0.15f, 0.15f);
            var foot = Ground(x, row, -0.1f);
            float lean = wire.Hits == 0 ? 0.08f : wire.IsCut ? 1.45f : 0.55f, turn = Next(0f, MathF.Tau);
            var up = new Vector3(MathF.Cos(turn) * MathF.Sin(lean), MathF.Cos(lean), MathF.Sin(turn) * MathF.Sin(lean));
            if (wire.IsCut) foot.Y += 0.14f;
            view.Ribbon(foot, foot + up * 1.15f, Picket, Iron);
            var aside = up.Cross(Vector3.Forward).Normalized();
            var ahead = up.Cross(aside);
            foreach (float height in new[] { 0.42f, 0.76f, 1.1f }) // the eyes the wire is threaded through
                for (int i = 0; i < 6; i++)
                {
                    Vector3 Eye(int k) => foot + up * (height + 0.012f * k) + (aside * (MathF.Cos(k * MathF.Tau / 6f) - 1f) + ahead * MathF.Sin(k * MathF.Tau / 6f)) * 0.045f;
                    view.Ribbon(Eye(i), Eye(i + 1), Picket * 0.7f, Iron);
                }
        }

        private Vector3 Ground(float x, float across, float height)
        {
            float wx = wire.Position.X + x, wz = view._layout.WireZ(_line, wx) + across;
            return new Vector3(wx, TerrainField.SampleHeight(wx, wz) + height, wz);
        }

        private float Next(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
    }
}

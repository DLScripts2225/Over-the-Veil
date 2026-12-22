using Godot;

namespace OverTheVeil.Battle;

/// <summary>Draws the simulation's pillboxes and buildings, and swaps in the next stage of ruin behind a cloud of dirt when shells break one.</summary>
public partial class StructureView : Node3D
{
    private static readonly Vector2 PillboxModelSize = new(4.2f, 3f);

    /// <summary>The sandbags of one pillbox, and the height of the ground each was laid on.</summary>
    private readonly record struct Apron(MultiMesh Mesh, Transform3D[] Bags, float[] Ground);

    private readonly Dictionary<BattleStructure, MeshInstance3D> _nodes = new();
    private readonly Dictionary<BattleStructure, Apron> _aprons = new();
    private readonly List<(Vector3 At, float Delay)> _bursts = new();
    private readonly Random _rng = new(1917);

    /// <summary>Throws up dirt and dust.</summary>
    public Action<Vector3>? Burst { get; set; }
    /// <summary>Leaves a cloud of dust of about this size.</summary>
    public Action<Vector3, float>? Dust { get; set; }

    public void Build(IReadOnlyList<BattleStructure> structures)
    {
        foreach (var s in structures)
        {
            var d = s.Def;
            var node = new MeshInstance3D
            {
                Name = $"{d.Kind}_{d.X:F0}_{d.Z:F0}",
                Mesh = StructureModels.Piece(d.Kind, s.Stage),
                Position = new Vector3(d.X, FootHeight(d), d.Z),
                Rotation = new Vector3(0f, d.YawRad, 0f),
            };
            if (d.Kind == StructureKind.Pillbox) node.Scale = new Vector3(d.Width / PillboxModelSize.X, 1f, d.Depth / PillboxModelSize.Y);
            AddChild(node);
            _nodes[s] = node;
            if (d.Kind == StructureKind.Pillbox) _aprons[s] = StackApron(d);
        }
    }

    public void OnBroken(BattleStructure s)
    {
        if (!_nodes.TryGetValue(s, out var node)) return;
        node.Mesh = StructureModels.Piece(s.Def.Kind, s.Stage);
        int clouds = s.IsCollapsed ? 14 : 5;
        for (int i = 0; i < clouds; i++)
        {
            var at = s.Def.ToWorld(Next(-0.5f, 0.5f) * s.Def.Width, Next(-0.5f, 0.5f) * s.Def.Depth);
            _bursts.Add((new Vector3(at.X, node.Position.Y + Next(0.2f, 1.8f), at.Z), i * 0.05f));
            // The dust also covers the moment the model changes, so it comes at once.
            if (i % 2 == 0) Dust?.Invoke(new Vector3(at.X, node.Position.Y + Next(0.4f, 2.2f), at.Z), s.IsCollapsed ? 3.4f : 2.2f);
        }
        if (_aprons.TryGetValue(s, out var apron)) Scatter(apron, s.Stage);
    }

    public void Sync(float dt)
    {
        for (int i = _bursts.Count - 1; i >= 0; i--)
        {
            _bursts[i] = _bursts[i] with { Delay = _bursts[i].Delay - dt };
            if (_bursts[i].Delay > 0f) continue;
            Burst?.Invoke(_bursts[i].At);
            _bursts.RemoveAt(i);
        }
    }

    /// <summary>A little below the average ground, so that the foundations, which go deep, hide a slope.</summary>
    private static float FootHeight(StructureDef d)
    {
        float sum = 0f, low = float.MaxValue;
        foreach (var (u, v) in new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (-0.5f, 0.5f), (0.5f, 0.5f), (0f, 0f) })
        {
            var at = d.ToWorld(u * d.Width, v * d.Depth);
            float h = TerrainField.SampleHeight(at.X, at.Z);
            sum += h;
            low = MathF.Min(low, h);
        }
        // A garrison stands on the ground, so a pillbox has its floor there.
        return d.Kind == StructureKind.Pillbox ? sum / 5f : MathF.Max(low, sum / 5f - 0.25f);
    }

    /// <summary>Sandbags stacked three high along the front and two high at the sides.</summary>
    private Apron StackApron(StructureDef d)
    {
        var bags = new List<Transform3D>();
        float hw = d.Width * 0.5f + 0.40f, hd = d.Depth * 0.5f + 0.42f, step = TrenchKit.BagLength * 0.88f;
        void Stack(Vector2 from, Vector2 to, int rows)
        {
            var run = (to - from).Normalized();
            float length = from.DistanceTo(to);
            for (int r = 0; r < rows; r++)
                for (float t = r % 2 * step * 0.45f; t <= length; t += step)
                {
                    if (_rng.NextDouble() < 0.08) continue;
                    var at = d.ToWorld(from.X + run.X * t, from.Y + run.Y * t);
                    float yaw = d.YawRad + MathF.Atan2(run.X, run.Y) + MathF.PI * 0.5f + Next(-0.08f, 0.08f);
                    var basis = Basis.FromEuler(new Vector3(0f, yaw, 0f)) * Basis.FromScale(new Vector3(Next(0.95f, 1.1f), 1f, 1.05f));
                    bags.Add(new Transform3D(basis, new Vector3(at.X, TerrainField.SampleHeight(at.X, at.Z) + 0.07f + r * TrenchKit.BagHeight * 0.85f, at.Z)));
                }
        }
        Stack(new Vector2(-hw, hd), new Vector2(hw, hd), 3);
        Stack(new Vector2(-hw, -hd * 0.6f), new Vector2(-hw, hd), 2);
        Stack(new Vector2(hw, -hd * 0.6f), new Vector2(hw, hd), 2);

        var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = TrenchKit.Piece("bag_b"), InstanceCount = bags.Count };
        for (int i = 0; i < bags.Count; i++)
        {
            mesh.SetInstanceTransform(i, bags[i]);
            float shade = Next(0.45f, 0.85f);
            mesh.SetInstanceColor(i, new Color(shade, shade * 0.94f, shade * 0.82f));
        }
        AddChild(new MultiMeshInstance3D { Multimesh = mesh, Name = "Apron" });
        return new Apron(mesh, bags.ToArray(), bags.Select(b => TerrainField.SampleHeight(b.Origin.X, b.Origin.Z)).ToArray());
    }

    /// <summary>Bags sink, or are heaved up, with the ground that a shell has just thrown about.</summary>
    public void OnShell(Vector3 at, float radius)
    {
        foreach (var apron in _aprons.Values)
            for (int i = 0; i < apron.Bags.Length; i++)
            {
                var o = apron.Bags[i].Origin;
                if (new Vector2(o.X - at.X, o.Z - at.Z).Length() > radius * 3f) continue;
                float ground = TerrainField.SampleHeight(o.X, o.Z);
                if (ground == apron.Ground[i]) continue;
                Place(apron, i, apron.Bags[i] with { Origin = o + Vector3.Up * (ground - apron.Ground[i]) });
            }
    }

    private static void Place(Apron apron, int i, Transform3D bag)
    {
        apron.Bags[i] = bag;
        apron.Ground[i] = TerrainField.SampleHeight(bag.Origin.X, bag.Origin.Z);
        apron.Mesh.SetInstanceTransform(i, bag);
    }

    /// <summary>Bags blown off the stack: some gone, the others lying about.</summary>
    private void Scatter(Apron apron, StructureStage stage)
    {
        float lost = stage switch { StructureStage.Cracked => 0.15f, StructureStage.Breached => 0.4f, _ => 0.7f };
        for (int i = 0; i < apron.Bags.Length; i++)
        {
            if (_rng.NextDouble() > lost) continue;
            var home = apron.Bags[i];
            float x = home.Origin.X + Next(-1.1f, 1.1f), z = home.Origin.Z + Next(-1.1f, 1.1f);
            bool gone = _rng.NextDouble() < 0.5;
            var basis = gone ? Basis.FromScale(Vector3.Zero) : Basis.FromEuler(new Vector3(Next(-0.3f, 0.3f), Next(0f, 6f), Next(-0.3f, 0.3f)));
            Place(apron, i, new Transform3D(basis, new Vector3(x, TerrainField.SampleHeight(x, z) + 0.05f, z)));
        }
    }

    private float Next(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
}
